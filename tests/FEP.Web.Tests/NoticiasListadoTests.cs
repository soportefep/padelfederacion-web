using System.Net;

namespace FEP.Web.Tests;

/// <summary>Página «Noticias» (antes Noticias.asp y News.asp) y buscador de la web (antes busqueda.asp).</summary>
public sealed class NoticiasListadoTests
{
    private const string Anios = "[2026,2025,2024]";
    private const string Temas = """["Absoluto","Menores"]""";

    private static string Pagina(int total, int pagina, int limite, int cuantas) =>
        $$"""
        {"total":{{total}},"pagina":{{pagina}},"limite":{{limite}},"items":[{{string.Join(",", Enumerable.Range(1, cuantas).Select(i => $$"""
          {"id":{{4000 + i}},"titulo":"Noticia de prueba {{i}}","resumen":"Entradilla {{i}}.","fecha":"2025-06-0{{Math.Min(i, 9)}}T10:00:00",
           "imagenUrl":null,"enlace":"https://www.padelfederacion.es/noticia.asp?Idnoticia={{4000 + i}}","externo":false,"visitas":0,"etiquetas":["Menores"]}
          """))}}]}
        """;

    private static ApiFalsa Api() => new ApiFalsa()
        .Responde("/api/v1/contenidos/noticias/anios", Anios)
        .Responde("/api/v1/contenidos/noticias/etiquetas", Temas);

    private static async Task<(HttpStatusCode Estado, string Html)> Get(FabricaWeb web, string ruta)
    {
        using var cliente = web.CreateClient();
        using var r = await cliente.GetAsync(new Uri(ruta, UriKind.Relative));
        return (r.StatusCode, await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task El_listado_con_filtros_y_paginacion_que_los_conserva()
    {
        var api = Api().Responde("/api/v1/contenidos/noticias?pagina=3&limite=12&anio=2025&mes=6&etiqueta=Menores", Pagina(100, 3, 12, 12));
        using var web = new FabricaWeb(api);

        var (estado, html) = await Get(web, "/noticias?anio=2025&mes=6&tema=Menores&pagina=3");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("<b>100</b> noticias<span class=\"ntl-pagx\"> · página 3 de 9</span>", html, StringComparison.Ordinal);
        // Los filtros puestos, cada uno con el enlace que lo quita (y los demás se quedan).
        Assert.Contains("<a href=\"noticias?anio=2025&amp;mes=6\" aria-label=\"Quitar la temática Menores\">Menores<span aria-hidden=\"true\">×</span></a>", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"noticias?tema=Menores\" aria-label=\"Quitar la fecha\">junio de 2025<span aria-hidden=\"true\">×</span></a>", html, StringComparison.Ordinal);
        // La píldora de la temática elegida, marcada; las demás conservan año y mes.
        Assert.Contains("<a href=\"noticias?anio=2025&amp;mes=6&amp;tema=Menores\" aria-current=\"true\"><i class=\"dot c-men\" aria-hidden=\"true\"></i>Menores</a>", html, StringComparison.Ordinal);
        Assert.Equal(12, System.Text.RegularExpressions.Regex.Matches(html, "<li class=\"ntl-card\"").Count);   // con filtros, ninguna grande
        // Cada noticia, a su página nueva; sin foto, el logo.
        Assert.Contains("href=\"noticia?id=4001\"", html, StringComparison.Ordinal);
        Assert.Contains("src=\"assets/img/logo-fep-negativo.svg\"", html, StringComparison.Ordinal);
        Assert.Contains("<time class=\"ntl-fecha\" datetime=\"2025-06-01\">1 jun 2025</time>", html, StringComparison.Ordinal);
        // Los filtros elegidos, marcados.
        Assert.Contains("<option value=\"2025\" selected=\"selected\">2025</option>", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"6\" selected=\"selected\">junio</option>", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"Menores\" selected=\"selected\">Menores</option>", html, StringComparison.Ordinal);
        // Paginación: 1 2 3 4 5 … 9, con los filtros; si en medio solo falta una página, se enseña su número.
        Assert.Contains("href=\"noticias?anio=2025&amp;mes=6&amp;tema=Menores&amp;pagina=2\" rel=\"prev\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"noticias?anio=2025&amp;mes=6&amp;tema=Menores\" aria-label=\"Página 1\"", html, StringComparison.Ordinal);
        Assert.Contains("<span aria-current=\"page\">3</span>", html, StringComparison.Ordinal);
        Assert.Contains("<li class=\"ntl-pag__hueco\" aria-hidden=\"true\">…</li>", html, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Página 9\"", html, StringComparison.Ordinal);
        Assert.Contains("<meta name=\"robots\" content=\"noindex, follow\">", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_filtros_la_primera_noticia_va_en_grande()
    {
        var api = Api().Responde("/api/v1/contenidos/noticias?pagina=1&limite=12", Pagina(3, 1, 12, 3));
        using var web = new FabricaWeb(api);

        var (_, html) = await Get(web, "/noticias");

        Assert.Contains("<li class=\"ntl-card ntl-card--big\">", html, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"ntl-pag\"", html, StringComparison.Ordinal);   // una sola página
        Assert.DoesNotContain("noindex", html, StringComparison.Ordinal);
        Assert.Contains("<title>Noticias · FEP</title>", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/Noticias.asp?anonoti=2025&mesnoti=13&tematica=Menores")]   // 13 era «todos los meses»
    [InlineData("/News.asp?anonoti=2025&tematica=Menores")]
    public async Task Las_direcciones_de_la_web_actual_con_sus_filtros(string ruta)
    {
        var api = Api().Responde("/api/v1/contenidos/noticias?pagina=1&limite=12&anio=2025&etiqueta=Menores", Pagina(1, 1, 12, 1));
        using var web = new FabricaWeb(api);

        var (estado, html) = await Get(web, ruta);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Matches("<b>1</b> noticia\\s", html);   // «noticia», en singular
        Assert.Contains("aria-label=\"Quitar la temática Menores\"", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"2025\" selected=\"selected\">2025</option>", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Galán gana en Málaga", "galan malaga", "<mark>Galán</mark> gana en <mark>Málaga</mark>")]
    [InlineData("LEBRÓN y lebron", "Lebrón", "<mark>LEBRÓN</mark> y <mark>lebron</mark>")]
    [InlineData("<b>Final</b> & más", "final", "&lt;b&gt;<mark>Final</mark>&lt;/b&gt; &amp; más")]   // lo demás, codificado
    [InlineData("Copa de España", "a", "Copa de España")]   // palabras de una letra, no
    [InlineData("Copa de España", null, "Copa de España")]
    public void Resalta_las_palabras_buscadas_sin_tildes_ni_mayusculas(string texto, string? buscado, string esperado)
    {
        using var escritor = new StringWriter();
        var codificador = System.Text.Encodings.Web.HtmlEncoder.Create(System.Text.Unicode.UnicodeRanges.All);   // tildes, tal cual
        FEP.Web.Pages.NoticiasModel.Resaltar(texto, buscado).WriteTo(escritor, codificador);

        Assert.Equal(esperado, escritor.ToString());
    }

    [Fact]
    public async Task Busca_el_texto_en_la_API_y_avisa_si_es_demasiado_corto()
    {
        var api = Api().Responde("/api/v1/contenidos/noticias?pagina=1&limite=12&q=Gal%C3%A1n%20Lebr%C3%B3n", Pagina(2, 1, 12, 2));
        using var web = new FabricaWeb(api);

        var (_, html) = await Get(web, "/noticias?q=%20Gal%C3%A1n%20Lebr%C3%B3n%20");
        Assert.Contains("<b>2</b> noticias", html, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Quitar la búsqueda «Galán Lebrón»\">«Galán Lebrón»", html, StringComparison.Ordinal);
        Assert.Contains("value=\"Galán Lebrón\"", html, StringComparison.Ordinal);

        var (_, corto) = await Get(web, "/noticias?q=a%20b");
        Assert.Contains("Escribe al menos una palabra de dos letras", corto, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Ruta.Contains("q=a", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Sin_API_un_aviso_con_la_web_actual()
    {
        using var web = new FabricaWeb(new ApiFalsa { Caida = true });

        var (estado, html) = await Get(web, "/noticias");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, estado);
        Assert.Contains("Ahora mismo no podemos cargar las noticias", html, StringComparison.Ordinal);
        Assert.Contains("href=\"https://www.padelfederacion.es/Noticias\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/buscar?q=ranking")]
    [InlineData("/busqueda.asp?textobusqueda=ranking")]   // la dirección y el campo de la web actual
    public async Task El_buscador_pinta_las_noticias_y_deja_las_secciones_a_main_js(string ruta)
    {
        var api = Api().Responde("/api/v1/contenidos/noticias?pagina=1&limite=6&q=ranking", Pagina(9, 1, 6, 6));
        using var web = new FabricaWeb(api);

        var (estado, html) = await Get(web, ruta);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("<title>Buscar «ranking» · FEP</title>", html, StringComparison.Ordinal);
        Assert.Contains("data-bq-secciones data-q=\"ranking\" hidden", html, StringComparison.Ordinal);
        Assert.Equal(6, System.Text.RegularExpressions.Regex.Matches(html, "<li class=\"ntl-card\"").Count);
        Assert.Contains("href=\"noticias?q=ranking\">Ver las 9 noticias con «ranking»</a>", html, StringComparison.Ordinal);
        Assert.Contains("<meta name=\"robots\" content=\"noindex, follow\">", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/buscar?q=PRUEBA")]
    [InlineData("/noticias?q=PRUEBA")]
    public async Task Las_palabras_buscadas_salen_resaltadas_en_las_tarjetas(string ruta)
    {
        var api = Api()
            .Responde("/api/v1/contenidos/noticias?pagina=1&limite=6&q=PRUEBA", Pagina(1, 1, 6, 1))
            .Responde("/api/v1/contenidos/noticias?pagina=1&limite=12&q=PRUEBA", Pagina(1, 1, 12, 1));
        using var web = new FabricaWeb(api);

        var (_, html) = await Get(web, ruta);

        Assert.Contains("<b class=\"ntl-tit\">Noticia de <mark>prueba</mark> 1</b>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Un_numero_de_licencia_lleva_a_buscarla_sin_buscar_en_las_noticias()
    {
        var api = Api();
        using var web = new FabricaWeb(api);

        var (_, html) = await Get(web, "/buscar?q=123456");

        Assert.Contains("href=\"buscar-licencia?tipo=jugador&amp;texto=123456\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"estadisticas?id=123456\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Ruta.Contains("q=123456", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Sin_texto_solo_el_formulario_y_los_buscadores_de_la_web_llevan_aqui()
    {
        var api = Api();
        using var web = new FabricaWeb(api);

        var (_, html) = await Get(web, "/buscar");

        Assert.Contains("<input id=\"bqQ\" name=\"q\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-bq-secciones", html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Ruta.StartsWith("/api/v1/contenidos/noticias?", StringComparison.Ordinal));
        // El buscador del menú (en todas las páginas) va aquí por GET con «q», y «Noticias» a la página nueva.
        Assert.Contains("<form class=\"dr-search\" action=\"buscar\" method=\"get\" role=\"search\">", html, StringComparison.Ordinal);
        Assert.Contains("<input id=\"drQ\" name=\"q\"", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"noticias\">Noticias</a>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("busqueda.asp", html, StringComparison.Ordinal);
    }
}
