namespace FEP.Web.Federacion;

/// <summary>
/// Contenido de las páginas institucionales de «La Federación» (órganos de gobierno y equipo FEP), copiado de la web
/// actual el 19 de diciembre de 2026: Organos_Gobierno.asp, Equipo_FEP.asp y las imágenes que esa página enseña
/// (ORGANIGRAMA-FEP.png, MENORES-FEP.png y CTAP-FEP.png), aquí como texto. Para cambiar un cargo o añadir un acta,
/// se cambia aquí y se publica. Los PDF siguen en la web actual (refs/docs).
/// </summary>
public static class Institucional
{
    /// <summary>Web actual, donde siguen los documentos (refs/docs).</summary>
    public const string WebAntigua = "https://www.padelfederacion.es/";

    /// <summary>Dirección de un PDF de refs/docs de la web actual (los nombres llevan espacios).</summary>
    public static string Pdf(string archivo) => WebAntigua + "refs/docs/" + Uri.EscapeDataString(archivo);

    public sealed record Persona(string Nombre, string? Cargo = null, string? Email = null);

    public sealed record Documento(string Titulo, string Archivo)
    {
        public string Url => Pdf(Archivo);
    }

    /// <summary>Una lista de miembros con su título y el nombre de las dos columnas («Club» y «Categoría», etc.).</summary>
    public sealed record Grupo(string Titulo, string Columna, string? ColumnaDato, IReadOnlyList<Miembro> Miembros);

    /// <summary>Un miembro de una lista: el dato puede ser un texto, una web o un email.</summary>
    public sealed record Miembro(string Nombre, string? Dato = null, string? Enlace = null);

    // ---- Junta directiva -------------------------------------------------------------------------------------

    public static readonly IReadOnlyList<Persona> JuntaDirectiva =
    [
        new("Javier Rodríguez Piris", "Presidente", "presidente@padelfederacion.es"),
        new("Francisco Sanz Fominaya", "Vicepresidente 1", "vicepresidente.economico@padelfederacion.es"),
        new("José Pérez García", "Vicepresidente 2", "vicepresidente.competicion@padelfederacion.es"),
        new("Jesús Vázquez Tallón", "Vicepresidente 3", "vicepresidente.social@padelfederacion.es"),
        new("Concha Velasco Martín", "Secretaria General", "secretariageneral@padelfederacion.es"),
    ];

    public static readonly IReadOnlyList<Documento> ResolucionesJunta =
    [
        .. Enumerable.Range(1, 7).Select(n => new Documento($"Resolución nº {n} - 2026", $"Resolucion-JD-num{n}-2026-SG.pdf")),
    ];

    // ---- Asamblea general ------------------------------------------------------------------------------------

    private static Miembro Web(string nombre, string web) =>
        new(nombre, new Uri(web).Host.Replace("www.", "", StringComparison.Ordinal), web);

    private static readonly Miembro Presidente = new("Javier Rodríguez Piris", "presidente@padelfederacion.es", "mailto:presidente@padelfederacion.es");

    public static readonly IReadOnlyList<Grupo> Asamblea =
    [
        new("Presidente de la Federación Española de Pádel", "Miembro", "Email", [Presidente]),
        new("Representantes de federaciones", "Federación", "Web", [
            Web("Federación Andaluza de Pádel", "http://www.fap.es/"),
            Web("Federación Aragonesa de Pádel", "http://www.arapadel.com/"),
            Web("Federación Asturiana de Pádel", "http://www.fppastur.com/"),
            Web("Federación Canaria de Pádel", "http://www.federacioncanariadepadel.net/"),
            Web("Federación Cántabra de Pádel", "http://www.federacioncantabradepadel.com/"),
            Web("Federación Catalana de Pádel", "http://www.fcpadel.com/web/"),
            Web("Federación de Pádel de Castilla y León", "http://www.padelcyl.es/padelcyl/"),
            Web("Federación de Pádel de Castilla-La Mancha", "http://www.padelcastillalamancha.es/"),
            Web("Federación de Pádel de Ceuta", "https://fpadelceuta.com/"),
            Web("Federación de Pádel de la Comunidad Valenciana", "http://padelcv.com/"),
            Web("Federación de Pádel de las Illes Balears", "http://www.fpadelib.es/"),
            Web("Federación de Pádel de Murcia", "http://www.fedpadelmurcia.com/"),
            Web("Federación Extremeña de Pádel", "http://www.fexpadel.com/"),
            Web("Federación Gallega de Pádel", "http://www.fgpadel.com/"),
            new("Federación Madrileña de Pádel", "info@fmpadel.com", "mailto:info@fmpadel.com"),
            Web("Federación Melillense de Pádel", "http://www.padelmelilla.com/"),
            Web("Federación Navarra de Pádel", "http://www.federacionnavarradepadel.com/"),
            Web("Federación Vasca de Pádel", "http://www.fvpadel.com/"),
            Web("Federación de la Rioja", "https://frpadel.com/"),
        ]),
        new("Estamento de clubes", "Club", "Categoría", [
            .. new[]
            {
                "CLUB FIT POINT", "IBIZA PADEL INDOOR", "CLUB DE TENIS Y PADEL LA CAPELLANIA", "PADEL INDOOR ARAGÓN",
                "CLUB PADEL LA VOLEA", "REAL CLUB DE TENIS BARCELONA", "CLUB RIVAPADEL SPORT", "CLUB TENIS CHAMARTIN",
                "EL PERÚ CÁCERES WELLNES", "CLUB CERCLE SABADELLES 1856", "CLUB RÍO GRANDE", "CLUB LA RED XX",
            }.Select(c => new Miembro(c, "De máxima categoría o división")),
            .. new[]
            {
                "CLUB DEPORTIVO UNIÓN DEPORTIVA BAGA TAZO 2008", "CLUB LA CALZADA", "CLUB CD ELEMENTAL TRES OLIVOS - MONTECARMELO",
                "PADEL DERIO PADELFUT", "CLUB GIMMAS ILLES", "CLUB PADEL LA QUINTA", "CLUB DE TENNIS BARCINO",
            }.Select(c => new Miembro(c, "De no máxima categoría o división")),
        ]),
        new("Estamento de jugadores", "Jugador", "Tipo", [
            new("CARRERA MARTINEZ, VICTOR MANUEL"), new("BES OSTARIZ, RAFAEL"), new("GONZALEZ MORO, CRISTINA"),
            new("IDIARTE DE OLAZABAL, LAUREANA MARIA"), new("GIL ROMERO, MARIA DIANA"), new("HOYOS ALDA, JOSE MARIA"),
            new("MUÑOZ MARIN, DIEGO"), new("BAUTISTA ORTIZ, JAIRO JOSE", "De alto nivel"),
            new("BOTELLO COHEN, URIEL SAMUEL", "De alto nivel"), new("MARTINEZ LOBO, MARINA", "De alto nivel"),
        ]),
        new("Estamento de técnicos", "Técnico", "Tipo", [
            new("PEREYRA URDIOZ, JUAN PABLO"), new("RIVERO GONZALEZ, JOSE LUIS"), new("ZAMORA GARAIKOETXEA, HAIZEA"),
            new("GUTIÉRREZ DEL ÁLAMO CABELLO, JOSE LUIS", "DAN"), new("GARCIA DIEZ, DIEGO", "DAN"), new("SANTOS ALVES, TANIA", "DAN"),
        ]),
        new("Estamento de jueces-árbitros", "Juez-árbitro", null, [
            new("BARCINA HIDALGO, VICTORIA"), new("JIMENEZ BARQUERO, MARIA DE LA PAZ"), new("MORO MARTIN, GEMMA"),
            new("TALAVAN GUTIERREZ, JOSE VICENTE"),
        ]),
    ];

    /// <summary>Acuerdos de los órganos de gobierno: actas de la asamblea general, de la más reciente a la más antigua.</summary>
    public static readonly IReadOnlyList<Documento> ActasAsamblea =
    [
        new("Acta de la Asamblea General Extraordinaria del 14 de marzo de 2026", "Acta-AG-EXT-14032026.pdf"),
        new("Acta de la Asamblea General Ordinaria del 14 de marzo de 2026", "Acta-AG-ORD-14032026.pdf"),
        new("Acta de la Asamblea General Extraordinaria del 18 de diciembre de 2025", "ACTA-AG-FEP-18122025.pdf"),
        new("Acta de la Asamblea General Extraordinaria del 27 de septiembre de 2025", "Acta-AG-EXT-27092025.pdf"),
        new("Acta de la Asamblea General Extraordinaria del 22 de abril de 2024", "2024-Acta-Asamblea-General-EXTRA-22042024.pdf"),
        new("Acta de la Asamblea General Extraordinaria del 16 de diciembre de 2023", "2023 Acta Asamblea General EXTRA 16122023.pdf"),
        new("Acta de la Asamblea General Extraordinaria del 21 de octubre de 2023", "2023 Acta Asamblea General EXTRA 21102023.pdf"),
        new("Acta de la Asamblea General Ordinaria del 21 de octubre de 2023", "2023 Acta Asamblea General ORD 21102023.pdf"),
        new("Acta de la Asamblea General Ordinaria del 9 de julio de 2022", "2022 Acta Asamblea General ORD 09072022.pdf"),
        new("Acta de la Asamblea General Ordinaria del 26 de junio de 2021", "Acta_AG_26 Junio_2021.pdf"),
        new("Acta de la Asamblea General Ordinaria del 31 de octubre de 2020", "Acta_AG_31_Octubre_2020.pdf"),
        new("Acta de la Asamblea General Ordinaria del 31 de enero de 2020", "Acta-Asamblea-Gral-ORD-Fep-311020.pdf"),
    ];

    // ---- Comisión delegada -----------------------------------------------------------------------------------

    public static readonly IReadOnlyList<Grupo> ComisionDelegada =
    [
        new("Presidente de la Federación Española de Pádel", "Miembro", "Email", [Presidente]),
        new("Representantes de federaciones", "Federación", "Web", [
            Web("Federación Andaluza de Pádel", "http://www.fap.es"),
            Web("Federación Navarra de Pádel", "https://federacionnavarradepadel.com/"),
            Web("Federación Gallega de Pádel", "http://www.fgpadel.com"),
            Web("Federación de Pádel de las Islas Baleares", "https://www.fpadelib.es/"),
            Web("Federación Vasca de Pádel", "http://www.fvpadel.com/"),
        ]),
        new("Estamento de clubes", "Club", "Web", [
            new("CD Tres Olivos Montecarmelo"),
            Web("Club La Calzada", "https://lacalzada.es/"),
            Web("Club Pádel Indoor Aragón", "https://padelindooraragon.com/"),
            Web("Club Pádel Derio", "http://www.padelderio.com"),
            new("Club Pádel y Tenis la Capellanía"),
        ]),
        new("Estamento de deportistas, técnicos y jueces-árbitros", "Miembro", "Estamento", [
            new("Diego Muñoz Marín", "Deportista"), new("José María Hoyos Alda", "Deportista"),
            new("Laureana Marín Idiarte de Olazábal", "Deportista"), new("José Luis Rivero González", "Técnico"),
            new("Victoria Barcina Hidalgo", "Árbitro"),
        ]),
    ];

    public static readonly IReadOnlyList<Documento> ResolucionesComision =
    [
        new("Resolución nº 1 - 2026", "Resolucion_CD1_FEP_13_03_2026.pdf"),
        new("Resolución nº 2 - 2026", "Resolucion_CD2_FEP_08_07_2026.pdf"),
        new("Resolución nº 3 - 2026", "Resolucion_CD3_FEP_19_08_2026.pdf"),
    ];

    // ---- Comité Técnico de Árbitros de Pádel (de la imagen CTAP-FEP.png) ---------------------------------------

    public const string CtapFuncion = "Gestiona, forma y designa a los jueces-árbitro de las competiciones nacionales.";

    public static readonly IReadOnlyList<Persona> Ctap =
    [
        new("Victoria Barcina Hidalgo", "Presidenta"),
        new("Miguel Ángel Herranz Loreiro", "Vocal"),
        new("José Vicente Talaván Gutiérrez", "Vocal"),
        new("Manuel Sánchez Martínez", "Vocal"),
        new("Alfredo Cerrato Giralda", "Vocal"),
    ];

    // ---- Equipo FEP (de las imágenes ORGANIGRAMA-FEP.png y MENORES-FEP.png) ------------------------------------

    /// <summary>Un bloque del organigrama: el área y quién la lleva.</summary>
    public sealed record Area(string Nombre, IReadOnlyList<string> Personas);

    // Va antes que las listas que lo usan: los campos estáticos se crean en el orden en que están escritos.
    private static readonly string[] EquipoTecnico =
        ["Javier Sánchez Espadiña", "Haizea Zamora Garaikoetxea", "Toni Méndez Ferrer", "Gonzalo Gutiérrez García", "Idoia Martín Egaña"];

    public static readonly IReadOnlyList<Area> Organigrama =
    [
        new("Presidente", ["Javier Rodríguez Piris"]),
        new("Secretaría general", ["Concha Velasco Martín"]),
        new("Dirección deportiva federativa", ["Javier Casadesús García"]),
        new("Equipo administrativo", ["Vanesa Magro Herráiz", "Carmen Fernández-Vegue", "Cristina San Valentín Blanco", "Virginia Romero Herrero", "Íñigo Roa Menoyo"]),
        new("Seleccionador absolutos", ["Juanjo Gutiérrez Vicario"]),
        new("Seleccionadores de menores", ["Oriol Moyés Munné", "José Luis Gutiérrez del Álamo"]),
        new("Equipo técnico", EquipoTecnico),
    ];

    public static readonly IReadOnlyList<Area> EquipoMenores =
    [
        new("Seleccionador femenino", ["Oriol Moyés Munné"]),
        new("Seleccionador masculino", ["José Luis Gutiérrez del Álamo"]),
        new("Equipo técnico", EquipoTecnico),
    ];
}
