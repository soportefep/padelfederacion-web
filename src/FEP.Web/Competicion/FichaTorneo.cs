using System.Globalization;
using FEP.Web.Api;

namespace FEP.Web.Competicion;

/// <summary>Categoría de inscripción lista para la tabla.</summary>
public sealed record CategoriaFila(string Nombre, string? Genero, string? Cuota, string? Nacidos, string? Ranking, bool LicenciaRenovada)
{
    /// <summary>
    /// Cuota 0, que se escribe como en la web actual («0 euros»). No quiere decir que sea gratis: también la llevan los torneos
    /// que se inscriben y se cobran en la web de otro organizador.
    /// </summary>
    internal const string CuotaCero = "0 €";
}

/// <summary>Clasificatorio de una federación en la ficha del torneo que los agrupa.</summary>
/// <param name="Federacion">Territorio («Andalucía»).</param>
public sealed record ClasificatorioFicha(int Id, string Federacion, string Nombre, string Fechas, string? Ciudad);

/// <summary>
/// Ficha de un torneo (la antigua <c>Torneos_Previo.asp</c> → <c>Camp_Parejas</c>, <c>Camp_Silla</c> o <c>Camp_Equipos</c>):
/// datos, plazo de inscripción, sede, categorías, documentos y jueces. Inscripción, inscritos y cuadros siguen en la web
/// actual hasta que la API los dé. Si la API no da la ficha, se pinta solo la cabecera con el resumen del listado.
/// </summary>
/// <param name="Completa">Viene de la ficha de la API (si no, del resumen del listado: sin categorías, sede ni documentos).</param>
/// <param name="Estado">abierta, proxima, en-juego, finalizada o cancelado.</param>
public sealed record FichaTorneo(
    int Id, string Nombre, string Tipo, string TipoClave, string Cat, string Fechas, string? Dias, string? Mes, string? Lugar,
    string? Cartel, string Estado, string? Cierre, string? CierreTexto, ClubTorneoDto? Club,
    IReadOnlyList<CategoriaFila> Categorias, IReadOnlyList<DocumentoTorneoDto> Documentos, IReadOnlyList<JuezTorneoDto> Jueces,
    IReadOnlyList<string> InfoAdicional, IReadOnlyList<string> InfoInscripcion, IReadOnlyList<string> Observaciones,
    bool PagoTpv, bool Wildcard, int Entrenadores, bool Completa)
{
    public (string Texto, string Clase) Etiqueta => Formato.Etiquetas[Cat];

    /// <summary>La ficha en la web actual o, en los menores por parejas, en la del circuito de menores.</summary>
    public string EnlaceWebActual => CircuitoMenores ? Formato.EnlaceWebActual(Id, "MENORES", "PAREJAS") : Formato.EnlaceWebActual(Id);

    /// <summary>
    /// Cómo se paga, para «Datos clave»; <c>null</c> si el torneo no tiene cuota. En silla por parejas
    /// (<c>Camp_Silla_intro.asp</c>) y en inclusivo (<c>Camp_Parejas_Inclusivo_intro.asp</c>) la inscripción se guarda sin
    /// pasar por la pasarela, aunque el torneo tenga marcado el pago con tarjeta.
    /// </summary>
    public string? Pago =>
        Categorias.Count > 0 && Categorias.All(c => c.Cuota is null or CategoriaFila.CuotaCero) && PagoTpv ? null
        : CopaParejas ? "Con tarjeta, con el enlace que recibe la pareja cuando la inscribe su federación"
        : PagoTpv && !Inclusivo && !LigaParejas && !(Cat == "sil" && TipoClave != "equipos") ? "Con tarjeta al inscribirte"
        : "Según las instrucciones de la inscripción";

    /// <summary>
    /// Clasificatorios de menores que agrupa este torneo, por federación (el selector de <c>Camp_Clasificatorio.asp</c>): los
    /// inscritos y los cuadros están en la ficha de cada uno. Vacío en los demás torneos.
    /// </summary>
    public IReadOnlyList<ClasificatorioFicha> Clasificatorios { get; init; } = [];

    private static IReadOnlyList<ClasificatorioFicha> ClasificatoriosDe(IReadOnlyList<ClasificatorioDto>? clasificatorios) =>
        [.. (clasificatorios ?? [])
            .Select(c => (Dto: c, Territorio: Federaciones.NombreCorto(new FederacionDto(c.Federacion, c.NombreFederacion ?? c.Nombre, null, null, null))))
            .OrderBy(c => c.Territorio, StringComparer.Create(Formato.Es, ignoreCase: true)).ThenBy(c => c.Dto.FechaInicio).ThenBy(c => c.Dto.Id)
            .Select(c =>
            {
                var (inicio, fin) = Fechas_(c.Dto.FechaInicio, c.Dto.FechaFin);
                return new ClasificatorioFicha(c.Dto.Id, c.Territorio, Formato.Texto(c.Dto.Nombre), Formato.FechasLargas(inicio, fin),
                    string.IsNullOrWhiteSpace(c.Dto.Ciudad) ? null : Federaciones.SinMayusculas(Formato.Texto(c.Dto.Ciudad)));
            })];

    /// <summary>De qué comunidad o provincia hay que ser para inscribirse; vacío si da igual y en los torneos por equipos.</summary>
    public IReadOnlyList<string> Requisitos { get; init; } = [];

    /// <summary>Circuito inclusivo por parejas.</summary>
    public bool Inclusivo { get; init; }

    /// <summary>
    /// Liga por parejas de la FEP: no se inscribe por la web (el formulario de la actual, Camp_Liga.asp, es el de una jornada de
    /// madres e hijas de 2022). En lugar de «Inscribirme», la ficha dice que se escriba a competición.
    /// </summary>
    public bool LigaParejas { get; init; }

    /// <summary>Menores por parejas: se inscriben en la web del circuito de menores.</summary>
    public bool CircuitoMenores { get; init; }

    /// <summary>La pareja se inscribe (y paga) en esta web; si no, «Inscribirme» lleva a la web actual.</summary>
    public bool InscripcionWeb { get; init; }

    /// <summary>Copa por parejas: inscribe la federación autonómica, con su clave, y la pareja paga después.</summary>
    public bool CopaParejas { get; init; }

    /// <summary>Plazos del torneo para «Datos clave»: uno en parejas; en equipos, la preinscripción y la inscripción.</summary>
    public IReadOnlyList<PlazoFicha> Plazos { get; init; } = [];

    /// <summary>El plazo que corre ahora (el de la cuenta atrás); <c>null</c> si la inscripción está cerrada.</summary>
    public PlazoFicha? PlazoAbierto { get; init; }

    /// <summary>Torneo de empresas: ya no se organizan, así que no tiene inscripción.</summary>
    public bool Empresas { get; init; }

    /// <summary>Torneo por equipos con la inscripción de equipos abierta: en la ficha sale «¿Qué deseas hacer?».</summary>
    public bool EquiposAbiertos { get; init; }

    /// <summary>
    /// Adónde lleva «Inscribirme»: en los torneos por equipos, a «¿Qué deseas hacer?» (preinscribir el club, crear un equipo,
    /// entrar en uno…); en los demás, al formulario de la pareja.
    /// </summary>
    public string EnlaceInscripcion => EquiposAbiertos ? Formato.EnlaceFicha(Id) + Formato.AnclaEquipos : Inclusivo ? string.Create(CultureInfo.InvariantCulture, $"inscribirse-inclusivo?torneo={Id}") : InscripcionWeb ? string.Create(CultureInfo.InvariantCulture, $"inscribirse?torneo={Id}") : EnlaceWebActual;

    /// <summary>
    /// El lugar donde se juega en Google Maps: por las coordenadas del club si las tiene y, si no, buscando el club, su
    /// dirección y la ciudad. <c>null</c> si no se sabe dónde es.
    /// </summary>
    public string? Mapa { get; init; }

    /// <summary>
    /// Notificaciones de la gestión (Torneos_Notificaciones.asp; en la web antigua, el bloque «NOTIFICACIONES»), en HTML ya
    /// saneado por la API. <c>null</c> si no hay o si solo trae etiquetas vacías del editor.
    /// </summary>
    public string? Notificaciones { get; init; }

    internal static string? NotificacionesDe(string? html) =>
        string.IsNullOrWhiteSpace(html)
        || System.Text.RegularExpressions.Regex.Replace(html, @"<[^>]*>|&nbsp;|&#160;|\s", "").Length == 0 ? null : html.Trim();

    internal static string? MapaDe(ClubTorneoDto? club, string? ciudad)
    {
        if (club is { Latitud: { } la, Longitud: { } lo } && (la != 0 || lo != 0))
        {
            return string.Create(CultureInfo.InvariantCulture, $"https://www.google.com/maps/search/?api=1&query={la},{lo}");
        }
        var partes = new[] { club?.Nombre, club?.Direccion, ciudad }.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => Formato.Texto(p)).ToList();
        return partes.Count == 0 ? null : "https://www.google.com/maps/search/?api=1&query=" + Uri.EscapeDataString(string.Join(", ", partes));
    }

    /// <summary>Web del club con su esquema (en la base de datos muchas vienen sin «https://»).</summary>
    public string? WebClub => Club?.Web is { } w && !string.IsNullOrWhiteSpace(w)
        ? (w.Trim().StartsWith("http", StringComparison.OrdinalIgnoreCase) ? w.Trim() : "https://" + w.Trim())
        : null;

    /// <param name="grupos">Los del listado, si está en él: solo se usan si la ficha no los trae.</param>
    internal static FichaTorneo DesdeDetalle(TorneoDetalleDto t, IReadOnlyList<string>? grupos, DateTime ahoraMadrid)
    {
        var (inicio, fin) = Fechas_(t.FechaInicio, t.FechaFin);
        // En equipos, la inscripción sigue abierta después de la preinscripción: hasta que cierra la de los equipos.
        var plazos = PlazoFicha.De(t);
        var plazo = Formato.SinCancelado(t.Nombre).Cancelado ? null : plazos.FirstOrDefault(p => Formato.InscripcionAbierta(p.Fin, inicio, ahoraMadrid));
        var abierta = plazo is not null;
        var tipo = t.Tipo?.Trim().ToUpperInvariant();
        return new FichaTorneo(
            t.Id, Formato.SinCancelado(t.Nombre).Nombre, Formato.TipoTexto(t.Tipo), ClaveTipo(tipo), Formato.CatDeTorneo(t.Modalidad, t.Grupos is { Count: > 0 } ? t.Grupos : grupos),
            Formato.FechasLargas(inicio, fin), Bloque(inicio, fin).Dias, Bloque(inicio, fin).Mes,
            LugarDe(t.Ciudad, t.Club?.Nombre), string.IsNullOrWhiteSpace(t.CartelUrl) ? null : t.CartelUrl,
            EstadoDe(abierta, inicio, fin, ahoraMadrid, Formato.SinCancelado(t.Nombre).Cancelado),
            plazo is null ? null : Formato.ConZona(plazo.Fin),
            (plazo ?? plazos.LastOrDefault())?.Texto,
            t.Club,
            [.. (t.Categorias ?? []).Select(Categoria)],
            [.. (t.Documentos ?? []).Where(d => !string.IsNullOrWhiteSpace(d.Url))],
            [.. (t.Jueces ?? []).Where(j => !string.IsNullOrWhiteSpace(j.Nombre))],
            Formato.Parrafos(t.InfoAdicional), Formato.Parrafos(t.InfoInscripcion), Formato.Parrafos(t.Observaciones),
            t.PagoTpv, t.Wildcard, t.Entrenadores, Completa: true)
        {
            Mapa = MapaDe(t.Club, t.Ciudad),
            Notificaciones = NotificacionesDe(t.Notificaciones),
            InscripcionWeb = t.InscripcionWeb,
            CopaParejas = t.CopaParejas,
            CircuitoMenores = Formato.EnCircuitoMenores(t.Modalidad, t.Tipo),
            Empresas = t.Empresas,
            Inclusivo = t.Inclusivo,
            Clasificatorios = ClasificatoriosDe(t.Clasificatorios),
            LigaParejas = t.Liga && t.Federacion == 0 && tipo == "PAREJAS",
            Requisitos = tipo != "PAREJAS" ? [] : RequisitoTerritorio.Lineas((t.Categorias ?? []).Select(c =>
            {
                var nombre = Categoria(c);
                return new RequisitoTerritorio(nombre.Genero is { } g ? $"{nombre.Nombre} ({g.ToLowerInvariant()})" : nombre.Nombre,
                    c.ComunidadResidencia, c.ComunidadClub, c.ProvinciaResidencia, c.ProvinciaClub);
            })),
            Plazos = plazos,
            PlazoAbierto = plazo,
        };
    }

    internal static FichaTorneo DesdeResumen(TorneoResumenDto t, DateTime ahoraMadrid)
    {
        var (inicio, fin) = Fechas_(t.FechaInicio, t.FechaFin);
        var abierta = Formato.InscripcionAbierta(t.FinInscripcion, inicio, ahoraMadrid) && !Formato.SinCancelado(t.Nombre).Cancelado;
        return new FichaTorneo(
            t.Id, Formato.SinCancelado(t.Nombre).Nombre, Formato.TipoTexto(t.Tipo), ClaveTipo(t.Tipo?.Trim().ToUpperInvariant()),
            Formato.CatDeTorneo(t.Modalidad, t.Grupos), Formato.FechasLargas(inicio, fin), Bloque(inicio, fin).Dias, Bloque(inicio, fin).Mes,
            LugarDe(t.Ciudad, t.Club), string.IsNullOrWhiteSpace(t.CartelUrl) ? null : t.CartelUrl,
            EstadoDe(abierta, inicio, fin, ahoraMadrid, Formato.SinCancelado(t.Nombre).Cancelado),
            abierta ? Formato.ConZona(t.FinInscripcion!.Value) : null,
            t.FinInscripcion is { } fi ? Formato.Plazo(fi) : null, null,
            [], [], [], [], [], [], false, false, 0, Completa: false)
        {
            CircuitoMenores = Formato.EnCircuitoMenores(t.Modalidad, t.Tipo),
            Mapa = MapaDe(null, string.Join(", ", new[] { t.Club, t.Ciudad }.Where(p => !string.IsNullOrWhiteSpace(p)))),
        };
    }

    private static (DateOnly? Inicio, DateOnly? Fin) Fechas_(DateOnly? inicio, DateOnly? fin) =>
        inicio is { } a ? (a, fin is { } b && b >= a ? b : a) : (null, null);

    private static (string? Dias, string? Mes) Bloque(DateOnly? inicio, DateOnly? fin) =>
        inicio is { } a && fin is { } b ? Formato.Bloque(a, b) : (null, null);

    private static string ClaveTipo(string? tipo) => tipo is "PAREJAS" ? "parejas" : tipo is "EQUIPOS" ? "equipos" : "otro";

    private static string EstadoDe(bool abierta, DateOnly? inicio, DateOnly? fin, DateTime ahoraMadrid, bool cancelado = false)
    {
        var hoy = DateOnly.FromDateTime(ahoraMadrid);
        return cancelado ? "cancelado"
            : abierta ? "abierta"
            : fin is { } f && f < hoy ? "finalizada"
            : inicio is { } i && i <= hoy ? "en-juego"
            : "proxima";
    }

    private static string? LugarDe(string? ciudad, string? club)
    {
        var partes = new[] { ciudad, club }.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => Formato.Texto(p)).ToList();
        return partes.Count == 0 ? null : string.Join(" · ", partes);
    }

    private static CategoriaFila Categoria(CategoriaInscripcionDto c)
    {
        var desde = c.AnioNacimientoDesde is > 0 ? c.AnioNacimientoDesde : null;
        var hasta = c.AnioNacimientoHasta is > 0 ? c.AnioNacimientoHasta : null;
        var nacidos = (desde, hasta) switch
        {
            ({ } d, { } h) when d == h => $"En {d}",
            ({ } d, { } h) => $"{d}–{h}",
            ({ } d, null) => $"Desde {d}",
            (null, { } h) => $"Hasta {h}",
            _ => null,
        };
        var rd = c.RankingDesde is > 0 ? c.RankingDesde : null;
        var rh = c.RankingHasta is > 0 ? c.RankingHasta : null;
        var ranking = (rd, rh) switch
        {
            ({ } d, { } h) => $"Puestos {d}–{h}",
            ({ } d, null) => $"Desde el puesto {d}",
            (null, { } h) => $"Hasta el puesto {h}",
            _ => null,
        };
        var nombre = Formato.Texto(c.Nombre);
        return new CategoriaFila(DatosTorneo.NombreEdad(nombre) ?? nombre, Formato.Genero(c.Genero), c.Cuota is 0 ? CategoriaFila.CuotaCero : Formato.Euros(c.Cuota), nacidos, ranking, c.ExigeLicenciaRenovada);
    }
}
