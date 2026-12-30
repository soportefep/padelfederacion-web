using System.Text.Json;
using FEP.Web.Api;
using FEP.Web.Portada;
using Microsoft.Extensions.Caching.Memory;

namespace FEP.Web.Rankings;

/// <summary>Un ranking de la FEP en las estadísticas de un jugador: su puesto y sus torneos.</summary>
/// <param name="Grupo">«Ranking único», «Ranking de menores», «Ranking de veteranos» o «Silla de ruedas».</param>
/// <param name="Puesto">Su puesto ahora; <c>null</c> si ya no tiene puntos.</param>
/// <param name="Torneos">Torneos que ha puntuado en él, el más reciente primero; <c>null</c> si la API no los ha dado.</param>
public sealed record RankingDeJugador(RankingDto Ranking, string Grupo, PuestoRankingDto? Puesto, IReadOnlyList<ResultadoRankingDto>? Torneos);

/// <summary>Lo que enseña la página de estadísticas de un jugador.</summary>
/// <param name="Extra">Ficha, partidos, evolución y torneos por equipos; <c>null</c> si la API aún no los da.</param>
public sealed record EstadisticasJugador(int Licencia, string? Nombre, IReadOnlyList<RankingDeJugador> Rankings, EstadisticasJugadorDto? Extra)
{
    public bool Existe => Rankings.Count > 0 || Extra is not null;
}

/// <summary>
/// Datos de las páginas de rankings y estadísticas, pedidos a FEP.Api con la caché de la portada: 5 minutos si responde;
/// si falla, <c>null</c> durante 30 segundos (la página avisa y enlaza la web actual). Las búsquedas no se guardan.
/// </summary>
public sealed class ContenidoRankings(ClienteFepApi api, IHttpClientFactory clientes, IMemoryCache cache, ILogger<ContenidoRankings> log)
{
    /// <summary>
    /// Espera de las clasificaciones: el ranking único masculino tiene más de 16.000 jugadores y la API puede pasar de los
    /// 3 segundos del resto de la web, con lo que la página decía a ratos que no estaba disponible.
    /// </summary>
    internal static readonly TimeSpan EsperaClasificacion = TimeSpan.FromSeconds(15);

    private ClienteFepApi ApiClasificaciones()
    {
        var http = clientes.CreateClient(ClienteFepApi.Lento);
        http.Timeout = EsperaClasificacion;
        return new ClienteFepApi(http);
    }

    /// <summary>Puestos por página de la clasificación.</summary>
    internal const int PorPagina = 100;

    /// <summary>Rankings de la FEP repartidos en sus pestañas; <c>null</c> si la API no responde.</summary>
    public async Task<IReadOnlyList<SeccionRanking>?> SeccionesAsync(CancellationToken ct) =>
        await TiposAsync(ct).ConfigureAwait(false) is { } tipos ? SeccionesRanking.Construir(tipos) : null;

    private Task<IReadOnlyList<RankingDto>?> TiposAsync(CancellationToken ct) =>
        DesdeCacheAsync<IReadOnlyList<RankingDto>>("rk-tipos-0", c => api.RankingsAsync(0, c), ct);

    /// <summary>
    /// Una página de la clasificación (100 puestos); <c>null</c> si la API no responde. Si el ranking no tiene puestos
    /// calculados (todos a 0, como hoy los de veteranos en la API de producción), la web los ordena por puntos.
    /// </summary>
    public async Task<PaginaDto<PuestoRankingDto>?> ClasificacionAsync(int tipo, int pagina, CancellationToken ct)
    {
        var tal = await DesdeCacheAsync($"rk-clas-{tipo}-{pagina}", c => ApiClasificaciones().ClasificacionAsync(0, tipo, pagina, PorPagina, c), ct)
            .ConfigureAwait(false);
        if (tal is null || !SinPuestos(tal.Items) || await PorPuntosAsync(tipo, ct).ConfigureAwait(false) is not { Count: > 0 } todos)
        {
            return tal;
        }

        return new PaginaDto<PuestoRankingDto>(todos.Count, pagina, PorPagina, [.. todos.Skip((pagina - 1) * PorPagina).Take(PorPagina)]);
    }

    /// <summary>Máximo de puestos que la web ordena por su cuenta (a 200 por petición, 15 peticiones).</summary>
    internal const int MaximoParaOrdenar = 3000;

    private static bool SinPuestos(IReadOnlyList<PuestoRankingDto> puestos) => puestos.Count > 0 && !puestos.Any(p => p.Posicion > 0);

    /// <summary>La clasificación entera ordenada por puntos; vacía si es demasiado grande y <c>null</c> si la API falla.</summary>
    private Task<IReadOnlyList<PuestoRankingDto>?> PorPuntosAsync(int tipo, CancellationToken ct) =>
        DesdeCacheAsync<IReadOnlyList<PuestoRankingDto>>($"rk-orden-{tipo}", async c =>
        {
            var primera = await ApiClasificaciones().ClasificacionAsync(0, tipo, 1, 200, c).ConfigureAwait(false);
            if (primera.Total > MaximoParaOrdenar)
            {
                return (IReadOnlyList<PuestoRankingDto>)[];
            }

            var todos = primera.Items.ToList();
            for (var p = 2; (p - 1) * 200 < primera.Total; p++)
            {
                todos.AddRange((await ApiClasificaciones().ClasificacionAsync(0, tipo, p, 200, c).ConfigureAwait(false)).Items);
            }

            return PorPuntos(todos);
        }, ct);

    /// <summary>
    /// Orden por los puntos del average (a igualdad, por los totales) y puesto como la API: cambia solo cuando cambian
    /// los puntos redondeados, así que los empates lo comparten.
    /// </summary>
    internal static IReadOnlyList<PuestoRankingDto> PorPuntos(IEnumerable<PuestoRankingDto> puestos)
    {
        var lista = puestos.OrderByDescending(p => p.PuntosAverage ?? 0).ThenByDescending(p => p.Puntos ?? 0).ThenBy(p => p.Licencia).ToList();
        var resultado = new List<PuestoRankingDto>(lista.Count);
        long? anteriores = null;
        var posicion = 0;
        for (var i = 0; i < lista.Count; i++)
        {
            var puntos = (long)Math.Round(lista[i].PuntosAverage ?? 0, MidpointRounding.ToEven);
            if (puntos != anteriores)
            {
                posicion = i + 1;
                anteriores = puntos;
            }

            resultado.Add(lista[i] with { Posicion = posicion });
        }

        return resultado;
    }

    /// <summary>Jugadores de un ranking por nombre o licencia, con su puesto real; <c>null</c> si la API no responde.</summary>
    public async Task<IReadOnlyList<PuestoRankingDto>?> BuscarAsync(int tipo, string? texto, int? licencia, CancellationToken ct)
    {
        try
        {
            var items = (await ApiClasificaciones().BuscarEnRankingAsync(0, tipo, texto, licencia, ct).ConfigureAwait(false)).Items;
            if (SinPuestos(items) && await PorPuntosAsync(tipo, ct).ConfigureAwait(false) is { Count: > 0 } todos)
            {
                var puesto = todos.GroupBy(p => p.Licencia).ToDictionary(g => g.Key, g => g.First().Posicion);
                return [.. items.Select(p => p with { Posicion = puesto.GetValueOrDefault(p.Licencia) }).OrderBy(p => p.Posicion ?? int.MaxValue)];
            }

            return items;
        }
        catch (Exception ex) when (EsFalloApi(ex) && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido a la búsqueda en el ranking {Tipo}.", tipo);
            return null;
        }
    }

    /// <summary>
    /// Estadísticas de un jugador: sus rankings de la FEP con su puesto y sus torneos, y (si la API los tiene) su ficha,
    /// partidos, evolución y torneos por equipos. <c>null</c> si la API no responde.
    /// </summary>
    public Task<EstadisticasJugador?> EstadisticasAsync(int licencia, CancellationToken ct) =>
        // Si falta algo (la ficha, un puesto o los torneos: la API falló a medias), se guarda poco, como un fallo.
        DesdeCacheAsync($"rk-est-{licencia}", c => CargarEstadisticasAsync(licencia, c), ct,
            e => e.Extra is not null && e.Rankings.All(r => r.Puesto is not null && r.Torneos is not null));

    private async Task<EstadisticasJugador> CargarEstadisticasAsync(int licencia, CancellationToken ct)
    {
        var extraTarea = ExtraAsync(licencia, ct);
        var tipos = await TiposAsync(ct).ConfigureAwait(false) ?? [];
        var visibles = tipos.Select(t => t.Tipo).ToHashSet();
        var suyos = (await api.RankingsDeJugadorAsync(licencia, ct).ConfigureAwait(false))
            .Where(r => r.Federacion == 0 && visibles.Contains(r.Tipo))
            // Los datos completos del ranking (fecha de actualización, PDF…) vienen en la lista de tipos.
            .Select(r => tipos.First(t => t.Tipo == r.Tipo))
            .OrderBy(r => OrdenGrupo(SeccionesRanking.SeccionDe(r))).ThenBy(r => r.Tipo)
            .ToList();

        var rankings = await Task.WhenAll(suyos.Select(async r =>
        {
            var puesto = BuscarAsync(r.Tipo, null, licencia, ct);
            var torneos = HistorialAsync(r.Tipo, licencia, ct);
            return new RankingDeJugador(r, Grupo(r), (await puesto.ConfigureAwait(false))?.FirstOrDefault(), await torneos.ConfigureAwait(false));
        })).ConfigureAwait(false);

        var extra = await extraTarea.ConfigureAwait(false);
        var nombre = extra?.Jugador ?? rankings.Select(r => r.Puesto?.Jugador).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));
        return new(licencia, nombre, rankings, extra);
    }

    private async Task<IReadOnlyList<ResultadoRankingDto>?> HistorialAsync(int tipo, int licencia, CancellationToken ct)
    {
        try
        {
            return await api.HistorialRankingAsync(0, tipo, licencia, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (EsFalloApi(ex) && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha dado los torneos de {Licencia} en el ranking {Tipo}.", licencia, tipo);
            return null;
        }
    }

    /// <summary>Lo que solo da el endpoint de estadísticas; si falla o aún no existe, la página sale sin esos bloques.</summary>
    private async Task<EstadisticasJugadorDto?> ExtraAsync(int licencia, CancellationToken ct)
    {
        try
        {
            return await api.EstadisticasJugadorAsync(licencia, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (EsFalloApi(ex) && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha dado las estadísticas de {Licencia}.", licencia);
            return null;
        }
    }

    internal static string Grupo(RankingDto r) => SeccionesRanking.SeccionDe(r) switch
    {
        "absoluto" => "Ranking único",
        "menores" => "Ranking de menores",
        "veteranos" => "Ranking de veteranos",
        "silla" => "Silla de ruedas",
        _ => "Ranking",
    };

    private static int OrdenGrupo(string? seccion) => Array.FindIndex(SeccionesRanking.Orden, s => s.Clave == seccion) is var i and >= 0 ? i : 99;

    private static bool EsFalloApi(Exception ex) => ex is HttpRequestException or TaskCanceledException or JsonException;

    private async Task<T?> DesdeCacheAsync<T>(string clave, Func<CancellationToken, Task<T>> cargar, CancellationToken ct, Func<T, bool>? completo = null)
        where T : class
    {
        if (cache.TryGetValue(clave, out Entrada? guardada) && guardada is not null)
        {
            return (T?)guardada.Valor;
        }

        try
        {
            var valor = await cargar(ct).ConfigureAwait(false);
            cache.Set(clave, new Entrada(valor), completo is null || completo(valor) ? ContenidoPortada.DuracionOk : ContenidoPortada.DuracionFallo);
            return valor;
        }
        catch (Exception ex) when (EsFalloApi(ex) && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al pedir «{Clave}».", clave);
            cache.Set(clave, new Entrada(null), ContenidoPortada.DuracionFallo);
            return null;
        }
    }

    private sealed record Entrada(object? Valor);
}
