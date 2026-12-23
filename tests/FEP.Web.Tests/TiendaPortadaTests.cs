namespace FEP.Web.Tests;

/// <summary>Anuncio flotante de la tienda oficial de la selección: solo en la portada y oculto hasta que lo muestra main.js.</summary>
public sealed class TiendaPortadaTests
{
    [Fact]
    public async Task La_portada_lleva_el_anuncio_oculto_con_el_enlace_a_la_tienda()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        using var cliente = web.CreateClient();
        var html = await cliente.GetStringAsync(new Uri("/", UriKind.Relative));

        Assert.Contains("<aside class=\"tda\" id=\"tienda\" aria-labelledby=\"tdaT\" data-guardar=\"fep_tienda_cerrada\" data-dias=\"7\" hidden>", html, StringComparison.Ordinal);
        Assert.Contains("href=\"https://padelproshop.com/pages/seleccion-espanola-federacion-espanola-padel\" target=\"_blank\" rel=\"noopener sponsored\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Las_demas_paginas_no_llevan_el_anuncio()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        using var cliente = web.CreateClient();
        var html = await cliente.GetStringAsync(new Uri("/politica-cookies", UriKind.Relative));

        Assert.DoesNotContain("id=\"tienda\"", html, StringComparison.Ordinal);
    }
}