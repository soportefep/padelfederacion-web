using System.Net;
using System.Text.RegularExpressions;

namespace FEP.Web.Tests;

/// <summary>
/// Zona del club en un torneo por equipos (antes Camp_Equipos_Nuevo.asp + Camp_Equipos_Equipo.asp): con la clave de su
/// preinscripción, cada club ve solo sus equipos, con «Modificar» y «Eliminar» (que piden el código de cada equipo).
/// </summary>
public sealed partial class EquiposClubTests
{
    private const string Ruta = "/api/v1/competicion/torneos/30153/club";

    private const string Equipos = """
        {"idTorneo":30153,"torneo":"CTO. ESPAÑA EQUIPOS VETERANOS","club":"CLUB DE PRUEBA","finInscripcion":"2099-05-20T12:00:00","abierta":true,
         "equipos":[
           {"id":741,"nombre":"CLUB DE PRUEBA - Equipo 1","genero":"Masculino","capitan":"CAPITAN PRUEBA","jugadores":["ROSA PRUEBA","LUIS PRUEBA"],"sePuedeCambiar":true},
           {"id":742,"nombre":"Las de Prueba","genero":"Femenino","capitan":null,"jugadores":[],"sePuedeCambiar":true}]}
        """;

    private static async Task<(HttpStatusCode Estado, string Html)> GetAsync(HttpClient cliente, string ruta)
    {
        var r = await cliente.GetAsync(new Uri(ruta, UriKind.Relative));
        return (r.StatusCode, await r.Content.ReadAsStringAsync());
    }

    private static async Task<string> PostAsync(HttpClient cliente, string ruta, Dictionary<string, string> campos)
    {
        var (_, html) = await GetAsync(cliente, ruta);
        var token = Token().Match(html);
        Assert.True(token.Success, "La página no lleva el token antifalsificación.");
        campos["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value);
        using var cuerpo = new FormUrlEncodedContent(campos);
        var r = await cliente.PostAsync(new Uri(ruta, UriKind.Relative), cuerpo);
        return await r.Content.ReadAsStringAsync();
    }

    [Fact]
    public async Task Con_la_clave_del_club_salen_sus_equipos_con_modificar_y_eliminar()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, Ruta, Equipos);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();

        var (estado, html) = await GetAsync(cliente, "/equipos-club?torneo=30153");
        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("name=\"Clave\"", html, StringComparison.Ordinal);
        Assert.Contains("action=\"equipos-club?torneo=30153\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Metodo == "POST");

        var ok = await PostAsync(cliente, "/equipos-club?torneo=30153", new() { ["Clave"] = "CLUB-1122026-123456" });
        Assert.Contains("CLUB DE PRUEBA", ok, StringComparison.Ordinal);
        Assert.Contains("<b>2</b> equipos inscritos", ok, StringComparison.Ordinal);
        Assert.Contains("CLUB DE PRUEBA - Equipo 1", ok, StringComparison.Ordinal);
        Assert.Contains("<span>ROSA PRUEBA</span>", ok, StringComparison.Ordinal);
        Assert.Contains("Las de Prueba", ok, StringComparison.Ordinal);
        Assert.Contains("href=\"modificar-equipo?equipo=741\"", ok, StringComparison.Ordinal);
        Assert.Contains("href=\"eliminar-equipo?equipo=742\"", ok, StringComparison.Ordinal);
        Assert.DoesNotContain("Ver mis equipos", ok, StringComparison.Ordinal);   // la clave ya no se pide
        Assert.Contains("action=\"crear-equipo?torneo=30153&amp;handler=acceder\"", ok, StringComparison.Ordinal);   // crear otro, con la misma clave
        var post = Assert.Single(api.Peticiones, p => p.Metodo == "POST");
        Assert.Equal(Ruta, post.Ruta);
        Assert.Contains("\"clave\":\"CLUB-1122026-123456\"", post.Cuerpo, StringComparison.Ordinal);
        Assert.NotNull(post.Ip);
    }

    [Fact]
    public async Task Con_una_clave_equivocada_lo_dice_y_no_enseña_nada()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, Ruta,
            """{"detail":"Esa clave no es la de ningún club preinscrito en este torneo."}""", HttpStatusCode.Forbidden);
        using var web = new FabricaWeb(api);

        var html = await PostAsync(web.CreateClient(), "/equipos-club?torneo=30153", new() { ["Clave"] = "MAL" });

        Assert.Contains("Esa clave no es la de ningún club preinscrito en este torneo.", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Clave\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("modificar-equipo", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_clave_no_llama_a_la_api()
    {
        var api = new ApiFalsa();
        using var web = new FabricaWeb(api);

        var html = await PostAsync(web.CreateClient(), "/equipos-club?torneo=30153", new() { ["Clave"] = " " });

        Assert.Contains("Escribe la clave", html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Metodo == "POST");
    }

    [Fact]
    public async Task Ensena_que_falta_por_pagar_con_su_boton_y_lo_ya_pagado()
    {
        const string conPagos = """
            {"idTorneo":30153,"torneo":"CTO. EQUIPOS","club":"CLUB DE PRUEBA","finInscripcion":"2099-05-20T12:00:00","abierta":false,
             "equipos":[
               {"id":741,"nombre":"Equipo 1","genero":"Masculino","capitan":null,"jugadores":[],"sePuedeCambiar":false,"cuota":60,"pagado":false,"sePuedePagar":true},
               {"id":742,"nombre":"Equipo 2","genero":"Femenino","capitan":null,"jugadores":[],"sePuedeCambiar":false,"cuota":60,"pagado":true,"sePuedePagar":false}],
             "preinscripcion":{"id":7,"importe":120,"pagada":false,"sePuedePagar":true}}
            """;
        using var web = new FabricaWeb(new ApiFalsa().Responde(HttpMethod.Post, Ruta, conPagos));
        var html = await PostAsync(web.CreateClient(), "/equipos-club?torneo=30153", new() { ["Clave"] = "CLUB-1122026-123456" });

        Assert.Contains("La preinscripción del club (120 €) aún no consta como pagada.", html, StringComparison.Ordinal);
        Assert.Contains("href=\"pago-equipos?preinscripcion=7\">Pagar la preinscripción", html, StringComparison.Ordinal);
        Assert.Contains("href=\"pago-equipos?equipo=741\">Pagar cuota (60 €)</a>", html, StringComparison.Ordinal);
        Assert.Contains("✓ Cuota pagada", html, StringComparison.Ordinal);
        Assert.DoesNotContain("pago-equipos?equipo=742", html, StringComparison.Ordinal);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Token();

    [Fact]
    public async Task En_un_torneo_cancelado_no_ofrece_crear_equipos_pero_si_eliminarlos()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, Ruta, Equipos.Replace("EQUIPOS VETERANOS", "EQUIPOS VETERANOS (cancelado)", StringComparison.Ordinal));
        using var web = new FabricaWeb(api);

        var html = await PostAsync(web.CreateClient(), "/equipos-club?torneo=30153", new() { ["Clave"] = "CLUB-1122026-123456" });

        Assert.Contains("Este torneo se ha cancelado: no admite equipos nuevos ni pagos.", html, StringComparison.Ordinal);
        Assert.DoesNotContain("crear-equipo?torneo=30153", html, StringComparison.Ordinal);
        Assert.Contains("href=\"eliminar-equipo?equipo=742\"", html, StringComparison.Ordinal);
    }
}
