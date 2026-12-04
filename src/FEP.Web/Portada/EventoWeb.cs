using System.Globalization;
using FEP.Web.Api;

namespace FEP.Web.Portada;

/// <summary>
/// Cartel de «Agenda FEP · Eventos», con los datos que espera <c>assets/js/main.js</c> (data-start, data-end,
/// data-insc-fin): el estado, la cuenta atrás, el orden y el filtro por categoría se calculan en el navegador.
/// </summary>
/// <param name="Cat">abs, men, vet o sil; <c>null</c> si el torneo no tiene grupo (solo sale en «Todos»).</param>
/// <param name="Inicio">Inicio con su zona (09:00 en Madrid), para <c>data-start</c>.</param>
/// <param name="Fin">Fin con su zona (21:00 en Madrid), para <c>data-end</c>.</param>
/// <param name="FinInscripcion">Fin del plazo de inscripción con su zona, para <c>data-insc-fin</c>, si lo tiene.</param>
/// <param name="Dias">«11–13», «28–2» o «11».</param>
/// <param name="Mes">«Dic» o «Nov–Dic».</param>
/// <param name="Lugar">«Ciudad · Club», lo que se sepa.</param>
public sealed record EventoWeb(
    string Nombre, string? Cat, string Inicio, string Fin, string? FinInscripcion, string Enlace, string Cartel,
    string Dias, string Mes, string? Lugar)
{
    /// <summary>Cartel cuando el torneo no tiene: el logo de la FEP.</summary>
    internal const string CartelPorDefecto = "assets/img/logo-fep-negativo.svg";

    /// <summary>Eventos ya terminados que se dejan en la agenda (los más recientes), detrás de los próximos.</summary>
    internal const int Terminados = 4;

    private const string WebActual = "https://www.padelfederacion.es/";

    private static readonly string[] Meses = ["Ene", "Feb", "Mar", "Abr", "May", "Jun", "Jul", "Ago", "Sep", "Oct", "Nov", "Dic"];

    /// <summary>Texto y clase de la etiqueta de la categoría.</summary>
    public (string Texto, string Clase)? Etiqueta => Cat is null ? null : CompeticionPortada.Etiquetas[Cat];

    /// <summary>Sin cartel propio: se pinta el logo de la FEP centrado, sin el fondo desenfocado.</summary>
    public bool SinCartel => Cartel == CartelPorDefecto;

    /// <summary>
    /// Todos los torneos que no han terminado (en hoy, en Madrid) y los <see cref="Terminados"/> últimos que sí. Los
    /// torneos sin fecha de inicio no se pintan. Un torneo de varios grupos sale con el primero.
    /// </summary>
    internal static IReadOnlyList<EventoWeb> Construir(IEnumerable<TorneoResumenDto> torneos, DateOnly hoy, TimeZoneInfo madrid)
    {
        var conFecha = torneos
            .Where(t => t.FechaInicio is not null)
            .GroupBy(t => t.Id).Select(g => g.First())
            .Select(t => (Torneo: t, Inicio: t.FechaInicio!.Value, Fin: t.FechaFin ?? t.FechaInicio!.Value))
            .ToList();
        var proximos = conFecha.Where(e => e.Fin >= hoy).OrderBy(e => e.Inicio).ThenBy(e => e.Torneo.Id);
        var terminados = conFecha.Where(e => e.Fin < hoy).OrderByDescending(e => e.Fin).ThenBy(e => e.Torneo.Id).Take(Terminados);

        return [.. proximos.Concat(terminados).Select(e => new EventoWeb(
            CompeticionPortada.Texto(e.Torneo.Nombre),
            CompeticionPortada.CatDeGrupos(e.Torneo.Grupos),
            CompeticionPortada.ConZona(e.Inicio.ToDateTime(new TimeOnly(9, 0)), madrid),
            CompeticionPortada.ConZona(e.Fin.ToDateTime(new TimeOnly(21, 0)), madrid),
            e.Torneo.FinInscripcion is { } f ? CompeticionPortada.ConZona(f, madrid) : null,
            EnlaceDe(e.Torneo),
            string.IsNullOrWhiteSpace(e.Torneo.CartelUrl) ? CartelPorDefecto : e.Torneo.CartelUrl,
            TextoDias(e.Inicio, e.Fin),
            e.Inicio.Month == e.Fin.Month ? Meses[e.Inicio.Month - 1] : $"{Meses[e.Inicio.Month - 1]}–{Meses[e.Fin.Month - 1]}",
            LugarDe(e.Torneo.Ciudad, e.Torneo.Club)))];
    }

    /// <summary>Ligas y campeonatos por equipos: su página de equipos (web actual); el resto, su ficha en la web nueva.</summary>
    private static string EnlaceDe(TorneoResumenDto t) =>
        string.Equals(t.Tipo?.Trim(), "EQUIPOS", StringComparison.OrdinalIgnoreCase)
            ? string.Create(CultureInfo.InvariantCulture, $"{WebActual}Camp_Equipos.asp?IdTorneo={t.Id}")
            : FEP.Web.Competicion.Formato.EnlaceFicha(t.Id);

    internal static string TextoDias(DateOnly inicio, DateOnly fin) =>
        fin == inicio ? $"{inicio.Day}" : $"{inicio.Day}–{fin.Day}";

    private static string? LugarDe(string? ciudad, string? club)
    {
        var partes = new[] { ciudad, club }.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim()).ToList();
        return partes.Count == 0 ? null : string.Join(" · ", partes);
    }
}
