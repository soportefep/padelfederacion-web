using FEP.Web.Api;
using FEP.Web.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Ficha de una federación (antes <c>Datos_Federacion.asp?Id=</c>; 0 = la FEP, con los datos de toda España): presidencia,
/// dirección y contacto, y las licencias y clubes del año con su evolución, género y edades.
/// </summary>
public sealed class FederacionModel(ContenidoCompeticion contenido) : PageModel
{
    /// <summary>Identificador de la federación (<c>?id=</c>, como en la dirección antigua <c>?Id=</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? Id { get; set; }

    public FederacionDetalleDto? Ficha { get; private set; }

    /// <summary>Licencias y clubes del año; <c>null</c> si la API no los da (la ficha se ve igual, con un aviso).</summary>
    public EstadisticasFederacionDto? Estadisticas { get; private set; }

    /// <summary>La API no ha respondido al pedir la ficha.</summary>
    public bool SinApi { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (Id is not { } id || id is < 0 or > 99)
        {
            return NotFound();
        }

        var ficha = contenido.FichaFederacionAsync(id, ct);
        var estadisticas = contenido.EstadisticasFederacionAsync(id, ct);
        var (valor, resultado) = await ficha;
        if (resultado == ResultadoFicha.NoExiste)
        {
            return NotFound();
        }

        Ficha = valor;
        SinApi = resultado == ResultadoFicha.Error;
        Estadisticas = (await estadisticas).Valor;
        return Page();
    }
}
