using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Firma de las autorizaciones de la inscripción (protección de datos y cesión de imágenes), que hacen falta para el
/// certificado de participación. Sustituye a Camp_Equipos_Firmar_Acceso.asp?Id=… (un jugador de un equipo) y a
/// Camp_Parejas_AccesoClausulas.asp?id=…&amp;idinscripcion=… (una pareja); las dos direcciones siguen funcionando. Se firma
/// con la clave personal de la licencia (en parejas, también el número de licencia de quien firma). Las reglas (plazo,
/// clave, tutor en menores) las pone FEP.Api; aquí se limita cuántas peticiones hace cada visitante.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class FirmarAutorizacionesModel(
    ClienteCertificados api, LimiteCertificados limite, Competicion.ContenidoCompeticion contenido, ILogger<FirmarAutorizacionesModel> log) : PageModel
{
    /// <summary>
    /// Equipos: jugador inscrito (<c>IdTJ</c>, el <c>?Id=</c> de la web antigua). En la dirección antigua de parejas
    /// (Camp_Parejas_AccesoClausulas.asp?id=…&amp;idinscripcion=…), <c>id</c> es el torneo.
    /// </summary>
    [BindProperty(SupportsGet = true)] public int? Id { get; set; }

    /// <summary>Parejas: la pareja inscrita (<c>IdInsc</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? Pareja { get; set; }

    /// <summary>Parejas: el torneo (solo para los enlaces).</summary>
    [BindProperty(SupportsGet = true)] public int? Torneo { get; set; }

    /// <summary>La pareja en la dirección antigua (<c>?idinscripcion=</c>).</summary>
    [BindProperty(SupportsGet = true, Name = "idinscripcion")] public int? IdInscripcion { get; set; }

    /// <summary>Parejas: número de licencia de quien firma.</summary>
    [BindProperty] public int? Licencia { get; set; }

    [BindProperty] public string? Clave { get; set; }

    /// <summary>Acepta la cláusula de protección de datos.</summary>
    [BindProperty] public bool Lopd { get; set; }

    /// <summary>Cesión de imágenes: <c>S</c> o <c>N</c>.</summary>
    [BindProperty] public string? Imagenes { get; set; }

    /// <summary>Menores: nombre del padre, la madre o el tutor legal.</summary>
    [BindProperty] public string? Tutor { get; set; }

    /// <summary>Menores: DNI del tutor.</summary>
    [BindProperty] public string? DniTutor { get; set; }

    /// <summary>La inscripción (de la API); <c>null</c> si no existe o la API no responde.</summary>
    public AutorizacionesWeb? Datos { get; private set; }

    /// <summary>Se acaban de firmar.</summary>
    public bool Firmadas { get; private set; }

    public string? Error { get; private set; }

    /// <summary>La API no ha respondido.</summary>
    public bool ApiCaida { get; private set; }

    public bool EsPareja => Pareja is > 0;

    public bool Valido => EsPareja || Id is > 0;

    public string EnlacePagina => EsPareja ? $"firmar-autorizaciones?pareja={Pareja}" + (Torneo is > 0 ? $"&torneo={Torneo}" : "") : $"firmar-autorizaciones?id={Id}";

    /// <summary>El certificado de esta inscripción.</summary>
    public string EnlaceCertificado => EsPareja
        ? $"certificado?pareja={Pareja}&torneo={Datos?.IdTorneo ?? Torneo}"
        : $"certificado?id={Id}";

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        Normalizar();
        if (Valido)
        {
            await CargarAsync(ct);
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        Normalizar();
        if (!Valido)
        {
            return Page();
        }

        if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
            await CargarAsync(ct);
            return Page();
        }

        try
        {
            var firma = new FirmaWeb(EsPareja ? Licencia : null, Clave, Lopd, Imagenes switch { "S" => true, "N" => false, _ => null },
                Tutor, DniTutor);
            var (datos, fallo) = await api.FirmarAsync(EsPareja, EsPareja ? Pareja!.Value : Id!.Value, firma,
                BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            if (datos is not null)
            {
                (Datos, Firmadas) = (datos, true);
                contenido.OlvidarFirmas(datos.IdTorneo);   // que la ficha deje de pedirla ya
                return Page();
            }

            Error = fallo!.Mensaje;
            if (fallo.Estado == StatusCodes.Status404NotFound)
            {
                Response.StatusCode = StatusCodes.Status404NotFound;
                return Page();
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido a la firma de las autorizaciones.");
            Error = "Ahora mismo no se pueden firmar las autorizaciones. Prueba en unos minutos.";
        }

        await CargarAsync(ct);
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

    private async Task CargarAsync(CancellationToken ct)
    {
        try
        {
            Datos = await api.AutorizacionesAsync(EsPareja, EsPareja ? Pareja!.Value : Id!.Value, ct);
            if (Datos is null)
            {
                Response.StatusCode = StatusCodes.Status404NotFound;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido a la inscripción de las autorizaciones.");
            ApiCaida = true;
        }
    }
}
