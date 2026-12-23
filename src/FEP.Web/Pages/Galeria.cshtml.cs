using System.Text.Json;
using FEP.Web.Api;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>Una galería con sus fotos o vídeos (antes Multimedia_Previo.asp en la web de menores).</summary>
public sealed class GaleriaModel(ClienteFepApi api, ILogger<GaleriaModel> log) : PageModel
{
    [BindProperty(SupportsGet = true)] public int? Id { get; set; }

    /// <summary>La galería, o <c>null</c> si la API no responde.</summary>
    public GaleriaDetalleDto? Galeria { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (Id is not { } id || id <= 0)
        {
            return NotFound();
        }
        try
        {
            Galeria = await api.GaleriaAsync(id, ct);
            return Galeria is null ? NotFound() : Page();
        }
        catch (Exception ex) when ((ex is HttpRequestException or TaskCanceledException or JsonException) && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha devuelto la galería {Id}.", id);
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return Page();
        }
    }
}
