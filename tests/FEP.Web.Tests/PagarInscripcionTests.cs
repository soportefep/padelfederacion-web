using System.Net;
using System.Text.RegularExpressions;

namespace FEP.Web.Tests;

/// <summary>Pago de las parejas pendientes de un TyC Premium de menores (antes Pagar-Inscripcion.asp de la web del circuito).</summary>
public sealed partial class PagarInscripcionTests
{
    private const string Pendientes = "/api/v1/competicion/inscripciones/parejas/torneos/31320/pendientes";

    private const string Lista = """
        [{"idInscripcion":61,"categoria":"Alevín masculina","jugadores":["HUGO PRUEBA","IVAN PRUEBA"],"plaza":"TYC","importe":38,"llamar":false},
         {"idInscripcion":62,"categoria":"Infantil femenina","jugadores":["JULIA PRUEBA","EVA PRUEBA"],"plaza":null,"importe":38,"llamar":true}]
        """;

    private const string Pago = """
        {"idInscripcion":61,"idTorneo":31320,"torneo":"TyC Premium de prueba","categoria":"Alevín masculina","jugadores":["HUGO PRUEBA","IVAN PRUEBA"],
         "importe":38,"pago":{"url":"https://sis-t.redsys.es:25443/sis/realizarPago","versionFirma":"HMAC_SHA256_V1","parametros":"PARAM","firma":"FIRMA"}}
        """;

    private static async Task<(HttpStatusCode Estado, string Html)> GetAsync(HttpClient cliente, string ruta)
    {
        var r = await cliente.GetAsync(new Uri(ruta, UriKind.Relative));
        return (r.StatusCode, WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync()));
    }

    private static async Task<string> PagarAsync(HttpClient cliente, string ruta)
    {
        var (_, html) = await GetAsync(cliente, ruta);
        using var cuerpo = new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = Token().Match(html).Groups[1].Value });
        var r = await cliente.PostAsync(new Uri("/pagar-inscripcion?torneo=31320&pareja=61", UriKind.Relative), cuerpo);
        return WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/pagar-inscripcion?torneo=31320&pareja=61")]
    [InlineData("/Pagar-Inscripcion?Id=61&IdTorneo=31320")]   // la dirección de la web del circuito
    public async Task Ensena_la_pareja_y_al_continuar_lleva_a_Redsys(string ruta)
    {
        var api = new ApiFalsa().Responde(Pendientes, Lista).Responde(HttpMethod.Post, Pendientes + "/61/pago", Pago, HttpStatusCode.Created);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();

        var (estado, html) = await GetAsync(cliente, ruta);
        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("Hugo Prueba y Ivan Prueba", html, StringComparison.Ordinal);
        Assert.Contains("Alevín masculina · Plaza: TYC", html, StringComparison.Ordinal);
        Assert.Contains("38 €", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Ds_Signature", html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Metodo == "POST");   // abrirla no prepara ningún pago

        var pago = await PagarAsync(cliente, ruta);
        Assert.Contains("action=\"https://sis-t.redsys.es:25443/sis/realizarPago\"", pago, StringComparison.Ordinal);
        Assert.Contains("name=\"Ds_Signature\" value=\"FIRMA\"", pago, StringComparison.Ordinal);
        Assert.Contains("Pagar 38 € con tarjeta", pago, StringComparison.Ordinal);
    }

    [Fact]
    public async Task La_de_la_Copa_dice_que_la_inscribe_su_federacion_y_no_habla_de_menores()
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Pendientes, """
            [{"idInscripcion":61,"categoria":"Absoluta masculina","jugadores":["HUGO PRUEBA","IVAN PRUEBA"],"plaza":null,"importe":44,"llamar":false,"federacion":"FEDERACION DE PRUEBA"}]
            """));
        var (_, html) = await GetAsync(web.CreateClient(), "/pagar-inscripcion?torneo=31320&pareja=61");
        var pagina = html[html.IndexOf("<main", StringComparison.Ordinal)..html.IndexOf("</main>", StringComparison.Ordinal)];

        Assert.Contains("Vuestra federación os ha inscrito en el torneo.", pagina, StringComparison.Ordinal);
        Assert.Contains("Absoluta masculina · La inscribe: FEDERACION DE PRUEBA", pagina, StringComparison.Ordinal);
        Assert.Contains("44 €", pagina, StringComparison.Ordinal);
        Assert.Contains("Continuar al pago", pagina, StringComparison.Ordinal);
        Assert.DoesNotContain("enores", pagina, StringComparison.Ordinal);
    }

    [Fact]
    public async Task La_que_tiene_que_llamar_no_se_paga_por_la_web()
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Pendientes, Lista));
        var (_, html) = await GetAsync(web.CreateClient(), "/pagar-inscripcion?torneo=31320&pareja=62");

        Assert.Contains("llama a la federación", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Continuar al pago", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/pagar-inscripcion?torneo=31320&pareja=99", "no está pendiente de pago")]
    [InlineData("/pagar-inscripcion", "Falta la inscripción")]
    public async Task Si_no_esta_pendiente_lo_dice(string ruta, string texto)
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Pendientes, Lista));
        var (_, html) = await GetAsync(web.CreateClient(), ruta);

        Assert.Contains(texto, html, StringComparison.Ordinal);
        Assert.DoesNotContain("Continuar al pago", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_la_API_no_deja_pagar_dice_por_que()
    {
        var api = new ApiFalsa().Responde(Pendientes, Lista)
            .Responde(HttpMethod.Post, Pendientes + "/61/pago", """{"detail":"Esa inscripción no está pendiente de pago."}""", HttpStatusCode.NotFound);
        using var web = new FabricaWeb(api);
        var html = await PagarAsync(web.CreateClient(), "/pagar-inscripcion?torneo=31320&pareja=61");

        Assert.Contains("role=\"alert\">Esa inscripción no está pendiente de pago.", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Ds_Signature", html, StringComparison.Ordinal);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
