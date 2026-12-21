using FEP.Web.Api;
using FEP.Web.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Buscador de clubes federados (antes <c>Clubes.asp</c>): por federación, provincia y nombre, con enlace a la ficha de
/// cada club. El formulario va por GET; acepta también los parámetros de la web antigua (<c>fed</c>, <c>textobuscado</c>).
/// </summary>
public sealed class ClubesModel(ContenidoCompeticion contenido) : PageModel
{
    /// <summary>Clubes por página.</summary>
    internal const int PorPagina = 30;

    [BindProperty(SupportsGet = true)] public int? Federacion { get; set; }
    [BindProperty(SupportsGet = true)] public int? Provincia { get; set; }
    [BindProperty(SupportsGet = true)] public string? Texto { get; set; }
    [BindProperty(SupportsGet = true)] public int Pagina { get; set; } = 1;

    [BindProperty(SupportsGet = true, Name = "fed")] public int? Fed { get; set; }
    [BindProperty(SupportsGet = true, Name = "textobuscado")] public string? TextoBuscado { get; set; }

    /// <summary>Federaciones territoriales; vacía si la API no responde.</summary>
    public IReadOnlyList<FederacionDto> Federaciones { get; private set; } = [];

    /// <summary>Provincias del desplegable: las de la federación elegida o todas.</summary>
    public IReadOnlyList<ProvinciaDto> Provincias { get; private set; } = [];

    /// <summary>Resultado; <c>null</c> si no se ha buscado o la API no responde.</summary>
    public PaginaDto<ClubResumenDto>? Resultado { get; private set; }

    /// <summary>Se ha pedido una búsqueda (con algún filtro).</summary>
    public bool Buscado { get; private set; }

    /// <summary>La API no ha respondido.</summary>
    public bool SinApi { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        Federacion ??= Fed is > 0 and < 100 ? Fed : null;
        Texto = (Texto ?? TextoBuscado)?.Trim() is { Length: > 0 } t ? t[..Math.Min(t.Length, 100)] : null;
        if (Federacion is not (> 0 and < 100)) Federacion = null;
        if (Provincia is not (> 0 and < 100)) Provincia = null;
        Pagina = Math.Clamp(Pagina, 1, 10000);

        Federaciones = await contenido.FederacionesAsync(ct) ?? [];
        var provincias = await contenido.ProvinciasAsync(ct) ?? [];
        var comunidad = Federaciones.FirstOrDefault(f => f.Id == Federacion)?.IdComunidad;
        Provincias = comunidad is { } c ? [.. provincias.Where(p => p.IdComunidad == c)] : provincias;
        if (Provincia is { } p && Provincias.Count > 0 && Provincias.All(x => x.Id != p))
        {
            Provincia = null;   // una provincia de otra federación no se combina con esta
        }

        Buscado = Federacion is not null || Provincia is not null || Texto is not null;
        if (!Buscado)
        {
            return;
        }
        Resultado = await contenido.BuscarClubesAsync(Federacion, Provincia, Texto, Pagina, PorPagina, ct);
        SinApi = Resultado is null;
    }

    /// <summary>Enlace a otra página del mismo resultado.</summary>
    public string EnlacePagina(int pagina) =>
        "clubes?" + string.Join('&', new[]
        {
            Federacion is { } f ? $"federacion={f}" : null,
            Provincia is { } p ? $"provincia={p}" : null,
            Texto is { } t ? "texto=" + Uri.EscapeDataString(t) : null,
            pagina > 1 ? $"pagina={pagina}" : null,
        }.Where(x => x is not null));
}
