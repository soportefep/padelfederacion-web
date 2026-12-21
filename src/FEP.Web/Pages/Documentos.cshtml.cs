using System.Text.RegularExpressions;
using FEP.Web.Api;
using FEP.Web.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Documentos de un apartado de normativa (antes Documentos_Reglamentos.asp, Documentos_Estatutos.asp…): una sola página
/// que sirve todas las rutas de <see cref="Secciones"/>; el apartado sale de la dirección pedida.
/// </summary>
public sealed partial class DocumentosModel(ContenidoCompeticion contenido) : PageModel
{
    /// <summary>Un apartado: su ruta, título, entradilla, categorías de la API y direcciones antiguas que lleva a él.</summary>
    public sealed record Seccion(string Ruta, string Titulo, string Entradilla, string[] Categorias, string[] Antiguas);

    public static readonly IReadOnlyList<Seccion> Secciones =
    [
        new("reglamentos", "Reglamentos y normativas",
            "El Reglamento Técnico General, los reglamentos de la FEP y sus modificaciones, y las normativas en vigor.",
            ["reglamentos", "normativas"], ["Documentos_Reglamentos.asp", "Documentos_Normativas.asp", "normativas"]),
        new("estatutos", "Estatutos", "Los estatutos de la Federación Española de Pádel.",
            ["estatutos"], ["Documentos_Estatutos.asp", "Estatutos.asp"]),
        new("memorias", "Memorias deportivas", "La memoria deportiva de cada temporada de la FEP.",
            ["memorias"], ["Documentos_Memorias.asp", "Memorias_Deportivas"]),
        new("ayudas", "Ayudas", "Ayudas de la FEP a deportistas y equipos.",
            ["ayudas"], ["Documentos_Ayudas.asp"]),
        new("mantenimiento-pistas", "Mantenimiento de pistas", "Buenas prácticas para instalar y mantener pistas de pádel.",
            ["mantenimiento"], ["Documentos_Mantenimiento.asp", "Mantenimiento_Pistas"]),
        new("tarifas-arbitraje", "Tarifas de arbitraje", "Las tarifas de los jueces árbitros de las competiciones de la FEP.",
            ["tarifas-arbitraje"], ["Documentos_Tarifas.asp"]),
    ];

    /// <summary>Pestañas de la cabecera de normativa (con las circulares, que tienen su página).</summary>
    public static readonly IReadOnlyList<(string Href, string Texto)> Pestanas =
    [
        ("reglamentos", "Reglamentos"), ("circulares", "Circulares"), ("estatutos", "Estatutos"), ("memorias", "Memorias"),
        ("ayudas", "Ayudas"), ("mantenimiento-pistas", "Mantenimiento de pistas"), ("tarifas-arbitraje", "Tarifas de arbitraje"),
    ];

    /// <summary>Todas las rutas que sirve esta página (la principal, «reglamentos», va en el @page).</summary>
    public static IEnumerable<string> Rutas => Secciones.SelectMany(s => s.Antiguas.Prepend(s.Ruta)).Where(r => r != "reglamentos");

    public Seccion Apartado { get; private set; } = Secciones[0];

    /// <summary>Documentos por categoría (en el orden de <see cref="Seccion.Categorias"/>); <c>null</c> si la API no responde.</summary>
    public IReadOnlyList<(string Categoria, IReadOnlyList<DocumentoWebDto> Documentos)>? Grupos { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        var ruta = (Request.Path.Value ?? "").Trim('/');
        Apartado = Secciones.FirstOrDefault(s => s.Antiguas.Prepend(s.Ruta).Contains(ruta, StringComparer.OrdinalIgnoreCase)) ?? Secciones[0];

        var grupos = new List<(string, IReadOnlyList<DocumentoWebDto>)>();
        foreach (var categoria in Apartado.Categorias)
        {
            if (await contenido.DocumentosAsync(categoria, ct) is not { } docs)
            {
                return Page();   // sin API: Grupos se queda en null
            }
            grupos.Add((categoria, [.. docs.Elementos.Where(d => Enlace(d.Url) is not null)]));
        }
        Grupos = grupos;
        return Page();
    }

    /// <summary>Solo enlaces http(s); cualquier otra cosa no se pinta.</summary>
    public static string? Enlace(string? url) =>
        Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp) ? u.AbsoluteUri : null;

    /// <summary>Título en una línea (en la gestión hay saltos de línea y espacios dobles).</summary>
    public static string Titulo(string texto) => Espacios().Replace(texto, " ").Trim();

    /// <summary>Tipo de fichero para mostrar (PDF, DOCX…), de la gestión o de la extensión del enlace.</summary>
    public static string? TipoFichero(DocumentoWebDto d)
    {
        var tipo = d.Tipo?.Trim();
        if (string.IsNullOrEmpty(tipo) && Enlace(d.Url) is { } u)
        {
            tipo = Path.GetExtension(new Uri(u).AbsolutePath).TrimStart('.');
        }
        return string.IsNullOrEmpty(tipo) || tipo.Length > 5 ? null : tipo.ToUpperInvariant();
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Espacios();
}
