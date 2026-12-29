using System.Net;
using System.Text.RegularExpressions;
using FEP.Web.Certificados;

namespace FEP.Web.Tests;

/// <summary>
/// Firma de las autorizaciones y certificado del capitán/a, los coach y los jueces-árbitros de los torneos por equipos
/// (antes Camp_Equipos_Firmar_Capitan/Coach/Arbitros_Acceso.asp y los PDF de gestion/).
/// </summary>
public sealed partial class ResponsablesEquipoTests
{
    private const string Capitan = "/api/v1/competicion/responsables/capitan/72211";
    private const string Coach = "/api/v1/competicion/responsables/coach/72211/2";
    private const string Arbitro = "/api/v1/competicion/responsables/arbitros/5";

    private static string Responsable(string rol, string estado = "abierta", bool firmado = false) => $$"""
        {"rol":"{{rol}}","id":72211,"hueco":{{(rol == "coach" ? "2" : "null")}},"idTorneo":7221,"torneo":"Cto. Equipos (prueba)",
         "equipo":"Equipo Prueba","nombre":"Carmen Prueba","fechaInicio":"2026-12-18","estado":"{{estado}}","firmado":{{(firmado ? "true" : "false")}}}
        """;

    private static async Task<(HttpStatusCode Estado, string Html)> GetAsync(HttpClient cliente, string ruta)
    {
        var r = await cliente.GetAsync(new Uri(ruta, UriKind.Relative));
        return (r.StatusCode, await r.Content.ReadAsStringAsync());
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient cliente, string ruta, Dictionary<string, string> campos)
    {
        var (_, html) = await GetAsync(cliente, ruta);
        var token = Token().Match(html);
        Assert.True(token.Success, "La página no lleva el token antifalsificación.");
        campos["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value);
        using var cuerpo = new FormUrlEncodedContent(campos);
        return await cliente.PostAsync(new Uri(ruta, UriKind.Relative), cuerpo);
    }

    [Fact]
    public async Task El_capitan_firma_con_el_codigo_del_equipo()
    {
        var api = new ApiFalsa().Responde(Capitan, Responsable("capitan"))
            .Responde(HttpMethod.Post, Capitan + "/firma", Responsable("capitan", firmado: true));
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();

        var (estado, html) = await GetAsync(cliente, "/firmar-responsable?rol=capitan&equipo=72211");
        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("Código del equipo", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Lopd\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Clave personal", html, StringComparison.Ordinal);
        Assert.DoesNotContain("La clave personal de tu licencia", html, StringComparison.Ordinal);
        Assert.Contains("Firma con el código", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Model.", html, StringComparison.Ordinal);

        var r = await PostAsync(cliente, "/firmar-responsable?rol=capitan&equipo=72211", new() { ["Clave"] = "CodCap1", ["Lopd"] = "true", ["Imagenes"] = "S" });
        var ok = await r.Content.ReadAsStringAsync();
        Assert.Contains("Autorizaciones firmadas", ok, StringComparison.Ordinal);
        Assert.Contains("href=\"certificado-responsable?rol=capitan&amp;equipo=72211\"", ok, StringComparison.Ordinal);
        var post = Assert.Single(api.Peticiones, p => p.Metodo == "POST");
        Assert.Contains("\"clave\":\"CodCap1\"", post.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"aceptaImagenes\":true", post.Cuerpo, StringComparison.Ordinal);
        Assert.NotNull(post.Ip);
    }

    [Fact]
    public async Task El_coach_firma_con_la_clave_de_su_licencia_de_tecnico_y_ve_por_que_no()
    {
        var api = new ApiFalsa().Responde(Coach, Responsable("coach"))
            .Responde(HttpMethod.Post, Coach + "/firma", """{"title":"Clave incorrecta","status":403,"detail":"La clave no es la de la licencia de técnico de este coach."}""", HttpStatusCode.Forbidden);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();

        var (_, html) = await GetAsync(cliente, "/firmar-responsable?rol=coach&equipo=72211&hueco=2");
        Assert.Contains("licencia de técnico/a", html, StringComparison.Ordinal);
        Assert.Contains("href=\"solicitar-clave\"", html, StringComparison.Ordinal);

        var r = await PostAsync(cliente, "/firmar-responsable?rol=coach&equipo=72211&hueco=2", new() { ["Clave"] = "mal", ["Lopd"] = "true", ["Imagenes"] = "N" });
        Assert.Contains("La clave no es la de la licencia de técnico de este coach.", await r.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("inscripcion-abierta", "se firman cuando se cierra la inscripción")]
    [InlineData("plazo-cerrado", "terminó 24 horas antes del inicio")]
    public async Task Fuera_de_plazo_no_sale_el_formulario(string estado, string aviso)
    {
        var api = new ApiFalsa().Responde(Arbitro, Responsable("arbitro", estado));
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web.CreateClient(), "/firmar-responsable?rol=arbitro&juez=5");

        Assert.Contains(aviso, html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Clave\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, "ya están firmadas: no hay que hacer nada más", "Quien no firmó a tiempo")]
    [InlineData(false, "Quien no firmó a tiempo no puede participar. Si es tu caso, llama a la federación: <a href=\"tel:+34915103400\">", "ya están firmadas")]
    public async Task Con_el_plazo_terminado_distingue_al_responsable_que_ya_firmo(bool firmado, string sale, string noSale)
    {
        var api = new ApiFalsa().Responde(Arbitro, Responsable("arbitro", "plazo-cerrado", firmado));
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web.CreateClient(), "/firmar-responsable?rol=arbitro&juez=5");

        Assert.Contains(sale, html, StringComparison.Ordinal);
        Assert.DoesNotContain(noSale, html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Clave\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/firmar-responsable")]
    [InlineData("/firmar-responsable?rol=coach&equipo=72211")]          // al coach le falta el hueco
    [InlineData("/firmar-responsable?rol=coach&equipo=72211&hueco=6")]
    [InlineData("/firmar-responsable?rol=otro&equipo=72211")]
    [InlineData("/certificado-responsable?rol=arbitro")]
    public async Task Sin_saber_de_quien_es_no_se_encuentra(string ruta)
    {
        using var web = new FabricaWeb(new ApiFalsa());
        var (estado, html) = await GetAsync(web.CreateClient(), ruta);

        Assert.Equal(HttpStatusCode.NotFound, estado);
        Assert.Contains("No lo encontramos", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_certificado_del_arbitro_se_descarga_en_pdf_con_su_clave()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, Arbitro + "/certificado", """
            {"rol":"arbitro","nombre":"Ana Arbitro Prueba","dni":"00000009D","licencia":990311,"idTorneo":7221,"torneo":"Cto. Equipos (prueba)",
             "temporada":2026,"lugar":"Club Prueba (Madrid)","fechaInicio":"2026-12-18","fechaFin":"2026-12-20","equipo":null}
            """);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();

        var (_, html) = await GetAsync(cliente, "/certificado-responsable?rol=arbitro&juez=5");
        Assert.Contains("href=\"firmar-responsable?rol=arbitro&amp;juez=5\"", html, StringComparison.Ordinal);

        var r = await PostAsync(cliente, "/certificado-responsable?rol=arbitro&juez=5", new() { ["Clave"] = "ClaveA1" });
        Assert.Equal("application/pdf", r.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(await r.Content.ReadAsByteArrayAsync())[..4], StringComparison.Ordinal);
        Assert.Contains("\"clave\":\"ClaveA1\"", Assert.Single(api.Peticiones, p => p.Metodo == "POST").Cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_firmar_el_certificado_enlaza_la_firma()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, Coach + "/certificado", """{"title":"No disponible","status":409,"detail":"Antes de descargar el certificado tienes que firmar las autorizaciones.","motivo":"sin-firmar"}""", HttpStatusCode.Conflict);
        using var web = new FabricaWeb(api);

        var r = await PostAsync(web.CreateClient(), "/certificado-responsable?rol=coach&equipo=72211&hueco=2", new() { ["Clave"] = "ClaveC1" });
        var html = await r.Content.ReadAsStringAsync();
        Assert.Contains("tienes que firmar las autorizaciones", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"firmar-responsable?rol=coach&amp;equipo=72211&amp;hueco=2\">Firma aquí las autorizaciones</a>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Los_textos_de_los_certificados_son_los_de_la_web_actual()
    {
        static CertificadoResponsableWeb C(string rol, string? dni = "00000007F", int? licencia = 990301, string? equipo = null) =>
            new(rol, "Carmen Prueba", dni, licencia, 7221, "Cto. Equipos", 2031, "Club Prueba (Madrid)",
                new DateOnly(2031, 6, 12), new DateOnly(2031, 6, 14), equipo);

        Assert.StartsWith("Que el/la deportista CARMEN PRUEBA, con DNI 00000007F y licencia federativa de técnico en vigor nº 990301, participa en " +
            "la actividad federada oficial de ámbito estatal denominada Cto. Equipos en la Temporada 2031, la cual tiene previsto desarrollarse en Club Prueba (Madrid), del ",
            PdfCertificado.TextoResponsable(C("coach")), StringComparison.Ordinal);
        Assert.Equal(PdfCertificado.TextoResponsable(C("coach")), PdfCertificado.TextoResponsable(C("coach-pareja")));
        Assert.StartsWith("Que el/la Juez-árbitro CARMEN PRUEBA, con DNI 00000007F y licencia federativa de juez-árbitro en vigor nº 990301, está arbitrando la actividad",
            PdfCertificado.TextoResponsable(C("arbitro")), StringComparison.Ordinal);
        var capitan = PdfCertificado.TextoResponsable(C("capitan", dni: null, licencia: null, equipo: "Equipo Prueba"));
        Assert.StartsWith("Que CARMEN PRUEBA, participa en la actividad", capitan, StringComparison.Ordinal);
        Assert.EndsWith(", como capitán/a del equipo Equipo Prueba.", capitan, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("2026-07-31T23:45:00", "2027-01-27", true)]    // cerrada: «Firmar» o el certificado (sorteado)
    [InlineData("2026-12-31T23:45:00", "2027-01-27", false)]   // abierta (el reloj de las pruebas es el 02/12/2026): nada
    public async Task En_la_ficha_el_capitan_los_coach_y_los_arbitros_enlazan_su_firma_o_su_certificado(string cierre, string inicio, bool cerrada)
    {
        var api = ApiFalsa.ConDatos()
            .Responde("/api/v1/competicion/torneos/28854", $$"""
                {"id":28854,"federacion":0,"nombre":"Copa de prueba por equipos","fechaInicio":"{{inicio}}","fechaFin":"2027-01-29",
                 "finInscripcion":"{{cierre}}","finInscripcionJugadores":null,"tipo":"EQUIPOS","modalidad":"VETERANOS",
                 "ciudad":"Zaragoza","provincia":50,"club":null,"cartelUrl":null,"pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "infoAdicional":null,"infoInscripcion":null,"observaciones":null,"infoImagen":null,"infoSeguridad":null,
                 "categorias":[],"documentos":[],
                 "jueces":[{"nombre":"ANA ARBITRO","tipo":"JUEZ ARBITRO","id":5,"firmado":false},{"nombre":"PEDRO FIRMADO","tipo":"JUEZ ARBITRO","id":6,"firmado":true}]}
                """)
            .Responde("/api/v1/competicion/torneos/28854/equipos", """
                {"idTorneo":28854,"grupos":[
                  {"genero":"M","categoria":null,"nombre":"Masculino","equipos":[
                    {"id":72211,"nombre":"Equipo de prueba","club":null,"comunidad":null,"puntos":10,"capitan":"ROSA CAPITANA","capitanFirmado":true,
                     "jugadores":[{"nombre":"ANA FIRMADA","federacion":null,"ranking":null,"puntos":0,"idInscripcion":2295043,"firmado":true}],
                     "coaches":[{"nombre":"CARMEN COACH","licenciaAlDia":true,"registroTecnicos":true,"firmado":false,"hueco":2}]}]}]}
                """)
            .Responde("/api/v1/competicion/torneos/28854/cuadros", """
                [{"categoria":"ABSOLUTO","genero":"M","nivel":1,"fase":null,"titulo":"","observaciones":null,
                  "rondas":[{"avance":1,"nombre":"Final","partidos":[
                    {"idPartido":9,"posicion":1,"pareja1":{"idPareja":555,"jugadores":["ANA FIRMADA","LUIS"],"cabezaDeSerie":null},
                     "pareja2":{"idPareja":null,"jugadores":["BYE"],"cabezaDeSerie":null},
                     "ganador":null,"resultado":null,"horario":null,"lugar":null,"pista":null,"streamingUrl":null,"incidencia":null}]}],
                  "campeon":null,"finalista":null}]
                """);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        var (_, ficha) = await GetAsync(cliente, "/torneo?id=28854");
        var (_, seccion) = await GetAsync(cliente, "/torneo?id=28854&handler=inscritos&n=2");

        Assert.Equal(cerrada, seccion.Contains("href=\"certificado-responsable?rol=capitan&amp;equipo=72211\"", StringComparison.Ordinal));
        Assert.Equal(cerrada, seccion.Contains("href=\"firmar-responsable?rol=coach&amp;equipo=72211&amp;hueco=2\"", StringComparison.Ordinal));
        Assert.Equal(cerrada, ficha.Contains("href=\"firmar-responsable?rol=arbitro&amp;juez=5\"", StringComparison.Ordinal));
        Assert.Equal(cerrada, ficha.Contains("href=\"certificado-responsable?rol=arbitro&amp;juez=6\"", StringComparison.Ordinal));
        Assert.Contains("<b>ANA ARBITRO</b>", ficha, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_coach_de_parejas_acepta_las_clausulas_con_su_clave_y_descarga_su_certificado()
    {
        const string ruta = "/api/v1/competicion/responsables/coach-pareja/9002";
        const string info = """
            {"rol":"coach-pareja","id":9002,"hueco":null,"idTorneo":31320,"torneo":"Open de parejas (prueba)","equipo":null,
             "nombre":"Zoe Técnica Prueba","fechaInicio":"2027-01-27","estado":"abierta","firmado":false}
            """;
        var api = new ApiFalsa().Responde(ruta, info)
            .Responde(HttpMethod.Post, ruta + "/firma", info.Replace("\"firmado\":false", "\"firmado\":true", StringComparison.Ordinal));
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();

        var (estado, html) = await GetAsync(cliente, "/firmar-responsable?rol=coach-pareja&insc=9002");
        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("Competición · Parejas · Coach", html, StringComparison.Ordinal);
        Assert.Contains("licencia de técnico/a", html, StringComparison.Ordinal);
        Assert.Contains("Sin ellas no se puede descargar el certificado", html, StringComparison.Ordinal);

        const string lista = "/api/v1/competicion/torneos/31320/inscritos", ficha = "/torneo?id=31320&handler=inscritos&n=2";
        int Pedidas() => api.Peticiones.Count(p => p.Ruta.StartsWith(lista, StringComparison.Ordinal));
        api.Responde(lista, """{"idTorneo":31320,"categorias":[]}""");
        await GetAsync(cliente, ficha);
        await GetAsync(cliente, ficha);
        Assert.Equal(1, Pedidas());   // guardada: no se vuelve a pedir

        var r = await PostAsync(cliente, "/firmar-responsable?rol=coach-pareja&insc=9002", new() { ["Clave"] = "ClaveC1", ["Lopd"] = "true", ["Imagenes"] = "N" });
        var hecho = await r.Content.ReadAsStringAsync();
        Assert.Contains("Autorizaciones firmadas (en todas las parejas del torneo de las que eres coach).", hecho, StringComparison.Ordinal);
        Assert.Contains("href=\"certificado-responsable?rol=coach-pareja&amp;insc=9002\"", hecho, StringComparison.Ordinal);
        var cuerpo = Assert.Single(api.Peticiones, p => p.Metodo == "POST").Cuerpo;
        Assert.Contains("\"aceptaImagenes\":false", cuerpo, StringComparison.Ordinal);
        await GetAsync(cliente, ficha);
        Assert.Equal(2, Pedidas());   // al firmar se olvida, para que no siga saliendo «Firmar»

        const string certificado = "/certificado-responsable?rol=coach-pareja&insc=9002";
        var pagina = (await GetAsync(cliente, certificado)).Html;
        Assert.Contains("Competición · Parejas", pagina, StringComparison.Ordinal);
        Assert.Contains("licencia de técnico/a", pagina, StringComparison.Ordinal);
        Assert.DoesNotContain("por equipos", pagina[pagina.IndexOf("<main", StringComparison.Ordinal)..pagina.IndexOf("</main>", StringComparison.Ordinal)], StringComparison.Ordinal);
        api.Responde(HttpMethod.Post, ruta + "/certificado", """
            {"rol":"coach-pareja","nombre":"Zoe Técnica Prueba","dni":"00000009D","licencia":990301,"idTorneo":31320,"torneo":"Open de parejas (prueba)",
             "temporada":2027,"lugar":null,"fechaInicio":"2027-01-27","fechaFin":"2027-01-29","equipo":null}
            """);
        var pdf = await PostAsync(cliente, certificado, new() { ["Clave"] = "ClaveC1" });
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task En_los_inscritos_de_parejas_el_coach_que_ha_firmado_tiene_su_certificado_tras_el_sorteo(bool sorteado)
    {
        var api = ApiFalsa.ConDatos()
            .Responde("/api/v1/competicion/torneos/28854", """
                {"id":28854,"federacion":0,"nombre":"Open de parejas de prueba","fechaInicio":"2027-01-27","fechaFin":"2027-01-29",
                 "finInscripcion":"2026-12-01T23:45:00","finInscripcionJugadores":null,"tipo":"PAREJAS","modalidad":"ABSOLUTO",
                 "ciudad":"Zaragoza","provincia":50,"club":null,"cartelUrl":null,"pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "infoAdicional":null,"infoInscripcion":null,"observaciones":null,"infoImagen":null,"infoSeguridad":null,
                 "categorias":[],"documentos":[],"jueces":[]}
                """)
            .Responde("/api/v1/competicion/torneos/28854/inscritos", """
                {"idTorneo":28854,"categorias":[
                  {"categoria":"ABSOLUTA","genero":"M","nombre":null,"parejas":[
                    {"idPareja":1,"jugadores":[{"nombre":"ANA PRUEBA","federacion":"MADRID","ranking":null,"puntos":null},{"nombre":"BEA PRUEBA","federacion":null,"ranking":null,"puntos":null}],"puntos":350}]}],
                 "coaches":[{"nombre":"ÁLVARO COACH PRUEBA","aceptaClausulas":true,"insc":9001},{"nombre":"ZOE TÉCNICA PRUEBA","aceptaClausulas":false,"insc":9002},{"nombre":"SEGUNDO COACH PRUEBA","aceptaClausulas":true,"insc":9003,"puesto":2}]}
                """);
        if (sorteado)
        {
            api.Responde("/api/v1/competicion/torneos/28854/cuadros", """
                [{"categoria":"ABSOLUTO","genero":"M","nivel":1,"fase":null,"titulo":"","observaciones":null,
                  "rondas":[{"avance":1,"nombre":"Final","partidos":[
                    {"idPartido":9,"posicion":1,"pareja1":{"idPareja":1,"jugadores":["ANA PRUEBA","BEA PRUEBA"],"cabezaDeSerie":null},
                     "pareja2":{"idPareja":null,"jugadores":["BYE"],"cabezaDeSerie":null},
                     "ganador":null,"resultado":null,"horario":null,"lugar":null,"pista":null,"streamingUrl":null,"incidencia":null}]}],
                  "campeon":null,"finalista":null}]
                """);
        }
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        await GetAsync(cliente, "/torneo?id=28854");
        var (_, seccion) = await GetAsync(cliente, "/torneo?id=28854&handler=inscritos&n=2");

        Assert.Equal(sorteado, seccion.Contains("href=\"certificado-responsable?rol=coach-pareja&amp;insc=9001\"", StringComparison.Ordinal));
        Assert.Equal(sorteado, seccion.Contains("href=\"certificado-responsable?rol=coach-pareja&amp;insc=9003&amp;hueco=2\"", StringComparison.Ordinal));
        Assert.DoesNotContain("certificado-responsable?rol=coach-pareja&amp;insc=9002", seccion, StringComparison.Ordinal);
    }

    [Fact]
    public async Task En_los_inscritos_de_parejas_el_coach_pendiente_enlaza_su_firma_hasta_24_horas_antes()
    {
        var api = ApiFalsa.ConDatos()
            .Responde("/api/v1/competicion/torneos/28854", """
                {"id":28854,"federacion":0,"nombre":"Open de parejas de prueba","fechaInicio":"2027-01-27","fechaFin":"2027-01-29",
                 "finInscripcion":"2026-12-31T23:45:00","finInscripcionJugadores":null,"tipo":"PAREJAS","modalidad":"ABSOLUTO",
                 "ciudad":"Zaragoza","provincia":50,"club":null,"cartelUrl":null,"pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "infoAdicional":null,"infoInscripcion":null,"observaciones":null,"infoImagen":null,"infoSeguridad":null,
                 "categorias":[],"documentos":[],"jueces":[]}
                """)
            .Responde("/api/v1/competicion/torneos/28854/inscritos", """
                {"idTorneo":28854,"categorias":[
                  {"categoria":"ABSOLUTA","genero":"M","nombre":null,"parejas":[
                    {"idPareja":1,"jugadores":[{"nombre":"ANA PRUEBA","federacion":"MADRID","ranking":null,"puntos":null},{"nombre":"BEA PRUEBA","federacion":null,"ranking":null,"puntos":null}],"puntos":350}]}],
                 "coaches":[{"nombre":"ÁLVARO COACH PRUEBA","aceptaClausulas":true,"insc":9001},{"nombre":"ZOE TÉCNICA PRUEBA","aceptaClausulas":false,"insc":9002},{"nombre":"SEGUNDO COACH PRUEBA","aceptaClausulas":false,"insc":9003,"puesto":2}]}
                """);
        using var web = new FabricaWeb(api);
        var (_, seccion) = await GetAsync(web.CreateClient(), "/torneo?id=28854&handler=inscritos&n=2");

        Assert.Contains("href=\"firmar-responsable?rol=coach-pareja&amp;insc=9002\"", seccion, StringComparison.Ordinal);
        Assert.DoesNotContain("insc=9001", seccion, StringComparison.Ordinal);
        Assert.Contains("href=\"firmar-responsable?rol=coach-pareja&amp;insc=9003&amp;hueco=2\"", seccion, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_segundo_coach_de_una_pareja_firma_en_su_puesto()
    {
        const string ruta = "/api/v1/competicion/responsables/coach-pareja/9003/2";
        const string info = """
            {"rol":"coach-pareja","id":9003,"hueco":null,"idTorneo":31320,"torneo":"TyC (prueba)","equipo":null,
             "nombre":"Segundo Coach Prueba","fechaInicio":"2027-01-27","estado":"abierta","firmado":false}
            """;
        var api = new ApiFalsa().Responde(ruta, info)
            .Responde(HttpMethod.Post, ruta + "/firma", info.Replace("\"firmado\":false", "\"firmado\":true", StringComparison.Ordinal));
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        const string pagina = "/firmar-responsable?rol=coach-pareja&insc=9003&hueco=2";

        Assert.Contains("Segundo Coach Prueba", (await GetAsync(cliente, pagina)).Html, StringComparison.Ordinal);
        var r = await PostAsync(cliente, pagina, new() { ["Clave"] = "ClaveC3", ["Lopd"] = "true", ["Imagenes"] = "S" });
        Assert.Contains("Autorizaciones firmadas", await r.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Single(api.Peticiones, p => p.Metodo == "POST");
        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync(cliente, "/firmar-responsable?rol=coach-pareja&insc=9003&hueco=3")).Estado);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
