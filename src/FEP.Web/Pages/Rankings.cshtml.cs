using System.Globalization;
using FEP.Web.Api;
using FEP.Web.Buscadores;
using FEP.Web.Rankings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Rankings de la FEP (antes <c>Ranking_Absoluto.asp</c>, <c>Ranking_Menores.asp</c>, <c>Ranking_Veteranos.asp</c> y
/// <c>Ranking_Silla_Ruedas.asp</c>, que siguen llevando aquí): una pestaña por sección, la categoría y el género en la
/// dirección (<c>/rankings?s=menores&amp;cat=CADETE&amp;g=F</c>), la clasificación completa por páginas de 100 y un
/// buscador por nombre o licencia dentro del ranking elegido.
/// </summary>
public sealed class RankingsModel(ContenidoRankings contenido, LimiteBusquedas limite) : PageModel
{
    /// <summary>Pestaña de cada dirección de la web actual.</summary>
    internal static readonly IReadOnlyDictionary<string, string> RutasAntiguas = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["/Ranking_Absoluto"] = "absoluto",
        ["/Ranking_Absoluto.asp"] = "absoluto",
        ["/Ranking_Menores"] = "menores",
        ["/Ranking_Menores.asp"] = "menores",
        ["/Ranking_Veteranos"] = "veteranos",
        ["/Ranking_Veteranos.asp"] = "veteranos",
        ["/Ranking_Silla_Ruedas"] = "silla",
        ["/Ranking_Silla_Ruedas.asp"] = "silla",
    };

    /// <summary>absoluto (por defecto), menores, veteranos o silla.</summary>
    [BindProperty(SupportsGet = true, Name = "s")] public string? Seccion { get; set; }

    [BindProperty(SupportsGet = true)] public string? Cat { get; set; }

    [BindProperty(SupportsGet = true, Name = "g")] public string? Genero { get; set; }

    [BindProperty(SupportsGet = true)] public string? Q { get; set; }

    [BindProperty(SupportsGet = true)] public int Pagina { get; set; } = 1;

    /// <summary>Todas las pestañas; <c>null</c> si la API no responde.</summary>
    public IReadOnlyList<SeccionRanking>? Secciones { get; private set; }

    public SeccionRanking? Activa { get; private set; }

    public OpcionRanking? Elegido { get; private set; }

    /// <summary>La página de la clasificación (sin búsqueda).</summary>
    public PaginaDto<PuestoRankingDto>? Clasificacion { get; private set; }

    /// <summary>Lo encontrado con <see cref="Q"/>.</summary>
    public IReadOnlyList<PuestoRankingDto>? Encontrados { get; private set; }

    public string? Aviso { get; private set; }

    public int TotalPaginas => Clasificacion is { } c ? Math.Max(1, (int)Math.Ceiling(c.Total / (double)ContenidoRankings.PorPagina)) : 1;

    /// <summary>Los tres primeros, para el podio: solo en la primera página y sin búsqueda.</summary>
    public IReadOnlyList<PuestoRankingDto> Podio => Pagina == 1 && Encontrados is null && Clasificacion?.Items is { } items
        ? [.. items.Where(p => p.Posicion is >= 1 and <= 3).Take(3)]
        : [];

    /// <summary>Iniciales para la foto que falta: las de las dos primeras palabras del nombre.</summary>
    public static string Iniciales(string nombre) =>
        string.Concat(nombre.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpperInvariant(p[0])));

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        Seccion ??= RutasAntiguas.GetValueOrDefault(Request.Path.Value ?? "");
        Secciones = await contenido.SeccionesAsync(ct);
        if (Secciones is null)
        {
            return Page();
        }

        Activa = Secciones.FirstOrDefault(s => string.Equals(s.Clave, Seccion, StringComparison.OrdinalIgnoreCase))
            ?? Secciones.FirstOrDefault();
        Elegido = Activa?.Elegir(Cat, Genero);
        if (Elegido is null)
        {
            return Page();
        }

        var q = Q?.Trim() ?? "";
        if (q.Length > 0)
        {
            await BuscarAsync(Elegido.Ranking.Tipo, q, ct);
            return Page();
        }

        Pagina = Math.Clamp(Pagina, 1, 10_000);
        Clasificacion = await contenido.ClasificacionAsync(Elegido.Ranking.Tipo, Pagina, ct);
        return Page();
    }

    private async Task BuscarAsync(int tipo, string q, CancellationToken ct)
    {
        var esLicencia = int.TryParse(q, NumberStyles.None, CultureInfo.InvariantCulture, out var l) && l > 0;
        var palabras = q.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (!esLicencia && (palabras.Sum(p => p.Length) < BuscarRankingModel.MinimoLetras || palabras.Length > 5))
        {
            Aviso = $"Escribe al menos {BuscarRankingModel.MinimoLetras} letras del nombre (hasta 5 palabras) o el número de licencia.";
            return;
        }
        if (!limite.Permitir(HttpContext))
        {
            Aviso = "Has hecho muchas búsquedas seguidas. Espera un minuto y vuelve a intentarlo.";
            return;
        }

        Encontrados = await contenido.BuscarAsync(tipo, esLicencia ? null : q, esLicencia ? l : null, ct);
        if (Encontrados is null)
        {
            Aviso = "El buscador del ranking no está disponible ahora mismo. Prueba en unos minutos.";
        }
    }

    /// <summary>Dirección de un ranking: pestaña y, si se indican, categoría, género y página.</summary>
    public static string Enlace(string seccion, string? cat = null, string? genero = null, int pagina = 1)
    {
        var partes = new List<string> { "s=" + Uri.EscapeDataString(seccion) };
        if (cat is not null)
        {
            partes.Add("cat=" + Uri.EscapeDataString(cat));
        }
        if (genero is not null)
        {
            partes.Add("g=" + Uri.EscapeDataString(genero));
        }
        if (pagina > 1)
        {
            partes.Add(string.Create(CultureInfo.InvariantCulture, $"pagina={pagina}"));
        }
        return "rankings?" + string.Join("&", partes);
    }
}
