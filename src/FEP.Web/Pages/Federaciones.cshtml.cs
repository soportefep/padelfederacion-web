using FEP.Web.Api;
using FEP.Web.Competicion;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Federaciones autonómicas (antes <c>Federaciones.asp</c>): todas, con su bandera, para entrar en la ficha de cada una,
/// y la reserva de la herramienta Zoom que la FEP comparte con ellas.
/// </summary>
public sealed class FederacionesModel(ContenidoCompeticion contenido) : PageModel
{
    /// <summary>Federaciones territoriales por nombre; <c>null</c> si la API no responde.</summary>
    public IReadOnlyList<FederacionDto>? Federaciones { get; private set; }

    public async Task OnGetAsync(CancellationToken ct) => Federaciones = await contenido.FederacionesAsync(ct);
}
