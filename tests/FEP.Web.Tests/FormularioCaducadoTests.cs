using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FEP.Web.Tests;

/// <summary>Un formulario con el token caducado (página vieja o F5 tras enviar) vuelve a la página con aviso, no da 400.</summary>
public sealed class FormularioCaducadoTests
{
    [Theory]
    [InlineData("/mi-club?handler=Entrar", "/mi-club?formulario=caducado")]
    [InlineData("/mi-portal?handler=Entrar", "/mi-portal?formulario=caducado")]
    public async Task Con_el_token_caducado_vuelve_a_la_pagina_con_aviso(string envio, string vuelta)
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        var c = web.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost") });
        using var cuerpo = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["club"] = "129026", ["Licencia"] = "18163", ["Clave"] = "x", ["__RequestVerificationToken"] = "token-de-una-pagina-vieja",
        });

        var r = await c.PostAsync(new Uri(envio, UriKind.Relative), cuerpo);
        var html = await (await c.GetAsync(r.Headers.Location)).Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Equal(vuelta, r.Headers.Location!.OriginalString);
        Assert.Contains("La página había caducado y el formulario no se ha enviado.", html, StringComparison.Ordinal);
        Assert.DoesNotContain(web.Api.Peticiones, p => p.Metodo == "POST");
    }

    [Fact]
    public async Task Sin_el_parametro_no_hay_aviso()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        var html = await web.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") }).GetStringAsync(new Uri("/mi-club", UriKind.Relative));

        Assert.DoesNotContain("La página había caducado", html, StringComparison.Ordinal);
    }
}
