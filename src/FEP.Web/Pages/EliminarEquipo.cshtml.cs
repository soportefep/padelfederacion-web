using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Eliminar un equipo inscrito en un torneo por equipos, hasta el cierre de la inscripción de los equipos. Sustituye a la
/// parte «Eliminar equipo» de Camp_Equipos_ModificarEquipo.asp?Idequipo=… (que sigue funcionando como dirección) y
/// Camp_Equipos_Equipo_Intro.asp. Se pide el código del equipo que se mandó por email al responsable del club y al
/// capitán/a; FEP.Api comprueba que es el de ese equipo, que la inscripción sigue abierta y pone el límite de códigos
/// equivocados. Los datos del equipo (capitán/a, técnicos, jugadores) se modifican en ModificarEquipoModel.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class EliminarEquipoModel(
    ClienteCertificados api, Competicion.ContenidoCompeticion contenido, LimiteCertificados limite, ILogger<EliminarEquipoModel> log) : PageModel
{
    /// <summary>El equipo inscrito (<c>IdEquipo</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? Equipo { get; set; }

    /// <summary>El equipo en la dirección antigua (<c>Camp_Equipos_ModificarEquipo.asp?Idequipo=</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? Idequipo { get; set; }

    [BindProperty] public string? Codigo { get; set; }

    /// <summary>Confirma que quiere eliminar el equipo.</summary>
    [BindProperty] public bool Confirmo { get; set; }

    public InscripcionEquipoWeb? Datos { get; private set; }

    /// <summary>Se acaba de eliminar.</summary>
    public bool Eliminado { get; private set; }

    public string? Error { get; private set; }

    public bool ApiCaida { get; private set; }

    /// <summary>El torneo, para volver a él (de la API, o el que traía la petición al eliminar).</summary>
    [BindProperty] public int? Torneo { get; set; }

    /// <summary>De quién son los equipos del torneo (clubes o federaciones), para los textos.</summary>
    public Competicion.AltaClub Alta { get; private set; } = Competicion.AltaClub.ConPreinscripcion;

    public string EnlacePagina => $"eliminar-equipo?equipo={Equipo}";

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        Equipo ??= Idequipo;
        if (Equipo is > 0)
        {
            await CargarAsync(ct);
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        Equipo ??= Idequipo;
        if (Equipo is not > 0)
        {
            return Page();
        }

        if (!Confirmo || string.IsNullOrWhiteSpace(Codigo))
        {
            Error = "Escribe el código del equipo y marca que quieres eliminarlo.";
        }
        else if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
        }
        else
        {
            try
            {
                var fallo = await api.EliminarEquipoAsync(Equipo.Value, Codigo, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
                if (fallo is null)
                {
                    Eliminado = true;
                    Alta = await contenido.AltaClubAsync(Torneo, ct);
                    if (Torneo is > 0)
                    {
                        contenido.OlvidarEquipos(Torneo.Value);   // que la ficha deje de enseñarlo ya
                    }
                    return Page();
                }

                Error = fallo.Mensaje;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                log.LogWarning(ex, "FEP.Api no ha respondido al eliminar un equipo.");
                Error = "Ahora mismo no se puede eliminar el equipo. Prueba en unos minutos.";
            }
        }

        await CargarAsync(ct);
        return Page();
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        try
        {
            Datos = await api.EquipoInscritoAsync(Equipo!.Value, ct);
            if (Datos is null)
            {
                Response.StatusCode = StatusCodes.Status404NotFound;
            }
            else
            {
                Torneo = Datos.IdTorneo;
                Alta = await contenido.AltaClubAsync(Torneo, ct);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido a un equipo inscrito.");
            ApiCaida = true;
        }
    }
}
