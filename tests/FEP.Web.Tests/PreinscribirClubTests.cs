using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;

namespace FEP.Web.Tests;

/// <summary>Preinscripción de un club (antes Camp_Equipos_InscPrevia.asp + AltaClubAA/AC.asp + AltaSubir2.asp).</summary>
public sealed partial class PreinscribirClubTests
{
    private const string Ruta = "/api/v1/competicion/torneos/30153/preinscripcion";

    private const string RutaPago = "/api/v1/competicion/equipos/pagos/preinscripciones/900";

    private const string Hecha = """{"id":900,"club":"CLUB DE PRUEBA","equipos":2,"importe":370,"urlPago":"https://pago.test/?Id=900","emailEnviado":true,"formaPago":"P"}""";

    private static string Formulario(bool abierta = true, bool clubLibre = true, bool soloRenovados = false) => $$"""
        {"idTorneo":30153,"torneo":"CTO. EQUIPOS VETERANOS","finPreinscripcion":"2099-11-30T14:00:00","abierta":{{(abierta ? "true" : "false")}},
         "motivo":{{(abierta ? "null" : "\"cerrada\"")}},"clubLibre":{{(clubLibre ? "true" : "false")}},
         "clubes":[{"id":"0012345","nombre":"CLUB DE PRUEBA"},{"id":"0011111","nombre":"OTRO CLUB"}],
         "categorias":[{"clave":"M-CAT40","genero":"M","nombre":"Masculino +40","cuota":185,"maxEquipos":3},
                       {"clave":"F-CAT35","genero":"F","nombre":"Femenino +35","cuota":185,"maxEquipos":2}],
         "cuenta":"ES00 0000 0000 0000 0000 0000","soloRenovados":{{(soloRenovados ? "true" : "false")}}}
        """;

    private static async Task<(HttpStatusCode Estado, string Html)> GetAsync(HttpClient cliente, string ruta)
    {
        var r = await cliente.GetAsync(new Uri(ruta, UriKind.Relative));
        return (r.StatusCode, await r.Content.ReadAsStringAsync());
    }

    private static async Task<string> PostAsync(HttpClient cliente, Dictionary<string, string> campos, byte[]? pdf, byte[]? justificante = null)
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
        if (justificante is not null)
        {
            form.Add(new ByteArrayContent(justificante), "Justificante", "pago.pdf");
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
        Assert.Contains("name=\"Equipos[M-CAT40]\"", html, StringComparison.Ordinal);
        Assert.Contains("data-pre-cuota=\"185\"", html, StringComparison.Ordinal);
        Assert.Contains("enctype=\"multipart/form-data\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Autorizacion\"", html, StringComparison.Ordinal);
        Assert.Contains("Responsable autorizado por el club", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Un_torneo_abierto_busca_el_club_por_su_nombre_y_deja_escribirlo_si_no_esta()
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Ruta, Formulario()));

        var (_, html) = await GetAsync(web.CreateClient(), "/preinscribir-club?torneo=30153");

        Assert.Contains("Torneo abierto", html, StringComparison.Ordinal);
        Assert.Contains("data-pre-buscar", html, StringComparison.Ordinal);
        Assert.Contains("role=\"combobox\"", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"0012345\">CLUB DE PRUEBA</option>", html, StringComparison.Ordinal);   // de aquí salen las sugerencias
        Assert.Contains("Mi club no está en la lista", html, StringComparison.Ordinal);
        Assert.Contains("name=\"NombreClub\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, "\"idClub\":\"0099999\",\"nombreClub\":\"Club Nuevo\"")]
    [InlineData(false, "\"idClub\":\"0012345\",\"nombreClub\":null")]   // sin marcar, vale el de la lista
    public async Task Un_club_que_no_esta_en_la_lista_se_manda_con_su_nombre(bool noEsta, string esperado)
    {
        var api = new ApiFalsa().Responde(Ruta, Formulario()).Responde(HttpMethod.Post, Ruta, Hecha, HttpStatusCode.Created);
        using var web = new FabricaWeb(api);
        var campos = Campos();
        campos["NombreClub"] = "Club Nuevo";
        campos["ClubNoEsta"] = noEsta ? "true" : "false";

        var html = await PostAsync(web.CreateClient(), campos, Encoding.ASCII.GetBytes("%PDF-1.7 prueba"));

        Assert.Contains(esperado, Assert.Single(api.Peticiones, p => p.Metodo == "POST" && p.Ruta == Ruta).Cuerpo, StringComparison.Ordinal);
        Assert.Equal(noEsta, html.Contains("Como tu club no estaba en la lista", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Un_torneo_cerrado_solo_tiene_el_desplegable_con_sus_clubes()
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Ruta, Formulario(clubLibre: false)));

        var (_, html) = await GetAsync(web.CreateClient(), "/preinscribir-club?torneo=30153");

        Assert.Contains("Torneo cerrado", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"0011111\">OTRO CLUB</option>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-pre-buscar", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"NombreClub\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("federación autonómica", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Un_torneo_para_clubes_renovados_lo_dice_y_no_deja_escribir_otro()
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Ruta, Formulario(clubLibre: false, soloRenovados: true)));

        var (_, html) = await GetAsync(web.CreateClient(), "/preinscribir-club?torneo=30153");

        Assert.Contains("los clubes que han renovado su licencia de club este año", html, StringComparison.Ordinal);
        Assert.DoesNotContain("invitados", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"ClubNoEsta\"", html, StringComparison.Ordinal);
        Assert.Contains(FEP.Web.Pages.PreinscribirClubModel.PlantillaAbiertos, html, StringComparison.Ordinal);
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

        // Aquí el pago no se ha podido preparar al momento: queda el botón que lo vuelve a intentar.
        Assert.Contains("Último paso: el pago", html, StringComparison.Ordinal);
        Assert.Contains("action=\"pago-equipos\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Tipo\" value=\"preinscripcion\"><input type=\"hidden\" name=\"Id\" value=\"900\"", html, StringComparison.Ordinal);
        Assert.Contains("Pagar 370 € con tarjeta", html, StringComparison.Ordinal);
        var post = Assert.Single(api.Peticiones, p => p.Metodo == "POST" && p.Ruta == Ruta);
        Assert.Contains("\"idClub\":\"0012345\"", post.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"equipos\":{\"M-CAT40\":2}", post.Cuerpo, StringComparison.Ordinal);   // sin las categorías a 0
        Assert.Contains("%PDF-1.7 prueba", post.Cuerpo, StringComparison.Ordinal);
        Assert.NotNull(post.Ip);
    }

    [Fact]
    public async Task Con_tarjeta_el_pago_de_Redsys_va_seguido_en_el_mismo_proceso()
    {
        var api = new ApiFalsa().Responde(Ruta, Formulario()).Responde(HttpMethod.Post, Ruta, Hecha, HttpStatusCode.Created)
            .Responde(HttpMethod.Post, RutaPago, """
                {"tipo":"preinscripcion","id":900,"idTorneo":30153,"torneo":"CTO.","concepto":"Preinscripción de CLUB DE PRUEBA","importe":370,
                 "pago":{"url":"https://sis-t.redsys.es:25443/sis/realizarPago","versionFirma":"HMAC_SHA256_V1","parametros":"eyJ9","firma":"FIRMA"}}
                """, HttpStatusCode.Created);
        using var web = new FabricaWeb(api);

        var html = await PostAsync(web.CreateClient(), Campos(), Encoding.ASCII.GetBytes("%PDF-1.7"));

        Assert.Contains("Último paso: el pago", html, StringComparison.Ordinal);
        Assert.Contains("action=\"https://sis-t.redsys.es:25443/sis/realizarPago\"", html, StringComparison.Ordinal);
        Assert.Contains("Pagar 370 € con tarjeta", html, StringComparison.Ordinal);
        Assert.Contains("la preinscripción no vale", html, StringComparison.Ordinal);
        Assert.Contains("href=\"pago-equipos?preinscripcion=900\">Pagar por transferencia", html, StringComparison.Ordinal);
        Assert.Contains("\"formaPago\":\"P\"", api.Peticiones.Single(p => p.Metodo == "POST" && p.Ruta == Ruta).Cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Por_transferencia_manda_el_justificante_y_no_pide_mas_pago()
    {
        var api = new ApiFalsa().Responde(Ruta, Formulario())
            .Responde(HttpMethod.Post, Ruta, Hecha.Replace("\"formaPago\":\"P\"", "\"formaPago\":\"T\"", StringComparison.Ordinal), HttpStatusCode.Created);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        var (_, formulario) = await GetAsync(cliente, "/preinscribir-club?torneo=30153");
        Assert.Contains("ES00 0000 0000 0000 0000 0000", formulario, StringComparison.Ordinal);
        Assert.Contains("name=\"FormaPago\" value=\"T\"", formulario, StringComparison.Ordinal);

        var campos = Campos();
        campos["FormaPago"] = "T";
        var html = await PostAsync(cliente, campos, Encoding.ASCII.GetBytes("%PDF-1.7 autorizacion"), Encoding.ASCII.GetBytes("%PDF-1.7 justificante"));

        Assert.Contains("Pago por transferencia: 370 €", html, StringComparison.Ordinal);
        Assert.DoesNotContain("con tarjeta</button>", html, StringComparison.Ordinal);
        var post = Assert.Single(api.Peticiones, p => p.Metodo == "POST");
        Assert.Contains("\"formaPago\":\"T\"", post.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"iniciada\":\"20", post.Cuerpo, StringComparison.Ordinal);   // para lo que se esté subiendo a la hora de cierre
        Assert.Contains("%PDF-1.7 justificante", post.Cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_mismo_envio_repetido_no_guarda_otra_solicitud_pero_un_formulario_nuevo_si()
    {
        var api = new ApiFalsa().Responde(Ruta, Formulario()).Responde(HttpMethod.Post, Ruta, Hecha, HttpStatusCode.Created);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        var campos = Campos();
        campos["Envio"] = "0f8fad5bd9cb469fa16570867728950e";

        await PostAsync(cliente, campos, Encoding.ASCII.GetBytes("%PDF-1.7"));
        var repetido = await PostAsync(cliente, campos, Encoding.ASCII.GetBytes("%PDF-1.7"));
        Assert.Contains("preinscripción nº <b>900</b>", repetido, StringComparison.Ordinal);
        Assert.Single(api.Peticiones, p => p.Metodo == "POST" && p.Ruta == Ruta);

        campos["Envio"] = "7c9e6679742540de944be07fc1f90ae7";
        await PostAsync(cliente, campos, Encoding.ASCII.GetBytes("%PDF-1.7"));
        Assert.Equal(2, api.Peticiones.Count(p => p.Metodo == "POST" && p.Ruta == Ruta));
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
    public async Task Con_importe_cero_no_pide_ningun_pago()
    {
        var api = new ApiFalsa().Responde(Ruta, Formulario())
            .Responde(HttpMethod.Post, Ruta, """{"id":900,"club":"CLUB DE PRUEBA","equipos":2,"importe":0,"urlPago":"https://pago.test/?Id=900","emailEnviado":true}""", HttpStatusCode.Created);
        using var web = new FabricaWeb(api);

        var html = await PostAsync(web.CreateClient(), Campos(), Encoding.ASCII.GetBytes("%PDF-1.7"));

        Assert.Contains("Preinscripción hecha", html, StringComparison.Ordinal);
        Assert.DoesNotContain("action=\"pago-equipos\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("y el pago", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, "La federación ya ha recibido un aviso. Referencia: AB12CD34.")]   // lo dice la API
    [InlineData(HttpStatusCode.InternalServerError, "llama a la federación: 915 103 400")]                             // la API no ha podido
    public async Task Si_falla_al_guardar_lo_dice_claro_y_no_pierde_lo_escrito(HttpStatusCode estado, string esperado)
    {
        var api = new ApiFalsa().Responde(Ruta, Formulario())
            .Responde(HttpMethod.Post, Ruta, """{"detail":"La federación ya ha recibido un aviso. Referencia: AB12CD34.","motivo":"fallo"}""", estado);
        using var web = new FabricaWeb(api);

        var html = await PostAsync(web.CreateClient(), Campos(), Encoding.ASCII.GetBytes("%PDF-1.7"));

        Assert.Contains(esperado, html, StringComparison.Ordinal);
        Assert.Contains("value=\"Ana\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_despues_de_fallar_tampoco_hay_formulario_el_aviso_no_se_pierde()
    {
        var api = new ApiFalsa().Responde(Ruta, Formulario())
            .Responde(HttpMethod.Post, Ruta, """{"detail":"La federación ya ha recibido un aviso.","motivo":"fallo"}""", HttpStatusCode.ServiceUnavailable);
        api.AlRecibirPost = () => api.Responde(Ruta, "{}", HttpStatusCode.InternalServerError);   // la base de datos sigue caída
        using var web = new FabricaWeb(api);

        var html = await PostAsync(web.CreateClient(), Campos(), Encoding.ASCII.GetBytes("%PDF-1.7"));

        Assert.Contains("No se ha podido hacer la preinscripción", html, StringComparison.Ordinal);
        Assert.Contains("La federación ya ha recibido un aviso.", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_la_api_no_contesta_a_tiempo_avisa_de_que_puede_estar_guardada()
    {
        var api = new ApiFalsa { SinRespuesta = true }.Responde(Ruta, Formulario());
        using var web = new FabricaWeb(api);

        var html = await PostAsync(web.CreateClient(), Campos(), Encoding.ASCII.GetBytes("%PDF-1.7"));

        Assert.Contains("no sabemos si se ha guardado", html, StringComparison.Ordinal);
        Assert.Contains("value=\"Ana\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Al_preinscribirse_el_club_sale_ya_en_la_lista_aunque_estuviera_en_cache()
    {
        const string lista = "/api/v1/competicion/torneos/30153/clubes-preinscritos";
        var api = new ApiFalsa().Responde(Ruta, Formulario())
            .Responde(HttpMethod.Post, Ruta, """{"id":900,"club":"CLUB DE PRUEBA","equipos":2,"importe":370,"urlPago":"https://pago.test/?Id=900","emailEnviado":true}""", HttpStatusCode.Created)
            .Responde(lista, """{"idTorneo":30153,"torneo":"CTO.","modalidad":"VETERANOS","porFederacion":false,"clubes":[]}""");
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        await GetAsync(cliente, "/clubes-preinscritos?torneo=30153");

        await PostAsync(cliente, Campos(), Encoding.ASCII.GetBytes("%PDF-1.7"));
        await GetAsync(cliente, "/clubes-preinscritos?torneo=30153");

        Assert.Equal(2, api.Peticiones.Count(p => p.Ruta == lista));
    }

    [Fact]
    public async Task Sin_categorias_abiertas_lo_dice_y_no_hay_formulario()
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Ruta, """
            {"idTorneo":30153,"torneo":"CTO.","finPreinscripcion":"2099-11-30T14:00:00","abierta":true,"motivo":null,"clubLibre":true,
             "clubes":[{"id":"0012345","nombre":"CLUB DE PRUEBA"}],"categorias":[]}
            """));

        var (_, html) = await GetAsync(web.CreateClient(), "/preinscribir-club?torneo=30153");

        Assert.Contains("todavía no tiene categorías abiertas", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Autorizacion\"", html, StringComparison.Ordinal);
    }

    /// <summary>Tarda lo que se le diga, para probar los tiempos de espera.</summary>
    private sealed class Lento(TimeSpan tarda) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(tarda, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task La_preinscripcion_espera_mas_que_las_demas_peticiones()
    {
        using var http = new HttpClient(new FEP.Web.Certificados.EsperaApi(TimeSpan.FromMilliseconds(50)) { InnerHandler = new Lento(TimeSpan.FromMilliseconds(400)) });
        using var larga = new HttpRequestMessage(HttpMethod.Post, "http://api.test/");
        larga.Options.Set(FEP.Web.Certificados.EsperaApi.Larga, true);

        Assert.Equal(HttpStatusCode.OK, (await http.SendAsync(larga)).StatusCode);
        await Assert.ThrowsAnyAsync<TaskCanceledException>(() => http.GetAsync(new Uri("http://api.test/")));
    }

    [Fact]
    public async Task Si_la_api_no_la_acepta_ensena_el_motivo_y_no_pierde_lo_elegido()
    {
        var api = new ApiFalsa().Responde(Ruta, Formulario())
            .Responde(HttpMethod.Post, Ruta, """{"detail":"El plazo de preinscripción de este torneo ya ha terminado.","motivo":"cerrada"}""", HttpStatusCode.Conflict);
        using var web = new FabricaWeb(api);

        var html = await PostAsync(web.CreateClient(), Campos(), Encoding.ASCII.GetBytes("%PDF-1.7"));

        Assert.Contains("El plazo de preinscripción de este torneo ya ha terminado.", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"0012345\" selected=\"selected\">", html, StringComparison.Ordinal);
    }

    private static string Detalle(string documentos, string modalidad = "VETERANOS") => $$"""
        {"id":30153,"federacion":0,"nombre":"CTO. EQUIPOS VETERANOS","fechaInicio":"2099-12-11","fechaFin":"2099-12-13",
         "finInscripcion":"2099-11-30T14:00:00","finInscripcionJugadores":null,"tipo":"EQUIPOS","modalidad":"{{modalidad}}",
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Un_torneo_de_menores_enlaza_la_plantilla_de_menores(bool abierto)
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Ruta, Formulario(clubLibre: abierto))
            .Responde("/api/v1/competicion/torneos/30153", Detalle("", "MENORES")));

        var (_, html) = await GetAsync(web.CreateClient(), "/preinscribir-club?torneo=30153");

        Assert.Contains($"href=\"{FEP.Web.Pages.PreinscribirClubModel.PlantillaMenores}\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Los_clubes_que_se_llaman_igual_se_distinguen_por_su_localidad_o_su_codigo()
    {
        var e = FEP.Web.Pages.PreinscribirClubModel.Etiquetas(
        [
            new("1", "Único", "Madrid", "Madrid"),
            new("2", "C.D. Pádel Sur", "Elda", "Alicante"), new("3", "CD PADEL SUR", "Lugo", "Lugo"), new("4", "C.D PADEL SUR", "Vigo", "Pontevedra"),
            new("5", "Anna", "Anna", "Valencia"), new("6", "ANNA", "ANNA", "VALENCIA"),
            new("7", "Sin sitio"), new("8", "Sin sitio"),
        ]);

        Assert.Equal("Único", e["1"]);
        Assert.Equal("C.D. Pádel Sur (Elda, Alicante)", e["2"]);
        Assert.Equal("C.D PADEL SUR (Vigo, Pontevedra)", e["4"]);
        Assert.Equal("Anna (Anna, Valencia) · código 5", e["5"]);
        Assert.Equal("ANNA (ANNA, VALENCIA) · código 6", e["6"]);
        Assert.Equal("Sin sitio · código 7", e["7"]);
        Assert.Equal(8, e.Values.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task Si_el_club_ya_esta_preinscrito_la_pagina_lleva_el_aviso_y_la_ventana()
    {
        var json = Formulario().Replace("{\"id\":\"0012345\",\"nombre\":\"CLUB DE PRUEBA\"}",
            "{\"id\":\"0012345\",\"nombre\":\"CLUB DE PRUEBA\",\"preinscrito\":{\"solicitudes\":1,\"masculinos\":2,\"femeninos\":0,\"mixtos\":0}}", StringComparison.Ordinal);
        using var web = new FabricaWeb(new ApiFalsa().Responde(Ruta, json));

        var (_, html) = await GetAsync(web.CreateClient(), "/preinscribir-club?torneo=30153");

        Assert.Contains("<option value=\"0012345\">CLUB DE PRUEBA</option>", html, StringComparison.Ordinal);
        Assert.Matches("<script type=\"application/json\" data-pre-ya-datos>\\{\"0012345\":\"Este club ya tiene una preinscripci[^\"]+2 equipos masculinos\\.\"\\}</script>", html);
        Assert.DoesNotContain("0011111\":", html, StringComparison.Ordinal);
        Assert.Contains("<dialog class=\"pre-ya\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-pre-ya-nota", html, StringComparison.Ordinal);   // solo si ya viene elegido
    }

    [Theory]
    [InlineData(1, 2, 1, 0, "Este club ya tiene una preinscripción en este torneo con 3 equipos: 2 masculinos y 1 femenino.")]
    [InlineData(2, 1, 0, 0, "Este club ya tiene 2 preinscripciones en este torneo con 1 equipo masculino.")]
    [InlineData(1, 0, 3, 1, "Este club ya tiene una preinscripción en este torneo con 4 equipos: 3 femeninos y 1 mixto.")]
    [InlineData(1, 0, 0, 0, "Este club ya tiene una preinscripción en este torneo.")]
    public void El_aviso_dice_cuantas_preinscripciones_y_equipos_tiene_ya_el_club(int solicitudes, int m, int f, int x, string aviso) =>
        Assert.Equal(aviso, FEP.Web.Pages.PreinscribirClubModel.AvisoYaPreinscrito(new(solicitudes, m, f, x), FEP.Web.Competicion.AltaClub.ConPreinscripcion));

    [Fact]
    public void Sin_preinscripciones_no_hay_aviso_y_sin_preinscripcion_aparte_habla_de_inscripciones()
    {
        Assert.Null(FEP.Web.Pages.PreinscribirClubModel.AvisoYaPreinscrito(null, FEP.Web.Competicion.AltaClub.ConPreinscripcion));
        Assert.Null(FEP.Web.Pages.PreinscribirClubModel.AvisoYaPreinscrito(new(0, 0, 0, 0), FEP.Web.Competicion.AltaClub.ConPreinscripcion));
        Assert.Equal("Este club ya tiene 2 inscripciones en este torneo con 2 equipos femeninos.",
            FEP.Web.Pages.PreinscribirClubModel.AvisoYaPreinscrito(new(2, 0, 2, 0), FEP.Web.Competicion.AltaClub.SinPreinscripcion));
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
