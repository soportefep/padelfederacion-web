using System.Text.RegularExpressions;

namespace FEP.Web.Competicion;

/// <summary>
/// Listado de inscritos de la ficha en Excel, con la maqueta que preparó la federación: recuadro con el logo, título del
/// torneo, categoría y, de cada equipo, su nombre y puntos, comunidad, capitán/a y una tabla con Num, Licencia, Jugador/a,
/// Categoría (si alguno la tiene) y Puntos. Las parejas salen con la misma cabecera y una fila por pareja. Sale la categoría
/// que se elija (o todas) y en el orden que se elija (el del listado o por puntos).
/// </summary>
public static partial class ListadoInscritosExcel
{
    /// <summary>Las tablas empiezan en la columna C, como en la maqueta.</summary>
    private const int ColumnaC = 2;

    /// <summary>Alto del logo en el recuadro, en píxeles (el de la maqueta).</summary>
    private const double AltoLogoPx = 111;

    private static readonly Lazy<byte[]?> Logo = new(() =>
    {
        using var s = typeof(ListadoInscritosExcel).Assembly.GetManifestResourceStream("FEP.Web.logo-fep-excel.png");
        if (s is null)
        {
            return null;
        }
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    });

    /// <summary>Orden de los equipos o parejas: «desc» (más puntos primero), «asc» (menos puntos primero) o el del listado.</summary>
    public static IEnumerable<T> Ordenar<T>(IEnumerable<T> filas, Func<T, decimal?> puntos, string? orden) => orden switch
    {
        "desc" => filas.OrderByDescending(f => puntos(f) ?? decimal.MinValue),
        "asc" => filas.OrderBy(f => puntos(f) ?? decimal.MinValue),
        _ => filas,
    };

    /// <summary>
    /// El libro y el nombre del archivo; <c>null</c> si no hay nada que descargar (sin inscritos o con una categoría que no
    /// existe).
    /// </summary>
    public static (byte[] Bytes, string Archivo)? Crear(DatosTorneo datos, string torneo, string? cat, string? orden)
    {
        torneo = Formato.Texto(torneo);
        if (datos.Equipos is { } equipos)
        {
            var grupos = equipos.Where(g => g.Equipos.Count > 0 && (string.IsNullOrEmpty(cat) || g.Clave == cat)).ToList();
            return grupos.Count == 0 ? null : (Equipos(grupos, torneo, orden), Archivo(torneo, grupos.Count == 1 && !string.IsNullOrEmpty(cat) ? grupos[0].Nombre : null));
        }
        var cats = (datos.Inscritos ?? []).Where(c => c.Parejas.Count > 0 && (string.IsNullOrEmpty(cat) || c.Clave == cat)).ToList();
        return cats.Count == 0 ? null : (Parejas(cats, torneo, orden), Archivo(torneo, cats.Count == 1 && !string.IsNullOrEmpty(cat) ? cats[0].Nombre : null));
    }

    private static byte[] Equipos(List<EquiposCategoria> grupos, string torneo, string? orden)
    {
        // C Num · D Licencia · E Jugador/a · F Puntos · G puntos del equipo. Si algún jugador/a tiene la categoría por edad con
        // la que se inscribió (como «Cat Fecha» de Camp_Equipos_Inscritos_Excell.asp), va en una columna detrás del nombre.
        var conCat = grupos.Any(g => g.Equipos.Any(e => e.Jugadores.Any(j => j.Categoria is not null)));
        var hoja = conCat
            ? new HojaExcel("Equipos", ColumnaC, 7, 12, 42, 14, 19.77734375, 12)
            : new HojaExcel("Equipos", ColumnaC, 7, 12, 42, 19.77734375, 12);
        var ultima = conCat ? 4 : 3;
        Cabecera(hoja, $"Listado de equipos - {torneo}", ultimaTabla: ultima, ultimaCategoria: ultima + 1);
        foreach (var g in grupos)
        {
            Categoria(hoja, g.Nombre, ultima + 1);
            var primero = true;
            foreach (var e in Ordenar(g.Equipos, e => e.Valor, orden))
            {
                if (!primero)
                {
                    hoja.Vacia();
                }
                primero = false;
                var f = hoja.Fila([new Celda(e.Nombre, Estilo: EstiloCelda.Equipo), .. Enumerable.Repeat(Celda.Vacia(EstiloCelda.Equipo), ultima - 1), "Puntos equipo", Num(e.Valor ?? 0)]);
                hoja.Combinar(f, 0, ultima - 1);
                if (e.Club is { } club && !e.Nombre.Contains(club, StringComparison.OrdinalIgnoreCase))
                {
                    Linea(hoja, $"Club: {club}");
                }
                if (e.Comunidad is { } com)
                {
                    Linea(hoja, $"Comunidad: {com}");
                }
                Linea(hoja, $"Capitán/a: {e.Capitan ?? "—"}");
                Tabla(hoja, conCat ? ["Num", "Licencia", "Jugador/a", "Categoría", "Puntos"] : ["Num", "Licencia", "Jugador/a", "Puntos"],
                    e.Jugadores.Select((j, i) => conCat
                        ? new Celda[] { Num(i + 1), Num(j.Licencia, sinMiles: true), j.Nombre, j.Categoria ?? "—", Num(j.Valor ?? 0) }
                        : new Celda[] { Num(i + 1), Num(j.Licencia, sinMiles: true), j.Nombre, Num(j.Valor ?? 0) }));
            }
        }
        return hoja.Bytes();
    }

    private static byte[] Parejas(List<InscritosCategoria> cats, string torneo, string? orden)
    {
        // C Num · D Jugador/a 1 · E Federación · F Jugador/a 2 · G Federación · H Puntos.
        var hoja = new HojaExcel("Parejas", ColumnaC, 7, 34, 16, 34, 16, 12);
        Cabecera(hoja, $"Listado de parejas - {torneo}", ultimaTabla: 5, ultimaCategoria: 5);
        foreach (var c in cats)
        {
            Categoria(hoja, c.Nombre, 5);
            Tabla(hoja, ["Num", "Jugador/a 1", "Federación", "Jugador/a 2", "Federación", "Puntos"],
                Ordenar<ParejaFila>(orden is null ? c.Parejas.OrderBy(p => p.Inscripcion) : c.Parejas, p => p.Valor, orden).Select((p, i) =>
                {
                    var j1 = p.Jugadores.ElementAtOrDefault(0);
                    var j2 = p.Jugadores.ElementAtOrDefault(1);
                    return new Celda[] { Num(i + 1), j1?.Nombre, j1?.Federacion, j2?.Nombre ?? "(busca pareja)", j2?.Federacion, Num(p.Valor ?? 0) };
                }));
        }
        return hoja.Bytes();
    }

    /// <summary>
    /// Fila 1 en blanco, recuadro con el logo (filas 2 a 9, de la primera columna a <paramref name="ultimaTabla"/>) y el
    /// título debajo (fila 10).
    /// </summary>
    private static void Cabecera(HojaExcel hoja, string titulo, int ultimaTabla, int ultimaCategoria)
    {
        hoja.Fila([.. Enumerable.Repeat(Celda.Vacia(EstiloCelda.Texto), ultimaCategoria + 1)]);
        for (var f = 2; f <= 9; f++)
        {
            var (izq, centro, der) = f switch
            {
                2 => (EstiloCelda.MarcoArribaIzq, EstiloCelda.MarcoArriba, EstiloCelda.MarcoArribaDer),
                9 => (EstiloCelda.MarcoAbajoIzq, EstiloCelda.MarcoAbajo, EstiloCelda.MarcoAbajoDer),
                _ => (EstiloCelda.MarcoIzq, EstiloCelda.MarcoCentro, EstiloCelda.MarcoDer),
            };
            hoja.Fila([.. Enumerable.Range(0, ultimaTabla + 1).Select(c => Celda.Vacia(c == 0 ? izq : c == ultimaTabla ? der : centro))]);
        }
        hoja.Combinar(2, 0, 9, ultimaTabla);
        if (Logo.Value is { } png)
        {
            var (ancho, alto) = TamanoPng(png);
            hoja.Imagen(png, ancho, alto, 2, 9, 0, ultimaTabla, AltoLogoPx);
        }
        var celdas = Enumerable.Range(0, ultimaTabla + 1).Select(c => c == 0 ? new Celda(titulo, Estilo: EstiloCelda.Titulo) : Celda.Vacia(EstiloCelda.Titulo)).ToList();
        if (ultimaCategoria > ultimaTabla)
        {
            celdas.Add(Celda.Vacia(EstiloCelda.Grande));
        }
        var t = hoja.Fila([.. celdas]);
        hoja.Combinar(t, 0, ultimaTabla);
    }

    /// <summary>Una fila en blanco, la categoría (centrada, de la primera columna a <paramref name="ultima"/>) y otra en blanco.</summary>
    private static void Categoria(HojaExcel hoja, string nombre, int ultima)
    {
        hoja.Vacia();
        var f = hoja.Fila([.. Enumerable.Range(0, ultima + 1).Select(c => c == 0 ? new Celda(nombre, Estilo: EstiloCelda.Categoria) : Celda.Vacia(EstiloCelda.Categoria))]);
        hoja.Combinar(f, 0, ultima);
        hoja.Vacia();
    }

    private static void Linea(HojaExcel hoja, string texto) =>
        hoja.Fila(new Celda(texto, Estilo: EstiloCelda.Texto), Celda.Vacia(EstiloCelda.Texto), Celda.Vacia(EstiloCelda.Texto));

    /// <summary>Cabecera gris con borde grueso y filas con borde fino (la primera sin borde arriba).</summary>
    private static void Tabla(HojaExcel hoja, string[] cabecera, IEnumerable<Celda[]> filas)
    {
        var ultima = cabecera.Length - 1;
        hoja.Fila([.. cabecera.Select((t, c) => new Celda(t, Estilo: c == 0 ? EstiloCelda.CabeceraIzq : c == ultima ? EstiloCelda.CabeceraDer : EstiloCelda.Cabecera))]);
        var primera = true;
        foreach (var fila in filas)
        {
            hoja.Fila([.. fila.Select(celda => celda with
            {
                Estilo = (celda.Numero is not null && celda.Estilo != EstiloCelda.TextoTabla, primera) switch
                {
                    (true, true) => EstiloCelda.NumeroTablaPrimera,
                    (true, false) => EstiloCelda.NumeroTabla,
                    (false, true) => EstiloCelda.TextoTablaPrimera,
                    (false, false) => EstiloCelda.TextoTabla,
                },
            })]);
            primera = false;
        }
    }

    /// <summary>Número con miles; <paramref name="sinMiles"/> para códigos como la licencia (sin punto de miles).</summary>
    private static Celda Num(decimal? n, bool sinMiles = false) =>
        new(null, n, sinMiles ? EstiloCelda.TextoTabla : EstiloCelda.Normal);

    /// <summary>Ancho y alto de un PNG (cabecera IHDR).</summary>
    private static (int Ancho, int Alto) TamanoPng(byte[] png) =>
        (png[16] << 24 | png[17] << 16 | png[18] << 8 | png[19], png[20] << 24 | png[21] << 16 | png[22] << 8 | png[23]);

    /// <summary>«Inscritos - Torneo - Categoría.xlsx», sin caracteres que no valen en un nombre de archivo.</summary>
    private static string Archivo(string torneo, string? categoria)
    {
        var nombre = categoria is null ? $"Inscritos - {torneo}" : $"Inscritos - {torneo} - {categoria}";
        nombre = NoValidos().Replace(nombre, " ");
        nombre = Espacios().Replace(nombre, " ").Trim();
        return (nombre.Length > 120 ? nombre[..120].Trim() : nombre) + ".xlsx";
    }

    [GeneratedRegex(@"[\\/:*?""<>|·\x00-\x1F]")]
    private static partial Regex NoValidos();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Espacios();
}
