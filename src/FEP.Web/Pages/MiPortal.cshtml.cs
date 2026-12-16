using System.Globalization;
using FEP.Web.MiPortal;
using FEP.Web.Rankings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Mi Portal (antes Consulta_Tu_Licencia): sin sesión, el acceso con licencia y clave personal; con sesión, la zona
/// privada: resumen, mis datos (contacto, comunicaciones, clave y club nacional), carné, competición y rankings. Todo lo
/// pide el servidor de la web a FEP.Api con el token de la persona, que va cifrado en la cookie y nunca llega al navegador.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MiPortalModel(ClienteMiPortal api, LimiteMiPortal limite, ContenidoRankings rankings, ILogger<MiPortalModel> log) : PageModel
{
    /// <summary>Secciones de la zona privada: valor de <c>?s=</c> y título.</summary>
    public static readonly IReadOnlyList<(string Clave, string Titulo)> Secciones =
        [("resumen", "Resumen"), ("datos", "Mis datos"), ("competicion", "Competición"), ("rankings", "Rankings")];

    [BindProperty(SupportsGet = true, Name = "s")] public string? Seccion { get; set; }

    /// <summary>Texto para buscar el club nacional.</summary>
    [BindProperty(SupportsGet = true, Name = "club")] public string? BuscarClub { get; set; }

    /// <summary>Qué se acaba de guardar (para el aviso).</summary>
    [BindProperty(SupportsGet = true, Name = "ok")] public string? Guardado { get; set; }

    [BindProperty] public int? Licencia { get; set; }

    [BindProperty] public string? Clave { get; set; }

    [BindProperty] public FormularioContacto Contacto { get; set; } = new();

    [BindProperty] public FormularioClave CambioClave { get; set; } = new();

    [BindProperty] public string? IdClub { get; set; }

    public bool ConSesion { get; private set; }

    public PerfilWeb? Perfil { get; private set; }

    public CompeticionWeb? Competicion { get; private set; }

    public EstadisticasJugador? Estadisticas { get; private set; }

    public IReadOnlyList<ProvinciaWeb> Provincias { get; private set; } = [];

    public IReadOnlyList<ClubWeb>? Clubes { get; private set; }

    public string? Error { get; private set; }

    /// <summary>Error de un formulario de «Mis datos»: qué formulario y su mensaje.</summary>
    public (string Formulario, string Mensaje)? ErrorFormulario { get; private set; }

    /// <summary>La sesión ha caducado (se avisa en el acceso).</summary>
    public bool Caducada { get; private set; }

    public string SeccionActual => Secciones.Any(s => s.Clave == Seccion) ? Seccion! : "resumen";

    public LicenciaWeb? LicenciaJugador => Perfil?.Licencias.FirstOrDefault(l => l.Tipo == "J") ?? Perfil?.Licencias.FirstOrDefault(l => l.Tipo == "S");

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        Caducada = Request.Query.ContainsKey("caducada");
        return await PintarAsync(ct);
    }

    public async Task<IActionResult> OnPostEntrarAsync(CancellationToken ct)
    {
        var clave = Clave?.Trim();
        Clave = null;   // nunca se vuelve a pintar
        if (Licencia is not > 0 || string.IsNullOrEmpty(clave))
        {
            Error = "Escribe tu número de licencia y tu clave.";
            return Page();
        }
        if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
            return Page();
        }

        try
        {
            var (sesion, fallo) = await api.IniciarAsync(Licencia.Value, clave, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            if (sesion is not null)
            {
                await MiPortalExtensions.EntrarAsync(HttpContext, sesion);
                return Redirect("/mi-portal");
            }
            Error = fallo!.Estado == 503 ? "Mi Portal no está disponible ahora mismo. Prueba en unos minutos." : fallo.Mensaje;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al inicio de sesión de Mi Portal.");
            Error = "Ahora mismo no se puede entrar en Mi Portal. Prueba en unos minutos.";
        }
        return Page();
    }

    public async Task<IActionResult> OnPostSalirAsync()
    {
        await MiPortalExtensions.SalirAsync(HttpContext);
        return Redirect("/mi-portal");
    }

    public async Task<IActionResult> OnGetCarnetAsync(string? tipo, CancellationToken ct)
    {
        if (await MiPortalExtensions.TokenAsync(HttpContext) is not { } token)
        {
            return Redirect("/mi-portal");
        }

        try
        {
            if (await api.CarnetAsync(token, tipo ?? "J", ct) is { } carnet)
            {
                return File(carnet.Pdf, "application/pdf", carnet.Nombre);
            }
            Error = "No tienes esa licencia vigente esta temporada: el carné solo se descarga con la licencia tramitada del año en curso.";
        }
        catch (SesionCaducadaException)
        {
            return await CaducadaAsync();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha dado el carné.");
            Error = "Ahora mismo no se puede descargar el carné. Prueba en unos minutos.";
        }
        return await PintarAsync(ct);
    }

    public Task<IActionResult> OnPostContactoAsync(CancellationToken ct) =>
        CambiarAsync("contacto", "contacto", new
        {
            Contacto.Domicilio,
            Contacto.Localidad,
            Contacto.CodigoPostal,
            Contacto.IdProvincia,
            Contacto.Telefono,
            Contacto.Movil,
            Contacto.Email,
            Contacto.RecibirComunicaciones,
        }, ct);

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

    public Task<IActionResult> OnPostClubAsync(CancellationToken ct) =>
        CambiarAsync("club-nacional", "club", new { idClub = IdClub }, ct);

    private async Task<IActionResult> CambiarAsync(string ruta, string formulario, object cuerpo, CancellationToken ct)
    {
        Seccion = "datos";
        if (await MiPortalExtensions.TokenAsync(HttpContext) is not { } token)
        {
            return Redirect("/mi-portal");
        }

        try
        {
            if (await api.CambiarAsync(ruta, cuerpo, token, ct) is not { } fallo)
            {
                return Redirect("/mi-portal?s=datos&ok=" + formulario + "#" + formulario);
            }
            ErrorFormulario = (formulario, fallo.Mensaje);
        }
        catch (SesionCaducadaException)
        {
            return await CaducadaAsync();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha guardado un cambio de Mi Portal ({Ruta}).", ruta);
            ErrorFormulario = (formulario, "No se ha podido guardar el cambio. Prueba en unos minutos.");
        }
        return await PintarAsync(ct, conservarContacto: formulario == "contacto");
    }

    private async Task<IActionResult> PintarAsync(CancellationToken ct, bool conservarContacto = false)
    {
        if (await MiPortalExtensions.TokenAsync(HttpContext) is not { } token)
        {
            return Page();
        }

        ConSesion = true;
        try
        {
            Perfil = await api.PerfilAsync(token, ct);
            if (Perfil is null)
            {
                await MiPortalExtensions.SalirAsync(HttpContext);
                ConSesion = false;
                Error = "No encontramos tu ficha. Si el problema sigue, contacta con la federación.";
                return Page();
            }

            if (!conservarContacto)
            {
                Contacto = FormularioContacto.De(Perfil.Contacto);
            }

            switch (SeccionActual)
            {
                case "resumen":
                case "competicion":
                    Competicion = await api.CompeticionAsync(token, ct);
                    if (SeccionActual == "resumen" && LicenciaJugador is { } lj)
                    {
                        Estadisticas = await rankings.EstadisticasAsync(lj.Numero, ct);
                    }
                    break;
                case "rankings":
                    if (LicenciaJugador is { } j)
                    {
                        Estadisticas = await rankings.EstadisticasAsync(j.Numero, ct);
                    }
                    break;
                case "datos":
                    Provincias = await api.ProvinciasAsync(ct);
                    var texto = BuscarClub?.Trim();
                    if (texto is { Length: >= 3 and <= 60 })
                    {
                        Clubes = await api.BuscarClubesAsync(texto, ct);
                    }
                    break;
            }
        }
        catch (SesionCaducadaException)
        {
            return await CaducadaAsync();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido en Mi Portal.");
            Error ??= "Ahora mismo no podemos cargar todos tus datos. Prueba en unos minutos.";
        }
        return Page();
    }

    private async Task<IActionResult> CaducadaAsync()
    {
        await MiPortalExtensions.SalirAsync(HttpContext);
        return Redirect("/mi-portal?caducada=1");
    }

    /// <summary>Fecha corta en español.</summary>
    public static string Fecha(DateTime? f) => f?.ToString("d MMM yyyy", CultureInfo.GetCultureInfo("es-ES")) ?? "—";
}

/// <summary>Formulario de contacto y comunicaciones.</summary>
public sealed class FormularioContacto
{
    public string? Domicilio { get; set; }
    public string? Localidad { get; set; }
    public string? CodigoPostal { get; set; }
    public int? IdProvincia { get; set; }
    public string? Telefono { get; set; }
    public string? Movil { get; set; }
    public string? Email { get; set; }
    public bool RecibirComunicaciones { get; set; }

    public static FormularioContacto De(ContactoWeb c) => new()
    {
        Domicilio = c.Domicilio,
        Localidad = c.Localidad,
        CodigoPostal = c.CodigoPostal,
        IdProvincia = c.IdProvincia,
        Telefono = c.Telefono,
        Movil = c.Movil,
        Email = c.Email,
        RecibirComunicaciones = c.RecibirComunicaciones,
    };
}

/// <summary>Formulario del cambio de clave.</summary>
public sealed class FormularioClave
{
    public string? Actual { get; set; }
    public string? Nueva { get; set; }
    public string? Repetir { get; set; }
}
