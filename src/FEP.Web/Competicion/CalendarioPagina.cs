using FEP.Web.Api;

namespace FEP.Web.Competicion;

/// <summary>Prueba del calendario lista para pintar.</summary>
/// <param name="Cat">abs, men, vet, sil u otr.</param>
/// <param name="Estado">proxima, en-juego, finalizada (en hoy de Madrid) o cancelado (lo dice el nombre).</param>
/// <param name="Enlace">Ficha del torneo en la web nueva, si la prueba tiene torneo.</param>
/// <param name="Cartel">Cartel de su torneo, si lo tiene.</param>
/// <param name="Cuando">«Faltan 12 días», «Empieza mañana», «En juego», «Finalizada»…</param>
/// <param name="Cierre">Fin del plazo de inscripción de su torneo con su zona, si está abierto (cuenta atrás).</param>
/// <param name="Fed">Calendarios de varias federaciones: el número de la suya (para el filtro).</param>
/// <param name="Federacion">Calendarios de varias federaciones: su territorio («Andalucía»).</param>
/// <param name="Puntuable">Prueba territorial que puntúa para el ranking FEP (lo dice su nombre).</param>
public sealed record PruebaFila(
    int Id, string Nombre, string Cat, string? Categoria, string Dias, string Mes, string Inicio, string Fin, string? Sede,
    string Estado, string? Enlace, string? Cartel = null, string? Cuando = null, string? Cierre = null, string? DiaSemana = null,
    string? Fed = null, string? Federacion = null, bool Puntuable = false)
{
    public (string Texto, string Clase) Etiqueta => Formato.Etiquetas[Cat];

    /// <summary>Accesos a inscritos, cuadros, horarios o resultados de la ficha (si la prueba tiene torneo).</summary>
    public IReadOnlyList<(string Texto, string Enlace)> Accesos =>
        Enlace is { } e ? Formato.AccesosFicha(e, Cierre is not null ? "abierta" : Estado) : [];
}

/// <summary>Barra de una prueba en la regla de días de su mes.</summary>
/// <param name="Desde">Primer día dentro del mes (1–31).</param>
/// <param name="Hasta">Último día dentro del mes.</param>
/// <param name="Carril">Fila de la regla (las pruebas que coinciden van en filas distintas).</param>
public sealed record BarraMes(PruebaFila Prueba, int Desde, int Hasta, int Carril);

/// <summary>Un mes del calendario con sus pruebas y su regla de días.</summary>
/// <param name="Clave">AAAA-MM, para el ancla.</param>
/// <param name="DiasDelMes">28–31.</param>
/// <param name="FinesDeSemana">Días del mes que son sábado o domingo.</param>
/// <param name="Hoy">Día de hoy si cae en este mes.</param>
public sealed record MesCalendario(
    string Clave, string Nombre, IReadOnlyList<PruebaFila> Pruebas, int DiasDelMes, IReadOnlyList<int> FinesDeSemana,
    IReadOnlyList<BarraMes> Barras, int Carriles, int? Hoy);

/// <summary>
/// Calendario FEP de un año (la antigua <c>Calendario.asp</c> y sus copias): las pruebas por meses, las de fecha por
/// confirmar al final, los PDF y el aviso de la licitación.
/// </summary>
public sealed record CalendarioPagina(
    int Anio, IReadOnlyList<int> Anios, IReadOnlyList<MesCalendario> Meses, IReadOnlyList<PruebaFila> PorConfirmar,
    DocumentosCalendarioDto? Documentos, bool SolicitudAbierta, PruebaFila? Proxima, int Pendientes,
    IReadOnlyDictionary<string, int> PorCategoria, bool Tentativo = false)
{
    public int Total => Meses.Sum(m => m.Pruebas.Count) + PorConfirmar.Count;

    /// <summary>
    /// Los PDF que tocan a esta temporada: la API da siempre los actuales (el calendario oficial del año en curso y la
    /// licitación del siguiente). En la temporada actual, todos; en la tentativa, solo la licitación y sus bases; en las
    /// pasadas, ninguno (el PDF oficial sería el de otro año).
    /// </summary>
    public DocumentosCalendarioDto? DocumentosDeLaTemporada { get; init; }

    /// <summary>Calendarios de varias federaciones: cuántas pruebas tiene cada una (las que tienen alguna), por territorio.</summary>
    public IReadOnlyList<(string Fed, string Territorio, int Pruebas)> PorFederacion { get; init; } = [];

    /// <summary>
    /// Una temporada futura es tentativa mientras la mitad o más de sus pruebas tengan la sede «En licitación» o «Por
    /// designar»: fechas y sedes pueden cambiar. Al adjudicarse las sedes, deja de serlo sola.
    /// </summary>
    internal static bool EsTentativo(CalendarioDto cal, DateOnly hoy)
    {
        if (cal.Anio <= hoy.Year || cal.Pruebas.Count == 0)
        {
            return false;
        }
        var sinSede = cal.Pruebas.Count(p => SedeSinAdjudicar(p.Sede));
        return sinSede * 2 >= cal.Pruebas.Count;
    }

    /// <summary>Sede vacía, «En licitación», «Por designar», «Sin designar», «Por confirmar»…</summary>
    internal static bool SedeSinAdjudicar(string? sede)
    {
        var s = Formato.Texto(sede).ToLowerInvariant();
        return s.Length == 0 || s.Contains("licitaci", StringComparison.Ordinal) || s.Contains("designar", StringComparison.Ordinal)
            || s.Contains("por confirmar", StringComparison.Ordinal);
    }

    /// <summary>Una prueba que dura casi todo el año (1 ene – 31 dic) es una prueba sin fecha todavía («En licitación»).</summary>
    internal const int DiasPorConfirmar = 300;

    /// <param name="torneos">Torneos de la temporada, para el cartel oficial y el plazo de inscripción de cada prueba (opcional).
    /// Sin cartel oficial, la tarjeta lleva el logo de la FEP.</param>
    /// <param name="federacionDe">Calendario que junta varias federaciones (menores o veteranos FFAA): la federación de cada
    /// prueba. Con él, la página no es nunca tentativa (eso es del calendario de la FEP).</param>
    internal static CalendarioPagina Construir(
        CalendarioDto cal, IReadOnlyList<int> anios, DateOnly hoy, IEnumerable<TorneoResumenDto>? torneos = null, DateTime? ahoraMadrid = null,
        IReadOnlyDictionary<int, FederacionDto>? federacionDe = null)
    {
        var listaTorneos = (torneos ?? []).GroupBy(t => t.Id).Select(g => g.First()).ToList();
        var porTorneo = listaTorneos.ToDictionary(t => t.Id);
        var ahora = ahoraMadrid ?? hoy.ToDateTime(TimeOnly.MinValue);
        var (deducidos, cartelesDeEmpate) = Emparejar(cal.Pruebas, listaTorneos);
        var territorial = cal.Federacion != 0 || federacionDe is not null;
        var tentativo = !territorial && EsTentativo(cal, hoy);

        var filas = cal.Pruebas
            .OrderBy(p => p.FechaInicio).ThenBy(p => p.Id)
            .Select(p =>
            {
                var fin = p.FechaFin is { } f && f >= p.FechaInicio ? f : p.FechaInicio;
                var (dias, mes) = Formato.Bloque(p.FechaInicio, fin);
                var porConfirmar = fin.DayNumber - p.FechaInicio.DayNumber >= DiasPorConfirmar;
                var idTorneo = p.IdTorneo ?? (deducidos.TryGetValue(p.Id, out var deducido) ? deducido : null);
                var torneo = idTorneo is { } id ? porTorneo.GetValueOrDefault(id) : null;
                var (nombre, cancelado) = Formato.SinCancelado(p.Campeonato);
                cancelado |= torneo is not null && Formato.SinCancelado(torneo.Nombre).Cancelado;
                var estado = cancelado ? "cancelado" : fin < hoy ? "finalizada" : p.FechaInicio <= hoy ? "en-juego" : "proxima";
                var abierta = !cancelado && Formato.InscripcionAbierta(torneo?.FinInscripcion, p.FechaInicio, ahora);
                var fila = new PruebaFila(
                    p.Id, nombre, Portada.CompeticionPortada.CatDeGrupos(p.Grupos) ?? "otr",
                    string.IsNullOrWhiteSpace(p.Categoria) ? null : p.Categoria.Trim(),
                    dias, mes, Formato.Iso(p.FechaInicio), Formato.Iso(fin),
                    string.IsNullOrWhiteSpace(p.Sede) ? null : Formato.Texto(p.Sede),
                    estado,
                    idTorneo is { } idt ? Formato.EnlaceFicha(idt) : null,
                    !string.IsNullOrWhiteSpace(torneo?.CartelUrl) ? torneo.CartelUrl : cartelesDeEmpate.GetValueOrDefault(p.Id),
                    porConfirmar ? "Fecha por confirmar" : tentativo ? "Tentativa" : Cuando(estado, p.FechaInicio, hoy),
                    abierta ? Formato.ConZona(torneo!.FinInscripcion!.Value) : null,
                    porConfirmar ? null : DiaSemana(p.FechaInicio, fin))
                {
                    Fed = federacionDe?.GetValueOrDefault(p.Id)?.Id.ToString(Formato.Es),
                    Federacion = federacionDe?.GetValueOrDefault(p.Id) is { } fd ? Federaciones.NombreCorto(fd) : null,
                    Puntuable = territorial && EsPuntuable(p.Campeonato),
                };
                return (Fila: fila, Inicio: p.FechaInicio, Fin: fin, PorConfirmar: porConfirmar);
            })
            .ToList();

        var conFecha = filas.Where(f => !f.PorConfirmar).ToList();
        var meses = conFecha
            .GroupBy(f => (f.Inicio.Year, f.Inicio.Month))
            .Select(g =>
            {
                var (y, m) = g.Key;
                var primero = new DateOnly(y, m, 1);
                var diasMes = DateTime.DaysInMonth(y, m);
                var ultimo = new DateOnly(y, m, diasMes);
                // En la regla salen también las pruebas que empezaron el mes anterior y siguen en este.
                var barras = Carriles(conFecha
                    .Where(f => f.Inicio <= ultimo && f.Fin >= primero)
                    .Select(f => (f.Fila, Desde: f.Inicio < primero ? 1 : f.Inicio.Day, Hasta: f.Fin > ultimo ? diasMes : f.Fin.Day)));
                return new MesCalendario(
                    $"{y:D4}-{m:D2}", $"{Formato.MesesLargos[m - 1]} {y}", [.. g.Select(f => f.Fila)], diasMes,
                    [.. Enumerable.Range(1, diasMes).Where(d => new DateOnly(y, m, d).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)],
                    barras, barras.Count == 0 ? 0 : barras.Max(b => b.Carril) + 1,
                    hoy.Year == y && hoy.Month == m ? hoy.Day : null);
            })
            .ToList();
        var porConfirmarLista = filas.Where(f => f.PorConfirmar).Select(f => f.Fila).ToList();
        var todas = filas.Select(f => f.Fila).ToList();

        return new(
            cal.Anio, anios.Count > 0 ? anios : [cal.Anio], meses, porConfirmarLista,
            territorial ? null : cal.Documentos, !territorial && cal.SolicitudOrganizacionAbierta,
            conFecha.Select(f => f.Fila).FirstOrDefault(f => f.Estado is not ("finalizada" or "cancelado")),
            conFecha.Count(f => f.Fila.Estado is not ("finalizada" or "cancelado")),
            Formato.OrdenCategorias.ToDictionary(c => c, c => todas.Count(f => f.Cat == c)),
            tentativo)
        {
            DocumentosDeLaTemporada = territorial || cal.Documentos is not { } d ? null
                : tentativo ? d with { CalendarioUrl = null, Actualizado = null }
                : cal.Anio == hoy.Year ? d
                : null,
            PorFederacion = federacionDe is null ? []
                : [.. todas.Where(f => f.Fed is not null).GroupBy(f => (f.Fed!, f.Federacion!))
                    .Select(g => (g.Key.Item1, g.Key.Item2, g.Count()))
                    .OrderBy(x => x.Item2, StringComparer.Create(Formato.Es, ignoreCase: true))],
        };
    }

    /// <summary>
    /// Junta en un solo calendario las pruebas de un grupo («menores», «veteranos») de todas las federaciones
    /// territoriales, con la federación de cada una (Calendario_Menores_FFAA.asp y Calendario_Veteranos_FFAA.asp).
    /// </summary>
    internal static CalendarioPagina ConstruirTerritoriales(
        CalendariosTerritoriales datos, string grupo, IReadOnlyList<int> anios, DateOnly hoy)
    {
        var federacionDe = new Dictionary<int, FederacionDto>();
        var pruebas = new List<PruebaCalendarioDto>();
        foreach (var (fed, cal) in datos.Calendarios)
        {
            foreach (var p in cal.Pruebas.Where(p => p.Grupos?.Contains(grupo, StringComparer.OrdinalIgnoreCase) == true))
            {
                if (federacionDe.TryAdd(p.Id, fed))
                {
                    pruebas.Add(p);
                }
            }
        }
        return Construir(new CalendarioDto(-1, datos.Anio, pruebas), anios, hoy, federacionDe: federacionDe);
    }

    /// <summary>
    /// Año que se pinta: el pedido si tiene pruebas (o cualquiera razonable si la API no da la lista); si no, el actual si
    /// tiene pruebas; si no, el más reciente con pruebas.
    /// </summary>
    internal static int ElegirAnio(int? pedido, IReadOnlyList<int> anios, int actual) =>
        pedido is { } p && (anios.Contains(p) || (anios.Count == 0 && p is >= 1990 and <= 2100)) ? p
        : anios.Contains(actual) ? actual
        : anios.Count > 0 ? anios[0]
        : actual;

    /// <summary>«Puntuable RK FEP», «PUNTUABLE MENORES FEP», «CVM Puntuable», «Ciclo 1 /RK-FEP»…</summary>
    internal static bool EsPuntuable(string? nombre) =>
        Formato.Texto(nombre).Contains("puntuable", StringComparison.OrdinalIgnoreCase)
        || System.Text.RegularExpressions.Regex.IsMatch(Formato.Texto(nombre), @"\bRK[\s./-]*FEP\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    private static readonly HashSet<string> PalabrasVacias = new(StringComparer.Ordinal)
    {
        "cto", "campeonato", "espana", "del", "las", "los", "por", "cat", "categoria", "padel", "para", "con", "ano",
    };

    /// <summary>
    /// Torneo de cada prueba que no lo trae en el calendario (la gestión casi nunca lo rellena): el torneo con las mismas
    /// fechas que comparte más palabras con el nombre de la prueba. Si dos empatan (las previas de 3ª, infantil y junior
    /// el mismo fin de semana…) o no comparten ninguna, la prueba se queda sin torneo: mejor sin enlace que con uno
    /// equivocado. Cada torneo se usa una vez como mucho.
    /// <para>Con empate, si los torneos empatados son una misma cita con su cartel oficial (junior e infantil el mismo fin de
    /// semana y en la misma sede, con un único cartel), la prueba lleva ese cartel aunque se quede sin enlace.</para>
    /// </summary>
    internal static (IReadOnlyDictionary<int, int> Torneos, IReadOnlyDictionary<int, string> CartelesDeEmpate) Emparejar(
        IEnumerable<PruebaCalendarioDto> pruebas, IReadOnlyList<TorneoResumenDto> torneos)
    {
        var usados = pruebas.Where(p => p.IdTorneo is not null).Select(p => p.IdTorneo!.Value).ToHashSet();
        var res = new Dictionary<int, int>();
        var carteles = new Dictionary<int, string>();
        foreach (var p in pruebas.Where(p => p.IdTorneo is null))
        {
            var fin = p.FechaFin ?? p.FechaInicio;
            var palabras = Palabras(p.Campeonato);
            var puntuados = torneos
                .Where(t => !usados.Contains(t.Id) && t.FechaInicio == p.FechaInicio && (t.FechaFin ?? t.FechaInicio) == fin)
                .Select(t => (Torneo: t, Puntos: Palabras(t.Nombre).Count(palabras.Contains)))
                .Where(x => x.Puntos > 0)
                .OrderByDescending(x => x.Puntos)
                .ToList();
            if (puntuados.Count > 0 && (puntuados.Count == 1 || puntuados[0].Puntos > puntuados[1].Puntos))
            {
                res[p.Id] = puntuados[0].Torneo.Id;
                usados.Add(puntuados[0].Torneo.Id);
            }
            else if (puntuados.Count > 1)
            {
                var empatados = puntuados.TakeWhile(x => x.Puntos == puntuados[0].Puntos).Select(x => x.Torneo).ToList();
                var cartelesEmpate = empatados.Select(t => t.CartelUrl).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct().ToList();
                if (cartelesEmpate.Count == 1 && empatados.Select(t => t.Club?.Trim()).Distinct().Count() == 1)
                {
                    carteles[p.Id] = cartelesEmpate[0]!;
                }
            }
        }
        return (res, carteles);
    }

    /// <summary>Palabras con significado del nombre, sin tildes ni mayúsculas.</summary>
    private static HashSet<string> Palabras(string? nombre)
    {
        var sinTildes = new string([.. Formato.Texto(nombre).Normalize(System.Text.NormalizationForm.FormD)
            .Where(ch => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) != System.Globalization.UnicodeCategory.NonSpacingMark)])
            .ToLowerInvariant();
        return [.. System.Text.RegularExpressions.Regex.Split(sinTildes, @"[^\p{L}\p{Nd}]+").Where(w => w.Length >= 3 && !PalabrasVacias.Contains(w))];
    }

    /// <summary>Reparte las barras en filas: cada una en la primera fila donde no pisa a otra.</summary>
    private static List<BarraMes> Carriles(IEnumerable<(PruebaFila Fila, int Desde, int Hasta)> barras)
    {
        var finDeCarril = new List<int>();
        var res = new List<BarraMes>();
        foreach (var b in barras.OrderBy(b => b.Desde).ThenByDescending(b => b.Hasta))
        {
            var carril = finDeCarril.FindIndex(fin => fin < b.Desde);
            if (carril < 0)
            {
                carril = finDeCarril.Count;
                finDeCarril.Add(b.Hasta);
            }
            else
            {
                finDeCarril[carril] = b.Hasta;
            }
            res.Add(new BarraMes(b.Fila, b.Desde, b.Hasta, carril));
        }
        return res;
    }

    /// <summary>«Faltan 12 días», «Empieza mañana», «Empieza hoy», «En juego», «Finalizada» o «Cancelado».</summary>
    private static string Cuando(string estado, DateOnly inicio, DateOnly hoy)
    {
        if (estado == "cancelado")
        {
            return "Cancelado";
        }
        if (estado == "finalizada")
        {
            return "Finalizada";
        }
        if (estado == "en-juego")
        {
            return inicio == hoy ? "Empieza hoy" : "En juego";
        }
        var dias = inicio.DayNumber - hoy.DayNumber;
        return dias == 1 ? "Empieza mañana" : $"Faltan {dias} días";
    }

    /// <summary>«vie–dom» o «sáb».</summary>
    private static string DiaSemana(DateOnly inicio, DateOnly fin)
    {
        static string Dia(DateOnly d) => d.ToString("ddd", Formato.Es).TrimEnd('.');
        return fin == inicio ? Dia(inicio) : $"{Dia(inicio)}–{Dia(fin)}";
    }
}
