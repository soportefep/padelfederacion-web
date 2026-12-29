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
/// <para>Silla de ruedas (antes Camp_Silla.asp y Camp_Silla_intro.asp): con la licencia de silla y la clasificación funcional de
/// cada uno. Como allí, no se cobra aunque haya cuota: queda hecha al mandarla, sin código.</para>
/// <para>Copa por parejas (antes Camp_Parejas_Copa.asp): inscribe la federación, con su clave en el torneo, y los jugadores
/// pagan con el enlace del email, que trae aquí con el código de la inscripción (<see cref="Codigo"/>).</para>
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InscribirseModel(
    ClienteCertificados api, LimiteCertificados limite, Competicion.ContenidoCompeticion contenido, ILogger<InscribirseModel> log) : PageModel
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

    /// <summary>Copa por parejas: la federación que inscribe.</summary>
    [BindProperty] public int? Federacion { get; set; }

    /// <summary>Copa por parejas: la clave de esa federación en el torneo. No se vuelve a pintar.</summary>
    [BindProperty] public string? ClaveFederacion { get; set; }

    /// <summary>Copa por parejas: el código de una inscripción que hizo la federación, para pagarla.</summary>
    [BindProperty(SupportsGet = true)] public string? Codigo { get; set; }

    /// <summary>Se ha entrado a pagar con el código.</summary>
    public bool APagar => !string.IsNullOrWhiteSpace(Codigo);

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

        /// <summary>Silla: de 1 a 4.</summary>
        public int? Clasificacion { get; set; }

        internal JugadorAltaWeb Dto(bool silla) => new(Licencia, Dni?.Trim(), FechaNacimiento, Movil?.Trim(), Email?.Trim(), silla ? Clasificacion : null);
    }

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        Torneo ??= IdTorneo;
        if (Torneo is > 0)
        {
            await CargarAsync(ct);
            if (APagar && Datos is not null)
            {
                await PrepararPagoAsync(ct);
            }
        }
        return Page();
    }

    /// <summary>
    /// De quién es una licencia, al escribirla (antes datonombre.asp, datoape1.asp, datoape2.asp y datotecnico.asp). El texto
    /// ya va escrito para la página; sin contenido si no se puede saber: el formulario se rellena igual.
    /// </summary>
    public async Task<IActionResult> OnGetNombreAsync(int licencia, bool tecnico, bool silla, [FromServices] Buscadores.LimiteBusquedas busquedas, CancellationToken ct)
    {
        if (Torneo is not > 0 || licencia < 1 || !busquedas.Permitir(HttpContext))
        {
            return new NoContentResult();
        }

        try
        {
            return await api.NombreLicenciaAsync(Torneo.Value, licencia, tecnico, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct) switch
            {
                null => new NoContentResult(),
                { Nombre: { } nombre } n => new JsonResult(new { bien = true, texto = Competicion.Formato.Nombre(nombre), genero = n.Genero }),   // el género, solo en veteranos: filtra las categorías
                { Renovada: true } => new JsonResult(new { bien = false, texto = tecnico ? "No está en el Registro Nacional de Técnicos." : "No tenemos su nombre en la FEP." }),
                { } n => new JsonResult(new { bien = false, texto = $"No encontramos esa licencia de {(tecnico ? "técnico/a" : silla ? "silla" : "jugador/a")} renovada{n.ParaAnio}. Revisa el número." }),
            };
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al nombre de una licencia.");
            return new NoContentResult();
        }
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
            var pareja = new InscribirParejaWeb(Jugador1.Dto(Datos.Silla), Datos.SoloUnJugador ? null : Jugador2.Dto(Datos.Silla), LicenciaCoach is > 0 ? LicenciaCoach : null,
                Datos.MaxObservaciones > 0 ? Observaciones?.Trim() : null, AceptaPrivacidad,
                Datos.PorEdad ? Categoria?.Trim() : null, Datos.Veteranos ? Reubicar : null,
                Datos.PorFederacion ? Federacion : null, Datos.PorFederacion ? ClaveFederacion?.Trim() : null);
            var (creada, fallo) = await api.InscribirParejaAsync(Torneo.Value, pareja, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            if (creada is not null)
            {
                Creada = creada;
                contenido.OlvidarInscritos(Torneo.Value);   // sin pago cuenta ya: que la ficha la enseñe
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

    /// <summary>El pago de la inscripción del código: el botón de Redsys o por qué no se puede.</summary>
    private async Task PrepararPagoAsync(CancellationToken ct)
    {
        if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
            return;
        }

        try
        {
            var (creada, fallo) = await api.PagarConCodigoAsync(Torneo!.Value, Codigo!.Trim(), BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            Creada = creada;
            Error = creada is null ? fallo?.Mensaje ?? "Ahora mismo no se puede pagar la inscripción." : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al pago de una inscripción de la federación.");
            Error = "Ahora mismo no se puede pagar la inscripción. Prueba en unos minutos.";
        }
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
