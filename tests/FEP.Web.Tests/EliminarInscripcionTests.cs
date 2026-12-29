using System.Net;
using System.Text.RegularExpressions;

namespace FEP.Web.Tests;

/// <summary>Eliminar la inscripción de una pareja (antes Camp_Parejas_ModInscripcion.asp y Camp_Parejas_ModInscripcionOK.asp).</summary>
public sealed partial class EliminarInscripcionTests
{
    private const string Ruta = "/api/v1/competicion/inscripciones/parejas/555";

    private static string Pareja(bool abierta = true) => $$"""
        {"id":555,"idTorneo":31321,"torneo":"Open de prueba","fechaInicio":"2027-01-27","finInscripcion":"2027-01-20T23:45:00",
         "abierta":{{(abierta ? "true" : "false")}},"jugadores":["ANA PRUEBA","LUIS PRUEBA"]}
        """;

    private static async Task<(HttpStatusCode Estado, string Html)> GetAsync(HttpClient cliente, string ruta)
    {
        var r = await cliente.GetAsync(new Uri(ruta, UriKind.Relative));
        return (r.StatusCode, await r.Content.ReadAsStringAsync());
    }

    private static async Task<(HttpStatusCode Estado, string Html)> PostAsync(HttpClient cliente, string ruta, Dictionary<string, string> campos)
    {
        var (_, html) = await GetAsync(cliente, ruta);
        var token = Token().Match(html);
        Assert.True(token.Success, "La página no lleva el token antifalsificación.");
        campos["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value);
        using var cuerpo = new FormUrlEncodedContent(campos);
        var r = await cliente.PostAsync(new Uri(ruta, UriKind.Relative), cuerpo);
        return (r.StatusCode, await r.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/eliminar-inscripcion?pareja=555")]
    [InlineData("/Camp_Parejas_ModInscripcion.asp?id=555")]     // las direcciones de la web actual
    [InlineData("/Camp_Parejas_ModInscripcionOK.asp?Id=555")]   // esta eliminaba sin código: ahora lo pide
    public async Task Pide_el_codigo_y_la_confirmacion_y_elimina(string ruta)
    {
        var api = new ApiFalsa().Responde(Ruta, Pareja()).Responde(HttpMethod.Post, Ruta + "/eliminar", "", HttpStatusCode.NoContent);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();

        var (estado, html) = await GetAsync(cliente, ruta);
        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("ANA PRUEBA y LUIS PRUEBA", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Codigo\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Confirmo\"", html, StringComparison.Ordinal);
        Assert.Contains("action=\"eliminar-inscripcion?pareja=555\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Model.", html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Metodo == "POST");

        var (_, ok) = await PostAsync(cliente, ruta, new() { ["Codigo"] = "ABC-1234", ["Confirmo"] = "true", ["Torneo"] = "31321" });
        Assert.Contains("Inscripción eliminada", ok, StringComparison.Ordinal);
        Assert.Contains("Os mandamos un aviso por email", ok, StringComparison.Ordinal);
        Assert.Contains("href=\"torneo?id=31321\"", ok, StringComparison.Ordinal);
        var post = Assert.Single(api.Peticiones, p => p.Metodo == "POST");
        Assert.Equal(Ruta + "/eliminar", post.Ruta);
        Assert.Contains("\"codigo\":\"ABC-1234\"", post.Cuerpo, StringComparison.Ordinal);
        Assert.NotNull(post.Ip);
    }

    /// <summary>Silla y torneos de 0 €: ni código ni formulario, solo el teléfono de la federación.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sin_codigo_solo_ensena_el_telefono_de_la_federacion(bool abierta)
    {
        var api = new ApiFalsa().Responde(Ruta, Pareja(abierta).Replace("\"id\":555", "\"id\":555,\"menores\":true,\"sinCodigo\":true", StringComparison.Ordinal));
        using var web = new FabricaWeb(api);
        var (estado, html) = await GetAsync(web.CreateClient(), "/eliminar-inscripcion?pareja=555");
        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("ANA PRUEBA y LUIS PRUEBA", html, StringComparison.Ordinal);
        Assert.Contains("tel:+34915103400", html, StringComparison.Ordinal);
        Assert.Contains("Llama a la federaci", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Codigo\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Confirmo\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Coach\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_confirmar_no_llama_a_la_api()
    {
        var api = new ApiFalsa().Responde(Ruta, Pareja());
        using var web = new FabricaWeb(api);
        var (_, html) = await PostAsync(web.CreateClient(), "/eliminar-inscripcion?pareja=555", new() { ["Codigo"] = "ABC-1234" });

        Assert.Contains("marca que quieres eliminarla", html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Metodo == "POST");
    }

    [Fact]
    public async Task Con_el_codigo_de_otra_pareja_lo_dice()
    {
        var api = new ApiFalsa().Responde(Ruta, Pareja())
            .Responde(HttpMethod.Post, Ruta + "/eliminar", """{"detail":"El código no es el de la inscripción de esta pareja."}""", HttpStatusCode.Forbidden);
        using var web = new FabricaWeb(api);
        var (_, html) = await PostAsync(web.CreateClient(), "/eliminar-inscripcion?pareja=555",
            new() { ["Codigo"] = "OTRO", ["Confirmo"] = "true" });

        Assert.Contains("El código no es el de la inscripción de esta pareja.", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Codigo\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Inscripción eliminada", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_la_inscripcion_cerrada_no_hay_formulario()
    {
        var api = new ApiFalsa().Responde(Ruta, Pareja(abierta: false));
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web.CreateClient(), "/eliminar-inscripcion?pareja=555");

        Assert.Contains("ya está cerrada", html, StringComparison.Ordinal);
        Assert.Contains("Si es por una lesión, llama a la federación: <a href=\"tel:+34915103400\">", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Codigo\"", html, StringComparison.Ordinal);
    }

    private const string Menores = """
        {"id":555,"idTorneo":31321,"torneo":"Menores de prueba","fechaInicio":"2027-01-27","finInscripcion":"2027-01-20T23:45:00",
         "abierta":true,"jugadores":["ANA PRUEBA","LUIS PRUEBA"],"menores":true,"coach":[{"licencia":701,"nombre":"COACH PRUEBA"}]}
        """;

    [Fact]
    public async Task En_menores_se_cambian_los_coach_con_el_codigo()
    {
        var api = new ApiFalsa().Responde(Ruta, Menores).Responde(HttpMethod.Post, Ruta + "/coach", "", HttpStatusCode.NoContent);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();

        var (_, html) = await GetAsync(cliente, "/eliminar-inscripcion?pareja=555");
        Assert.Contains("Ahora: <strong>COACH PRUEBA</strong>", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Coach\" value=\"701\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Confirmo\"", html, StringComparison.Ordinal);   // y también se puede eliminar

        var (_, ok) = await PostAsync(cliente, "/eliminar-inscripcion?handler=coach&pareja=555",
            new() { ["Codigo"] = "ABC-1234", ["Coach"] = "701", ["Coach2"] = "702", ["Torneo"] = "31321" });
        Assert.Contains("Los datos del coach se han guardado", ok, StringComparison.Ordinal);
        var post = Assert.Single(api.Peticiones, p => p.Metodo == "POST");
        Assert.Equal(Ruta + "/coach", post.Ruta);
        Assert.Contains("\"coach\":701,\"coach2\":702", post.Cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Una_licencia_de_coach_mal_escrita_no_llega_a_la_api_y_no_se_pierde()
    {
        var api = new ApiFalsa().Responde(Ruta, Menores);
        using var web = new FabricaWeb(api);
        var (_, html) = await PostAsync(web.CreateClient(), "/eliminar-inscripcion?handler=coach&pareja=555",
            new() { ["Codigo"] = "ABC-1234", ["Coach"] = "70x" });

        Assert.Contains("La licencia del coach es un número", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Coach\" value=\"70x\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Metodo == "POST");
    }

    [Fact]
    public async Task Si_la_api_no_cambia_el_coach_dice_por_que()
    {
        var api = new ApiFalsa().Responde(Ruta, Menores)
            .Responde(HttpMethod.Post, Ruta + "/coach", """{"detail":"La licencia 799 no es de un técnico/a con la licencia renovada este año."}""", HttpStatusCode.BadRequest);
        using var web = new FabricaWeb(api);
        var (_, html) = await PostAsync(web.CreateClient(), "/eliminar-inscripcion?handler=coach&pareja=555",
            new() { ["Codigo"] = "ABC-1234", ["Coach"] = "799" });

        Assert.Contains("La licencia 799 no es de un t", html, StringComparison.Ordinal);
        Assert.DoesNotContain("se han guardado", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Fuera_de_menores_no_se_ofrece_cambiar_el_coach()
    {
        var api = new ApiFalsa().Responde(Ruta, Pareja());
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web.CreateClient(), "/eliminar-inscripcion?pareja=555");

        Assert.DoesNotContain("Cambiar el coach", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Una_inscripcion_que_no_existe_da_404()
    {
        var api = new ApiFalsa().Responde(Ruta, "{}", HttpStatusCode.NotFound);
        using var web = new FabricaWeb(api);
        var (estado, html) = await GetAsync(web.CreateClient(), "/eliminar-inscripcion?pareja=555");

        Assert.Equal(HttpStatusCode.NotFound, estado);
        Assert.Contains("No encontramos la inscripción", html, StringComparison.Ordinal);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
