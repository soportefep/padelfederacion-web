using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Vuelta del pago de una licencia (la URLOK y URLKO de Redsys). Sustituye a Licencias_TPV_Ok.asp y Licencias_TPV_Jugador.asp,
/// que daban por pagada la licencia con la respuesta sin comprobar: aquí se manda a FEP.Api la respuesta firmada de Redsys y
/// solo cuenta si la firma es la del comercio. Redsys avisa además a FEP.Api por su lado (notificación), así que la
/// licencia queda pagada aunque no se vuelva a esta página.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[IgnoreAntiforgeryToken]   // Redsys puede volver con un POST desde su dominio; lo que vale es su firma.
public sealed class LicenciaPagoModel(ClienteCertificados api, ILogger<LicenciaPagoModel> log) : PageModel
{
    [BindProperty(SupportsGet = true, Name = "Ds_SignatureVersion")] public string? VersionFirma { get; set; }
    [BindProperty(SupportsGet = true, Name = "Ds_MerchantParameters")] public string? Parametros { get; set; }
    [BindProperty(SupportsGet = true, Name = "Ds_Signature")] public string? Firma { get; set; }

    public PagoLicenciaWeb? Pago { get; private set; }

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
            var (pago, fallo) = await api.ConfirmarPagoLicenciaAsync(VersionFirma, Parametros, Firma, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            Pago = pago;
            Error = fallo?.Mensaje;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al confirmar el pago de una licencia.");
            ApiCaida = true;
        }

        return Page();
    }
}
