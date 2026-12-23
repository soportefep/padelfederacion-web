using System.Net;
using System.Text.RegularExpressions;
using FEP.Web.Competicion;

namespace FEP.Web.Tests;

/// <summary>Circuito de menores y galerías, que sustituyen a circuitomenores.padelfederacion.es.</summary>
public sealed class CircuitoMenoresTests
{
    private const string Vacia = """{"total":0,"pagina":1,"limite":100,"items":[]}""";

    private static ApiFalsa Temporada(ApiFalsa api, int anio, string torneos) => api
        .Responde($"/api/v1/competicion/torneos?federacion=0&temporada={anio}&liga=false&limite=100", torneos)
        .Responde($"/api/v1/competicion/torneos?federacion=0&temporada={anio}&liga=true&limite=100", Vacia)
        .Responde($"/api/v1/competicion/torneos?federacion=0&temporada={anio}&liga=true&limite=100&tipo=PAREJAS", Vacia);

    private static ApiFalsa Api() => Temporada(Temporada(new ApiFalsa(), 2027, Vacia), 2026, """
        {"total":2,"pagina":1,"limite":100,"items":[
          {"id":28909,"nombre":"Cto. de España de Menores de prueba","fechaInicio":"2026-08-24","fechaFin":"2026-08-30","tipo":"PAREJAS","modalidad":"MENORES","grupos":["menores"]},
          {"id":30001,"nombre":"Absoluto de prueba","fechaInicio":"2026-08-24","fechaFin":"2026-08-30","tipo":"PAREJAS","modalidad":"ABSOLUTO","grupos":["absoluto"]}]}
        """)
        .Responde("/api/v1/contenidos/multimedia/galerias?pagina=1&limite=6&categoria=menores", """
            {"total":1,"pagina":1,"limite":6,"items":[{"id":733,"titulo":"MASTER DE PRUEBA","fecha":"2026-11-26T00:00:00","tipo":"fotos","categoria":"menores","portadaUrl":"https://ejemplo.test/a.jpg","urlExterna":null}]}
            """);

    private static async Task<(HttpStatusCode Estado, string Html)> GetAsync(ApiFalsa api, string ruta)
    {
        using var web = new FabricaWeb(api);
        using var r = await web.CreateClient().GetAsync(new Uri(ruta, UriKind.Relative));
        return (r.StatusCode, await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Salen_solo_los_torneos_de_menores_con_su_ficha_y_las_galerias()
    {
        var (estado, html) = await GetAsync(Api(), "/circuito-menores?anio=2026");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("torneo?id=28909", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Absoluto de prueba", html, StringComparison.Ordinal);
        Assert.Contains("href=\"galeria?id=733\"", html, StringComparison.Ordinal);
        Assert.Contains("rankings?s=menores", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"2013\">2013</option>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<option value=\"2012\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_la_API_quedan_los_documentos()
    {
        var (estado, html) = await GetAsync(new ApiFalsa(), "/circuito-menores");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("Los torneos no están disponibles", html, StringComparison.Ordinal);
        Assert.Contains("Plazas_obtenidas_para_TyC_Premium3_2018.pdf", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Enlaza_el_contacto_y_enseña_las_ultimas_noticias_del_circuito()
    {
        var api = Api().Responde("/api/v1/contenidos/noticias?pagina=1&limite=3&seccion=menores", """
            {"total":1,"pagina":1,"limite":3,"items":[
              {"id":2713,"titulo":"Noticia del circuito","resumen":null,"fecha":"2025-06-01T10:00:00","imagenUrl":null,"enlace":null,"externo":false,"visitas":0,"etiquetas":[]}]}
            """);
        var (estado, html) = await GetAsync(api, "/circuito-menores?anio=2026");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("href=\"noticia?id=2713\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"noticias?seccion=menores\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"contacto-menores\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_listado_del_circuito_conserva_la_seccion_al_filtrar_y_paginar()
    {
        var api = new ApiFalsa()
            .Responde("/api/v1/contenidos/noticias/anios?seccion=menores", "[2025]")
            .Responde("/api/v1/contenidos/noticias/etiquetas", """["Absoluto"]""")
            .Responde("/api/v1/contenidos/noticias?pagina=1&limite=12&anio=2025&seccion=menores", """
                {"total":20,"pagina":1,"limite":12,"items":[
                  {"id":2713,"titulo":"Noticia del circuito","resumen":null,"fecha":"2025-06-01T10:00:00","imagenUrl":null,"enlace":null,"externo":false,"visitas":0,"etiquetas":[]}]}
                """);
        var (estado, html) = await GetAsync(api, "/noticias?seccion=Menores&anio=2025");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("href=\"noticia?id=2713\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"seccion\" value=\"menores\"", html, StringComparison.Ordinal);
        Assert.Matches("pagina=2[^\"]*seccion=menores|seccion=menores[^\"]*pagina=2", html);
        Assert.Matches("aria-current=\"true\"><i class=\"dot c-men\" aria-hidden=\"true\"></i>Circuito de menores", html);
    }

    [Theory]
    [InlineData("/noticia?id=2713")]
    [InlineData("/Post?Id=2713")]   // la dirección de la web del circuito
    public async Task Una_noticia_del_circuito_se_abre_tambien_desde_su_direccion(string ruta)
    {
        var api = new ApiFalsa().Responde("/api/v1/contenidos/noticias/2713", """
            {"id":2713,"titulo":"Noticia del circuito","resumen":null,"cuerpoHtml":"<p>Texto</p>","fecha":"2025-06-01T10:00:00","fechaModificacion":null,
             "imagenUrl":null,"imagenCuerpoUrl":null,"visitas":0,"etiquetas":[],"adjuntos":[],"circuitoMenores":true,
             "relacionadas":[{"id":2712,"titulo":"Otra del circuito","resumen":null,"fecha":"2025-05-01T10:00:00","imagenUrl":null,"enlace":null,"externo":false,"visitas":0,"etiquetas":[]}]}
            """);
        var (estado, html) = await GetAsync(api, ruta);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("Noticia del circuito", html, StringComparison.Ordinal);
        Assert.Contains("href=\"noticias?seccion=menores\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"noticia?id=2712\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_contacto_se_manda_con_el_destino_de_menores()
    {
        const string rutaApi = "/api/v1/federacion/portal-federado/consultas";
        var api = new ApiFalsa().Responde(HttpMethod.Post, rutaApi, "", HttpStatusCode.Accepted);
        using var web = new FabricaWeb(api);
        using var cliente = web.CreateClient();
        var html = await cliente.GetStringAsync(new Uri("/contacto-menores", UriKind.Relative));
        Assert.Contains("mailto:competicion@padelfederacion.es", html, StringComparison.Ordinal);
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        using var cuerpo = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Nombre"] = "Rosa Prueba", ["Email"] = "rosa.prueba@example.test", ["Asunto"] = "Cuadros", ["Consulta"] = "¿Cuándo salen?",
            ["AceptaPrivacidad"] = "true", ["__RequestVerificationToken"] = WebUtility.HtmlDecode(token),
        });
        using var r = await cliente.PostAsync(new Uri("/contacto-menores", UriKind.Relative), cuerpo);

        Assert.Contains("Tu mensaje se ha enviado correctamente", await r.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        var json = System.Text.Json.JsonDocument.Parse(Assert.Single(api.Peticiones, p => p.Ruta == rutaApi).Cuerpo!).RootElement;
        Assert.Equal("menores", json.GetProperty("destino").GetString());
        Assert.Equal("Cuadros", json.GetProperty("asunto").GetString());
    }

    [Fact]
    public async Task En_2021_salen_las_17_fases_previas_y_en_los_demas_no()
    {
        var (_, html) = await GetAsync(Temporada(Api(), 2021, Vacia), "/circuito-menores?anio=2021");
        Assert.Equal(17, FasesPreviasMenores.Todas.Select(f => f.Id).Distinct().Count());
        Assert.All(FasesPreviasMenores.Todas, f => Assert.Contains($"href=\"torneo?id={f.Id}\"", html, StringComparison.Ordinal));

        var (_, otro) = await GetAsync(Api(), "/circuito-menores?anio=2026");
        Assert.DoesNotContain("fases-previas", otro, StringComparison.Ordinal);
    }

    [Fact]
    public void Estan_los_56_documentos_sin_repetir()
    {
        var urls = DocumentosCircuitoMenores.Todos.SelectMany(g => g.Documentos).Select(d => d.Url).ToList();
        Assert.Equal(56, urls.Count);
        Assert.Equal(56, urls.Distinct().Count());
        Assert.All(urls, u => Assert.True(Uri.TryCreate(u, UriKind.Absolute, out _) && u.EndsWith(".pdf", StringComparison.Ordinal), u));
    }

    [Fact]
    public async Task Las_galerias_se_filtran_y_se_paginan()
    {
        var api = new ApiFalsa()
            .Responde("/api/v1/contenidos/multimedia/galerias/anios", "[2026,2025]")
            .Responde("/api/v1/contenidos/multimedia/galerias?pagina=1&limite=24&anio=2026&categoria=menores", """
                {"total":30,"pagina":1,"limite":24,"items":[{"id":691,"titulo":"VIDEO DE PRUEBA","fecha":"2026-11-25T00:00:00","tipo":"videos","categoria":"menores","portadaUrl":null,"urlExterna":null}]}
                """);
        var (_, html) = await GetAsync(api, "/multimedia?anio=2026&categoria=MENORES");

        Assert.Contains("href=\"galeria?id=691\"", html, StringComparison.Ordinal);
        Assert.Contains("Página 1 de 2", html, StringComparison.Ordinal);
        Assert.Matches(new Regex("rel=\"next\" href=\"multimedia\\?anio=2026&amp;categoria=menores&amp;pagina=2\""), html);
    }

    [Fact]
    public async Task Una_galeria_ensena_sus_fotos_y_los_videos_de_YouTube()
    {
        const string ruta = "/api/v1/contenidos/multimedia/galerias/733";
        var (estado, html) = await GetAsync(new ApiFalsa().Responde(ruta, """
            {"galeria":{"id":733,"titulo":"MASTER DE PRUEBA","fecha":"2026-11-26T00:00:00","tipo":"fotos","categoria":"menores"},
             "elementos":[{"url":"https://ejemplo.test/1.jpg","subtitulo":null,"orden":1,"youtubeId":null},{"url":null,"subtitulo":"Resumen","orden":2,"youtubeId":"abcdefghijk"}]}
            """), "/galeria?id=733");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("src=\"https://ejemplo.test/1.jpg\" alt=\"Foto 1 de 2\"", html, StringComparison.Ordinal);
        Assert.Contains("https://www.youtube.com/watch?v=abcdefghijk", html, StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync(new ApiFalsa().Responde(ruta, "{}", HttpStatusCode.NotFound), "/galeria?id=733")).Estado);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await GetAsync(new ApiFalsa().Responde(ruta, "{}", HttpStatusCode.InternalServerError), "/galeria?id=733")).Estado);
        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync(new ApiFalsa(), "/galeria")).Estado);
    }
}
