using System.Net;
using System.Threading.RateLimiting;
using FEP.Web.Api;
using Microsoft.Extensions.Options;

namespace FEP.Web.BuscoPareja;

/// <summary>
/// Límite de envíos de «Busco pareja» (altas, cambios, bajas, claves y contactos) por visitante: 10 por minuto y 40 por
/// hora. Hace falta aquí porque FEP.Api ve todas las peticiones de la web desde la IP de este servidor; la API pone
/// además su límite de contactos por licencia y email.
/// </summary>
public sealed class LimiteBuscoPareja : IDisposable
{
    internal const int PorMinuto = 10;
    internal const int PorHora = 40;

    private readonly PartitionedRateLimiter<string> limitador = PartitionedRateLimiter.Create<string, string>(ip =>
        RateLimitPartition.Get(ip, _ => RateLimiter.CreateChained(
            new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions { PermitLimit = PorMinuto, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }),
            new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions { PermitLimit = PorHora, Window = TimeSpan.FromHours(1), QueueLimit = 0 }))));

    /// <summary>IP del visitante (la que se manda a la API en <c>X-Forwarded-For</c>).</summary>
    public static string Ip(HttpContext http) => http.Connection.RemoteIpAddress?.ToString() ?? IPAddress.None.ToString();

    /// <summary>Si este visitante puede hacer otro envío ahora (y lo cuenta).</summary>
    public bool Permitir(HttpContext http)
    {
        using var permiso = limitador.AttemptAcquire(Ip(http));
        return permiso.IsAcquired;
    }

    public void Dispose() => limitador.Dispose();
}

/// <summary>Registro de «Busco pareja» en la web.</summary>
public static class BuscoParejaExtensions
{
    public static IServiceCollection AddBuscoPareja(this IServiceCollection services)
    {
        services.AddHttpClient<ClienteBuscoPareja>((sp, http) =>
        {
            var o = sp.GetRequiredService<IOptions<OpcionesFepApi>>().Value;
            http.BaseAddress = o.Base;
            // El contacto espera al envío del correo: algo más que las lecturas.
            http.Timeout = TimeSpan.FromSeconds(Math.Max(o.TiempoMaximoSegundos, 30));
        });
        services.AddSingleton<LimiteBuscoPareja>();
        return services;
    }
}
