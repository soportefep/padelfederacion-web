using FEP.Web.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Calendario de menores o de veteranos de todas las federaciones territoriales (antes
/// <c>Calendario_Menores_FFAA.asp</c> y <c>Calendario_Veteranos_FFAA.asp</c>, que eran texto escrito a mano): las
/// pruebas de ese grupo de los calendarios territoriales de la API, juntas por meses y con su federación.
/// </summary>
public sealed class CalendarioFfaaModel(ContenidoCompeticion contenido) : PageModel
{
    /// <summary>«menores» o «veteranos» (de la ruta).</summary>
    [BindProperty(SupportsGet = true)] public string Grupo { get; set; } = "menores";

    [BindProperty(SupportsGet = true)] public int? Anio { get; set; }

    [BindProperty(SupportsGet = true, Name = "ano")] public int? Ano { get; set; }

    public CalendarioPagina? Pagina { get; private set; }

    public int AnioMostrado { get; private set; }

    /// <summary>Federaciones cuyo calendario no ha llegado.</summary>
    public int SinRespuesta { get; private set; }

    public bool EsMenores => Grupo == "menores";

    /// <summary>Menores, desde 2027: nacionales y puntuables de cada comunidad, para el calendario del año.</summary>
    internal PruebasMenores? Datos { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        var ahora = contenido.Ahora;
        var anios = await contenido.AniosTerritorialesAsync(ct);
        AnioMostrado = CalendarioPagina.ElegirAnio(Anio ?? Ano, anios, ahora.Year);
        if (EsMenores && TemporadaMenores.De(AnioMostrado) is { } norma)
        {
            Datos = await contenido.PruebasMenoresAsync(norma, territoriales: true, ct);
        }
        if (await contenido.CalendariosTerritorialesAsync(AnioMostrado, ct) is { } datos)
        {
            Pagina = CalendarioPagina.ConstruirTerritoriales(datos, Grupo, anios, DateOnly.FromDateTime(ahora.DateTime));
            SinRespuesta = datos.SinRespuesta;
            SinCalendario = [.. datos.Calendarios
                .Where(c => !c.Calendario.Pruebas.Any(p => p.Grupos?.Contains(Grupo, StringComparer.OrdinalIgnoreCase) == true))
                .Select(c => c.Federacion)];
        }
    }

    /// <summary>Federaciones sin pruebas de este grupo cargadas en la FEP este año (se enlaza su web).</summary>
    public IReadOnlyList<FEP.Web.Api.FederacionDto> SinCalendario { get; private set; } = [];

    /// <summary>Qué dice el Reglamento Técnico General de las pruebas territoriales puntuables (texto de la web actual).</summary>
    public AvisoCalendario Aviso => Datos is { } d
        ? new("Pruebas puntuables para el ranking de Menores FEP",
        [
            "Puntúan los torneos nacionales y, en cada comunidad, los clasificatorios, el campeonato autonómico, los torneos de circuito y promocionales puntuables y la previa del Campeonato de España.",
            $"Cuentan los {d.Norma.Pruebas} mejores resultados de las últimas 52 semanas, y {d.Norma.Propias} deben ser de la propia comunidad. El ranking se actualiza cada miércoles.",
            "Los clasificatorios solo se pueden jugar en la propia comunidad y en una categoría.",
        ])
        : EsMenores
        ? new("Pruebas puntuables para el ranking de Menores FEP",
        [
            "El Reglamento Técnico General de la FEP (RTG) permite a cada federación autonómica incluir hasta 6 pruebas de menores como puntuables para el ranking de Menores FEP (punto 3.10.1 del RTG); sus características están en el punto 3.10.2.",
            "Se incorporan al ranking en tres momentos (punto 3.10.9): tras el TyC 2, hasta 2 torneos; en la actualización anterior a la apertura del Campeonato de España de Menores, hasta 2 más; y en la anterior a la apertura del Máster de Menores, otros 2.",
            "Junto con los clasificatorios territoriales, los TyC y TyC Premium, el Campeonato de España de Menores y el Máster de Menores, forman las pruebas puntuables del ranking de Menores FEP.",
            "La participación es libre para cualquier deportista con licencia de una federación autonómica, salvo en las pruebas que otorgan el título de campeón regional: en esas, consulta los criterios a la federación.",
        ])
        : new("Pruebas puntuables para el ranking de Veteranos FEP",
        [
            "El Reglamento Técnico General de la FEP (RTG) permite a cada federación autonómica incluir hasta 4 pruebas de veteranos como puntuables para el ranking de Veteranos FEP (punto 3.9.1.1 del RTG); sus características están en el punto 3.9.1.3.",
            "La participación es libre para cualquier deportista con licencia de una federación autonómica, salvo en las pruebas que otorgan el título de campeón regional: en esas, consulta los criterios a la federación.",
        ]);
}
