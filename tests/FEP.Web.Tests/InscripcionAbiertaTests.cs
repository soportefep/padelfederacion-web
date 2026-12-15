using FEP.Web.Competicion;

namespace FEP.Web.Tests;

/// <summary>
/// La inscripción está abierta hasta su cierre y, como mucho, hasta la víspera del torneo: un torneo ya empezado o jugado
/// (p. ej. el 30153, con el cierre en SFEP un año de más) nunca sale «Inscripción abierta».
/// </summary>
public sealed class InscripcionAbiertaTests
{
    private static readonly DateTime Ahora = new(2026, 12, 10, 12, 0, 0);

    [Theory]
    [InlineData("2026-12-20T14:00:00", "2027-01-15", true)]    // cierre futuro, torneo futuro
    [InlineData("2026-12-20T14:00:00", null, true)]            // sin fecha de inicio: manda el cierre
    [InlineData("2026-12-10T11:59:00", "2027-01-15", false)]   // ya cerró
    [InlineData(null, "2027-01-15", false)]                    // sin cierre: cerrada
    [InlineData("2027-10-28T14:00:00", "2026-11-20", false)]   // cierre con un año de más y el torneo ya jugado
    [InlineData("2027-10-28T14:00:00", "2026-12-10", false)]   // empieza hoy
    [InlineData("2027-10-28T14:00:00", "2026-12-11", true)]    // empieza mañana
    public void Abierta_hasta_el_cierre_y_nunca_con_el_torneo_ya_empezado(string? cierre, string? inicio, bool abierta) =>
        Assert.Equal(abierta, Formato.InscripcionAbierta(
            cierre is null ? null : DateTime.Parse(cierre, System.Globalization.CultureInfo.InvariantCulture),
            inicio is null ? null : DateOnly.Parse(inicio, System.Globalization.CultureInfo.InvariantCulture), Ahora));
}
