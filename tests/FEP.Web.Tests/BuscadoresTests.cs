using System.Net;

namespace FEP.Web.Tests;

/// <summary>Páginas «Busca tu licencia» y «Buscar jugador/a» en el ranking, contra la API falsa.</summary>
public sealed class BuscadoresTests
{
    private static ApiFalsa ConBuscadores() => ApiFalsa.ConDatos()
        .Responde("/api/v1/licencias?tipo=jugador&federacion=13&texto=pe%C3%B1a", """
            {"licencias":[{"licencia":900001,"numero":"900001","nombre":"Ana","apellido1":"Peña","apellido2":null}],"hayMas":true}
            """)
        .Responde("/api/v1/licencias?tipo=jugador&texto=ana", """
            {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.1","title":"One or more validation errors occurred.","status":400,
             "errors":{"federacion":["Indica la federación de la licencia (1–99)."]}}
            """, HttpStatusCode.BadRequest)
        .Responde("/api/v1/competicion/rankings/tipos?federacion=0", """
            [{"federacion":0,"tipo":1,"nombre":"Ranking Absoluto Masculino","modalidad":"PAREJAS","genero":"M","categoria":"ABSOLUTO"},
             {"federacion":0,"tipo":2,"nombre":"Ranking Absoluto Femenino","modalidad":"PAREJAS","genero":"F","categoria":"ABSOLUTO"}]
            """)
        .Responde("/api/v1/competicion/rankings/0/1?limite=200&texto=pe%C3%B1a", """{"total":0,"pagina":1,"limite":200,"items":[]}""")
        .Responde("/api/v1/competicion/rankings/0/2?limite=200&texto=pe%C3%B1a", """
            {"total":1,"pagina":1,"limite":200,"items":[{"posicion":7,"licencia":900001,"jugador":"Ana Peña","torneos":5,"puntos":900,"torneosAverage":4,"puntosAverage":850.5}]}
            """)
        .Responde("/api/v1/competicion/rankings/0/1?limite=200&licencia=900001", """{"total":0,"pagina":1,"limite":200,"items":[]}""")
        .Responde("/api/v1/competicion/rankings/0/2?limite=200&licencia=900001", """
            {"total":1,"pagina":1,"limite":200,"items":[{"posicion":7,"licencia":900001,"jugador":"Ana Peña","torneos":5,"puntos":900,"torneosAverage":4,"puntosAverage":850.5}]}
            """);

    private static async Task<string> Get(FabricaWeb web, string ruta)
    {
        using var cliente = web.CreateClient();
        var r = await cliente.GetAsync(new Uri(ruta, UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return await r.Content.ReadAsStringAsync();
    }

    [Fact]
    public async Task Sin_buscar_solo_sale_el_formulario_con_las_federaciones()
    {
        using var web = new FabricaWeb(ConBuscadores());
        var html = await Get(web, "/buscar-licencia");

        Assert.Contains("<option value=\"1\">Federación Andaluza de Pádel</option>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("bus-tabla", html, StringComparison.Ordinal);
        Assert.Contains("href=\"solicitar-clave\"", html, StringComparison.Ordinal);   // apartado «Solicita tu clave»
    }

    [Fact]
    public async Task La_licencia_encontrada_sale_con_enlace_a_sus_estadisticas_y_el_aviso_de_que_hay_mas()
    {
        using var web = new FabricaWeb(ConBuscadores());
        var html = await Get(web, "/buscar-licencia?tipo=jugador&federacion=13&texto=pe%C3%B1a&nacimiento=");

        Assert.Contains("<a href=\"https://www.padelfederacion.es/Estadisticas.asp?Id=900001\">900001</a>", html, StringComparison.Ordinal);
        Assert.Contains("<td>Peña</td>", html, StringComparison.Ordinal);
        Assert.Contains("Hay más resultados", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_la_API_rechaza_la_busqueda_se_ensena_su_mensaje()
    {
        using var web = new FabricaWeb(ConBuscadores());
        var html = await Get(web, "/buscar-licencia?tipo=jugador&texto=ana");

        Assert.Contains("Indica la federación de la licencia (1–99).", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_la_API_caida_el_buscador_avisa_sin_romper_la_pagina()
    {
        using var web = new FabricaWeb(new ApiFalsa { Caida = true });

        Assert.Contains("no está disponible ahora mismo", await Get(web, "/buscar-licencia?tipo=tecnico&texto=ana"), StringComparison.Ordinal);
        Assert.Contains("no están disponibles ahora mismo", await Get(web, "/buscar-ranking?q=ana"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("pe%C3%B1a")]
    [InlineData("900001")]
    public async Task El_ranking_busca_en_todos_y_ensena_solo_los_rankings_donde_aparece(string q)
    {
        using var web = new FabricaWeb(ConBuscadores());
        var html = await Get(web, "/buscar-ranking?q=" + q);

        Assert.Contains("<h2 class=\"bus-rk\">Ranking Absoluto Femenino</h2>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Ranking Absoluto Masculino", html, StringComparison.Ordinal);
        Assert.Contains("<td>7</td>", html, StringComparison.Ordinal);
        Assert.Contains("<td>850,5</td>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Un_texto_demasiado_corto_no_llega_a_la_API()
    {
        using var web = new FabricaWeb(ConBuscadores());
        var html = await Get(web, "/buscar-ranking?q=an");

        Assert.Contains("Escribe al menos 3 letras", html, StringComparison.Ordinal);
        Assert.Equal(1, web.Api.Llamadas);   // solo las federaciones del marco común
    }

    [Fact]
    public async Task La_portada_lleva_a_los_buscadores_nuevos()
    {
        using var web = new FabricaWeb(ConBuscadores());
        var html = await Get(web, "/");

        Assert.Contains("href=\"buscar-licencia\"", html, StringComparison.Ordinal);
        Assert.Contains("action=\"buscar-ranking\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Licencias_Buscar", html, StringComparison.Ordinal);
    }
}
