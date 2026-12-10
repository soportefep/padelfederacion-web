using System.Globalization;
using FEP.Web.Api;

namespace FEP.Web.Portada;

/// <summary>Federación autonómica tal como la pinta la web (franja superior y selector «Tu federación»).</summary>
/// <param name="Id">Número de la federación (1–22); <c>null</c> en los datos de respaldo.</param>
/// <param name="Enlace">Su web o, si no tiene, su ficha en la web de la FEP.</param>
/// <param name="BanderaUrl">Bandera o escudo; sin ella se pinta la abreviatura.</param>
public sealed record FederacionWeb(int? Id, string Nombre, string? Abreviatura, string Enlace, string? BanderaUrl)
{
    /// <summary>Ficha de la federación en la web actual, mientras no exista en la web nueva.</summary>
    internal static string FichaWebActual(int id) =>
        string.Create(CultureInfo.InvariantCulture, $"https://www.padelfederacion.es/Datos_Federacion.asp?Id={id}");

    internal static FederacionWeb DesdeApi(FederacionDto f) =>
        new(f.Id, f.Nombre, f.Abreviatura, string.IsNullOrWhiteSpace(f.Web) ? FichaWebActual(f.Id) : f.Web,
            string.IsNullOrWhiteSpace(f.BanderaUrl) ? null : f.BanderaUrl);

    /// <summary>Las 19 de la maqueta estática: se usan si la API no responde.</summary>
    internal static readonly IReadOnlyList<FederacionWeb> Respaldo =
    [
        new(null, "Andalucía", null, "https://www.fap.es", "https://commons.wikimedia.org/wiki/Special:FilePath/Flag_of_Andalucía.svg?width=80"),
        new(null, "Aragón", null, "https://www.arapadel.com", "https://commons.wikimedia.org/wiki/Special:FilePath/Flag_of_Aragon.svg?width=80"),
        new(null, "Asturias", null, "https://www.fppastur.com", "https://commons.wikimedia.org/wiki/Special:FilePath/Flag_of_Asturias.svg?width=80"),
        new(null, "Illes Balears", null, "https://www.fpadelib.es", "https://commons.wikimedia.org/wiki/Special:FilePath/Flag_of_the_Balearic_Islands.svg?width=80"),
        new(null, "Canarias", null, "https://canariaspadel.es", "https://commons.wikimedia.org/wiki/Special:FilePath/Flag_of_the_Canary_Islands.svg?width=80"),
        new(null, "Cantabria", null, "https://www.federacioncantabradepadel.com", "https://commons.wikimedia.org/wiki/Special:FilePath/Flag_of_Cantabria.svg?width=80"),
        new(null, "Castilla-La Mancha", null, "https://fpclm.com", "https://commons.wikimedia.org/wiki/Special:FilePath/Flag_of_Castile-La_Mancha.svg?width=80"),
        new(null, "Castilla y León", null, "https://www.padelcyl.es", "https://commons.wikimedia.org/wiki/Special:FilePath/Flag_of_Castile_and_León.svg?width=80"),
        new(null, "Cataluña", null, "https://www.fcpadel.cat", "https://commons.wikimedia.org/wiki/Special:FilePath/Flag_of_Catalonia.svg?width=80"),
        new(null, "Ceuta", null, "https://www.fpadelceuta.com", "https://commons.wikimedia.org/wiki/Special:FilePath/Flag_of_Ceuta.svg?width=80"),
        new(null, "Extremadura", null, "https://www.fexpadel.com", "https://commons.wikimedia.org/wiki/Special:FilePath/Flag_of_Extremadura.svg?width=80"),
        new(null, "Galicia", null, "https://www.fgpadel.com", "https://commons.wikimedia.org/wiki/Special:FilePath/Flag_of_Galicia.svg?width=80"),
        new(null, "Comunidad de Madrid", null, "https://www.fmpadel.com", "https://commons.wikimedia.org/wiki/Special:FilePath/Flag_of_the_Community_of_Madrid.svg?width=80"),
        new(null, "Melilla", null, "https://www.padelmelilla.com", "https://commons.wikimedia.org/wiki/Special:FilePath/Flag_of_Melilla.svg?width=80"),
        new(null, "Región de Murcia", null, "https://www.federacionpadelmurcia.com", "https://commons.wikimedia.org/wiki/Special:FilePath/Flag_of_the_Region_of_Murcia.svg?width=80"),
        new(null, "Navarra", null, "https://www.federacionnavarradepadel.com", "https://commons.wikimedia.org/wiki/Special:FilePath/Flag_of_Navarre.svg?width=80"),
        new(null, "País Vasco", null, "https://www.fvpadel.com", "https://commons.wikimedia.org/wiki/Special:FilePath/Flag_of_the_Basque_Country.svg?width=80"),
        new(null, "La Rioja", null, "https://www.padelfederacion.es/Datos_Federacion.asp?Id=19", "https://commons.wikimedia.org/wiki/Special:FilePath/Flag_of_La_Rioja.svg?width=80"),
        new(null, "Comunitat Valenciana", null, "https://padelcv.com", "https://commons.wikimedia.org/wiki/Special:FilePath/Flag_of_the_Valencian_Community_(2x3).svg?width=80"),
    ];
}
