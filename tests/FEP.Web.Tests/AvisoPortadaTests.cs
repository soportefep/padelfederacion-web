namespace FEP.Web.Tests;

/// <summary>Ventana flotante de la portada con el último aviso de la FEP (<c>GET /api/v1/contenidos/avisos</c>).</summary>
public sealed class AvisoPortadaTests
{
    private const string Ruta = "/api/v1/contenidos/avisos";

    private static async Task<string> PortadaAsync(ApiFalsa api)
    {
        using var web = new FabricaWeb(api);
        using var cliente = web.CreateClient();
        return await cliente.GetStringAsync(new Uri("/", UriKind.Relative));
    }

    [Fact]
    public async Task Sale_solo_el_ultimo_aviso_oculto_y_antes_que_la_tienda()
    {
        var html = await PortadaAsync(ApiFalsa.ConDatos().Responde(Ruta, """
            [{"fecha":"2026-12-15T10:47:00","textoHtml":"La FEP cierra el <b>24</b>","enlace":null,"ventana":"_parent"},
             {"fecha":"2026-11-01T09:00:00","textoHtml":"Aviso antiguo","enlace":null,"ventana":null}]
            """));

        Assert.Contains("La FEP cierra el <b>24</b></div>", html, StringComparison.Ordinal);
        Assert.Contains("<time datetime=\"2026-12-15\">15 de diciembre de 2026</time>", html, StringComparison.Ordinal);
        Assert.Contains("data-version=\"2026-12-15T10:47:00|La FEP cierra el &lt;b&gt;24&lt;/b&gt;\" hidden>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Aviso antiguo", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Más información</a>", Bloque(html), StringComparison.Ordinal);
        Assert.True(html.IndexOf("id=\"aviso\"", StringComparison.Ordinal) < html.IndexOf("id=\"tienda\"", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Con_enlace_lleva_el_boton_de_mas_informacion()
    {
        var html = await PortadaAsync(ApiFalsa.ConDatos().Responde(Ruta, """
            [{"fecha":null,"textoHtml":"Nueva circular","enlace":"https://www.padelfederacion.es/Circular","ventana":"_blank"}]
            """));

        Assert.Contains("href=\"https://www.padelfederacion.es/Circular\" target=\"_blank\" rel=\"noopener\">Más información</a>", Bloque(html), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_avisos_o_sin_API_no_sale_la_ventana_y_la_tienda_si()
    {
        foreach (var api in new[] { ApiFalsa.ConDatos().Responde(Ruta, "[]"), new ApiFalsa { Caida = true } })
        {
            var html = await PortadaAsync(api);
            Assert.DoesNotContain("id=\"aviso\"", html, StringComparison.Ordinal);
            Assert.Contains("id=\"tienda\"", html, StringComparison.Ordinal);
        }
    }

    private static string Bloque(string html)
    {
        var inicio = html.IndexOf("id=\"aviso\"", StringComparison.Ordinal);
        return html[inicio..html.IndexOf("</aside>", inicio, StringComparison.Ordinal)];
    }
}
