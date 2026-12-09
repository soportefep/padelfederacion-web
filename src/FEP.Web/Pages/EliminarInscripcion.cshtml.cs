using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Eliminar la inscripción de una pareja (lesión, cambio de pareja…), hasta el cierre de la inscripción. Sustituye a
/// Camp_Parejas_ModInscripcion.asp?id=… y Camp_Parejas_ModInscripcionOK.asp?Id=…, que siguen funcionando como dirección
/// (la segunda ya no elimina sin código: lleva a este mismo formulario). Se pide el código de inscripción que se mandó
/// por email; FEP.Api comprueba que es el de esa pareja y pone el límite de códigos equivocados. Para cambiar de pareja se
/// elimina y se vuelve a inscribir, pagando de nuevo; la devolución la gestiona la FEP.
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
