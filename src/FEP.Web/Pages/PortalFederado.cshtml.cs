using FEP.Web.Federacion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// «Portal de atención al federado/a» (antes Portal-del-Federado, que sigue funcionando como dirección): formulario de
/// consultas, propuestas o proyectos que FEP.Api manda por correo a la FEP. Las reglas las pone la API; aquí se limita
/// cuántas consultas manda cada visitante y se descartan los envíos de robots (campo trampa «Web»).
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class PortalFederadoModel(ClientePortalFederado api, LimitePortalFederado limite, ILogger<PortalFederadoModel> log) : PageModel
{
    /// <summary>Qué manda: Consulta, Propuesta o Proyecto. Va delante del asunto del correo.</summary>
    [BindProperty] public string? Tipo { get; set; }

    [BindProperty] public string? Nombre { get; set; }

    [BindProperty] public string? Email { get; set; }

    [BindProperty] public string? Telefono { get; set; }

    [BindProperty] public string? Asunto { get; set; }

    [BindProperty] public string? Consulta { get; set; }

    [BindProperty] public bool AceptaPrivacidad { get; set; }

    /// <summary>Campo trampa, oculto: solo lo rellenan los robots.</summary>
    [BindProperty] public string? Web { get; set; }

    /// <summary>A quién va, si no es al portal del federado/a (<c>destino</c> de la API).</summary>
    protected virtual string? Destino => null;

    public bool Enviada { get; private set; }

    public string? Error { get; private set; }

    /// <summary>Campo con el error (el que dice la API), para marcarlo en el formulario.</summary>
    public string? Campo { get; private set; }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(Web))
        {
            Enviada = true;   // a un robot no se le dice que se ha descartado
            return Page();
        }

        if (string.IsNullOrWhiteSpace(Nombre) || string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Asunto)
            || string.IsNullOrWhiteSpace(Consulta))
        {
            Error = "Escribe tu nombre, tu email, el asunto y tu consulta.";
            return Page();
        }

        if (!AceptaPrivacidad)
        {
            Error = "Para enviarnos la consulta tienes que aceptar la política de privacidad.";
            Campo = "aceptaPrivacidad";
            return Page();
        }

        if (!limite.Permitir(HttpContext))
        {
            Error = "Has enviado muchas consultas seguidas. Espera un rato y vuelve a intentarlo.";
            return Page();
        }

        var asunto = Tipo is "Consulta" or "Propuesta" or "Proyecto" ? $"{Tipo}: {Asunto.Trim()}" : Asunto;
        try
        {
            var r = await api.EnviarAsync(new ConsultaFederadoWeb(Nombre, Telefono, Email, asunto, Consulta, AceptaPrivacidad, Destino),
                BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            if (r.Ok)
            {
                Enviada = true;
                return Page();
            }

            Error = r.Mensaje;
            Campo = r.Campo;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido a una consulta del Portal de atención al federado/a.");
            Error = "Ahora mismo no podemos enviar tu consulta. Prueba en unos minutos.";
        }
        return Page();
    }
}
