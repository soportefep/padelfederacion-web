using System.Globalization;
using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Eliminar la inscripción de una pareja (lesión, cambio de pareja…), hasta el cierre de la inscripción. Sustituye a
/// Camp_Parejas_ModInscripcion.asp?id=… y Camp_Parejas_ModInscripcionOK.asp?Id=…, que siguen funcionando como dirección
/// (la segunda ya no elimina sin código: lleva a este mismo formulario). Se pide el código de inscripción que se mandó
/// por email; FEP.Api comprueba que es el de esa pareja y pone el límite de códigos equivocados. Para cambiar de pareja se
/// elimina y se vuelve a inscribir, pagando de nuevo; la devolución la gestiona la FEP. En los torneos de menores, con el
/// mismo código también se cambian los coach (antes Acceso-Inscripcion y Modificar-Inscripcion de la web del circuito).
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class EliminarInscripcionModel(
    ClienteCertificados api, Competicion.ContenidoCompeticion contenido, LimiteCertificados limite, ILogger<EliminarInscripcionModel> log) : PageModel
{
    /// <summary>La pareja inscrita (<c>IdInsc</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? Pareja { get; set; }

    /// <summary>La pareja en las direcciones antiguas (<c>?id=</c> o <c>?Id=</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? Id { get; set; }

    [BindProperty] public string? Codigo { get; set; }

    /// <summary>Confirma que quiere eliminar la inscripción.</summary>
    [BindProperty] public bool Confirmo { get; set; }

    /// <summary>Menores: licencias de técnico de los dos coach. Como texto, para no quitar a nadie si se escribe mal.</summary>
    [BindProperty] public string? Coach { get; set; }

    [BindProperty] public string? Coach2 { get; set; }

    /// <summary>Se acaban de cambiar los coach.</summary>
    public bool CoachCambiado { get; private set; }

    /// <summary>Por qué no se han podido cambiar los coach.</summary>
    public string? ErrorCoach { get; private set; }

    public InscripcionParejaWeb? Datos { get; private set; }

    /// <summary>Se acaba de eliminar.</summary>
    public bool Eliminada { get; private set; }

    public string? Error { get; private set; }

    public bool ApiCaida { get; private set; }

    /// <summary>El torneo, para volver a él (de la API, o el que traía la petición al eliminar).</summary>
    [BindProperty] public int? Torneo { get; set; }

    public string EnlacePagina => $"eliminar-inscripcion?pareja={Pareja}";

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        Pareja ??= Id;
        if (Pareja is > 0)
        {
            await CargarAsync(ct);
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        Pareja ??= Id;
        if (Pareja is not > 0)
        {
            return Page();
        }

        if (!Confirmo || string.IsNullOrWhiteSpace(Codigo))
        {
            Error = "Escribe el código de inscripción y marca que quieres eliminarla.";
        }
        else if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
        }
        else
        {
            try
            {
                var fallo = await api.EliminarInscripcionAsync(Pareja.Value, Codigo, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
                if (fallo is null)
                {
                    Eliminada = true;
                    if (Torneo is > 0)
                    {
                        contenido.OlvidarInscritos(Torneo.Value);   // que la ficha deje de enseñarla ya
                    }
                    return Page();
                }

                Error = fallo.Mensaje;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                log.LogWarning(ex, "FEP.Api no ha respondido al eliminar una inscripción.");
                Error = "Ahora mismo no se puede eliminar la inscripción. Prueba en unos minutos.";
            }
        }

        await CargarAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostCoachAsync(CancellationToken ct)
    {
        if (Pareja is not > 0)
        {
            return Page();
        }

        if (string.IsNullOrWhiteSpace(Codigo))
        {
            ErrorCoach = "Escribe el código de inscripción.";
        }
        else if (!Licencia(Coach, out var coach) || !Licencia(Coach2, out var coach2))
        {
            ErrorCoach = "La licencia del coach es un número, sin letras ni espacios.";
        }
        else if (!limite.Permitir(HttpContext))
        {
            ErrorCoach = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
        }
        else
        {
            try
            {
                var fallo = await api.CambiarCoachAsync(Pareja.Value, Codigo, coach, coach2, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
                CoachCambiado = fallo is null;
                ErrorCoach = fallo?.Mensaje;
                if (CoachCambiado && Torneo is > 0)
                {
                    contenido.OlvidarInscritos(Torneo.Value);   // la lista de coach de la ficha
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                log.LogWarning(ex, "FEP.Api no ha respondido al cambiar los coach de una inscripción.");
                ErrorCoach = "Ahora mismo no se puede cambiar el coach. Prueba en unos minutos.";
            }
        }

        await CargarAsync(ct);
        return Page();
    }

    /// <summary>Una licencia escrita: vacía (sin coach) o un número mayor que cero.</summary>
    private static bool Licencia(string? texto, out int? licencia)
    {
        licencia = null;
        if (string.IsNullOrWhiteSpace(texto))
        {
            return true;
        }
        if (!int.TryParse(texto.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n < 1)
        {
            return false;
        }
        licencia = n;
        return true;
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        try
        {
            Datos = await api.ParejaInscritaAsync(Pareja!.Value, ct);
            if (Datos is null)
            {
                Response.StatusCode = StatusCodes.Status404NotFound;
            }
            else
            {
                Torneo = Datos.IdTorneo;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido a la inscripción de una pareja.");
            ApiCaida = true;
        }
    }
}
