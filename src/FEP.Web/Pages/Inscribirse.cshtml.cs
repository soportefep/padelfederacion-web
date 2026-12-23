using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Inscripción de una pareja en un torneo, con pago con tarjeta en Redsys. Sustituye a Camp_Parejas.asp y
/// Camp_Parejas_Veteranos.asp (formularios; en veteranos se elige la categoría de edad y si se acepta la reubicación), al
/// de la web del circuito de menores (Torneo.asp y Torneo_intro.asp; se elige la categoría y no se pide el DNI),
/// Camp_Parejas_intro.asp (comprobaciones y alta) y Camp_Parejas_TPV.asp (paso a la pasarela). FEP.Api lo comprueba todo
/// (licencias del año, DNI y fecha de nacimiento de la ficha, restricciones del torneo), guarda la inscripción pendiente de
/// pago y firma el pago; aquí solo se pinta el formulario y, después, el botón que lleva a Redsys. La inscripción no cuenta
/// hasta que Redsys confirma el pago (<see cref="InscripcionPagoModel"/>).
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InscribirseModel(ClienteCertificados api, LimiteCertificados limite, ILogger<InscribirseModel> log) : PageModel
{
    /// <summary>El torneo (<c>IdPrueba</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? Torneo { get; set; }

    /// <summary>El torneo en la dirección antigua (<c>Camp_Parejas.asp?IdTorneo=</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? IdTorneo { get; set; }

    [BindProperty] public JugadorForm Jugador1 { get; set; } = new();
    [BindProperty] public JugadorForm Jugador2 { get; set; } = new();
    [BindProperty] public int? LicenciaCoach { get; set; }
    [BindProperty] public string? Observaciones { get; set; }
    [BindProperty] public bool AceptaPrivacidad { get; set; }

    /// <summary>Veteranos y menores: la categoría de edad.</summary>
    [BindProperty] public string? Categoria { get; set; }

    /// <summary>Veteranos: si aceptan que se les cambie de categoría cuando en la suya no hay mínimo.</summary>
    [BindProperty] public bool? Reubicar { get; set; }

    public FormularioInscripcionWeb? Datos { get; private set; }

    /// <summary>Inscripción guardada, pendiente de pago: se pinta el botón de pago.</summary>
    public InscripcionCreadaWeb? Creada { get; private set; }

    public string? Error { get; private set; }

    public bool ApiCaida { get; private set; }

    public string EnlacePagina => $"inscribirse?torneo={Torneo}";

    /// <summary>Los campos de un jugador/a.</summary>
    public sealed class JugadorForm
    {
        public int? Licencia { get; set; }
        public string? Dni { get; set; }
        public DateOnly? FechaNacimiento { get; set; }
        public string? Movil { get; set; }
        public string? Email { get; set; }

        internal JugadorAltaWeb Dto() => new(Licencia, Dni?.Trim(), FechaNacimiento, Movil?.Trim(), Email?.Trim());
    }

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        Torneo ??= IdTorneo;
        if (Torneo is > 0)
        {
            await CargarAsync(ct);
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        Torneo ??= IdTorneo;
        if (Torneo is not > 0)
        {
            return Page();
        }

        await CargarAsync(ct);
        if (Datos is not { Abierta: true })
        {
            return Page();
        }

        if (!AceptaPrivacidad)
        {
            Error = "Para inscribiros hay que aceptar la política de privacidad.";
            return Page();
        }

        if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
            return Page();
        }

        try
        {
            var pareja = new InscribirParejaWeb(Jugador1.Dto(), Datos.SoloUnJugador ? null : Jugador2.Dto(), LicenciaCoach is > 0 ? LicenciaCoach : null,
                Datos.MaxObservaciones > 0 ? Observaciones?.Trim() : null, AceptaPrivacidad,
                Datos.PorEdad ? Categoria?.Trim() : null, Datos.Veteranos ? Reubicar : null);
            var (creada, fallo) = await api.InscribirParejaAsync(Torneo.Value, pareja, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            if (creada is not null)
            {
                Creada = creada;
                return Page();
            }

            Error = fallo?.Mensaje ?? "Ahora mismo no se puede hacer la inscripción.";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al inscribir una pareja.");
            Error = "Ahora mismo no se puede hacer la inscripción. Prueba en unos minutos.";
        }

        return Page();
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        try
        {
            Datos = await api.FormularioInscripcionAsync(Torneo!.Value, ct);
            if (Datos is null)
            {
                Response.StatusCode = StatusCodes.Status404NotFound;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al formulario de inscripción.");
            ApiCaida = true;
        }
    }
}
