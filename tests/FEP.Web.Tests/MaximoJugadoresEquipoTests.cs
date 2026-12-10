using System.Net;

namespace FEP.Web.Tests;

/// <summary>«Integrantes (N de M)»: M es el máximo de jugadores por equipo que da la API (NumJugMax del desglose).</summary>
public sealed class MaximoJugadoresEquipoTests
{
    [Fact]
    public async Task Cada_equipo_muestra_cuantos_jugadores_tiene_de_su_maximo_si_la_API_lo_da()
    {
        var api = ApiFalsa.ConDatos()
            .Responde("/api/v1/competicion/torneos/28856", """
                {"id":28856,"federacion":0,"nombre":"Torneo de prueba por equipos","fechaInicio":"2026-11-27","fechaFin":"2026-11-29",
                 "finInscripcion":"2026-07-31T23:45:00","finInscripcionJugadores":null,"tipo":"EQUIPOS","modalidad":"VETERANOS",
                 "ciudad":"Zaragoza","provincia":50,"club":null,"cartelUrl":null,"pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "infoAdicional":null,"infoInscripcion":null,"observaciones":null,"infoImagen":null,"infoSeguridad":null,
                 "categorias":[],"jueces":[],"documentos":[]}
                """)
            .Responde("/api/v1/competicion/torneos/28856/equipos", """
                {"idTorneo":28856,"grupos":[
                  {"genero":"M","categoria":null,"nombre":"Masculino","maxJugadores":15,"equipos":[
                    {"id":1,"nombre":"CLUB DE PRUEBA","club":"Club","comunidad":"MADRID","puntos":10,
                     "jugadores":[{"nombre":"ANA PRUEBA","federacion":"MAD","ranking":null,"puntos":10},
                                  {"nombre":"LUIS EJEMPLO","federacion":"MAD","ranking":null,"puntos":0}]}]},
                  {"genero":"F","categoria":null,"nombre":"Femenino","maxJugadores":null,"equipos":[
                    {"id":2,"nombre":"CLUB FEMENINO","club":"Club","comunidad":"MADRID","puntos":5,
                     "jugadores":[{"nombre":"EVA PRUEBA","federacion":"MAD","ranking":null,"puntos":5}]}]}]}
                """);
        using var web = new FabricaWeb(api);

        using var cliente = web.CreateClient();
        var respuesta = await cliente.GetAsync(new Uri("/torneo?id=28856&handler=inscritos&n=2", UriKind.Relative));
        var seccion = await respuesta.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("<summary>Integrantes (2<span title=\"Máximo de jugadores por equipo\"> de 15</span>)</summary>", seccion, StringComparison.Ordinal);
        // Sin máximo en el desglose, solo el número de integrantes.
        Assert.Contains("<summary>Integrantes (1)</summary>", seccion, StringComparison.Ordinal);
    }
}
