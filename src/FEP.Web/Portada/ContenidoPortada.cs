using System.Text.Json;
using FEP.Web.Api;
using Microsoft.Extensions.Caching.Memory;

namespace FEP.Web.Portada;

/// <summary>
/// Datos de la portada y del marco común, pedidos a FEP.Api con caché y respaldo:
/// <list type="bullet">
/// <item>Si la API responde, se guarda la respuesta 5 minutos (lo mismo que cachea la propia API).</item>
/// <item>Si no responde, falla o tarda más de lo configurado, se pintan los datos de respaldo (los de la maqueta) y no se
/// vuelve a intentar hasta pasados 30 segundos, para no esperar el tiempo máximo en cada visita.</item>
/// </list>
/// </summary>
public sealed class ContenidoPortada(ClienteFepApi api, IMemoryCache cache, ILogger<ContenidoPortada> log, TimeProvider reloj)
{
    private static readonly TimeZoneInfo Madrid = ZonaMadrid();

    /// <summary>
    /// Hora de Madrid. El nombre IANA («Europe/Madrid») solo funciona en Windows si el sistema trae ICU; el servidor de
    /// Arsys (Windows Server con IIS 8.5) no lo trae, así que se usa el nombre de Windows («Romance Standard Time»).
    /// </summary>
    internal static TimeZoneInfo ZonaMadrid() =>
        TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Madrid", out var iana) ? iana
        : TimeZoneInfo.FindSystemTimeZoneById("Romance Standard Time");

    internal static readonly TimeSpan DuracionOk = TimeSpan.FromMinutes(5);
    internal static readonly TimeSpan DuracionFallo = TimeSpan.FromSeconds(30);

    /// <summary>Noticias que pinta la portada (mosaico, pestañas, titulares y vídeo).</summary>
    internal const int NumeroNoticias = 24;

    /// <summary>Últimas noticias de la API, o <c>null</c> si no responde (la portada usa entonces <c>noticias.js</c>).</summary>
    public Task<IReadOnlyList<NoticiaWeb>?> NoticiasAsync(CancellationToken ct) =>
        DesdeCacheAsync("noticias", async c => NoticiaWeb.DesdeApi((await api.NoticiasAsync(NumeroNoticias, c).ConfigureAwait(false)).Items), ct);

    /// <summary>
    /// Federaciones autonómicas (sin la FEP) con su web y su bandera, en una sola llamada. Si la API no responde, la lista
    /// de respaldo.
    /// </summary>
    public async Task<IReadOnlyList<FederacionWeb>> FederacionesAsync(CancellationToken ct) =>
        await DesdeCacheAsync<IReadOnlyList<FederacionWeb>>("federaciones", async c =>
            [.. (await api.FederacionesAsync(c).ConfigureAwait(false)).Where(f => f.Id > 0).OrderBy(f => f.Id).Select(FederacionWeb.DesdeApi)],
            ct).ConfigureAwait(false) ?? FederacionWeb.Respaldo;

    /// <summary>
    /// Calendario FEP (año actual y siguiente, en hora de Madrid) e inscripciones abiertas, o <c>null</c> si la API no
    /// responde (la portada avisa entonces de que el calendario no está disponible y usa el bloque de inscripciones escrito a mano). Cuatro
    /// llamadas en paralelo: el calendario y los torneos con la inscripción abierta de cada año.
    /// </summary>
    public Task<CompeticionPortada?> CompeticionAsync(CancellationToken ct) =>
        DesdeCacheAsync("competicion", async c =>
        {
            var hoy = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), Madrid).DateTime);
            var anio = hoy.Year;
            int[] anios = [anio, anio + 1];
            var calendarios = Task.WhenAll(anios.Select(a => api.CalendarioAsync(0, a, c)));
            var torneos = Task.WhenAll(anios.Select(a => api.TorneosConInscripcionAbiertaAsync(0, a, c)));
            await Task.WhenAll(calendarios, torneos).ConfigureAwait(false);
            return CompeticionPortada.Construir(
                CompeticionPortada.PruebasVigentes([.. (await calendarios.ConfigureAwait(false)).Select(k => k.Pruebas)], hoy),
                (await torneos.ConfigureAwait(false)).SelectMany(t => t.Items),
                Madrid, hoy);
        }, ct);

    /// <summary>
    /// Agenda FEP · Eventos: todos los torneos de la FEP de la temporada actual y la siguiente (parejas y ligas por
    /// equipos), o <c>null</c> si la API no responde (la portada deja entonces los carteles de la maqueta). Cuatro
    /// llamadas en paralelo.
    /// </summary>
    public Task<IReadOnlyList<EventoWeb>?> EventosAsync(CancellationToken ct) =>
        DesdeCacheAsync("eventos", async c =>
        {
            var ahora = TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), Madrid);
            int[] anios = [ahora.Year, ahora.Year + 1];
            var paginas = await Task.WhenAll(anios.SelectMany(a => new[] { false, true }.Select(liga => api.TorneosAsync(0, a, liga, c))))
                .ConfigureAwait(false);
            var hoy = DateOnly.FromDateTime(ahora.DateTime);
            var eventos = EventoWeb.Construir(paginas.SelectMany(p => p.Items), hoy, Madrid);
            // Los que empiezan pronto o están en juego: si ya tienen cuadros visibles, el sorteo está hecho; con horarios visibles,
            // la hora del primer partido para la cuenta atrás. Un fallo con un torneo solo le quita ese estado.
            return (IReadOnlyList<EventoWeb>)await Task.WhenAll(eventos.Select(async e =>
            {
                if (e.Hasta < hoy || e.Desde > hoy.AddDays(EventoWeb.DiasSorteo))
                {
                    return e;
                }
                try
                {
                    var cuadros = await api.CuadrosTorneoAsync(e.Id, c).ConfigureAwait(false);
                    return e with { Sorteado = cuadros is { Count: > 0 }, PrimerPartido = EventoWeb.PrimerPartidoDe(cuadros, Madrid) };
                }
                catch (Exception ex) when ((ex is HttpRequestException or JsonException) && !c.IsCancellationRequested)
                {
                    log.LogWarning(ex, "FEP.Api no ha devuelto los cuadros del torneo {Id} para la agenda.", e.Id);
                    return e;
                }
            })).ConfigureAwait(false);
        }, ct);

    /// <summary>
    /// Franjas de patrocinadores por nivel, o <c>null</c> si la API no responde o ningún patrocinador tiene nivel todavía
    /// (la portada pinta entonces las barras de la maqueta).
    /// </summary>
    public async Task<PatrocinadoresPortada?> PatrocinadoresAsync(CancellationToken ct) =>
        await DesdeCacheAsync("patrocinadores", api.PatrocinadoresAsync, ct).ConfigureAwait(false) is { } lista
            ? PatrocinadoresPortada.Construir(lista)
            : null;

    /// <summary>
    /// El último aviso de la web (sección «Avisos» de la web actual), o <c>null</c> si no hay ninguno visible o la API no
    /// responde: la portada sale entonces sin la ventana de avisos.
    /// </summary>
    public async Task<AvisoDto?> UltimoAvisoAsync(CancellationToken ct) =>
        (await DesdeCacheAsync("avisos", api.AvisosAsync, ct).ConfigureAwait(false))?.FirstOrDefault(a => !string.IsNullOrWhiteSpace(a.TextoHtml));

    /// <summary>
    /// Número de cursos de formación con la inscripción abierta, o <c>null</c> si la API no responde (el card de cursos
    /// sale entonces sin el recuadro).
    /// </summary>
    public async Task<int?> CursosAbiertosAsync(CancellationToken ct) =>
        await DesdeCacheAsync("convocatorias", api.ConvocatoriasAsync, ct).ConfigureAwait(false) is { } cursos ? cursos.Count : null;

    /// <summary>
    /// Páginas del menú de la BD para el buscador «¿Qué estás buscando?», o <c>null</c> si la API no responde (el buscador
    /// usa entonces solo los enlaces del menú escrito en la página).
    /// </summary>
    public Task<IReadOnlyList<DestinoBuscador>?> DestinosBuscadorAsync(CancellationToken ct) =>
        DesdeCacheAsync("menu", async c => DestinoBuscador.DesdeMenu(await api.MenuAsync(c).ConfigureAwait(false)), ct);

    private async Task<T?> DesdeCacheAsync<T>(string clave, Func<CancellationToken, Task<T>> cargar, CancellationToken ct)
        where T : class
    {
        if (cache.TryGetValue(clave, out Entrada? guardada) && guardada is not null)
        {
            return (T?)guardada.Valor;
        }

        try
        {
            var valor = await cargar(ct).ConfigureAwait(false);
            cache.Set(clave, new Entrada(valor), DuracionOk);
            return valor;
        }
        catch (Exception ex) when ((ex is HttpRequestException or TaskCanceledException or JsonException) && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al pedir «{Clave}»: se usan los datos de respaldo.", clave);
            cache.Set(clave, new Entrada(null), DuracionFallo);
            return null;
        }
    }

    private sealed record Entrada(object? Valor);
}
