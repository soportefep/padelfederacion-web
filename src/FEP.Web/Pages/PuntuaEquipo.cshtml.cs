using System.Globalization;
using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Elegir qué jugadores/as puntúan en un equipo, con el código del equipo, hasta la fecha límite del torneo. Sustituye a
/// Camp_Equipos_Puntua.asp y Camp_Equipos_Puntua_Ok.asp: se entra desde los inscritos de la ficha (<c>?equipo=</c>), se escribe
/// el código y se marcan los que puntúan entre los que se pueden cambiar. La fecha límite y cuántos tienen que puntuar los
/// comprueba FEP.Api al guardar. La web no guarda nada.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PuntuaEquipoModel(ClienteCertificados api, LimiteCertificados limite, ILogger<PuntuaEquipoModel> log) : PageModel
{
    /// <summary>El equipo inscrito (<c>IdEquipo</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? Equipo { get; set; }

    [BindProperty] public string? Codigo { get; set; }

    /// <summary>Licencias marcadas.</summary>
    [BindProperty] public List<int> Licencias { get; set; } = [];

    /// <summary>Lo que se ve sin código (nombre del equipo y torneo).</summary>
    public InscripcionEquipoWeb? Resumen { get; private set; }

    /// <summary>Los jugadores/as y quiénes puntúan, con el código ya comprobado.</summary>
    public PuntuaEquipoWeb? Datos { get; private set; }

    /// <summary>Si se acaba de guardar.</summary>
    public bool Guardado { get; private set; }

    public string? Error { get; private set; }

    public bool ApiCaida { get; private set; }

    public string EnlacePagina => string.Create(CultureInfo.InvariantCulture, $"puntua-equipo?equipo={Equipo}");

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        await CargarResumenAsync(ct);
        return Page();
    }

    /// <summary>Con el código: los jugadores/as y quiénes puntúan.</summary>
    public async Task<IActionResult> OnPostAccederAsync(CancellationToken ct)
    {
        if (Equipo is not > 0 || string.IsNullOrWhiteSpace(Codigo))
        {
            Error = "Escribe el código del equipo.";
        }
        else if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
        }
        else
        {
            await LlamarAsync(() => api.PuntuaEquipoAsync(Equipo.Value, Codigo, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct),
                "Ahora mismo no se puede ver quién puntúa. Prueba en unos minutos.");
        }

        return await TerminarAsync(ct);
    }

    /// <summary>Guarda quién puntúa; si no se puede, vuelve a enseñar la lista con lo que había marcado y por qué no.</summary>
    public async Task<IActionResult> OnPostGuardarAsync(CancellationToken ct)
    {
        if (Equipo is not > 0 || string.IsNullOrWhiteSpace(Codigo))
        {
            Error = "Escribe el código del equipo.";
            return await TerminarAsync(ct);
        }

        var ip = BuscoPareja.LimiteBuscoPareja.Ip(HttpContext);
        var guardado = await LlamarAsync(() => api.GuardarPuntuaAsync(Equipo.Value, Codigo, Licencias, ip, ct),
            "Ahora mismo no se puede guardar quién puntúa. Prueba en unos minutos y comprueba si se ha guardado.");
        if (guardado)
        {
            Guardado = true;
        }
        else if (!ApiCaida && Error is not null)
        {
            // Para seguir corrigiendo: la lista de nuevo, con lo que había marcado.
            var error = Error;
            if (await LlamarAsync(() => api.PuntuaEquipoAsync(Equipo.Value, Codigo, ip, ct), error) && Datos is { } d)
            {
                var marcadas = Licencias.ToHashSet();
                Datos = d with { Jugadores = [.. d.Jugadores.Select(j => j.Variable ? j with { Puntua = marcadas.Contains(j.Licencia) } : j)] };
            }
            Error = error;
        }

        return await TerminarAsync(ct);
    }

    private async Task<bool> LlamarAsync(Func<Task<(PuntuaEquipoWeb? Datos, FalloCertificado? Fallo)>> llamada, string caida)
    {
        try
        {
            var (d, fallo) = await llamada();
            Datos = d;
            Error = fallo?.Mensaje;
            return d is not null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido a quién puntúa en un equipo.");
            ApiCaida = true;
            Error = caida;
            return false;
        }
    }

    private async Task<IActionResult> TerminarAsync(CancellationToken ct)
    {
        if (Datos is null)
        {
            Codigo = null;   // que lo vuelva a escribir
            if (!ApiCaida)
            {
                await CargarResumenAsync(ct);
            }
        }
        return Page();
    }

    private async Task CargarResumenAsync(CancellationToken ct)
    {
        if (Equipo is not > 0)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        try
        {
            Resumen = await api.EquipoInscritoAsync(Equipo.Value, ct);
            if (Resumen is null)
            {
                Response.StatusCode = StatusCodes.Status404NotFound;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al pedir un equipo inscrito.");
            ApiCaida = true;
            Error ??= "Ahora mismo no se puede ver quién puntúa. Prueba en unos minutos.";
        }
    }
}
