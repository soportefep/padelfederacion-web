using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace FEP.Web.Competicion;

/// <summary>
/// Estilo de una celda de <see cref="HojaExcel"/>. El valor es el índice del estilo en <c>styles.xml</c>, copiado del
/// listado de inscritos que hizo la federación a mano (recuadro del logo, títulos, cabecera gris y tabla con bordes).
/// </summary>
public enum EstiloCelda
{
    Normal = 0,
    /// <summary>Número con separador de miles, sin borde.</summary>
    Numero = 1,
    /// <summary>Texto normal (línea de club, comunidad, capitán/a).</summary>
    Texto = 2,
    MarcoArribaIzq = 3,
    MarcoArriba = 4,
    MarcoArribaDer = 5,
    MarcoIzq = 6,
    MarcoCentro = 7,
    MarcoDer = 8,
    MarcoAbajoIzq = 9,
    MarcoAbajo = 10,
    MarcoAbajoDer = 11,
    /// <summary>Negrita de 14 puntos.</summary>
    Grande = 12,
    /// <summary>Categoría: negrita de 14 puntos, centrada.</summary>
    Categoria = 13,
    /// <summary>Título del listado: negrita de 14 puntos, centrada, debajo del recuadro del logo (si no cabe, se reduce).</summary>
    Titulo = 14,
    /// <summary>Número de la tabla (con miles), con borde fino.</summary>
    NumeroTabla = 15,
    /// <summary>Texto de la tabla, con borde fino.</summary>
    TextoTabla = 16,
    /// <summary>Número de la primera fila de la tabla (sin borde arriba: lo pone la cabecera).</summary>
    NumeroTablaPrimera = 17,
    /// <summary>Texto de la primera fila de la tabla.</summary>
    TextoTablaPrimera = 18,
    /// <summary>Cabecera de la tabla (negrita sobre gris): primera columna.</summary>
    CabeceraIzq = 19,
    Cabecera = 20,
    /// <summary>Cabecera de la tabla: última columna.</summary>
    CabeceraDer = 21,
    /// <summary>Nombre del equipo: negrita, centrado.</summary>
    Equipo = 22,
}

/// <summary>Celda: texto o número, con su estilo. Un número con estilo <see cref="EstiloCelda.Normal"/> sale con miles.</summary>
public readonly record struct Celda(string? Texto, decimal? Numero = null, EstiloCelda Estilo = EstiloCelda.Normal)
{
    public static implicit operator Celda(string? texto) => new(texto);

    public static Celda Vacia(EstiloCelda estilo) => new(null, null, estilo);
}

/// <summary>
/// Libro de Excel (.xlsx) de una sola hoja, escrito a mano (OpenXML mínimo, sin dependencias): filas de celdas de texto o
/// número que empiezan en <paramref name="primeraColumna"/>, celdas combinadas y, si se quiere, una imagen (el logo).
/// </summary>
/// <param name="primeraColumna">Columna de la primera celda de cada fila, desde 0 (2 = C).</param>
/// <param name="anchos">Ancho de cada columna desde <paramref name="primeraColumna"/>, en caracteres.</param>
public sealed class HojaExcel(string nombreHoja, int primeraColumna, params double[] anchos)
{
    /// <summary>Alto por defecto de una fila, en píxeles (14,4 puntos).</summary>
    public const double AltoFilaPx = 19.2;

    private const long EmuPorPx = 9525;

    private readonly List<IReadOnlyList<Celda>> filas = [];
    private readonly List<string> combinadas = [];
    private (byte[] Png, int Fila, int Columna, long OffX, long OffY, long Ancho, long Alto)? imagen;

    /// <summary>Número de la fila siguiente (desde 1).</summary>
    public int Siguiente => filas.Count + 1;

    /// <summary>Añade una fila y devuelve su número (desde 1).</summary>
    public int Fila(params Celda[] celdas)
    {
        filas.Add(celdas);
        return filas.Count;
    }

    public void Vacia() => filas.Add([]);

    /// <summary>Combina, en la fila <paramref name="fila"/>, las columnas <paramref name="desde"/> a <paramref name="hasta"/> (relativas a la primera).</summary>
    public void Combinar(int fila, int desde, int hasta) => Combinar(fila, desde, fila, hasta);

    public void Combinar(int filaDesde, int desde, int filaHasta, int hasta) =>
        combinadas.Add($"{Ref(filaDesde, desde)}:{Ref(filaHasta, hasta)}");

    /// <summary>Ancho en píxeles de la columna <paramref name="columna"/> (relativa a la primera), como lo pinta Excel con Calibri 11.</summary>
    public double AnchoPx(int columna) => Math.Truncate((columna < anchos.Length ? anchos[columna] : 10.78) * 7 + 5);

    /// <summary>
    /// Pone una imagen PNG centrada en el rectángulo de las filas <paramref name="filaDesde"/> a <paramref name="filaHasta"/>
    /// y las columnas <paramref name="desde"/> a <paramref name="hasta"/>, con <paramref name="altoPx"/> de alto.
    /// </summary>
    public void Imagen(byte[] png, int anchoImagen, int altoImagen, int filaDesde, int filaHasta, int desde, int hasta, double altoPx)
    {
        var anchoPx = altoPx * anchoImagen / altoImagen;
        var cajaAncho = Enumerable.Range(desde, hasta - desde + 1).Sum(AnchoPx);
        var cajaAlto = (filaHasta - filaDesde + 1) * AltoFilaPx;
        // Esquina: columna y fila donde cae, y lo que se mete en ellas.
        var x = Math.Max(0, (cajaAncho - anchoPx) / 2);
        var col = desde;
        while (col < hasta && x >= AnchoPx(col))
        {
            x -= AnchoPx(col++);
        }
        var y = Math.Max(0, (cajaAlto - altoPx) / 2);
        var fila = filaDesde;
        while (fila < filaHasta && y >= AltoFilaPx)
        {
            y -= AltoFilaPx;
            fila++;
        }
        imagen = (png, fila - 1, primeraColumna + col, (long)(x * EmuPorPx), (long)(y * EmuPorPx), (long)(anchoPx * EmuPorPx), (long)(altoPx * EmuPorPx));
    }

    public byte[] Bytes()
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var conImagen = imagen is not null;
            Escribir(zip, "[Content_Types].xml", $"""
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Default Extension="png" ContentType="image/png"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/><Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>{(conImagen ? """<Override PartName="/xl/drawings/drawing1.xml" ContentType="application/vnd.openxmlformats-officedocument.drawing+xml"/>""" : "")}</Types>
                """);
            Escribir(zip, "_rels/.rels", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>
                """);
            Escribir(zip, "xl/workbook.xml", $"""
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="{Xml(NombreHoja(nombreHoja))}" sheetId="1" r:id="rId1"/></sheets></workbook>
                """);
            Escribir(zip, "xl/_rels/workbook.xml.rels", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/><Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/></Relationships>
                """);
            Escribir(zip, "xl/styles.xml", Estilos);
            Escribir(zip, "xl/worksheets/sheet1.xml", Hoja());
            if (imagen is { } img)
            {
                Escribir(zip, "xl/worksheets/_rels/sheet1.xml.rels", """
                    <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                    <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/drawing" Target="../drawings/drawing1.xml"/></Relationships>
                    """);
                Escribir(zip, "xl/drawings/_rels/drawing1.xml.rels", """
                    <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                    <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/image" Target="../media/image1.png"/></Relationships>
                    """);
                Escribir(zip, "xl/drawings/drawing1.xml", string.Create(CultureInfo.InvariantCulture, $"""
                    <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                    <xdr:wsDr xmlns:xdr="http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing" xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><xdr:oneCellAnchor><xdr:from><xdr:col>{img.Columna}</xdr:col><xdr:colOff>{img.OffX}</xdr:colOff><xdr:row>{img.Fila}</xdr:row><xdr:rowOff>{img.OffY}</xdr:rowOff></xdr:from><xdr:ext cx="{img.Ancho}" cy="{img.Alto}"/><xdr:pic><xdr:nvPicPr><xdr:cNvPr id="2" name="Logo"/><xdr:cNvPicPr><a:picLocks noChangeAspect="1"/></xdr:cNvPicPr></xdr:nvPicPr><xdr:blipFill><a:blip r:embed="rId1"/><a:stretch><a:fillRect/></a:stretch></xdr:blipFill><xdr:spPr><a:xfrm><a:off x="0" y="0"/><a:ext cx="{img.Ancho}" cy="{img.Alto}"/></a:xfrm><a:prstGeom prst="rect"><a:avLst/></a:prstGeom></xdr:spPr></xdr:pic><xdr:clientData/></xdr:oneCellAnchor></xdr:wsDr>
                    """));
                using var s = zip.CreateEntry("xl/media/image1.png", CompressionLevel.NoCompression).Open();
                s.Write(img.Png);
            }
        }
        return ms.ToArray();
    }

    private string Hoja()
    {
        var sb = new StringBuilder();
        sb.Append("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?>""");
        sb.Append("""<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">""");
        sb.Append("""<sheetViews><sheetView tabSelected="1" zoomScale="115" zoomScaleNormal="115" workbookViewId="0"/></sheetViews>""");
        sb.Append("""<sheetFormatPr baseColWidth="10" defaultRowHeight="14.4"/>""");
        if (anchos.Length > 0)
        {
            sb.Append("<cols>");
            for (var i = 0; i < anchos.Length; i++)
            {
                var n = primeraColumna + i + 1;
                sb.Append(CultureInfo.InvariantCulture, $"""<col min="{n}" max="{n}" width="{anchos[i]}" customWidth="1"/>""");
            }
            sb.Append("</cols>");
        }
        sb.Append("<sheetData>");
        for (var f = 0; f < filas.Count; f++)
        {
            if (filas[f].Count == 0)
            {
                continue;
            }
            sb.Append(CultureInfo.InvariantCulture, $"""<row r="{f + 1}">""");
            for (var c = 0; c < filas[f].Count; c++)
            {
                var celda = filas[f][c];
                var refe = Ref(f + 1, c);
                var s = (int)celda.Estilo;
                if (celda.Numero is { } n)
                {
                    sb.Append(CultureInfo.InvariantCulture, $"""<c r="{refe}" s="{(s == 0 ? (int)EstiloCelda.Numero : s)}"><v>{n.ToString(CultureInfo.InvariantCulture)}</v></c>""");
                }
                else if (!string.IsNullOrEmpty(celda.Texto))
                {
                    sb.Append(CultureInfo.InvariantCulture, $"""<c r="{refe}" s="{s}" t="inlineStr"><is><t xml:space="preserve">{Xml(celda.Texto)}</t></is></c>""");
                }
                else if (s != 0)
                {
                    sb.Append(CultureInfo.InvariantCulture, $"""<c r="{refe}" s="{s}"/>""");
                }
            }
            sb.Append("</row>");
        }
        sb.Append("</sheetData>");
        if (combinadas.Count > 0)
        {
            sb.Append(CultureInfo.InvariantCulture, $"""<mergeCells count="{combinadas.Count}">""");
            foreach (var m in combinadas)
            {
                sb.Append(CultureInfo.InvariantCulture, $"""<mergeCell ref="{m}"/>""");
            }
            sb.Append("</mergeCells>");
        }
        sb.Append("""<pageMargins left="0.7" right="0.7" top="0.75" bottom="0.75" header="0.3" footer="0.3"/>""");
        if (imagen is not null)
        {
            sb.Append("""<drawing r:id="rId1"/>""");
        }
        sb.Append("</worksheet>");
        return sb.ToString();
    }

    private string Ref(int fila, int columna) => Columna(primeraColumna + columna) + fila.ToString(CultureInfo.InvariantCulture);

    private static string Columna(int i) => i < 26 ? ((char)('A' + i)).ToString() : Columna(i / 26 - 1) + (char)('A' + i % 26);

    /// <summary>Texto para XML, sin los caracteres de control que Excel no admite.</summary>
    private static string Xml(string s) =>
        SecurityElement.Escape(new string([.. s.Where(ch => ch is '\t' or '\n' or '\r' || !char.IsControl(ch))]));

    /// <summary>Nombre de hoja válido: sin <c>[]:*?/\</c> y de 31 caracteres como mucho.</summary>
    private static string NombreHoja(string s)
    {
        var limpio = new string([.. s.Where(ch => "[]:*?/\\".IndexOf(ch) < 0)]).Trim();
        return limpio.Length == 0 ? "Hoja1" : limpio[..Math.Min(31, limpio.Length)];
    }

    private static void Escribir(ZipArchive zip, string ruta, string contenido)
    {
        using var w = new StreamWriter(zip.CreateEntry(ruta, CompressionLevel.Fastest).Open(), new UTF8Encoding(false));
        w.Write(contenido.Trim());
    }

    /// <summary>Los estilos del listado de la federación, en el orden de <see cref="EstiloCelda"/>.</summary>
    private const string Estilos = """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><fonts count="3"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="14"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font></fonts><fills count="3"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill><fill><patternFill patternType="solid"><fgColor rgb="FFDDDDDD"/><bgColor indexed="64"/></patternFill></fill></fills><borders count="14"><border><left/><right/><top/><bottom/><diagonal/></border><border><left style="medium"><color indexed="64"/></left><right/><top style="medium"><color indexed="64"/></top><bottom/><diagonal/></border><border><left/><right/><top style="medium"><color indexed="64"/></top><bottom/><diagonal/></border><border><left/><right style="medium"><color indexed="64"/></right><top style="medium"><color indexed="64"/></top><bottom/><diagonal/></border><border><left style="medium"><color indexed="64"/></left><right/><top/><bottom/><diagonal/></border><border><left/><right style="medium"><color indexed="64"/></right><top/><bottom/><diagonal/></border><border><left style="medium"><color indexed="64"/></left><right/><top/><bottom style="medium"><color indexed="64"/></bottom><diagonal/></border><border><left/><right/><top/><bottom style="medium"><color indexed="64"/></bottom><diagonal/></border><border><left/><right style="medium"><color indexed="64"/></right><top/><bottom style="medium"><color indexed="64"/></bottom><diagonal/></border><border><left style="thin"><color indexed="64"/></left><right style="thin"><color indexed="64"/></right><top style="thin"><color indexed="64"/></top><bottom style="thin"><color indexed="64"/></bottom><diagonal/></border><border><left style="thin"><color indexed="64"/></left><right style="thin"><color indexed="64"/></right><top/><bottom style="thin"><color indexed="64"/></bottom><diagonal/></border><border><left style="medium"><color indexed="64"/></left><right style="thin"><color indexed="64"/></right><top style="medium"><color indexed="64"/></top><bottom style="medium"><color indexed="64"/></bottom><diagonal/></border><border><left style="thin"><color indexed="64"/></left><right style="thin"><color indexed="64"/></right><top style="medium"><color indexed="64"/></top><bottom style="medium"><color indexed="64"/></bottom><diagonal/></border><border><left style="thin"><color indexed="64"/></left><right style="medium"><color indexed="64"/></right><top style="medium"><color indexed="64"/></top><bottom style="medium"><color indexed="64"/></bottom><diagonal/></border></borders><cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs><cellXfs count="23"><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/><xf numFmtId="3" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0" applyAlignment="1"/><xf numFmtId="0" fontId="0" fillId="0" borderId="1" xfId="0" applyBorder="1" applyAlignment="1"><alignment horizontal="center"/></xf><xf numFmtId="0" fontId="0" fillId="0" borderId="2" xfId="0" applyBorder="1" applyAlignment="1"><alignment horizontal="center"/></xf><xf numFmtId="0" fontId="0" fillId="0" borderId="3" xfId="0" applyBorder="1" applyAlignment="1"><alignment horizontal="center"/></xf><xf numFmtId="0" fontId="0" fillId="0" borderId="4" xfId="0" applyBorder="1" applyAlignment="1"><alignment horizontal="center"/></xf><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0" applyBorder="1" applyAlignment="1"><alignment horizontal="center"/></xf><xf numFmtId="0" fontId="0" fillId="0" borderId="5" xfId="0" applyBorder="1" applyAlignment="1"><alignment horizontal="center"/></xf><xf numFmtId="0" fontId="0" fillId="0" borderId="6" xfId="0" applyBorder="1" applyAlignment="1"><alignment horizontal="center"/></xf><xf numFmtId="0" fontId="0" fillId="0" borderId="7" xfId="0" applyBorder="1" applyAlignment="1"><alignment horizontal="center"/></xf><xf numFmtId="0" fontId="0" fillId="0" borderId="8" xfId="0" applyBorder="1" applyAlignment="1"><alignment horizontal="center"/></xf><xf numFmtId="0" fontId="1" fillId="0" borderId="0" xfId="0" applyFont="1" applyAlignment="1"/><xf numFmtId="0" fontId="1" fillId="0" borderId="0" xfId="0" applyFont="1" applyAlignment="1"><alignment horizontal="center"/></xf><xf numFmtId="0" fontId="1" fillId="0" borderId="2" xfId="0" applyFont="1" applyBorder="1" applyAlignment="1"><alignment horizontal="center" shrinkToFit="1"/></xf><xf numFmtId="3" fontId="0" fillId="0" borderId="9" xfId="0" applyNumberFormat="1" applyBorder="1"/><xf numFmtId="0" fontId="0" fillId="0" borderId="9" xfId="0" applyBorder="1"/><xf numFmtId="3" fontId="0" fillId="0" borderId="10" xfId="0" applyNumberFormat="1" applyBorder="1"/><xf numFmtId="0" fontId="0" fillId="0" borderId="10" xfId="0" applyBorder="1"/><xf numFmtId="0" fontId="2" fillId="2" borderId="11" xfId="0" applyFont="1" applyFill="1" applyBorder="1"/><xf numFmtId="0" fontId="2" fillId="2" borderId="12" xfId="0" applyFont="1" applyFill="1" applyBorder="1"/><xf numFmtId="0" fontId="2" fillId="2" borderId="13" xfId="0" applyFont="1" applyFill="1" applyBorder="1"/><xf numFmtId="0" fontId="2" fillId="0" borderId="0" xfId="0" applyFont="1" applyAlignment="1"><alignment horizontal="center"/></xf></cellXfs><cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles></styleSheet>
        """;
}
