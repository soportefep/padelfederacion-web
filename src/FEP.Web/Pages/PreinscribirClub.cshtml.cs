using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Caching.Memory;

namespace FEP.Web.Pages;

/// <summary>
/// Preinscripción de un club en un torneo por equipos: sustituye a Camp_Equipos_InscPrevia.asp (que sigue funcionando
/// como dirección), Camp_Equipos_AltaClubAA.asp, Camp_Equipos_AltaClubAC.asp y Camp_Equipos_AltaSubir2.asp. El club elige
/// cuántos equipos lleva en cada categoría, pone su responsable, sube la autorización firmada en PDF y paga en el mismo
/// proceso: con tarjeta (al enviarla sale ya el paso de Redsys) o por transferencia (con el justificante). FEP.Api lo
/// comprueba todo y lo guarda; si no llega a pagar, la solicitud queda sin finalizar (borrada en la base de datos) y tiene
/// que hacer otra. Un club puede hacer más de una: cada una es otra solicitud. La FEP manda la clave del club
/// tras revisarla.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestFormLimits(MultipartBodyLengthLimit = (2 * MaximoPdf) + (512 * 1024))]
[RequestSizeLimit((2 * MaximoPdf) + (512 * 1024))]
public sealed class PreinscribirClubModel(
    ClienteCertificados api, FEP.Web.Competicion.ContenidoCompeticion contenido, LimiteCertificados limite,
    Microsoft.Extensions.Caching.Memory.IMemoryCache cache, ILogger<PreinscribirClubModel> log) : PageModel
{
    /// <summary>Tamaño máximo del PDF (el mismo que en FEP.Api).</summary>
    public const int MaximoPdf = 5 * 1024 * 1024;

    /// <summary>El torneo (<c>IdPrueba</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? Torneo { get; set; }

    /// <summary>El torneo en la dirección antigua (<c>Camp_Equipos_InscPrevia.asp?IdTorneo=</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? IdTorneo { get; set; }

    [BindProperty] public string? IdClub { get; set; }

    /// <summary>El club no sale en la lista (torneo abierto): va su nombre escrito y competición lo comprueba.</summary>
    [BindProperty] public bool ClubNoEsta { get; set; }

    /// <summary>Nombre del club que no está en la lista.</summary>
    [BindProperty] public string? NombreClub { get; set; }

    /// <summary>El «NO LO ENCUENTRO» de la web actual, como <c>IdClub</c>.</summary>
    public const string IdClubNoEsta = "0099999";

    [BindProperty] public string? Nombre { get; set; }
    [BindProperty] public string? Apellidos { get; set; }
    [BindProperty] public string? Dni { get; set; }
    [BindProperty] public string? Telefono { get; set; }
    [BindProperty] public string? Email { get; set; }
    [BindProperty] public Dictionary<string, int> Equipos { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    [BindProperty] public bool AceptaPrivacidad { get; set; }
    [BindProperty] public IFormFile? Autorizacion { get; set; }

    /// <summary>Cómo paga: <c>P</c> con tarjeta, <c>T</c> por transferencia.</summary>
    [BindProperty] public string? FormaPago { get; set; }

    [BindProperty] public IFormFile? Justificante { get; set; }

    /// <summary>
    /// Identificador de este formulario, nuevo cada vez que se abre: si el mismo se manda dos veces (recargar la página o
    /// pulsar dos veces), no se guarda otra solicitud. Volver a abrir el formulario sí permite hacer otra.
    /// </summary>
    [BindProperty] public string? Envio { get; set; }

    private static readonly object ClaveInicio = new();

    /// <summary>
    /// Apunta cuándo empieza a llegar cada envío: si fue antes de la hora de cierre, FEP.Api lo admite aunque los ficheros
    /// terminen de subir unos minutos después.
    /// </summary>
    internal static Task ApuntarInicio(HttpContext http, RequestDelegate siguiente)
    {
        if (HttpMethods.IsPost(http.Request.Method))
        {
            http.Items[ClaveInicio] = DateTimeOffset.UtcNow;
        }

        return siguiente(http);
    }

    public PreinscripcionTorneoWeb? Datos { get; private set; }

    public PreinscripcionHechaWeb? Hecha { get; private set; }

    /// <summary>El pago con tarjeta listo para Redsys, si se ha podido preparar ya.</summary>
    public PagoEquiposWeb? Pago { get; private set; }

    public string? Error { get; private set; }

    public bool ApiCaida { get; private set; }

    /// <summary>Cómo se llama dar de alta un club en este torneo (con o sin preinscripción).</summary>
    public Competicion.AltaClub Alta { get; private set; } = Competicion.AltaClub.ConPreinscripcion;

    /// <summary>
    /// Plantilla de los torneos abiertos («Alta Club AA»): la que enlaza Camp_Equipos_AltaClubAA.asp en la web actual.
    /// </summary>
    public const string PlantillaAbiertos = "https://www.padelfederacion.es/refs/docs/FORMULARIO-Autorizacion-230926.pdf";

    /// <summary>
    /// Plantilla de los torneos de menores: la que enlaza Camp_Equipos_AltaClubAA.asp en ellos. Es un PDF con desplegable y la
    /// de los demás no trae sus campeonatos.
    /// </summary>
    public const string PlantillaMenores = "https://www.padelfederacion.es/refs/docs/FORMULARIO-Autorizacion-230926Menores.pdf";

    /// <summary>
    /// Plantilla de los torneos cerrados («Alta Club AC», 1ª–3ª categoría): la que enlaza Camp_Equipos_AltaClubAC.asp.
    /// </summary>
    public const string PlantillaCerrados = "https://www.padelfederacion.es/refs/noticias/FORMULARIO-Autorizacion-veteranos40-35abs.pdf";

    /// <summary>
    /// Plantilla de la autorización del club: la del torneo si está entre sus documentos; si no, la general de los torneos
    /// abiertos, la de los de menores o la de los cerrados, como en la web actual (que trata los de
    /// clubes renovados como abiertos).
    /// </summary>
    public FEP.Web.Api.DocumentoTorneoDto? Plantilla { get; private set; }

    public string EnlacePagina => $"preinscribir-club?torneo={Torneo}";

    /// <summary>El club y el responsable salen de Mi Club (el club ha entrado allí).</summary>
    public bool DesdeMiClub { get; private set; }

    /// <summary>
    /// Si el club ha entrado en Mi Club, el formulario sale con el club elegido (si está en la lista del torneo) y su
    /// responsable. Se puede cambiar todo; si Mi Club no responde, el formulario sale vacío, como siempre.
    /// </summary>
    private async Task RellenarDesdeMiClubAsync(CancellationToken ct)
    {
        if (Datos is not { Abierta: true } d || HttpContext.RequestServices.GetService(typeof(FEP.Web.MiClub.ClienteMiClub)) is not FEP.Web.MiClub.ClienteMiClub miClub
            || await FEP.Web.MiClub.MiClubExtensions.TokenAsync(HttpContext) is not { } token)
        {
            return;
        }

        try
        {
            if (await miClub.FichaAsync(token, ct) is not { } ficha)
            {
                return;
            }
            if (d.Clubes.Any(c => c.Id == ficha.IdClub))
            {
                IdClub = ficha.IdClub;
                DesdeMiClub = true;
            }
            if (ficha.Responsable is { } r)
            {
                (Nombre, Apellidos, Dni, Telefono, Email) = (r.Nombre, r.Apellidos, r.Dni, r.Telefono, r.Email);
                DesdeMiClub = true;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or FEP.Web.MiPortal.SesionCaducadaException && !ct.IsCancellationRequested)
        {
            log.LogInformation(ex, "No se ha podido rellenar la preinscripción con los datos de Mi Club.");
        }
    }

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        Torneo ??= IdTorneo;
        await CargarAsync(ct);
        await RellenarDesdeMiClubAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        Torneo ??= IdTorneo;
        if (Torneo is not > 0)
        {
            return Page();
        }

        Alta = await contenido.AltaClubAsync(Torneo, ct);
        if (Autorizacion is not { Length: > 0 })
        {
            Error = "Adjunta la autorización del club firmada y sellada, en PDF.";
        }
        else if (Autorizacion.Length > MaximoPdf)
        {
            Error = $"La autorización no puede pasar de {MaximoPdf / 1024 / 1024} MB.";
        }
        else if (FormaPago == "T" && Justificante is { Length: > MaximoPdf })
        {
            Error = $"El justificante no puede pasar de {MaximoPdf / 1024 / 1024} MB.";
        }
        else if (ClaveEnvio is { } ya && cache.Get<PreinscripcionHechaWeb>(ya) is { } anterior)
        {
            Hecha = anterior;   // el mismo formulario otra vez: ya está guardada
            await PrepararPagoAsync(ct);
            await CargarAsync(ct);
            return Page();
        }
        else if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
        }
        else
        {
            try
            {
                var transferencia = FormaPago == "T";
                var datos = new PreinscribirClubWeb(ClubNoEsta ? IdClubNoEsta : IdClub, ClubNoEsta ? NombreClub : null, Nombre, Apellidos, Dni, Telefono, Email,
                    Equipos.Where(e => e.Value > 0).ToDictionary(e => e.Key, e => e.Value), AceptaPrivacidad, transferencia ? "T" : "P",
                    HttpContext.Items[ClaveInicio] as DateTimeOffset?);
                var (hecha, fallo) = await api.PreinscribirAsync(Torneo.Value, datos,
                    await LeerAsync(Autorizacion, ct), Path.GetFileName(Autorizacion.FileName),
                    transferencia && Justificante is { Length: > 0 } ? await LeerAsync(Justificante, ct) : null,
                    Justificante is null ? null : Path.GetFileName(Justificante.FileName),
                    BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
                if (hecha is not null)
                {
                    Hecha = hecha;
                    if (ClaveEnvio is { } clave)
                    {
                        cache.Set(clave, hecha, TimeSpan.FromHours(2));
                    }

                    cache.Remove(ClubesPreinscritosModel.ClaveCache(Torneo.Value));   // que el club salga ya en la lista
                    await PrepararPagoAsync(ct);
                    await CargarAsync(ct);
                    return Page();
                }

                Error = fallo?.Mensaje;
            }
            catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
            {
                // Se acabó la espera: puede que la API la haya guardado. Que no la repita a ciegas.
                log.LogWarning(ex, "FEP.Api ha tardado demasiado en una preinscripción de club.");
                cache.Remove(ClubesPreinscritosModel.ClaveCache(Torneo.Value));
                Error = $"Está tardando más de lo normal y no sabemos si se ha guardado. Antes de volver a enviarla, mira si tu club ya sale en la lista de clubes {Alta.Inscritos} o si el responsable ha recibido el email.";
            }
            catch (HttpRequestException ex)
            {
                log.LogWarning(ex, "FEP.Api no ha respondido a una preinscripción de club.");
                // Aquí la API no ha podido ni avisar a la federación: que llame el club.
                Error = $"No hemos podido completar la {Alta.Inscripcion} por un fallo nuestro, no por tus datos. Vuelve a intentarlo en unos minutos y, si sigue fallando, llama a la federación: 915 103 400.";
            }
        }

        await CargarAsync(ct);
        return Page();
    }

    private string? ClaveEnvio => Guid.TryParse(Envio, out var g) ? $"preinscripcion-envio:{Torneo}:{g:N}" : null;

    internal static async Task<byte[]> LeerAsync(IFormFile fichero, CancellationToken ct)
    {
        using var memoria = new MemoryStream();
        await fichero.CopyToAsync(memoria, ct);
        return memoria.ToArray();
    }

    /// <summary>
    /// Con tarjeta, el pago va seguido: deja preparado el formulario de Redsys. Si no se puede, la página ofrece el botón de
    /// pago-equipos, que lo vuelve a intentar.
    /// </summary>
    private async Task PrepararPagoAsync(CancellationToken ct)
    {
        if (Hecha is not { Importe: > 0, FormaPago: not "T" } h)
        {
            return;
        }

        try
        {
            (Pago, _) = await api.PagarEquiposAsync(PagoEquiposModel.Preinscripcion, h.Id, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha preparado el pago de la preinscripción recién hecha.");
        }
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
            Alta = Competicion.AltaClub.De(torneo);
            var documentos = (torneo?.Documentos ?? []).Where(x => !string.IsNullOrWhiteSpace(x.Url)).ToList();
            Plantilla = PlantillaDe(documentos) ?? new(
                "Autorización del club",
                string.Equals(torneo?.Modalidad?.Trim(), "MENORES", StringComparison.OrdinalIgnoreCase) ? PlantillaMenores
                : Datos.ClubLibre || Datos.SoloRenovados ? PlantillaAbiertos : PlantillaCerrados);
        }
    }

    /// <summary>
    /// Aviso para un club que ya tiene preinscripciones en el torneo: cuántas y con cuántos equipos de cada clase. Puede hacer
    /// otra solicitud (si se le olvidó algún equipo), pero tiene que saberlo para no repetir los que ya tiene. <c>null</c> si no
    /// tiene ninguna.
    /// </summary>
    internal static string? AvisoYaPreinscrito(YaPreinscritoWeb? ya, Competicion.AltaClub alta)
    {
        if (ya is not { Solicitudes: > 0 })
        {
            return null;
        }

        static string N(int n, string uno, string varios) => n == 1 ? $"1 {uno}" : $"{n} {varios}";
        var clases = new (int N, string Uno, string Varios)[] { (ya.Masculinos, "masculino", "masculinos"), (ya.Femeninos, "femenino", "femeninos"), (ya.Mixtos, "mixto", "mixtos") }
            .Where(c => c.N > 0).ToList();
        var total = clases.Sum(c => c.N);
        var solicitudes = ya.Solicitudes == 1 ? $"una {alta.Inscripcion}" : $"{ya.Solicitudes} {alta.Inscripcion.Replace("ón", "ones", StringComparison.Ordinal)}";
        var equipos = clases.Count switch
        {
            0 => "",
            1 => $" con {N(total, "equipo " + clases[0].Uno, "equipos " + clases[0].Varios)}",
            _ => $" con {total} equipos: {string.Join(", ", clases[..^1].Select(c => N(c.N, c.Uno, c.Varios)))} y {N(clases[^1].N, clases[^1].Uno, clases[^1].Varios)}",
        };
        return $"Este club ya tiene {solicitudes} en este torneo{equipos}.";
    }

    /// <summary>
    /// Cómo se escribe cada club en la lista, por su <c>Id</c>: su nombre y, si hay otro que se llama igual, también la
    /// localidad y la provincia (y el código, si ni así se distinguen). El buscador elige por este texto, así que no se puede
    /// repetir: se compara como allí, sin tildes ni signos.
    /// </summary>
    internal static Dictionary<string, string> Etiquetas(IReadOnlyList<ClubPreinscribibleWeb> clubes)
    {
        var nombres = Repetidos(clubes.Select(c => c.Nombre));
        var conLugar = clubes.DistinctBy(c => c.Id).ToDictionary(c => c.Id, c =>
        {
            var lugar = string.Join(", ", new[] { c.Localidad, c.Provincia }
                .Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!.Trim()).Distinct(StringComparer.OrdinalIgnoreCase));
            return nombres.Contains(Comparable(c.Nombre)) && lugar.Length > 0 ? $"{c.Nombre} ({lugar})" : c.Nombre;
        });
        var repetidas = Repetidos(conLugar.Values);
        return conLugar.ToDictionary(x => x.Key, x => repetidas.Contains(Comparable(x.Value)) ? $"{x.Value} · código {x.Key}" : x.Value);

        static HashSet<string> Repetidos(IEnumerable<string> textos) =>
            textos.GroupBy(Comparable).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.Ordinal);

        static string Comparable(string texto) =>
            string.Join(' ', System.Text.RegularExpressions.Regex.Split(SinTildes(texto), "[^a-z0-9]+").Where(p => p.Length > 0));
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
