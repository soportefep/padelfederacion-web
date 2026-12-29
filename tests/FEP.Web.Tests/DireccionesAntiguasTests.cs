using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FEP.Web.Tests;

/// <summary>Direcciones de competición de la web actual que se redirigen (301) a las páginas nuevas.</summary>
public sealed class DireccionesAntiguasTests
{
    private static async Task<(HttpStatusCode Estado, string? Destino)> PedirAsync(string ruta, HttpMethod? metodo = null, string? dominio = null)
    {
        using var web = new FabricaWeb(new ApiFalsa());
        using var cliente = web.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var peticion = new HttpRequestMessage(metodo ?? HttpMethod.Get, new Uri(ruta, UriKind.Relative));
        if (dominio is not null) { peticion.Headers.Host = dominio; }
        using var r = await cliente.SendAsync(peticion);
        return (r.StatusCode, r.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData("/CalendarioFEP", "/calendario")]
    [InlineData("/calendariofep.asp", "/calendario")]
    [InlineData("/CalendarioFT", "/calendario-territorial")]
    [InlineData("/Calendario_Menores_FFAA", "/calendario-menores-ffaa")]
    [InlineData("/Calendario_Veteranos_FFAA", "/calendario-veteranos-ffaa")]
    [InlineData("/Campeonatos.asp", "/campeonatos")]
    [InlineData("/Empresas", "/torneos-empresas")]
    [InlineData("/Empresas.asp?ano=2017", "/torneos-empresas")]
    [InlineData("/Programa_Impulso", "/programa-impulso")]
    [InlineData("/Impulso.asp", "/programa-impulso")]
    [InlineData("/Archivos_Multimedia", "/multimedia")]
    [InlineData("/Campeonato?IdTorneo=28909", "/torneo?id=28909")]
    [InlineData("/Parejas-Inscritas?IdTorneo=28909", "/torneo?id=28909#inscritos")]
    [InlineData("/Torneos", "/circuito-menores")]
    [InlineData("/index.asp", "/")]
    [InlineData("/Torneo.asp?IdTorneo=9346", "/torneo?id=9346")]   // los .asp del circuito con otro nombre
    [InlineData("/Torneo_Inscritos.asp?IdTorneo=28909", "/torneo?id=28909#inscritos")]
    [InlineData("/Torneo_BuscoPareja.asp?IdTorneo=28909", "/busco-pareja?id=28909")]
    [InlineData("/Torneo_BuscoPareja_Contactar.asp?Id=8&IdTorneo=28909", "/busco-pareja?id=28909&jugador=8&accion=contactar")]
    [InlineData("/Torneo_AccesoInscripcion.asp?Id=1234&IdTorneo=28909", "/eliminar-inscripcion?pareja=1234&torneo=28909")]
    [InlineData("/Informacion2015.asp", "/circuito-menores#documentos")]
    [InlineData("/CEM2021.asp", "/circuito-menores?anio=2021#fases-previas")]
    [InlineData("/Multimedia_Fotos.asp?id=733", "/galeria?id=733")]
    [InlineData("/Multimedia.asp", "/multimedia?categoria=menores")]
    [InlineData("/TPV-OK?Id=1234", "/circuito-menores")]
    [InlineData("/Torneo_ok.asp?Id=1234&IdTorneo=28909", "/torneo?id=28909#inscritos")]
    [InlineData("/2018-Info", "/circuito-menores#documentos")]
    [InlineData("/2019-Info", "/circuito-menores#documentos")]
    [InlineData("/DossierDePrensa", "/circuito-menores#documentos")]
    [InlineData("/CEM-2021", "/circuito-menores?anio=2021#fases-previas")]
    [InlineData("/Camp_Clasificatorio.asp?fed=21709&idtorneo=21708", "/torneo?id=21709")]
    [InlineData("/Camp_Clasificatorio.asp?IdTorneo=21708&fed=0&genero=M", "/torneo?id=21708")]
    [InlineData("/Camp_Clasificatorio?IdTorneo=19721", "/circuito-menores?anio=2021#fases-previas")]
    [InlineData("/Torneos_Previo.asp?IdTorneo=19721", "/circuito-menores?anio=2021#fases-previas")]
    [InlineData("/Home", "/")]
    [InlineData("/Contacto.asp", "/contacto")]
    [InlineData("/Bullpadel", "/circuito-menores")]
    [InlineData("/IVIE?Id=5&Num=1", "/circuito-menores")]
    [InlineData("/Listado_Marcadores?IdTorneo=28909", "/torneo?id=28909")]
    [InlineData("/Autorizaciones-Acceso?Id=1234&IdTorneo=28909", "/firmar-autorizaciones?pareja=1234&torneo=28909")]
    [InlineData("/Acceso-Inscripcion?Id=1234&IdTorneo=28909", "/eliminar-inscripcion?pareja=1234&torneo=28909")]
    [InlineData("/Modificar-Inscripcion?idinsc=1234&idtorneo=28909", "/eliminar-inscripcion?pareja=1234&torneo=28909")]
    [InlineData("/Modificar-Foto?idtorneo=28909", "/torneo?id=28909#inscritos")]
    [InlineData("/Autorizaciones-Firmar?id=1234&jugador=99", "/firmar-autorizaciones?pareja=1234")]
    [InlineData("/Certificado-Acceso.asp?Id=1234&IdTorneo=28909", "/certificado?pareja=1234&torneo=28909")]
    [InlineData("/Certificado-Acceso?IdTorneo=28909", "/torneo?id=28909#inscritos")]
    [InlineData("/Certificado-Acceso?Id=abc", "/circuito-menores")]
    [InlineData("/Autorizaciones-Coach-Acceso?Id=77&IdTorneo=28909", "/torneo?id=28909#coach")]
    [InlineData("/Camp_Parejas_Coach_AccesoClausulas.asp?idlic=9001&id=31321", "/torneo?id=31321#coach")]
    [InlineData("/Aceptar_Coach_Clausulas.asp?Id=31321&idlic=9001", "/torneo?id=31321#coach")]
    [InlineData("/Camp_Parejas_Coach_AccesoClausulas?idlic=9001", "/campeonatos")]
    [InlineData("/Aceptar_Clausulas?Id=80011", "/firmar-autorizaciones?pareja=8001")]   // el enlace de los correos: inscripción y 1, 2 o 3
    [InlineData("/Aceptar_Clausulas.asp?id=80012", "/firmar-autorizaciones?pareja=8001")]
    [InlineData("/Aceptar_Clausulas?Id=80013", "/firmar-responsable?rol=coach-pareja&insc=8001")]
    [InlineData("/Aceptar_Clausulas?Id=80019", "/campeonatos")]
    [InlineData("/Aceptar_Clausulas?Id=1", "/campeonatos")]
    [InlineData("/Aceptar_Clausulas?Id=abc", "/campeonatos")]
    [InlineData("/Aceptar_Clausulas", "/campeonatos")]
    [InlineData("/Camp_Parejas_DescargaCertificado.asp?id=29919&idinscripcion=80761", "/certificado?pareja=8076&torneo=29919")]   // inscripción y 1, 2 o 3
    [InlineData("/Camp_Parejas_DescargaCertificado?idinscripcion=80762", "/certificado?pareja=8076")]
    [InlineData("/Camp_Parejas_DescargaCertificado.asp?id=29919&idinscripcion=80763", "/certificado-responsable?rol=coach-pareja&insc=8076")]
    [InlineData("/Camp_Parejas_DescargaCertificado.asp?id=29919&idinscripcion=80769", "/torneo?id=29919#inscritos")]
    [InlineData("/Camp_Parejas_DescargaCertificado.asp?idinscripcion=1", "/campeonatos")]
    [InlineData("/Camp_Parejas_MandarClausulas.asp?Id=29911&idinscripcion=8001", "/firmar-autorizaciones?pareja=8001&torneo=29911")]
    [InlineData("/Camp_Parejas_MandarClausulas?id=29911", "/torneo?id=29911#inscritos")]
    [InlineData("/Camp_Parejas_MandarClausulas", "/campeonatos")]
    [InlineData("/Certificado-Arbitro-Acceso.asp?Id=77&IdTorneo=28909", "/torneo?id=28909")]
    [InlineData("/Contactar-BuscoPareja?Id=8&IdTorneo=28909", "/busco-pareja?id=28909&jugador=8&accion=contactar")]
    [InlineData("/Acceso-BuscoPareja?Id=8", "/circuito-menores")]
    [InlineData("/Fotos?id=733", "/galeria?id=733")]
    [InlineData("/Galeria-Multimedia", "/multimedia?categoria=menores")]
    [InlineData("/Multimedia_Previo.asp?id=733", "/galeria?id=733")]
    [InlineData("/Videos?Id=abc", "/multimedia")]
    [InlineData("/Empr_Equipos.asp?IdTorneo=14412", "/torneo?id=14412")]
    [InlineData("/Torneos_Previo.asp?idtorneo=31320", "/torneo?id=31320")]
    [InlineData("/Torneos_Previo.asp?IdTorneo=31320", "/torneo?id=31320")]
    [InlineData("/Camp_Equipos.asp?IdTorneo=28212", "/torneo?id=28212")]
    [InlineData("/Camp_Equipos_Modificar.asp?idtorneo=28212", "/torneo?id=28212#que-hacer")]
    [InlineData("/Camp_Parejas.asp?IdTorneo=28127", "/torneo?id=28127")]
    [InlineData("/Camp_Parejas_Menores.asp?IdTorneo=28909", "/torneo?id=28909")]
    [InlineData("/Camp_Parejas_Menores_intro.asp", "/campeonatos")]
    [InlineData("/Camp_Parejas_intro.asp", "/campeonatos")]
    [InlineData("/Camp_Parejas_Error.asp?IdTorneo=28127&jug1=SI&jug2=&error1en=4&error2en=", "/torneo?id=28127")]
    [InlineData("/Camp_Parejas_Inclusivo.asp?IdTorneo=20388", "/torneo?id=20388")]
    [InlineData("/Camp_Parejas_Inclusivo_intro.asp", "/campeonatos")]
    [InlineData("/Camp_Parejas_Copa.asp?IdTorneo=20255", "/torneo?id=20255")]
    [InlineData("/Camp_Parejas_COpa_OK.asp?ale=1&IdTorneo=20255", "/torneo?id=20255")]
    [InlineData("/Camp_Parejas_Copa_Inscritos.asp?tipo=M&id=20255", "/torneo?id=20255#inscritos")]
    [InlineData("/Camp_Parejas_Inscritos.asp?tipo=F&id=28127", "/torneo?id=28127#inscritos")]
    [InlineData("/Camp_Parejas_CoachInscritos.asp?tipo=C&id=28127", "/torneo?id=28127#inscritos")]
    [InlineData("/Camp_Liga.asp?IdTorneo=21450", "/torneo?id=21450")]
    [InlineData("/PrevioEquipos.asp?IdTorneo=28212&Genero=X&Nivel=1&Cat=CADETE&Cuadro=Final", "/torneo?id=28212&cuadro=cadete-x-1-final#cuadros")]
    [InlineData("/EquiposEnfrentamientos.asp?idtorneo=28922&genero=M&cat=INFANTIL&Nivel=1&Cuadro=Final&Avance=2&Posicion=1", "/torneo?id=28922&cuadro=infantil-m-1-final#cuadros")]
    [InlineData("/PrevioEquipos.asp?IdTorneo=28212", "/torneo?id=28212#datos")]
    [InlineData("/Previo.asp?IdTorneo=29930&Genero=M&Nivel=5&Cat=ABSOLUTO&Cuadro=Final", "/torneo?id=29930&cuadro=absoluto-m-5-final#cuadros")]
    [InlineData("/Previo?IdTorneo=28714&Genero=F&Nivel=1&Cat=Cat35&Cuadro=Consola", "/torneo?id=28714&cuadro=cat35-f-1-consola#cuadros")]
    [InlineData("/Cuadro128.asp?idtorneo=29930&genero=M&Cat=ABSOLUTO&Nivel=7&Cuadro=Final", "/torneo?id=29930&cuadro=absoluto-m-7-final#cuadros")]
    [InlineData("/CuadroPrevia16-8.asp?idtorneo=29930&genero=Masculino&Cat=ABSOLUTO&Nivel=23&Cuadro=Final", "/torneo?id=29930&cuadro=absoluto-m-23-final#cuadros")]
    [InlineData("/CuadroEquipos8c.asp?idtorneo=28212&genero=X&cat=CADETE&Nivel=1&Cuadro=ConsolaA", "/torneo?id=28212&cuadro=cadete-x-1-consolaa#cuadros")]
    [InlineData("/Liguilla3Equipos.asp?idtorneo=28212&genero=F&cat=ALEVIN&Nivel=1&Cuadro=GrupoB", "/torneo?id=28212&cuadro=alevin-f-1-grupob#cuadros")]
    [InlineData("/Cuadro32.asp?idtorneo=29930&genero=M", "/torneo?id=29930#cuadros")]   // sin decir cuál
    [InlineData("/Previo.asp?IdTorneo=29930&Genero=M&Nivel=1&Cat=%22%3E%3Cscript%3E%0D%0A&Cuadro=Final", "/torneo?id=29930&cuadro=script-m-1-final#cuadros")]
    [InlineData("/Previo.asp", "/campeonatos")]
    [InlineData("/Torneos/Previo.asp?IdTorneo=31292&Genero=F&Nivel=1&Cat=ALEV%C3%8DN&Cuadro=Final", "/torneo?id=31292&cuadro=alevin-f-1-final#cuadros")]
    [InlineData("/Liguilla5.asp?idtorneo=29930&genero=M&Cat=ABSOLUTO&Nivel=13&Cuadro=Liguilla", "/torneo?id=29930&cuadro=absoluto-m-13-liguilla#cuadros")]
    [InlineData("/Liguilla4Equipos.asp?idtorneo=28212", "/torneo?id=28212#cuadros")]
    [InlineData("/Cuadro8Equipos.asp?idtorneo=28212", "/torneo?id=28212#cuadros")]
    [InlineData("/CuadroPrePrevia16-8.asp?idtorneo=28212", "/torneo?id=28212#cuadros")]
    [InlineData("/Previo.asp?IdTorneo=29930&Genero=M&Cat=ABSOLUTO&Nivel=abc&Cuadro=Final", "/torneo?id=29930#cuadros")]   // sin un nivel válido
    [InlineData("/Previo.asp?IdTorneo=19721", "/circuito-menores?anio=2021#fases-previas")]
    [InlineData("/EquiposAlineaciones?idtorneo=28212&genero=M&cat=1", "/alineaciones?torneo=28212")]
    [InlineData("/Equipos-Alineaciones-Veteranos.asp?idtorneo=28212", "/alineaciones?torneo=28212")]
    [InlineData("/Consulta_Tu_Licencia", "/consultar-licencia")]
    [InlineData("/Licencias_TuLicencia.asp", "/consultar-licencia")]
    [InlineData("/Licencias_TuLicenciaOk.asp", "/consultar-licencia")]
    [InlineData("/EquiposAlineaciones.asp", "/campeonatos")]
    [InlineData("/Torneos_Previo.asp", "/campeonatos")]   // sin número, o con uno que no lo es
    [InlineData("/Torneos_Previo.asp?idtorneo=abc", "/campeonatos")]
    public async Task Llevan_a_la_pagina_nueva_con_redireccion_permanente(string antigua, string nueva)
    {
        var (estado, destino) = await PedirAsync(antigua);

        Assert.Equal(HttpStatusCode.MovedPermanently, estado);
        Assert.Equal(nueva, destino);
    }

    /// <summary>Las que tendrán página propia: temporal, para que el navegador no se la guarde.</summary>
    [Theory]
    [InlineData("/Acreditaciones.asp?IdTorneo=28909", "/torneo?id=28909")]
    [InlineData("/Acreditaciones", "/circuito-menores")]
    public async Task Las_que_tendran_pagina_propia_se_redirigen_de_forma_temporal(string antigua, string nueva)
    {
        var (estado, destino) = await PedirAsync(antigua);

        Assert.Equal(HttpStatusCode.Found, estado);
        Assert.Equal(nueva, destino);
    }

    [Theory]
    [InlineData("/", "/circuito-menores")]
    [InlineData("/Home", "/circuito-menores")]
    [InlineData("/Contacto", "/contacto-menores")]
    [InlineData("/Campeonato?IdTorneo=28909", "/torneo?id=28909")]
    [InlineData("/index.asp", "/circuito-menores")]
    [InlineData("/docs/Resumen%20de%20prueba.pdf", "/circuito-menores#documentos")]
    public async Task Por_el_dominio_del_circuito_van_a_las_de_menores(string antigua, string nueva)
    {
        var (estado, destino) = await PedirAsync(antigua, dominio: "circuitomenores.padelfederacion.es");

        Assert.Equal(HttpStatusCode.MovedPermanently, estado);
        Assert.Equal(nueva, destino);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/torneo?id=28909")]   // Torneo.asp sí, pero /torneo es la página nueva
    [InlineData("/docs/otro.pdf")]   // solo por el dominio del circuito
    [InlineData("/Contacto")]   // en la web principal es el contacto general, no el de menores
    [InlineData("/circuito-menores")]
    [InlineData("/contacto-menores")]
    [InlineData("/campeonatos")]   // la página nueva (y «Campeonatos», que es la misma ruta) no se redirige
    [InlineData("/Campeonatos")]
    [InlineData("/calendario")]
    [InlineData("/Rankings")]      // rankings y estadísticas se sirven en su dirección antigua
    public async Task Las_paginas_nuevas_no_se_redirigen(string ruta)
    {
        var (estado, _) = await PedirAsync(ruta);

        Assert.NotEqual(HttpStatusCode.MovedPermanently, estado);
    }

    [Fact]
    public async Task Solo_se_redirigen_las_peticiones_de_lectura()
    {
        var (estado, _) = await PedirAsync("/Torneos_Previo.asp?idtorneo=1", HttpMethod.Post);

        Assert.NotEqual(HttpStatusCode.MovedPermanently, estado);
    }
}
