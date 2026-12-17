using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using FEP.Web.Api;

namespace FEP.Web.Portada;

/// <summary>Prueba con la forma que espera <c>assets/js/main.js</c> (<c>window.FEP_CALENDARIO_API</c>).</summary>
/// <param name="Cat">abs, men, vet o sil.</param>
/// <param name="Inicio">AAAA-MM-DD.</param>
/// <param name="Fin">AAAA-MM-DD (el inicio si no se sabe).</param>
/// <param name="Cierre">Fin del plazo de inscripción con su zona (AAAA-MM-DDTHH:MM:SS+01:00), si está abierta ahora.</param>
public sealed record PruebaWeb(
    string Titulo, string Cat, string Inicio, string Fin, string Sede, string Enlace,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Cierre);

/// <summary>Campeonato con la inscripción abierta (bloque «Inscripción abierta» con cuenta atrás).</summary>
/// <param name="Fechas">Texto corto de las fechas (11–13 dic).</param>
/// <param name="Cat">abs, men, vet o sil; <c>null</c> si no se sabe (no se pinta la etiqueta).</param>
/// <param name="Cierre">Fin del plazo con su zona, para <c>data-close</c>.</param>
public sealed record InscripcionWeb(string Nombre, string Fechas, string? Ciudad, string? Cat, string Cierre, string Enlace)
{
    /// <summary>Texto y clase de la etiqueta de la categoría.</summary>
    public (string Texto, string Clase)? Etiqueta => Cat is null ? null : CompeticionPortada.Etiquetas[Cat];
}

/// <summary>
/// Calendario FEP e inscripciones abiertas de la portada, a partir del calendario (con sus grupos) y de los torneos con
/// la inscripción abierta. La API da los plazos en hora de Madrid sin zona; aquí se les añade (+01:00 o +02:00) para
/// que la cuenta atrás del navegador sea exacta esté donde esté quien mira.
/// </summary>
public sealed record CompeticionPortada(IReadOnlyList<PruebaWeb> Calendario, IReadOnlyList<InscripcionWeb> Inscripciones)
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    internal static readonly IReadOnlyDictionary<string, (string Texto, string Clase)> Etiquetas = new Dictionary<string, (string, string)>
    {
        ["abs"] = ("Absoluto", "c-abs"), ["men"] = ("Menores", "c-men"), ["vet"] = ("Veteranos", "c-vet"), ["sil"] = ("En silla", "c-sil"),
    };

    private static readonly Dictionary<string, string> CatDeGrupo = new(StringComparer.OrdinalIgnoreCase)
    {
        ["absoluto"] = "abs", ["menores"] = "men", ["veteranos"] = "vet", ["silla"] = "sil",
    };

    private static readonly string[] Meses = ["ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic"];

    /// <summary>
    /// Pruebas de la temporada actual y la siguiente (en ese orden). Cuando la actual ya se ha jugado y la siguiente está
    /// publicada, solo la siguiente: no queda en la portada una prueba de todo el año que no llegó a tener fecha.
    /// </summary>
    internal static IEnumerable<PruebaCalendarioDto> PruebasVigentes(IReadOnlyList<IReadOnlyList<PruebaCalendarioDto>> temporadas, DateOnly hoy) =>
        temporadas is [var actual, { Count: > 0 } siguiente] && FEP.Web.Competicion.CalendarioPagina.Terminada(actual, hoy)
            ? siguiente
            : temporadas.SelectMany(t => t);

    /// <summary>
    /// Une calendario y torneos. Las pruebas sin grupo (Sub 23, Autonómico) no se pintan: la portada solo tiene las
    /// pestañas absoluto, menores, veteranos y silla. Una prueba de varios grupos sale con el primero.
    /// </summary>
    internal static CompeticionPortada Construir(
        IEnumerable<PruebaCalendarioDto> pruebas, IEnumerable<TorneoResumenDto> abiertos, TimeZoneInfo madrid, DateOnly hoy)
    {
        var listaPruebas = pruebas.ToList();
        // Un torneo ya empezado no tiene la inscripción abierta, aunque en SFEP su cierre esté mal (p. ej. un año de más).
        var cierres = abiertos
            .Where(t => t.FinInscripcion is not null && (t.FechaInicio is not { } inicio || inicio > hoy))
            .GroupBy(t => t.Id)
            .ToDictionary(g => g.Key, g => g.First());
        var catDeTorneo = listaPruebas
            .Where(p => p.IdTorneo is not null && Cat(p) is not null)
            .GroupBy(p => p.IdTorneo!.Value)
            .ToDictionary(g => g.Key, g => Cat(g.First())!);

        var calendario = listaPruebas
            .Where(p => Cat(p) is not null)
            .OrderBy(p => p.FechaInicio).ThenBy(p => p.Id)
            .Select(p => new PruebaWeb(
                Texto(p.Campeonato),
                Cat(p)!,
                Iso(p.FechaInicio),
                Iso(p.FechaFin ?? p.FechaInicio),
                p.Sede ?? "",
                p.IdTorneo is { } id ? FEP.Web.Competicion.Formato.EnlaceFicha(id) : "calendario",
                p.IdTorneo is { } t && cierres.TryGetValue(t, out var torneo) ? ConZona(torneo.FinInscripcion!.Value, madrid) : null))
            .ToList();

        var inscripciones = cierres.Values
            .OrderBy(t => t.FinInscripcion).ThenBy(t => t.Id)
            .Select(t => new InscripcionWeb(
                Texto(t.Nombre),
                Fechas(t.FechaInicio, t.FechaFin),
                string.IsNullOrWhiteSpace(t.Ciudad) ? null : t.Ciudad,
                CatDeGrupos(t.Grupos) ?? catDeTorneo.GetValueOrDefault(t.Id),
                ConZona(t.FinInscripcion!.Value, madrid),
                // En los torneos por equipos, a «¿Qué deseas hacer?» de la ficha.
                EnlaceTorneo(t.Id) + (string.Equals(t.Tipo?.Trim(), "EQUIPOS", StringComparison.OrdinalIgnoreCase) ? FEP.Web.Competicion.Formato.AnclaEquipos : "")))
            .ToList();

        return new(calendario, inscripciones);
    }

    private static string? Cat(PruebaCalendarioDto p) => CatDeGrupos(p.Grupos);

    /// <summary>
    /// Nombre listo para pintar: la gestión guarda algunos con entidades HTML (emojis como «&amp;#128104;»). La API nueva
    /// ya los convierte; aquí se repite por si la que responde es una versión anterior (Razor los escaparía y saldrían
    /// tal cual en la página).
    /// </summary>
    internal static string Texto(string? nombre) => System.Net.WebUtility.HtmlDecode(nombre ?? "").Trim();

    /// <summary>abs, men, vet o sil del primer grupo conocido; <c>null</c> si no hay ninguno.</summary>
    internal static string? CatDeGrupos(IReadOnlyList<string>? grupos) =>
        (grupos ?? []).Select(g => CatDeGrupo.GetValueOrDefault(g)).FirstOrDefault(c => c is not null);

    /// <summary>
    /// Ficha del torneo en la web nueva: su botón «Inscribirme» lleva al formulario de esta web o, si el torneo aún no se
    /// inscribe aquí, al de la web actual (FichaTorneo.EnlaceInscripcion).
    /// </summary>
    internal static string EnlaceTorneo(int id) => FEP.Web.Competicion.Formato.EnlaceFicha(id);

    private static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Hora de Madrid sin zona → con su desfase de ese día (+01:00 en invierno, +02:00 en verano).</summary>
    internal static string ConZona(DateTime horaMadrid, TimeZoneInfo madrid)
    {
        var local = DateTime.SpecifyKind(horaMadrid, DateTimeKind.Unspecified);
        return new DateTimeOffset(local, madrid.GetUtcOffset(local)).ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
    }

    /// <summary>«11–13 dic», «28 nov – 2 dic» o «11 dic».</summary>
    internal static string Fechas(DateOnly? inicio, DateOnly? fin)
    {
        if (inicio is not { } a)
        {
            return "";
        }
        if (fin is not { } b || b == a)
        {
            return $"{a.Day} {Meses[a.Month - 1]}";
        }
        return a.Month == b.Month && a.Year == b.Year
            ? $"{a.Day}–{b.Day} {Meses[a.Month - 1]}"
            : $"{a.Day} {Meses[a.Month - 1]} – {b.Day} {Meses[b.Month - 1]}";
    }
}
