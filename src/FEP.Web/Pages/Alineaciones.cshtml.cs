using System.Globalization;
using FEP.Web.Certificados;
using FEP.Web.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Alineaciones de un equipo: el capitán/a, con el código del equipo, elige la pareja de cada partido de sus eliminatorias
/// hasta 30 minutos antes de la hora. Sustituye a EquiposAlineaciones.asp y Equipos-Alineaciones-*.asp, con su mismo recorrido:
/// se pulsa el equipo en un partido del cuadro (<c>?equipo=&amp;partido=</c>), se escribe el código y salen las parejas de ese partido. La hora tope y las
/// normas (puntos, edades, firmas) las comprueba FEP.Api en el servidor al guardar, no al abrir la página. También
/// se puede entrar con el torneo (<c>?torneo=</c>, y se elige el equipo) o con el equipo (<c>?equipo=</c>) y ver todos sus partidos. La web no guarda nada.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AlineacionesModel(
    ClienteCertificados api, ContenidoCompeticion contenido, LimiteCertificados limite, ILogger<AlineacionesModel> log) : PageModel
{
    /// <summary>El torneo, para elegir el equipo.</summary>
    [BindProperty(SupportsGet = true)] public int? Torneo { get; set; }

    /// <summary>El equipo inscrito (<c>IdEquipo</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? Equipo { get; set; }

    [BindProperty] public string? Codigo { get; set; }

    /// <summary>Licencia del capitán/a, para que le mandemos el código.</summary>
    [BindProperty] public string? LicenciaCapitan { get; set; }

    /// <summary>El email (oculto en parte) al que se acaba de mandar el código.</summary>
    public string? CodigoEnviadoA { get; private set; }

    /// <summary>Por qué no se ha mandado el código.</summary>
    public string? ErrorEnvio { get; private set; }

    /// <summary>La eliminatoria que se está poniendo.</summary>
    [BindProperty(SupportsGet = true)] public string? Partido { get; set; }

    /// <summary>El cuadro del que se viene, para volver a él.</summary>
    [BindProperty(SupportsGet = true)] public string? Cuadro { get; set; }

    /// <summary>Licencias elegidas, en el orden de los partidos (primer y segundo jugador/a).</summary>
    [BindProperty] public List<string?> Jugador1 { get; set; } = [];

    [BindProperty] public List<string?> Jugador2 { get; set; } = [];

    /// <summary>Los equipos del torneo para elegir el suyo.</summary>
    public IReadOnlyList<EquiposCategoria> Equipos { get; private set; } = [];

    /// <summary>Lo que se ve sin código (nombre del equipo y torneo).</summary>
    public InscripcionEquipoWeb? Resumen { get; private set; }

    /// <summary>Las eliminatorias del equipo, con el código ya comprobado.</summary>
    public AlineacionesEquipoWeb? Datos { get; private set; }

    /// <summary>La eliminatoria elegida para poner la alineación; <c>null</c>: se enseña la lista.</summary>
    public EliminatoriaEquipoWeb? Elegida { get; private set; }

    /// <summary>La que se acaba de guardar.</summary>
    public EliminatoriaEquipoWeb? Guardada { get; private set; }

    /// <summary>Los partidos que se enseñan: el que se ha pulsado en el cuadro o, sin él, todos.</summary>
    public IReadOnlyList<EliminatoriaEquipoWeb> Visibles =>
        Datos is not { } d ? [] : DelPartido(d) is { } e ? [e] : d.Eliminatorias;

    public ResultadoAlineacionWeb? Resultado { get; private set; }

    public string? Error { get; private set; }

    public bool ApiCaida { get; private set; }

    public string EnlacePagina => Equipo is > 0
        ? string.Create(CultureInfo.InvariantCulture, $"alineaciones?equipo={Equipo}")
        : string.Create(CultureInfo.InvariantCulture, $"alineaciones?torneo={Torneo}");

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        await CargarEntradaAsync(ct);
        return Page();
    }

    /// <summary>Vuelta al cuadro del que se viene.</summary>
    public string EnlaceCuadro(int torneo) => string.Create(CultureInfo.InvariantCulture, $"torneo?id={torneo}")
        + (string.IsNullOrWhiteSpace(Cuadro) ? "" : "&cuadro=" + Uri.EscapeDataString(Cuadro)) + "#cuadros";

    /// <summary>Con el código: las parejas del partido pulsado en el cuadro (si aún está en plazo) o la lista de partidos.</summary>
    public async Task<IActionResult> OnPostAccederAsync(CancellationToken ct)
    {
        if (await DatosAsync(contar: true, ct) is { } d && !string.IsNullOrWhiteSpace(Partido))
        {
            if (DelPartido(d) is null)
            {
                Error = "Ese partido ya no es de este equipo. Aquí tienes los que juega.";
            }
            else if (DelPartido(d) is { Abierta: true })
            {
                ElegirConLoPuesto(d);
            }
        }
        return Page();
    }

    /// <summary>«No tengo el código»: la API lo manda al email de la licencia del capitán/a, nunca a uno que se escriba.</summary>
    public async Task<IActionResult> OnPostCodigoAsync(CancellationToken ct)
    {
        if (Equipo is not > 0)
        {
            ErrorEnvio = "Elige tu equipo.";
        }
        else if (Licencia(LicenciaCapitan) is not { } licencia)
        {
            ErrorEnvio = "Escribe el número de licencia del capitán/a.";
        }
        else if (!limite.Permitir(HttpContext))
        {
            ErrorEnvio = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
        }
        else
        {
            try
            {
                var (email, fallo) = await api.EnviarCodigoEquipoAsync(Equipo.Value, licencia, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
                CodigoEnviadoA = email;
                ErrorEnvio = fallo?.Mensaje;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                log.LogWarning(ex, "FEP.Api no ha respondido al mandar el código de un equipo.");
                ErrorEnvio = "Ahora mismo no podemos mandar el código. Prueba en unos minutos.";
            }
        }
        await CargarEntradaAsync(ct);
        return Page();
    }

    /// <summary>Abre el formulario de una eliminatoria con la alineación que tenga guardada.</summary>
    public async Task<IActionResult> OnPostElegirAsync(CancellationToken ct)
    {
        if (await DatosAsync(contar: false, ct) is { } d)
        {
            ElegirConLoPuesto(d);
        }
        return Page();
    }

    /// <summary>Comprueba la alineación sin guardarla.</summary>
    public Task<IActionResult> OnPostComprobarAsync(CancellationToken ct) => EnviarAsync(soloComprobar: true, ct);

    /// <summary>Comprueba la alineación y, si cumple las normas, la guarda.</summary>
    public Task<IActionResult> OnPostGuardarAsync(CancellationToken ct) => EnviarAsync(soloComprobar: false, ct);

    /// <summary>El jugador/a del equipo con esa licencia.</summary>
    public JugadorAlineacionWeb? Jugador(int? licencia) => Datos?.Jugadores.FirstOrDefault(j => j.Licencia == licencia);

    /// <summary>La licencia elegida en un hueco del formulario.</summary>
    public int? Elegido(int partido, bool segundo) =>
        (segundo ? Jugador2 : Jugador1) is var l && partido < l.Count ? Licencia(l[partido]) : null;

    private async Task<IActionResult> EnviarAsync(bool soloComprobar, CancellationToken ct)
    {
        if (Equipo is not > 0 || string.IsNullOrWhiteSpace(Codigo))
        {
            await DatosAsync(contar: false, ct);
            return Page();
        }

        string? fallo = null;
        try
        {
            List<ParejaElegidaWeb> parejas =
                [.. Enumerable.Range(0, Math.Max(Jugador1.Count, Jugador2.Count)).Select(i => new ParejaElegidaWeb(Elegido(i, false), Elegido(i, true)))];
            var (r, f) = await api.GuardarAlineacionAsync(Equipo.Value, new(Codigo, Partido, parejas, soloComprobar),
                BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            Resultado = r;
            fallo = f?.Mensaje;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al guardar una alineación.");
            fallo = "Ahora mismo no se puede guardar la alineación. Prueba en unos minutos y comprueba si se ha guardado.";
        }

        // Después de guardar, para enseñar la lista ya con los cambios.
        if (await DatosAsync(contar: false, ct) is { } d)
        {
            if (Resultado is { Guardado: true })
            {
                Guardada = DelPartido(d);
            }
            else
            {
                Elegir(d);
            }
        }
        else if (Resultado is { Guardado: true })
        {
            Error = "La alineación se ha guardado, pero ahora mismo no podemos enseñártela. Vuelve a entrar en unos minutos.";
        }
        Error = fallo ?? Error;
        return Page();
    }

    private EliminatoriaEquipoWeb? DelPartido(AlineacionesEquipoWeb d) =>
        d.Eliminatorias.FirstOrDefault(e => string.Equals(e.Clave, Partido?.Trim(), StringComparison.OrdinalIgnoreCase));

    private void ElegirConLoPuesto(AlineacionesEquipoWeb d)
    {
        Elegir(d);
        if (Elegida is { } e)
        {
            Jugador1 = [.. e.Parejas.Select(p => p.Licencia1?.ToString(CultureInfo.InvariantCulture))];
            Jugador2 = [.. e.Parejas.Select(p => p.Licencia2?.ToString(CultureInfo.InvariantCulture))];
        }
    }

    private void Elegir(AlineacionesEquipoWeb d)
    {
        Elegida = DelPartido(d) is { Abierta: true } e ? e : null;
        if (Elegida is null)
        {
            Error ??= "La alineación de ese partido ya no se puede cambiar.";
        }
    }

    /// <summary>Comprueba el código con la API y trae los partidos; <c>null</c> (con el motivo en <see cref="Error"/>) si no.</summary>
    private async Task<AlineacionesEquipoWeb?> DatosAsync(bool contar, CancellationToken ct)
    {
        if (Equipo is not > 0)
        {
            Error = Torneo is > 0 ? "Elige tu equipo." : null;
        }
        else if (string.IsNullOrWhiteSpace(Codigo))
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
                var (d, fallo) = await api.AlineacionesAsync(Equipo.Value, Codigo, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
                Datos = d;
                Error = fallo?.Mensaje;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                log.LogWarning(ex, "FEP.Api no ha respondido a las alineaciones de un equipo.");
                Error = "Ahora mismo no se pueden ver las alineaciones. Prueba en unos minutos.";
            }
        }

        if (Datos is null)
        {
            Codigo = null;   // que lo vuelva a escribir
            await CargarEntradaAsync(ct);
        }
        return Datos;
    }

    /// <summary>Lo que hace falta para pedir el código: el equipo o, si se entra por el torneo, sus equipos.</summary>
    private async Task CargarEntradaAsync(CancellationToken ct)
    {
        try
        {
            if (Equipo is > 0)
            {
                Resumen = await api.EquipoInscritoAsync(Equipo.Value, ct);
                if (Resumen is null)
                {
                    Response.StatusCode = StatusCodes.Status404NotFound;
                }
            }
            else if (Torneo is > 0 and var torneo)
            {
                // Solo con los cuadros publicados: antes no hay partidos, y el listado de equipos no es público hasta el cierre.
                var (cuadros, rc) = await contenido.CuadrosAsync(torneo, ct);
                if (cuadros is { Count: > 0 })
                {
                    var (equipos, re) = await contenido.EquiposAsync(torneo, ct);
                    Equipos = [.. (DatosTorneo.Construir(null, null, equipos).Equipos ?? []).Where(c => c.Equipos.Any(e => e.Id is not null))];
                    ApiCaida = re == ResultadoFicha.Error;
                }
                else
                {
                    ApiCaida = rc == ResultadoFicha.Error;
                }
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido a un equipo inscrito.");
            ApiCaida = true;
        }
    }

    private static int? Licencia(string? v) =>
        int.TryParse(v?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0 ? n : null;
}
