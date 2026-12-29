namespace FEP.Web.Competicion;

/// <summary>De qué comunidad o provincia tienen que ser los jugadores/as o el club de su licencia en una categoría.</summary>
/// <param name="Categoria">«Absoluta masculina»: solo se dice si no todas piden lo mismo.</param>
public sealed record RequisitoTerritorio(string Categoria, string? ComunidadResidencia, string? ComunidadClub, string? ProvinciaResidencia, string? ProvinciaClub)
{
    private string Texto => string.Join("; ", new[]
    {
        ComunidadClub is { Length: > 0 } cc ? $"el club de la licencia tiene que ser de {cc}" : null,
        ProvinciaClub is { Length: > 0 } pc ? $"el club de la licencia tiene que ser de la provincia de {pc}" : null,
        ComunidadResidencia is { Length: > 0 } cr ? $"hay que residir en {cr}" : null,
        ProvinciaResidencia is { Length: > 0 } pr ? $"hay que residir en la provincia de {pr}" : null,
    }.OfType<string>());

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
