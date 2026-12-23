using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using FEP.Web.Api;
using FEP.Web.Portada;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Una noticia (antes <c>noticia.asp?Idnoticia=N</c>, que sigue funcionando): titular, entradilla, imagen, cuerpo (HTML
/// saneado por FEP.Api), adjuntos y noticias relacionadas. Si la noticia no existe o no está publicada, 404; si la API no
/// responde, un aviso con el enlace a la noticia en la web antigua.
/// </summary>
public sealed partial class NoticiaModel(ClienteFepApi api, ContenidoPortada portada, ILogger<NoticiaModel> log) : PageModel
{
    /// <summary>Web antigua: para las rutas relativas del cuerpo y como respaldo si la API no responde.</summary>
    internal const string WebAntigua = "https://www.padelfederacion.es/";

    [BindProperty(SupportsGet = true)] public int? Id { get; set; }

    /// <summary>Parámetro de la dirección antigua (<c>noticia.asp?Idnoticia=</c>; no distingue mayúsculas).</summary>
    [BindProperty(SupportsGet = true, Name = "Idnoticia")] public int? IdNoticia { get; set; }

    public NoticiaDto? Noticia { get; private set; }

    /// <summary>La API no ha respondido.</summary>
    public bool SinApi { get; private set; }

    /// <summary>Selección, Absoluto, Menores, Veteranos o FEP (como las pestañas de noticias de la portada).</summary>
    public string Categoria { get; private set; } = "FEP";

    /// <summary>El cuerpo con las rutas relativas de la web antigua (<c>refs/…</c>) hechas absolutas.</summary>
    public string? Cuerpo { get; private set; }

    /// <summary>
    /// Noticias de su categoría entre las últimas de la portada: las mismas que salen en su pestaña de «Noticias»
    /// (<c>/#noticias-{categoría}</c>), para que el número coincida. <c>null</c> si no se han podido leer.
    /// </summary>
    public int? DeSuCategoria { get; private set; }

    /// <summary>Tarjetas de «Más de {categoría}»: las de su categoría (sin ella) o, si no hay, las relacionadas de la API.</summary>
    public IReadOnlyList<TarjetaNoticia> Tarjetas { get; private set; } = [];

    /// <summary>Las tarjetas son de su categoría (si no, son las relacionadas por tema de la API).</summary>
    public bool TarjetasDeSuCategoria { get; private set; }

    public int IdPedido => Id ?? IdNoticia ?? 0;

    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (IdPedido <= 0)
        {
            return NotFound();
        }
        try
        {
            Noticia = await api.NoticiaAsync(IdPedido, ct);
        }
        catch (Exception ex) when ((ex is HttpRequestException or TaskCanceledException or JsonException) && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha devuelto la noticia {Id}.", IdPedido);
            SinApi = true;
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return Page();
        }
        if (Noticia is null)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return Page();
        }
        Categoria = Noticia.CircuitoMenores ? "Menores" : NoticiaWeb.Categoria(Noticia.Etiquetas, Noticia.Titulo);
        Cuerpo = RutasAbsolutas(Noticia.CuerpoHtml);
        if (Noticia.CircuitoMenores)
        {
            Tarjetas = [.. (Noticia.Relacionadas ?? []).Take(5).Select(TarjetaNoticia.De)];   // las del circuito no salen en la portada
            return Page();
        }

        // Las últimas noticias van con la caché de la portada (5 min); si la API no las da, quedan las relacionadas.
        var ultimas = await portada.NoticiasAsync(ct);
        var categoria = Categoria;
        var suyas = ultimas?.Where(n => n.Cat == categoria).ToList();
        DeSuCategoria = suyas?.Count;
        var mismas = suyas?.Where(n => n.Id != Noticia.Id).Take(5).Select(TarjetaNoticia.De).ToList() ?? [];
        TarjetasDeSuCategoria = mismas.Count > 0;
        Tarjetas = mismas.Count > 0 ? mismas : [.. (Noticia.Relacionadas ?? []).Take(5).Select(TarjetaNoticia.De)];
        return Page();
    }

    /// <summary>«2 de noviembre de 2026».</summary>
    public static string FechaLarga(DateTime fecha) => fecha.ToString("d 'de' MMMM 'de' yyyy", Es);

    /// <summary>Clase de color de la etiqueta de la categoría (las de la portada).</summary>
    public static string ClaseCategoria(string categoria) => categoria switch
    {
        "Absoluto" => "c-abs",
        "Menores" => "c-men",
        "Veteranos" => "c-vet",
        "Selección" => "c-sel",
        _ => "c-otr",
    };

    /// <summary>Etiqueta corta del tipo de adjunto (<c>pdf</c>, <c>you</c>…) para el icono.</summary>
    public static string TextoTipo(string? tipo) => tipo?.Trim().ToLowerInvariant() switch
    {
        "pdf" => "PDF",
        "xls" => "XLS",
        "doc" => "DOC",
        "ppt" => "PPT",
        "mp3" => "MP3",
        "avi" or "you" => "Vídeo",
        "fac" or "fli" or "pic" or "fot" => "Fotos",
        "tor" => "Torneo",
        _ => "Web",
    };

    /// <summary>Adjunto o enlace: si es relativo, de la carpeta de noticias de la web antigua (como <c>Noticia.asp</c>).</summary>
    public static string? UrlAdjunto(string? url) =>
        string.IsNullOrWhiteSpace(url) ? null
        : url.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? url
        : WebAntigua + "refs/Noticias/" + url.TrimStart('/');

    /// <summary>
    /// <c>src</c> y <c>href</c> relativos del cuerpo (los de la gestión: <c>refs/…</c>, <c>/refs/…</c>, <c>Documentos….asp</c>)
    /// a la web antigua, que es donde están los ficheros. Los absolutos, <c>mailto:</c>, <c>tel:</c> y anclas, tal cual.
    /// </summary>
    internal static string? RutasAbsolutas(string? html) =>
        string.IsNullOrEmpty(html) ? html : RutaRelativa().Replace(html, m => $"{m.Groups[1].Value}=\"{WebAntigua}{m.Groups[2].Value.TrimStart('/')}\"");

    [GeneratedRegex(@"\b(src|href)=""(?!(?:[a-z][a-z0-9+.-]*:|//|#))([^""]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex RutaRelativa();
}

/// <summary>Tarjeta de «Más de {categoría}» en la noticia, venga de la portada o de las relacionadas de la API.</summary>
public sealed record TarjetaNoticia(string Url, string Img, string Titulo, DateTime? Fecha, bool Externo)
{
    private const string SinImagen = "assets/img/logo-fep-negativo.svg";

    internal static TarjetaNoticia De(NoticiaWeb n) => new(
        n.Url, n.Img, n.Titulo,
        DateTime.TryParseExact(n.Fecha, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var f) ? f : null,
        n.Url.StartsWith("http", StringComparison.OrdinalIgnoreCase));

    internal static TarjetaNoticia De(NoticiaResumenDto r) => new(
        NoticiaWeb.EnlaceDe(r.Id, r.Enlace), string.IsNullOrWhiteSpace(r.ImagenUrl) ? SinImagen : r.ImagenUrl, r.Titulo, r.Fecha, r.Externo);
}
