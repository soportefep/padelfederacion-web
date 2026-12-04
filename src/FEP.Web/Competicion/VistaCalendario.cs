using FEP.Web.Api;

namespace FEP.Web.Competicion;

/// <summary>
/// Lo que necesita el cuerpo común de los calendarios (<c>_CalendarioCuerpo</c>): el calendario FEP, el de una
/// federación territorial y los de menores y veteranos de todas las territoriales.
/// </summary>
/// <param name="Pagina">El calendario, o <c>null</c> si la API no responde.</param>
/// <param name="Accion">Página a la que va el formulario de la temporada («calendario», «calendario-territorial»…).</param>
/// <param name="WebActual">La misma página en la web actual (si la API no responde).</param>
/// <param name="Federacion">Calendario de una federación territorial: cuál (para el selector, su web y el formulario).</param>
/// <param name="Federaciones">Calendario de una federación territorial: todas, para cambiar de una a otra.</param>
/// <param name="ChipsPorFederacion">Filtro por federación en lugar de por categoría (menores y veteranos FFAA).</param>
/// <param name="Aviso">Nota encima de las pruebas (qué pruebas puntúan para el ranking FEP…), o <c>null</c>.</param>
/// <param name="SinRespuesta">Federaciones cuyo calendario no ha llegado (menores y veteranos FFAA).</param>
/// <param name="SinCalendario">Menores y veteranos FFAA: federaciones sin pruebas de ese grupo cargadas en la FEP este año
/// (la página enlaza su web, donde publican su calendario).</param>
public sealed record VistaCalendario(
    CalendarioPagina? Pagina, string Accion, string WebActual,
    FederacionDto? Federacion = null, IReadOnlyList<FederacionDto>? Federaciones = null,
    bool ChipsPorFederacion = false, AvisoCalendario? Aviso = null, int SinRespuesta = 0,
    IReadOnlyList<FederacionDto>? SinCalendario = null);

/// <summary>Nota destacada encima de las pruebas.</summary>
public sealed record AvisoCalendario(string Titulo, IReadOnlyList<string> Parrafos);
