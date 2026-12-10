using System.Net;
using System.Text;

namespace FEP.Web.Tests;

/// <summary>FEPi: la web reenvía el chat a FEP.Api (el navegador nunca llama a la API) y la cabecera lo enlaza.</summary>
public sealed class AsistenteTests
{
    private const string Pregunta = """{"mensajes":[{"rol":"usuario","texto":"¿Cómo se calcula el ranking?"}],"idioma":"es"}""";

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    [Fact]
    public async Task El_chat_se_reenvia_a_la_API_y_devuelve_su_respuesta()
    {
        var api = new ApiFalsa().Responde("/api/v1/asistente/chat",
            """{"texto":"Respuesta de prueba","fuentes":[],"derivar":false,"urlContacto":"https://www.padelfederacion.es/Contacto"}""");
        using var web = new FabricaWeb(api);
        using var cliente = web.CreateClient();

        var r = await cliente.PostAsync(new Uri("/api/v1/asistente/chat", UriKind.Relative), Json(Pregunta));

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains("Respuesta de prueba", await r.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(1, api.Llamadas);
    }

    [Fact]
    public async Task Los_errores_de_la_API_llegan_tal_cual_al_chat()
    {
        var api = new ApiFalsa().Responde("/api/v1/asistente/chat",
            """{"status":503,"title":"Asistente no disponible","urlContacto":"https://www.padelfederacion.es/Contacto"}""",
            HttpStatusCode.ServiceUnavailable);
        using var web = new FabricaWeb(api);
        using var cliente = web.CreateClient();

        var r = await cliente.PostAsync(new Uri("/api/v1/asistente/chat", UriKind.Relative), Json(Pregunta));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, r.StatusCode);
        Assert.Contains("Asistente no disponible", await r.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_la_API_caida_el_chat_responde_503_con_el_formulario_de_contacto()
    {
        using var web = new FabricaWeb(new ApiFalsa { Caida = true });
        using var cliente = web.CreateClient();

        var r = await cliente.PostAsync(new Uri("/api/v1/asistente/chat", UriKind.Relative), Json(Pregunta));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, r.StatusCode);
        Assert.Contains("\"urlContacto\":\"https://www.padelfederacion.es/Contacto\"", await r.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Solo_acepta_JSON_y_conversaciones_de_tamano_razonable()
    {
        var api = new ApiFalsa();
        using var web = new FabricaWeb(api);
        using var cliente = web.CreateClient();

        var texto = await cliente.PostAsync(new Uri("/api/v1/asistente/chat", UriKind.Relative), new StringContent("hola", Encoding.UTF8, "text/plain"));
        var enorme = await cliente.PostAsync(new Uri("/api/v1/asistente/chat", UriKind.Relative), Json(new string('a', 300 * 1024)));

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, texto.StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, enorme.StatusCode);
        Assert.Equal(0, api.Llamadas);
    }

    [Fact]
    public async Task Mas_de_6_preguntas_por_minuto_desde_el_mismo_visitante_se_frenan_en_la_web()
    {
        var api = new ApiFalsa().Responde("/api/v1/asistente/chat", """{"texto":"ok","fuentes":[],"derivar":false,"urlContacto":""}""");
        using var web = new FabricaWeb(api);
        using var cliente = web.CreateClient();

        var estados = new List<HttpStatusCode>();
        for (var i = 0; i < 7; i++)
        {
            var r = await cliente.PostAsync(new Uri("/api/v1/asistente/chat", UriKind.Relative), Json(Pregunta));
            estados.Add(r.StatusCode);
        }

        Assert.All(estados.Take(6), e => Assert.Equal(HttpStatusCode.OK, e));
        Assert.Equal(HttpStatusCode.TooManyRequests, estados[6]);
        Assert.Equal(6, api.Llamadas);
    }

    [Fact]
    public async Task La_cabecera_lleva_a_FEPi_en_lugar_de_la_lupa_y_la_franja_tiene_desplegable_e_idiomas()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        using var cliente = web.CreateClient();
        var html = await cliente.GetStringAsync(new Uri("/", UriKind.Relative));

        Assert.Contains("data-fepi", html, StringComparison.Ordinal);
        Assert.Contains("src=\"assets/js/fepi.js?v=", html, StringComparison.Ordinal);
        Assert.Contains("href=\"assets/css/styles.css?v=", html, StringComparison.Ordinal); // cambia al cambiar el CSS: sin caché vieja
        Assert.DoesNotContain("id=\"searchBtn\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"ffaaBtn\"", html, StringComparison.Ordinal);
        foreach (var idioma in new[] { "es", "en", "fr", "de", "it", "ja", "zh" })
        {
            Assert.Contains($"data-lang=\"{idioma}\"", html, StringComparison.Ordinal);
        }
        Assert.DoesNotContain("id=\"ticker\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"proxGrid\"", html, StringComparison.Ordinal);

        // Orden de la portada: Agenda FEP justo tras la portada (antes de los reels); Calendario FEP tras Zona federado
        // y antes de la Selección (donde estaba la Agenda).
        int Pos(string id) => html.IndexOf($"id=\"{id}\"", StringComparison.Ordinal);
        Assert.True(Pos("h-evs") > 0 && Pos("h-evs") < Pos("h-reels"), "La Agenda FEP debe ir antes de los reels");
        Assert.True(Pos("h-zona") < Pos("h-tor") && Pos("h-tor") < Pos("h-sel"), "El Calendario FEP debe ir entre Zona federado y la Selección");
    }
}
