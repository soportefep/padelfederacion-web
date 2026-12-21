using System.Globalization;
using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Web.Pages;

/// <summary>
/// Crear un equipo en un torneo por equipos, hasta el cierre de la inscripción. Sustituye a Camp_Equipos_Nuevo.asp (la clave
/// del club), Camp_Equipos_Equipo.asp (el formulario), Camp_Equipos_Equipo_Intro.asp (<c>accion=crear</c>) y
/// Camp_Equipos_Resumen.asp. Con la clave de la preinscripción, FEP.Api dice de qué club es y qué géneros hay, comprueba
/// cada licencia y crea el equipo; al terminar se enseña su código, que también va por email. La clave viaja en el
/// formulario; la web no guarda nada.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CrearEquipoModel(
    ClienteCertificados api, Competicion.ContenidoCompeticion contenido, LimiteCertificados limite, ILogger<CrearEquipoModel> log) : FormularioEquipoModel
{
    /// <summary>El torneo (<c>IdPrueba</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? Torneo { get; set; }

    /// <summary>El torneo en la dirección antigua (<c>Camp_Equipos_Nuevo.asp?IdTorneo=</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? IdTorneo { get; set; }

    /// <summary>Clave del club para este torneo.</summary>
    [BindProperty] public string? Clave { get; set; }

    /// <summary>M, F o X.</summary>
    [BindProperty] public string? Genero { get; set; }

    /// <summary>El torneo y el club, con la clave ya comprobada.</summary>
    public FormularioEquipoNuevoWeb? Formulario { get; private set; }

    /// <summary>El equipo que se acaba de crear.</summary>
    public ResultadoCreacionWeb? Creado { get; private set; }

    /// <summary>El torneo tiene su propio formulario (Copa, selecciones…): se sigue en la web actual.</summary>
    public bool EnWebActual { get; private set; }

    /// <summary>Con esa clave no se puede crear (inscripción cerrada…): no se vuelve a pedir.</summary>
    public bool NoSePuede { get; private set; }

    public override bool CapitanEsTecnico => Formulario?.CapitanEsTecnico == true;

    public override SeleccionEquipoWeb? Seleccion => Formulario?.Seleccion;

    public override bool Silla => Formulario?.Silla == true;

    public override CopaEquipoWeb? Copa => Formulario?.Copa;

    public override int? MinJugadores => GeneroElegido?.MinJugadores;

    /// <summary>El género elegido o, si aún no hay ninguno, el único del torneo.</summary>
    public GeneroEquipoWeb? GeneroElegido =>
        Formulario?.Generos.FirstOrDefault(g => string.Equals(g.Genero, Genero, StringComparison.OrdinalIgnoreCase))
        ?? (Formulario?.Generos.Where(g => !g.Completo).ToList() is [var unico] ? unico : null);

    /// <summary>El del género elegido; sin elegir, el mayor (hay filas para cualquiera). Si alguno no tiene máximo, ninguno.</summary>
    public override int? MaxJugadores => GeneroElegido is { } g ? g.MaxJugadores
        : Formulario?.Generos.All(x => x.MaxJugadores is > 0) == true ? Formulario.Generos.Max(x => x.MaxJugadores) : null;

    public string EnlacePagina => string.Create(CultureInfo.InvariantCulture, $"crear-equipo?torneo={Torneo}");

    public override void OnPageHandlerExecuting(Microsoft.AspNetCore.Mvc.Filters.PageHandlerExecutingContext context) => Torneo ??= IdTorneo;

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        Alta = await contenido.AltaClubAsync(Torneo, ct);
        return Page();
    }

    /// <summary>Con la clave del club: el formulario del equipo.</summary>
    public async Task<IActionResult> OnPostAccederAsync(CancellationToken ct)
    {
        await EntrarAsync(contar: true, ct);
        return Page();
    }

    /// <summary>Comprueba el equipo sin crearlo.</summary>
    public Task<IActionResult> OnPostComprobarAsync(CancellationToken ct) => EnviarAsync(soloComprobar: true, ct);

    /// <summary>Comprueba y, si todo está bien, crea el equipo.</summary>
    public Task<IActionResult> OnPostGuardarAsync(CancellationToken ct) => EnviarAsync(soloComprobar: false, ct);

    private async Task<IActionResult> EnviarAsync(bool soloComprobar, CancellationToken ct)
    {
        if (!await EntrarAsync(contar: false, ct))
        {
            return Page();
        }

        var licencias = LeerLicencias();
        if (GeneroElegido is not { } genero)
        {
            ErroresFormulario.Add("Elige el género del equipo.");
            return Page();
        }

        if (licencias is not { } l)
        {
            return Page();
        }

        var sel = LeerSeleccion();

        try
        {
            var (r, fallo) = await api.CrearEquipoAsync(Torneo!.Value,
                new(Clave, genero.Genero, TipoLicenciaCapitan, l.Capitan, Telefono, Email, Observaciones, l.Tecnicos, l.Jugadores, soloComprobar,
                    sel?.Opciones, sel?.Categorias, Copa is null ? null : ClubCopaElegido,
                    Copa is null ? null : CategoriaCopaElegida, Copa is null ? null : NombreEquipoCopa),
                BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            Resultado = r?.Comprobacion;
            Error = fallo?.Mensaje;
            if (r?.Id is not null)
            {
                Creado = r;
                contenido.OlvidarEquipos(Torneo.Value);   // que la ficha lo enseñe ya
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al crear un equipo.");
            // Puede haberse creado aunque no llegue la respuesta: que lo mire antes de repetirlo.
            Error = soloComprobar ? "Ahora mismo no se puede comprobar el equipo. Prueba en unos minutos."
                : "No hemos podido confirmar si el equipo se ha creado. Antes de repetirlo, mira tu correo o la lista de equipos del torneo.";
        }
        return Page();
    }

    /// <summary>
    /// Comprueba la clave con la API; <c>false</c> (con el motivo en <c>Error</c>) si no se puede crear. Solo cuenta para el límite
    /// de la web al escribir la clave (<paramref name="contar"/>): comprobar y crear se pulsan varias veces seguidas, y la API ya
    /// limita por IP y bloquea el torneo tras muchas claves equivocadas.
    /// </summary>
    private async Task<bool> EntrarAsync(bool contar, CancellationToken ct)
    {
        if (Torneo is not > 0)
        {
            return false;
        }

        Alta = await contenido.AltaClubAsync(Torneo, ct);
        if (string.IsNullOrWhiteSpace(Clave))
        {
            Error = Alta.DeFederaciones ? "Escribe la clave de tu federación para este torneo." : $"Escribe la clave que te mandamos al {Alta.Inscribir} el club.";
            return false;
        }

        if (contar && !limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
            return false;
        }

        try
        {
            var (f, fallo) = await api.FormularioEquipoNuevoAsync(Torneo.Value, Clave, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            Formulario = f;
            Error = fallo?.Mensaje;
            NoSePuede = fallo?.Motivo is not null;
            EnWebActual = fallo?.Motivo is "copa" or "otro-proceso";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al entrar a crear un equipo.");
            Error = "Ahora mismo no se puede crear el equipo. Prueba en unos minutos.";
        }
        return Formulario is not null;
    }
}
