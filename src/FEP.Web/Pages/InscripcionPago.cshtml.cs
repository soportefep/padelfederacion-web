using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Vuelta del pago de la inscripción de una pareja (la URLOK y URLKO de Redsys). Sustituye a Camp_Parejas_TPV_OK.asp, que
/// daba por pagada la inscripción con solo visitar la dirección: aquí se manda a FEP.Api la respuesta firmada que Redsys
/// añade a la dirección y solo cuenta si la firma es la del comercio. Redsys avisa además a FEP.Api por su lado
/// (notificación), así que la inscripción queda pagada aunque no se vuelva a esta página.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[IgnoreAntiforgeryToken]   // Redsys puede volver con un POST desde su dominio; lo que vale es su firma.
public sealed class InscripcionPagoModel(
    ClienteCertificados api, Competicion.ContenidoCompeticion contenido, ILogger<InscripcionPagoModel> log) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "Ds_SignatureVersion")] public string? VersionFirma { get; set; }
    [BindProperty(SupportsGet = true, Name = "Ds_MerchantParameters")] public string? Parametros { get; set; }
    [BindProperty(SupportsGet = true, Name = "Ds_Signature")] public string? Firma { get; set; }

    public PagoInscripcionWeb? Pago { get; private set; }

    public string? Error { get; private set; }

    public bool ApiCaida { get; private set; }

    public Task<IActionResult> OnGetAsync(CancellationToken ct) => ConfirmarAsync(ct);

    public Task<IActionResult> OnPostAsync(CancellationToken ct) => ConfirmarAsync(ct);

    private async Task<IActionResult> ConfirmarAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(Parametros) || string.IsNullOrWhiteSpace(Firma))
        {
            Error = "Falta la respuesta del pago.";
            return Page();
        }

        try
        {
            var (pago, fallo) = await api.ConfirmarPagoInscripcionAsync(VersionFirma, Parametros, Firma, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            Pago = pago;
            Error = fallo?.Mensaje;
            if (pago is { Pagada: true })
            {
                contenido.OlvidarInscritos(pago.IdTorneo);   // que la ficha la enseñe ya
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al confirmar el pago de una inscripción.");
            ApiCaida = true;
        }

        return Page();
    }
}
