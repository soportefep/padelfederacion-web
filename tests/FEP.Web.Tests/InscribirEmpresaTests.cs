using System.Net;
using System.Text.RegularExpressions;

namespace FEP.Web.Tests;

/// <summary>Inscripción de una empresa en un torneo de empresas (<c>/inscribir-empresa</c>, antes Empr_Equipos.asp).</summary>
public sealed partial class InscribirEmpresaTests
{
    private const string Ruta = "/api/v1/competicion/torneos/40001/empresas";

    private const string Formulario = """
        {"idTorneo":40001,"torneo":"CTO. ESPAÑA EMPRESAS","cierre":"2099-12-20T14:00:00","abierta":true,"pagoConTarjeta":true,"iva":0.21,
         "modalidades":[{"genero":"M","nombre":"Masculina (equipos)","porParejas":false,"minimo":8,"maximo":12,"precioBase":150,"precioPorUnidad":25},
                        {"genero":"F","nombre":"Femenina (parejas)","porParejas":true,"minimo":1,"maximo":20,"precioBase":0,"precioPorUnidad":100}],
         "cuenta":null}
        """;

    private const string Hecha = """
        {"idEquipo":8000,"idAcceso":700,"codigo":"40001-M-123456","empresa":"ACME","jugadores":8,"precio":350,"importe":423.5,
         "formaPago":"P","urlPago":"https://web/pago-equipos?empresa=700","emailEnviado":true}
        """;

    [Fact]
    public async Task Ensena_el_formulario_y_la_direccion_antigua_lleva_a_el()
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Ruta, Formulario));
        var html = await (await web.CreateClient().GetAsync(new Uri("/Empr_Equipos.asp?idtorneo=40001", UriKind.Relative))).Content.ReadAsStringAsync();

        Assert.Contains("Inscripción de la empresa", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Masculina[15].Licencia\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Femenina[19].Licencia\"", html, StringComparison.Ordinal);
        Assert.Contains("value=\"P\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Inscribe_con_los_jugadores_de_la_modalidad_elegida_y_ofrece_pagar()
    {
        var api = new ApiFalsa().Responde(Ruta, Formulario).Responde(HttpMethod.Post, Ruta, Hecha, HttpStatusCode.Created);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        var pagina = await (await cliente.GetAsync(new Uri("/inscribir-empresa?torneo=40001", UriKind.Relative))).Content.ReadAsStringAsync();
        var token = WebUtility.HtmlDecode(Token().Match(pagina).Groups[1].Value);

        using var form = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new StringContent("ACME"), "Empresa" },
            { new StringContent("M"), "Genero" },
            { new StringContent("P"), "FormaPago" },
            { new StringContent("true"), "AceptaCondiciones" },
            { new StringContent("101"), "Masculina[0].Licencia" },
            { new StringContent("L"), "Masculina[0].Talla" },
            { new StringContent("12345678Z"), "Masculina[1].Dni" },
            { new StringContent("Eva"), "Masculina[1].Nombre" },
            { new StringContent("1990-03-03"), "Masculina[1].Nacimiento" },
            { new StringContent("999"), "Femenina[0].Licencia" },   // de la otra modalidad: no se manda
        };
        var html = await (await cliente.PostAsync(new Uri("/inscribir-empresa?torneo=40001", UriKind.Relative), form)).Content.ReadAsStringAsync();

        Assert.Contains("40001-M-123456", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Tipo\" value=\"empresa\"", html, StringComparison.Ordinal);
        Assert.Contains("423,50 €", html, StringComparison.Ordinal);
        var post = Assert.Single(api.Peticiones, p => p.Metodo == "POST");
        var cuerpo = post.Cuerpo ?? "";
        Assert.Contains("101", cuerpo, StringComparison.Ordinal);
        Assert.Contains("1990-03-03", cuerpo, StringComparison.Ordinal);
        Assert.DoesNotContain("999", cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Un_torneo_que_no_es_de_empresas_lo_dice()
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde("/api/v1/competicion/torneos/30153/empresas", """{"status":404}""", HttpStatusCode.NotFound));
        var r = await web.CreateClient().GetAsync(new Uri("/inscribir-empresa?torneo=30153", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        Assert.Contains("No es un torneo de empresas", await r.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
