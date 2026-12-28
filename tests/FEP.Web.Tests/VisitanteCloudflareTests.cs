using System.Net;
using FEP.Web.Infraestructura;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Web.Tests;

/// <summary>La web va detrás de Cloudflare: los límites por visitante cuentan por la dirección real, y no se puede falsear.</summary>
public sealed class VisitanteCloudflareTests
{
    [Theory]
    [InlineData("104.23.1.2", "203.0.113.7", "203.0.113.7")]
    [InlineData("::ffff:172.70.1.2", "203.0.113.7", "203.0.113.7")]
    [InlineData("2606:4700::1", "2001:db8:1:2:aaaa:bbbb:cccc:dddd", "2001:db8:1:2::")]   // en IPv6, por red
    [InlineData("104.23.1.2", "::ffff:203.0.113.7", "203.0.113.7")]
    [InlineData("198.51.100.9", "203.0.113.7", "198.51.100.9")]   // no es Cloudflare: la cabecera no vale
    [InlineData("127.0.0.1", "203.0.113.7", "127.0.0.1")]
    [InlineData("104.23.1.2", null, "104.23.1.2")]
    [InlineData("104.23.1.2", "no-es-una-ip", "104.23.1.2")]
    [InlineData("104.23.1.2", "203.0.113.7,203.0.113.8", "104.23.1.2")]
    public void La_direccion_es_la_de_la_cabecera_solo_si_la_conexion_es_de_Cloudflare(string conexion, string? cabecera, string visitante) =>
        Assert.Equal(IPAddress.Parse(visitante), VisitanteCloudflare.Visitante(IPAddress.Parse(conexion), cabecera));

    [Theory]
    [InlineData("104.23.1.2", 40)]     // Cloudflare: cada visitante tiene su límite
    [InlineData("198.51.100.9", 30)]   // otro: cambiar la cabecera no da más consultas
    public async Task Cada_visitante_tiene_su_limite(string conexion, int conNombre)
    {
        var api = new ApiFalsa().Responde("/api/v1/competicion/inscripciones/parejas/torneos/31400/licencias/1001?tecnico=false",
            """{"renovada":true,"nombre":"ANA PRUEBA"}""");
        using var base_ = new FabricaWeb(api);
        using var web = base_.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton<IStartupFilter>(new Conexion(IPAddress.Parse(conexion)))));
        var cliente = web.CreateClient();
        var bien = 0;
        for (var i = 1; i <= 40; i++)
        {
            using var peticion = new HttpRequestMessage(HttpMethod.Get, "/inscribirse?handler=Nombre&torneo=31400&licencia=1001");
            peticion.Headers.Add("CF-Connecting-IP", $"203.0.113.{i}");
            using var r = await cliente.SendAsync(peticion);
            bien += r.StatusCode == HttpStatusCode.OK ? 1 : 0;
        }

        Assert.Equal(conNombre, bien);
    }

    /// <summary>La dirección desde la que llega la conexión (en las pruebas no hay ninguna).</summary>
    private sealed class Conexion(IPAddress ip) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((http, siguiente) =>
            {
                http.Connection.RemoteIpAddress = ip;
                return siguiente(http);
            });
            next(app);
        };
    }
}
