using FEP.Web.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Ficha de un torneo (antes <c>Torneos_Previo.asp</c>, que llevaba a <c>Camp_Parejas</c>, <c>Camp_Silla</c> o
/// <c>Camp_Equipos</c>). <c>?id=</c>; también acepta <c>?idtorneo=</c> de la web antigua.
/// </summary>
public sealed class TorneoModel(ContenidoCompeticion contenido) : PageModel
{
    [BindProperty(SupportsGet = true)] public int? Id { get; set; }

    [BindProperty(SupportsGet = true, Name = "idtorneo")] public int? IdTorneo { get; set; }

    /// <summary>Cuadro que se enseña (<see cref="CuadroTorneo.Id"/>); sin él, el primero.</summary>
    [BindProperty(SupportsGet = true)] public string? Cuadro { get; set; }

    /// <summary>La ficha (completa o solo con el resumen del listado); <c>null</c> si no se ha encontrado.</summary>
    public FichaTorneo? Ficha { get; private set; }

    /// <summary>Inscritos, cuadros, horarios y resultados (vacíos si la API aún no los da).</summary>
    public DatosTorneo Datos { get; private set; } = DatosTorneo.Construir(null, null);

    /// <summary>La API no ha dado ni inscritos ni cuadros (no responde o aún no tiene esos datos): se enlaza la web actual.</summary>
    public bool DatosNoDisponibles { get; private set; }

    /// <summary>
    /// Los inscritos no estaban en caché: la ficha no los espera (la API puede tardar mucho) y el navegador los pide aparte
    /// a <see cref="OnGetInscritosAsync"/>.
    /// </summary>
    public bool InscritosPendientes { get; private set; }

    /// <summary>Número de la sección de inscritos (lo manda el navegador al pedirlos aparte).</summary>
    [BindProperty(SupportsGet = true)] public int? N { get; set; }

    /// <summary>La API no ha respondido (o ha fallado) y el torneo no está en los listados.</summary>
    public bool ApiCaida { get; private set; }

    public int? IdPedido => Id ?? IdTorneo;

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (IdPedido is not { } id || id <= 0)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return Page();
        }

        var ahora = contenido.Ahora.DateTime;
        // Ficha, resumen del listado y cuadros a la vez. Los inscritos, solo si ya están en caché: si no, se piden aparte.
        var detalle = contenido.TorneoAsync(id, ct);
        var resumen = contenido.BuscarResumenAsync(id, ct);
        var cuadros = contenido.CuadrosAsync(id, ct);
        var (torneo, resultado) = await detalle;
        var r = await resumen;
        var (cua, rCua) = await cuadros;
        // En los torneos por equipos, los inscritos son los equipos (otro listado de la API).
        DeEquipos = EsDeEquipos(torneo?.Tipo ?? r?.Tipo);
        ResultadoFicha? rInsc;
        if (DeEquipos)
        {
            var equipos = contenido.EquiposEnCache(id);
            InscritosPendientes = equipos is null;
            rInsc = equipos?.Resultado;
            Datos = DatosTorneo.Construir(null, cua, equipos?.Valor);
        }
        else
        {
            var inscritos = contenido.InscritosEnCache(id);
            InscritosPendientes = inscritos is null;
            rInsc = inscritos?.Resultado;
            Datos = DatosTorneo.Construir(inscritos?.Valor, cua);
        }
        DatosNoDisponibles = !InscritosPendientes && rInsc != ResultadoFicha.Ok && rCua != ResultadoFicha.Ok;
        // En caché pero sin listado (la API no lo tiene o falló): la sección sigue saliendo y el navegador pide su aviso
        // («ver los inscritos en la web actual»), que ya está en caché y llega al momento.
        if (!InscritosPendientes && !Datos.TieneInscritos && rCua == ResultadoFicha.Ok)
        {
            InscritosPendientes = true;
        }

        if (torneo is not null)
        {
            Ficha = FichaTorneo.DesdeDetalle(torneo, r?.Grupos, ahora);
        }
        else if (r is not null)
        {
            Ficha = FichaTorneo.DesdeResumen(r, ahora);
        }
        // La ficha solo trae FotoCartel; el listado añade el cartel subido como banner de eventos. Sin ninguno: logo de la FEP.
        if (Ficha is { Cartel: null } f && !string.IsNullOrWhiteSpace(r?.CartelUrl))
        {
            Ficha = f with { Cartel = r.CartelUrl };
        }

        if (Ficha is null)
        {
            ApiCaida = resultado == ResultadoFicha.Error;
            if (!ApiCaida)
            {
                Response.StatusCode = StatusCodes.Status404NotFound;
            }
        }
        return Page();
    }

    /// <summary>
    /// <c>torneo?handler=inscritos&amp;id=X&amp;n=4</c>: la sección de inscritos sola (HTML), con el tiempo de espera largo. La
    /// pide el navegador cuando la ficha sale sin ellos.
    /// </summary>
    public async Task<IActionResult> OnGetInscritosAsync(CancellationToken ct)
    {
        if (IdPedido is not { } id || id <= 0)
        {
            return NotFound();
        }

        // El tipo sale de la ficha (en caché: la acaba de pedir la página) o, si no la hay, del listado.
        var (torneo, _) = await contenido.TorneoAsync(id, ct);
        var tipo = torneo?.Tipo ?? (await contenido.BuscarResumenAsync(id, ct))?.Tipo;
        DatosTorneo datos;
        ResultadoFicha resultado;
        if (EsDeEquipos(tipo))
        {
            var (equipos, rEq) = await contenido.EquiposAsync(id, ct);
            (datos, resultado) = (DatosTorneo.Construir(null, null, equipos), rEq);
        }
        else
        {
            var (insc, rInsc) = await contenido.InscritosAsync(id, ct);
            (datos, resultado) = (DatosTorneo.Construir(insc, null), rInsc);
        }

        var numero = (N ?? 1).ToString("00", System.Globalization.CultureInfo.InvariantCulture);
        return Partial("_InscritosTorneo", (datos, false, (ResultadoFicha?)resultado, Formato.EnlaceWebActual(id), numero, ""));
    }

    /// <summary>El torneo es por equipos (sus inscritos son equipos, no parejas).</summary>
    public bool DeEquipos { get; private set; }

    private static bool EsDeEquipos(string? tipo) => string.Equals(tipo?.Trim(), "EQUIPOS", StringComparison.OrdinalIgnoreCase);
}
