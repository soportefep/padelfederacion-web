using System.Net;

namespace FEP.Web.Tests;

/// <summary>Normativa: documentos por apartado y circulares (datos inventados).</summary>
public sealed class NormativaTests
{
    private const string Reglamentos = """
        {"categoria":"reglamentos","elementos":[
          {"titulo":"1.- REGLAMENTO\nTÉCNICO  de prueba","revision":"2026","url":"https://www.padelfederacion.es/refs/docs/rtg.pdf","tipo":"pdf"},
          {"titulo":"Enlace raro","revision":null,"url":"javascript:alert(1)","tipo":null}]}
        """;

    private const string Circulares = """
        {"total":2,"pagina":1,"limite":50,"items":[
          {"id":2,"referencia":"CIRCULAR 2.2026-SG","asunto":"Sede del campeonato de prueba","fecha":"2026-11-26T00:00:00","url":"https://www.padelfederacion.es/refs/docs/c2.pdf"},
          {"id":1,"referencia":"CIRCULAR 1.2026-SG","asunto":null,"fecha":"2026-01-10T00:00:00","url":"https://www.padelfederacion.es/refs/docs/c1.pdf"}]}
        """;

    private static ApiFalsa Api() => ApiFalsa.ConDatos()
        .Responde("/api/v1/contenidos/documentos?categoria=reglamentos", Reglamentos)
        .Responde("/api/v1/contenidos/documentos?categoria=normativas", """{"categoria":"normativas","elementos":[]}""")
        .Responde("/api/v1/contenidos/documentos?categoria=memorias",
            """{"categoria":"memorias","elementos":[{"titulo":"Memoria 2025","revision":"2025","url":"https://www.padelfederacion.es/refs/docs/m.pdf","tipo":"pdf"}]}""")
        .Responde("/api/v1/contenidos/documentos?categoria=ayudas", """{"categoria":"ayudas","elementos":[]}""")
        .Responde("/api/v1/contenidos/circulares/anios", "[2026,2025]")
        .Responde("/api/v1/contenidos/circulares?pagina=1&limite=50", Circulares)
        .Responde("/api/v1/contenidos/circulares?pagina=1&limite=50&anio=2026&texto=sede", Circulares);

    private static async Task<(HttpStatusCode Estado, string Html)> PedirAsync(string ruta, ApiFalsa? api = null)
    {
        using var web = new FabricaWeb(api ?? Api());
        using var cliente = web.CreateClient();
        var r = await cliente.GetAsync(new Uri(ruta, UriKind.Relative));
        return (r.StatusCode, await r.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/reglamentos")]
    [InlineData("/Reglamentos")]
    [InlineData("/Documentos_Reglamentos.asp")]
    [InlineData("/Documentos_Normativas.asp")]
    public async Task Reglamentos_lista_los_documentos_con_enlace_y_sin_enlaces_raros(string ruta)
    {
        var (estado, html) = await PedirAsync(ruta);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("<title>Reglamentos y normativas · FEP</title>", html, StringComparison.Ordinal);
        Assert.Contains("<b>1.- REGLAMENTO TÉCNICO de prueba</b><small>2026</small>", html, StringComparison.Ordinal);
        Assert.Contains("href=\"https://www.padelfederacion.es/refs/docs/rtg.pdf\" target=\"_blank\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("javascript:", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<h2 class=\"nm-h\">Normativas</h2>", html, StringComparison.Ordinal);   // vacía: no sale
        Assert.Contains("<a href=\"reglamentos\" aria-current=\"page\">Reglamentos</a>", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/memorias", "Memorias deportivas")]
    [InlineData("/Memorias_Deportivas", "Memorias deportivas")]
    [InlineData("/Documentos_Memorias.asp", "Memorias deportivas")]
    public async Task Cada_apartado_sale_en_su_ruta_y_en_las_antiguas(string ruta, string titulo)
    {
        var (estado, html) = await PedirAsync(ruta);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains($"<title>{titulo} · FEP</title>", html, StringComparison.Ordinal);
        Assert.Contains("<b>Memoria 2025</b>", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"memorias\" aria-current=\"page\">Memorias</a>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Un_apartado_sin_documentos_lo_dice()
    {
        var (_, html) = await PedirAsync("/ayudas");

        Assert.Contains("no hay documentos publicados", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_api_avisa_y_lleva_a_la_web_actual()
    {
        var (_, html) = await PedirAsync("/estatutos", new ApiFalsa { Caida = true });

        Assert.Contains("Ahora mismo no podemos cargar estos documentos", html, StringComparison.Ordinal);
        Assert.Contains("https://www.padelfederacion.es/Documentos_Estatutos.asp", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/circulares")]
    [InlineData("/Documentos_Circulares.asp")]
    public async Task Circulares_lista_asunto_referencia_y_fecha(string ruta)
    {
        var (estado, html) = await PedirAsync(ruta);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains(">2 circulares</p>", html, StringComparison.Ordinal);
        Assert.Contains("<b>Sede del campeonato de prueba</b>", html, StringComparison.Ordinal);
        Assert.Contains("<time datetime=\"2026-11-26\">26 nov 2026</time>", html, StringComparison.Ordinal);
        Assert.Contains("<b>CIRCULAR 1.2026-SG</b>", html, StringComparison.Ordinal);   // sin asunto: la referencia
        Assert.Contains("<option value=\"2025\">2025</option>", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"11\">Noviembre</option>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Los_filtros_de_circulares_van_a_la_api_y_se_pueden_quitar()
    {
        var (_, html) = await PedirAsync("/circulares?anio=2026&texto=sede");

        Assert.Contains(">2 circulares</p>", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"2026\" selected=\"selected\">2026</option>", html, StringComparison.Ordinal);
        Assert.Contains("<a class=\"nm-limpiar\" href=\"circulares\">Quitar filtros</a>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_menu_lleva_a_las_paginas_nuevas()
    {
        var (_, html) = await PedirAsync("/");

        Assert.Contains("<a href=\"reglamentos\">Reglamentos y normativas</a>", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"circulares\">Circulares</a>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("padelfederacion.es/Reglamentos\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("padelfederacion.es/Circulares\"", html, StringComparison.Ordinal);
    }
}
