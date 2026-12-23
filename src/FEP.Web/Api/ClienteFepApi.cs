using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;

namespace FEP.Web.Api;

/// <summary>
/// Cliente de la superficie pública de FEP.Api (<c>/api/v1</c>). Solo lectura.
/// Lanza <see cref="HttpRequestException"/> si la API responde con error y <see cref="TaskCanceledException"/> si tarda
/// más de lo configurado; quien lo usa decide qué pintar entonces.
/// </summary>
public sealed class ClienteFepApi(HttpClient http)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Cliente con el tiempo de espera largo (<see cref="OpcionesFepApi.TiempoInscritosSegundos"/>) para los inscritos.</summary>
    public const string Lento = "FepApiLento";

    /// <summary>Últimas noticias publicadas (<c>GET /api/v1/contenidos/noticias</c>), de la más reciente a la más antigua.</summary>
    public Task<PaginaDto<NoticiaResumenDto>> NoticiasAsync(int limite, CancellationToken ct) =>
        GetAsync<PaginaDto<NoticiaResumenDto>>(
            string.Create(CultureInfo.InvariantCulture, $"api/v1/contenidos/noticias?pagina=1&limite={limite}"), ct);

    /// <summary>
    /// Listado de noticias (<c>GET /api/v1/contenidos/noticias</c>) con los filtros de la página de noticias: texto a buscar
    /// (<c>q</c>), año, mes y temática (<c>etiqueta</c>), de la más reciente a la más antigua.
    /// </summary>
    public Task<PaginaDto<NoticiaResumenDto>> ListadoNoticiasAsync(
        string? texto, int? anio, int? mes, string? etiqueta, int pagina, int limite, CancellationToken ct, string? seccion = null)
    {
        var ruta = new System.Text.StringBuilder(string.Create(CultureInfo.InvariantCulture, $"api/v1/contenidos/noticias?pagina={pagina}&limite={limite}"));
        if (!string.IsNullOrWhiteSpace(texto)) { ruta.Append("&q=").Append(Uri.EscapeDataString(texto.Trim())); }
        if (anio is { } a) { ruta.Append(CultureInfo.InvariantCulture, $"&anio={a}"); }
        if (mes is { } m) { ruta.Append(CultureInfo.InvariantCulture, $"&mes={m}"); }
        if (!string.IsNullOrWhiteSpace(etiqueta)) { ruta.Append("&etiqueta=").Append(Uri.EscapeDataString(etiqueta.Trim())); }
        if (seccion is not null) { ruta.Append("&seccion=").Append(Uri.EscapeDataString(seccion)); }
        return GetAsync<PaginaDto<NoticiaResumenDto>>(ruta.ToString(), ct);
    }

    /// <summary>Años con noticias, del más reciente al más antiguo (<c>GET /api/v1/contenidos/noticias/anios</c>).</summary>
    public async Task<IReadOnlyList<int>> AniosNoticiasAsync(CancellationToken ct, string? seccion = null) =>
        await GetAsync<List<int>>("api/v1/contenidos/noticias/anios" + (seccion is null ? null : "?seccion=" + Uri.EscapeDataString(seccion)), ct).ConfigureAwait(false);

    /// <summary>Temáticas de las noticias (<c>GET /api/v1/contenidos/noticias/etiquetas</c>).</summary>
    public async Task<IReadOnlyList<string>> EtiquetasNoticiasAsync(CancellationToken ct) =>
        await GetAsync<List<string>>("api/v1/contenidos/noticias/etiquetas", ct).ConfigureAwait(false);

    /// <summary>Una noticia publicada (<c>GET /api/v1/contenidos/noticias/{id}</c>); <c>null</c> si no existe o no se ve (404).</summary>
    public Task<NoticiaDto?> NoticiaAsync(int id, CancellationToken ct) =>
        GetONullAsync<NoticiaDto>(string.Create(CultureInfo.InvariantCulture, $"api/v1/contenidos/noticias/{id}"), ct);

    /// <summary>Federaciones con su web y su bandera, por identificador (<c>GET /api/v1/federacion/federaciones</c>).</summary>
    public async Task<IReadOnlyList<FederacionDto>> FederacionesAsync(CancellationToken ct) =>
        await GetAsync<List<FederacionDto>>("api/v1/federacion/federaciones", ct).ConfigureAwait(false);

    /// <summary>Provincias (<c>GET /api/v1/territorios/provincias</c>).</summary>
    public async Task<IReadOnlyList<ProvinciaDto>> ProvinciasAsync(CancellationToken ct) =>
        await GetAsync<List<ProvinciaDto>>("api/v1/territorios/provincias", ct).ConfigureAwait(false);

    /// <summary>
    /// Clubes con la afiliación en vigor, por federación, provincia y texto del nombre (<c>GET /api/v1/clubes</c>);
    /// una página de <paramref name="limite"/>.
    /// </summary>
    public Task<PaginaDto<ClubResumenDto>> BuscarClubesAsync(
        int? federacion, int? provincia, string? texto, int pagina, int limite, CancellationToken ct)
    {
        var q = new List<string> { string.Create(CultureInfo.InvariantCulture, $"pagina={pagina}&limite={limite}&renovados=true") };
        if (federacion is { } f)
        {
            q.Add(string.Create(CultureInfo.InvariantCulture, $"federacion={f}"));
        }
        if (provincia is { } p)
        {
            q.Add(string.Create(CultureInfo.InvariantCulture, $"provincia={p}"));
        }
        if (!string.IsNullOrWhiteSpace(texto))
        {
            q.Add("texto=" + Uri.EscapeDataString(texto.Trim()));
        }
        return GetAsync<PaginaDto<ClubResumenDto>>("api/v1/clubes?" + string.Join('&', q), ct);
    }

    /// <summary>Documentos de una categoría de normativa (<c>GET /api/v1/contenidos/documentos?categoria=</c>).</summary>
    public Task<DocumentosCategoriaDto> DocumentosAsync(string categoria, CancellationToken ct) =>
        GetAsync<DocumentosCategoriaDto>("api/v1/contenidos/documentos?categoria=" + Uri.EscapeDataString(categoria), ct);

    /// <summary>Una página de circulares, de la más reciente a la más antigua (<c>GET /api/v1/contenidos/circulares</c>).</summary>
    public Task<PaginaDto<CircularDto>> CircularesAsync(int? anio, int? mes, string? texto, int pagina, int limite, CancellationToken ct)
    {
        var q = new List<string> { string.Create(CultureInfo.InvariantCulture, $"pagina={pagina}&limite={limite}") };
        if (anio is { } a)
        {
            q.Add(string.Create(CultureInfo.InvariantCulture, $"anio={a}"));
        }
        if (mes is { } m)
        {
            q.Add(string.Create(CultureInfo.InvariantCulture, $"mes={m}"));
        }
        if (!string.IsNullOrWhiteSpace(texto))
        {
            q.Add("texto=" + Uri.EscapeDataString(texto.Trim()));
        }
        return GetAsync<PaginaDto<CircularDto>>("api/v1/contenidos/circulares?" + string.Join('&', q), ct);
    }

    /// <summary>Años con circulares (<c>GET /api/v1/contenidos/circulares/anios</c>).</summary>
    public async Task<IReadOnlyList<int>> AniosCircularesAsync(CancellationToken ct) =>
        await GetAsync<List<int>>("api/v1/contenidos/circulares/anios", ct).ConfigureAwait(false);

    /// <summary>Ficha de un club (<c>GET /api/v1/clubes/{id}</c>); <c>null</c> si no existe o no está activo (404).</summary>
    public Task<ClubDetalleDto?> ClubAsync(string id, CancellationToken ct) =>
        GetONullAsync<ClubDetalleDto>("api/v1/clubes/" + Uri.EscapeDataString(id), ct);

    /// <summary>Ficha de una federación, 0 = FEP (<c>GET /api/v1/federacion/federaciones/{id}</c>); <c>null</c> si no existe (404).</summary>
    public Task<FederacionDetalleDto?> FichaFederacionAsync(int id, CancellationToken ct) =>
        GetONullAsync<FederacionDetalleDto>(string.Create(CultureInfo.InvariantCulture, $"api/v1/federacion/federaciones/{id}"), ct);

    /// <summary>
    /// Licencias y clubes del año de una federación, 0 = toda España (<c>GET /api/v1/federacion/federaciones/{id}/estadisticas</c>);
    /// <c>null</c> si no existe (404).
    /// </summary>
    public Task<EstadisticasFederacionDto?> EstadisticasFederacionAsync(int id, CancellationToken ct) =>
        GetONullAsync<EstadisticasFederacionDto>(
            string.Create(CultureInfo.InvariantCulture, $"api/v1/federacion/federaciones/{id}/estadisticas"), ct);

    /// <summary>Calendario de una federación y un año (<c>GET /api/v1/competicion/calendario</c>).</summary>
    public Task<CalendarioDto> CalendarioAsync(int federacion, int anio, CancellationToken ct) =>
        GetAsync<CalendarioDto>(
            string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/calendario?federacion={federacion}&anio={anio}"), ct);

    /// <summary>Años con pruebas visibles en el calendario de una federación, del más reciente (<c>GET /api/v1/competicion/calendario/anios</c>).</summary>
    public async Task<IReadOnlyList<int>> AniosCalendarioAsync(int federacion, CancellationToken ct) =>
        await GetAsync<List<int>>(
            string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/calendario/anios?federacion={federacion}"), ct).ConfigureAwait(false);

    /// <summary>
    /// Ficha de un torneo (<c>GET /api/v1/competicion/torneos/{id}</c>); <c>null</c> si no existe o no es visible (404).
    /// </summary>
    public async Task<TorneoDetalleDto?> TorneoAsync(int id, CancellationToken ct)
    {
        using var respuesta = await http.GetAsync(
            new Uri(string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/torneos/{id}"), UriKind.Relative), ct).ConfigureAwait(false);
        if (respuesta.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<TorneoDetalleDto>(Json, ct).ConfigureAwait(false)
            ?? throw new HttpRequestException("La API devolvió una respuesta vacía en la ficha del torneo.");
    }

    /// <summary>Inscritos de un torneo (<c>GET /api/v1/competicion/torneos/{id}/inscritos</c>); <c>null</c> si no existe (404).</summary>
    public Task<InscritosTorneoDto?> InscritosTorneoAsync(int id, CancellationToken ct) =>
        GetONullAsync<InscritosTorneoDto>(string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/torneos/{id}/inscritos"), ct);

    /// <summary>Equipos inscritos en un torneo por equipos (<c>GET /api/v1/competicion/torneos/{id}/equipos</c>); <c>null</c> si no existe (404).</summary>
    public Task<EquiposInscritosDto?> EquiposTorneoAsync(int id, CancellationToken ct) =>
        GetONullAsync<EquiposInscritosDto>(string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/torneos/{id}/equipos"), ct);

    /// <summary>Cuadros de un torneo con sus partidos (<c>GET /api/v1/competicion/torneos/{id}/cuadros</c>); <c>null</c> si no existe (404).</summary>
    public async Task<IReadOnlyList<CuadroDto>?> CuadrosTorneoAsync(int id, CancellationToken ct) =>
        await GetONullAsync<List<CuadroDto>>(string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/torneos/{id}/cuadros"), ct).ConfigureAwait(false);

    /// <summary>GET que devuelve <c>null</c> con un 404 y lanza con cualquier otro error.</summary>
    private async Task<T?> GetONullAsync<T>(string ruta, CancellationToken ct) where T : class
    {
        using var respuesta = await http.GetAsync(new Uri(ruta, UriKind.Relative), ct).ConfigureAwait(false);
        if (respuesta.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<T>(Json, ct).ConfigureAwait(false)
            ?? throw new HttpRequestException($"La API devolvió una respuesta vacía en «{ruta}».");
    }

    /// <summary>
    /// Torneos de una temporada con la inscripción abierta ahora, el que cierra antes primero
    /// (<c>GET /api/v1/competicion/torneos?inscripcion=abierta</c>).
    /// </summary>
    public Task<PaginaDto<TorneoResumenDto>> TorneosConInscripcionAbiertaAsync(int federacion, int temporada, CancellationToken ct) =>
        GetAsync<PaginaDto<TorneoResumenDto>>(string.Create(CultureInfo.InvariantCulture,
            $"api/v1/competicion/torneos?federacion={federacion}&temporada={temporada}&inscripcion=abierta&limite=100"), ct);

    /// <summary>
    /// Torneos visibles de una temporada (<c>GET /api/v1/competicion/torneos</c>): con <paramref name="liga"/>, solo las
    /// ligas por equipos (o las de <paramref name="tipo"/>); sin ella, el resto. Hasta 100.
    /// </summary>
    public Task<PaginaDto<TorneoResumenDto>> TorneosAsync(int federacion, int temporada, bool liga, CancellationToken ct, string? tipo = null) =>
        GetAsync<PaginaDto<TorneoResumenDto>>(string.Create(CultureInfo.InvariantCulture,
            $"api/v1/competicion/torneos?federacion={federacion}&temporada={temporada}&liga={(liga ? "true" : "false")}&limite=100{(tipo is null ? null : "&tipo=" + tipo)}"), ct);

    /// <summary>Histórico de los torneos de empresas, de todos los años (<c>GET /api/v1/competicion/torneos/empresas</c>).</summary>
    public async Task<IReadOnlyList<TorneoResumenDto>> TorneosEmpresasAsync(CancellationToken ct) =>
        await GetAsync<List<TorneoResumenDto>>("api/v1/competicion/torneos/empresas", ct).ConfigureAwait(false);

    /// <summary>Torneos del Programa Impulso, de todos los años (<c>GET /api/v1/competicion/torneos/impulso</c>).</summary>
    public async Task<IReadOnlyList<TorneoResumenDto>> TorneosImpulsoAsync(CancellationToken ct) =>
        await GetAsync<List<TorneoResumenDto>>("api/v1/competicion/torneos/impulso", ct).ConfigureAwait(false);

    /// <summary>Galerías de fotos y vídeos, de la más reciente a la más antigua (<c>GET /api/v1/contenidos/multimedia/galerias</c>).</summary>
    /// <param name="categoria">absoluto, menores o veteranos; <c>null</c>, todas.</param>
    public Task<PaginaDto<GaleriaDto>> GaleriasAsync(int? anio, string? categoria, int pagina, int limite, CancellationToken ct) =>
        GetAsync<PaginaDto<GaleriaDto>>(string.Create(CultureInfo.InvariantCulture, $"api/v1/contenidos/multimedia/galerias?pagina={pagina}&limite={limite}")
            + (anio is { } a ? string.Create(CultureInfo.InvariantCulture, $"&anio={a}") : null) + (categoria is null ? null : "&categoria=" + Uri.EscapeDataString(categoria)), ct);

    /// <summary>Años con galerías (<c>GET /api/v1/contenidos/multimedia/galerias/anios</c>).</summary>
    public async Task<IReadOnlyList<int>> AniosGaleriasAsync(CancellationToken ct) =>
        await GetAsync<List<int>>("api/v1/contenidos/multimedia/galerias/anios", ct).ConfigureAwait(false);

    /// <summary>Una galería con sus fotos o vídeos; <c>null</c> si no existe o no se publica (404).</summary>
    public Task<GaleriaDetalleDto?> GaleriaAsync(int id, CancellationToken ct) =>
        GetONullAsync<GaleriaDetalleDto>(string.Create(CultureInfo.InvariantCulture, $"api/v1/contenidos/multimedia/galerias/{id}"), ct);

    /// <summary>Cursos de formación con la inscripción abierta (<c>GET /api/v1/formacion/convocatorias</c>).</summary>
    public async Task<IReadOnlyList<ConvocatoriaDto>> ConvocatoriasAsync(CancellationToken ct) =>
        await GetAsync<List<ConvocatoriaDto>>("api/v1/formacion/convocatorias", ct).ConfigureAwait(false);

    /// <summary>Menú de la web con sus subopciones, por su orden (<c>GET /api/v1/contenidos/menu</c>).</summary>
    public async Task<IReadOnlyList<OpcionMenuDto>> MenuAsync(CancellationToken ct) =>
        await GetAsync<List<OpcionMenuDto>>("api/v1/contenidos/menu", ct).ConfigureAwait(false);

    /// <summary>Avisos visibles, del más reciente al más antiguo (<c>GET /api/v1/contenidos/avisos</c>).</summary>
    public async Task<IReadOnlyList<AvisoDto>> AvisosAsync(CancellationToken ct) =>
        await GetAsync<List<AvisoDto>>("api/v1/contenidos/avisos", ct).ConfigureAwait(false);

    /// <summary>Patrocinadores y colaboradores de la FEP, por su orden (<c>GET /api/v1/contenidos/patrocinadores</c>).</summary>
    public async Task<IReadOnlyList<PatrocinadorDto>> PatrocinadoresAsync(CancellationToken ct) =>
        await GetAsync<List<PatrocinadorDto>>("api/v1/contenidos/patrocinadores", ct).ConfigureAwait(false);

    /// <summary>Rankings visibles de una federación (<c>GET /api/v1/competicion/rankings/tipos</c>).</summary>
    public async Task<IReadOnlyList<RankingDto>> RankingsAsync(int federacion, CancellationToken ct) =>
        await GetAsync<List<RankingDto>>(
            string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/rankings/tipos?federacion={federacion}"), ct).ConfigureAwait(false);

    /// <summary>
    /// Jugadores de un ranking que tienen todas las palabras de <paramref name="texto"/> en el nombre, o el de esa
    /// <paramref name="licencia"/>, con su puesto (<c>GET /api/v1/competicion/rankings/{federacion}/{tipo}</c>). Hasta 200.
    /// </summary>
    public Task<PaginaDto<PuestoRankingDto>> BuscarEnRankingAsync(int federacion, int tipo, string? texto, int? licencia, CancellationToken ct) =>
        GetAsync<PaginaDto<PuestoRankingDto>>(string.Create(CultureInfo.InvariantCulture,
            $"api/v1/competicion/rankings/{federacion}/{tipo}?limite=200{(licencia is { } l ? $"&licencia={l}" : $"&texto={Uri.EscapeDataString(texto ?? "")}")}"), ct);

    /// <summary>
    /// Jugadores de TODOS los rankings de una federación que tienen las palabras de <paramref name="texto"/> en el nombre, o
    /// el de esa <paramref name="licencia"/>, con su puesto en cada uno, en una sola llamada
    /// (<c>GET /api/v1/competicion/rankings/{federacion}/buscar</c>). Hasta 200 por ranking.
    /// </summary>
    public async Task<IReadOnlyList<BusquedaRankingDto>> BuscarEnRankingsAsync(int federacion, string? texto, int? licencia, CancellationToken ct) =>
        await GetAsync<List<BusquedaRankingDto>>(string.Create(CultureInfo.InvariantCulture,
            $"api/v1/competicion/rankings/{federacion}/buscar?limite=200{(licencia is { } l ? $"&licencia={l}" : $"&texto={Uri.EscapeDataString(texto ?? "")}")}"), ct).ConfigureAwait(false);

    /// <summary>Una página de la clasificación de un ranking (<c>GET /api/v1/competicion/rankings/{federacion}/{tipo}</c>).</summary>
    public Task<PaginaDto<PuestoRankingDto>> ClasificacionAsync(int federacion, int tipo, int pagina, int limite, CancellationToken ct) =>
        GetAsync<PaginaDto<PuestoRankingDto>>(string.Create(CultureInfo.InvariantCulture,
            $"api/v1/competicion/rankings/{federacion}/{tipo}?pagina={pagina}&limite={limite}"), ct);

    /// <summary>Rankings (de todas las federaciones) en los que aparece un jugador (<c>GET /api/v1/competicion/rankings/jugadores/{licencia}</c>).</summary>
    public async Task<IReadOnlyList<RankingDto>> RankingsDeJugadorAsync(int licencia, CancellationToken ct) =>
        await GetAsync<List<RankingDto>>(
            string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/rankings/jugadores/{licencia}"), ct).ConfigureAwait(false);

    /// <summary>
    /// Torneos de un jugador en un ranking, el más reciente primero
    /// (<c>GET /api/v1/competicion/rankings/{federacion}/{tipo}/jugadores/{licencia}</c>).
    /// </summary>
    public async Task<IReadOnlyList<ResultadoRankingDto>> HistorialRankingAsync(int federacion, int tipo, int licencia, CancellationToken ct) =>
        await GetAsync<List<ResultadoRankingDto>>(string.Create(CultureInfo.InvariantCulture,
            $"api/v1/competicion/rankings/{federacion}/{tipo}/jugadores/{licencia}"), ct).ConfigureAwait(false);

    /// <summary>
    /// Estadísticas de un jugador (<c>GET /api/v1/competicion/rankings/jugadores/{licencia}/estadisticas</c>); <c>null</c>
    /// con un 404 (el jugador no existe o la API todavía no tiene este endpoint).
    /// </summary>
    public Task<EstadisticasJugadorDto?> EstadisticasJugadorAsync(int licencia, CancellationToken ct) =>
        GetONullAsync<EstadisticasJugadorDto>(string.Create(CultureInfo.InvariantCulture,
            $"api/v1/competicion/rankings/jugadores/{licencia}/estadisticas"), ct);

    /// <summary>
    /// Buscador de licencias (<c>GET /api/v1/licencias</c>). Si la API rechaza la búsqueda (400: falta la federación,
    /// texto corto…), devuelve su mensaje en vez de lanzar una excepción, para enseñárselo a quien busca.
    /// </summary>
    public async Task<(BusquedaLicenciasDto? Resultado, string? Error)> BuscarLicenciasAsync(
        string tipo, int? federacion, string? texto, DateOnly? nacimiento, CancellationToken ct)
    {
        var consulta = new List<string> { "tipo=" + Uri.EscapeDataString(tipo) };
        if (federacion is { } f)
        {
            consulta.Add(string.Create(CultureInfo.InvariantCulture, $"federacion={f}"));
        }
        if (!string.IsNullOrWhiteSpace(texto))
        {
            consulta.Add("texto=" + Uri.EscapeDataString(texto.Trim()));
        }
        if (nacimiento is { } n)
        {
            consulta.Add("nacimiento=" + n.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        using var respuesta = await http.GetAsync(new Uri("api/v1/licencias?" + string.Join('&', consulta), UriKind.Relative), ct).ConfigureAwait(false);
        if (respuesta.StatusCode == System.Net.HttpStatusCode.BadRequest)
        {
            return (null, await PrimerErrorAsync(respuesta, ct).ConfigureAwait(false));
        }
        if (respuesta.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
        {
            return (null, "Se están haciendo muchas búsquedas. Espera un minuto y vuelve a intentarlo.");
        }

        respuesta.EnsureSuccessStatusCode();
        var resultado = await respuesta.Content.ReadFromJsonAsync<BusquedaLicenciasDto>(Json, ct).ConfigureAwait(false);
        return (resultado ?? throw new HttpRequestException("La API devolvió una respuesta vacía en api/v1/licencias."), null);
    }

    /// <summary>Primer mensaje de un ValidationProblemDetails (<c>errors</c>), o un texto genérico.</summary>
    private static async Task<string> PrimerErrorAsync(HttpResponseMessage respuesta, CancellationToken ct)
    {
        try
        {
            var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>(Json, ct).ConfigureAwait(false);
            if (problema.TryGetProperty("errors", out var errores) && errores.ValueKind == JsonValueKind.Object)
            {
                foreach (var campo in errores.EnumerateObject())
                {
                    if (campo.Value.ValueKind == JsonValueKind.Array && campo.Value.GetArrayLength() > 0)
                    {
                        return campo.Value[0].GetString() ?? "";
                    }
                }
            }
        }
        catch (JsonException)
        {
            // Respuesta sin el formato esperado: mensaje genérico.
        }
        return "Revisa los datos de la búsqueda.";
    }

    private async Task<T> GetAsync<T>(string ruta, CancellationToken ct)
    {
        var respuesta = await http.GetFromJsonAsync<T>(ruta, Json, ct).ConfigureAwait(false);
        return respuesta ?? throw new HttpRequestException($"La API devolvió una respuesta vacía en {ruta}.");
    }
}
