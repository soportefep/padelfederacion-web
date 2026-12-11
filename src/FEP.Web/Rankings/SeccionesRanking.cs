using System.Globalization;
using FEP.Web.Api;

namespace FEP.Web.Rankings;

/// <summary>Un ranking de la FEP dentro de su sección, con su categoría y su género ya en texto.</summary>
/// <param name="Categoria">Clave de la categoría tal como viene de la API (ABSOLUTO, JUNIOR, CAT35…).</param>
/// <param name="Genero">M, F o X.</param>
public sealed record OpcionRanking(RankingDto Ranking, string Categoria, string CategoriaTexto, string Genero, string GeneroTexto);

/// <summary>
/// Una pestaña de la página de rankings (absoluto, menores, veteranos o silla de ruedas), con sus rankings. Sustituye a
/// <c>Ranking_Absoluto.asp</c>, <c>Ranking_Menores.asp</c>, <c>Ranking_Veteranos.asp</c> y <c>Ranking_Silla_Ruedas.asp</c>.
/// </summary>
public sealed record SeccionRanking(string Clave, string Titulo, string Entradilla, IReadOnlyList<OpcionRanking> Rankings)
{
    /// <summary>Categorías de la sección en su orden (las de menores, de menor a mayor edad; las de veteranos, por edad).</summary>
    public IReadOnlyList<(string Clave, string Texto)> Categorias =>
        [.. Rankings.Select(r => (r.Categoria, r.CategoriaTexto)).Distinct()];

    /// <summary>Géneros con ranking en una categoría (M, F, X).</summary>
    public IReadOnlyList<(string Clave, string Texto)> Generos(string categoria) =>
        [.. Rankings.Where(r => r.Categoria == categoria).Select(r => (r.Genero, r.GeneroTexto)).Distinct()];

    /// <summary>
    /// El ranking pedido; si la categoría o el género no existen, el de la categoría por defecto de la sección y el
    /// primer género (masculino si lo hay).
    /// </summary>
    public OpcionRanking? Elegir(string? categoria, string? genero)
    {
        var cat = categoria?.Trim().ToUpperInvariant();
        var g = genero?.Trim().ToUpperInvariant();
        if (!Rankings.Any(r => r.Categoria == cat))
        {
            cat = SeccionesRanking.CategoriaPorDefecto.GetValueOrDefault(Clave) is { } d && Rankings.Any(r => r.Categoria == d)
                ? d
                : Rankings.FirstOrDefault()?.Categoria;
        }
        var deLaCategoria = Rankings.Where(r => r.Categoria == cat).ToList();
        return deLaCategoria.FirstOrDefault(r => r.Genero == g) ?? deLaCategoria.FirstOrDefault();
    }
}

/// <summary>Reparte los rankings de la FEP (<c>/competicion/rankings/tipos?federacion=0</c>) en las pestañas de la página.</summary>
public static class SeccionesRanking
{
    /// <summary>Ranking de pádel en silla de ruedas (tipo 15 de la FEP).</summary>
    internal const int TipoSilla = 15;

    /// <summary>Pestañas en su orden: clave, título y entradilla.</summary>
    internal static readonly (string Clave, string Titulo, string Entradilla)[] Orden =
    [
        ("absoluto", "Ranking Único Absoluto",
            "Clasificación oficial de la FEP de los jugadores y jugadoras absolutos: suma los mejores resultados en las pruebas puntuables de los últimos 12 meses."),
        ("menores", "Ranking de Menores",
            "Ranking del Circuito FEP de Menores por categoría de edad: benjamín, alevín, infantil, cadete y junior."),
        ("veteranos", "Ranking de Veteranos",
            "Ranking del Circuito FEP de Veteranos: el ranking único de veteranos y el de cada categoría de edad."),
        ("silla", "Ranking de Pádel en Silla de Ruedas",
            "Clasificación de pádel en silla de ruedas de la FEP. El average lo forman los 10 mejores torneos."),
    ];

    internal static readonly IReadOnlyDictionary<string, string> CategoriaPorDefecto = new Dictionary<string, string>
    {
        ["menores"] = "JUNIOR",
        ["veteranos"] = "CAT",
    };

    private static readonly string[] OrdenMenores = ["BENJAMIN", "ALEVIN", "INFANTIL", "CADETE", "JUNIOR"];

    private static readonly IReadOnlyDictionary<string, string> TextoCategoria = new Dictionary<string, string>
    {
        ["ABSOLUTO"] = "Absoluto",
        ["BENJAMIN"] = "Benjamín",
        ["ALEVIN"] = "Alevín",
        ["INFANTIL"] = "Infantil",
        ["CADETE"] = "Cadete",
        ["JUNIOR"] = "Junior",
        ["CAT"] = "Único veteranos",
    };

    /// <summary>Texto de un género del ranking.</summary>
    public static string TextoGenero(string? genero) => genero?.Trim().ToUpperInvariant() switch
    {
        "M" => "Masculino",
        "F" => "Femenino",
        _ => "Mixto",
    };

    /// <summary>Texto de una categoría: «Junior», «+35», «Único veteranos»…</summary>
    public static string TextoDeCategoria(string categoria) =>
        TextoCategoria.TryGetValue(categoria, out var t) ? t
        : categoria.StartsWith("CAT", StringComparison.Ordinal) && int.TryParse(categoria.AsSpan(3), NumberStyles.None, CultureInfo.InvariantCulture, out var edad)
            ? $"+{edad}"
            : CultureInfo.GetCultureInfo("es-ES").TextInfo.ToTitleCase(categoria.ToLowerInvariant());

    /// <summary>Pestaña de un ranking (absoluto, menores, veteranos o silla); <c>null</c> si no va en ninguna.</summary>
    public static string? SeccionDe(RankingDto r)
    {
        if (r.Tipo == TipoSilla || r.Nombre.Contains("SILLA", StringComparison.OrdinalIgnoreCase))
        {
            return "silla";
        }
        return r.Modalidad?.Trim().ToUpperInvariant() switch
        {
            "ABSOLUTO" => "absoluto",
            "MENORES" => "menores",
            "VETERANOS" => "veteranos",
            _ => null,
        };
    }

    /// <summary>Las pestañas con algún ranking, en su orden.</summary>
    public static IReadOnlyList<SeccionRanking> Construir(IEnumerable<RankingDto> rankings)
    {
        var lista = rankings.Where(r => r.Federacion == 0).ToList();
        return [.. Orden
            .Select(s => new SeccionRanking(s.Clave, s.Titulo, s.Entradilla, [.. lista
                .Where(r => SeccionDe(r) == s.Clave)
                .Select(Opcion)
                .OrderBy(o => OrdenCategoria(o.Categoria)).ThenBy(o => o.Categoria, StringComparer.Ordinal)
                .ThenBy(o => OrdenGenero(o.Genero)).ThenBy(o => o.Ranking.Tipo)]))
            .Where(s => s.Rankings.Count > 0)];
    }

    private static OpcionRanking Opcion(RankingDto r)
    {
        var cat = string.IsNullOrWhiteSpace(r.Categoria) ? "ABSOLUTO" : r.Categoria.Trim().ToUpperInvariant();
        var g = r.Genero?.Trim().ToUpperInvariant() is "M" or "F" ? r.Genero.Trim().ToUpperInvariant() : "X";
        return new(r, cat, TextoDeCategoria(cat), g, TextoGenero(g));
    }

    private static int OrdenCategoria(string c)
    {
        var i = Array.IndexOf(OrdenMenores, c);
        if (i >= 0)
        {
            return i;
        }
        if (c == "CAT")
        {
            return 0;
        }
        return c.StartsWith("CAT", StringComparison.Ordinal) && int.TryParse(c.AsSpan(3), NumberStyles.None, CultureInfo.InvariantCulture, out var edad)
            ? edad
            : 1000;
    }

    private static int OrdenGenero(string g) => g switch { "M" => 0, "F" => 1, _ => 2 };
}
