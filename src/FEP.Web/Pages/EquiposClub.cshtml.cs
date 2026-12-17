using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Zona del club en un torneo por equipos (antes Camp_Equipos_Nuevo.asp + Camp_Equipos_Equipo.asp): con la clave que se le
/// mandó al preinscribirse, el club ve sus equipos inscritos, aunque el listado público aún no se vea (solo se publica al
/// cerrar la inscripción). Solo los suyos. Para modificar o eliminar cada uno sigue haciendo falta el código de ese equipo.
/// FEP.Api comprueba la clave y pone el límite de claves equivocadas; aquí, además, el límite de peticiones por IP.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class EquiposClubModel(ClienteCertificados api, Competicion.ContenidoCompeticion contenido, LimiteCertificados limite, ILogger<EquiposClubModel> log) : PageModel
{
    /// <summary>El torneo (<c>IdPrueba</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? Torneo { get; set; }

    [BindProperty] public string? Clave { get; set; }

    public EquiposClubWeb? Datos { get; private set; }

    public string? Error { get; private set; }

    /// <summary>Cómo se llama dar de alta un club en este torneo (con o sin preinscripción).</summary>
    public Competicion.AltaClub Alta { get; private set; } = Competicion.AltaClub.ConPreinscripcion;

    public string EnlacePagina => $"equipos-club?torneo={Torneo}";

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        Alta = await contenido.AltaClubAsync(Torneo, ct);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (Torneo is not > 0)
        {
            return Page();
        }

        Alta = await contenido.AltaClubAsync(Torneo, ct);
        if (string.IsNullOrWhiteSpace(Clave))
        {
            Error = Alta.DeFederaciones ? "Escribe la clave de tu federación para este torneo." : $"Escribe la clave que te mandamos al {Alta.Inscribir} el club.";
            return Page();
        }

        if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
            return Page();
        }

        try
        {
            var (datos, fallo) = await api.EquiposClubAsync(Torneo.Value, Clave, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            Datos = datos;
            Error = fallo?.Mensaje;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido a la zona del club.");
            Error = $"Ahora mismo no se pueden ver los equipos {Alta.Titular.Del}. Prueba en unos minutos.";
        }

        return Page();
    }

    /// <summary>Un equipo del club como ficha de equipo inscrito (la misma que en eliminar y modificar).</summary>
    public InscripcionEquipoWeb Ficha(EquipoClubWeb e) =>
        new(e.Id, Datos!.IdTorneo, Datos.Torneo, null, Datos.FinInscripcion, Datos.Abierta, e.Nombre, e.Genero, e.Capitan, e.Jugadores, e.SePuedeCambiar);
}
