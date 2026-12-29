using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Firma de las autorizaciones (protección de datos y cesión de imágenes) del capitán/a o de un coach de un equipo, o de
/// un juez-árbitro de un torneo por equipos, y del coach de un torneo de parejas (Camp_Parejas_Coach_AccesoClausulas.asp,
/// sin certificado). Sustituye a Camp_Equipos_Firmar_Capitan_Acceso.asp,
/// Camp_Equipos_Firmar_Coach_Acceso.asp y Camp_Equipos_Firmar_Arbitros_Acceso.asp con sus páginas de firma. El capitán/a
/// firma con el código del equipo; el coach y el juez-árbitro, con la clave personal de su licencia. Las reglas las pone
/// FEP.Api; aquí se limita cuántas peticiones hace cada visitante.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class FirmarResponsableModel(
    ClienteResponsables api, LimiteCertificados limite, Competicion.ContenidoCompeticion contenido, ILogger<FirmarResponsableModel> log) : PageModel
{
    /// <summary>Dirección de la página (sin los parámetros).</summary>
    public const string Ruta = "firmar-responsable";

    /// <summary><c>capitan</c>, <c>coach</c>, <c>arbitro</c> o <c>coach-pareja</c>.</summary>
    [BindProperty(SupportsGet = true)] public string? Rol { get; set; }

    /// <summary>Capitán/a y coach: el equipo.</summary>
    [BindProperty(SupportsGet = true)] public int? Equipo { get; set; }

    /// <summary>Coach: cuál del equipo (1 a 5).</summary>
    [BindProperty(SupportsGet = true)] public int? Hueco { get; set; }

    /// <summary>Juez-árbitro: su asignación al torneo.</summary>
    [BindProperty(SupportsGet = true)] public int? Juez { get; set; }

    /// <summary>Coach de parejas: una inscripción del torneo en la que es coach.</summary>
    [BindProperty(SupportsGet = true)] public int? Insc { get; set; }

    /// <summary>El código del equipo (capitán/a) o la clave personal de la licencia.</summary>
    [BindProperty] public string? Clave { get; set; }

    [BindProperty] public bool Lopd { get; set; }

    /// <summary>Cesión de imágenes: <c>S</c> o <c>N</c>.</summary>
    [BindProperty] public string? Imagenes { get; set; }

    public QuienResponsable? Quien => QuienResponsable.De(Rol, Equipo, Hueco, Juez, Insc);

    public ResponsableWeb? Datos { get; private set; }

    public bool Firmadas { get; private set; }

    public string? Error { get; private set; }

    public bool ApiCaida { get; private set; }

    public string EnlacePagina => $"{Ruta}?{Quien?.Consulta}";

    public string EnlaceCertificado => $"{CertificadoResponsableModel.Ruta}?{Quien?.Consulta}";

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (Quien is not null)
        {
            await CargarAsync(ct);
        }
        else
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
            await CargarAsync(ct);
            return Page();
        }

        try
        {
            var firma = new FirmaResponsableWeb(Clave, Lopd, Imagenes switch { "S" => true, "N" => false, _ => null });
            var (datos, fallo) = await api.FirmarAsync(quien, firma, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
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
            log.LogWarning(ex, "FEP.Api no ha respondido a la firma de un responsable de equipo.");
            Error = "Ahora mismo no se pueden firmar las autorizaciones. Prueba en unos minutos.";
        }

        await CargarAsync(ct);
        return Page();
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        try
        {
            Datos = await api.ConsultarAsync(Quien!, ct);
            if (Datos is null)
            {
                Response.StatusCode = StatusCodes.Status404NotFound;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al responsable de equipo.");
            ApiCaida = true;
        }
    }
}
