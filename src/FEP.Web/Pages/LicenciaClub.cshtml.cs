using FEP.Web.Certificados;
using FEP.Web.Licencias;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Alta y renovación anual de los clubes de La Rioja, que tramita la FEP desde enero de 2027 (antes, a mano en la gestión).
/// FEP.Api comprueba los datos, pone el precio y devuelve el formulario de Redsys; la vuelta es licencia-pago.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class LicenciaClubModel(
    ClienteCertificados api, LimiteCertificados limite, TramiteLicencias tramite, ILogger<LicenciaClubModel> log) : PageModel
{
    /// <summary>Con «alta», el formulario del club nuevo; si no, el de renovación.</summary>
    [BindProperty(SupportsGet = true)] public string? Tipo { get; set; }

    [BindProperty] public string? IdClub { get; set; }
    [BindProperty] public string? Nombre { get; set; }
    [BindProperty] public string? Cif { get; set; }
    [BindProperty] public string? Presidente { get; set; }
    [BindProperty] public string? Direccion { get; set; }
    [BindProperty] public string? Localidad { get; set; }
    [BindProperty] public string? Cp { get; set; }
    [BindProperty] public string? Web { get; set; }
    [BindProperty] public int? CristalCubiertas { get; set; }
    [BindProperty] public int? CristalDescubiertas { get; set; }
    [BindProperty] public int? MuroCubiertas { get; set; }
    [BindProperty] public int? MuroDescubiertas { get; set; }
    [BindProperty] public int? Individuales { get; set; }
    [BindProperty] public string? Contacto { get; set; }
    [BindProperty] public string? Telefono { get; set; }
    [BindProperty] public string? Email { get; set; }
    [BindProperty] public bool AceptaCondiciones { get; set; }

    public bool EsAlta => string.Equals(Tipo, "alta", StringComparison.OrdinalIgnoreCase);

    public FormularioClubWeb? Datos { get; private set; }

    public ClubPedidoWeb? Pedido { get; private set; }

    public string? Error { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (!tramite.RiojaAbierta)
        {
            return Redirect("/renovar-licencia");
        }

        await CargarAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!tramite.RiojaAbierta)
        {
            return Redirect("/renovar-licencia");
        }

        if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
        }
        else
        {
            try
            {
                var ip = BuscoPareja.LimiteBuscoPareja.Ip(HttpContext);
                var (pedido, fallo) = EsAlta
                    ? await api.AltaClubAsync(new AltaClubWeb(
                        Nombre, Cif, Presidente, Contacto, Direccion, Localidad, Cp, Telefono, Email, Web, CristalCubiertas, CristalDescubiertas,
                        MuroCubiertas, MuroDescubiertas, Individuales, AceptaCondiciones), ip, ct)
                    : await api.RenovarClubAsync(new RenovarClubWeb(IdClub, Contacto, Telefono, Email, AceptaCondiciones), ip, ct);
                if (pedido is not null)
                {
                    Pedido = pedido;
                    return Page();
                }

                Error = fallo?.Mensaje;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                log.LogWarning(ex, "FEP.Api no ha respondido al alta o la renovación de un club.");
                Error = "Ahora mismo no se puede tramitar el club. Prueba en unos minutos.";
            }
        }

        await CargarAsync(ct);
        return Page();
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        try
        {
            Datos = await api.FormularioClubAsync(ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al formulario de clubes.");
            Datos = null;
        }
    }
}
