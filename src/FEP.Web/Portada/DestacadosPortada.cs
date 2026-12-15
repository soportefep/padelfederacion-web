using System.Globalization;
using System.Text.Json;

namespace FEP.Web.Portada;

/// <summary>
/// Un destacado del carrusel de la portada (hero): la foto grande, su miniatura en la fila de tarjetas y los textos.
/// </summary>
/// <param name="Antetitulo">Línea dorada sobre el titular («FIP World Cup · Qatar 2026», «Menores · 3 dic 2026»).</param>
/// <param name="Lineas">Titular. Tres líneas = titular de portada escrito a mano (fina · grande · dorada); una = el
/// titular de una noticia, en un solo bloque.</param>
/// <param name="Tarjeta">Texto de la miniatura.</param>
/// <param name="Foto">Foto de la portada.</param>
/// <param name="FotoRespaldo">Foto si <paramref name="Foto"/> no carga (la de portada aún no está subida); o null.</param>
/// <param name="Miniatura">Foto de la tarjeta.</param>
public sealed record DestacadoHero(
    string Antetitulo, IReadOnlyList<string> Lineas, string Resumen, string Url, string Boton,
    string Tarjeta, string Foto, string? FotoRespaldo, string Miniatura)
{
    /// <summary>Lo que necesita <c>main.js</c> para cambiar de destacado (mismas claves cortas que tenía HERO).</summary>
    public object ParaScript => new { k = Antetitulo, t = Lineas, p = Resumen, h = Url, b = Boton };
}

/// <summary>
/// Destacados del carrusel de la portada: el primero, fijo (el doblete del Mundial de Qatar); detrás, las
/// <see cref="NumeroNoticias"/> noticias más recientes de la API, que se renuevan solas al publicar noticias.
/// Sin API (o sin noticias), los tres destacados escritos a mano de la maqueta.
/// </summary>
public static class DestacadosPortada
{
    /// <summary>Noticias de la API que entran detrás del fijo.</summary>
    public const int NumeroNoticias = 3;

    /// <summary>La noticia en la web nueva (página <c>noticia</c>, antes <c>noticia.asp</c>).</summary>
    private const string UrlNoticia = "noticia?id=";
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Destacado fijo: siempre el primero.</summary>
    public static readonly DestacadoHero Fijo = new(
        "FIP World Cup · Qatar 2026", ["Histórico doblete", "Campeones", "del mundo"],
        "Las selecciones masculina y femenina conquistan el Mundial de Qatar. España vuelve a lo más alto del pádel mundial.",
        UrlNoticia + "2976", "Leer la crónica", "Histórico doblete: campeones del mundo",
        "assets/img/hero/portada-1.jpg", "assets/img/noticias/1208982169.jpg", "assets/img/noticias/1208982169.jpg");

    /// <summary>Id de la noticia del fijo: si aparece entre las últimas, no se repite.</summary>
    private const int IdFijo = 2976;

    /// <summary>Respaldo sin API: los destacados de la maqueta.</summary>
    public static readonly IReadOnlyList<DestacadoHero> Respaldo =
    [
        new("Selección española", ["Dos Copas", "del Mundo", "en casa"],
            "Javier Rodríguez Piris presenta al presidente del COE los dos trofeos conquistados en Qatar.",
            UrlNoticia + "2986", "Leer la noticia", "Dos Copas del Mundo en casa",
            "assets/img/hero/portada-2.jpg", "assets/img/noticias/8058683097.jpg", "assets/img/noticias/8058683097.jpg"),
        new("VI Copa de España Ligas Autonómicas · HEAD", ["El Prat", "corona", "a sus campeones"],
            "Los mejores equipos de las ligas autonómicas se dieron cita en Barcelona.",
            UrlNoticia + "2984", "Ver resultados", "El Prat corona a sus campeones",
            "assets/img/hero/portada-3.jpg", "assets/img/hero/copa-espana-el-prat.jpg", "assets/img/hero/copa-espana-el-prat.jpg"),
        new("Cto. de España Infantil y Junior · Aragón", ["El futuro", "Brilla", "en Aragón"],
            "Las promesas del pádel español cierran en Aragón un Campeonato de España Infantil y Junior de récord.",
            UrlNoticia + "2977", "Leer la noticia", "El futuro brilla en Aragón",
            "assets/img/hero/portada-4.jpg", "assets/img/noticias/7801740348.jpg", "assets/img/noticias/7801740348.jpg"),
    ];

    /// <summary>El fijo y, detrás, las últimas noticias (o el respaldo si no hay ninguna).</summary>
    public static IReadOnlyList<DestacadoHero> Desde(IReadOnlyList<NoticiaWeb>? noticias)
    {
        var ultimas = (noticias ?? [])
            // sin foto propia la noticia trae el logo (SVG): a pantalla completa no sirve, se pasa a la siguiente
            .Where(n => n.Id != IdFijo && !n.Img.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(n => n.Fecha, StringComparer.Ordinal) // AAAA-MM-DD: el orden de texto es el de fecha
            .ThenByDescending(n => n.Id)
            .Take(NumeroNoticias)
            .Select(DeNoticia)
            .ToList();
        return [Fijo, .. ultimas.Count > 0 ? ultimas : Respaldo];
    }

    /// <summary>Datos de <c>window.FEP_HERO</c> (el codificador escapa &lt; y &gt;: se puede poner en un &lt;script&gt;).</summary>
    public static string ParaScript(IReadOnlyList<DestacadoHero> destacados) =>
        JsonSerializer.Serialize(destacados.Select(d => d.ParaScript), Json);

    private static DestacadoHero DeNoticia(NoticiaWeb n)
    {
        var fecha = DateOnly.ParseExact(n.Fecha, "yyyy-MM-dd", CultureInfo.InvariantCulture)
            .ToString("d MMM yyyy", Es).Replace(".", "", StringComparison.Ordinal);
        return new($"{n.Cat} · {fecha}", [n.Titulo], n.Resumen, n.Url, n.Video ? "Ver el vídeo" : "Leer la noticia",
            n.Titulo, n.Img, null, n.Img);
    }
}
