using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using FEP.Web.Certificados;

namespace FEP.Web.Licencias;

/// <summary>
/// Carné de la licencia de jugador en PDF: un A4 con la tarjeta de la app móvil (app_fep, widgets/carne_digital.dart),
/// con sus medidas y colores (app/theme.dart). Aquí no hay dorso: la foto y los datos de detrás van también delante.
/// Se compone en memoria y no se guarda en ningún sitio.
/// </summary>
internal static class PdfCarne
{
    // La tarjeta se dibuja en las unidades de la app, desde arriba a la izquierda, y se amplía a 160 mm de ancho.
    private const double W = 360;
    private const double H = 227;
    private const double K = 160 * 72 / 25.4 / W;
    private const double AnchoPagina = 595.28;
    private const double X = (AnchoPagina - (W * K)) / 2;

    private const string Blanco = "1 1 1";
    private const string Claro = "0.725 0.765 0.827";       // B9C3D3
    private const string Etiqueta = "0.549 0.604 0.690";    // 8C9AB0
    private const string Rojo = "0.839 0.157 0.208";        // D62835
    private const string RojoVivo = "1 0.278 0.341";        // FF4757
    private const string Verde = "0.290 0.871 0.502";       // 4ADE80
    private const string Gris = "0.420 0.447 0.502";        // 6B7280

    private static readonly string[] Meses = ["ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sept", "oct", "nov", "dic"];

    private static readonly string[] Aviso =
    [
        "La Federación Española de Pádel no se hace responsable del uso indebido de esta licencia.",
        "El/la titular de la licencia deberá presentar, siempre y cuando se requiera, el DNI o documento acreditativo.",
        "C/ Francisco Silvela 36 · 28028 Madrid · 91 510 34 00 · info@padelfederacion.es · www.padelfederacion.es",
    ];

    private static readonly Lazy<(int Ancho, int Alto, byte[] Color, byte[] Alfa)> Logo = new(() => Png(Recurso("logo-carne.png")));

    /// <summary>Compone el carné; sin <paramref name="foto"/>, con la imagen de «Foto no disponible».</summary>
    public static byte[] Crear(FichaLicenciaWeb f, byte[]? foto)
    {
        foto ??= Recurso("sin-foto.jpg");
        var s = new StringBuilder();

        Tarjeta(s, 495, () => Cara(s, f, foto));

        var y = 462.0;
        foreach (var linea in Aviso)
        {
            s.Append(Inv($"BT {Gris} rg /F1 8 Tf {(AnchoPagina - Ancho(linea, 8, negrita: false)) / 2:0.###} {y:0.###} Td "))
                .Append(PdfCertificado.Literal(linea)).Append(" Tj ET\n");
            y -= 13;
        }
        return Documento(s.ToString(), foto);
    }

    /// <summary>La cara de la tarjeta. Los datos se colocan desde abajo, como en la app: el nombre puede ocupar una o dos líneas.</summary>
    private static void Cara(StringBuilder s, FichaLicenciaWeb f, byte[] foto)
    {
        const double Columna = 220;      // hasta la foto
        var d = f.Datos;
        var l = f.Jugador;

        Circulo(s, 310, 40, 110, Rojo, "G85");
        Circulo(s, 275, 115, 45, RojoVivo, "G35");
        Circulo(s, 50, 227, 90, Blanco, "G04");

        var alto = 32.0;
        Imagen(s, "I1", 20, 13, alto * Logo.Value.Ancho / Logo.Value.Alto, alto);

        var temporada = Inv($"LICENCIA {f.Anio}");
        var ancho = Ancho(temporada, 10.5, negrita: true, 1.2) + 20;
        Redondeado(s, W - 18 - ancho, 18, ancho, 24, 12);
        s.Append(Inv($"q /G16 gs {Blanco} rg {Blanco} RG 1 w B Q\n"));
        Texto(s, temporada, W - 18 - ancho + 10, 33.7, 10.5, espacio: 1.2);

        Foto(s, foto, 252, 54, 90, 120);

        var nombre = Capitaliza($"{d.Nombre} {d.Apellido1} {d.Apellido2}");
        var cuerpo = 15.5;
        while (cuerpo > 8 && Lineas(nombre, cuerpo, Columna) is var ls && (ls.Count > 2 || ls.Exists(t => Ancho(t, cuerpo, negrita: true) > Columna)))
        {
            cuerpo -= 0.5;
        }
        var lineas = Lineas(nombre, cuerpo, Columna);
        var y = 108.0 - ((lineas.Count - 1) * (cuerpo + 2));
        Texto(s, Espaciado(f.Carne.Licencia), 20, y - 22, 21, espacio: 3);
        foreach (var linea in lineas)
        {
            Texto(s, linea, 20, y, cuerpo);
            y += cuerpo + 2;
        }
        Ajustado(s, string.Join(" · ", new[] { "Jugador/a", l?.Categoria }.Where(t => !string.IsNullOrWhiteSpace(t))), 20, 125, 11.5, Columna, negrita: false, Claro);
        Ajustado(s, Capitaliza(l?.ClubAutonomico), 20, 139, 11.5, Columna, negrita: false, Claro);

        Dato(s, "FEDERACIÓN", Capitaliza(l?.Federacion), 20, 160, Columna);
        Dato(s, "VÁLIDA HASTA", f.Carne.ValidoHasta is { } v ? Inv($"{v.Day} {Meses[v.Month - 1]} {v.Year}") : "", 20, 194, 110);
        Circulo(s, 143.5, 204.8, 3.5, Verde);
        Dato(s, "ESTADO", "Activa", 140, 194, 90, sangria: 12);      // solo hay carné con la licencia de este año tramitada
        Dato(s, "FED. EXPIDE", Capitaliza(f.Carne.Expide), 252, 194, 90);
    }

    /// <summary>La foto entera en un marco blanco a su medida, centrada en el hueco.</summary>
    private static void Foto(StringBuilder s, byte[] foto, double x, double y, double ancho, double alto)
    {
        var (fotoAncho, fotoAlto, _) = PdfCertificado.Jpeg(foto);
        var escala = Math.Min((ancho - 8) / fotoAncho, (alto - 8) / fotoAlto);
        var (w, h) = (fotoAncho * escala, fotoAlto * escala);
        (x, y) = (x + ((ancho - w) / 2), y + ((alto - h) / 2));
        Redondeado(s, x - 4, y - 4, w + 8, h + 8, 12);
        s.Append(Inv($"{Blanco} rg f\n"));
        s.Append("q\n");
        Redondeado(s, x, y, w, h, Math.Min(8, w / 2));
        s.Append("W n\n");
        Imagen(s, "I2", x, y, w, h);
        s.Append("Q\n");
    }

    /// <summary>Recorta la tarjeta con sus esquinas redondeadas, pinta el degradado y dibuja dentro.</summary>
    private static void Tarjeta(StringBuilder s, double y, Action dibujar)
    {
        s.Append(Inv($"q {K:0.#####} 0 0 {K:0.#####} {X:0.###} {y:0.###} cm\n"));
        Redondeado(s, 0, 0, W, H, 26);
        s.Append("W n /S1 sh\n");
        dibujar();
        s.Append("Q\n");
    }

    /// <summary>Etiqueta y debajo su valor.</summary>
    private static void Dato(StringBuilder s, string etiqueta, string valor, double x, double y, double ancho, double sangria = 0)
    {
        Texto(s, etiqueta, x, y, 9.5, color: Etiqueta, espacio: 1.1);
        Ajustado(s, valor.Length == 0 ? "—" : valor, x + sangria, y + 15, 12.5, ancho - sangria);
    }

    /// <summary>En una línea; si no cabe, con la letra más pequeña (un carné no puede recortar el nombre).</summary>
    private static void Ajustado(StringBuilder s, string texto, double x, double y, double cuerpo, double ancho, bool negrita = true, string color = Blanco) =>
        Texto(s, texto, x, y, Math.Min(cuerpo, cuerpo * ancho / Math.Max(1, Ancho(texto, cuerpo, negrita))), negrita, color);

    private static void Texto(StringBuilder s, string texto, double x, double y, double cuerpo, bool negrita = true, string color = Blanco, double espacio = 0) =>
        s.Append(Inv($"BT {color} rg /{(negrita ? "F2" : "F1")} {cuerpo:0.###} Tf {espacio:0.###} Tc {x:0.###} {H - y:0.###} Td "))
            .Append(PdfCertificado.Literal(texto)).Append(" Tj ET\n");

    private static List<string> Lineas(string texto, double cuerpo, double ancho)
    {
        var lineas = new List<string>();
        foreach (var palabra in texto.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (lineas.Count > 0 && Ancho($"{lineas[^1]} {palabra}", cuerpo, negrita: true) <= ancho)
            {
                lineas[^1] += " " + palabra;
            }
            else
            {
                lineas.Add(palabra);
            }
        }
        return lineas;
    }

    /// <summary>Ancho del texto; en negrita, el de la normal con un 9 % más (Helvetica-Bold no pasa de ahí de media).</summary>
    private static double Ancho(string texto, double cuerpo, bool negrita, double espacio = 0) =>
        (PdfCertificado.Milesimas(texto) * cuerpo / 1000 * (negrita ? 1.09 : 1)) + (texto.Length * espacio);

    /// <summary>«990201» → «990 201».</summary>
    private static string Espaciado(int? numero) =>
        string.Join(' ', (numero?.ToString(CultureInfo.InvariantCulture) ?? "").Chunk(3).Select(t => new string(t)));

    /// <summary>«MARÍA DE LA O» → «María de la O».</summary>
    private static string Capitaliza(string? texto)
    {
        var palabras = (texto ?? "").ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', palabras.Select((p, n) => n > 0 && p is "de" or "del" or "la" or "las" or "los" or "y"
            ? p
            : string.Concat(p.Select((c, i) => i == 0 || !char.IsLetter(p[i - 1]) ? char.ToUpperInvariant(c) : c))))
            .Replace(" la Rioja", " La Rioja", StringComparison.Ordinal);
    }

    private static void Redondeado(StringBuilder s, double x, double y, double ancho, double alto, double r)
    {
        var (izq, der, aba, arr, c) = (x, x + ancho, H - y - alto, H - y, r * 0.4477);
        s.Append(Inv($"{izq + r:0.###} {aba:0.###} m {der - r:0.###} {aba:0.###} l {der - c:0.###} {aba:0.###} {der:0.###} {aba + c:0.###} {der:0.###} {aba + r:0.###} c "))
            .Append(Inv($"{der:0.###} {arr - r:0.###} l {der:0.###} {arr - c:0.###} {der - c:0.###} {arr:0.###} {der - r:0.###} {arr:0.###} c "))
            .Append(Inv($"{izq + r:0.###} {arr:0.###} l {izq + c:0.###} {arr:0.###} {izq:0.###} {arr - c:0.###} {izq:0.###} {arr - r:0.###} c "))
            .Append(Inv($"{izq:0.###} {aba + r:0.###} l {izq:0.###} {aba + c:0.###} {izq + c:0.###} {aba:0.###} {izq + r:0.###} {aba:0.###} c h\n"));
    }

    private static void Circulo(StringBuilder s, double cx, double cy, double r, string color, string? opacidad = null)
    {
        s.Append("q ").Append(opacidad is null ? "" : $"/{opacidad} gs ").Append(color).Append(" rg\n");
        Redondeado(s, cx - r, cy - r, 2 * r, 2 * r, r);
        s.Append("f Q\n");
    }

    private static void Imagen(StringBuilder s, string nombre, double x, double y, double ancho, double alto) =>
        s.Append(Inv($"q {ancho:0.###} 0 0 {alto:0.###} {x:0.###} {H - y - alto:0.###} cm /{nombre} Do Q\n"));

    private static string Inv(FormattableString f) => f.ToString(CultureInfo.InvariantCulture);

    private static byte[] Recurso(string nombre)
    {
        using var origen = typeof(PdfCarne).Assembly.GetManifestResourceStream("FEP.Web." + nombre)
            ?? throw new InvalidOperationException($"Falta el recurso {nombre}.");
        using var copia = new MemoryStream();
        origen.CopyTo(copia);
        return copia.ToArray();
    }

    /// <summary>
    /// Color y transparencia del logo, cada uno por su lado y comprimidos, que es como los pide un PDF. Solo para PNG de 8 bits RGBA
    /// sin entrelazar, como el de la app.
    /// </summary>
    private static (int Ancho, int Alto, byte[] Color, byte[] Alfa) Png(byte[] png)
    {
        var ancho = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16));
        var alto = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20));
        if (png[24] != 8 || png[25] != 6 || png[28] != 0)
        {
            throw new InvalidDataException("El logo del carné tiene que ser un PNG de 8 bits RGBA sin entrelazar.");
        }

        using var datos = new MemoryStream();
        for (var i = 8; i < png.Length;)
        {
            var largo = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(i));
            if (png.AsSpan(i + 4, 4).SequenceEqual("IDAT"u8))
            {
                datos.Write(png, i + 8, largo);
            }
            i += largo + 12;
        }
        datos.Position = 0;

        var (color, alfa) = (new byte[ancho * alto * 3], new byte[ancho * alto]);
        var (fila, previa) = (new byte[ancho * 4], new byte[ancho * 4]);
        using var z = new ZLibStream(datos, CompressionMode.Decompress);
        for (var y = 0; y < alto; y++)
        {
            var filtro = z.ReadByte();
            z.ReadExactly(fila);
            for (var i = 0; i < fila.Length; i++)
            {
                int a = i < 4 ? 0 : fila[i - 4], b = previa[i], c = i < 4 ? 0 : previa[i - 4];
                fila[i] += (byte)(filtro switch { 1 => a, 2 => b, 3 => (a + b) / 2, 4 => Paeth(a, b, c), _ => 0 });
            }
            for (var x = 0; x < ancho; x++)
            {
                fila.AsSpan(x * 4, 3).CopyTo(color.AsSpan(((y * ancho) + x) * 3));
                alfa[(y * ancho) + x] = fila[(x * 4) + 3];
            }
            (fila, previa) = (previa, fila);
        }
        return (ancho, alto, Comprimir(color), Comprimir(alfa));

        static int Paeth(int a, int b, int c)
        {
            var (pa, pb, pc) = (Math.Abs(b - c), Math.Abs(a - c), Math.Abs(a + b - (2 * c)));
            return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
        }
    }

    private static byte[] Comprimir(byte[] datos)
    {
        using var destino = new MemoryStream();
        using (var z = new ZLibStream(destino, CompressionLevel.Optimal, leaveOpen: true))
        {
            z.Write(datos);
        }
        return destino.ToArray();
    }

    private static byte[] Documento(string contenido, byte[] foto)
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

        void ObjetoImagen(int ancho, int alto, string color, string filtro, byte[] datos, string extra = "") =>
            Objeto(Inv($"<< /Type /XObject /Subtype /Image /Width {ancho} /Height {alto} /ColorSpace {color} /BitsPerComponent 8 /Filter /{filtro} /Length {datos.Length}{extra} >>"), datos);

        var comprimido = Comprimir(Encoding.ASCII.GetBytes(contenido));
        var logo = Logo.Value;
        var (anchoFoto, altoFoto, componentes) = PdfCertificado.Jpeg(foto);

        Escribir("%PDF-1.4\n%");
        pdf.Write([0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n']);
        Objeto("<< /Type /Catalog /Pages 2 0 R /Lang (es-ES) >>");
        Objeto("<< /Type /Pages /Kids [3 0 R] /Count 1 >>");
        Objeto("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595.28 841.89] /Group << /S /Transparency /CS /DeviceRGB >> " +
               "/Resources << /ProcSet [/PDF /Text /ImageB /ImageC] /Font << /F1 4 0 R /F2 5 0 R >> /XObject << /I1 6 0 R /I2 8 0 R >> " +
               "/Shading << /S1 9 0 R >> /ExtGState << /G85 << /ca 0.85 >> /G35 << /ca 0.35 >> /G04 << /ca 0.04 >> /G16 << /ca 0.16 /CA 0.25 >> >> >> " +
               "/Contents 10 0 R >>");
        Objeto("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
        Objeto("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
        ObjetoImagen(logo.Ancho, logo.Alto, "/DeviceRGB", "FlateDecode", logo.Color, " /SMask 7 0 R");
        ObjetoImagen(logo.Ancho, logo.Alto, "/DeviceGray", "FlateDecode", logo.Alfa);
        ObjetoImagen(anchoFoto, altoFoto, componentes switch { 1 => "/DeviceGray", 4 => "/DeviceCMYK /Decode [1 0 1 0 1 0 1 0]", _ => "/DeviceRGB" }, "DCTDecode", foto);
        // Degradado de la tarjeta: 0A1220 → 111B2B → 1B2A44, de arriba a la izquierda a abajo a la derecha
        Objeto(Inv($"<< /ShadingType 2 /ColorSpace /DeviceRGB /Coords [0 {H} {W} 0] /Extend [true true] /Function << /FunctionType 3 /Domain [0 1] /Bounds [0.5] /Encode [0 1 0 1] /Functions [") +
               "<< /FunctionType 2 /Domain [0 1] /N 1 /C0 [0.039 0.071 0.125] /C1 [0.067 0.106 0.169] >> " +
               "<< /FunctionType 2 /Domain [0 1] /N 1 /C0 [0.067 0.106 0.169] /C1 [0.106 0.165 0.267] >>] >> >>");
        Objeto(Inv($"<< /Filter /FlateDecode /Length {comprimido.Length} >>"), comprimido);
        Objeto($"<< /Title {PdfCertificado.Literal("Carné de jugador")} /Author {PdfCertificado.Literal("Federación Española de Pádel")} >>");

        var xref = pdf.Position;
        var tabla = new StringBuilder(Inv($"xref\n0 {posiciones.Count + 1}\n0000000000 65535 f \n"));
        foreach (var p in posiciones)
        {
            tabla.Append(Inv($"{p:0000000000} 00000 n \n"));
        }
        tabla.Append(Inv($"trailer\n<< /Size {posiciones.Count + 1} /Root 1 0 R /Info 11 0 R >>\nstartxref\n{xref}\n%%EOF\n"));
        Escribir(tabla.ToString());
        return pdf.ToArray();
    }
}
