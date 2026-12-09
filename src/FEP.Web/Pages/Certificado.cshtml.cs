using FEP.Web.Certificados;
using FEP.Web.Portada;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Certificado de participación de un jugador inscrito en un torneo por equipos (antes
/// Camp_Equipos_Certificado_Acceso.asp?Id=…) o por parejas (antes Camp_Parejas_DescargarCertificado.asp?idinscripcion=…,
/// que lo daba con solo el DNI); las dos direcciones siguen funcionando. Es el certificado de que el jugador va a
/// participar, para pedirlo antes del torneo. El jugador escribe la clave personal de su licencia (en parejas, también su
/// número de licencia) y se descarga el PDF, que se compone en memoria (no se guarda). Antes tiene que haber firmado las
/// autorizaciones (Camp_Equipos_Firmar_Acceso.asp o, en parejas, Camp_Parejas_AccesoClausulas.asp de la web actual). Las
/// reglas las pone FEP.Api; aquí se limita cuántas peticiones hace cada visitante.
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

    /// <summary>Firma de las cláusulas de una pareja en la web actual: <c>?id=</c> el torneo e <c>&amp;idinscripcion=</c> la pareja.</summary>
    public const string UrlFirmarPareja = "https://www.padelfederacion.es/Camp_Parejas_AccesoClausulas.asp";

    /// <summary>
    /// Equipos: jugador inscrito (<c>IdTJ</c>; <c>?Id=</c> en la web antigua: no distingue mayúsculas). En la dirección
    /// antigua de parejas (Camp_Parejas_DescargarCertificado.asp?idinscripcion=…&amp;id=…), <c>id</c> es el torneo.
    /// </summary>
    [BindProperty(SupportsGet = true)] public int? Id { get; set; }

    /// <summary>Parejas: la pareja inscrita (<c>IdInsc</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? Pareja { get; set; }

    /// <summary>Parejas: el torneo (para enlazar la firma de las cláusulas).</summary>
    [BindProperty(SupportsGet = true)] public int? Torneo { get; set; }

    /// <summary>La pareja en la dirección antigua (<c>?idinscripcion=</c>).</summary>
    [BindProperty(SupportsGet = true, Name = "idinscripcion")] public int? IdInscripcion { get; set; }

    /// <summary>Parejas: número de licencia de quien pide su certificado (la inscripción es de los dos).</summary>
    [BindProperty] public int? Licencia { get; set; }

    [BindProperty] public string? Clave { get; set; }

    /// <summary>Por qué no se ha podido (clave, límite, autorizaciones sin firmar, API caída).</summary>
    public string? Error { get; private set; }

    /// <summary>La API dice que faltan las autorizaciones: se destaca el enlace para firmarlas.</summary>
    public bool SinFirmar { get; private set; }

    /// <summary>Es el certificado de un jugador de una pareja (si no, de un equipo).</summary>
    public bool EsPareja => Pareja is > 0;

    /// <summary>Se sabe de quién es el certificado (el jugador del equipo o la pareja).</summary>
    public bool Valido => EsPareja || Id is > 0;

    /// <summary>Dónde se firman las autorizaciones; <c>null</c> si no se sabe (una pareja sin su torneo).</summary>
    public string? EnlaceFirmar => EsPareja
        ? Torneo is > 0 ? $"{UrlFirmarPareja}?id={Torneo}&idinscripcion={Pareja}" : null
        : UrlFirmar + Id;

    public string EnlacePagina => EsPareja ? $"certificado?pareja={Pareja}" + (Torneo is > 0 ? $"&torneo={Torneo}" : "") : $"certificado?id={Id}";

    public IActionResult OnGet()
    {
        Normalizar();
        return Page();
    }

    /// <summary>La dirección antigua de parejas trae la pareja en <c>idinscripcion</c> y el torneo en <c>id</c>.</summary>
    private void Normalizar()
    {
        if (IdInscripcion is > 0 && Pareja is null)
        {
            (Pareja, Torneo, Id) = (IdInscripcion, Torneo ?? Id, null);
        }
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        Normalizar();
        if (!Valido)
        {
            Error = "Falta el número de inscripción. Entra desde el enlace del certificado de la ficha del torneo.";
            return Page();
        }

        if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
            return Page();
        }

        try
        {
            var ip = BuscoPareja.LimiteBuscoPareja.Ip(HttpContext);
            var (datos, fallo) = EsPareja
                ? await api.ParejasAsync(Pareja!.Value, Licencia, Clave, ip, ct)
                : await api.EquiposAsync(Id!.Value, Clave, ip, ct);
            if (datos is not null)
            {
                var hoy = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), ContenidoPortada.ZonaMadrid()).DateTime);
                return File(PdfCertificado.Crear(datos, hoy), "application/pdf", $"certificado-participacion-{datos.Licencia}.pdf");
            }

            Error = fallo!.Mensaje;
            SinFirmar = fallo.Motivo == "sin-firmar" && EnlaceFirmar is not null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al certificado de participación.");
            Error = "Ahora mismo no se puede descargar el certificado. Prueba en unos minutos.";
        }
        return Page();
    }
}
