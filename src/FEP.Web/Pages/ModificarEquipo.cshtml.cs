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
    ClienteCertificados api, Competicion.ContenidoCompeticion contenido, LimiteCertificados limite, ILogger<ModificarEquipoModel> log) : FormularioEquipoModel
{
    /// <summary>El equipo inscrito (<c>IdEquipo</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? Equipo { get; set; }

    [BindProperty] public string? Codigo { get; set; }

    /// <summary>Lo que se ve sin código (nombre, torneo, si sigue abierta).</summary>
    public InscripcionEquipoWeb? Resumen { get; private set; }

    /// <summary>Los datos del equipo, con el código ya comprobado.</summary>
    public EquipoEdicionWeb? Edicion { get; private set; }

    public override EquipoEdicionWeb? Inscrito => Edicion;

    public override bool CapitanEsTecnico => Edicion?.CapitanEsTecnico == true;

    public override SeleccionEquipoWeb? Seleccion => Edicion?.Seleccion;

    public override bool Silla => Edicion?.Silla == true;

    public override CopaEquipoWeb? Copa => Edicion?.Copa;

    public override int? MinJugadores => Edicion?.MinJugadores;

    public override int? MaxJugadores => Edicion?.MaxJugadores;

    public bool ApiCaida { get; private set; }

    public string EnlacePagina => string.Create(CultureInfo.InvariantCulture, $"modificar-equipo?equipo={Equipo}");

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
            Opciones = [.. e.Jugadores.Select(j => j.Opcion)];
            CategoriasJuego = [.. e.Jugadores.Select(j => j.Categoria)];
            ClubCopa = e.Copa?.Club;
            CategoriaCopa = e.Copa?.Categoria?.ToString(CultureInfo.InvariantCulture);
            NombreEquipoCopa = e.Copa?.NombreEquipo;
        }
        return Page();
    }

    /// <summary>Comprueba los cambios sin guardar.</summary>
    public Task<IActionResult> OnPostComprobarAsync(CancellationToken ct) => EnviarAsync(soloComprobar: true, ct);

    /// <summary>Comprueba y, si todo está bien, guarda.</summary>
    public Task<IActionResult> OnPostGuardarAsync(CancellationToken ct) => EnviarAsync(soloComprobar: false, ct);

    private async Task<IActionResult> EnviarAsync(bool soloComprobar, CancellationToken ct)
    {
        if (await EdicionAsync(contar: false, ct) is null)
        {
            return Page();
        }

        if (LeerLicencias() is not { } l)
        {
            return Page();
        }

        var sel = LeerSeleccion();

        try
        {
            var (r, fallo) = await api.ModificarEquipoAsync(Equipo!.Value,
                new(Codigo, TipoLicenciaCapitan, l.Capitan, Telefono, Email, Observaciones, l.Tecnicos, l.Jugadores, soloComprobar,
                    sel?.Opciones, sel?.Categorias, Copa is null ? null : ClubCopaElegido,
                    Copa is null ? null : CategoriaCopaElegida, Copa is null ? null : NombreEquipoCopa),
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
        else
        {
            Alta = await contenido.AltaClubAsync(Edicion.IdTorneo, ct);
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
            Alta = await contenido.AltaClubAsync(Resumen?.IdTorneo, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido a un equipo inscrito.");
            ApiCaida = true;
        }
    }
}
