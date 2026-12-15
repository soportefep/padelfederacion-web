using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Preinscripción de un club en un torneo por equipos: sustituye a Camp_Equipos_InscPrevia.asp (que sigue funcionando
/// como dirección), Camp_Equipos_AltaClubAA.asp, Camp_Equipos_AltaClubAC.asp y Camp_Equipos_AltaSubir2.asp. El club elige
/// cuántos equipos lleva en cada categoría, pone su responsable y sube la autorización firmada en PDF; FEP.Api lo comprueba
/// todo y lo guarda. El pago se hace en la pasarela de la web actual y la FEP manda la clave del club tras revisarlo.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestFormLimits(MultipartBodyLengthLimit = MaximoPdf + 512 * 1024)]
[RequestSizeLimit(MaximoPdf + 512 * 1024)]
public sealed class PreinscribirClubModel(
    ClienteCertificados api, FEP.Web.Competicion.ContenidoCompeticion contenido, LimiteCertificados limite, ILogger<PreinscribirClubModel> log) : PageModel
{
    /// <summary>Tamaño máximo del PDF (el mismo que en FEP.Api).</summary>
    public const int MaximoPdf = 5 * 1024 * 1024;

    /// <summary>El torneo (<c>IdPrueba</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? Torneo { get; set; }

    /// <summary>El torneo en la dirección antigua (<c>Camp_Equipos_InscPrevia.asp?IdTorneo=</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? IdTorneo { get; set; }

    [BindProperty] public string? IdClub { get; set; }
    [BindProperty] public string? Nombre { get; set; }
    [BindProperty] public string? Apellidos { get; set; }
    [BindProperty] public string? Dni { get; set; }
    [BindProperty] public string? Telefono { get; set; }
    [BindProperty] public string? Email { get; set; }
    [BindProperty] public Dictionary<string, int> Equipos { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    [BindProperty] public bool AceptaPrivacidad { get; set; }
    [BindProperty] public IFormFile? Autorizacion { get; set; }

    public PreinscripcionTorneoWeb? Datos { get; private set; }

    public PreinscripcionHechaWeb? Hecha { get; private set; }

    public string? Error { get; private set; }

    public bool ApiCaida { get; private set; }

    /// <summary>
    /// Plantilla de los torneos abiertos («Alta Club AA»): la que enlaza Camp_Equipos_AltaClubAA.asp en la web actual.
    /// </summary>
    public const string PlantillaAbiertos = "https://www.padelfederacion.es/refs/docs/FORMULARIO-Autorizacion-230926.pdf";

    /// <summary>
    /// Plantilla de los torneos cerrados («Alta Club AC», 1ª–3ª categoría): la que enlaza Camp_Equipos_AltaClubAC.asp.
    /// </summary>
    public const string PlantillaCerrados = "https://www.padelfederacion.es/refs/noticias/FORMULARIO-Autorizacion-veteranos40-35abs.pdf";

    /// <summary>
    /// Plantilla de la autorización del club: la del torneo si está entre sus documentos; si no, la general de los torneos
    /// abiertos o la de los cerrados, como en la web actual.
    /// </summary>
    public FEP.Web.Api.DocumentoTorneoDto? Plantilla { get; private set; }

    public string EnlacePagina => $"preinscribir-club?torneo={Torneo}";

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        Torneo ??= IdTorneo;
        await CargarAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        Torneo ??= IdTorneo;
        if (Torneo is not > 0)
        {
            return Page();
        }

        if (Autorizacion is not { Length: > 0 })
        {
            Error = "Adjunta la autorización del club firmada y sellada, en PDF.";
        }
        else if (Autorizacion.Length > MaximoPdf)
        {
            Error = $"La autorización no puede pasar de {MaximoPdf / 1024 / 1024} MB.";
        }
        else if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
        }
        else
        {
            try
            {
                using var memoria = new MemoryStream();
                await Autorizacion.CopyToAsync(memoria, ct);
                var datos = new PreinscribirClubWeb(IdClub, null, Nombre, Apellidos, Dni, Telefono, Email,
                    Equipos.Where(e => e.Value > 0).ToDictionary(e => e.Key, e => e.Value), AceptaPrivacidad);
                var (hecha, fallo) = await api.PreinscribirAsync(Torneo.Value, datos, memoria.ToArray(), Path.GetFileName(Autorizacion.FileName),
                    BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
                if (hecha is not null)
                {
                    Hecha = hecha;
                    await CargarAsync(ct);
                    return Page();
                }

                Error = fallo?.Mensaje;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                log.LogWarning(ex, "FEP.Api no ha respondido a una preinscripción de club.");
                Error = "Ahora mismo no se puede hacer la preinscripción. Prueba en unos minutos.";
            }
        }

        await CargarAsync(ct);
        return Page();
    }

    /// <summary>Equipos elegidos en esa categoría (para volver a pintar el formulario).</summary>
    public int EquiposDe(string clave) => Equipos.TryGetValue(clave, out var n) ? n : 0;

    private async Task CargarAsync(CancellationToken ct)
    {
        if (Torneo is not > 0)
        {
            return;
        }

        try
        {
            Datos = await api.PreinscripcionAsync(Torneo.Value, ct);
            if (Datos is null)
            {
                Response.StatusCode = StatusCodes.Status404NotFound;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al formulario de preinscripción.");
            ApiCaida = true;
        }

        if (Datos is not null)
        {
            // La plantilla de la autorización es uno de los documentos del torneo (la ficha la tiene en caché).
            var (torneo, _) = await contenido.TorneoAsync(Torneo.Value, ct);
            var documentos = (torneo?.Documentos ?? []).Where(x => !string.IsNullOrWhiteSpace(x.Url)).ToList();
            Plantilla = PlantillaDe(documentos) ?? new(
                "Autorización del club", Datos.ClubLibre ? PlantillaAbiertos : PlantillaCerrados);
        }
    }

    /// <summary>
    /// La autorización del club entre los documentos: la que nombra al club o, si ninguna, una autorización que no sea la de
    /// los jugadores (menores, padres o tutores). <c>null</c> si no hay ninguna.
    /// </summary>
    internal static FEP.Web.Api.DocumentoTorneoDto? PlantillaDe(IEnumerable<FEP.Web.Api.DocumentoTorneoDto> documentos)
    {
        var autorizaciones = documentos
            .Select(d => (Doc: d, Nombre: SinTildes(d.Nombre)))
            .Where(d => d.Nombre.Contains("autoriz", StringComparison.Ordinal))
            .ToList();
        return autorizaciones.FirstOrDefault(d => d.Nombre.Contains("club", StringComparison.Ordinal)).Doc
            ?? autorizaciones.FirstOrDefault(d => !new[] { "menor", "jugador", "padre", "tutor" }.Any(p => d.Nombre.Contains(p, StringComparison.Ordinal))).Doc;
    }

    private static string SinTildes(string texto) =>
        string.Concat(texto.Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark))
            .ToLowerInvariant();
}
