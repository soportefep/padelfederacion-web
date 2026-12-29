using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace FEP.Web.Certificados;

/// <summary>
/// PDF del certificado de participación, con el mismo texto y la misma composición que el de la web antigua
/// (gestion/Certificado_Torneo_Equipos_PDF.asp, hecho con FPDF): A4, cabecera con los logos de la FEP y el CSD, texto
/// justificado en Helvetica de 10 puntos, firma y el nombre del torneo al pie. Se compone en memoria y no se guarda en
/// ningún sitio (el ASP dejaba cada PDF en una carpeta pública). Sin dependencias: PDF 1.4 escrito a mano con las fuentes
/// estándar (Helvetica y Helvetica-Bold, WinAnsi) y las imágenes JPEG tal cual (DCTDecode).
/// </summary>
internal static class PdfCertificado
{
    /// <summary>Quién firma (el texto que acompaña a la imagen de la firma).</summary>
    internal const string Firmante =
        "Dª. Concepción Velasco Martín, en su calidad de Secretaria General de la Federación Española de Pádel, con domicilio en Calle de Francisco Silvela 36, 28028 MADRID.";

    // Puntos por milímetro y tamaño de A4 (como FPDF: todo en mm desde arriba a la izquierda).
    private const double K = 72 / 25.4;
    private const double AltoPagina = 297;
    private const double Margen = 1;          // margen interior de las celdas de FPDF
    private const double Tamano = 10;         // puntos
    private const double Interlineado = 7;    // mm

    /// <summary>Compone el PDF del certificado con fecha de expedición <paramref name="hoy"/>.</summary>
    public static byte[] Crear(CertificadoWeb c, DateOnly hoy) => Componer(TextoCertificado(c), c.Torneo, hoy);

    /// <summary>
    /// El certificado de un capitán/a, coach o juez-árbitro, con los textos de gestion/CertificadoCapitan|Coach|
    /// Arbitro_Torneo_Equipos_PDF.asp y la misma composición.
    /// </summary>
    public static byte[] Crear(CertificadoResponsableWeb c, DateOnly hoy) => Componer(TextoResponsable(c), c.Torneo, hoy);

    private static byte[] Componer(string texto, string torneo, DateOnly hoy)
    {
        var contenido = new StringBuilder();
        Imagen(contenido, "I1", 10, 15, 200, 51);

        var y = Parrafo(contenido, Firmante, 30, 80, 155);
        contenido.Append(Inv($"BT /F2 {Tamano} Tf {(40 + Margen) * K:0.###} {(AltoPagina - Linea(100)) * K:0.###} Td ")).Append(Literal("C E R T I F I C A:")).Append(" Tj ET\n");

        y = Parrafo(contenido, texto, 30, Math.Max(114, y + 10), 155);
        y = Parrafo(contenido, $"Y para que así conste, a los efectos oportunos, expido y firmo la presente certificación en Madrid a {FechaLarga(hoy)}.",
            30, Math.Max(155, y + 7), 155);
        Imagen(contenido, "I2", 10, Math.Max(180, y + 5), 160, 51);

        // Nombre del torneo al pie, centrado y en azul.
        contenido.Append("0.400 0.600 1.000 rg\n");
        Parrafo(contenido, torneo, 15, 280, 170, centrado: true);
        contenido.Append("0 g\n");

        return Documento(contenido.ToString(), Recurso("cabecera-certificado.jpg"), Recurso("firma-certificado.jpg"));
    }

    /// <summary>El párrafo central del certificado (el de la web antigua, sin sus espacios de más).</summary>
    internal static string TextoCertificado(CertificadoWeb c)
    {
        var t = new StringBuilder("Que el/la deportista ").Append(c.Jugador.Trim().ToUpper(CultureInfo.InvariantCulture));
        if (!string.IsNullOrWhiteSpace(c.Dni))
        {
            t.Append(", con DNI ").Append(c.Dni.Trim());
        }
        t.Append(Inv($" y licencia federativa en vigor nº {c.Licencia}, participa en la actividad federada oficial de ámbito estatal denominada "));
        Actividad(t, c.Torneo, c.Temporada, c.Lugar, c.FechaInicio, c.FechaFin);
        return t.Append('.').ToString();
    }

    /// <summary>
    /// El párrafo central del certificado de un capitán/a («Que X, con DNI …, participa en … como capitán del equipo …»),
    /// un coach («Que el/la deportista X, con DNI … y licencia federativa de técnico en vigor nº …, participa en …») o un
    /// juez-árbitro («Que el/la Juez-árbitro X, con DNI … y licencia federativa de juez-árbitro en vigor nº …, está
    /// arbitrando …»), como los de la web antigua. Si no consta el DNI (capitán/a sin licencia), no se pone.
    /// </summary>
    internal static string TextoResponsable(CertificadoResponsableWeb c)
    {
        var nombre = c.Nombre.Trim().ToUpper(CultureInfo.InvariantCulture);
        var t = new StringBuilder(c.Rol switch
        {
            "coach" or "coach-pareja" => "Que el/la deportista ",
            "arbitro" => "Que el/la Juez-árbitro ",
            _ => "Que ",
        }).Append(nombre);
        if (!string.IsNullOrWhiteSpace(c.Dni))
        {
            t.Append(", con DNI ").Append(c.Dni.Trim());
        }

        if (c.Licencia is { } licencia && c.Rol is "coach" or "coach-pareja" or "arbitro")
        {
            t.Append(Inv($" y licencia federativa de {(c.Rol == "arbitro" ? "juez-árbitro" : "técnico")} en vigor nº {licencia}"));
        }

        t.Append(c.Rol == "arbitro" ? ", está arbitrando" : ", participa en")
            .Append(" la actividad federada oficial de ámbito estatal denominada ");
        Actividad(t, c.Torneo, c.Temporada, c.Lugar, c.FechaInicio, c.FechaFin);
        if (c.Rol == "capitan" && !string.IsNullOrWhiteSpace(c.Equipo))
        {
            t.Append(", como capitán/a del equipo ").Append(c.Equipo.Trim());
        }
        return t.Append('.').ToString();
    }

    /// <summary>El torneo, la temporada y dónde y cuándo se juega.</summary>
    private static void Actividad(StringBuilder t, string torneo, int? temporada, string? lugar, DateOnly? inicio, DateOnly? fin)
    {
        t.Append(torneo.Trim());
        if (temporada is { } anio)
        {
            t.Append(Inv($" en la Temporada {anio}"));
        }

        var cuando = (inicio, fin) switch
        {
            ({ } a, { } b) when a == b => $"el {FechaLarga(a)}",
            ({ } a, { } b) => $"del {FechaLarga(a)} al {FechaLarga(b)}",
            ({ } a, null) => $"a partir del {FechaLarga(a)}",
            _ => null,
        };
        if (lugar is not null || cuando is not null)
        {
            t.Append(", la cual tiene previsto desarrollarse");
            if (!string.IsNullOrWhiteSpace(lugar))
            {
                t.Append(" en ").Append(lugar.Trim());
            }
            if (cuando is not null)
            {
                t.Append(lugar is null ? " " : ", ").Append(cuando);
            }
        }
    }

    private static readonly string[] Dias = ["domingo", "lunes", "martes", "miércoles", "jueves", "viernes", "sábado"];

    private static readonly string[] Meses =
        ["enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre"];

    /// <summary>«viernes, 27 de noviembre de 2026» (sin depender de la cultura del servidor).</summary>
    internal static string FechaLarga(DateOnly d) => Inv($"{Dias[(int)d.DayOfWeek]}, {d.Day} de {Meses[d.Month - 1]} de {d.Year}");

    // ---------------------------------------------------------------------------------------------------------------
    // Composición

    /// <summary>Línea base de una celda de FPDF de alto <see cref="Interlineado"/> que empieza en <paramref name="y"/> (mm).</summary>
    private static double Linea(double y) => y + (0.5 * Interlineado) + (0.3 * Tamano / K);

    /// <summary>
    /// Texto en un ancho de <paramref name="ancho"/> mm, como MultiCell de FPDF: justificado (la última línea, no) o
    /// centrado. Devuelve dónde acaba (mm).
    /// </summary>
    private static double Parrafo(StringBuilder s, string texto, double x, double y, double ancho, bool centrado = false)
    {
        var util = ancho - (2 * Margen);
        var palabras = Limpio(texto).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var lineas = new List<List<string>>();
        var actual = new List<string>();
        foreach (var p in palabras)
        {
            if (actual.Count > 0 && Ancho(string.Join(' ', actual) + " " + p) > util)
            {
                lineas.Add(actual);
                actual = [];
            }
            actual.Add(p);
        }
        if (actual.Count > 0)
        {
            lineas.Add(actual);
        }

        for (var i = 0; i < lineas.Count; i++)
        {
            var linea = string.Join(' ', lineas[i]);
            var ultima = i == lineas.Count - 1;
            var espaciado = !centrado && !ultima && lineas[i].Count > 1 ? (util - Ancho(linea)) / (lineas[i].Count - 1) : 0;
            var xTexto = centrado ? x + ((ancho - Ancho(linea)) / 2) : x + Margen;
            s.Append(Inv($"BT /F1 {Tamano} Tf {espaciado * K:0.###} Tw {xTexto * K:0.###} {(AltoPagina - Linea(y + (i * Interlineado))) * K:0.###} Td "))
                .Append(Literal(linea)).Append(" Tj ET\n");
        }
        return y + (lineas.Count * Interlineado);
    }

    private static void Imagen(StringBuilder s, string nombre, double x, double y, double ancho, double alto) =>
        s.Append(Inv($"q {ancho * K:0.###} 0 0 {alto * K:0.###} {x * K:0.###} {(AltoPagina - y - alto) * K:0.###} cm /{nombre} Do Q\n"));

    /// <summary>Ancho en mm de un texto en Helvetica de <see cref="Tamano"/> puntos.</summary>
    internal static double Ancho(string texto) => Milesimas(texto) * Tamano / 1000 / K;

    /// <summary>Ancho de un texto en Helvetica, en milésimas del cuerpo de letra.</summary>
    internal static int Milesimas(string texto)
    {
        var milesimas = 0;
        foreach (var b in WinAnsi(texto))
        {
            milesimas += AnchosHelvetica[b];
        }
        return milesimas;
    }

    /// <summary>Sin saltos de línea, tabuladores ni espacios repetidos (todo va en párrafos).</summary>
    private static string Limpio(string texto)
    {
        var t = new StringBuilder(texto.Length);
        foreach (var ch in texto.Normalize(NormalizationForm.FormC))
        {
            t.Append(char.IsControl(ch) || char.IsWhiteSpace(ch) ? ' ' : ch);
        }
        return t.ToString().Trim();
    }

    /// <summary>Texto en WinAnsi (Windows-1252); lo que no cabe, «?».</summary>
    private static byte[] WinAnsi(string texto)
    {
        var bytes = new byte[texto.Length];
        for (var i = 0; i < texto.Length; i++)
        {
            var ch = texto[i];
            bytes[i] = ch switch
            {
                < '\u0080' or (>= ' ' and <= 'ÿ') => (byte)ch,
                '€' => 0x80, '‚' => 0x82, '„' => 0x84, '…' => 0x85, 'Š' => 0x8A, 'Œ' => 0x8C, 'Ž' => 0x8E,
                '‘' => 0x91, '’' => 0x92, '“' => 0x93, '”' => 0x94, '•' => 0x95, '–' => 0x96, '—' => 0x97, '™' => 0x99,
                'š' => 0x9A, 'œ' => 0x9C, 'ž' => 0x9E, 'Ÿ' => 0x9F,
                _ => (byte)'?',
            };
        }
        return bytes;
    }

    /// <summary>Cadena literal de PDF: «(…)» con \, ( y ) escapados y el resto en WinAnsi (como \ooo si no es ASCII).</summary>
    internal static string Literal(string texto)
    {
        var s = new StringBuilder("(");
        foreach (var b in WinAnsi(Limpio(texto)))
        {
            _ = b switch
            {
                (byte)'\\' or (byte)'(' or (byte)')' => s.Append('\\').Append((char)b),
                < 0x20 or >= 0x7F => s.Append('\\').Append(Convert.ToString(b, 8).PadLeft(3, '0')),
                _ => s.Append((char)b),
            };
        }
        return s.Append(')').ToString();
    }

    private static string Inv(FormattableString f) => f.ToString(CultureInfo.InvariantCulture);

    // ---------------------------------------------------------------------------------------------------------------
    // Fichero PDF

    private static byte[] Recurso(string nombre)
    {
        using var origen = typeof(PdfCertificado).Assembly.GetManifestResourceStream("FEP.Web." + nombre)
            ?? throw new InvalidOperationException($"Falta el recurso {nombre}.");
        using var copia = new MemoryStream();
        origen.CopyTo(copia);
        return copia.ToArray();
    }

    /// <summary>Ancho, alto y componentes de color de un JPEG (de su marcador SOF).</summary>
    internal static (int Ancho, int Alto, int Componentes) Jpeg(byte[] jpeg)
    {
        var i = 2;
        while (i + 9 < jpeg.Length)
        {
            if (jpeg[i] != 0xFF)
            {
                i++;
                continue;
            }

            var marcador = jpeg[i + 1];
            if (marcador is 0xFF or 0x01 or (>= 0xD0 and <= 0xD7))
            {
                i++;
                continue;
            }

            var largo = (jpeg[i + 2] << 8) | jpeg[i + 3];
            if (marcador is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
            {
                return ((jpeg[i + 7] << 8) | jpeg[i + 8], (jpeg[i + 5] << 8) | jpeg[i + 6], jpeg[i + 9]);
            }
            i += 2 + largo;
        }
        throw new InvalidDataException("La imagen del certificado no es un JPEG válido.");
    }

    private static byte[] Documento(string contenido, byte[] cabecera, byte[] firma)
    {
        using var pdf = new MemoryStream();
        var posiciones = new List<long>();

        void Escribir(string texto) => pdf.Write(Encoding.ASCII.GetBytes(texto));

        void Objeto(string cuerpo, byte[]? flujo = null)
        {
            posiciones.Add(pdf.Position);
            Escribir(Inv($"{posiciones.Count} 0 obj\n{cuerpo}\n"));
            if (flujo is not null)
            {
                Escribir("stream\n");
                pdf.Write(flujo);
                Escribir("\nendstream\n");
            }
            Escribir("endobj\n");
        }

        void ObjetoImagen(byte[] jpeg)
        {
            var (ancho, alto, componentes) = Jpeg(jpeg);
            var color = componentes switch { 1 => "/DeviceGray", 4 => "/DeviceCMYK /Decode [1 0 1 0 1 0 1 0]", _ => "/DeviceRGB" };
            Objeto(Inv($"<< /Type /XObject /Subtype /Image /Width {ancho} /Height {alto} /ColorSpace {color} /BitsPerComponent 8 /Filter /DCTDecode /Length {jpeg.Length} >>"), jpeg);
        }

        byte[] comprimido;
        using (var destino = new MemoryStream())
        {
            using (var z = new ZLibStream(destino, CompressionLevel.Optimal, leaveOpen: true))
            {
                z.Write(Encoding.ASCII.GetBytes(contenido));
            }
            comprimido = destino.ToArray();
        }

        // Cabecera y una línea con bytes altos (marca el fichero como binario).
        Escribir("%PDF-1.4\n%");
        pdf.Write([0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n']);
        Objeto("<< /Type /Catalog /Pages 2 0 R >>");
        Objeto("<< /Type /Pages /Kids [3 0 R] /Count 1 >>");
        Objeto("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595.28 841.89] /Resources << /ProcSet [/PDF /Text /ImageB /ImageC] " +
               "/Font << /F1 4 0 R /F2 5 0 R >> /XObject << /I1 6 0 R /I2 7 0 R >> >> /Contents 8 0 R >>");
        Objeto("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
        Objeto("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
        ObjetoImagen(cabecera);
        ObjetoImagen(firma);
        Objeto(Inv($"<< /Filter /FlateDecode /Length {comprimido.Length} >>"), comprimido);
        Objeto($"<< /Title {Literal("Certificado de participación")} /Author {Literal("Federación Española de Pádel")} >>");

        var xref = pdf.Position;
        var tabla = new StringBuilder(Inv($"xref\n0 {posiciones.Count + 1}\n0000000000 65535 f \n"));
        foreach (var p in posiciones)
        {
            tabla.Append(Inv($"{p:0000000000} 00000 n \n"));
        }
        tabla.Append(Inv($"trailer\n<< /Size {posiciones.Count + 1} /Root 1 0 R /Info 9 0 R >>\nstartxref\n{xref}\n%%EOF\n"));
        Escribir(tabla.ToString());
        return pdf.ToArray();
    }

    /// <summary>Anchos de Helvetica (milésimas del cuerpo) por byte WinAnsi, de su AFM (los mismos que usa FPDF).</summary>
    private static readonly int[] AnchosHelvetica =
    [
        278, 278, 278, 278, 278, 278, 278, 278, 278, 278, 278, 278, 278, 278, 278, 278,
        278, 278, 278, 278, 278, 278, 278, 278, 278, 278, 278, 278, 278, 278, 278, 278,
        278, 278, 355, 556, 556, 889, 667, 191, 333, 333, 389, 584, 278, 333, 278, 278,
        556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 278, 278, 584, 584, 584, 556,
        1015, 667, 667, 722, 722, 667, 611, 778, 722, 278, 500, 667, 556, 833, 722, 778,
        667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 278, 278, 278, 469, 556,
        333, 556, 556, 500, 556, 556, 278, 556, 556, 222, 222, 500, 222, 833, 556, 556,
        556, 556, 333, 500, 278, 556, 500, 722, 500, 500, 500, 334, 260, 334, 584, 350,
        556, 350, 222, 556, 333, 1000, 556, 556, 333, 1000, 667, 333, 1000, 350, 611, 350,
        350, 222, 222, 333, 333, 350, 556, 1000, 333, 1000, 500, 333, 944, 350, 500, 667,
        278, 333, 556, 556, 556, 556, 260, 556, 333, 737, 370, 556, 584, 333, 737, 333,
        400, 584, 333, 333, 333, 556, 537, 278, 333, 333, 365, 556, 834, 834, 834, 611,
        667, 667, 667, 667, 667, 667, 1000, 722, 667, 667, 667, 667, 278, 278, 278, 278,
        722, 722, 778, 778, 778, 778, 778, 584, 778, 722, 722, 722, 722, 667, 667, 611,
        556, 556, 556, 556, 556, 556, 889, 500, 556, 556, 556, 556, 278, 278, 278, 278,
        556, 556, 556, 556, 556, 556, 556, 584, 611, 556, 556, 556, 556, 500, 556, 500,
    ];
}
