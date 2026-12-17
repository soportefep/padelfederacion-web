using System.Net;
using FEP.Web.Competicion;

namespace FEP.Web.Tests;

/// <summary>Ficha de un torneo por equipos con la inscripción abierta (antes Camp_Equipos.asp): plazos, opciones y lista de equipos.</summary>
public sealed class InscripcionEquiposTests
{
    private const string Pre = "La preinscripción de clubes cierra en", Equipos = "La inscripción de equipos cierra en";

    private static ApiFalsa Api(string pre, string equipos, string alta) => new ApiFalsa()
        .Responde("/api/v1/competicion/torneos/28870", $$"""
            {"id":28870,"federacion":0,"nombre":"Campeonato por equipos","fechaInicio":"2099-11-27","fechaFin":"2099-11-29",
             "finInscripcion":"{{pre}}","finInscripcionJugadores":"{{equipos}}","tipo":"EQUIPOS","modalidad":"ABSOLUTO","ciudad":"Zaragoza",
             "club":null,"cartelUrl":null,"pagoTpv":true,"wildcard":false,"entrenadores":0,"infoAdicional":null,"infoInscripcion":null,
             "observaciones":null,"categorias":[],"jueces":[],"documentos":[],"claseEquipos":"CLUBES","finPreinscripcionClub":"{{alta}}"}
            """)
        .Responde("/api/v1/competicion/torneos/28870/cuadros", "[]")
        // Con jugadores y puntos a propósito: aunque la API los diera, con la inscripción abierta no se enseñan.
        .Responde("/api/v1/competicion/torneos/28870/equipos", """
            {"idTorneo":28870,"grupos":[{"genero":"M","categoria":null,"nombre":"Masculino","equipos":[
              {"id":751,"nombre":"Club Uno","club":"Club Uno","comunidad":"Madrid","puntos":98765,"capitan":"CAPITÁN SECRETO","jugadores":[{"nombre":"JUGADOR SECRETO","puntos":98765}]},
              {"id":752,"nombre":"Club Dos","club":"Club Dos","comunidad":null,"puntos":4321,"jugadores":[]}]}]}
            """);

    private static async Task<string> GetAsync(FabricaWeb web, string ruta)
    {
        using var cliente = web.CreateClient();
        using var r = await cliente.GetAsync(new Uri(ruta, UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("2099-07-31T14:00:00", "2099-07-31T14:00:00", Pre, true)]
    [InlineData("2020-07-31T14:00:00", "2020-07-31T14:00:00", Equipos, true)]    // cerrada la preinscripción, los equipos siguen
    [InlineData("2020-07-31T14:00:00", "2099-09-30T23:45:00", Equipos, false)]   // sin preinscripción: su fecha no cuenta
    public async Task La_cabecera_y_los_datos_clave_dicen_que_plazo_es_cada_uno(string pre, string alta, string cuenta, bool conPreinscripcion)
    {
        using var web = new FabricaWeb(Api(pre, "2099-09-30T23:45:00", alta));

        var html = await GetAsync(web, "/torneo?id=28870");

        Assert.Contains("is-abierta\">Inscripción abierta", html, StringComparison.Ordinal);
        Assert.Contains($"<span>{cuenta}</span>", html, StringComparison.Ordinal);
        Assert.Contains("<dt>Inscripción de equipos</dt><dd>miércoles 30 de septiembre de 2099, a las 23:45</dd>", html, StringComparison.Ordinal);
        Assert.Equal(conPreinscripcion, html.Contains("<dt>Preinscripción de clubes</dt>", StringComparison.Ordinal));
        Assert.DoesNotContain("Buscar jugador", html, StringComparison.Ordinal);
        Assert.Contains("#equipos-inscritos\">Equipos inscritos</a>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_todo_cerrado_no_hay_cuenta_atras_ni_opciones()
    {
        using var web = new FabricaWeb(Api("2020-07-31T14:00:00", "2020-09-30T23:45:00", "2020-07-31T14:00:00"));
        var html = await GetAsync(web, "/torneo?id=28870") + await GetAsync(web, "/torneo?id=28870&handler=inscritos&n=2");
        Assert.DoesNotContain("data-cierre", html, StringComparison.Ordinal);
        Assert.DoesNotContain("¿Qué deseas hacer?", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task La_lista_abierta_se_busca_por_equipo_y_no_enseña_jugadores_ni_puntos()
    {
        using var web = new FabricaWeb(Api("2099-07-31T14:00:00", "2099-09-30T23:45:00", "2099-07-31T14:00:00"));
        var seccion = await GetAsync(web, "/torneo?id=28870&handler=inscritos&n=2");

        foreach (var html in new[] { seccion, await GetAsync(web, "/torneo?id=28870") })   // la sección suelta y dentro de la ficha
        {
            Assert.Contains("Club Uno", html, StringComparison.Ordinal);
            Assert.Contains("placeholder=\"Buscar equipo o club\"", html, StringComparison.Ordinal);
            Assert.DoesNotContain("SECRETO", html, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("98765", html.Replace(".", "", StringComparison.Ordinal), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Las_cuatro_opciones_llevan_a_su_pantalla_y_la_primera_solo_sale_en_plazo()
    {
        var fin = new DateTime(2026, 12, 4, 23, 59, 0);
        var abierta = MenuEquipos.De(7, true, fin);
        Assert.Equal(["preinscribir-club?torneo=7", "clubes-preinscritos?torneo=7", "crear-equipo?torneo=7", "torneo?id=7#equipos-inscritos"], abierta.Opciones.Select(o => o.Enlace));
        Assert.Null(abierta.FinPreinscripcion);
        Assert.Contains("pagar", abierta.Opciones[^1].Titulo, StringComparison.Ordinal);

        var cerrada = MenuEquipos.De(7, false, fin);
        Assert.Equal(abierta.Opciones.Skip(1), cerrada.Opciones);
        Assert.Equal(fin, cerrada.FinPreinscripcion);
    }
}
