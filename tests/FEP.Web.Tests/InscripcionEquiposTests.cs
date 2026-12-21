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
        var abierta = MenuEquipos.De(7, true, fin, AltaClub.ConPreinscripcion);
        Assert.Equal(["preinscribir-club?torneo=7", "clubes-preinscritos?torneo=7", "crear-equipo?torneo=7", "torneo?id=7#equipos-inscritos"], abierta.Opciones.Select(o => o.Enlace));
        Assert.Null(abierta.FinPreinscripcion);
        Assert.Contains("pagar", abierta.Opciones[^1].Titulo, StringComparison.Ordinal);

        var cerrada = MenuEquipos.De(7, false, fin, AltaClub.ConPreinscripcion);
        Assert.Equal(abierta.Opciones.Skip(1), cerrada.Opciones);
        Assert.Equal(fin, cerrada.FinPreinscripcion);
    }

    [Theory]
    [InlineData("2020-07-31T14:00:00", "2099-09-30T23:45:00", false)]   // Preinscripcion = N: el alta acaba con los equipos
    [InlineData("2099-07-31T14:00:00", "2099-07-31T14:00:00", true)]
    public async Task Sin_preinscripcion_se_habla_de_pagar_y_de_clubes_inscritos_en_todas_las_pantallas(string pre, string alta, bool conPreinscripcion)
    {
        using var web = new FabricaWeb(Api(pre, "2099-09-30T23:45:00", alta)
            .Responde("/api/v1/competicion/torneos/28870/clubes-preinscritos", """{"idTorneo":28870,"torneo":"Campeonato por equipos","modalidad":"ABSOLUTO","porFederacion":false,"clubes":[]}""")
            .Responde("/api/v1/competicion/torneos/28870/preinscripcion", $$"""
                {"idTorneo":28870,"torneo":"Campeonato por equipos","finPreinscripcion":"{{alta}}","abierta":true,"motivo":null,"clubLibre":true,
                 "clubes":[{"id":"0012345","nombre":"CLUB DE PRUEBA"}],"categorias":[{"clave":"M-ABSOLUTO","genero":"M","nombre":"Absoluta masculina","cuota":120,"maxEquipos":3}],"cuenta":null}
                """)
            .Responde("/api/v1/competicion/equipos/pagos/preinscripciones/7", """{"id":7,"idTorneo":28870,"torneo":"Campeonato por equipos","nombre":"CLUB DE PRUEBA","importe":120,"estado":"pendiente","conTarjeta":true,"cuenta":"ES00"}"""));

        var paginas = new Dictionary<string, string>();
        foreach (var ruta in new[] { "/torneo?id=28870", "/torneo?id=28870&handler=inscritos&n=2", "/clubes-preinscritos?torneo=28870", "/preinscribir-club?torneo=28870", "/crear-equipo?torneo=28870", "/equipos-club?torneo=28870", "/pago-equipos?preinscripcion=7" })
        {
            paginas[ruta] = await GetAsync(web, ruta);
            if (!conPreinscripcion)
            {
                // Las direcciones y las clases siguen siendo las mismas; lo que se lee, no.
                var leido = System.Text.RegularExpressions.Regex.Replace(paginas[ruta], "<main|<script.*?</script>|<!--.*?-->|<[^>]+>", " ", System.Text.RegularExpressions.RegexOptions.Singleline);
                Assert.DoesNotContain("preinscri", leido, StringComparison.OrdinalIgnoreCase);
            }
        }

        var opciones = paginas["/torneo?id=28870&handler=inscritos&n=2"];
        Assert.Contains(conPreinscripcion ? "Preinscribir el club" : "Realizar el pago de los equipos del club", opciones, StringComparison.Ordinal);
        Assert.Contains(conPreinscripcion ? "Ver los clubes preinscritos" : "Ver los clubes que han realizado el pago", opciones, StringComparison.Ordinal);
        Assert.Contains("href=\"preinscribir-club?torneo=28870\"", opciones, StringComparison.Ordinal);
        Assert.Contains(conPreinscripcion ? "Clubes preinscritos" : "Clubes inscritos", paginas["/clubes-preinscritos?torneo=28870"], StringComparison.Ordinal);
        Assert.Contains(conPreinscripcion ? "Enviar la preinscripción" : "Enviar la inscripción", paginas["/preinscribir-club?torneo=28870"], StringComparison.Ordinal);
    }

    private static ApiFalsa ApiFederaciones(string modalidad, bool liga = false) => new ApiFalsa()
        .Responde("/api/v1/competicion/torneos/29903", $$"""
            {"id":29903,"federacion":0,"nombre":"Campeonato por equipos","fechaInicio":"2099-11-27","fechaFin":"2099-11-29",
             "finInscripcion":"2020-07-31T14:00:00","finInscripcionJugadores":"2099-09-30T23:45:00","tipo":"EQUIPOS","modalidad":"{{modalidad}}","ciudad":"Logroño",
             "club":null,"cartelUrl":null,"pagoTpv":true,"wildcard":false,"entrenadores":0,"infoAdicional":null,"infoInscripcion":null,
             "observaciones":null,"categorias":[{"id":"1","nombre":"Primera categoría","genero":"M","cuota":90}],"jueces":[],"documentos":[],"claseEquipos":"AUTONOMICA","finPreinscripcionClub":null,"liga":{{(liga ? "true" : "false")}}}
            """)
        .Responde("/api/v1/competicion/torneos/29903/cuadros", "[]")
        .Responde("/api/v1/competicion/torneos/29903/equipos", """
            {"idTorneo":29903,"grupos":[{"genero":"M","categoria":null,"nombre":"Masculino","equipos":[
              {"id":710,"nombre":"Federación de Madrid","club":null,"comunidad":null,"puntos":null,"jugadores":[]},
              {"id":711,"nombre":"Federación de Navarra","club":null,"comunidad":null,"puntos":null,"jugadores":[]}]}]}
            """)
        .Responde("/api/v1/competicion/torneos/29903/clubes-preinscritos", """{"idTorneo":29903,"torneo":"Campeonato por equipos","modalidad":"SEL_MEN","porFederacion":true,"clubes":[]}""")
        .Responde("/api/v1/competicion/inscripciones/equipos/710", """
            {"id":710,"idTorneo":29903,"torneo":"Campeonato por equipos","fechaInicio":"2099-11-27","finInscripcion":"2099-09-30T23:45:00","abierta":true,
             "nombre":"Federación de Madrid","genero":"Masculino","capitan":null,"jugadores":[],"sePuedeEliminar":true}
            """);

    [Theory]
    [InlineData("SEL_MEN", false)]    // selecciones: con su formulario propio, también aquí
    [InlineData("ABSOLUTO", false)]   // otro torneo de federaciones: se crea aquí
    public async Task En_un_torneo_de_federaciones_ninguna_pantalla_habla_de_clubes(string modalidad, bool enWebActual)
    {
        using var web = new FabricaWeb(ApiFederaciones(modalidad));
        var paginas = new Dictionary<string, string>();
        foreach (var ruta in new[] { "/torneo?id=29903", "/torneo?id=29903&handler=inscritos&n=2", "/clubes-preinscritos?torneo=29903", "/crear-equipo?torneo=29903", "/equipos-club?torneo=29903", "/modificar-equipo?equipo=710", "/eliminar-equipo?equipo=710" })
        {
            paginas[ruta] = await GetAsync(web, ruta);
            var cuerpo = paginas[ruta][Math.Max(0, paginas[ruta].IndexOf("<main", StringComparison.Ordinal))..].Split("</main>")[0];
            var leido = System.Text.RegularExpressions.Regex.Replace(cuerpo, "<script.*?</script>|<!--.*?-->|<[^>]+>", " ", System.Text.RegularExpressions.RegexOptions.Singleline);
            Assert.False(System.Text.RegularExpressions.Regex.IsMatch(leido, @"\bclub(es)?\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase), $"{ruta} habla de clubes");
        }

        var ficha = paginas["/torneo?id=29903&handler=inscritos&n=2"];
        Assert.Equal(2, ficha.Split("class=\"eqh__paso\"").Length - 1);   // crear y modificar, como Camp_Equipos.asp
        Assert.Contains("Con la clave de la federación", ficha, StringComparison.Ordinal);
        Assert.Contains("Buscar equipo o federación", ficha, StringComparison.Ordinal);
        Assert.Contains("Federaciones preinscritas</a>", paginas["/torneo?id=29903"], StringComparison.Ordinal);

        const string crear = "https://www.padelfederacion.es/Camp_Equipos_Nuevo.asp?idtorneo=29903", modificar = "https://www.padelfederacion.es/Camp_Equipos_ModificarEquipo.asp?Idequipo=710&IdTorneo=29903";
        Assert.Equal(enWebActual, ficha.Contains(crear, StringComparison.Ordinal));
        Assert.Equal(!enWebActual, ficha.Contains("href=\"crear-equipo?torneo=29903\"", StringComparison.Ordinal));
        Assert.Equal(enWebActual, paginas["/crear-equipo?torneo=29903"].Contains(crear, StringComparison.Ordinal));
        Assert.Equal(!enWebActual, paginas["/crear-equipo?torneo=29903"].Contains("name=\"Clave\"", StringComparison.Ordinal));
        Assert.Equal(enWebActual, paginas["/modificar-equipo?equipo=710"].Contains(modificar, StringComparison.Ordinal));
        Assert.Equal(!enWebActual, paginas["/modificar-equipo?equipo=710"].Contains("name=\"Codigo\"", StringComparison.Ordinal));
        Assert.Contains("name=\"Codigo\"", paginas["/eliminar-equipo?equipo=710"], StringComparison.Ordinal);   // eliminar sí se hace aquí
    }

    private static ApiFalsa ApiCopa(bool abierta = true) => new ApiFalsa()
        .Responde("/api/v1/competicion/torneos/29904", $$"""
            {"id":29904,"federacion":0,"nombre":"Copa de España","fechaInicio":"2099-11-27","fechaFin":"2099-11-29",
             "finInscripcion":"2099-07-31T14:00:00","finInscripcionJugadores":"2099-09-30T23:45:00","tipo":"EQUIPOS","modalidad":"ABSOLUTO","ciudad":"Sevilla",
             "club":null,"cartelUrl":null,"pagoTpv":true,"wildcard":false,"entrenadores":0,"infoAdicional":null,"infoInscripcion":null,
             "observaciones":null,"categorias":[],"jueces":[],"documentos":[],"claseEquipos":"CLUBES","finPreinscripcionClub":"2099-07-31T14:00:00","copa":true}
            """)
        .Responde("/api/v1/competicion/torneos/29904/cuadros", "[]")
        .Responde("/api/v1/competicion/torneos/29904/equipos", """
            {"idTorneo":29904,"grupos":[
              {"genero":"M","categoria":"Primera categoría","nombre":"Masculino · Primera categoría","equipos":[{"id":711,"nombre":"EL ENCINAR","club":"El Encinar","comunidad":"MADRID","puntos":null,"jugadores":[]}]},
              {"genero":"F","categoria":"Segunda categoría","nombre":"Femenino · Segunda categoría","equipos":[{"id":712,"nombre":"LOS OLIVOS","club":"Los Olivos","comunidad":"MADRID","puntos":null,"jugadores":[]}]}]}
            """)
        .Responde("/api/v1/competicion/inscripciones/equipos/711", $$"""
            {"id":711,"idTorneo":29904,"torneo":"Copa de España","fechaInicio":"2099-11-27","finInscripcion":"2099-09-30T23:45:00","abierta":{{(abierta ? "true" : "false")}},
             "nombre":"EL ENCINAR","genero":"Masculino","capitan":null,"jugadores":[],"sePuedeEliminar":false}
            """);

    [Fact]
    public async Task En_la_Copa_paga_la_federacion_y_los_equipos_se_crean_y_se_modifican_en_la_web_actual()
    {
        using var web = new FabricaWeb(ApiCopa());
        var ficha = await GetAsync(web, "/torneo?id=29904");
        var inscritos = await GetAsync(web, "/torneo?id=29904&handler=inscritos&n=2");

        Assert.Equal(4, inscritos.Split("class=\"eqh__paso\"").Length - 1);   // crear, modificar, pagar y el Excel; sin preinscribir ni clubes
        Assert.Contains("href=\"excel-copa?torneo=29904\"", inscritos, StringComparison.Ordinal);
        Assert.Contains("Con la clave de la federación", inscritos, StringComparison.Ordinal);
        Assert.Contains("href=\"pago-copa?torneo=29904\"", inscritos, StringComparison.Ordinal);
        Assert.Contains("Masculino · Primera categoría", inscritos, StringComparison.Ordinal);
        Assert.Contains("Femenino · Segunda categoría", inscritos, StringComparison.Ordinal);
        foreach (var html in new[] { ficha, inscritos })
        {
            Assert.DoesNotContain("href=\"preinscribir-club", html, StringComparison.Ordinal);
            Assert.DoesNotContain("href=\"clubes-preinscritos", html, StringComparison.Ordinal);
            Assert.DoesNotContain("href=\"equipos-club", html, StringComparison.Ordinal);
            Assert.DoesNotContain("Preinscripción de clubes", html, StringComparison.Ordinal);
        }

        // Antes se creaban y se modificaban en la web actual (Camp_Equipos_Copa_*.asp); eliminarlos sigue sin poderse.
        Assert.Contains("href=\"crear-equipo?torneo=29904\"", inscritos, StringComparison.Ordinal);
        Assert.DoesNotContain("Camp_Equipos_Nuevo.asp", inscritos, StringComparison.Ordinal);
        Assert.Contains("name=\"Clave\"", await GetAsync(web, "/crear-equipo?torneo=29904"), StringComparison.Ordinal);

        var equipo = await GetAsync(web, "/modificar-equipo?equipo=711");
        Assert.Contains("name=\"Codigo\"", equipo, StringComparison.Ordinal);
        Assert.DoesNotContain("Camp_Equipos_ModificarEquipo.asp", equipo, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"eliminar-equipo", equipo, StringComparison.Ordinal);

        // Con la clave de la federación, solo sus equipos (la API los filtra por Grupo2).
        Assert.Contains("name=\"Clave\"", await GetAsync(web, "/equipos-club?torneo=29904"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Un_equipo_de_la_Copa_no_se_modifica_con_la_inscripcion_cerrada()
    {
        using var web = new FabricaWeb(ApiCopa(abierta: false));
        var html = await GetAsync(web, "/modificar-equipo?equipo=711");
        Assert.Contains("La inscripción del torneo ya está cerrada", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Codigo\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task En_una_liga_de_federaciones_no_se_habla_de_preinscripcion_y_sale_su_cuota()
    {
        using var web = new FabricaWeb(ApiFederaciones("ABSOLUTO", liga: true));
        var ficha = await GetAsync(web, "/torneo?id=29903");
        var inscritos = await GetAsync(web, "/torneo?id=29903&handler=inscritos&n=2");
        var crear = await GetAsync(web, "/crear-equipo?torneo=29903");

        foreach (var html in new[] { ficha, inscritos, crear })
        {
            var cuerpo = html[Math.Max(0, html.IndexOf("<main", StringComparison.Ordinal))..].Split("</main>")[0];
            Assert.DoesNotContain("preinscri", cuerpo, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Equal(2, inscritos.Split("class=\"eqh__paso\"").Length - 1);
        Assert.Contains("href=\"crear-equipo?torneo=29903\"", inscritos, StringComparison.Ordinal);
        Assert.Contains("Modificar, eliminar o pagar un equipo", inscritos, StringComparison.Ordinal);
        Assert.Contains("href=\"equipos-club?torneo=29903\"", inscritos, StringComparison.Ordinal);
        Assert.Contains("90 €", ficha, StringComparison.Ordinal);
        Assert.Contains("name=\"Clave\"", crear, StringComparison.Ordinal);
    }
}
