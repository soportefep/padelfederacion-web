using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using FEP.Web.Api;

namespace FEP.Web.Competicion;

/// <summary>Prueba puntuable del circuito de menores (o de equipos, que no cuenta para este ranking).</summary>
/// <param name="Tipo">Clave de <see cref="TipoTorneoMenores"/>, o «EQ» si es por equipos o de selecciones.</param>
/// <param name="Federacion"><c>null</c>, nacional; <see cref="PruebasMenores.Comun"/>, válida para la comunidad que aún no la ha publicado; si no, la suya.</param>
/// <param name="Inicio"><c>null</c> en los torneos tipo, sin fecha.</param>
/// <param name="TipoDudoso">Puntúa, pero el nombre no dice si es de circuito o promocional: se deja elegir.</param>
/// <param name="CierrePrevisto">El cierre está calculado con la norma: el torneo aún no tiene ficha con el suyo.</param>
internal sealed record PruebaMenores(
    string Tipo, int? Federacion, DateOnly? Inicio, DateOnly? Fin, string Nombre, string? Sede, string? Enlace = null,
    bool TipoDudoso = false, DateTime? Cierre = null, bool CierrePrevisto = false)
{
    public string Fechas => Inicio is not { } a || Fin is not { } z ? "Sin fecha"
        : a == z ? $"{a.Day} {Formato.MesesCortos[a.Month - 1]}"
        : a.Month == z.Month ? $"{a.Day}-{z.Day} {Formato.MesesCortos[a.Month - 1]}"
        : $"{a.Day} {Formato.MesesCortos[a.Month - 1]}-{z.Day} {Formato.MesesCortos[z.Month - 1]}";

    /// <summary>Cómo se entra en un nacional.</summary>
    public string ComoSeEntra => Tipo switch
    {
        "NC" => "Plaza o ranking",
        "NR" => "Por ranking",
        "CE" => "Ranking o previas",
        "MF" => "8 mejores parejas",
        _ => "",
    };
}

/// <summary>Comunidad del selector.</summary>
/// <param name="ConCalendario">Ha publicado pruebas de menores de la temporada en la FEP.</param>
internal sealed record ComunidadMenores(int Id, string Nombre, bool ConCalendario);

/// <summary>
/// Las pruebas del circuito de menores de una temporada, sacadas de los calendarios de la FEP y de las federaciones
/// territoriales. La base de datos no guarda el tipo de cada prueba: se lee en su nombre («CLASIFICATORIO CNMEN 1 · PUNTUABLE
/// RANKING FEP NIVEL III 30*», «acceso únicamente por ranking nacional»…).
/// </summary>
internal sealed partial record PruebasMenores(
    TemporadaMenores Norma, IReadOnlyList<PruebaMenores> Pruebas, IReadOnlyList<ComunidadMenores> Comunidades, int SinRespuesta)
{
    /// <summary>Federación de las pruebas comunes a las comunidades que no han publicado las suyas.</summary>
    internal const int Comun = -1;

    private static readonly string[] Individuales = ["NC", "NR", "CE", "MF"];

    /// <summary>Los torneos nacionales por parejas: los del circuito, el Campeonato de España y el Máster.</summary>
    public IReadOnlyList<PruebaMenores> Nacionales { get; } = [.. Pruebas.Where(p => p.Federacion is null && Individuales.Contains(p.Tipo))];

    public PruebaMenores? ProximoCierre(DateTime ahora) => Nacionales.Where(p => p.Cierre > ahora).MinBy(p => p.Cierre);

    internal static PruebasMenores Construir(
        TemporadaMenores norma, CalendarioDto? fep, CalendariosTerritoriales? territoriales, IEnumerable<TorneoResumenDto>? torneos)
    {
        var deMenores = (fep?.Pruebas ?? []).Where(EsDeMenores).ToList();
        var lista = (torneos ?? []).Where(t => Formato.CatDeTorneo(t.Modalidad, t.Grupos) == "men").GroupBy(t => t.Id).Select(g => g.First()).ToList();
        var porId = lista.ToDictionary(t => t.Id);
        var emparejados = CalendarioPagina.Emparejar(deMenores, lista).Torneos;

        var nacionales = deMenores
            .Select(p => (Prueba: p, Clase: Nacional(p.Campeonato)))
            .Where(x => x.Clase is not null)
            // El mismo torneo en dos sedes viene en dos pruebas.
            .GroupBy(x => (x.Clase!.Value.Tipo, x.Clase.Value.Nombre, x.Prueba.FechaInicio))
            .Select(g =>
            {
                var p = g.First().Prueba;
                var (tipo, nombre) = g.First().Clase!.Value;
                var ids = g.Select(x => x.Prueba.IdTorneo ?? (emparejados.TryGetValue(x.Prueba.Id, out var id) ? id : null as int?)).OfType<int>().Distinct().ToList();
                var cierreFicha = ids.Select(id => porId.GetValueOrDefault(id)?.FinInscripcion).FirstOrDefault(f => f is not null);
                var conNorma = tipo is "NC" or "NR" or "MF";
                return new PruebaMenores(
                    tipo, tipo == "PT" ? Comun : null, p.FechaInicio, Fin(p), nombre,
                    tipo == "PT" ? "En tu comunidad" : string.Join(" o ", g.Select(x => Lugar(x.Prueba.Sede)).OfType<string>().Distinct()) is { Length: > 0 } s ? s : null,
                    ids.Count == 1 ? Formato.EnlaceFicha(ids[0]) : null,
                    Cierre: cierreFicha ?? (conNorma ? TemporadaMenores.CierrePrevisto(p.FechaInicio) : null),
                    CierrePrevisto: cierreFicha is null && conNorma);
            })
            .ToList();

        var comunidades = new List<ComunidadMenores>();
        var propias = new List<PruebaMenores>();
        foreach (var (fed, cal) in territoriales?.Calendarios ?? [])
        {
            var territorio = Federaciones.NombreCorto(fed);
            var suyas = cal.Pruebas.Where(EsDeMenores)
                .Select(p => (Prueba: p, Clase: p.TipoPuntuable is { } tipo ? (tipo, false) : Territorial(p.Campeonato, territorio)))
                .Where(x => x.Clase is not null)
                .Select(x => new PruebaMenores(
                    x.Clase!.Value.Tipo, fed.Id, SinFecha(x.Prueba) ? null : x.Prueba.FechaInicio, SinFecha(x.Prueba) ? null : Fin(x.Prueba), NombreLimpio(x.Prueba.Campeonato), SedeTerritorial(x.Prueba.Sede),
                    TipoDudoso: x.Clase.Value.Dudoso))
                .Distinct()   // alguna federación tiene la misma prueba cargada dos veces
                .ToList();
            comunidades.Add(new(fed.Id, territorio, suyas.Count > 0));
            propias.AddRange(suyas);
            if (suyas.Count > 0)
            {
                if (!suyas.Any(p => p.Tipo == "PT"))
                {
                    propias.AddRange(nacionales.Where(p => p.Tipo == "PT").Select(p => p with { Federacion = fed.Id }));
                }
                // Los clasificatorios se juegan en las mismas fechas en todas: si falta alguno, sale con la sede por publicar.
                propias.AddRange(norma.Clasificatorios
                    .Where(c => !suyas.Any(p => p.Tipo == "CI" && p.Inicio <= c.Fin && p.Fin >= c.Inicio))
                    .Select(c => new PruebaMenores("CI", fed.Id, c.Inicio, c.Fin, $"Clasificatorio para el Nacional {c.Nacional}", "Sede por publicar")));
            }
        }

        // Para las comunidades sin calendario: las fechas comunes y un torneo tipo de cada clase, para poder calcular.
        var comunes = norma.Clasificatorios
            .Select(c => new PruebaMenores("CI", Comun, c.Inicio, c.Fin, $"Clasificatorio para el Nacional {c.Nacional}", "En tu comunidad"))
            .Concat([
                new("CA", Comun, null, null, "Campeonato autonómico", "En tu comunidad"),
                new("CI", Comun, null, null, "Torneo de circuito", "En tu comunidad"),
                new("PR", Comun, null, null, "Torneo promocional", "En tu comunidad"),
            ]);

        return new(
            norma,
            [.. nacionales.Concat(propias).Concat(comunes).OrderBy(p => p.Inicio ?? DateOnly.MaxValue).ThenBy(p => p.Federacion is null ? 0 : 1).ThenBy(p => p.Nombre, StringComparer.Ordinal)],
            comunidades, territoriales?.SinRespuesta ?? 0);
    }

    /// <summary>Lo que necesita la calculadora en el navegador (menores.js).</summary>
    public string Json() => JsonSerializer.Serialize(new
    {
        anio = Norma.Anio,
        pruebas = Norma.Pruebas,
        propias = Norma.Propias,
        puntos = Norma.Puntos,
        master = Norma.PuntosMaster,
        tipos = Norma.Tipos.Select(t => new { k = t.Clave, n = t.Nombre, e = t.Estrellas, x = t.Extra }),
        comunidades = Comunidades.Select(c => new { id = c.Id, n = c.Nombre, c = c.ConCalendario }),
        torneos = Pruebas.Select(p => new
        {
            t = p.Tipo,
            f = p.Federacion,
            a = p.Inicio is { } a ? Formato.Iso(a) : "",
            z = p.Fin is { } z ? Formato.Iso(z) : "",
            d = p.Fechas,
            n = p.Nombre,
            s = p.Sede ?? "Sede por publicar",
            q = p.TipoDudoso,
        }),
    });

    private static bool EsDeMenores(PruebaCalendarioDto p) =>
        p.Grupos?.Contains("menores", StringComparer.OrdinalIgnoreCase) == true
        && (p.TipoPuntuable is not null || !SinFecha(p));

    private static bool SinFecha(PruebaCalendarioDto p) => Fin(p).DayNumber - p.FechaInicio.DayNumber >= CalendarioPagina.DiasPorConfirmar;

    private static DateOnly Fin(PruebaCalendarioDto p) => p.FechaFin is { } f && f >= p.FechaInicio ? f : p.FechaInicio;

    /// <summary>Tipo y nombre corto de una prueba del calendario de la FEP; <c>null</c> si no se reconoce.</summary>
    internal static (string Tipo, string Nombre)? Nacional(string? nombre)
    {
        var t = Llano(nombre);
        var espana = CtoEspana().IsMatch(t);
        if (t.Contains("EQUIPOS", StringComparison.Ordinal) || t.Contains("SELECCIONES", StringComparison.Ordinal))
        {
            return ("EQ", NombreLimpio(nombre));
        }
        if (t.Contains("CLASIFICATORIO", StringComparison.Ordinal) && espana)
        {
            return ("PT", "Previa territorial del Campeonato de España");
        }
        if (t.Contains("PREVIA OPEN", StringComparison.Ordinal))
        {
            return ("PO", "Previa open del Campeonato de España");
        }
        if (t.Contains("MASTER", StringComparison.Ordinal))
        {
            return ("MF", "Máster Final");
        }
        if (espana)
        {
            return ("CE", "Campeonato de España");
        }
        return CircuitoNacional().Match(t) is { Success: true } m
            ? (t.Contains("CLASIFICATORIO", StringComparison.Ordinal) ? "NC" : "NR", $"Circuito Nacional {m.Groups[1].Value}")
            : null;
    }

    /// <summary>Tipo de una prueba territorial que puntúa en el ranking de la FEP; <c>null</c> si no puntúa.</summary>
    internal static (string Tipo, bool Dudoso)? Territorial(string? nombre, string territorio)
    {
        var t = Llano(nombre);
        if (NoIndividual().IsMatch(t))
        {
            return null;
        }
        if (t.Contains("CLASIFICATORIO", StringComparison.Ordinal))
        {
            return (CtoEspana().IsMatch(t) ? "PT" : "CI", false);
        }
        // Algunas federaciones copian en su calendario los torneos nacionales.
        if (CtoEspana().IsMatch(t) || t.Contains("NACIONAL", StringComparison.Ordinal))
        {
            return null;
        }
        var puntua = CalendarioPagina.EsPuntuable(nombre);
        if (puntua && Nivel().Match(t) is { Success: true } n)
        {
            return (n.Groups[1].Value switch { "II" => "CA", "III" => "CI", _ => "PR" }, false);
        }
        if (Campeonato().IsMatch(t) && t.Contains(Llano(territorio), StringComparison.Ordinal))
        {
            return ("CA", false);
        }
        return puntua ? ("CI", !t.Contains("CIRCUITO", StringComparison.Ordinal)) : null;
    }

    /// <summary>El nombre sin las marcas de la gestión («· PUNTUABLE RANKING FEP NIVEL III 30*») y sin gritar.</summary>
    internal static string NombreLimpio(string? nombre)
    {
        var t = Formato.Texto(nombre).Replace('_', ' ');
        t = Marca().Replace(t, "");
        t = Asteriscos().Replace(t, "");
        t = Cnmen().Replace(t, "Nacional $1");
        t = Espacios().Replace(t, " ").Trim(' ', '-', '–', '—', '·', '/', '.');
        // Con minúsculas sueltas («Nacional 1») el resto puede seguir en mayúsculas.
        if (t.Count(char.IsUpper) > t.Count(char.IsLower))
        {
            t = Federaciones.SinMayusculas(t.ToUpper(Formato.Es)) ?? t;
        }
        t = TrasGuion().Replace(t, m => m.Value.ToUpper(Formato.Es));
        return Siglas().Replace(t, m => m.Value.ToUpper(Formato.Es));
    }

    /// <summary>«CLUB … (Jaén)» → «Jaén»; sin paréntesis, la sede entera.</summary>
    private static string? Lugar(string? sede)
    {
        var t = Formato.Texto(sede);
        return t.Length == 0 ? null : EntreParentesis().Match(t) is { Success: true } m ? m.Groups[1].Value.Trim() : Federaciones.SinMayusculas(t);
    }

    /// <summary>«C.D. … - JEREZ DE LA FRONTERA» → «Jerez de la Frontera»; «POR DESIGNAR - MÁLAGA» → «Málaga, sede por designar».</summary>
    private static string? SedeTerritorial(string? sede)
    {
        var t = Formato.Texto(sede);
        if (t.Length == 0)
        {
            return null;
        }
        var i = t.LastIndexOf(" - ", StringComparison.Ordinal);
        var lugar = Federaciones.SinMayusculas(i < 0 ? t : t[(i + 3)..].Trim());
        return i > 0 && t.StartsWith("POR DESIGNAR", StringComparison.OrdinalIgnoreCase) ? lugar + ", sede por designar" : lugar;
    }

    /// <summary>En mayúsculas y sin tildes, para reconocer palabras.</summary>
    private static string Llano(string? s) => new string([.. Formato.Texto(s).ToUpperInvariant().Normalize(NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)]);

    [GeneratedRegex(@"\b(CTO\.?|CAMPEONATO)\s+(DE\s+)?ESPANA\b")]
    private static partial Regex CtoEspana();

    [GeneratedRegex(@"\bCIRCUITO NACIONAL DE MENORES\s+(\d+)")]
    private static partial Regex CircuitoNacional();

    [GeneratedRegex(@"\b(CTO\.?|CAMPEONATO)\b")]
    private static partial Regex Campeonato();

    [GeneratedRegex(@"\b(EQUIPOS|SELECCIONES|MIXTO|COPA|PROVINCIAL|MASTER)\b|\bNO PUNTUABLE\b")]
    private static partial Regex NoIndividual();

    [GeneratedRegex(@"\bNIVEL (IV|III|II)\b")]
    private static partial Regex Nivel();

    [GeneratedRegex(@"[\s·/(-]*\b(NO\s+)?PUNTUABLE\b.*$", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Marca();

    [GeneratedRegex(@"\d*\*")]
    private static partial Regex Asteriscos();

    [GeneratedRegex(@"\bCNMEN\s*(\d)", RegexOptions.IgnoreCase)]
    private static partial Regex Cnmen();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Espacios();

    [GeneratedRegex(@"\b(i{1,3}|iv|vi{0,3}|ix|x{1,3}(i{1,3}|iv|vi{0,3}|ix)?|xl|cam|fppa|fap|fep|fip)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Siglas();

    [GeneratedRegex(@"[-·] \p{Ll}")]
    private static partial Regex TrasGuion();

    [GeneratedRegex(@"\(([^()]+)\)\s*$")]
    private static partial Regex EntreParentesis();
}
