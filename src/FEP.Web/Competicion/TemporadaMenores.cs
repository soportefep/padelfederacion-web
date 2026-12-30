namespace FEP.Web.Competicion;

/// <summary>Tipo de torneo de menores para el reparto de puntos.</summary>
/// <param name="Estrellas">Las que da según los deportistas que juegan (6-7, 8-11, 12-15, 16 o más), o una sola si es fija.</param>
/// <param name="Extra">Suma una o dos estrellas más si van parejas con muy buen ranking (con 16 deportistas o más).</param>
internal sealed record TipoTorneoMenores(string Clave, string Nombre, IReadOnlyList<int> Estrellas, bool Extra);

/// <summary>Categoría de menores por año de nacimiento.</summary>
internal sealed record CategoriaMenores(string Nombre, int Desde, int Hasta)
{
    /// <summary>«2015 y 2016» o, en la más pequeña, «2017 o después».</summary>
    public string Anios => Hasta == int.MaxValue ? $"{Desde} o después" : $"{Desde} y {Hasta}";
}

/// <summary>
/// Normas del circuito de menores de una temporada (Reglamento Técnico General, apartados 3.10 y 3.12): puntos, tipos de
/// torneo, categorías y fechas comunes. Las usan la guía, la calculadora y el calendario. Para una temporada nueva se añade
/// otra a <see cref="Todas"/>; los torneos no van aquí: salen de los calendarios de la API.
/// </summary>
internal sealed record TemporadaMenores(
    int Anio, IReadOnlyDictionary<int, int[]> Puntos, IReadOnlyList<int> PuntosMaster, IReadOnlyList<TipoTorneoMenores> Tipos,
    IReadOnlyList<CategoriaMenores> Categorias, IReadOnlyList<(int Nacional, DateOnly Inicio, DateOnly Fin)> Clasificatorios)
{
    /// <summary>Resultados que suman en el ranking.</summary>
    public int Pruebas { get; init; } = 12;

    /// <summary>De ellos, los que se reservan a la propia comunidad: como mucho cuentan <c>Pruebas - Propias</c> de fuera.</summary>
    public int Propias { get; init; } = 4;

    /// <summary>Guía en PDF para las familias, dentro de wwwroot; <c>null</c> si no la hay.</summary>
    public string? GuiaPdf { get; init; }

    public static IReadOnlyList<TemporadaMenores> Todas { get; } =
    [
        new(2027,
            // Estrellas → campeones, finalistas, semifinales, cuartos, octavos y dieciseisavos.
            new Dictionary<int, int[]>
            {
                [30] = [1600, 1350, 1150, 950, 800, 650],
                [29] = [1480, 1249, 1064, 879, 740, 601],
                [28] = [1360, 1148, 978, 808, 680, 552],
                [27] = [1240, 1047, 892, 737, 620, 503],
                [26] = [1120, 946, 806, 666, 560, 454],
                [25] = [1000, 845, 720, 595, 500, 405],
                [24] = [900, 760, 648, 535, 450, 364],
                [23] = [800, 676, 576, 476, 400, 324],
                [22] = [700, 591, 504, 416, 350, 283],
                [21] = [600, 507, 432, 357, 300, 243],
                [20] = [500, 422, 360, 297, 247, 200],
                [19] = [420, 354, 302, 249, 207, 168],
                [18] = [340, 287, 245, 202, 168, 136],
                [17] = [300, 253, 216, 178, 148, 120],
            },
            // Máster: campeones, finalistas, semifinalistas, terceros y cuartos de grupo.
            [1480, 1249, 1064, 956, 848],
            [
                new("CE", "Campeonato de España", [30], false),
                new("NC", "Nacional con clasificatorio", [29], false),
                new("NR", "Nacional por ranking", [27], true),
                new("MF", "Máster Final", [29], false),
                new("CA", "Campeonato autonómico", [24, 25, 26, 27], true),
                new("CI", "Circuito o clasificatorio", [22, 23, 24, 25], true),
                new("PR", "Promocional", [17, 18, 19, 20], true),
                new("PT", "Previa territorial del Campeonato de España", [21, 22, 23, 24], false),
                new("PO", "Previa open del Campeonato de España", [25], false),
            ],
            [
                new("Benjamín", 2017, int.MaxValue),
                new("Alevín", 2015, 2016),
                new("Infantil", 2013, 2014),
                new("Cadete", 2011, 2012),
                new("Júnior", 2009, 2010),
            ],
            [
                (1, new(2027, 1, 22), new(2027, 1, 24)),
                (2, new(2027, 2, 19), new(2027, 2, 21)),
                (3, new(2027, 4, 9), new(2027, 4, 11)),
                (6, new(2027, 9, 24), new(2027, 9, 26)),
            ]) { GuiaPdf = "assets/docs/guia-menores-2027.pdf" },
    ];

    public static TemporadaMenores? De(int anio) => Todas.FirstOrDefault(t => t.Anio == anio);

    /// <summary>La que toca enseñar: la más reciente que no pase del año que viene.</summary>
    public static TemporadaMenores Vigente(int anioActual) =>
        Todas.Where(t => t.Anio <= anioActual + 1).MaxBy(t => t.Anio) ?? Todas[0];

    /// <summary>Cierre de la inscripción de un nacional: a las 12:00 del miércoles de la semana anterior.</summary>
    public static DateTime CierrePrevisto(DateOnly inicio)
    {
        var lunes = inicio.AddDays(-(((int)inicio.DayOfWeek + 6) % 7));
        return lunes.AddDays(-5).ToDateTime(new TimeOnly(12, 0));
    }
}
