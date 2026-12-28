using System.Net;
using System.Text.RegularExpressions;
using FEP.Web.Competicion;

namespace FEP.Web.Tests;

/// <summary>Inscripción en un torneo inclusivo (antes Camp_Parejas_Inclusivo.asp y Camp_Parejas_Inclusivo_intro.asp).</summary>
public sealed partial class InscribirseInclusivoTests
{
    private const string Ruta = "/api/v1/competicion/inscripciones/inclusivo/torneos/31500";

    private static string Formulario(string? motivo = null) => $$"""
        {"idTorneo":31500,"torneo":"Inclusivo de prueba","finInscripcion":"2031-01-20T23:45:00","abierta":{{(motivo is null ? "true" : "false")}},
         "motivo":{{(motivo is null ? "null" : $"\"{motivo}\"")}},"informacion":null,"condiciones":"<p>Condiciones de prueba</p>","comunidades":[{"id":13,"nombre":"Madrid"}]}
        """;

    private const string Hecha = """
        {"idInscripcion":901,"idTorneo":31500,"torneo":"Inclusivo de prueba","jugador":"NURIA PRUEBA","licenciaNueva":true,"resguardo":false}
        """;

    private static async Task<string> PostAsync(HttpClient cliente, string ruta, Dictionary<string, string> campos)
    {
        var html = await cliente.GetStringAsync(new Uri(ruta, UriKind.Relative));
        campos["__RequestVerificationToken"] = WebUtility.HtmlDecode(Token().Match(html).Groups[1].Value);
        using var cuerpo = new FormUrlEncodedContent(campos);
        return await (await cliente.PostAsync(new Uri(ruta, UriKind.Relative), cuerpo)).Content.ReadAsStringAsync();
    }

    [Fact]
    public async Task Primero_se_elige_y_cada_formulario_pide_lo_suyo()
    {
        var api = new ApiFalsa().Responde(Ruta + "/formulario", Formulario());
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();

        var elegir = await cliente.GetStringAsync(new Uri("/inscribirse-inclusivo?torneo=31500", UriKind.Relative));
        Assert.Contains("href=\"inscribirse-inclusivo?torneo=31500&amp;tipo=silla\"", elegir, StringComparison.Ordinal);
        Assert.Contains("href=\"inscribirse-inclusivo?torneo=31500&amp;tipo=federado\"", elegir, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Dni\"", elegir, StringComparison.Ordinal);

        var silla = await cliente.GetStringAsync(new Uri("/inscribirse-inclusivo?torneo=31500&tipo=silla", UriKind.Relative));
        Assert.Contains("name=\"Comunidad\"", silla, StringComparison.Ordinal);
        Assert.Contains(">Madrid</option>", silla, StringComparison.Ordinal);
        Assert.Contains("<p>Condiciones de prueba</p>", silla, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Licencia\"", silla, StringComparison.Ordinal);
        Assert.DoesNotContain("Model.", silla, StringComparison.Ordinal);

        var federado = await cliente.GetStringAsync(new Uri("/inscribirse-inclusivo?torneo=31500&tipo=federado", UriKind.Relative));
        Assert.Contains("name=\"Licencia\"", federado, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Nombre\"", federado, StringComparison.Ordinal);
    }

    [Fact]
    public async Task En_silla_manda_los_datos_y_dice_sin_codigo_que_la_licencia_queda_pedida()
    {
        var api = new ApiFalsa().Responde(Ruta + "/formulario", Formulario()).Responde(HttpMethod.Post, Ruta, Hecha, HttpStatusCode.Created);
        using var web = new FabricaWeb(api);
        var html = await PostAsync(web.CreateClient(), "/inscribirse-inclusivo?torneo=31500&tipo=silla", new()
        {
            ["Dni"] = "00000023T", ["FechaNacimiento"] = "1995-04-03", ["Nombre"] = "Nuria", ["Apellido1"] = "Prueba", ["Genero"] = "F", ["Comunidad"] = "13", ["AceptaPrivacidad"] = "true",
        });

        Assert.Contains("Inscripción hecha", html, StringComparison.Ordinal);
        Assert.Contains("llama a la federación: <a href=\"tel:+34915103400\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Código de inscripción", html, StringComparison.Ordinal);
        Assert.DoesNotContain("eliminar-inscripcion", html, StringComparison.Ordinal);
        Assert.Contains("falta que la tramite tu federación", html, StringComparison.Ordinal);
        Assert.DoesNotContain("resguardo por email", html, StringComparison.Ordinal);   // no se ha mandado
        var cuerpo = Assert.Single(api.Peticiones, p => p.Metodo == "POST").Cuerpo;
        Assert.Contains("\"tipo\":\"silla\"", cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"idComunidad\":13", cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"fechaNacimiento\":\"1995-04-03\"", cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_no_se_puede_dice_por_que_y_conserva_lo_escrito()
    {
        var api = new ApiFalsa().Responde(Ruta + "/formulario", Formulario())
            .Responde(HttpMethod.Post, Ruta, """{"detail":"El DNI no coincide con el de su ficha en la FEP."}""", HttpStatusCode.BadRequest);
        using var web = new FabricaWeb(api);
        var html = await PostAsync(web.CreateClient(), "/inscribirse-inclusivo?torneo=31500&tipo=federado", new()
        {
            ["Licencia"] = "6001", ["Dni"] = "00000001R", ["FechaNacimiento"] = "1985-06-15", ["AceptaPrivacidad"] = "true",
        });
        Assert.Contains("El DNI no coincide", html, StringComparison.Ordinal);
        Assert.Contains("value=\"6001\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("cerrada", "La inscripción cerró el 20 de enero")]
    [InlineData("no-inclusivo", "no es del circuito inclusivo")]
    public async Task Cerrado_o_de_otro_circuito_no_hay_formulario(string motivo, string aviso)
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Ruta + "/formulario", Formulario(motivo)));
        var html = await web.CreateClient().GetStringAsync(new Uri("/inscribirse-inclusivo?torneo=31500&tipo=silla", UriKind.Relative));
        Assert.Contains(aviso, html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Dni\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Inscribirme_lleva_al_formulario_inclusivo()
    {
        var ficha = new FichaTorneo(31500, "Torneo", "Parejas", "parejas", "abs", "", null, null, null, null, "abierta", null, null, null,
            [], [], [], [], [], [], true, false, 0, true) { Inclusivo = true };
        Assert.Equal("inscribirse-inclusivo?torneo=31500", ficha.EnlaceInscripcion);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
