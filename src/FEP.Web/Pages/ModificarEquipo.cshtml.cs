using System.Globalization;
using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Modificar un equipo inscrito en un torneo por equipos, hasta el cierre de la inscripción: capitán/a, contacto,
/// técnicos/as y jugadores/as. Sustituye a Camp_Equipos_Equipo_Modificar.asp + Camp_Equipos_Equipo_Intro.asp
/// (<c>accion=modificar</c>). Primero se pide el código del equipo; con él, FEP.Api da los datos del equipo y comprueba
/// en el servidor cada licencia (las reglas de la web actual) antes de guardar. El código viaja en el formulario y el
/// teléfono y el email de contacto solo se enseñan a quien lo tiene; la web no guarda nada.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ModificarEquipoModel(
    ClienteCertificados api, Competicion.ContenidoCompeticion contenido, LimiteCertificados limite, ILogger<ModificarEquipoModel> log) : PageModel
{
    /// <summary>Filas de jugador del formulario si el torneo no dice su máximo (como la web actual).</summary>
    public const int FilasSinMaximo = 25;

    /// <summary>El equipo inscrito (<c>IdEquipo</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? Equipo { get; set; }

    [BindProperty] public string? Codigo { get; set; }

    [BindProperty] public string? TipoLicenciaCapitan { get; set; }

    [BindProperty] public string? LicenciaCapitan { get; set; }

    [BindProperty] public string? Telefono { get; set; }

    [BindProperty] public string? Email { get; set; }

    [BindProperty] public string? Observaciones { get; set; }

    [BindProperty] public List<string?> Tecnicos { get; set; } = [];

    [BindProperty] public List<string?> Jugadores { get; set; } = [];

    /// <summary>Lo que se ve sin código (nombre, torneo, si sigue abierta).</summary>
    public InscripcionEquipoWeb? Resumen { get; private set; }

    /// <summary>Los datos del equipo, con el código ya comprobado.</summary>
    public EquipoEdicionWeb? Edicion { get; private set; }

    /// <summary>Resultado de la última comprobación o guardado.</summary>
    public ResultadoModificacionWeb? Resultado { get; private set; }

    public string? Error { get; private set; }

    /// <summary>Licencias que no son un número (antes de llamar a la API).</summary>
    public List<string> ErroresFormulario { get; } = [];

    public bool ApiCaida { get; private set; }

    public string EnlacePagina => string.Create(CultureInfo.InvariantCulture, $"modificar-equipo?equipo={Equipo}");

    /// <summary>Filas de jugador del formulario: el máximo del torneo (o 25), y nunca menos de las que ya hay.</summary>
    public int FilasJugadores => Math.Max(Edicion?.MaxJugadores is > 0 and var m ? m : FilasSinMaximo, Jugadores.Count);

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (Equipo is > 0)
        {
            await CargarResumenAsync(ct);
        }
        return Page();
    }

    /// <summary>Con el código: los datos del equipo para modificarlo.</summary>
    public async Task<IActionResult> OnPostAccederAsync(CancellationToken ct)
    {
        if (await EdicionAsync(contar: true, ct) is { } e)
        {
            TipoLicenciaCapitan = e.Capitan.TipoLicencia;
            LicenciaCapitan = e.Capitan.Licencia?.ToString(CultureInfo.InvariantCulture);
            Telefono = e.Telefono;
            Email = e.Email;
            Observaciones = e.Observaciones;
            Tecnicos = [.. e.Tecnicos.Select(t => (string?)t.Licencia.ToString(CultureInfo.InvariantCulture))];
            Jugadores = [.. e.Jugadores.Select(j => (string?)j.Licencia.ToString(CultureInfo.InvariantCulture))];
        }
        return Page();
    }

    /// <summary>Comprueba los cambios sin guardar.</summary>
    public Task<IActionResult> OnPostComprobarAsync(CancellationToken ct) => EnviarAsync(soloComprobar: true, ct);

    /// <summary>Comprueba y, si todo está bien, guarda.</summary>
    public Task<IActionResult> OnPostGuardarAsync(CancellationToken ct) => EnviarAsync(soloComprobar: false, ct);

    /// <summary>El nombre que sale junto a la licencia: el de la última comprobación o el del equipo.</summary>
    public (string? Nombre, string? Categoria, decimal? Puntos, string? Error, bool Nuevo) Jugador(string? licencia) =>
        int.TryParse(licencia, NumberStyles.None, CultureInfo.InvariantCulture, out var l)
            ? Resultado?.Jugadores.FirstOrDefault(j => j.Licencia == l) is { } r ? (r.Nombre, r.Categoria, r.Puntos, r.Error, r.Nuevo)
            : Edicion?.Jugadores.FirstOrDefault(j => j.Licencia == l) is { } j ? (j.Nombre, j.Categoria, j.Puntos, null, false)
            : (null, null, null, null, true)
            : (null, null, null, null, false);

    /// <summary>El nombre (o el error) de un técnico/a de la última comprobación o del equipo.</summary>
    public (string? Nombre, string? Error) Tecnico(string? licencia) =>
        int.TryParse(licencia, NumberStyles.None, CultureInfo.InvariantCulture, out var l)
            ? Resultado?.Tecnicos.FirstOrDefault(t => t.Licencia == l) is { } r ? (r.Nombre, r.Error)
            : (Edicion?.Tecnicos.FirstOrDefault(t => t.Licencia == l)?.Nombre, null)
            : (null, null);

    /// <summary>Las iniciales (dos) de un nombre, para el círculo de cada persona.</summary>
#pragma warning disable CA1822 // se usa desde la vista
    public string Iniciales(string nombre) =>
        string.Concat(nombre.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpperInvariant(p[0])));
#pragma warning restore CA1822

    private async Task<IActionResult> EnviarAsync(bool soloComprobar, CancellationToken ct)
    {
        if (await EdicionAsync(contar: false, ct) is null)
        {
            return Page();
        }

        var tecnicos = Licencias(Tecnicos, "técnico/a");
        var jugadores = Licencias(Jugadores, "jugador/a");
        int? capitan = null;
        if (!string.IsNullOrWhiteSpace(LicenciaCapitan))
        {
            capitan = Numero(LicenciaCapitan) ?? Anotar($"La licencia del capitán/a «{LicenciaCapitan.Trim()}» no es un número.");
        }

        if (ErroresFormulario.Count > 0)
        {
            return Page();
        }

        try
        {
            var (r, fallo) = await api.ModificarEquipoAsync(Equipo!.Value,
                new(Codigo, TipoLicenciaCapitan, capitan, Telefono, Email, Observaciones, tecnicos, jugadores, soloComprobar),
                BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            Resultado = r;
            Error = fallo?.Mensaje;
            if (r is { Guardado: true })
            {
                contenido.OlvidarEquipos(Edicion!.IdTorneo);   // que la ficha enseñe ya los cambios
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al modificar un equipo.");
            Error = "Ahora mismo no se puede modificar el equipo. Prueba en unos minutos.";
        }
        return Page();
    }

    /// <summary>
    /// Comprueba el código con la API y trae los datos del equipo; <c>null</c> (con el motivo en <see cref="Error"/>) si no.
    /// Solo cuenta para el límite de la web al escribir el código (<paramref name="contar"/>): comprobar y guardar se pulsan
    /// muchas veces seguidas, y la API ya limita por IP y bloquea el equipo tras varios códigos equivocados.
    /// </summary>
    private async Task<EquipoEdicionWeb?> EdicionAsync(bool contar, CancellationToken ct)
    {
        if (Equipo is not > 0)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(Codigo))
        {
            Error = "Escribe el código del equipo.";
        }
        else if (contar && !limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
        }
        else
        {
            try
            {
                var (e, fallo) = await api.EdicionEquipoAsync(Equipo.Value, Codigo, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
                Edicion = e;
                Error = fallo?.Mensaje;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                log.LogWarning(ex, "FEP.Api no ha respondido a un equipo para modificarlo.");
                Error = "Ahora mismo no se puede modificar el equipo. Prueba en unos minutos.";
            }
        }

        if (Edicion is null)
        {
            Codigo = null;   // que lo vuelva a escribir
            await CargarResumenAsync(ct);
        }
        return Edicion;
    }

    private async Task CargarResumenAsync(CancellationToken ct)
    {
        try
        {
            Resumen = await api.EquipoInscritoAsync(Equipo!.Value, ct);
            if (Resumen is null)
            {
                Response.StatusCode = StatusCodes.Status404NotFound;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido a un equipo inscrito.");
            ApiCaida = true;
        }
    }

    private List<int> Licencias(List<string?> valores, string quien)
    {
        List<int> licencias = [];
        foreach (var v in valores.Where(v => !string.IsNullOrWhiteSpace(v)))
        {
            if (Numero(v) is { } l)
            {
                licencias.Add(l);
            }
            else
            {
                Anotar($"La licencia de {quien} «{v!.Trim()}» no es un número.");
            }
        }
        return licencias;
    }

    private static int? Numero(string? v) =>
        int.TryParse(v?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0 ? n : null;

    private int? Anotar(string error)
    {
        ErroresFormulario.Add(error);
        return null;
    }
}
