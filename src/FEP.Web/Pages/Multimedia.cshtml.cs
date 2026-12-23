using System.Globalization;
using FEP.Web.Api;
using FEP.Web.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Galerías de fotos y vídeos (antes Archivos_Multimedia de la web de la FEP y Galeria-Multimedia de la de menores, que
/// enseñaban las mismas tablas), por año y categoría. Datos: FEP.Api (contenidos/multimedia/galerias).
/// </summary>
public sealed class MultimediaModel(ContenidoCompeticion contenido) : PageModel
{
    public const int PorPagina = 24;

    /// <summary>Categorías que filtra la API, con su texto.</summary>
    public static readonly IReadOnlyList<(string Clave, string Texto)> Categorias = [("absoluto", "Absoluto"), ("menores", "Menores"), ("veteranos", "Veteranos")];

    [BindProperty(SupportsGet = true)] public int? Anio { get; set; }

    [BindProperty(SupportsGet = true)] public string? Categoria { get; set; }

    [BindProperty(SupportsGet = true)] public int Pagina { get; set; } = 1;

    public IReadOnlyList<int> Anios { get; private set; } = [];

    /// <summary>Las galerías de la página, o <c>null</c> si la API no responde.</summary>
    public PaginaDto<GaleriaDto>? Galerias { get; private set; }

    public int Paginas => Math.Max(1, ((Galerias?.Total ?? 0) + PorPagina - 1) / PorPagina);

    public async Task OnGetAsync(CancellationToken ct)
    {
        Categoria = Categorias.Select(c => c.Clave).FirstOrDefault(c => string.Equals(c, Categoria?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (Anio is < 1900 or > 2100) { Anio = null; }
        Pagina = Math.Clamp(Pagina, 1, 10_000);
        Anios = await contenido.AniosGaleriasAsync(ct) ?? [];
        Galerias = await contenido.GaleriasAsync(Anio, Categoria, Pagina, PorPagina, ct);
    }

    /// <summary>Dirección del listado con estos filtros.</summary>
    public static string Enlace(int? anio, string? categoria, int pagina = 1)
    {
        var q = new List<string>();
        if (anio is { } a) { q.Add(string.Create(CultureInfo.InvariantCulture, $"anio={a}")); }
        if (categoria is not null) { q.Add("categoria=" + categoria); }
        if (pagina > 1) { q.Add(string.Create(CultureInfo.InvariantCulture, $"pagina={pagina}")); }
        return q.Count == 0 ? "multimedia" : "multimedia?" + string.Join('&', q);
    }
}
