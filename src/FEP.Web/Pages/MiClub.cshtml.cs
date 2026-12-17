using System.Globalization;
using FEP.Web.MiClub;
using FEP.Web.MiPortal;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Mi Club (nuevo): sin sesión, el buscador de clubes y el acceso con el código del club y su clave; con sesión, los
/// torneos por equipos con sus equipos (capitán, entrenadores, jugadores y la clave de cada equipo), los datos del club
/// y su clave. Todo lo pide el servidor de la web a FEP.Api con el token del club, que va cifrado en su propia cookie.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MiClubModel(ClienteMiClub api, ClienteMiPortal publica, LimiteMiPortal limite, TimeProvider reloj, ILogger<MiClubModel> log) : PageModel
{
    /// <summary>Secciones de la zona privada: valor de <c>?s=</c> y título.</summary>
    public static readonly IReadOnlyList<(string Clave, string Titulo)> Secciones =
        [("torneos", "Torneos y equipos"), ("pruebas", "Inscribir equipos"), ("datos", "Datos del club")];

    [BindProperty(SupportsGet = true, Name = "s")] public string? Seccion { get; set; }

    /// <summary>Texto del buscador de clubes.</summary>
    [BindProperty(SupportsGet = true, Name = "buscar")] public string? Buscar { get; set; }

    /// <summary>Código del club elegido en el buscador (rellena el acceso) o escrito en el acceso.</summary>
    [BindProperty(SupportsGet = true, Name = "club")] public string? Codigo { get; set; }

    [BindProperty(SupportsGet = true, Name = "ok")] public string? Guardado { get; set; }

    [BindProperty] public string? Clave { get; set; }

    [BindProperty] public DatosClubWeb Datos { get; set; } = new();

    [BindProperty] public FormularioClave CambioClave { get; set; } = new();

    /// <summary>Responsable del club para los torneos por equipos (formulario de la pestaña principal).</summary>
    [BindProperty] public ResponsableClubWeb Responsable { get; set; } = new();

    public bool ConSesion { get; private set; }

    public FichaClubWeb? Ficha { get; private set; }

    public IReadOnlyList<TorneoClubWeb> Torneos { get; private set; } = [];

    /// <summary>Torneos por equipos de clubes con algún plazo abierto (pestaña principal e «Inscribir equipos»).</summary>
    public IReadOnlyList<PruebaAbiertaWeb> Pruebas { get; private set; } = [];

    /// <summary>Preinscripciones validadas de torneos en los que aún se pueden crear equipos: con ellas se crean.</summary>
    public IEnumerable<(PruebaAbiertaWeb Prueba, PreinscripcionMiClubWeb Pre)> Validadas =>
        Pruebas.Where(p => p.SePuedenCrearEquipos)
            .SelectMany(p => p.Preinscripciones.Where(x => x.Estado == "validada" && x.Codigo is not null).Select(x => (p, x)));

    public IReadOnlyList<ClubWeb>? Clubes { get; private set; }

    public string? Error { get; private set; }

    public (string Formulario, string Mensaje)? ErrorFormulario { get; private set; }

    public bool Caducada { get; private set; }

    public string SeccionActual => Secciones.Any(s => s.Clave == Seccion) ? Seccion! : "torneos";

    public DateTime Hoy => TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), Competicion.ContenidoCompeticion.Madrid).Date;

    /// <summary>Torneos que no han terminado (o sin fecha de fin).</summary>
    public IEnumerable<TorneoClubWeb> Actuales => Torneos.Where(t => t.FechaFin is null || t.FechaFin >= Hoy).OrderBy(t => t.FechaInicio ?? DateTime.MaxValue);

    public IEnumerable<TorneoClubWeb> Anteriores => Torneos.Where(t => t.FechaFin < Hoy);

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        Caducada = Request.Query.ContainsKey("caducada");
        return await PintarAsync(ct);
    }

    public async Task<IActionResult> OnPostEntrarAsync(CancellationToken ct)
    {
        var clave = Clave?.Trim();
        Clave = null;   // nunca se vuelve a pintar
        var codigo = string.Concat((Codigo ?? "").Where(char.IsAsciiDigit));
        if (codigo.Length is 0 or > 8 || string.IsNullOrEmpty(clave))
        {
            Error = "Escribe el código del club y su clave.";
            return Page();
        }
        if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
            return Page();
        }

        try
        {
            var (sesion, fallo) = await api.IniciarAsync(codigo, clave, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            if (sesion is not null)
            {
                await MiClubExtensions.EntrarAsync(HttpContext, sesion);
                return Redirect("/mi-club");
            }
            Error = fallo!.Estado == 503 ? "Mi Club no está disponible ahora mismo. Prueba en unos minutos." : fallo.Mensaje;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al inicio de sesión de Mi Club.");
            Error = "Ahora mismo no se puede entrar en Mi Club. Prueba en unos minutos.";
        }
        return Page();
    }

    public async Task<IActionResult> OnPostSalirAsync()
    {
        await MiClubExtensions.SalirAsync(HttpContext);
        return Redirect("/mi-club");
    }

    public Task<IActionResult> OnPostDatosAsync(CancellationToken ct) => CambiarAsync("datos", "datos", Datos, ct);

    public Task<IActionResult> OnPostResponsableAsync(CancellationToken ct) => CambiarAsync("responsable", "responsable", Responsable, ct, "torneos");

    public Task<IActionResult> OnPostClaveAsync(CancellationToken ct)
    {
        var (actual, nueva, repetir) = (CambioClave.Actual, CambioClave.Nueva, CambioClave.Repetir);
        CambioClave = new FormularioClave();   // las claves nunca se vuelven a pintar
        if (!string.Equals(nueva, repetir, StringComparison.Ordinal))
        {
            ErrorFormulario = ("clave", "Las dos claves nuevas no coinciden.");
            Seccion = "datos";
            return PintarAsync(ct);
        }
        return CambiarAsync("clave", "clave", new { actual, nueva }, ct);
    }

    private async Task<IActionResult> CambiarAsync(string ruta, string formulario, object cuerpo, CancellationToken ct, string seccion = "datos")
    {
        Seccion = seccion;
        if (await MiClubExtensions.TokenAsync(HttpContext) is not { } token)
        {
            return Redirect("/mi-club");
        }

        try
        {
            if (await api.CambiarAsync(ruta, cuerpo, token, ct) is not { } fallo)
            {
                return Redirect((seccion == "torneos" ? "/mi-club?ok=" : "/mi-club?s=" + seccion + "&ok=") + formulario + "#" + formulario);
            }
            ErrorFormulario = (formulario, fallo.Mensaje);
        }
        catch (SesionCaducadaException)
        {
            return await CaducadaAsync();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha guardado un cambio de Mi Club ({Ruta}).", ruta);
            ErrorFormulario = (formulario, "No se ha podido guardar el cambio. Prueba en unos minutos.");
        }
        return await PintarAsync(ct, conservarDatos: formulario == "datos", conservarResponsable: formulario == "responsable");
    }

    private async Task<IActionResult> PintarAsync(CancellationToken ct, bool conservarDatos = false, bool conservarResponsable = false)
    {
        if (await MiClubExtensions.TokenAsync(HttpContext) is not { } token)
        {
            await BuscarClubesAsync(ct);
            return Page();
        }

        ConSesion = true;
        try
        {
            Ficha = await api.FichaAsync(token, ct);
            if (Ficha is null)
            {
                await MiClubExtensions.SalirAsync(HttpContext);
                ConSesion = false;
                Error = "No encontramos el club. Si el problema sigue, contacta con la federación.";
                return Page();
            }
            if (!conservarDatos)
            {
                Datos = Ficha.Datos;
            }
            if (!conservarResponsable)
            {
                Responsable = Ficha.Responsable ?? new ResponsableClubWeb();
            }
            if (SeccionActual is "torneos" or "pruebas")
            {
                Pruebas = await api.PruebasAsync(token, ct);
            }
            if (SeccionActual == "torneos")
            {
                Torneos = await api.TorneosAsync(token, ct);
            }
        }
        catch (SesionCaducadaException)
        {
            return await CaducadaAsync();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido en Mi Club.");
            Error ??= "Ahora mismo no podemos cargar todos los datos del club. Prueba en unos minutos.";
        }
        return Page();
    }

    private async Task BuscarClubesAsync(CancellationToken ct)
    {
        var texto = Buscar?.Trim();
        if (texto is not { Length: >= 3 and <= 60 })
        {
            return;
        }
        try
        {
            Clubes = await publica.BuscarClubesAsync(texto, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al buscador de clubes de Mi Club.");
            Error = "Ahora mismo no se puede buscar clubes. Si sabes el código del club, escríbelo directamente.";
        }
    }

    private async Task<IActionResult> CaducadaAsync()
    {
        await MiClubExtensions.SalirAsync(HttpContext);
        return Redirect("/mi-club?caducada=1");
    }

    /// <summary>Fecha corta en español.</summary>
    public static string Fecha(DateTime? f) => f?.ToString("d MMM yyyy", CultureInfo.GetCultureInfo("es-ES")) ?? "—";

    /// <summary>Fecha y hora en español (los cierres de plazo llevan hora).</summary>
    public static string FechaHora(DateTime? f) =>
        f is not { } x ? "—" : x.TimeOfDay == TimeSpan.Zero ? Fecha(x) : x.ToString("d MMM yyyy 'a las' H:mm", CultureInfo.GetCultureInfo("es-ES"));

    /// <summary>Qué le falta a una preinscripción, en palabras.</summary>
    public static string EstadoPreinscripcion(string estado) => estado switch
    {
        "validada" => "Revisada por la federación",
        "en-revision" => "Pendiente de que la federación la revise",
        "pendiente-pago" => "Falta pagarla",
        _ => estado,
    };

    public static string Genero(string? g) => g switch { "M" => "Masculino", "F" => "Femenino", "X" => "Mixto", _ => g ?? "" };
}
