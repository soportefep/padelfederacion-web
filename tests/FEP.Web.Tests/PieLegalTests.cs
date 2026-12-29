using System.Net;

namespace FEP.Web.Tests;

/// <summary>Marco común: enlaces legales del pie, aviso de cookies y enlace para saltar al contenido.</summary>
public sealed class PieLegalTests
{
    [Theory]
    [InlineData("/")]
    [InlineData("/calendario")]
    public async Task Todas_las_paginas_llevan_los_enlaces_legales_el_aviso_de_cookies_y_el_salto_al_contenido(string ruta)
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        using var cliente = web.CreateClient();
        var r = await cliente.GetAsync(new Uri(ruta, UriKind.Relative));
        var html = await r.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains("<a href=\"aviso-legal\">Aviso legal</a>", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"politica-privacidad\">Política de privacidad</a>", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"politica-cookies\">Política de cookies</a>", html, StringComparison.Ordinal);
        Assert.Contains("data-cookies-config>Configurar cookies</button>", html, StringComparison.Ordinal);
        // El aviso sale oculto; lo muestra cookies.js si el navegador aún no ha elegido.
        Assert.Contains("<section class=\"ck\" id=\"ck\" role=\"dialog\"", html, StringComparison.Ordinal);
        Assert.Contains("assets/js/cookies.js", html, StringComparison.Ordinal);
        Assert.Contains("<a class=\"skip\" href=\"#main\">Saltar al contenido principal</a>", html, StringComparison.Ordinal);
        Assert.Contains("<main id=\"main\"", html, StringComparison.Ordinal);
    }

    /// <summary>El texto de la web actual se copió de la federación de atletismo y llevaba su nombre.</summary>
    [Fact]
    public async Task La_politica_de_privacidad_no_nombra_a_otra_federacion()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        using var cliente = web.CreateClient();
        var html = await cliente.GetStringAsync(new Uri("/politica-privacidad", UriKind.Relative));

        Assert.DoesNotContain("RFEA", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Española de Atletismo", html, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("/aviso-legal", "Aviso legal", "G88193321")]
    [InlineData("/Aviso_Legal", "Aviso legal", "G88193321")]
    [InlineData("/politica-privacidad", "Política de privacidad", "dpo@gfmservicios.com")]
    [InlineData("/Politica_Privacidad", "Política de privacidad", "dpo@gfmservicios.com")]
    [InlineData("/politica-cookies", "Política de cookies", "¿Qué son las cookies?")]
    [InlineData("/Politica_Cookies", "Política de cookies", "¿Qué son las cookies?")]
    public async Task Las_paginas_legales_responden_en_la_ruta_nueva_y_en_la_de_la_web_actual(string ruta, string titulo, string texto)
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        using var cliente = web.CreateClient();
        var r = await cliente.GetAsync(new Uri(ruta, UriKind.Relative));
        var html = await r.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains($"<title>{titulo} · FEP</title>", html, StringComparison.Ordinal);
        Assert.Contains($"<h1 class=\"tt\" id=\"h-lg\"><b>{titulo}</b></h1>", html, StringComparison.Ordinal);
        Assert.Contains(texto, html, StringComparison.Ordinal);
        // Pestañas entre las tres páginas, con la actual marcada.
        Assert.Contains("aria-current=\"page\">" + titulo + "</a>", html, StringComparison.Ordinal);
        // Sin restos de la plantilla de la DPO sin sustituir.
        Assert.DoesNotContain("razon_social", html, StringComparison.Ordinal);
        Assert.DoesNotContain("_direccion", html, StringComparison.Ordinal);
    }
}
