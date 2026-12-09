using FEP.Web.Certificados;
using FEP.Web.Portada;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Certificado de participación de un jugador inscrito en un torneo por equipos (antes
/// Camp_Equipos_Certificado_Acceso.asp?Id=…, que sigue funcionando con la misma dirección). Es el certificado de que el
/// jugador va a participar, para pedirlo antes del torneo. El jugador escribe la clave personal de su licencia y se
/// descarga el PDF, que se compone en memoria (no se guarda). Antes tiene que haber firmado las autorizaciones
/// (Camp_Equipos_Firmar_Acceso.asp de la web actual). Las reglas las pone FEP.Api; aquí se limita cuántas peticiones
/// hace cada visitante.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CertificadoModel(ClienteCertificados api, LimiteCertificados limite, TimeProvider reloj, ILogger<CertificadoModel> log) : PageModel
{
    /// <summary>Firma de las autorizaciones en la web actual (hace falta antes del certificado).</summary>
    public const string UrlFirmar = "https://www.padelfederacion.es/Camp_Equipos_Firmar_Acceso.asp?Id=";

    /// <summary>Las autorizaciones se firman como mucho estas horas antes del inicio del torneo (como en FEP.Api).</summary>
    public const int HorasFirmaAntesDelInicio = 24;

    /// <summary>
    /// Si aún se pueden firmar las autorizaciones: hasta 24 horas antes de las 00:00 (hora de Madrid) del día que empieza
    /// el torneo (solo se sabe el día). Sin fecha de inicio, no se cierra: lo decide la página de firma.
    /// </summary>
    public static bool FirmaAbierta(DateOnly? inicio, DateTime ahoraMadrid) =>
        inicio is not { } i || ahoraMadrid < i.ToDateTime(TimeOnly.MinValue).AddHours(-HorasFirmaAntesDelInicio);

    /// <summary>Jugador inscrito (<c>IdTJ</c>; <c>?Id=</c> en la web antigua: no distingue mayúsculas).</summary>
    [BindProperty(SupportsGet = true)] public int? Id { get; set; }

    [BindProperty] public string? Clave { get; set; }

    /// <summary>Por qué no se ha podido (clave, límite, autorizaciones sin firmar, API caída).</summary>
    public string? Error { get; private set; }

    /// <summary>La API dice que faltan las autorizaciones: se destaca el enlace para firmarlas.</summary>
    public bool SinFirmar { get; private set; }

    public string EnlaceFirmar => UrlFirmar + Id;

    public string EnlacePagina => $"certificado?id={Id}";

    public IActionResult OnGet() => Page();

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (Id is not > 0)
        {
            Error = "Falta el número de jugador inscrito. Entra desde el enlace del certificado de la ficha de tu equipo.";
            return Page();
        }

        if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
            return Page();
        }

        try
        {
            var (datos, fallo) = await api.EquiposAsync(Id.Value, Clave, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            if (datos is not null)
            {
                var hoy = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), ContenidoPortada.ZonaMadrid()).DateTime);
                return File(PdfCertificado.Crear(datos, hoy), "application/pdf", $"certificado-participacion-{datos.Licencia}.pdf");
            }

            Error = fallo!.Mensaje;
            SinFirmar = fallo.Motivo == "sin-firmar";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al certificado de participación.");
            Error = "Ahora mismo no se puede descargar el certificado. Prueba en unos minutos.";
        }
        return Page();
    }
}
