using System.Net;

namespace FEP.Web.Tests;

public sealed class PortadaTests
{
    private static async Task<string> PortadaAsync(FabricaWeb web, string ruta = "/")
    {
        using var cliente = web.CreateClient();
        var r = await cliente.GetAsync(new Uri(ruta, UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return await r.Content.ReadAsStringAsync();
    }

    [Fact]
    public async Task Con_la_API_las_noticias_salen_de_la_API_y_no_se_carga_el_respaldo()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        var html = await PortadaAsync(web);

        Assert.Contains("window.FEP_NOTICIAS = [", html, StringComparison.Ordinal);
        Assert.Contains("Espa\\u00F1a gana la final de prueba", html, StringComparison.Ordinal);
        Assert.Contains("\"cat\":\"Selecci\\u00F3n\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("src=\"assets/js/noticias.js?v=", html, StringComparison.Ordinal);
        Assert.Contains("assets/js/main.js", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_la_API_la_franja_y_el_selector_pintan_las_federaciones_de_la_API_sin_la_FEP()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        var html = await PortadaAsync(web);

        Assert.Contains("<a href=\"https://www.fap.es\" title=\"Federación Andaluza de Pádel\"", html, StringComparison.Ordinal);
        Assert.Contains("src=\"https://www.padelfederacion.es/banderas/and.png\"", html, StringComparison.Ordinal);
        // Sin web: su ficha en la web actual; sin bandera: la abreviatura.
        Assert.Contains("href=\"https://www.padelfederacion.es/Datos_Federacion.asp?Id=2\"", html, StringComparison.Ordinal);
        Assert.Contains("<span>ARA</span>", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"1\">Federación Andaluza de Pádel</option>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Federación Española de Pádel</option>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("commons.wikimedia.org", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_la_API_caida_la_portada_sale_con_los_datos_de_respaldo()
    {
        using var web = new FabricaWeb(new ApiFalsa { Caida = true });
        var html = await PortadaAsync(web);

        Assert.Contains("src=\"assets/js/noticias.js?v=", html, StringComparison.Ordinal);
        Assert.DoesNotContain("window.FEP_NOTICIAS =", html, StringComparison.Ordinal);
        Assert.Contains("Flag_of_Andalucía.svg", html, StringComparison.Ordinal);
        Assert.Contains("<option>Comunitat Valenciana</option>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_la_API_responde_con_error_la_portada_sale_con_los_datos_de_respaldo()
    {
        var api = new ApiFalsa()
            .Responde("/api/v1/contenidos/noticias?pagina=1&limite=24", "{}", HttpStatusCode.InternalServerError)
            .Responde("/api/v1/federacion/federaciones", "{}", HttpStatusCode.ServiceUnavailable);
        using var web = new FabricaWeb(api);
        var html = await PortadaAsync(web);

        Assert.Contains("src=\"assets/js/noticias.js?v=", html, StringComparison.Ordinal);
        Assert.Contains("Flag_of_Andalucía.svg", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Las_federaciones_salen_por_su_numero()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        var html = await PortadaAsync(web);

        Assert.True(html.IndexOf("Federación Andaluza", StringComparison.Ordinal) < html.IndexOf("Federación Aragonesa", StringComparison.Ordinal));
    }

    [Fact]
    public async Task La_respuesta_de_la_API_se_guarda_en_cache_y_no_se_pide_en_cada_visita()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        await PortadaAsync(web);
        var tras1 = web.Api.Llamadas;
        await PortadaAsync(web);

        // noticias + federaciones + calendario y torneos abiertos de 2026 y 2027 + eventos (parejas y ligas) de 2026 y 2027
        // + patrocinadores + menú (buscador) + cursos de formación abiertos + los cuadros de los eventos que empiezan en los
        // próximos 30 días o están en juego (según el día en que se pase: de 0 a 3 con los datos de prueba)
        Assert.InRange(tras1, 13, 16);
        Assert.Equal(tras1, web.Api.Llamadas);
    }

    [Fact]
    public async Task El_fallo_tambien_se_recuerda_para_no_esperar_a_la_API_en_cada_visita()
    {
        using var web = new FabricaWeb(new ApiFalsa { Caida = true });
        await PortadaAsync(web);
        var tras1 = web.Api.Llamadas;
        await PortadaAsync(web);

        Assert.Equal(tras1, web.Api.Llamadas);
    }

    [Fact]
    public async Task Un_titular_con_etiqueta_script_no_puede_romper_la_pagina()
    {
        var api = ApiFalsa.ConDatos().Responde("/api/v1/contenidos/noticias?pagina=1&limite=24", """
            {"total":1,"pagina":1,"limite":24,"items":[{"id":1,"titulo":"</script><script>alert(1)</script>","fecha":"2026-12-01T00:00:00","externo":false,"visitas":0,"etiquetas":[]}]}
            """);
        using var web = new FabricaWeb(api);
        var html = await PortadaAsync(web);

        Assert.DoesNotContain("<script>alert(1)", html, StringComparison.Ordinal);
        Assert.Contains("\\u003C/script\\u003E", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/index.html")]
    [InlineData("/especiales.html")]
    [InlineData("/propuestas.html")]
    [InlineData("/assets/js/main.js")]
    public async Task Las_direcciones_de_la_maqueta_siguen_funcionando(string ruta)
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        await PortadaAsync(web, ruta);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/propuestas.html")]
    public async Task Las_tipografias_se_sirven_desde_la_propia_web_y_no_desde_google(string ruta)
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        var html = await PortadaAsync(web, ruta);
        Assert.DoesNotContain("fonts.googleapis.com", html, StringComparison.Ordinal);
        Assert.DoesNotContain("fonts.gstatic.com", html, StringComparison.Ordinal);

        // los archivos que declara styles.css existen y se sirven como fuente
        using var cliente = web.CreateClient();
        foreach (var fuente in new[] { "saira-latin-var", "saira-condensed-latin-300", "saira-condensed-latin-500", "saira-condensed-latin-700", "saira-condensed-latin-800" })
        {
            var r = await cliente.GetAsync(new Uri($"/assets/fonts/{fuente}.woff2", UriKind.Relative));
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            Assert.Equal("font/woff2", r.Content.Headers.ContentType?.MediaType);
        }
    }

    [Fact]
    public async Task Index_html_es_la_portada_de_razor_y_no_la_maqueta_estatica()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        var html = await PortadaAsync(web, "/index.html");

        // Solo el marco común (_Layout) lleva el botón «Configurar cookies»; la maqueta de wwwroot no lo tenía.
        Assert.Contains("data-cookies-config", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Especiales_lleva_su_clase_y_sus_scripts_y_la_cabecera_comun()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        var html = await PortadaAsync(web, "/especiales.html");

        Assert.Contains("<body class=\"page-esp\">", html, StringComparison.Ordinal);
        Assert.Contains("assets/js/especiales-pagina.js", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/#h-news\"", html, StringComparison.Ordinal);
        Assert.Contains("https://www.fap.es", html, StringComparison.Ordinal);
    }
}
