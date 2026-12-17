using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Altas y renovaciones de licencias: las hacen las federaciones autonómicas y la FEP, desde enero de 2027, las de La Rioja. Sustituye a
/// la renovación de Licencias_TuLicenciaOk.asp y Licencias_RenovarJugador.asp (la consulta de la licencia está en consultar-licencia).
/// Se entra con el número de licencia y la clave personal; FEP.Api dice si se puede renovar y por cuánto, y se paga con
/// tarjeta (Redsys, vuelta en licencia-pago) o por transferencia con el justificante. La clave no se guarda en la web: viaja
/// en el formulario de la página para el segundo paso.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestFormLimits(MultipartBodyLengthLimit = MaximoJustificante + 512 * 1024)]
[RequestSizeLimit(MaximoJustificante + 512 * 1024)]
public sealed class RenovarLicenciaModel(ClienteCertificados api, LimiteCertificados limite, ILogger<RenovarLicenciaModel> log) : PageModel
{
    public const int MaximoJustificante = 5 * 1024 * 1024;

    [BindProperty] public int? Licencia { get; set; }
    [BindProperty] public string? Clave { get; set; }
    [BindProperty] public string? FormaPago { get; set; }
    [BindProperty] public IFormFile? Justificante { get; set; }

    public LicenciaRenovableWeb? Datos { get; private set; }

    public LicenciaPedidaWeb? Pedida { get; private set; }

    public string? Error { get; private set; }

    public void OnGet()
    {
    }

    /// <summary>Paso 1: licencia y clave → si se puede renovar.</summary>
    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (Licencia is not > 0 || string.IsNullOrWhiteSpace(Clave))
        {
            Error = "Escribe tu número de licencia y tu clave personal.";
            return Page();
        }

        if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
            return Page();
        }

        try
        {
            var (datos, fallo) = await api.LicenciaRenovableAsync(Licencia.Value, Clave, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            Datos = datos;
            Error = fallo?.Mensaje;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido a la consulta de una licencia.");
            Error = "Ahora mismo no se puede consultar la licencia. Prueba en unos minutos.";
        }

        return Page();
    }

    /// <summary>Paso 2: renovar con la forma de pago elegida.</summary>
    public async Task<IActionResult> OnPostRenovarAsync(CancellationToken ct)
    {
        if (Licencia is not > 0 || string.IsNullOrWhiteSpace(Clave))
        {
            Error = "Escribe tu número de licencia y tu clave personal.";
            return Page();
        }

        if (Justificante is { Length: > MaximoJustificante })
        {
            Error = $"El justificante no puede pasar de {MaximoJustificante / 1024 / 1024} MB.";
        }
        else if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
        }
        else
        {
            try
            {
                byte[]? archivo = null;
                if (FormaPago == "T" && Justificante is { Length: > 0 })
                {
                    using var memoria = new MemoryStream();
                    await Justificante.CopyToAsync(memoria, ct);
                    archivo = memoria.ToArray();
                }

                var (pedida, fallo) = await api.RenovarLicenciaAsync(Licencia.Value, Clave, FormaPago ?? "", archivo,
                    Justificante is null ? null : Path.GetFileName(Justificante.FileName), BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
                if (pedida is not null)
                {
                    Pedida = pedida;
                    return Page();
                }

                Error = fallo?.Mensaje;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                log.LogWarning(ex, "FEP.Api no ha respondido a la renovación de una licencia.");
                Error = "Ahora mismo no se puede renovar la licencia. Prueba en unos minutos.";
            }
        }

        // Vuelve a enseñar la licencia para que se pueda corregir la forma de pago.
        try
        {
            (Datos, _) = await api.LicenciaRenovableAsync(Licencia.Value, Clave, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido a la consulta de una licencia.");
        }

        return Page();
    }
}
