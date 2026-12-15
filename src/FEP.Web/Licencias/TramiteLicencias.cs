using System.Globalization;
using FEP.Web.Portada;

namespace FEP.Web.Licencias;

/// <summary>
/// Quién tramita las licencias: las altas y renovaciones las hacen las federaciones autonómicas; la FEP solo lleva las de
/// jugador de La Rioja desde el 1 de enero de 2027. Quien decide es FEP.Api (<c>AltaLicencias</c>); aquí solo
/// se elige qué enseñan las páginas. <c>Licencias:RiojaDesde</c> (aaaa-mm-dd) cambia la fecha, para ver los formularios antes en
/// un equipo de desarrollo.
/// </summary>
public sealed class TramiteLicencias(IConfiguration configuracion, TimeProvider reloj)
{
    /// <summary>La Rioja en <c>SFEP_Federaciones</c>.</summary>
    public const int FederacionRioja = 19;

    private static readonly TimeZoneInfo Madrid = ContenidoPortada.ZonaMadrid();

    private readonly DateOnly desde = DateOnly.TryParseExact(
        configuracion["Licencias:RiojaDesde"], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : new(2027, 1, 1);

    /// <summary>Si la FEP ya tramita las licencias de La Rioja (en hora de Madrid).</summary>
    public bool RiojaAbierta => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), Madrid).DateTime) >= desde;
}
