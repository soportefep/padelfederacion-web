using FEP.Web.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Calendario FEP (antes <c>Calendario.asp</c>, <c>CalendarioFEP.asp</c> y las copias de menores y veteranos): las
/// pruebas de un año por meses, con filtros por categoría en el navegador, los PDF y la licitación.
/// </summary>
public sealed class CalendarioModel(ContenidoCompeticion contenido) : PageModel
{
    /// <summary>Año pedido (<c>?anio=</c>; la web antigua usaba <c>?ano=</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? Anio { get; set; }

    [BindProperty(SupportsGet = true, Name = "ano")] public int? Ano { get; set; }

    /// <summary>El calendario, o <c>null</c> si la API no responde.</summary>
    public CalendarioPagina? Pagina { get; private set; }

    /// <summary>Año que se ha intentado pintar.</summary>
    public int AnioMostrado { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        var ahora = contenido.Ahora;
        var anios = await contenido.AniosAsync(ct) ?? [];
        var pedido = Anio ?? Ano;
        AnioMostrado = CalendarioPagina.ElegirAnio(pedido, anios, ahora.Year);
        // Sin año pedido y con la temporada actual ya jugada, la siguiente (si la gestión la ha hecho visible).
        if (pedido is null && AnioMostrado == ahora.Year && anios.Contains(ahora.Year + 1)
            && await contenido.CalendarioAsync(ahora.Year, ct) is { } actual
            && CalendarioPagina.Terminada(actual.Pruebas, DateOnly.FromDateTime(ahora.DateTime)))
        {
            AnioMostrado = ahora.Year + 1;
        }

        // Calendario y torneos de la temporada a la vez: de los torneos salen el cartel y el plazo de inscripción.
        var calendario = contenido.CalendarioAsync(AnioMostrado, ct);
        var torneos = contenido.TorneosAsync(AnioMostrado, ct);
        if (await calendario is { } cal)
        {
            Pagina = CalendarioPagina.Construir(cal, anios, DateOnly.FromDateTime(ahora.DateTime), await torneos, ahora.DateTime);
        }
    }
}
