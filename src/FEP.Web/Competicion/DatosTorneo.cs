using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using FEP.Web.Api;

namespace FEP.Web.Competicion;

/// <summary>Categoría del torneo para el filtro (una por categoría y género).</summary>
/// <param name="Clave">«absoluta-m», «alevin-f»… (para <c>data-cat</c> y <c>?cat=</c>).</param>
public sealed record CategoriaTorneo(string Clave, string Nombre, int Parejas);

/// <summary>Jugador inscrito, listo para pintar.</summary>
/// <param name="Valor">Puntos como número (para ordenar y para el Excel).</param>
/// <param name="Licencia">Número de licencia (equipos).</param>
/// <param name="Categoria">Categoría por edad con la que se inscribió (equipos: ABSOLUTO, JUNIOR, CAT35…).</param>
/// <param name="IdInscripcion">Número del jugador inscrito (equipos: <c>IdTJ</c>), para firmar las autorizaciones y el certificado.</param>
/// <param name="Firmado">Si ya ha firmado las autorizaciones (equipos).</param>
public sealed record JugadorFila(
    string Nombre, string? Federacion, int? Ranking, string? Puntos = null, decimal? Valor = null, int? Licencia = null, string? Categoria = null,
    int? IdInscripcion = null, bool Firmado = false);

/// <summary>Pareja inscrita.</summary>
/// <param name="Valor">Puntos como número (para ordenar y para el Excel).</param>
/// <param name="Id">Número de la inscripción (<c>IdInsc</c>), para el certificado y la firma de las cláusulas.</param>
/// <param name="Orden">Puesto en la lista de la API: de más a menos puntos y, a igualdad, antes la última inscrita.</param>
/// <param name="Inscripcion">Puesto por fecha de inscripción, la última inscrita primero (como Camp_Parejas_Inscritos.asp).</param>
/// <param name="Fecha">Cuándo se inscribió (hora de Madrid).</param>
public sealed record ParejaFila(
    int Orden, IReadOnlyList<JugadorFila> Jugadores, string? Puntos, decimal? Valor = null, int? Id = null, int Inscripcion = 0, DateTime? Fecha = null);

/// <summary>Inscritos de una categoría.</summary>
public sealed record InscritosCategoria(string Clave, string Nombre, IReadOnlyList<ParejaFila> Parejas);

/// <summary>Equipo inscrito, listo para pintar.</summary>
/// <param name="Comunidad">La que representa (copas) o la de su club.</param>
/// <param name="Valor">Puntos como número (para ordenar y para el Excel).</param>
/// <param name="Capitan">Nombre del capitán/a (solo sale en el Excel, como en la web actual).</param>
/// <param name="Coaches">Coach del equipo, en su orden (Coach, Coach2…), como Camp_Equipos_Integrantes.asp.</param>
/// <param name="CapitanFirmado">El capitán/a ha firmado sus autorizaciones.</param>
public sealed record EquipoFila(
    int Orden, string Nombre, string? Club, string? Comunidad, string? Puntos, IReadOnlyList<JugadorFila> Jugadores, decimal? Valor = null,
    string? Capitan = null, int? Id = null, IReadOnlyList<CoachEquipo>? Coaches = null, DateOnly? FechaInscripcion = null,
    bool CapitanFirmado = false);

/// <summary>
/// Coach de un equipo. Para ejercer tiene que tener la licencia de técnico del año y estar en el Registro Nacional de
/// Técnicos (el aviso de Camp_Equipos_Integrantes.asp).
/// </summary>
/// <param name="Hueco">Cuál de los coach del equipo es (1 a 5), para su firma y su certificado.</param>
public sealed record CoachEquipo(string Nombre, bool LicenciaAlDia, bool RegistroTecnicos, bool Firmado, int? Hueco = null)
{
    public bool PuedeEjercer => LicenciaAlDia && RegistroTecnicos;
}

/// <summary>Equipos inscritos de un género y una categoría.</summary>
/// <param name="MaxJugadores">Máximo de jugadores por equipo, el de la inscripción (<c>NumJugMax</c>); <c>null</c> si no se sabe.</param>
public sealed record EquiposCategoria(string Clave, string Nombre, IReadOnlyList<EquipoFila> Equipos, int? MaxJugadores = null);

/// <summary>
/// Pareja (o equipo) en un cuadro. Si la plaza está libre (un exento o la que viene de la previa), <see cref="Hueco"/>
/// dice qué es («Exento», «Previa A») y no hay nombres.
/// </summary>
public sealed record ParejaPartido(IReadOnlyList<string> Jugadores, int? CabezaDeSerie, string? Hueco = null)
{
    public bool Real => Hueco is null;

    /// <summary>Equipo (un solo nombre) en vez de pareja.</summary>
    public bool EsEquipo => Real && Jugadores.Count == 1;

    /// <summary>«Ana Prueba / Bea Prueba», el equipo o el hueco.</summary>
    public string Nombres => Real ? string.Join(" / ", Jugadores) : Hueco!;

    /// <summary>Número de la pareja o del equipo inscrito.</summary>
    public int? Id { get; init; }

    /// <summary>Clave para buscar y para seguir su recorrido por el cuadro (<c>data-k</c>).</summary>
    public string Clave => Real ? DatosTorneo.SinTildes(Nombres) : "";

    private static readonly Regex Previa = new(@"^PREVIA\b\s*(.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static ParejaPartido? De(ParejaCuadroDto? p)
    {
        var nombres = (p?.Jugadores ?? []).Where(n => !string.IsNullOrWhiteSpace(n)).Select(Formato.Texto).ToList();
        if (p is null || nombres.Count == 0)
        {
            return null;
        }
        if (nombres.Count == 1 && p.IdPareja is null)
        {
            if (string.Equals(nombres[0], "BYE", StringComparison.OrdinalIgnoreCase))
            {
                return new([], null, "Exento");
            }
            if (Previa.Match(nombres[0]) is { Success: true } m)
            {
                return new([], null, ("Previa " + m.Groups[1].Value.Trim().ToUpperInvariant()).Trim());
            }
        }
        return new([.. nombres.Select(Formato.Nombre)], p.CabezaDeSerie is > 0 ? p.CabezaDeSerie : null) { Id = p.IdPareja is > 0 ? p.IdPareja : null };
    }
}

/// <summary>Juegos de un set para una pareja; <see cref="Gana"/> si ganó ese set.</summary>
public sealed record Juego(int Valor, bool Gana);

/// <summary>Partido listo para pintar (en el cuadro, en los horarios y en los resultados).</summary>
/// <param name="Ganador">1, 2 o <c>null</c>.</param>
/// <param name="Hora">«10:30»; <c>null</c> si está por publicar.</param>
/// <param name="Dia">Clave del día (AAAA-MM-DD), para agrupar los horarios.</param>
public sealed record PartidoFila(
    string Clave, string Cuadro, string Ronda, int Avance, ParejaPartido? Pareja1, ParejaPartido? Pareja2, int? Ganador,
    string? Resultado, DateTimeOffset? Horario, string? Hora, string? Dia, string? Pista, string? StreamingUrl, string? Incidencia)
{
    public bool Jugado => Ganador is 1 or 2 || !string.IsNullOrWhiteSpace(Resultado);

    /// <summary>Por jugar y con las dos parejas ya conocidas.</summary>
    public bool Pendiente => !Jugado && Pareja1 is { Real: true } && Pareja2 is { Real: true };

    /// <summary>Cruce por equipos con los dos equipos puestos y sin ningún resultado, ni en directo: se dice que aún no hay resultados.</summary>
    public bool SinResultados => DeEquipos && Pendiente && !Marcador
        && (Eliminatoria is null || Eliminatoria.All(p => p.Ganador is null && p.Juegos1.Count == 0));

    /// <summary>Una de las plazas es un exento: pasa la otra sin jugar.</summary>
    public bool Exento => Pareja1?.Hueco == "Exento" || Pareja2?.Hueco == "Exento";

    /// <summary>Lugar y pista juntos («Club X · Pista 3»).</summary>
    public string? Donde { get; init; }

    /// <summary>Se retransmite (la gestión solo guarda eso; la dirección, si la hay, va en <see cref="StreamingUrl"/>).</summary>
    public bool Streaming { get; init; }

    /// <summary>Identificador del partido en la gestión (para enlazar su marcador on-line).</summary>
    public int? IdPartido { get; init; }

    /// <summary>Vídeo de YouTube (id) de su retransmisión, del arbitraje activo de la gestión.</summary>
    public string? VideoId { get; init; }

    /// <summary>Enlace a su retransmisión en YouTube.</summary>
    public string? VideoUrl => VideoId is { } v ? $"https://www.youtube.com/watch?v={v}" : null;

    /// <summary>Tiene marcador on-line activo (se sigue en la sección «Directo» de la ficha).</summary>
    public bool Marcador { get; init; }

    /// <summary>Posición del partido en su ronda (desde 1).</summary>
    public int Posicion { get; init; }

    /// <summary>Juegos de cada set de la pareja 1 y de la 2 (si el resultado se entiende).</summary>
    public IReadOnlyList<Juego>? Juegos1 { get; init; }

    /// <inheritdoc cref="Juegos1"/>
    public IReadOnlyList<Juego>? Juegos2 { get; init; }

    /// <summary>Lo que acompaña al resultado aparte de los sets («W.O.», «Retirada»…).</summary>
    public string? Nota { get; init; }

    /// <summary>Partido de equipos (eliminatoria «3/0»: el marcador es arriba/abajo).</summary>
    public bool DeEquipos { get; init; }

    /// <summary>Por equipos: este partido para FEP.Api y el cuadro al que se vuelve, para poner su alineación.</summary>
    internal (string Partido, string Cuadro)? Alineacion { get; init; }

    /// <summary>Equipos que no ponen alineación aquí: les falta jugar una ronda anterior o ya han pasado sin jugar este partido.</summary>
    internal IReadOnlySet<int>? SinAlineacion { get; init; }

    /// <summary>
    /// Donde el capitán/a de ese equipo pone la alineación de este partido. Se entra pulsando el equipo en el cuadro, como en
    /// la web anterior; <c>null</c> si no es de equipos, ya se ha jugado o el equipo aún no ha jugado la ronda anterior.
    /// </summary>
    public string? EnlaceAlineacion(ParejaPartido equipo) => DeEquipos && !Jugado && !Exento && Alineacion is { } a && equipo is { EsEquipo: true, Id: { } id }
        && SinAlineacion?.Contains(id) != true
        ? string.Create(CultureInfo.InvariantCulture, $"alineaciones?equipo={id}&partido={Uri.EscapeDataString(a.Partido)}&cuadro={Uri.EscapeDataString(a.Cuadro)}")
        : null;

    /// <summary>Por equipos: los partidos de la eliminatoria (antes EquiposEnfrentamientos.asp); <c>null</c> si no hay.</summary>
    public IReadOnlyList<PartidoEliminatoria>? Eliminatoria { get; init; }

    /// <summary>Id del panel con los partidos de la eliminatoria (único por vista: el cuadro y los resultados lo pintan dos veces).</summary>
    public string IdEliminatoria(string vista) =>
        $"elim-{vista}-{Clave}-{Regex.Replace(Cuadro.ToLowerInvariant(), "[^a-z0-9]+", "")}-{Avance.ToString(CultureInfo.InvariantCulture)}-{Posicion.ToString(CultureInfo.InvariantCulture)}";
}

/// <summary>Partido de una eliminatoria por equipos: la pareja de cada equipo y sus sets (de arriba/abajo).</summary>
/// <param name="Ganador">1 (el equipo de arriba), 2 o <c>null</c>.</param>
/// <param name="Incidencia">Observación sin equipo: solo si la API no dice de cuál es.</param>
/// <param name="Incidencia1">Observación del equipo de arriba («WO», «Ren»…).</param>
/// <param name="Incidencia2">La del equipo de abajo.</param>
public sealed record PartidoEliminatoria(
    int Numero, IReadOnlyList<string> Pareja1, IReadOnlyList<string> Pareja2, int? Ganador, IReadOnlyList<Juego> Juegos1,
    IReadOnlyList<Juego> Juegos2, string? Incidencia, string? Incidencia1 = null, string? Incidencia2 = null)
{
    internal static IReadOnlyList<PartidoEliminatoria>? De(IReadOnlyList<PartidoEliminatoriaDto>? partidos)
    {
        if (partidos is not { Count: > 0 })
        {
            return null;
        }
        return [.. partidos.OrderBy(p => p.Numero).Select(p =>
        {
            static IReadOnlyList<string> Nombres(IReadOnlyList<string>? j) =>
                [.. (j ?? []).Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => Formato.Nombre(Formato.Texto(n)))];
            var sets = Regex.Matches(p.Resultado ?? "", @"(\d+)\s*/\s*(\d+)")
                .Select(m => (A: int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), B: int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)))
                .ToList();
            static string? Obs(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : Formato.Texto(texto);
            var (obs1, obs2) = (Obs(p.Incidencia1), Obs(p.Incidencia2));
            return new PartidoEliminatoria(
                p.Numero, Nombres(p.Jugadores1), Nombres(p.Jugadores2), p.Ganador is 1 or 2 ? p.Ganador : null,
                [.. sets.Select(s => new Juego(s.A, s.A > s.B))], [.. sets.Select(s => new Juego(s.B, s.B > s.A))],
                obs1 is null && obs2 is null ? Obs(p.Incidencia) : null, obs1, obs2);
        })];
    }
}

/// <summary>Una ronda del cuadro, con lo jugado para la barra de progreso.</summary>
public sealed record RondaCuadro(string Nombre, IReadOnlyList<PartidoFila> Partidos)
{
    public int Avance { get; init; }

    /// <summary>En una liguilla a dos vueltas, 1 (ida) o 2 (vuelta); <c>null</c> si es a una.</summary>
    public int? Vuelta { get; init; }

    /// <summary>Partidos que se juegan (sin los exentos).</summary>
    public int Jugables => Partidos.Count(p => !p.Exento);

    public int Jugados => Partidos.Count(p => !p.Exento && p.Jugado);

    public int Progreso => Jugables == 0 ? 0 : (int)Math.Round(100.0 * Jugados / Jugables);

    /// <summary>Nombre corto para las pestañas («1/16»).</summary>
    public string Corto => Nombre switch
    {
        "Dieciseisavos" => "1/16",
        "Treintaidosavos" or "Treintaidosavos de final" => "1/32",
        "Sesentaicuatroavos" => "1/64",
        _ => Nombre,
    };
}

/// <summary>Un cuadro (categoría, género, nivel y fase).</summary>
/// <param name="Id">Clave estable para <c>?cuadro=</c> («benjamin-m-1-final»).</param>
/// <param name="Clave">Categoría para el filtro común (<c>data-cat</c>).</param>
public sealed record CuadroTorneo(
    string Id, string Clave, string Titulo, IReadOnlyList<string> Observaciones, IReadOnlyList<RondaCuadro> Rondas, ParejaPartido? Campeon, ParejaPartido? Finalista)
{
    public string Genero { get; init; } = "";

    public string GeneroClave { get; init; } = "";

    public string Categoria { get; init; } = "";

    public string CategoriaClave { get; init; } = "";

    /// <summary>Texto del chip del cuadro («1.ª categoría · Cuadro final», «Consolación»).</summary>
    public string Tipo { get; init; } = "";

    /// <summary>Liguilla, grupo o descenso a tres: se pinta por jornadas y con clasificación, no como eliminatoria.</summary>
    public bool EsGrupo { get; init; }

    /// <summary>Descenso a tres equipos: partidos sueltos, sin final ni campeón.</summary>
    public bool Triangulo { get; init; }

    /// <summary>Descenso (de los equipos que sean): quien lo gana no es campeón, así que no va al cuadro de honor.</summary>
    public bool Descenso { get; init; }

    /// <summary>Puesto que se lleva quien gana un cuadro por puestos (3 en el «3y4»); <c>null</c> en los demás, donde es el campeón.</summary>
    public int? Puesto { get; init; }

    /// <summary>Lo que consigue quien gana el cuadro: «Campeón», «Campeones», «3.º puesto» o «Ganador» (descensos).</summary>
    public string Premio => Descenso ? "Ganador" : Puesto is { } p ? NombrePuesto(p) : DeEquipos ? "Campeón" : "Campeones";

    /// <summary>El cuadro en el cuadro de honor: en los de puestos, el puesto en lugar de los que están en juego.</summary>
    public string TituloHonor { get; init; } = Titulo;

    internal static string NombrePuesto(int puesto) => string.Create(CultureInfo.InvariantCulture, $"{puesto}.º puesto");

    public bool DeEquipos { get; init; }

    /// <summary>Resultado de la final (para «Final ante … · 6/3-6/4»).</summary>
    public string? ResultadoFinal { get; init; }

    /// <summary>Si la última ronda es la final; si no (una previa), la última columna son los clasificados.</summary>
    public bool ConFinal => Pasan is null && !Triangulo && Rondas.Count > 0 && Rondas[^1].Avance == 1;

    /// <summary>
    /// Previas: las plazas de los que pasan al cuadro siguiente (<c>null</c> las que están por decidir). La gestión las guarda
    /// como una ronda más, después de la última que se juega. <c>null</c> en los demás cuadros.
    /// </summary>
    public IReadOnlyList<ParejaPartido?>? Pasan { get; init; }

    /// <summary>Los que pasan al cuadro siguiente en una previa: sus plazas o, si no están, los ganadores de la última ronda.</summary>
    public IReadOnlyList<ParejaPartido?> Clasificados => Pasan ??
        (ConFinal || Triangulo || Rondas.Count == 0 ? [] : [.. Rondas[^1].Partidos.Select(p => p.Ganador == 1 ? p.Pareja1 : p.Ganador == 2 ? p.Pareja2 : null)]);

    /// <summary>Cabezas de serie del cuadro, por número.</summary>
    public IReadOnlyList<ParejaPartido> CabezasDeSerie =>
        [.. Rondas.SelectMany(r => r.Partidos).SelectMany(p => new[] { p.Pareja1, p.Pareja2 })
            .Where(p => p is { Real: true, CabezaDeSerie: not null }).Select(p => p!)
            .DistinctBy(p => p.Clave).OrderBy(p => p.CabezaDeSerie)];

    public int Parejas =>
        Rondas.SelectMany(r => r.Partidos).SelectMany(p => new[] { p.Pareja1, p.Pareja2 }).Where(p => p is { Real: true }).Select(p => p!.Clave).Distinct().Count();

    /// <summary>
    /// Clasificación de una liguilla o grupo (vacía en las eliminatorias), calculada con los partidos jugados porque la API
    /// no la da: por partidos ganados y, a igualdad, por diferencia de sets y de juegos. En equipos, los «sets» son los
    /// partidos ganados y perdidos dentro de cada eliminatoria («2/1»), también en las ganadas por W.O.
    /// Sus empates, como en la web actual: entre dos, quien ganó al otro; entre más, diferencia de partidos, sets y juegos.
    /// </summary>
    public IReadOnlyList<FilaClasificacion> Clasificacion
    {
        get
        {
            if (!EsGrupo)
            {
                return [];
            }
            var filas = new Dictionary<string, FilaClasificacion>(StringComparer.Ordinal);
            FilaClasificacion Fila(ParejaPartido p) => filas.TryGetValue(p.Clave, out var f) ? f : filas[p.Clave] = new FilaClasificacion(p);
            foreach (var p in Rondas.SelectMany(r => r.Partidos))
            {
                if (p.Pareja1 is not { Real: true } a || p.Pareja2 is not { Real: true } b)
                {
                    continue;
                }
                if (DeEquipos && (PorSaber(a) || PorSaber(b)))
                {
                    continue;
                }
                var (fa, fb) = (Fila(a), Fila(b));
                var ganador = p.Ganador ?? PorMarcador(p);
                if (DeEquipos && p.Eliminatoria is { } jugados && (ganador is not null || p.Resultado is not null))
                {
                    // Sets y juegos de dentro, para los empates; en un doble W.O. no gana nadie pero la gestión también los cuenta.
                    foreach (var (x, y) in jugados.SelectMany(j => j.Juegos1.Zip(j.Juegos2)))
                    {
                        (fa.DiferenciaParciales, fb.DiferenciaParciales) = (fa.DiferenciaParciales + Math.Sign(x.Valor - y.Valor), fb.DiferenciaParciales + Math.Sign(y.Valor - x.Valor));
                        (fa.DiferenciaJuegos, fb.DiferenciaJuegos) = (fa.DiferenciaJuegos + x.Valor - y.Valor, fb.DiferenciaJuegos + y.Valor - x.Valor);
                    }
                }
                if (ganador is not (1 or 2))
                {
                    continue;
                }
                fa.Jugados++;
                fb.Jugados++;
                (ganador == 1 ? fa : fb).Ganados++;
                (ganador == 1 ? fb : fa).Perdidos++;
                (ganador == 1 ? fa : fb).HaGanadoA.Add((ganador == 1 ? b : a).Clave);
                if (p.Juegos1 is { } j1 && p.Juegos2 is { } j2)
                {
                    for (var i = 0; i < Math.Min(j1.Count, j2.Count); i++)
                    {
                        fa.JuegosAFavor += j1[i].Valor;
                        fa.JuegosEnContra += j2[i].Valor;
                        fb.JuegosAFavor += j2[i].Valor;
                        fb.JuegosEnContra += j1[i].Valor;
                        if (DeEquipos)
                        {
                            // eliminatoria «2/1»: el «set» es el marcador de partidos
                            (fa.SetsAFavor, fa.SetsEnContra) = (fa.SetsAFavor + j1[i].Valor, fa.SetsEnContra + j2[i].Valor);
                            (fb.SetsAFavor, fb.SetsEnContra) = (fb.SetsAFavor + j2[i].Valor, fb.SetsEnContra + j1[i].Valor);
                        }
                        else if (j1[i].Gana)
                        {
                            fa.SetsAFavor++;
                            fb.SetsEnContra++;
                        }
                        else if (j2[i].Gana)
                        {
                            fb.SetsAFavor++;
                            fa.SetsEnContra++;
                        }
                    }
                }
                else if (DeEquipos && p.Eliminatoria is { } partidos)
                {
                    // Ganada por W.O.: no trae marcador («5/0»), pero sí sus partidos, que también cuentan.
                    var (pa, pb) = (partidos.Count(x => x.Ganador == 1), partidos.Count(x => x.Ganador == 2));
                    (fa.SetsAFavor, fa.SetsEnContra) = (fa.SetsAFavor + pa, fa.SetsEnContra + pb);
                    (fb.SetsAFavor, fb.SetsEnContra) = (fb.SetsAFavor + pb, fb.SetsEnContra + pa);
                }
            }
            var empatados = filas.Values.GroupBy(f => f.Ganados).ToDictionary(g => g.Key, g => g.ToList());
            // Equipos, empate a dos: primero quien ganó el enfrentamiento entre los dos.
            bool GanoAlEmpatado(FilaClasificacion f) =>
                DeEquipos && empatados[f.Ganados] is { Count: 2 } dos && f.HaGanadoA.Contains(dos.First(o => o != f).Pareja.Clave);
            var orden = filas.Values
                .OrderByDescending(f => f.Ganados).ThenByDescending(GanoAlEmpatado).ThenBy(f => f.Perdidos)
                .ThenByDescending(f => f.SetsAFavor - f.SetsEnContra).ThenByDescending(f => f.DiferenciaParciales)
                .ThenByDescending(f => DeEquipos ? f.DiferenciaJuegos : f.JuegosAFavor - f.JuegosEnContra)
                .ThenBy(f => f.Pareja.Nombres, StringComparer.Create(Formato.Es, ignoreCase: true))
                .ToList();
            for (var i = 0; i < orden.Count; i++)
            {
                orden[i].Posicion = i + 1;
            }
            return orden;
        }
    }

    /// <summary>En equipos, quién gana según el marcador («5/0») cuando la gestión no ha marcado el ganador.</summary>
    private int? PorMarcador(PartidoFila p) =>
        !DeEquipos || p.Juegos1 is not [var a] || p.Juegos2 is not [var b] || a.Valor == b.Valor ? null : a.Valor > b.Valor ? 1 : 2;

    /// <summary>No es un equipo, sino un aviso en su casilla («Equipo que solo haya jugado una eliminatoria (si es necesario)»).</summary>
    private static bool PorSaber(ParejaPartido p) => p.Nombres.Contains("necesario", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Fila de la clasificación de una liguilla o grupo.</summary>
public sealed class FilaClasificacion(ParejaPartido pareja)
{
    public ParejaPartido Pareja { get; } = pareja;

    public int Posicion { get; internal set; }

    public int Jugados { get; internal set; }

    public int Ganados { get; internal set; }

    public int Perdidos { get; internal set; }

    public int SetsAFavor { get; internal set; }

    public int SetsEnContra { get; internal set; }

    public int JuegosAFavor { get; internal set; }

    public int JuegosEnContra { get; internal set; }

    /// <summary>Equipos: sets ganados menos perdidos dentro de los partidos de sus eliminatorias.</summary>
    internal int DiferenciaParciales { get; set; }

    /// <summary>Equipos: juegos ganados menos perdidos dentro de los partidos de sus eliminatorias.</summary>
    internal int DiferenciaJuegos { get; set; }

    /// <summary>Claves de los rivales a los que ha ganado.</summary>
    internal HashSet<string> HaGanadoA { get; } = new(StringComparer.Ordinal);
}

/// <summary>Partidos de un día.</summary>
public sealed record DiaHorario(string Clave, string Nombre, IReadOnlyList<PartidoFila> Partidos);

/// <summary>
/// Inscritos, cuadros, horarios y resultados de un torneo (lo que antes estaba en <c>Camp_Parejas</c>/<c>Camp_Silla</c>),
/// con la categoría de cada cosa para filtrarlo todo a la vez. Los horarios y los resultados salen de los partidos de los
/// cuadros.
/// </summary>
/// <param name="Inscritos">Por categoría; <c>null</c> si la API no los da (aún no publicados o API sin el endpoint).</param>
/// <param name="Cuadros"><c>null</c> si la API no los da.</param>
public sealed partial record DatosTorneo(
    IReadOnlyList<CategoriaTorneo> Categorias, IReadOnlyList<InscritosCategoria>? Inscritos, IReadOnlyList<CuadroTorneo>? Cuadros,
    IReadOnlyList<DiaHorario> Horarios, IReadOnlyList<CuadroTorneo> ConCampeon, IReadOnlyList<PartidoFila> Resultados)
{
    /// <summary>Equipos inscritos (torneos por equipos), por género y categoría; <c>null</c> si no se han pedido o la API no los da.</summary>
    public IReadOnlyList<EquiposCategoria>? Equipos { get; init; }

    /// <summary>
    /// Coach que las parejas han pedido acreditar (antes Camp_Parejas_Inscritos.asp?tipo=C), por nombre. Vacío si no hay o la
    /// API no los da.
    /// </summary>
    public IReadOnlyList<CoachFila> Coaches { get; init; } = [];

    public int TotalParejas => Inscritos?.Sum(c => c.Parejas.Count) ?? 0;

    public int TotalEquipos => Equipos?.Sum(c => c.Equipos.Count) ?? 0;

    /// <summary>Hay listado de inscritos (de parejas o de equipos), aunque esté vacío.</summary>
    public bool TieneInscritos => Inscritos is not null || Equipos is not null;

    /// <summary>Parejas o equipos inscritos.</summary>
    public int TotalInscritos => TotalParejas + TotalEquipos;

    public bool HayAlgo => Inscritos is { Count: > 0 } || Equipos is { Count: > 0 } || Cuadros is { Count: > 0 };

    /// <summary>
    /// Por equipos: quedan partidos por jugar, así que aún se ponen alineaciones. Se mira por partidos y no por campeones: los
    /// grupos, las liguillas y los descensos no tienen campeón aunque hayan terminado.
    /// </summary>
    public bool PorAlinear => Cuadros?.Any(c => c.Rondas.Any(r => r.Partidos.Any(p => !p.Jugado && !p.Exento))) == true;

    /// <summary>El cuadro pedido (<c>?cuadro=</c>) o el primero.</summary>
    public CuadroTorneo? Elegido(string? id) =>
        Cuadros is not { Count: > 0 } c ? null : c.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase)) ?? c[0];

    /// <param name="conMarcador">Partidos (<c>idPartido</c>) con marcador on-line activo.</param>
    /// <param name="videos">Vídeo de YouTube (id) de la retransmisión de cada partido (<c>idPartido</c>).</param>
    /// <param name="retransmitidos">Partidos (<c>idPartido</c>) con marcador en el arbitraje activo: todos se retransmiten.</param>
    internal static DatosTorneo Construir(
        InscritosTorneoDto? inscritos, IReadOnlyList<CuadroDto>? cuadros, EquiposInscritosDto? equipos = null, IReadOnlySet<int>? conMarcador = null,
        IReadOnlyDictionary<int, string>? videos = null, IReadOnlySet<int>? retransmitidos = null)
    {
        var nombres = new Dictionary<string, string>(StringComparer.Ordinal);
        var orden = new List<string>();
        void Anotar(string clave, string nombre)
        {
            if (!nombres.ContainsKey(clave))
            {
                nombres[clave] = nombre;
                orden.Add(clave);
            }
        }

        List<InscritosCategoria>? listaInscritos = null;
        if (inscritos is not null)
        {
            listaInscritos = [];
            foreach (var c in inscritos.Categorias ?? [])
            {
                var clave = Clave(c.Categoria, c.Genero);
                var nombre = !string.IsNullOrWhiteSpace(c.Nombre) ? Formato.Texto(c.Nombre) : NombreCategoria(c.Categoria, c.Genero);
                Anotar(clave, nombre);
                // Puesto de cada pareja por fecha de inscripción, la última primero; las que no tienen fecha, detrás y en el orden de la API.
                var porFecha = (c.Parejas ?? []).Select((p, i) => (p, i))
                    .OrderByDescending(x => x.p.FechaInscripcion ?? DateTime.MinValue).ThenByDescending(x => x.p.FechaInscripcion is null ? 0 : x.p.IdPareja ?? 0)
                    .Select((x, puesto) => (x.i, puesto)).ToDictionary(x => x.i, x => x.puesto + 1);
                var parejas = (c.Parejas ?? [])
                    .Select((p, i) => new ParejaFila(
                        i + 1,
                        [.. (p.Jugadores ?? []).Where(j => !string.IsNullOrWhiteSpace(j.Nombre))
                            .Select(j => new JugadorFila(Formato.Nombre(j.Nombre), string.IsNullOrWhiteSpace(j.Federacion) ? null : Formato.Nombre(j.Federacion), j.Ranking is > 0 ? j.Ranking : null,
                                Valor: j.Puntos, Firmado: j.Firmado == true))],
                        p.Puntos is { } pt and > 0 ? pt.ToString("#,0.##", Formato.Es) : null, p.Puntos, p.IdPareja is > 0 ? p.IdPareja : null,
                        porFecha[i], p.FechaInscripcion))
                    .Where(p => p.Jugadores.Count > 0)
                    .ToList();
                listaInscritos.Add(new InscritosCategoria(clave, nombre, parejas));
            }
        }

        List<EquiposCategoria>? listaEquipos = null;
        if (equipos is not null)
        {
            listaEquipos = [];
            foreach (var g in equipos.Grupos ?? [])
            {
                var clave = Clave(g.Categoria ?? "equipos", g.Genero);
                var nombre = !string.IsNullOrWhiteSpace(g.Nombre) ? Formato.Texto(g.Nombre) : NombreCategoria(g.Categoria, g.Genero);
                Anotar(clave, nombre);
                var filas = (g.Equipos ?? [])
                    .Where(e => !string.IsNullOrWhiteSpace(e.Nombre))
                    .Select((e, i) => new EquipoFila(
                        i + 1, Formato.Texto(e.Nombre),
                        string.IsNullOrWhiteSpace(e.Club) ? null : Formato.Texto(e.Club),
                        string.IsNullOrWhiteSpace(e.Comunidad) ? null : Formato.Texto(e.Comunidad),
                        e.Puntos is { } pt and > 0 ? pt.ToString("#,0.##", Formato.Es) : null,
                        [.. (e.Jugadores ?? []).Where(j => !string.IsNullOrWhiteSpace(j.Nombre))
                            // la federación del jugador no se repite si ya es la del equipo (selecciones: «Federación Gallega…»)
                            .Select(j => new JugadorFila(Formato.Nombre(j.Nombre),
                                string.IsNullOrWhiteSpace(j.Federacion) || SinTildes(e.Nombre!).Contains(SinTildes(j.Federacion.Trim()), StringComparison.Ordinal)
                                    ? null : Formato.Nombre(j.Federacion), null,
                                j.Puntos is { } pj and > 0 ? pj.ToString("#,0.##", Formato.Es) : null, j.Puntos, j.Licencia is > 0 ? j.Licencia : null,
                                string.IsNullOrWhiteSpace(j.Categoria) ? null : Formato.Texto(j.Categoria),
                                j.IdInscripcion is > 0 ? j.IdInscripcion : null, j.Firmado == true))],
                        e.Puntos, string.IsNullOrWhiteSpace(e.Capitan) ? null : Formato.Texto(e.Capitan), e.Id > 0 ? e.Id : null,
                        [.. (e.Coaches ?? []).Where(c => !string.IsNullOrWhiteSpace(c.Nombre))
                            .Select(c => new CoachEquipo(Formato.Nombre(Formato.Texto(c.Nombre)), c.LicenciaAlDia, c.RegistroTecnicos, c.Firmado,
                                c.Hueco is >= 1 and <= 5 ? c.Hueco : null))],
                        e.FechaInscripcion is { } fi ? DateOnly.FromDateTime(fi) : null, e.CapitanFirmado == true))
                    .ToList();
                listaEquipos.Add(new EquiposCategoria(clave, nombre, filas, g.MaxJugadores is > 0 ? g.MaxJugadores : null));
            }
        }

        List<CuadroTorneo>? listaCuadros = null;
        var partidos = new List<PartidoFila>();
        if (cuadros is not null)
        {
            listaCuadros = [];
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var c in cuadros)
            {
                var clave = Clave(c.Categoria, c.Genero);
                Anotar(clave, NombreCategoria(c.Categoria, c.Genero));
                var titulo = string.IsNullOrWhiteSpace(c.Titulo) ? nombres[clave] : TituloCuadro(c.Titulo);
                var fase = Formato.Texto(c.Fase);
                var puesto = PuestoEnJuego(fase, titulo);
                var prefijo = titulo.LastIndexOf(" · ", StringComparison.Ordinal) is > 0 and var corte ? titulo[..(corte + 3)] : "";
                if (EsTercerPuesto(fase))
                {
                    prefijo += c.Nivel is > 0 and < 20 ? $"{c.Nivel}.ª categoría · " : "";   // el título de la API («3y4») no dice de cuál
                    titulo = prefijo + "3.º y 4.º puesto";
                }
                if (ParteCuadro(fase) is { } parte) { titulo += " " + parte; }   // «FinalA» y «FinalB» llegan con el mismo título
                var grupo = fase.StartsWith("LIG", StringComparison.OrdinalIgnoreCase) || fase.StartsWith("GRU", StringComparison.OrdinalIgnoreCase);
                var id = Clave($"{c.Categoria} {c.Genero} {c.Nivel} {fase}", null);
                for (var n = 2; !ids.Add(id); n++)
                {
                    id = $"{Clave($"{c.Categoria} {c.Genero} {c.Nivel} {fase}", null)}-{n}";
                }
                // La API da las rondas en el orden del cuadro (de la primera a la final; en grupos, por jornada).
                var rondas = (c.Rondas ?? [])
                    .Select(r =>
                    {
                        var nombreRonda = puesto is { } enJuego && r.Avance == 1 ? CuadroTorneo.NombrePuesto(enJuego) : string.IsNullOrWhiteSpace(r.Nombre) ? $"Ronda {r.Avance}" : grupo ? NombrePartidoGrupo(Formato.Texto(r.Nombre)) : Formato.Texto(r.Nombre);
                        var ps = (r.Partidos ?? []).OrderBy(p => p.Posicion)
                            .Select(p => Partido(clave, titulo, nombreRonda, r.Avance, p, grupo, conMarcador, videos, retransmitidos) with
                            {
                                // La misma clave que da FEP.Api a la eliminatoria (AlineacionesEquipo.Clave).
                                Alineacion = (string.Create(CultureInfo.InvariantCulture,
                                    $"{c.Genero?.Trim()}|{c.Categoria?.Trim()}|{c.Fase?.Trim()}|{c.Nivel}|{r.Avance}|{p.Posicion}").ToUpperInvariant(), id),
                            }).ToList();
                        return new RondaCuadro(nombreRonda, ps) { Avance = r.Avance };
                    })
                    .Where(r => r.Partidos.Count > 0)
                    .ToList();
                var triangulo = EsTriangulo(fase, rondas);
                if (grupo)
                {
                    // En grupos la API da cada partido como una ronda aparte («Jornada 1», «Jornada 1»…): una jornada, una línea.
                    rondas = [.. rondas.GroupBy(r => r.Nombre, StringComparer.OrdinalIgnoreCase)
                        .Select(g => new RondaCuadro(g.First().Nombre, g.Count() == 1 ? g.First().Partidos
                            : [.. g.SelectMany(r => r.Partidos).Select((p, i) => p with { Posicion = i + 1 })]) { Avance = g.First().Avance })];
                    rondas = ConVueltas(rondas);
                }
                else if (!triangulo)
                {
                    rondas = PorRondas(rondas);
                }
                IReadOnlyList<ParejaPartido?>? pasan = null;
                if (!grupo && !triangulo && EsPrevia(c.Nivel, fase) && rondas.Count > 1 && SinJugar(rondas[^1]))
                {
                    pasan = [.. rondas[^1].Partidos.SelectMany(p => new[] { p.Pareja1, p.Pareja2 }).Select(p => p is { Real: true } ? p : null)];
                    rondas.RemoveAt(rondas.Count - 1);
                }
                partidos.AddRange(rondas.SelectMany(r => r.Partidos));

                var final = !triangulo && pasan is null && rondas.Count > 0 && rondas[^1].Avance == 1 ? rondas[^1].Partidos.FirstOrDefault() : null;
                listaCuadros.Add(new CuadroTorneo(
                    id, clave, titulo, Formato.Parrafos(c.Observaciones),
                    rondas, triangulo ? null : ParejaPartido.De(c.Campeon), triangulo ? null : ParejaPartido.De(c.Finalista))
                {
                    Genero = Formato.Texto(c.Genero).ToUpperInvariant() switch { "M" => "Masculino", "F" => "Femenino", "X" => "Mixto", var g => g },
                    GeneroClave = Formato.Texto(c.Genero).ToLowerInvariant(),
                    Categoria = NombreCategoria(c.Categoria, null),
                    CategoriaClave = Clave(c.Categoria, null),
                    Tipo = TipoCuadro(c.Nivel, fase),
                    EsGrupo = grupo || triangulo,
                    Triangulo = triangulo,
                    Descenso = EsDescenso(fase),
                    Pasan = pasan,
                    Puesto = puesto,
                    TituloHonor = puesto is { } ganado ? prefijo + CuadroTorneo.NombrePuesto(ganado) : titulo,
                    DeEquipos = rondas.SelectMany(r => r.Partidos).Any(p => p.DeEquipos),
                    ResultadoFinal = final?.Resultado,
                });
            }
        }

        var cuentas = (listaInscritos ?? []).Select(c => (c.Clave, N: c.Parejas.Count))
            .Concat((listaEquipos ?? []).Select(c => (c.Clave, N: c.Equipos.Count)))
            .GroupBy(x => x.Clave).ToDictionary(g => g.Key, g => g.Sum(x => x.N));
        var horarios = partidos
            .Where(p => p.Horario is not null)
            .OrderBy(p => p.Horario).ThenBy(p => p.Donde, StringComparer.Ordinal)
            .GroupBy(p => p.Dia!)
            .Select(g => new DiaHorario(g.Key, NombreDia(g.First().Horario!.Value), [.. g]))
            .ToList();

        return new(
            [.. orden.Select(k => new CategoriaTorneo(k, nombres[k], cuentas.GetValueOrDefault(k)))],
            listaInscritos, listaCuadros, horarios,
            [.. (listaCuadros ?? []).Where(c => c.Campeon is not null && !c.Descenso)],
            // Resultados: los partidos jugados (sin los exentos), del último (la final) al primero.
            [.. partidos.Where(p => p.Jugado && !p.Exento).OrderByDescending(p => p.Horario ?? DateTimeOffset.MinValue).ThenBy(p => p.Avance)])
        {
            Equipos = listaEquipos,
            // Coach: los que las parejas han pedido acreditar o, en equipos, los de cada equipo (con su equipo), por nombre.
            Coaches = listaEquipos is not null
                ? [.. listaEquipos.SelectMany(c => c.Equipos).SelectMany(e => (e.Coaches ?? []).Select(c => new CoachFila(c.Nombre, c.Firmado, e.Nombre, c.PuedeEjercer)))
                    .OrderBy(c => c.Nombre, StringComparer.CurrentCulture).ThenBy(c => c.Equipo, StringComparer.CurrentCulture)]
                : [.. (inscritos?.Coaches ?? []).Where(c => !string.IsNullOrWhiteSpace(c.Nombre))
                    .Select(c => new CoachFila(Formato.Nombre(Formato.Texto(c.Nombre)), c.AceptaClausulas, Insc: c.Insc, Puesto: c.Puesto == 2 ? 2 : 1))],
        };
    }

    /// <summary>
    /// Cuadro principal de una previa o pre-previa (los niveles de ReglasCuadros en FEP.Api): su última ronda no se juega, son
    /// los clasificados. La consolación de una previa no: acaba en su final.
    /// </summary>
    internal static bool EsPrevia(int nivel, string fase) =>
        nivel is 21 or 31 or 201 or 301 or 401 or 501 && fase.StartsWith("Final", StringComparison.OrdinalIgnoreCase);

    /// <summary>Una ronda sin resultados ni horarios en ningún partido.</summary>
    private static bool SinJugar(RondaCuadro ronda) => ronda.Partidos.All(p => !p.Jugado && p.Incidencia is null && p.Horario is null);

    /// <summary>En liguillas y grupos la API dice «Jornada 1»; la web de siempre (Liguilla3.asp, Liguilla4.asp…), «Partido 1».</summary>
    private static string NombrePartidoGrupo(string nombre) =>
        nombre.StartsWith("Jornada ", StringComparison.OrdinalIgnoreCase) ? "Partido " + nombre["Jornada ".Length..] : nombre;

    private static bool EsDescenso(string fase) => fase.StartsWith("DESC", StringComparison.OrdinalIgnoreCase);

    private static bool EsTercerPuesto(string fase) => fase.Equals("3y4", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Primer puesto en juego de un cuadro por puestos: por la fase («3y4») o, si es «Final», por el título que pone la gestión
    /// («3er Y 4º PUESTO», «Tercer y cuarto puesto», «5º al 8º Puesto», «Del 5º al 8º»).
    /// </summary>
    internal static int? PuestoEnJuego(string fase, string titulo)
    {
        if (EsTercerPuesto(fase))
        {
            return 3;
        }
        var final = titulo.Split(" · ")[^1];
        if (final.StartsWith("Tercer", StringComparison.OrdinalIgnoreCase) && final.Contains("cuarto", StringComparison.OrdinalIgnoreCase))
        {
            return 3;
        }
        var m = PorPuestos().Match(final);
        return m.Success ? int.Parse(m.Groups[1].ValueSpan, CultureInfo.InvariantCulture) : null;
    }

    [GeneratedRegex(@"^(?:del\s+)?(\d{1,2})\s*(?:º|ª|er|o)\s*(?:y|al|-)\s*\d{1,2}\s*(?:º|ª|o)(?:\s+puestos?)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PorPuestos();

    /// <summary>
    /// Descenso a tres equipos (la misma regla de FEP.Api): todos contra todos en las casillas de un cuadro. Se juegan en
    /// cualquier orden, así que ninguno espera a otro para poner su alineación.
    /// </summary>
    internal static bool EsTriangulo(string fase, IReadOnlyList<RondaCuadro> rondas) =>
        EsDescenso(fase) && rondas.Any(r => r.Avance >= 3)
        && rondas.SelectMany(r => r.Partidos).Where(p => p.Pareja1?.Id is not null || p.Pareja2?.Id is not null).All(p => p.Posicion == 1);

    /// <summary>
    /// Liguilla a dos vueltas: separa la ida de la vuelta. La API no dice cuántas vueltas son, pero se ve en los partidos: cada
    /// cruce sale dos veces y en la primera mitad no se repite ninguno. Si no es así, las jornadas se quedan como están.
    /// </summary>
    internal static List<RondaCuadro> ConVueltas(List<RondaCuadro> rondas)
    {
        var partidos = rondas.SelectMany(r => r.Partidos).ToList();
        if (partidos.Count == 0 || partidos.Any(p => p.Pareja1 is not { Real: true } || p.Pareja2 is not { Real: true }))
        {
            return rondas;
        }
        var cruces = partidos.Select(p => string.Join('|', new[] { p.Pareja1!.Clave, p.Pareja2!.Clave }.Order(StringComparer.Ordinal))).ToList();
        var mitad = cruces.Count / 2;
        if (cruces.GroupBy(x => x).Any(g => g.Count() != 2) || cruces.Take(mitad).Distinct().Count() != mitad)
        {
            return rondas;
        }
        List<RondaCuadro> lista = [];
        var antes = 0;
        foreach (var r in rondas)
        {
            var despues = antes + r.Partidos.Count;
            if (antes < mitad && despues > mitad)
            {
                return rondas;   // una jornada a caballo entre las dos vueltas
            }
            lista.Add(r with { Vuelta = antes < mitad ? 1 : 2 });
            antes = despues;
        }
        return lista;
    }

    /// <summary>
    /// Eliminatorias, de la primera ronda a la final, con las reglas de FEP.Api: la alineación se abre en cuanto el equipo está en
    /// la ronda, aunque no tenga rival; no, si le falta jugar una anterior o si ya pasó esta sin rival (un BYE).
    /// </summary>
    internal static List<RondaCuadro> PorRondas(IReadOnlyList<RondaCuadro> rondas)
    {
        HashSet<int> porJugar = [];
        List<RondaCuadro> lista = [];
        static IEnumerable<int> Equipos(PartidoFila p) => new[] { p.Pareja1?.Id, p.Pareja2?.Id }.OfType<int>();
        for (var i = 0; i < rondas.Count; i++)
        {
            var antes = porJugar.ToHashSet();
            var despues = rondas.Skip(i + 1).SelectMany(r => r.Partidos).SelectMany(Equipos).ToHashSet();
            lista.Add(rondas[i] with
            {
                Partidos = [.. rondas[i].Partidos.Select(p => p with { SinAlineacion = p.Pendiente ? antes : antes.Union(despues).ToHashSet() })],
            });
            porJugar.UnionWith(rondas[i].Partidos.Where(p => p.Pendiente && p.Incidencia is null).SelectMany(Equipos));
        }
        return lista;
    }

    private static readonly Regex Set = new(@"(\d{1,2})\s*/\s*(\d{1,2})", RegexOptions.CultureInvariant);

    private static PartidoFila Partido(string clave, string cuadro, string ronda, int avance, PartidoDto p, bool grupo, IReadOnlySet<int>? conMarcador,
        IReadOnlyDictionary<int, string>? videos, IReadOnlySet<int>? retransmitidos)
    {
        var horario = p.Horario is { } h ? TimeZoneInfo.ConvertTime(h, ContenidoCompeticion.Madrid) : (DateTimeOffset?)null;
        var donde = string.Join(" · ", new[] { p.Lugar, p.Pista is { } pista && !string.IsNullOrWhiteSpace(pista) && !pista.Contains("pista", StringComparison.OrdinalIgnoreCase) ? $"Pista {pista.Trim()}" : p.Pista }
            .Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => Formato.Nombre(x)));
        var p1 = ParejaPartido.De(p.Pareja1);
        var p2 = ParejaPartido.De(p.Pareja2);
        var ganador = p.Ganador is 1 or 2 ? p.Ganador : null;
        var resultado = string.IsNullOrWhiteSpace(p.Resultado) ? null : Formato.Texto(p.Resultado);
        var equipos = p1?.EsEquipo == true || p2?.EsEquipo == true;

        // Sets «6/3»: en equipos el marcador es arriba/abajo; en parejas se escribe desde quien gana, pero en liguillas y
        // grupos la gestión pone primero la pareja 1, gane quien gane (salvo algún marcador suelto escrito al revés).
        IReadOnlyList<Juego>? j1 = null, j2 = null;
        string? nota = null;
        if (resultado is not null)
        {
            var sets = Set.Matches(resultado).Select(m => (A: int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), B: int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture))).ToList();
            var resto = Regex.Replace(Set.Replace(resultado, " "), @"[-–,;()]+|(^|\s)y(\s|$)", " ").Trim();
            nota = resto.Length == 0 ? null : char.ToUpper(resto[0], Formato.Es) + resto[1..];
            var (ganaA, ganaB) = (sets.Count(s => s.A > s.B), sets.Count(s => s.B > s.A));
            bool? primeroArriba = equipos ? true
                : ganador is not { } g ? null
                : grupo ? ganaA == ganaB || (ganaA > ganaB) == (g == 1)
                : g == 1;
            if (sets.Count > 0 && primeroArriba is { } arriba)
            {
                var orientados = sets.Select(s => arriba ? s : (A: s.B, B: s.A)).ToList();
                j1 = [.. orientados.Select(s => new Juego(s.A, s.A > s.B))];
                j2 = [.. orientados.Select(s => new Juego(s.B, s.B > s.A))];
            }
        }

        return new PartidoFila(
            clave, cuadro, ronda, avance, p1, p2, ganador, resultado,
            // Por equipos, a las 00:00 es que solo tiene puesto el día.
            horario, equipos && horario?.TimeOfDay == TimeSpan.Zero ? null : horario?.ToString("HH:mm", CultureInfo.InvariantCulture), horario?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            string.IsNullOrWhiteSpace(p.Pista) ? null : Formato.Texto(p.Pista),
            Uri.TryCreate(p.StreamingUrl, UriKind.Absolute, out var u) && u.Scheme is "https" or "http" ? u.ToString() : null,
            string.IsNullOrWhiteSpace(p.Incidencia) ? null : Formato.Texto(p.Incidencia))
        {
            Donde = donde.Length == 0 ? null : donde,
            VideoId = p.IdPartido is { } idv && videos?.TryGetValue(idv, out var vid) == true ? vid : null,
            Streaming = p.Streaming || p.StreamingUrl is not null
                || (p.IdPartido is { } ids && (videos?.ContainsKey(ids) == true || retransmitidos?.Contains(ids) == true || conMarcador?.Contains(ids) == true)),
            IdPartido = p.IdPartido,
            Marcador = p.IdPartido is { } idp && conMarcador?.Contains(idp) == true && ganador is null && resultado is null,
            Posicion = p.Posicion,
            Juegos1 = j1,
            Juegos2 = j2,
            Nota = nota,
            DeEquipos = equipos,
            Eliminatoria = equipos ? PartidoEliminatoria.De(p.Enfrentamiento) : null,
        };
    }

    /// <summary>«absoluta-m»: categoría sin tildes ni espacios y el género.</summary>
    internal static string Clave(string? categoria, string? genero)
    {
        var limpia = Regex.Replace(SinTildes(Formato.Texto(categoria)), "[^a-z0-9]+", "-").Trim('-');
        var g = Formato.Texto(genero).ToLowerInvariant();
        return g.Length == 0 ? (limpia.Length == 0 ? "general" : limpia) : $"{(limpia.Length == 0 ? "general" : limpia)}-{g}";
    }

    /// <summary>En minúsculas y sin tildes (para claves y búsquedas).</summary>
    internal static string SinTildes(string s) =>
        new string([.. s.Normalize(NormalizationForm.FormD).Where(ch => CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)]).ToLowerInvariant();

    /// <summary>«Absoluta masculina», «Alevín femenina», «Silla mixta».</summary>
    internal static string NombreCategoria(string? categoria, string? genero)
    {
        var c = Formato.Texto(categoria);
        c = NombreEdad(c) ?? c;
        c = c.Length == 0 ? "Categoría única" : char.ToUpper(c[0], Formato.Es) + c[1..].ToLower(Formato.Es);
        return Formato.Texto(genero).ToUpperInvariant() switch
        {
            "M" => $"{c} masculina",
            "F" => $"{c} femenina",
            "X" => $"{c} mixta",
            _ => c,
        };
    }

    /// <summary>«1.ª categoría · Cuadro final», «Previa · Consolación», «3.º y 4.º puesto», «Grupo A».</summary>
    internal static string TipoCuadro(int nivel, string fase)
    {
        var f = fase switch
        {
            _ when fase.Equals("Final", StringComparison.OrdinalIgnoreCase) => "Cuadro final",
            _ when ParteCuadro(fase) is { } parte => (fase.StartsWith("Final", StringComparison.OrdinalIgnoreCase) ? "Cuadro final " : "Consolación ") + parte,
            _ when fase.StartsWith("Consola", StringComparison.OrdinalIgnoreCase) => "Consolación",
            _ when EsTercerPuesto(fase) => "3.º y 4.º puesto",
            "" => "Cuadro",
            _ when NombreFase(fase) is { } nombre => nombre,
            _ => char.ToUpper(fase[0], Formato.Es) + fase[1..].ToLower(Formato.Es),
        };
        var n = nivel switch { 21 => "Previa", 31 => "Pre-previa", > 0 => $"{nivel}.ª categoría", _ => null };
        return n is null ? f : $"{n} · {f}";
    }

    /// <summary>Letra de un cuadro partido en dos (menores: «FinalA», «FinalB», «ConsolaA», «ConsolaB»); si no lo está, nulo.</summary>
    private static string? ParteCuadro(string fase) =>
        Regex.Match(fase, @"^(?:final|consola)([a-h])$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) is { Success: true } m ? m.Groups[1].Value.ToUpperInvariant() : null;

    /// <summary>Fases que la gestión guarda pegadas: «GrupoA» se escribe «Grupo A» y «DescensoC», «Consolación del descenso»; si no, nulo.</summary>
    private static string? NombreFase(string texto) =>
        texto.Equals("DescensoC", StringComparison.OrdinalIgnoreCase) ? "Consolación del descenso"
        : Regex.Match(texto, @"^grupo\s*([a-z])$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) is { Success: true } m ? "Grupo " + m.Groups[1].Value.ToUpperInvariant() : null;

    /// <summary>Categoría de veteranos: «Cat35», como la guarda la gestión, se escribe «+35»; si no es de veteranos, nulo.</summary>
    internal static string? NombreEdad(string texto) =>
        Regex.Match(texto, @"^cat\s*(\d{2})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) is { Success: true } m ? "+" + m.Groups[1].Value : null;

    /// <summary>«BENJAMIN - MASCULINO - Cuadro Final» → «Benjamin · Masculino · Cuadro final».</summary>
    private static string TituloCuadro(string titulo)
    {
        var partes = Formato.Texto(titulo).Split(" - ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return string.Join(" · ", partes.Select(p => NombreEdad(p) ?? NombreFase(p) ?? (p.Any(char.IsLower) ? p : char.ToUpper(p[0], Formato.Es) + p[1..].ToLower(Formato.Es))));
    }

    private static string NombreDia(DateTimeOffset d)
    {
        var s = d.ToString("dddd d 'de' MMMM", Formato.Es);
        return char.ToUpper(s[0], Formato.Es) + s[1..];
    }
}

/// <summary>
/// Coach inscrito en un torneo: nombre y si ha aceptado las cláusulas (en equipos, si ha firmado las autorizaciones del
/// equipo). En equipos, también su equipo y si puede ejercer (licencia de técnico del año y Registro Nacional de Técnicos).
/// En parejas, <paramref name="Insc"/> es una inscripción en la que es coach, para firmar las cláusulas, y
/// <paramref name="Puesto"/>, si en ella es el primero (1) o el segundo (2, torneos de menores).
/// </summary>
public sealed record CoachFila(string Nombre, bool AceptaClausulas, string? Equipo = null, bool PuedeEjercer = true, int? Insc = null, int Puesto = 1);
