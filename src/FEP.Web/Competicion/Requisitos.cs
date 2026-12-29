namespace FEP.Web.Competicion;

/// <summary>De qué comunidad o provincia tienen que ser los jugadores/as o el club de su licencia en una categoría.</summary>
/// <param name="Categoria">«Absoluta masculina»: solo se dice si no todas piden lo mismo.</param>
public sealed record RequisitoTerritorio(string Categoria, string? ComunidadResidencia, string? ComunidadClub, string? ProvinciaResidencia, string? ProvinciaClub)
{
    private string Texto => string.Join("; ", new[]
    {
        Zona(ComunidadClub) is { } cc ? $"el club de la licencia tiene que ser de {cc}" : null,
        Zona(ProvinciaClub) is { } pc ? $"el club de la licencia tiene que ser de la provincia de {pc}" : null,
        Zona(ComunidadResidencia) is { } cr ? $"hay que residir en {cr}" : null,
        Zona(ProvinciaResidencia) is { } pr ? $"hay que residir en la provincia de {pr}" : null,
    }.OfType<string>());

    /// <summary>«ARAGÓN» → «Aragón». La base de datos los guarda en mayúsculas y algunos, abreviados o sin tilde.</summary>
    private static string? Zona(string? nombre) => string.IsNullOrWhiteSpace(nombre) ? null : nombre.Trim().ToUpperInvariant() switch
    {
        "C.VALENCIANA" or "C. VALENCIANA" => "la Comunidad Valenciana",
        "CASTILLA LA MANCHA" => "Castilla-La Mancha",
        "CASTILLA LEÓN" => "Castilla y León",
        "PAIS VASCO" => "País Vasco",
        "CACERES" => "Cáceres",
        "JAEN" => "Jaén",
        "STA CRUZ DE TENERIFE" => "Santa Cruz de Tenerife",
        _ => Federaciones.SinMayusculas(nombre.Trim()),
    };

    /// <summary>
    /// Una línea si todas las categorías piden lo mismo; si no, una por cada categoría que pida algo. Vacío si no hay ninguno.
    /// </summary>
    public static IReadOnlyList<string> Lineas(IEnumerable<RequisitoTerritorio> categorias)
    {
        var filas = categorias.Select(c => (c.Categoria, c.Texto)).ToList();
        return filas.Select(f => f.Texto).Distinct(StringComparer.Ordinal).Count() == 1
            ? filas[0].Texto.Length == 0 ? [] : [char.ToUpperInvariant(filas[0].Texto[0]) + filas[0].Texto[1..] + "."]
            : [.. filas.Where(f => f.Texto.Length > 0).Select(f => $"{f.Categoria}: {f.Texto}.")];
    }
}
