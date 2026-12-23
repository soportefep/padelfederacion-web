using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FEP.Web.Tests;

/// <summary>Direcciones de competición de la web actual que se redirigen (301) a las páginas nuevas.</summary>
public sealed class DireccionesAntiguasTests
{
    private static async Task<(HttpStatusCode Estado, string? Destino)> PedirAsync(string ruta, HttpMethod? metodo = null)
    {
        using var web = new FabricaWeb(new ApiFalsa());
        using var cliente = web.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var peticion = new HttpRequestMessage(metodo ?? HttpMethod.Get, new Uri(ruta, UriKind.Relative));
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
    [InlineData("/2018-Info", "/circuito-menores#documentos")]
    [InlineData("/2019-Info", "/circuito-menores#documentos")]
    [InlineData("/DossierDePrensa", "/circuito-menores#documentos")]
    [InlineData("/CEM-2021", "/circuito-menores?anio=2021#fases-previas")]
    [InlineData("/Torneos_Previo.asp?IdTorneo=19721", "/circuito-menores?anio=2021#fases-previas")]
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
    [InlineData("/PrevioEquipos.asp?IdTorneo=28212&Genero=X&Nivel=1&Cat=CADETE&Cuadro=Final", "/torneo?id=28212#datos")]
    [InlineData("/EquiposEnfrentamientos.asp?idtorneo=28922&genero=M&cat=INFANTIL&Nivel=1&Cuadro=Final&Avance=2&Posicion=1", "/torneo?id=28922#cuadros")]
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

    [Theory]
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
