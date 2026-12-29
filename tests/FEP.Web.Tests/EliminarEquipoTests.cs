using System.Net;
using System.Text.RegularExpressions;

namespace FEP.Web.Tests;

/// <summary>
/// Eliminar un equipo inscrito (antes Camp_Equipos_ModificarEquipo.asp + Camp_Equipos_Equipo_Intro.asp) y la lista de
/// clubes preinscritos (antes Camp_Equipos_Clubes.asp).
/// </summary>
public sealed partial class EliminarEquipoTests
{
    private const string Ruta = "/api/v1/competicion/inscripciones/equipos/741";

    private static string Equipo(bool abierta = true, bool copa = false) => $$"""
        {"id":741,"idTorneo":7401,"torneo":"Campeonato de prueba por equipos","fechaInicio":"2099-06-08","finInscripcion":"2099-05-20T12:00:00",
         "abierta":{{(abierta ? "true" : "false")}},"nombre":"Club Ejemplo - Equipo 2","genero":"Masculino","capitan":"CAPITAN PRUEBA",
         "jugadores":["ROSA PRUEBA","LUIS PRUEBA"],"sePuedeEliminar":{{(copa ? "false" : "true")}}}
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
    [InlineData("/eliminar-equipo?equipo=741")]
    [InlineData("/Camp_Equipos_ModificarEquipo.asp?Idequipo=741")]   // la dirección de la web actual
    public async Task Pide_el_codigo_y_la_confirmacion_y_elimina(string ruta)
    {
        var api = new ApiFalsa().Responde(Ruta, Equipo()).Responde(HttpMethod.Post, Ruta + "/eliminar", "", HttpStatusCode.NoContent);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();

        var (estado, html) = await GetAsync(cliente, ruta);
        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("Club Ejemplo - Equipo 2", html, StringComparison.Ordinal);
        Assert.Contains("CAPITAN PRUEBA", html, StringComparison.Ordinal);
        Assert.Contains("<span>ROSA PRUEBA</span>", html, StringComparison.Ordinal);   // un jugador/a por fila
        Assert.Contains("<span>LUIS PRUEBA</span>", html, StringComparison.Ordinal);
        Assert.Contains("href=\"modificar-equipo?equipo=741\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Codigo\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Confirmo\"", html, StringComparison.Ordinal);
        Assert.Contains("action=\"eliminar-equipo?equipo=741\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Model.", html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Metodo == "POST");

        var (_, ok) = await PostAsync(cliente, ruta, new() { ["Codigo"] = "741-M-1234", ["Confirmo"] = "true", ["Torneo"] = "7401" });
        Assert.Contains("Equipo eliminado", ok, StringComparison.Ordinal);
        Assert.Contains("href=\"torneo?id=7401\"", ok, StringComparison.Ordinal);
        var post = Assert.Single(api.Peticiones, p => p.Metodo == "POST");
        Assert.Equal(Ruta + "/eliminar", post.Ruta);
        Assert.Contains("\"codigo\":\"741-M-1234\"", post.Cuerpo, StringComparison.Ordinal);
        Assert.NotNull(post.Ip);
    }

    [Fact]
    public async Task Sin_confirmar_no_llama_a_la_api()
    {
        var api = new ApiFalsa().Responde(Ruta, Equipo());
        using var web = new FabricaWeb(api);
        var (_, html) = await PostAsync(web.CreateClient(), "/eliminar-equipo?equipo=741", new() { ["Codigo"] = "741-M-1234" });

        Assert.Contains("marca que quieres eliminarlo", html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Metodo == "POST");
    }

    [Fact]
    public async Task Con_el_codigo_de_otro_equipo_lo_dice()
    {
        var api = new ApiFalsa().Responde(Ruta, Equipo())
            .Responde(HttpMethod.Post, Ruta + "/eliminar", """{"detail":"El código no es el de este equipo."}""", HttpStatusCode.Forbidden);
        using var web = new FabricaWeb(api);
        var (_, html) = await PostAsync(web.CreateClient(), "/eliminar-equipo?equipo=741", new() { ["Codigo"] = "OTRO", ["Confirmo"] = "true" });

        Assert.Contains("El código no es el de este equipo.", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Codigo\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Equipo eliminado", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_la_inscripcion_cerrada_o_en_la_copa_no_hay_formulario()
    {
        using var cerrada = new FabricaWeb(new ApiFalsa().Responde(Ruta, Equipo(abierta: false)));
        var (_, html) = await GetAsync(cerrada.CreateClient(), "/eliminar-equipo?equipo=741");
        Assert.Contains("ya está cerrada", html, StringComparison.Ordinal);
        Assert.Contains("Llama a la federación: <a href=\"tel:+34915103400\">", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Codigo\"", html, StringComparison.Ordinal);

        using var copa = new FabricaWeb(new ApiFalsa().Responde(Ruta, Equipo(copa: true)));
        var (_, htmlCopa) = await GetAsync(copa.CreateClient(), "/eliminar-equipo?equipo=741");
        Assert.Contains("Los equipos de la Copa no se eliminan desde la web. Llama a la federación: <a href=\"tel:+34915103400\">", htmlCopa, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Codigo\"", htmlCopa, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Un_equipo_que_no_existe_da_404()
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Ruta, "{}", HttpStatusCode.NotFound));
        var (estado, html) = await GetAsync(web.CreateClient(), "/eliminar-equipo?equipo=741");

        Assert.Equal(HttpStatusCode.NotFound, estado);
        Assert.Contains("No encontramos el equipo", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/clubes-preinscritos?torneo=7401")]
    [InlineData("/Camp_Equipos_Clubes.asp?IdTorneo=7401")]   // la dirección de la web actual
    public async Task Los_clubes_preinscritos_salen_por_comunidad_con_sus_equipos_y_si_tienen_el_codigo(string ruta)
    {
        var api = new ApiFalsa().Responde("/api/v1/competicion/torneos/7401/clubes-preinscritos", """
            {"idTorneo":7401,"torneo":"Campeonato de prueba por equipos","modalidad":"MENORES","porFederacion":false,"clubes":[
              {"nombre":"Club Norte","comunidad":"Asturias","fecha":null,"equiposMasculinos":0,"equiposFemeninos":0,"equiposMixtos":3,"codigoEnviado":false},
              {"nombre":"Club Alfa","comunidad":"Madrid","fecha":"2099-03-02","equiposMasculinos":2,"equiposFemeninos":1,"equiposMixtos":0,"codigoEnviado":true}]}
            """);
        using var web = new FabricaWeb(api);

        var (estado, html) = await GetAsync(web.CreateClient(), ruta);
        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("Asturias <small>1</small>", html, StringComparison.Ordinal);
        Assert.Contains("Madrid <small>1</small>", html, StringComparison.Ordinal);
        Assert.Contains("<td>02/03/2099</td>", html, StringComparison.Ordinal);
        Assert.Contains("<th scope=\"col\">Equipos mixtos</th>", html, StringComparison.Ordinal);   // en menores
        Assert.Contains("<td class=\"cdr-table__name\">Club Alfa</td>", html, StringComparison.Ordinal);
        Assert.Contains("pre-est--ok\">Código enviado</span>", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"pre-est\">En verificación</span>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Proceso no finalizado", html, StringComparison.Ordinal);
        Assert.Contains("href=\"torneo?id=7401\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Lo_que_no_se_pago_sale_sin_finalizar_sin_ningun_boton_y_al_pagar_la_lista_se_refresca()
    {
        const string lista = "/api/v1/competicion/torneos/7401/clubes-preinscritos";
        var api = new ApiFalsa().Responde(lista, """
            {"idTorneo":7401,"torneo":"Campeonato de prueba","modalidad":"ABSOLUTO","porFederacion":false,"clubes":[
              {"nombre":"Club Pagado","comunidad":"Madrid","fecha":null,"equiposMasculinos":1,"equiposFemeninos":0,"equiposMixtos":0,"codigoEnviado":false},
              {"nombre":"Club Pendiente","comunidad":"Madrid","fecha":null,"equiposMasculinos":1,"equiposFemeninos":0,"equiposMixtos":0,"codigoEnviado":false,"estado":"sin-finalizar"},
              {"nombre":"Club Pendiente","comunidad":"Madrid","fecha":null,"equiposMasculinos":2,"equiposFemeninos":0,"equiposMixtos":0,"codigoEnviado":false,"estado":"en-verificacion"}]}
            """).Responde(HttpMethod.Post, "/api/v1/competicion/equipos/pagos/confirmacion", """
            {"tipo":"preinscripcion","id":77,"idTorneo":7401,"torneo":"CTO.","concepto":"Preinscripción","importe":120,"pagado":true}
            """);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();

        var (_, html) = await GetAsync(cliente, "/clubes-preinscritos?torneo=7401");
        Assert.DoesNotContain("pago-equipos", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Seguir con el pago", html, StringComparison.Ordinal);
        Assert.Contains("pre-est--mal\">Proceso no finalizado</span>", html, StringComparison.Ordinal);
        Assert.Equal(2, html.Split("<td class=\"cdr-table__name\">Club Pendiente</td>").Length - 1);   // dos solicitudes del mismo club

        await GetAsync(cliente, "/pago-equipos?Ds_SignatureVersion=HMAC_SHA256_V1&Ds_MerchantParameters=eyJ9&Ds_Signature=abc");
        await GetAsync(cliente, "/clubes-preinscritos?torneo=7401");
        Assert.Equal(2, api.Peticiones.Count(p => p.Ruta == lista));
    }

    [Theory]
    [InlineData("2099-05-20T12:00:00", true)]
    [InlineData("2020-05-20T12:00:00", false)]
    public async Task Sin_finalizar_se_puede_hacer_una_nueva_preinscripcion_si_sigue_el_plazo(string fin, bool enPlazo)
    {
        var api = new ApiFalsa().Responde("/api/v1/competicion/torneos/7401/clubes-preinscritos", """
            {"idTorneo":7401,"torneo":"Campeonato de prueba","modalidad":"ABSOLUTO","porFederacion":false,"clubes":[
              {"nombre":"Club Pendiente","comunidad":"Madrid","fecha":null,"equiposMasculinos":1,"equiposFemeninos":0,"equiposMixtos":0,"codigoEnviado":false,"estado":"sin-finalizar"}]}
            """).Responde("/api/v1/competicion/torneos/7401", $$"""
            {"id":7401,"federacion":0,"nombre":"Campeonato de prueba","fechaInicio":"2099-11-27","fechaFin":"2099-11-29",
             "finInscripcion":"2099-06-01T12:00:00","finInscripcionJugadores":"2099-06-01T12:00:00","tipo":"EQUIPOS","modalidad":"ABSOLUTO","ciudad":"Zaragoza",
             "club":null,"cartelUrl":null,"pagoTpv":true,"wildcard":false,"entrenadores":0,"infoAdicional":null,"infoInscripcion":null,
             "observaciones":null,"categorias":[],"jueces":[],"documentos":[],"claseEquipos":"CLUBES","finPreinscripcionClub":"{{fin}}"}
            """);
        using var web = new FabricaWeb(api);

        var (_, html) = await GetAsync(web.CreateClient(), "/clubes-preinscritos?torneo=7401");

        Assert.Contains("pre-est--mal\">Proceso no finalizado</span>", html, StringComparison.Ordinal);
        Assert.Equal(enPlazo, html.Contains("href=\"preinscribir-club?torneo=7401\"", StringComparison.Ordinal));
        Assert.Equal(enPlazo, html.Contains("data-pre-nueva>Hacer una nueva ", StringComparison.Ordinal));
        Assert.Equal(!enPlazo, html.Contains("y el plazo ya ha terminado", StringComparison.Ordinal));
    }

    [Fact]
    public async Task En_la_Copa_la_lista_es_de_clubes_preinscritos()
    {
        var api = new ApiFalsa().Responde("/api/v1/competicion/torneos/7402/clubes-preinscritos", """
            {"idTorneo":7402,"torneo":"Copa de prueba","modalidad":"ABSOLUTO","porFederacion":false,"clubes":[]}
            """).Responde("/api/v1/competicion/torneos/7402", """
            {"id":7402,"federacion":0,"nombre":"Copa de prueba","fechaInicio":"2099-11-27","fechaFin":"2099-11-29",
             "finInscripcion":"2099-06-01T12:00:00","finInscripcionJugadores":"2099-06-01T12:00:00","tipo":"EQUIPOS","modalidad":"ABSOLUTO","ciudad":"Zaragoza",
             "club":null,"cartelUrl":null,"pagoTpv":true,"wildcard":false,"entrenadores":0,"infoAdicional":null,"infoInscripcion":null,
             "observaciones":null,"categorias":[],"jueces":[],"documentos":[],"claseEquipos":"AUTONOMICA","copa":true}
            """);
        using var web = new FabricaWeb(api);

        var (_, html) = await GetAsync(web.CreateClient(), "/clubes-preinscritos?torneo=7402");

        Assert.Contains("<title>Clubes preinscritos · Copa de prueba · FEP</title>", html, StringComparison.Ordinal);
        Assert.Contains("<b>preinscritos</b>", html, StringComparison.Ordinal);
        Assert.Contains("ningún club preinscrito", html, StringComparison.Ordinal);
        Assert.DoesNotContain("preinscritas", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_la_inscripcion_abierta_los_jugadores_no_salen_sin_el_codigo()
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Ruta, """
            {"id":741,"idTorneo":7401,"torneo":"Campeonato","fechaInicio":"2099-06-08","finInscripcion":"2099-05-20T12:00:00","abierta":true,
             "nombre":"Club Ejemplo","genero":"Masculino","capitan":"CAPITAN PRUEBA","jugadores":[],"sePuedeEliminar":true,"jugadoresOcultos":true}
            """));

        var (_, html) = await GetAsync(web.CreateClient(), "/modificar-equipo?equipo=741");

        Assert.Contains("Para ver los jugadores/as hace falta el código del equipo.", html, StringComparison.Ordinal);
        Assert.DoesNotContain("todavía no tiene jugadores", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task En_un_torneo_por_federaciones_los_textos_van_en_femenino()
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde("/api/v1/competicion/torneos/7401/clubes-preinscritos",
            """{"idTorneo":7401,"torneo":"Campeonato de prueba","modalidad":"ABSOLUTO","porFederacion":true,"clubes":[]}"""));

        var (_, html) = await GetAsync(web.CreateClient(), "/clubes-preinscritos?torneo=7401");

        Assert.Contains("Federaciones preinscritas <small>0</small>", html, StringComparison.Ordinal);
        Assert.Contains("Aún no hay ninguna federación preinscrita.", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Federaciones preinscritos", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_clubes_lo_dice_y_un_torneo_que_no_existe_da_404()
    {
        var api = new ApiFalsa()
            .Responde("/api/v1/competicion/torneos/7401/clubes-preinscritos",
                """{"idTorneo":7401,"torneo":"Campeonato de prueba","modalidad":"ABSOLUTO","porFederacion":false,"clubes":[]}""")
            .Responde("/api/v1/competicion/torneos/7402/clubes-preinscritos", "{}", HttpStatusCode.NotFound);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();

        var (_, vacio) = await GetAsync(cliente, "/clubes-preinscritos?torneo=7401");
        Assert.Contains("Aún no hay ningún club preinscrito", vacio, StringComparison.Ordinal);
        Assert.DoesNotContain("Equipos mixtos", vacio, StringComparison.Ordinal);

        var (estado, html) = await GetAsync(cliente, "/clubes-preinscritos?torneo=7402");
        Assert.Equal(HttpStatusCode.NotFound, estado);
        Assert.Contains("No encontramos el torneo", html, StringComparison.Ordinal);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
