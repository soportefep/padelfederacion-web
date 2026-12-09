using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// «Solicita tu clave» (antes Licencias_SolicitaClave.asp, que sigue funcionando como dirección): la clave personal de la
/// licencia, la de firmar las autorizaciones, los certificados y «Busco pareja», se manda al email de la licencia si
/// quien la pide da el DNI y la fecha de nacimiento del titular. La clave nunca se enseña en la página. Las reglas las
/// pone FEP.Api; aquí se limita cuántas peticiones hace cada visitante.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SolicitarClaveModel(ClienteCertificados api, LimiteCertificados limite, ILogger<SolicitarClaveModel> log) : PageModel
{
    /// <summary>Tipos de licencia que se pueden elegir.</summary>
    public static readonly IReadOnlyList<(string Valor, string Texto)> Tipos =
        [("J", "Jugador/a"), ("S", "Jugador/a en silla"), ("T", "Técnico/a"), ("A", "Juez-árbitro")];

    [BindProperty(SupportsGet = true)] public int? Licencia { get; set; }

    [BindProperty] public string Tipo { get; set; } = "J";

    [BindProperty] public string? Dni { get; set; }

    [BindProperty] public DateOnly? FechaNacimiento { get; set; }

    /// <summary>A qué email se ha mandado (oculto en parte).</summary>
    public string? Enviada { get; private set; }

    public string? Error { get; private set; }

    /// <summary>La licencia no tiene email: hay que pedírselo a la federación autonómica.</summary>
    public bool SinEmail { get; private set; }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (Licencia is not > 0 || string.IsNullOrWhiteSpace(Dni) || FechaNacimiento is null)
        {
            Error = "Escribe tu número de licencia, tu DNI con la letra y tu fecha de nacimiento.";
            return Page();
        }

        if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
            return Page();
        }

        try
        {
            var (email, fallo) = await api.SolicitarClaveAsync(Licencia, Tipos.Any(t => t.Valor == Tipo) ? Tipo : "J", Dni, FechaNacimiento,
                BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            if (fallo is null)
            {
                Enviada = email ?? "el email de tu licencia";
                return Page();
            }

            Error = fallo.Mensaje;
            SinEmail = fallo.Motivo == "sin-email";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido a la petición de la clave personal.");
            Error = "Ahora mismo no podemos mandarte la clave. Prueba en unos minutos.";
        }
        return Page();
    }
}
