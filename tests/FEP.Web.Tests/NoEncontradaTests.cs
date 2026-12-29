using System.Net;

namespace FEP.Web.Tests;

/// <summary>Una dirección que no existe enseña una página, no una pantalla en blanco.</summary>
public sealed class NoEncontradaTests
{
    private static async Task<(HttpStatusCode Estado, string Html)> PedirAsync(string ruta, string acepta)
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        using var cliente = web.CreateClient();
        using var peticion = new HttpRequestMessage(HttpMethod.Get, new Uri(ruta, UriKind.Relative));
        peticion.Headers.TryAddWithoutValidation("Accept", acepta);
        var r = await cliente.SendAsync(peticion);
        return (r.StatusCode, await r.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/pagina-que-no-existe")]
    [InlineData("/carpeta/otra.asp?Cat=XX")]
    [InlineData("/galeria?id=0")]   // la página existe; lo pedido, no
    [InlineData("/no-encontrada")]
    public async Task En_el_navegador_sale_la_pagina_con_su_404(string ruta)
    {
        var (estado, html) = await PedirAsync(ruta, "text/html,application/xhtml+xml,*/*;q=0.8");

        Assert.Equal(HttpStatusCode.NotFound, estado);
        Assert.Contains("Aquí no hay ninguna página", html, StringComparison.Ordinal);
        Assert.Contains("href=\"campeonatos\"", html, StringComparison.Ordinal);
        Assert.Contains("<base href=\"/\">", html, StringComparison.Ordinal);   // en /carpeta/… los enlaces son desde la raíz
        Assert.Contains($"<a class=\"skip\" href=\"{ruta}#main\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"robots\" content=\"noindex\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/assets/img/no-existe.png", "image/avif,image/webp,*/*")]
    [InlineData("/torneo?handler=inscritos&id=0", "*/*")]
    public async Task Lo_que_no_es_una_pagina_sigue_sin_contenido(string ruta, string acepta)
    {
        var (estado, html) = await PedirAsync(ruta, acepta);
        Assert.Equal((HttpStatusCode.NotFound, ""), (estado, html));
    }

    [Fact]
    public async Task Una_pagina_que_ya_explica_su_404_no_cambia()
    {
        var (estado, html) = await PedirAsync("/torneo?id=0", "text/html");
        Assert.Equal(HttpStatusCode.NotFound, estado);
        Assert.DoesNotContain("Aquí no hay ninguna página", html, StringComparison.Ordinal);
        Assert.Contains("No encontramos este torneo", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<base ", html, StringComparison.Ordinal);
    }
}
