using FEP.Web.Api;
using FEP.Web.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Calendarios de las federaciones territoriales (antes <c>CalendarioFT.asp</c>). Sin federación elegida, las
/// federaciones con sus pruebas del año para elegir una; con <c>?fed=</c>, el calendario de esa federación por meses.
/// </summary>
public sealed class CalendarioTerritorialModel(ContenidoCompeticion contenido) : PageModel
{
    /// <summary>Federación (<c>?fed=</c>, como en la web antigua).</summary>
    [BindProperty(SupportsGet = true)] public int? Fed { get; set; }

    /// <summary>Año pedido (<c>?anio=</c>; la web antigua usaba <c>?ano=</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? Anio { get; set; }

    [BindProperty(SupportsGet = true, Name = "ano")] public int? Ano { get; set; }

    /// <summary>Todas las federaciones territoriales; <c>null</c> si la API no responde.</summary>
    public IReadOnlyList<FederacionDto>? Federaciones { get; private set; }

    /// <summary>La federación elegida, si la hay.</summary>
    public FederacionDto? Federacion { get; private set; }

    /// <summary>Sin federación elegida: pruebas del año de cada federación (las que han respondido).</summary>
    public IReadOnlyDictionary<int, int>? PruebasPorFederacion { get; private set; }

    /// <summary>Con federación elegida: su calendario, o <c>null</c> si la API no responde.</summary>
    public CalendarioPagina? Pagina { get; private set; }

    public int AnioMostrado { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        var ahora = contenido.Ahora;
        Federaciones = await contenido.FederacionesAsync(ct);
        Federacion = Federaciones?.FirstOrDefault(f => f.Id == Fed);

        if (Federacion is null)
        {
            AnioMostrado = Anio ?? Ano ?? ahora.Year;
            if (AnioMostrado is < 1990 or > 2100)
            {
                AnioMostrado = ahora.Year;
            }
            if (Federaciones is not null && await contenido.CalendariosTerritorialesAsync(AnioMostrado, ct) is { } todos)
            {
                PruebasPorFederacion = todos.Calendarios.ToDictionary(c => c.Federacion.Id, c => c.Calendario.Pruebas.Count);
            }
            return;
        }

        // El año pedido (o el actual) aunque la federación no tenga pruebas cargadas de ese año: así no salta a uno
        // antiguo (Madrid solo tiene 2015) y la página enlaza su web. Ese año se añade al selector.
        AnioMostrado = Anio ?? Ano ?? ahora.Year;
        if (AnioMostrado is < 1990 or > 2100)
        {
            AnioMostrado = ahora.Year;
        }
        var anios = (await contenido.AniosAsync(Federacion.Id, ct) ?? []).Append(AnioMostrado).Distinct().OrderDescending().ToList();
        if (await contenido.CalendarioAsync(Federacion.Id, AnioMostrado, ct) is { } cal)
        {
            Pagina = CalendarioPagina.Construir(cal, anios, DateOnly.FromDateTime(ahora.DateTime), ahoraMadrid: ahora.DateTime);
        }
    }
}
