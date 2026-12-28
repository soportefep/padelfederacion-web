using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Pago de una pareja que ya está en la lista y aún no ha pagado: de un TyC Premium de menores o de la Copa por parejas (el
/// «Pagar» de Camp_Parejas_Copa_Inscritos.asp, que llevaba el código secreto en el enlace; aquí va el número). Sustituye a
/// Pagar-Inscripcion.asp de la web del circuito, con la misma dirección (<c>Pagar-Inscripcion?Id=…&amp;IdTorneo=…</c>). FEP.Api
/// da el importe y firma el pago; la inscripción cuenta cuando Redsys lo confirma (<see cref="InscripcionPagoModel"/>).
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PagarInscripcionModel(ClienteCertificados api, LimiteCertificados limite, ILogger<PagarInscripcionModel> log) : PageModel
{
    /// <summary>El torneo (<c>IdPrueba</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? Torneo { get; set; }

    /// <summary>La inscripción (<c>IdInsc</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? Pareja { get; set; }

    /// <summary>La inscripción y el torneo en la dirección de la web del circuito.</summary>
    [BindProperty(SupportsGet = true)] public int? Id { get; set; }

    [BindProperty(SupportsGet = true)] public int? IdTorneo { get; set; }

    /// <summary>La pareja pendiente; <c>null</c> si no lo está (ya ha pagado, ha cerrado el plazo o no existe).</summary>
    public InscripcionPendienteWeb? Datos { get; private set; }

    /// <summary>El pago ya preparado: se pinta el botón que lleva a Redsys.</summary>
    public InscripcionCreadaWeb? Pago { get; private set; }

    public string? Error { get; private set; }

    public bool ApiCaida { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        await CargarAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        await CargarAsync(ct);
        if (Datos is null)
        {
            return Page();
        }

        if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
            return Page();
        }

        try
        {
            var (pago, fallo) = await api.PagarPendienteAsync(Torneo!.Value, Pareja!.Value, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            Pago = pago;
            Error = pago is null ? fallo?.Mensaje ?? "Ahora mismo no se puede pagar la inscripción." : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al preparar el pago de una inscripción pendiente.");
            Error = "Ahora mismo no se puede pagar la inscripción. Prueba en unos minutos.";
        }

        return Page();
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        Torneo ??= IdTorneo;
        Pareja ??= Id;
        if (Torneo is not > 0 || Pareja is not > 0)
        {
            return;
        }

        try
        {
            Datos = (await api.PendientesDePagoAsync(Torneo.Value, ct)).FirstOrDefault(p => p.IdInscripcion == Pareja);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido a las parejas pendientes de pago.");
            ApiCaida = true;
        }
    }
}
