using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Pago con tarjeta de varios equipos de una federación en la Copa (antes Copa_AbonoFed.asp y Copa_AbonoFed_TPV.asp, que
/// sigue funcionando como dirección): se elige la federación, se marcan sus equipos sin pagar y se pagan juntos con un solo
/// pedido. La vuelta de Redsys es la de los demás pagos de equipos (<c>pago-equipos</c>).
/// </summary>
public sealed class PagoCopaModel(ClienteCertificados api, ILogger<PagoCopaModel> log) : PageModel
{
    /// <summary>Torneo (<c>?torneo=</c>, o <c>?idtorneo=</c> de la dirección antigua).</summary>
    [BindProperty(SupportsGet = true, Name = "torneo")] public int? Torneo { get; set; }

    [BindProperty(SupportsGet = true, Name = "idtorneo")] public int? IdTorneoAntiguo { get; set; }

    /// <summary>Federación elegida (<c>?federacion=</c>, o <c>?fed=</c> de la dirección antigua).</summary>
    [BindProperty(SupportsGet = true, Name = "federacion")] public int? Federacion { get; set; }

    [BindProperty(SupportsGet = true, Name = "fed")] public int? FederacionAntigua { get; set; }

    /// <summary>Equipos marcados.</summary>
    [BindProperty] public List<int> Equipos { get; set; } = [];

    public PagoCopaWeb? Datos { get; private set; }

    /// <summary>Lo que se va a pagar, listo para Redsys.</summary>
    public PagoEquiposWeb? Pago { get; private set; }

    public string? Error { get; private set; }

    public bool ApiCaida { get; private set; }

    public int? IdTorneo => Torneo ?? IdTorneoAntiguo;

    public int? IdFederacion => Federacion ?? FederacionAntigua;

    public Task<IActionResult> OnGetAsync(CancellationToken ct) => CargarAsync(ct);

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (IdTorneo is not > 0 || IdFederacion is not > 0)
        {
            return await CargarAsync(ct);
        }

        try
        {
            var (pago, fallo) = await api.PagarCopaAsync(IdTorneo.Value, IdFederacion.Value, Equipos, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            if (pago is not null)
            {
                Pago = pago;
                return Page();
            }

            Error = fallo?.Mensaje;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al preparar el pago de equipos de la Copa.");
            ApiCaida = true;
            return Page();
        }

        return await CargarAsync(ct);
    }

    private async Task<IActionResult> CargarAsync(CancellationToken ct)
    {
        if (IdTorneo is not > 0)
        {
            return Page();
        }

        try
        {
            Datos = await api.CopaAsync(IdTorneo.Value, IdFederacion, ct);
            if (Datos is null)
            {
                Response.StatusCode = StatusCodes.Status404NotFound;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido con los equipos de la Copa.");
            ApiCaida = true;
        }

        return Page();
    }
}
