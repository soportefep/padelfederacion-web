using FEP.Web.Api;

namespace FEP.Web.Competicion;

/// <summary>Torneo en la página de campeonatos.</summary>
/// <param name="TipoClave">parejas, equipos u otro (para el filtro).</param>
/// <param name="Cat">abs, men, vet, sil, sel u otr.</param>
/// <param name="Estado">abierta (plazo de inscripción abierto), proxima, en-juego, finalizada o cancelado (lo dice el nombre).</param>
/// <param name="Cierre">Fin del plazo con su zona, si está abierto (para la cuenta atrás).</param>
/// <param name="CierreTexto">Fin del plazo en palabras, si está abierto.</param>
/// <param name="CerroEl">Si el plazo de inscripción ya ha cerrado: cuándo cerró («1 de diciembre»), para la etiqueta.</param>
/// <param name="PrimerPartido">
/// En juego por fechas y con los horarios visibles: hora del primer partido con su zona. La etiqueta «En juego» solo sale desde
/// esa hora (como la cuenta atrás de Eventos FEP en la portada); sin horarios visibles no sale.
/// </param>
/// <param name="Empezado">Si a la hora de pintar la página ya ha llegado el primer partido.</param>
/// <param name="DespuesHasta">
/// Por equipos, con la preinscripción aún abierta: <paramref name="Cierre"/> es el de la preinscripción, que es lo primero que
/// vence, y aquí va hasta cuándo se inscriben los equipos.
/// </param>
/// <param name="Externo">Página del torneo fuera de la FEP (Programa Impulso): la tarjeta lleva allí en vez de a la ficha.</param>
public sealed record TorneoTarjeta(
    int Id, string Nombre, string Tipo, string TipoClave, string Cat, string Dias, string Mes, string Fechas, string? Lugar,
    string? Cartel, string Estado, string? Cierre, string? CierreTexto, DateOnly Inicio, DateOnly Fin, string? CerroEl = null,
    string? PrimerPartido = null, bool Empezado = false, string? DespuesHasta = null, string? Externo = null)
{
    public (string Texto, string Clase) Etiqueta => Formato.Etiquetas[Cat];

    public string Enlace => Externo ?? Formato.EnlaceFicha(Id);

    /// <summary>Accesos a inscritos, cuadros, horarios o resultados de la ficha, según el momento del torneo.</summary>
    public IReadOnlyList<(string Texto, string Enlace)> Accesos => Externo is null ? Formato.AccesosFicha(Enlace, Estado) : [];

    /// <summary>
    /// La ficha: su «Inscribirme» lleva al formulario de esta web o al de la web actual, según el torneo. En los torneos por
    /// equipos, directamente a «¿Qué deseas hacer?».
    /// </summary>
    public string EnlaceInscripcion => Externo is null && TipoClave == "equipos" ? Enlace + Formato.AnclaEquipos : Enlace;
}

/// <summary>
/// Campeonatos de una temporada (la antigua <c>Campeonatos.asp</c>): primero los torneos con la inscripción abierta y luego
/// los próximos y en juego (con la inscripción ya cerrada) y, al final, los ya jugados.
/// </summary>
public sealed record CampeonatosPagina(
    int Anio, IReadOnlyList<int> Anios, IReadOnlyList<TorneoTarjeta> Abiertos,
    IReadOnlyList<TorneoTarjeta> Proximos, IReadOnlyList<TorneoTarjeta> Jugados, IReadOnlyDictionary<string, int> PorCategoria, IReadOnlyDictionary<string, int> PorTipo)
{
    public int Total => Abiertos.Count + Proximos.Count + Jugados.Count;

    internal static CampeonatosPagina Construir(
        int anio, IReadOnlyList<int> anios, IEnumerable<TorneoResumenDto> torneos, DateTime ahoraMadrid)
    {
        var hoy = DateOnly.FromDateTime(ahoraMadrid);
        var tarjetas = torneos
            .Where(t => t.FechaInicio is not null)
            .GroupBy(t => t.Id).Select(g => g.First())
            .Select(t =>
            {
                var inicio = t.FechaInicio!.Value;
                var fin = t.FechaFin is { } f && f >= inicio ? f : inicio;
                var (dias, mes) = Formato.Bloque(inicio, fin);
                var abierta = Formato.InscripcionAbierta(t.FinInscripcion, inicio, ahoraMadrid);
                var tipo = t.Tipo?.Trim().ToUpperInvariant();
                var (nombre, cancelado) = Formato.SinCancelado(t.Nombre);
                abierta &= !cancelado;
                // Como Campeonatos.asp: mientras se pueda, la fecha tope que se enseña es la de la preinscripción.
                var pre = abierta && t.FinPreinscripcion is { } p && p > ahoraMadrid && p < t.FinInscripcion ? t.FinPreinscripcion : null;
                return new TorneoTarjeta(
                    t.Id, nombre, Formato.TipoTexto(t.Tipo),
                    tipo is "PAREJAS" ? "parejas" : tipo is "EQUIPOS" ? "equipos" : "otro",
                    Formato.CatDeTorneo(t.Modalidad, t.Grupos), dias, mes,
                    Portada.CompeticionPortada.Fechas(inicio, fin),
                    Lugar(t.Ciudad, t.Club),
                    string.IsNullOrWhiteSpace(t.CartelUrl) ? null : t.CartelUrl,
                    cancelado ? "cancelado" : abierta ? "abierta" : fin < hoy ? "finalizada" : inicio <= hoy ? "en-juego" : "proxima",
                    abierta ? Formato.ConZona(pre ?? t.FinInscripcion!.Value) : null,
                    abierta ? Formato.Plazo(pre ?? t.FinInscripcion!.Value) : null,
                    inicio, fin,
                    !abierta && !cancelado && fin >= hoy && t.FinInscripcion is { } cerro ? cerro.ToString("d 'de' MMMM", Formato.Es) : null,
                    DespuesHasta: pre is null ? null : Formato.Plazo(t.FinInscripcion!.Value),
                    Externo: string.IsNullOrWhiteSpace(t.Enlace) ? null : t.Enlace);
            })
            .ToList();

        return new(
            anio, anios.Count > 0 ? anios : [anio],
            [.. tarjetas.Where(t => t.Estado == "abierta").OrderBy(t => t.Cierre, StringComparer.Ordinal).ThenBy(t => t.Inicio)],
            [.. tarjetas.Where(t => t.Estado is "en-juego" or "proxima" || (t.Estado == "cancelado" && t.Fin >= hoy)).OrderBy(t => t.Inicio).ThenBy(t => t.Id)],
            [.. tarjetas.Where(t => t.Estado == "finalizada" || (t.Estado == "cancelado" && t.Fin < hoy)).OrderByDescending(t => t.Fin).ThenBy(t => t.Id)],
            Formato.OrdenCategorias.ToDictionary(c => c, c => tarjetas.Count(t => t.Cat == c)),
            new[] { "parejas", "equipos" }.ToDictionary(c => c, c => tarjetas.Count(t => t.TipoClave == c)));
    }

    private static string? Lugar(string? ciudad, string? club)
    {
        var partes = new[] { ciudad, club }.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => Formato.Texto(p)).ToList();
        return partes.Count == 0 ? null : string.Join(" · ", partes);
    }
}
