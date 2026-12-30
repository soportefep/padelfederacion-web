using System.Text.Json;
using FEP.Web.Api;
using FEP.Web.Portada;
using Microsoft.Extensions.Caching.Memory;

namespace FEP.Web.Competicion;

/// <summary>
/// Datos de las páginas de competición (calendario, campeonatos y ficha de torneo), pedidos a FEP.Api con la misma
/// caché que la portada: 5 minutos si responde; si falla, <c>null</c> durante 30 segundos (la página enseña entonces un
/// aviso con el enlace a la web actual).
/// </summary>
public sealed class ContenidoCompeticion(
    ClienteFepApi api, IHttpClientFactory clientes, IMemoryCache cache, ILogger<ContenidoCompeticion> log, TimeProvider reloj)
{
    /// <summary>Los inscritos se guardan más tiempo: la API tarda en darlos y cambian poco.</summary>
    internal static readonly TimeSpan DuracionInscritos = TimeSpan.FromMinutes(15);

    internal static readonly TimeZoneInfo Madrid = ContenidoPortada.ZonaMadrid();

    /// <summary>Hoy y ahora en Madrid.</summary>
    internal DateTimeOffset Ahora => TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), Madrid);

    /// <summary>Años con pruebas en el calendario de la FEP, del más reciente; <c>null</c> si la API no responde.</summary>
    public Task<IReadOnlyList<int>?> AniosAsync(CancellationToken ct) =>
        DesdeCacheAsync("comp-anios", c => api.AniosCalendarioAsync(0, c), ct);

    /// <summary>Calendario de la FEP de un año; <c>null</c> si la API no responde.</summary>
    public Task<CalendarioDto?> CalendarioAsync(int anio, CancellationToken ct) =>
        DesdeCacheAsync($"comp-cal-{anio}", c => api.CalendarioAsync(0, anio, c), ct);

    /// <summary>Años con pruebas en el calendario de una federación territorial; <c>null</c> si la API no responde.</summary>
    public Task<IReadOnlyList<int>?> AniosAsync(int federacion, CancellationToken ct) =>
        federacion == 0 ? AniosAsync(ct) : DesdeCacheAsync($"comp-anios-{federacion}", c => api.AniosCalendarioAsync(federacion, c), ct);

    /// <summary>Calendario de una federación (0 = FEP) y un año; <c>null</c> si la API no responde.</summary>
    /// <remarks>Las federaciones llevan también sus puntuables de menores (<see cref="PuntuablesMenores"/>), estén o no en la gestión.</remarks>
    public async Task<CalendarioDto?> CalendarioAsync(int federacion, int anio, CancellationToken ct) =>
        federacion == 0 ? await CalendarioAsync(anio, ct).ConfigureAwait(false)
        : await DesdeCacheAsync($"comp-cal-{federacion}-{anio}", c => api.CalendarioAsync(federacion, anio, c), ct).ConfigureAwait(false) is { } cal
            ? PuntuablesMenores.Unir(cal, federacion, anio) : null;

    /// <summary>Federaciones territoriales (sin la FEP), por nombre; <c>null</c> si la API no responde.</summary>
    public async Task<IReadOnlyList<FederacionDto>?> FederacionesAsync(CancellationToken ct) =>
        await DesdeCacheAsync<IReadOnlyList<FederacionDto>>("comp-federaciones", async c =>
            [.. (await api.FederacionesAsync(c).ConfigureAwait(false)).Where(f => f.Id > 0)
                .OrderBy(f => Federaciones.NombreCorto(f), StringComparer.Create(Formato.Es, ignoreCase: true))], ct).ConfigureAwait(false);

    /// <summary>
    /// Calendarios de todas las federaciones territoriales de un año, pedidos a la vez (cada uno con su caché). Las que no
    /// responden quedan fuera y se cuentan en <c>SinRespuesta</c>; <c>null</c> si no llega ni la lista de federaciones.
    /// </summary>
    public async Task<CalendariosTerritoriales?> CalendariosTerritorialesAsync(int anio, CancellationToken ct)
    {
        if (await FederacionesAsync(ct).ConfigureAwait(false) is not { } feds)
        {
            return null;
        }
        var calendarios = await Task.WhenAll(feds.Select(f => CalendarioAsync(f.Id, anio, ct))).ConfigureAwait(false);
        var ok = feds.Zip(calendarios).Where(x => x.Second is not null).Select(x => (x.First, x.Second!)).ToList();
        return new(anio, ok, feds.Count - ok.Count);
    }

    /// <summary>Años con pruebas en algún calendario territorial, del más reciente; vacío si la API no responde.</summary>
    public async Task<IReadOnlyList<int>> AniosTerritorialesAsync(CancellationToken ct)
    {
        if (await FederacionesAsync(ct).ConfigureAwait(false) is not { } feds)
        {
            return [];
        }
        var anios = await Task.WhenAll(feds.Select(f => AniosAsync(f.Id, ct))).ConfigureAwait(false);
        return [.. anios.Where(a => a is not null).SelectMany(a => a!).Distinct().OrderDescending()];
    }

    /// <summary>
    /// Pruebas del circuito de menores de una temporada con normas propias (<see cref="TemporadaMenores"/>), de los calendarios de
    /// la FEP y de las federaciones. Con <paramref name="territoriales"/> a <c>false</c>, solo las nacionales. Si algo no llega, sale lo demás.
    /// </summary>
    internal async Task<PruebasMenores> PruebasMenoresAsync(TemporadaMenores norma, bool territoriales, CancellationToken ct)
    {
        var fep = CalendarioAsync(norma.Anio, ct);
        var torneos = TorneosAsync(norma.Anio, ct);
        var feds = territoriales ? CalendariosTerritorialesAsync(norma.Anio, ct) : Task.FromResult<CalendariosTerritoriales?>(null);
        return PruebasMenores.Construir(norma, await fep.ConfigureAwait(false), await feds.ConfigureAwait(false), await torneos.ConfigureAwait(false));
    }

    /// <summary>
    /// Torneos de la FEP de una temporada como en Campeonatos.asp: los de parejas, los de equipos y las ligas de los dos tipos (la API las da aparte);
    /// <c>null</c> si la API no responde.
    /// </summary>
    public Task<IReadOnlyList<TorneoResumenDto>?> TorneosAsync(int anio, CancellationToken ct) =>
        DesdeCacheAsync<IReadOnlyList<TorneoResumenDto>>($"comp-torneos-{anio}", async c =>
        {
            var paginas = await Task.WhenAll(
                api.TorneosAsync(0, anio, liga: false, c), api.TorneosAsync(0, anio, liga: true, c),
                api.TorneosAsync(0, anio, liga: true, c, tipo: "PAREJAS")).ConfigureAwait(false);
            // Una API anterior no mira el tipo en las ligas y repite las de equipos.
            return [.. paginas.SelectMany(p => p.Items).DistinctBy(t => t.Id)];
        }, ct);

    /// <summary>Histórico de los torneos de empresas, de todos los años; <c>null</c> si la API no responde.</summary>
    public Task<IReadOnlyList<TorneoResumenDto>?> TorneosEmpresasAsync(CancellationToken ct) =>
        DesdeCacheAsync("comp-torneos-empresas", api.TorneosEmpresasAsync, ct);

    /// <summary>Torneos del Programa Impulso, de todos los años; <c>null</c> si la API no responde.</summary>
    public Task<IReadOnlyList<TorneoResumenDto>?> TorneosImpulsoAsync(CancellationToken ct) =>
        DesdeCacheAsync("comp-torneos-impulso", api.TorneosImpulsoAsync, ct);

    /// <summary>Galerías de una página; <c>null</c> si la API no responde.</summary>
    public Task<PaginaDto<GaleriaDto>?> GaleriasAsync(int? anio, string? categoria, int pagina, int limite, CancellationToken ct) =>
        DesdeCacheAsync($"mm-galerias-{anio}-{categoria}-{pagina}-{limite}", c => api.GaleriasAsync(anio, categoria, pagina, limite, c), ct);

    /// <summary>Últimas noticias del circuito de menores; <c>null</c> si la API no responde.</summary>
    public Task<PaginaDto<NoticiaResumenDto>?> NoticiasCircuitoAsync(int limite, CancellationToken ct) =>
        DesdeCacheAsync($"mm-noticias-menores-{limite}", c => api.ListadoNoticiasAsync(null, null, null, null, 1, limite, c, "menores"), ct);

    /// <summary>Años con galerías; <c>null</c> si la API no responde.</summary>
    public Task<IReadOnlyList<int>?> AniosGaleriasAsync(CancellationToken ct) => DesdeCacheAsync("mm-anios", api.AniosGaleriasAsync, ct);

    /// <summary>
    /// Ficha de un torneo. <see cref="ResultadoFicha.NoExiste"/> si la API dice que no existe; <see cref="ResultadoFicha.Error"/>
    /// si no responde o falla.
    /// </summary>
    public async Task<(TorneoDetalleDto? Torneo, ResultadoFicha Resultado)> TorneoAsync(int id, CancellationToken ct)
    {
        var clave = $"comp-torneo-{id}";
        if (cache.TryGetValue(clave, out (TorneoDetalleDto?, ResultadoFicha) guardado))
        {
            return guardado;
        }

        (TorneoDetalleDto?, ResultadoFicha) r;
        try
        {
            var torneo = await api.TorneoAsync(id, ct).ConfigureAwait(false);
            r = (torneo, torneo is null ? ResultadoFicha.NoExiste : ResultadoFicha.Ok);
            cache.Set(clave, r, ContenidoPortada.DuracionOk);
        }
        catch (Exception ex) when ((ex is HttpRequestException or TaskCanceledException or JsonException) && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha devuelto la ficha del torneo {Id}.", id);
            r = (null, ResultadoFicha.Error);
            cache.Set(clave, r, ContenidoPortada.DuracionFallo);
        }
        return r;
    }

    /// <summary>Cómo se llama dar de alta un club en ese torneo (con o sin preinscripción).</summary>
    public async Task<AltaClub> AltaClubAsync(int? id, CancellationToken ct) =>
        AltaClub.De(id is > 0 ? (await TorneoAsync(id.Value, ct).ConfigureAwait(false)).Torneo : null);

    /// <summary>Inscritos de un torneo, por categoría (sin datos personales).</summary>
    /// <remarks>Con el cliente de espera larga: la ficha no lo espera, lo pide el navegador aparte (ver <see cref="InscritosEnCache"/>).</remarks>
    public Task<(InscritosTorneoDto? Valor, ResultadoFicha Resultado)> InscritosAsync(int id, CancellationToken ct) =>
        ConResultadoAsync($"comp-insc-{id}", c => new ClienteFepApi(clientes.CreateClient(ClienteFepApi.Lento)).InscritosTorneoAsync(id, c), ct, DuracionInscritos);

    /// <summary>Olvida los inscritos del torneo (se acaba de eliminar una inscripción): la próxima vez se piden a la API.</summary>
    public void OlvidarInscritos(int id) => cache.Remove($"comp-insc-{id}");

    /// <summary>Olvida los equipos inscritos del torneo (se acaba de eliminar uno): la próxima vez se piden a la API.</summary>
    public void OlvidarEquipos(int id) => cache.Remove($"comp-equipos-{id}");

    /// <summary>Olvida las listas del torneo donde se ve quién ha firmado (se acaban de firmar unas autorizaciones).</summary>
    public void OlvidarFirmas(int id)
    {
        OlvidarInscritos(id);
        OlvidarEquipos(id);
        cache.Remove($"comp-torneo-{id}");   // los juez-árbitros salen en la ficha
    }

    /// <summary>Los inscritos si ya están en caché (la ficha los pinta directamente); si no, <c>null</c> y se piden aparte.</summary>
    public (InscritosTorneoDto? Valor, ResultadoFicha Resultado)? InscritosEnCache(int id) =>
        cache.TryGetValue($"comp-insc-{id}", out (InscritosTorneoDto?, ResultadoFicha) guardado) ? guardado : null;

    /// <summary>Equipos inscritos de un torneo por equipos, por género y categoría (sin capitán ni contacto).</summary>
    /// <remarks>Como <see cref="InscritosAsync"/>: con el cliente de espera larga y pedidos aparte por el navegador.</remarks>
    public Task<(EquiposInscritosDto? Valor, ResultadoFicha Resultado)> EquiposAsync(int id, CancellationToken ct) =>
        ConResultadoAsync($"comp-equipos-{id}", c => new ClienteFepApi(clientes.CreateClient(ClienteFepApi.Lento)).EquiposTorneoAsync(id, c), ct, DuracionInscritos);

    /// <summary>Los equipos inscritos si ya están en caché; si no, <c>null</c> y se piden aparte.</summary>
    public (EquiposInscritosDto? Valor, ResultadoFicha Resultado)? EquiposEnCache(int id) =>
        cache.TryGetValue($"comp-equipos-{id}", out (EquiposInscritosDto?, ResultadoFicha) guardado) ? guardado : null;

    /// <summary>Cuadros de un torneo con sus partidos, horarios y resultados.</summary>
    public Task<(IReadOnlyList<CuadroDto>? Valor, ResultadoFicha Resultado)> CuadrosAsync(int id, CancellationToken ct) =>
        ConResultadoAsync($"comp-cuadros-{id}", c => api.CuadrosTorneoAsync(id, c), ct);

    /// <summary>Provincias por nombre; <c>null</c> si la API no responde.</summary>
    public async Task<IReadOnlyList<ProvinciaDto>?> ProvinciasAsync(CancellationToken ct) =>
        await DesdeCacheAsync<IReadOnlyList<ProvinciaDto>>("provincias", async c =>
            [.. (await api.ProvinciasAsync(c).ConfigureAwait(false)).Where(p => p.Id > 0)
                .OrderBy(p => p.Nombre, StringComparer.Create(Formato.Es, ignoreCase: true))], ct).ConfigureAwait(false);

    /// <summary>Una página del buscador de clubes; <c>null</c> si la API no responde.</summary>
    public Task<PaginaDto<ClubResumenDto>?> BuscarClubesAsync(int? federacion, int? provincia, string? texto, int pagina, int limite, CancellationToken ct) =>
        DesdeCacheAsync($"clubes-{federacion}-{provincia}-{texto?.Trim().ToUpperInvariant()}-{pagina}-{limite}",
            c => api.BuscarClubesAsync(federacion, provincia, texto, pagina, limite, c), ct);

    /// <summary>Documentos de una categoría de normativa; <c>null</c> si la API no responde.</summary>
    public Task<DocumentosCategoriaDto?> DocumentosAsync(string categoria, CancellationToken ct) =>
        DesdeCacheAsync($"docs-{categoria}", c => api.DocumentosAsync(categoria, c), ct);

    /// <summary>Una página de circulares; <c>null</c> si la API no responde.</summary>
    public Task<PaginaDto<CircularDto>?> CircularesAsync(int? anio, int? mes, string? texto, int pagina, int limite, CancellationToken ct) =>
        DesdeCacheAsync($"circulares-{anio}-{mes}-{texto?.Trim().ToUpperInvariant()}-{pagina}-{limite}",
            c => api.CircularesAsync(anio, mes, texto, pagina, limite, c), ct);

    /// <summary>Años con circulares; <c>null</c> si la API no responde.</summary>
    public Task<IReadOnlyList<int>?> AniosCircularesAsync(CancellationToken ct) =>
        DesdeCacheAsync("circulares-anios", c => api.AniosCircularesAsync(c), ct);

    /// <summary>Ficha de un club: contacto, situación, pistas y servicios.</summary>
    public Task<(ClubDetalleDto? Valor, ResultadoFicha Resultado)> ClubAsync(string id, CancellationToken ct) =>
        ConResultadoAsync($"club-{id}", c => api.ClubAsync(id, c), ct);

    /// <summary>Ficha de una federación (0 = FEP): presidencia, dirección y contacto.</summary>
    public Task<(FederacionDetalleDto? Valor, ResultadoFicha Resultado)> FichaFederacionAsync(int id, CancellationToken ct) =>
        ConResultadoAsync($"fed-ficha-{id}", c => api.FichaFederacionAsync(id, c), ct);

    /// <summary>
    /// Licencias y clubes del año de una federación (0 = toda España). Son recuentos sobre todas las licencias: con el
    /// cliente de espera larga y guardados 15 minutos.
    /// </summary>
    public Task<(EstadisticasFederacionDto? Valor, ResultadoFicha Resultado)> EstadisticasFederacionAsync(int id, CancellationToken ct) =>
        ConResultadoAsync($"fed-est-{id}", c => new ClienteFepApi(clientes.CreateClient(ClienteFepApi.Lento)).EstadisticasFederacionAsync(id, c), ct, DuracionInscritos);

    /// <summary>
    /// Pide algo de un torneo y dice qué pasó: <see cref="ResultadoFicha.NoExiste"/> con un 404 (la API aún no tiene
    /// ese endpoint o el torneo no es visible), <see cref="ResultadoFicha.Error"/> si falla. Con caché como el resto.
    /// </summary>
    private async Task<(T? Valor, ResultadoFicha Resultado)> ConResultadoAsync<T>(
        string clave, Func<CancellationToken, Task<T?>> cargar, CancellationToken ct, TimeSpan? duracionOk = null)
        where T : class
    {
        if (cache.TryGetValue(clave, out (T?, ResultadoFicha) guardado))
        {
            return guardado;
        }

        (T?, ResultadoFicha) r;
        try
        {
            var valor = await cargar(ct).ConfigureAwait(false);
            r = (valor, valor is null ? ResultadoFicha.NoExiste : ResultadoFicha.Ok);
            cache.Set(clave, r, duracionOk ?? ContenidoPortada.DuracionOk);
        }
        catch (Exception ex) when ((ex is HttpRequestException or TaskCanceledException or JsonException) && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al pedir «{Clave}».", clave);
            r = (null, ResultadoFicha.Error);
            cache.Set(clave, r, ContenidoPortada.DuracionFallo);
        }
        return r;
    }

    /// <summary>
    /// Resumen de un torneo buscado en los listados de la temporada actual, la siguiente y la anterior (ya en caché casi
    /// siempre): sirve para pintar la cabecera de la ficha cuando la API no la da.
    /// </summary>
    public async Task<TorneoResumenDto?> BuscarResumenAsync(int id, CancellationToken ct)
    {
        var anio = Ahora.Year;
        foreach (var a in new[] { anio, anio + 1, anio - 1 })
        {
            if ((await TorneosAsync(a, ct).ConfigureAwait(false))?.FirstOrDefault(t => t.Id == id) is { } t)
            {
                return t;
            }
        }
        return null;
    }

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
            cache.Set(clave, new Entrada(valor), ContenidoPortada.DuracionOk);
            return valor;
        }
        catch (Exception ex) when ((ex is HttpRequestException or TaskCanceledException or JsonException) && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al pedir «{Clave}».", clave);
            cache.Set(clave, new Entrada(null), ContenidoPortada.DuracionFallo);
            return null;
        }
    }

    private sealed record Entrada(object? Valor);
}

/// <summary>Calendarios de un año de las federaciones territoriales que han respondido.</summary>
/// <param name="SinRespuesta">Federaciones cuyo calendario no ha llegado (la página lo avisa).</param>
public sealed record CalendariosTerritoriales(int Anio, IReadOnlyList<(FederacionDto Federacion, CalendarioDto Calendario)> Calendarios, int SinRespuesta);

/// <summary>Qué pasó al pedir la ficha de un torneo.</summary>
public enum ResultadoFicha
{
    /// <summary>La API la ha dado.</summary>
    Ok,

    /// <summary>La API dice que no existe o no es visible (404).</summary>
    NoExiste,

    /// <summary>La API no responde o falla.</summary>
    Error,
}
