using FEP.Web.Portada;

namespace FEP.Web.Licencias;

/// <summary>
/// Quién tramita las licencias: las altas y renovaciones las hacen las federaciones autonómicas; la FEP solo lleva las de
/// jugador de La Rioja desde el 1 de enero de 2027. Quien decide es FEP.Api (<c>AltaLicencias</c>); aquí solo
/// se elige qué enseñan las páginas.
/// </summary>
public static class TramiteLicencias
{
    /// <summary>La Rioja en <c>SFEP_Federaciones</c>.</summary>
    public const int FederacionRioja = 19;

    private static readonly DateOnly Desde = new(2027, 1, 1);
    private static readonly TimeZoneInfo Madrid = ContenidoPortada.ZonaMadrid();

    /// <summary>Si la FEP ya tramita las licencias de La Rioja (en hora de Madrid).</summary>
    public static bool RiojaAbierta(TimeProvider reloj) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), Madrid).DateTime) >= Desde;
}
