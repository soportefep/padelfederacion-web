using FEP.Web.Certificados;
using FEP.Web.Portada;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Certificado del capitán/a o de un coach de un equipo, de un juez-árbitro de un torneo por equipos o del coach de una
/// pareja (antes Camp_Parejas_DescargarCertificado.asp, con solo el DNI). Sustituye a
/// Camp_Equipos_CertificadoCapitan/Coach/Arbitros_Acceso.asp y a sus PDF de gestion/, que daban el certificado (con el
/// DNI) a cualquiera que cambiara el número de la dirección. El capitán/a lo pide con el código del equipo; el coach y
/// el juez-árbitro, con la clave personal de su licencia. El PDF se compone en memoria y no se guarda.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CertificadoResponsableModel(ClienteResponsables api, LimiteCertificados limite, TimeProvider reloj, ILogger<CertificadoResponsableModel> log) : PageModel
{
    /// <summary>Dirección de la página (sin los parámetros).</summary>
    public const string Ruta = "certificado-responsable";

    [BindProperty(SupportsGet = true)] public string? Rol { get; set; }

    [BindProperty(SupportsGet = true)] public int? Equipo { get; set; }

    [BindProperty(SupportsGet = true)] public int? Hueco { get; set; }

    [BindProperty(SupportsGet = true)] public int? Juez { get; set; }

    /// <summary>Coach de parejas: una inscripción del torneo en la que es coach.</summary>
    [BindProperty(SupportsGet = true)] public int? Insc { get; set; }

    [BindProperty] public string? Clave { get; set; }

    public QuienResponsable? Quien => QuienResponsable.De(Rol, Equipo, Hueco, Juez, Insc);

    public string? Error { get; private set; }

    /// <summary>La API dice que faltan las autorizaciones: se destaca el enlace para firmarlas.</summary>
    public bool SinFirmar { get; private set; }

    public string EnlacePagina => $"{Ruta}?{Quien?.Consulta}";

    public string EnlaceFirmar => $"{FirmarResponsableModel.Ruta}?{Quien?.Consulta}";

    public IActionResult OnGet()
    {
        if (Quien is null)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (Quien is not { } quien)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return Page();
        }

        if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
            return Page();
        }

        try
        {
            var (datos, fallo) = await api.CertificadoAsync(quien, Clave, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            if (datos is not null)
            {
                var hoy = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), ContenidoPortada.ZonaMadrid()).DateTime);
                return File(PdfCertificado.Crear(datos, hoy), "application/pdf", $"certificado-{datos.Rol}-{datos.IdTorneo}.pdf");
            }

            Error = fallo!.Mensaje;
            SinFirmar = fallo.Motivo == "sin-firmar";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al certificado de un responsable de equipo.");
            Error = "Ahora mismo no se puede descargar el certificado. Prueba en unos minutos.";
        }
        return Page();
    }
}
