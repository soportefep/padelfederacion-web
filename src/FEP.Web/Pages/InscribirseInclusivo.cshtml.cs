using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Inscripción en un torneo del circuito inclusivo. Sustituye a Camp_Parejas_Inclusivo.asp y Camp_Parejas_Inclusivo_intro.asp:
/// se apunta una persona cada vez, en silla de ruedas o federada, y no se paga. FEP.Api lo comprueba todo y, a quien va en
/// silla y no está en la FEP, le crea la ficha y la licencia pendiente.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InscribirseInclusivoModel(
    ClienteCertificados api, LimiteCertificados limite, Competicion.ContenidoCompeticion contenido, ILogger<InscribirseInclusivoModel> log) : PageModel
{
    /// <summary>El torneo (<c>IdPrueba</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? Torneo { get; set; }

    /// <summary><c>silla</c> o <c>federado</c>; sin él, la página pide elegir.</summary>
    [BindProperty(SupportsGet = true)] public string? Tipo { get; set; }

    [BindProperty] public int? Licencia { get; set; }
    [BindProperty] public string? Dni { get; set; }
    [BindProperty] public DateOnly? FechaNacimiento { get; set; }
    [BindProperty] public string? Nombre { get; set; }
    [BindProperty] public string? Apellido1 { get; set; }
    [BindProperty] public string? Apellido2 { get; set; }
    [BindProperty] public string? Genero { get; set; }
    [BindProperty] public int? Comunidad { get; set; }
    [BindProperty] public string? Movil { get; set; }
    [BindProperty] public string? Email { get; set; }
    [BindProperty] public bool AceptaPrivacidad { get; set; }

    public FormularioInclusivoWeb? Datos { get; private set; }

    public InscripcionInclusivaWeb? Hecha { get; private set; }

    public string? Error { get; private set; }

    public bool ApiCaida { get; private set; }

    public bool EnSilla => Tipo == "silla";

    public bool Elegido => Tipo is "silla" or "federado";

    public string Enlace(string? tipo) => $"inscribirse-inclusivo?torneo={Torneo}{(tipo is null ? "" : "&tipo=" + tipo)}";

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        await CargarAsync(ct);
        return Page();
    }

    /// <summary>De quién es una licencia, al escribirla; sin contenido si no se puede saber: el formulario se rellena igual.</summary>
    public async Task<IActionResult> OnGetNombreAsync(int licencia, [FromServices] Buscadores.LimiteBusquedas busquedas, CancellationToken ct)
    {
        if (Torneo is not > 0 || licencia < 1 || !busquedas.Permitir(HttpContext))
        {
            return new NoContentResult();
        }

        try
        {
            return await api.NombreInclusivoAsync(Torneo.Value, licencia, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct) switch
            {
                null => new NoContentResult(),
                { Nombre: { Length: > 0 } nombre } => new JsonResult(new { bien = true, texto = Competicion.Formato.Nombre(nombre) }),
                { Renovada: true } => new JsonResult(new { bien = false, texto = "No tenemos su nombre en la FEP." }),
                { } n => new JsonResult(new { bien = false, texto = $"No encontramos esa licencia de jugador/a renovada{n.ParaAnio}. Revisa el número." }),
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
        await CargarAsync(ct);
        if (Datos is not { Abierta: true } || !Elegido)
        {
            return Page();
        }

        if (!AceptaPrivacidad)
        {
            Error = "Para inscribirte hay que aceptar la política de privacidad.";
            return Page();
        }

        if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
            return Page();
        }

        try
        {
            var datos = EnSilla
                ? new InscribirInclusivoWeb(Tipo, null, Dni?.Trim(), FechaNacimiento, Nombre?.Trim(), Apellido1?.Trim(), Apellido2?.Trim(), Genero, Comunidad, Movil?.Trim(), Email?.Trim(), true)
                : new InscribirInclusivoWeb(Tipo, Licencia, Dni?.Trim(), FechaNacimiento, null, null, null, null, null, Movil?.Trim(), Email?.Trim(), true);
            (Hecha, var fallo) = await api.InscribirInclusivoAsync(Torneo!.Value, datos, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            Error = Hecha is null ? fallo?.Mensaje ?? "Ahora mismo no se puede hacer la inscripción." : null;
            if (Hecha is not null)
            {
                contenido.OlvidarInscritos(Torneo.Value);   // que la ficha la enseñe ya
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al inscribir en un torneo inclusivo.");
            Error = "Ahora mismo no se puede hacer la inscripción. Prueba en unos minutos.";
        }

        return Page();
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        Tipo = Tipo?.Trim().ToLowerInvariant();
        if (Torneo is not > 0)
        {
            return;
        }

        try
        {
            Datos = await api.FormularioInclusivoAsync(Torneo.Value, ct);
            if (Datos is null)
            {
                Response.StatusCode = StatusCodes.Status404NotFound;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al formulario inclusivo.");
            ApiCaida = true;
        }
    }
}
