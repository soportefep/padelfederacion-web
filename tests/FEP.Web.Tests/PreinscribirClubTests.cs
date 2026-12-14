using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;

namespace FEP.Web.Tests;

/// <summary>Preinscripción de un club (antes Camp_Equipos_InscPrevia.asp + AltaClubAA/AC.asp + AltaSubir2.asp).</summary>
public sealed partial class PreinscribirClubTests
{
    private const string Ruta = "/api/v1/competicion/torneos/30153/preinscripcion";

    private static string Formulario(bool abierta = true, bool clubLibre = true) => $$"""
        {"idTorneo":30153,"torneo":"CTO. EQUIPOS VETERANOS","finPreinscripcion":"2099-11-30T14:00:00","abierta":{{(abierta ? "true" : "false")}},
         "motivo":{{(abierta ? "null" : "\"cerrada\"")}},"clubLibre":{{(clubLibre ? "true" : "false")}},
         "clubes":[{"id":"0012345","nombre":"CLUB DE PRUEBA"},{"id":"0011111","nombre":"OTRO CLUB"}],
         "categorias":[{"clave":"M-CAT40","genero":"M","nombre":"Masculino +40","cuota":185,"maxEquipos":3},
                       {"clave":"F-CAT35","genero":"F","nombre":"Femenino +35","cuota":185,"maxEquipos":2}]}
        """;

    private static async Task<(HttpStatusCode Estado, string Html)> GetAsync(HttpClient cliente, string ruta)
    {
        var r = await cliente.GetAsync(new Uri(ruta, UriKind.Relative));
        return (r.StatusCode, await r.Content.ReadAsStringAsync());
    }

    private static async Task<string> PostAsync(HttpClient cliente, Dictionary<string, string> campos, byte[]? pdf)
    {
        var (_, html) = await GetAsync(cliente, "/preinscribir-club?torneo=30153");
        var token = Token().Match(html);
        Assert.True(token.Success, "La página no lleva el token antifalsificación.");
        using var form = new MultipartFormDataContent { { new StringContent(WebUtility.HtmlDecode(token.Groups[1].Value)), "__RequestVerificationToken" } };
        foreach (var (k, v) in campos)
        {
            form.Add(new StringContent(v), k);
        }
        if (pdf is not null)
        {
            var f = new ByteArrayContent(pdf);
            f.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            form.Add(f, "Autorizacion", "autorizacion firmada.pdf");
        }
        var r = await cliente.PostAsync(new Uri("/preinscribir-club?torneo=30153", UriKind.Relative), form);
        return await r.Content.ReadAsStringAsync();
    }

    private static Dictionary<string, string> Campos() => new()
    {
        ["IdClub"] = "0012345", ["Nombre"] = "Ana", ["Apellidos"] = "Prueba", ["Dni"] = "12345678Z", ["Telefono"] = "600000000",
        ["Email"] = "ana@ejemplo.test", ["Equipos[M-CAT40]"] = "2", ["Equipos[F-CAT35]"] = "0", ["AceptaPrivacidad"] = "true",
    };

    [Theory]
    [InlineData("/preinscribir-club?torneo=30153")]
    [InlineData("/Camp_Equipos_InscPrevia.asp?IdTorneo=30153")]   // la dirección de la web actual
    public async Task El_formulario_tiene_los_bloques_clubes_y_categorias(string ruta)
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Ruta, Formulario()));

        var (estado, html) = await GetAsync(web.CreateClient(), ruta);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("<option value=\"0012345\">CLUB DE PRUEBA</option>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Mi club no está en la lista", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Equipos[M-CAT40]\"", html, StringComparison.Ordinal);
        Assert.Contains("data-pre-cuota=\"185\"", html, StringComparison.Ordinal);
        Assert.Contains("enctype=\"multipart/form-data\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Autorizacion\"", html, StringComparison.Ordinal);
        Assert.Contains("Responsable autorizado por el club", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Un_torneo_abierto_busca_el_club_por_su_nombre_y_manda_a_la_federacion_autonomica_si_no_esta()
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Ruta, Formulario()));

        var (_, html) = await GetAsync(web.CreateClient(), "/preinscribir-club?torneo=30153");

        Assert.Contains("Torneo abierto", html, StringComparison.Ordinal);
        Assert.Contains("data-pre-buscar", html, StringComparison.Ordinal);
        Assert.Contains("role=\"combobox\"", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"0012345\">CLUB DE PRUEBA</option>", html, StringComparison.Ordinal);   // de aquí salen las sugerencias
        Assert.Contains("ponte en contacto con la federación autonómica correspondiente", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"NombreClub\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Un_torneo_cerrado_solo_tiene_el_desplegable_con_sus_clubes()
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Ruta, Formulario(clubLibre: false)));

        var (_, html) = await GetAsync(web.CreateClient(), "/preinscribir-club?torneo=30153");

        Assert.Contains("Torneo cerrado", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"0011111\">OTRO CLUB</option>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-pre-buscar", html, StringComparison.Ordinal);
        Assert.DoesNotContain("federación autonómica", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Fuera_de_plazo_lo_dice_y_no_hay_formulario()
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Ruta, Formulario(abierta: false)));

        var (_, html) = await GetAsync(web.CreateClient(), "/preinscribir-club?torneo=30153");

        Assert.Contains("El plazo de preinscripción terminó el 30 de noviembre", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Autorizacion\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Manda_la_preinscripcion_con_el_pdf_y_ensena_el_pago()
    {
        var api = new ApiFalsa().Responde(Ruta, Formulario())
            .Responde(HttpMethod.Post, Ruta, """{"id":900,"club":"CLUB DE PRUEBA","equipos":2,"importe":370,"urlPago":"https://pago.test/?Id=900","emailEnviado":true}""", HttpStatusCode.Created);
        using var web = new FabricaWeb(api);

        var html = await PostAsync(web.CreateClient(), Campos(), Encoding.ASCII.GetBytes("%PDF-1.7 prueba"));

        Assert.Contains("Preinscripción hecha", html, StringComparison.Ordinal);
        Assert.Contains("action=\"pago-equipos\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Tipo\" value=\"preinscripcion\"><input type=\"hidden\" name=\"Id\" value=\"900\"", html, StringComparison.Ordinal);
        Assert.Contains("Pagar 370 € con tarjeta", html, StringComparison.Ordinal);
        var post = Assert.Single(api.Peticiones, p => p.Metodo == "POST");
        Assert.Contains("\"idClub\":\"0012345\"", post.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"equipos\":{\"M-CAT40\":2}", post.Cuerpo, StringComparison.Ordinal);   // sin las categorías a 0
        Assert.Contains("%PDF-1.7 prueba", post.Cuerpo, StringComparison.Ordinal);
        Assert.NotNull(post.Ip);
    }

    [Fact]
    public async Task Sin_pdf_no_llama_a_la_api()
    {
        var api = new ApiFalsa().Responde(Ruta, Formulario());
        using var web = new FabricaWeb(api);

        var html = await PostAsync(web.CreateClient(), Campos(), null);

        Assert.Contains("Adjunta la autorización del club", html, StringComparison.Ordinal);
        Assert.Contains("value=\"Ana\"", html, StringComparison.Ordinal);   // no se pierde lo escrito
        Assert.DoesNotContain(api.Peticiones, p => p.Metodo == "POST");
    }

    [Fact]
    public async Task Si_la_api_dice_que_ya_esta_preinscrito_lo_ensena()
    {
        var api = new ApiFalsa().Responde(Ruta, Formulario())
            .Responde(HttpMethod.Post, Ruta, """{"detail":"Tu club ya está preinscrito en este torneo.","motivo":"ya-preinscrito"}""", HttpStatusCode.Conflict);
        using var web = new FabricaWeb(api);

        var html = await PostAsync(web.CreateClient(), Campos(), Encoding.ASCII.GetBytes("%PDF-1.7"));

        Assert.Contains("Tu club ya está preinscrito en este torneo.", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"0012345\" selected=\"selected\">", html, StringComparison.Ordinal);
    }

    private static string Detalle(string documentos) => $$"""
        {"id":30153,"federacion":0,"nombre":"CTO. EQUIPOS VETERANOS","fechaInicio":"2099-12-11","fechaFin":"2099-12-13",
         "finInscripcion":"2099-11-30T14:00:00","finInscripcionJugadores":null,"tipo":"EQUIPOS","modalidad":"VETERANOS",
         "ciudad":"Zaragoza","provincia":50,"club":null,"cartelUrl":null,"pagoTpv":false,"wildcard":false,"entrenadores":0,
         "infoAdicional":null,"infoInscripcion":null,"observaciones":null,"infoImagen":null,"infoSeguridad":null,
         "categorias":[],"jueces":[],"documentos":[{{documentos}}]}
        """;

    [Fact]
    public async Task Con_la_plantilla_entre_los_documentos_hay_un_boton_para_descargarla()
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Ruta, Formulario())
            .Responde("/api/v1/competicion/torneos/30153", Detalle("""
                {"nombre":"Normativa","url":"https://www.padelfederacion.es/docs/normativa.pdf"},
                {"nombre":"AUTORIZACIÓN DEL CLUB","url":"https://www.padelfederacion.es/docs/autorizacion-club.pdf"}
                """)));

        var (_, html) = await GetAsync(web.CreateClient(), "/preinscribir-club?torneo=30153");

        Assert.Contains("href=\"https://www.padelfederacion.es/docs/autorizacion-club.pdf\" target=\"_blank\" rel=\"noopener\" download>", html, StringComparison.Ordinal);
        Assert.Contains("Descargar la plantilla de autorización", html, StringComparison.Ordinal);
        Assert.DoesNotContain("aún no tiene publicada la plantilla", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("", false)]
    [InlineData("""{"nombre":"Normativa","url":"https://www.padelfederacion.es/n.pdf"}""", true)]
    public async Task Sin_plantilla_propia_enlaza_la_de_los_torneos_abiertos_o_la_de_los_cerrados(string documentos, bool abierto)
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Ruta, Formulario(clubLibre: abierto))
            .Responde("/api/v1/competicion/torneos/30153", Detalle(documentos)));

        var (_, html) = await GetAsync(web.CreateClient(), "/preinscribir-club?torneo=30153");

        Assert.Contains("Descargar la plantilla de autorización", html, StringComparison.Ordinal);
        Assert.Contains($"href=\"{(abierto ? FEP.Web.Pages.PreinscribirClubModel.PlantillaAbiertos : FEP.Web.Pages.PreinscribirClubModel.PlantillaCerrados)}\"",
            html, StringComparison.Ordinal);
        Assert.DoesNotContain(abierto ? "veteranos40-35abs" : "Autorizacion-230926", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Autorización del club|Autorización menores", "Autorización del club")]
    [InlineData("Autorización menores|AUTORIZACION EQUIPOS", "AUTORIZACION EQUIPOS")]
    [InlineData("Autorización padres o tutores|Normativa", null)]
    [InlineData("Normativa|Cartel", null)]
    public void La_plantilla_es_la_autorizacion_del_club_y_no_la_de_los_jugadores(string nombres, string? esperada)
    {
        var docs = nombres.Split('|').Select(n => new FEP.Web.Api.DocumentoTorneoDto(n, "https://x.test/" + n));
        Assert.Equal(esperada, FEP.Web.Pages.PreinscribirClubModel.PlantillaDe(docs)?.Nombre);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
