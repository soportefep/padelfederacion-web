using System.Net;
using FEP.Web.Pages;
using FEP.Web.Portada;

namespace FEP.Web.Tests;

/// <summary>Página de una noticia (antes noticia.asp?Idnoticia=N) y enlaces a ella.</summary>
public sealed class NoticiaTests
{
    private const string Json = """
        {"id":2970,"titulo":"Arranca el sueño mundialista","resumen":"Doble triunfo en el debut.",
         "cuerpoHtml":"<p>Texto <img src=\"refs/Noticias/foto.jpg\"> y <a href=\"https://otra.example/x\">enlace</a> y <a href=\"mailto:a@b.es\">correo</a>.</p>",
         "fecha":"2026-11-02T15:50:00","fechaModificacion":"2026-11-03T20:50:00","imagenUrl":"https://www.padelfederacion.es/refs/Noticias/5490079581.jpg",
         "imagenCuerpoUrl":null,"visitas":0,"etiquetas":["Selección"],
         "adjuntos":[{"titulo":"Reglamento","url":"reglamento.pdf","tipo":"pdf"}],
         "relacionadas":[{"id":2972,"titulo":"España impone su ley","resumen":null,"fecha":"2026-11-03T10:00:00","imagenUrl":null,
           "enlace":"https://www.padelfederacion.es/noticia.asp?Idnoticia=2972","externo":false,"visitas":0,"etiquetas":[]}]}
        """;

    private static ApiFalsa Api() => new ApiFalsa().Responde("/api/v1/contenidos/noticias/2970", Json);

    [Theory]
    [InlineData("/noticia?id=2970")]
    [InlineData("/noticia.asp?Idnoticia=2970")]
    [InlineData("/Noticia.asp?IdNoticia=2970")]
    public async Task Se_pinta_la_noticia_tambien_desde_la_direccion_antigua(string ruta)
    {
        using var web = new FabricaWeb(Api());
        using var cliente = web.CreateClient();
        var html = await cliente.GetStringAsync(new Uri(ruta, UriKind.Relative));

        Assert.Contains("<h1 class=\"tt nt-tt\" id=\"h-nt\"><b>Arranca el sueño mundialista</b></h1>", html, StringComparison.Ordinal);
        Assert.Contains("<time datetime=\"2026-11-02\">2 de noviembre de 2026</time>", html, StringComparison.Ordinal);
        Assert.Contains("Selección</span>", html, StringComparison.Ordinal);
        // Rutas relativas del cuerpo a la web antigua; las absolutas y mailto, tal cual.
        Assert.Contains("src=\"https://www.padelfederacion.es/refs/Noticias/foto.jpg\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"https://otra.example/x\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"mailto:a@b.es\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"https://www.padelfederacion.es/refs/Noticias/reglamento.pdf\"", html, StringComparison.Ordinal);
        // Las relacionadas, a la página nueva.
        Assert.Contains("href=\"noticia?id=2972\"", html, StringComparison.Ordinal);
        Assert.Contains("Actualizada el 3 de noviembre de 2026", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Una_noticia_que_no_existe_da_404()
    {
        using var web = new FabricaWeb(Api());
        using var cliente = web.CreateClient();
        var respuesta = await cliente.GetAsync(new Uri("/noticia?id=1", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Contains("No encontramos esta noticia", await respuesta.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_API_se_ofrece_la_noticia_en_la_web_actual()
    {
        using var web = new FabricaWeb(new ApiFalsa { Caida = true });
        using var cliente = web.CreateClient();
        var respuesta = await cliente.GetAsync(new Uri("/noticia?id=2970", UriKind.Relative));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, respuesta.StatusCode);
        Assert.Contains("https://www.padelfederacion.es/noticia.asp?Idnoticia=2970", await respuesta.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://www.padelfederacion.es/noticia.asp?Idnoticia=5", "noticia?id=5")]
    [InlineData("https://padelfederacion.es/Noticia.asp?IdNoticia=5", "noticia?id=5")]
    [InlineData(null, "noticia?id=5")]
    [InlineData("https://www.padelfederacion.es/Documentos_Multimedia_Fotos.asp?Id=599", "https://www.padelfederacion.es/Documentos_Multimedia_Fotos.asp?Id=599")]
    public void El_enlace_de_la_web_antigua_pasa_a_la_pagina_nueva(string? enlace, string esperado) =>
        Assert.Equal(esperado, NoticiaWeb.EnlaceDe(5, enlace));

    [Fact]
    public void Las_rutas_relativas_del_cuerpo_van_a_la_web_antigua() =>
        Assert.Equal(
            "<a href=\"https://www.padelfederacion.es/Contacto\">c</a><a href=\"#arriba\">a</a><img src=\"//cdn.example/x.png\">",
            NoticiaModel.RutasAbsolutas("<a href=\"/Contacto\">c</a><a href=\"#arriba\">a</a><img src=\"//cdn.example/x.png\">"));
}
