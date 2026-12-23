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

    /// <summary>Vídeo, marcadores en directo y partidos retransmitidos (sección «Directo»).</summary>
    public DirectoTorneo Directo { get; private set; } = DirectoTorneo.Vacio;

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
        // Marcadores en directo: solo los que la API da por «en juego» (publicados, de hoy) y nunca en un torneo terminado; un
        // partido con resultado tampoco está en juego (lo resuelve DatosTorneo). La gestión deja los marcadores publicados
        // para siempre, así que sin esto un torneo pasado saldría «en directo».
        var hoy = DateOnly.FromDateTime(contenido.Ahora.DateTime);
        if (torneo is not null)
        {
            torneo = torneo with { Marcadores = torneo.FechaFin is { } fin && fin < hoy ? [] : [.. (torneo.Marcadores ?? []).Where(m => m.EnJuego ?? true)] };
        }
        var conMarcador = (torneo?.Marcadores ?? []).Select(m => m.IdPartido).OfType<int>().ToHashSet();
        var retransmitidos = (torneo?.Retransmitidos ?? []).ToHashSet();
        var videos = (torneo?.Videos ?? []).Select(v => (v.IdPartido, Id: DirectoTorneo.Id(v.Url))).Where(v => v.Id is not null)
            .DistinctBy(v => v.IdPartido).ToDictionary(v => v.IdPartido, v => v.Id!);
        ResultadoFicha? rInsc;
        if (DeEquipos)
        {
            var equipos = contenido.EquiposEnCache(id);
            InscritosPendientes = equipos is null;
            rInsc = equipos?.Resultado;
            Datos = DatosTorneo.Construir(null, cua, equipos?.Valor, conMarcador, videos, retransmitidos);
        }
        else
        {
            var inscritos = contenido.InscritosEnCache(id);
            InscritosPendientes = inscritos is null;
            rInsc = inscritos?.Resultado;
            Datos = DatosTorneo.Construir(inscritos?.Valor, cua, conMarcador: conMarcador, videos: videos, retransmitidos: retransmitidos);
        }
        DatosNoDisponibles = !InscritosPendientes && rInsc != ResultadoFicha.Ok && rCua != ResultadoFicha.Ok;
        // En caché pero sin listado (la API no lo tiene o falló): la sección sigue saliendo y el navegador pide su aviso
        // («ver los inscritos en la web actual»), que ya está en caché y llega al momento.
        if (!InscritosPendientes && !Datos.TieneInscritos && rCua == ResultadoFicha.Ok)
        {
            InscritosPendientes = true;
        }

        EquiposAbiertos = DeEquipos && EquiposAbiertosHasta(torneo?.FinInscripcionJugadores, torneo?.FechaInicio ?? r?.FechaInicio, ahora);
        // Inscripción de equipos abierta y todavía sin ningún equipo ni cuadro: la sección tiene que salir igual, porque en ella
        // está «¿Qué deseas hacer?», con lo que el club se preinscribe.
        if (EquiposAbiertos && !DatosNoDisponibles && !Datos.HayAlgo)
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
        Ficha = Ficha is null ? null : Ficha with { EquiposAbiertos = EquiposAbiertos };
        // La ficha solo trae FotoCartel; el listado añade el cartel subido como banner de eventos. Sin ninguno: logo de la FEP.
        if (Ficha is { Cartel: null } f && !string.IsNullOrWhiteSpace(r?.CartelUrl))
        {
            Ficha = f with { Cartel = r.CartelUrl };
        }

        FirmaAbierta = CertificadoModel.FirmaAbierta(torneo?.FechaInicio ?? r?.FechaInicio, ahora);
        ArbitrosFirman = DeEquipos && (torneo?.FinInscripcionJugadores ?? torneo?.FinInscripcion ?? r?.FinInscripcion) is { } cierreEquipos && cierreEquipos <= ahora;
        ViewData[ClavePreinscripcion] = PreinscripcionDe(torneo, ahora);
        ViewData[ClaveCancelado] = Ficha?.Estado == "cancelado";
        // «Clubes preinscritos», solo mientras sigue abierta la inscripción (la de equipos o, si no la hay, la preinscripción).
        Alta = AltaClub.De(torneo);
        ClubesVisibles = DeEquipos && Alta.ConListado && EquiposAbiertosHasta(torneo?.FinInscripcionJugadores ?? torneo?.FinInscripcion ?? r?.FinInscripcion, torneo?.FechaInicio ?? r?.FechaInicio, ahora);
        Directo = DirectoTorneo.Construir(torneo, Datos, Ficha?.Estado == "cancelado", hoy) with { Finalizado = Ficha?.Estado == "finalizada" };
        BuscoPareja = await FEP.Web.BuscoPareja.SeccionBuscoPareja.CargarAsync(HttpContext, Ficha?.Cat, Ficha?.Estado, id, ct);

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
        var resumen = torneo is null ? await contenido.BuscarResumenAsync(id, ct) : null;
        var tipo = torneo?.Tipo ?? resumen?.Tipo;
        // Con el plazo de inscripción abierto, el listado va por fecha de inscripción; cerrado, por puntos.
        var porPuntos = !Formato.InscripcionAbierta(torneo?.FinInscripcion ?? resumen?.FinInscripcion, torneo?.FechaInicio ?? resumen?.FechaInicio, contenido.Ahora.DateTime);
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
        var firmaAbierta = CertificadoModel.FirmaAbierta(torneo?.FechaInicio ?? resumen?.FechaInicio, contenido.Ahora.DateTime);
        var equiposAbiertos = EsDeEquipos(torneo?.Tipo ?? resumen?.Tipo) && EquiposAbiertosHasta(torneo?.FinInscripcionJugadores, torneo?.FechaInicio ?? resumen?.FechaInicio, contenido.Ahora.DateTime);
        // El certificado sale después del sorteo, que la FEP hace en SFEP tras el cierre: sorteado = ya tiene cuadros (en
        // caché: la página los acaba de pedir).
        var sorteado = porPuntos && (await contenido.CuadrosAsync(id, ct)).Valor is { Count: > 0 };
        var seccion = Partial("_InscritosTorneo", (datos, false, (ResultadoFicha?)resultado, Formato.EnlaceWebActual(id, torneo?.Modalidad ?? resumen?.Modalidad, tipo), numero, "", id, porPuntos, firmaAbierta, sorteado, equiposAbiertos));
        seccion.ViewData[ClavePreinscripcion] = PreinscripcionDe(torneo, contenido.Ahora.DateTime);   // Partial no hereda el de la página
        seccion.ViewData[ClaveCancelado] = Formato.SinCancelado(torneo?.Nombre ?? resumen?.Nombre).Cancelado;
        return seccion;
    }

    /// <summary>
    /// Listado de inscritos en Excel (<c>torneo?handler=excel&amp;id=…&amp;cat=…&amp;orden=desc|asc</c>): la categoría elegida
    /// (o todas) en el orden elegido. 404 si no hay nada que descargar.
    /// </summary>
    public async Task<IActionResult> OnGetExcelAsync([FromQuery] string? cat, [FromQuery] string? orden, CancellationToken ct)
    {
        if (IdPedido is not { } id || id <= 0)
        {
            return NotFound();
        }

        var (torneo, _) = await contenido.TorneoAsync(id, ct);
        var resumen = torneo is null ? await contenido.BuscarResumenAsync(id, ct) : null;
        // Hasta el cierre de su inscripción, de los equipos solo se ve cuáles hay (en la ficha): sin Excel.
        if (EsDeEquipos(torneo?.Tipo ?? resumen?.Tipo) && EquiposAbiertosHasta(torneo?.FinInscripcionJugadores, torneo?.FechaInicio ?? resumen?.FechaInicio, contenido.Ahora.DateTime))
        {
            return NotFound();
        }

        var datos = EsDeEquipos(torneo?.Tipo ?? resumen?.Tipo)
            ? DatosTorneo.Construir(null, null, (await contenido.EquiposAsync(id, ct)).Valor)
            : DatosTorneo.Construir((await contenido.InscritosAsync(id, ct)).Valor, null);
        var nombre = torneo?.Nombre ?? resumen?.Nombre ?? $"Torneo {id}";
        if (ListadoInscritosExcel.Crear(datos, nombre, cat, orden is "asc" or "desc" ? orden : null) is not { } libro)
        {
            return NotFound();
        }
        return File(libro.Bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", libro.Archivo);
    }

    /// <summary>Aún se pueden firmar las autorizaciones (hasta 24 horas antes del inicio): si no, no sale «Firmar».</summary>
    public bool FirmaAbierta { get; private set; } = true;

    /// <summary>
    /// Torneo por equipos con la inscripción de equipos cerrada: en «Equipo arbitral» cada juez-árbitro tiene su enlace para
    /// firmar las autorizaciones o pedir su certificado (antes Camp_Equipos_Firmar_Arbitros_Acceso.asp).
    /// </summary>
    public bool ArbitrosFirman { get; private set; }

    /// <summary>
    /// Torneo por equipos con el plazo de inscripción de los equipos abierto (<c>FechaInscripcion</c>, después de la
    /// preinscripción): sale «¿Qué deseas hacer?» y la lista de equipos, cada uno con su botón para entrar con el código.
    /// </summary>
    public bool EquiposAbiertos { get; private set; }

    /// <summary>Botón «Clubes preinscritos» (o «Federaciones preinscritas»): torneo por equipos con la inscripción aún abierta, menos en la Copa y en las ligas de federaciones.</summary>
    public bool ClubesVisibles { get; private set; }

    /// <summary>Cómo se llama dar de alta un club en este torneo (con o sin preinscripción).</summary>
    public AltaClub Alta { get; private set; } = AltaClub.ConPreinscripcion;

    /// <summary>Dónde va en <c>ViewData</c> lo que «¿Qué deseas hacer?» sabe de la preinscripción (<see cref="PreinscripcionDe"/>).</summary>
    internal const string ClavePreinscripcion = "PreinscripcionClub";

    /// <summary>Torneo cancelado: de los equipos queda la lista (para eliminar el suyo), sin «¿Qué deseas hacer?».</summary>
    internal const string ClaveCancelado = "TorneoCancelado";

    /// <summary>
    /// Si «¿Qué deseas hacer?» ofrece preinscribir el club: como Camp_Equipos.asp, solo en los torneos por clubes y dentro de
    /// su plazo. Cerrado, <c>Fin</c> dice cuándo terminó. Si la API no dice la clase de equipos (versión anterior), se
    /// ofrece: la página de la preinscripción lo comprueba igual.
    /// </summary>
    internal static (bool Ofrecer, DateTime? Fin, AltaClub Alta) PreinscripcionDe(FEP.Web.Api.TorneoDetalleDto? torneo, DateTime ahora) =>
        Formato.SinCancelado(torneo?.Nombre).Cancelado ? (false, null, AltaClub.De(torneo))
        : string.IsNullOrWhiteSpace(torneo?.ClaseEquipos) ? (true, null, AltaClub.De(torneo))
        : (torneo.FinPreinscripcionClub is { } fin && fin > ahora, torneo.FinPreinscripcionClub, AltaClub.De(torneo));

    private static bool EquiposAbiertosHasta(DateTime? cierre, DateOnly? inicio, DateTime ahora) => Formato.InscripcionAbierta(cierre, inicio, ahora);

    /// <summary>El torneo es por equipos (sus inscritos son equipos, no parejas).</summary>
    public bool DeEquipos { get; private set; }

    /// <summary>«Busco pareja» (solo torneos de menores con la inscripción abierta); <c>null</c> si no toca o la API falla.</summary>
    public FEP.Web.BuscoPareja.BuscoParejaTorneoWeb? BuscoPareja { get; private set; }

    private static bool EsDeEquipos(string? tipo) => string.Equals(tipo?.Trim(), "EQUIPOS", StringComparison.OrdinalIgnoreCase);
}
