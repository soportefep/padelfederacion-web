using System.Globalization;
using FEP.Web.Api;
using FEP.Web.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>Circulares de la FEP (antes Documentos_Circulares.asp), de la más reciente a la más antigua, con filtros.</summary>
public sealed class CircularesModel(ContenidoCompeticion contenido) : PageModel
{
    public const int PorPagina = 50;

    [BindProperty(SupportsGet = true)] public int? Anio { get; set; }
    [BindProperty(SupportsGet = true)] public int? Mes { get; set; }
    [BindProperty(SupportsGet = true)] public string? Texto { get; set; }
    [BindProperty(SupportsGet = true)] public int Pagina { get; set; } = 1;

    public IReadOnlyList<int> Anios { get; private set; } = [];
    public PaginaDto<CircularDto>? Resultado { get; private set; }

    public bool Filtrado => Anio is not null || Mes is not null || Texto is not null;

    public static string NombreMes(int mes) =>
        CultureInfo.GetCultureInfo("es-ES").DateTimeFormat.GetMonthName(mes) is var n && n.Length > 0 ? char.ToUpperInvariant(n[0]) + n[1..] : "";

    public async Task OnGetAsync(CancellationToken ct)
    {
        if (Anio is not (> 1990 and < 2200)) Anio = null;
        if (Mes is not (>= 1 and <= 12)) Mes = null;
        Texto = Texto?.Trim() is { Length: > 0 } t ? t[..Math.Min(t.Length, 100)] : null;
        Pagina = Math.Clamp(Pagina, 1, 10000);

        Anios = await contenido.AniosCircularesAsync(ct) ?? [];
        Resultado = await contenido.CircularesAsync(Anio, Mes, Texto, Pagina, PorPagina, ct);
    }

    /// <summary>Enlace a otra página con los mismos filtros.</summary>
    public string EnlacePagina(int pagina)
    {
        var q = new List<string>();
        if (Anio is { } a) q.Add(string.Create(CultureInfo.InvariantCulture, $"anio={a}"));
        if (Mes is { } m) q.Add(string.Create(CultureInfo.InvariantCulture, $"mes={m}"));
        if (Texto is { } t) q.Add("texto=" + Uri.EscapeDataString(t));
        if (pagina > 1) q.Add(string.Create(CultureInfo.InvariantCulture, $"pagina={pagina}"));
        return q.Count == 0 ? "circulares" : "circulares?" + string.Join('&', q);
    }
}
