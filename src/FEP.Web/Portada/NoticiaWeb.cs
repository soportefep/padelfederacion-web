using System.Globalization;
using System.Text;
using System.Text.Json;
using FEP.Web.Api;

namespace FEP.Web.Portada;

/// <summary>
/// Noticia con la forma que espera <c>assets/js/main.js</c> (la de <c>window.FEP_NOTICIAS</c> en <c>noticias.js</c>),
/// para que el bloque de noticias se pinte igual venga de la API o del respaldo.
/// </summary>
/// <param name="Fecha">AAAA-MM-DD.</param>
/// <param name="Cat">Categoría de la portada: Selección, Absoluto, Menores, Veteranos o FEP.</param>
/// <param name="Url">Adónde lleva la noticia.</param>
public sealed partial record NoticiaWeb(int Id, string Fecha, string Cat, string Img, string Titulo, string Resumen, bool Video, string Url)
{
    /// <summary>
    /// camelCase como en <c>noticias.js</c>. El codificador por defecto escapa &lt;, &gt;, &amp; y comillas, así que el
    /// JSON se puede poner dentro de un &lt;script&gt; sin que un titular pueda cerrarlo.
    /// </summary>
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private const string ImagenPorDefecto = "assets/img/logo-fep-negativo.svg";

    /// <summary>Convierte las noticias de la API. Las que no tienen fecha se descartan (la portada las ordena y fecha).</summary>
    internal static IReadOnlyList<NoticiaWeb> DesdeApi(IEnumerable<NoticiaResumenDto> noticias) =>
    [
        .. noticias.Where(n => n.Fecha is not null).Select(n => new NoticiaWeb(
            n.Id,
            n.Fecha!.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Categoria(n.Etiquetas, n.Titulo),
            string.IsNullOrWhiteSpace(n.ImagenUrl) ? ImagenPorDefecto : n.ImagenUrl,
            n.Titulo,
            n.Resumen ?? "",
            EsVideo(n.Etiquetas),
            EnlaceDe(n.Id, n.Enlace)))
    ];

    /// <summary>La noticia en la web nueva (antes <c>noticia.asp?Idnoticia=</c>).</summary>
    internal static string Enlace(int id) => string.Create(CultureInfo.InvariantCulture, $"noticia?id={id}");

    /// <summary>
    /// Adónde lleva una noticia: a su página en la web nueva, salvo que la gestión haya puesto un enlace a otra cosa (una web
    /// externa, una galería…). La API da a las noticias normales el enlace de la web antigua (<c>noticia.asp?Idnoticia=N</c>).
    /// </summary>
    internal static string EnlaceDe(int id, string? enlace) =>
        string.IsNullOrWhiteSpace(enlace) || NoticiaAntigua().IsMatch(enlace) ? Enlace(id) : enlace;

    [System.Text.RegularExpressions.GeneratedRegex(@"(^|/)(noticia\.asp\?idnoticia|(post|noticia\.asp)\?id)=\d+$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)]
    private static partial System.Text.RegularExpressions.Regex NoticiaAntigua();

    /// <summary>
    /// La portada agrupa las noticias en cinco pestañas. Se elige por las etiquetas de la noticia (sin distinguir tildes
    /// ni mayúsculas). Si no tiene ninguna que encaje (desde abril de 2026 la gestión casi no las pone), por palabras del
    /// título (<see cref="PorTitulo"/>); y si tampoco, «FEP».
    /// </summary>
    internal static string Categoria(IReadOnlyList<string>? etiquetas, string? titulo = null)
    {
        var normalizadas = (etiquetas ?? []).Select(Normalizar).ToList();
        foreach (var (clave, categoria) in Categorias)
        {
            if (normalizadas.Exists(e => e.Contains(clave, StringComparison.Ordinal)))
            {
                return categoria;
            }
        }
        return PorTitulo(titulo) ?? "FEP";
    }

    private static readonly (string Clave, string Categoria)[] Categorias =
    [
        ("seleccion", "Selección"), ("menor", "Menores"), ("veteran", "Veteranos"), ("absolut", "Absoluto"),
    ];

    /// <summary>
    /// Respaldo por el título, en este orden (gana el primero que encaje): Menores, Veteranos, Selección, Absoluto. Las
    /// palabras van entre espacios para que sean palabras enteras («tyc» no casa con otra cosa). «Selecciones
    /// autonómicas» son campeonatos entre federaciones, no la Selección Española: van a su categoría o a Absoluto.
    /// </summary>
    private static readonly (string Categoria, string[] Palabras)[] PalabrasTitulo =
    [
        ("Menores", [" menores ", " infantil ", " junior ", " cadete ", " cadetes ", " alevin ", " benjamin ", " tyc ", " promesas ", " cantera "]),
        ("Veteranos", [" veteranos ", " veteranas ", " veterano ", " veterana "]),
        ("Selección", [" seleccion espanola ", " seleccion nacional ", " la seleccion ", " world cup ", " mundial de ", " el mundial ", " mundiales ",
            " copa del mundo ", " copas del mundo ", " campeones del mundo ", " campeonas del mundo ", " europeo ", " qatar "]),
        ("Absoluto", [" absoluto ", " absoluta ", " absolutos ", " absolutas ", " copa de espana ", " ligas autonomicas ",
            " selecciones autonomicas ", " campeonato de espana ", " cto espana "]),
    ];

    /// <summary>Categoría deducida del título, o <c>null</c> si no tiene ninguna palabra clave.</summary>
    internal static string? PorTitulo(string? titulo)
    {
        if (string.IsNullOrWhiteSpace(titulo))
        {
            return null;
        }

        // Signos fuera y espacios simples alrededor: «¡España saluda!» → « espana saluda ».
        var t = " " + string.Join(' ', Normalizar(titulo).Split(
            [' ', '.', ',', ';', ':', '¡', '!', '¿', '?', '«', '»', '"', '\'', '‘', '’', '(', ')', '-', '–', '—', '/'],
            StringSplitOptions.RemoveEmptyEntries)) + " ";
        return PalabrasTitulo.FirstOrDefault(c => c.Palabras.Any(p => t.Contains(p, StringComparison.Ordinal))).Categoria;
    }

    internal static bool EsVideo(IReadOnlyList<string>? etiquetas) =>
        (etiquetas ?? []).Any(e => Normalizar(e).Contains("video", StringComparison.Ordinal));

    private static string Normalizar(string texto)
    {
        var sb = new StringBuilder(texto.Length);
        foreach (var c in texto.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.ToLowerInvariant(c));
            }
        }
        return sb.ToString();
    }
}
