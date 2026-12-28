using System.Net;

namespace FEP.Web.Infraestructura;

/// <summary>
/// La web está detrás de Cloudflare: la conexión llega desde una de sus direcciones y la del visitante viene en
/// <c>CF-Connecting-IP</c>. Se pone como dirección de la conexión, que es la que miran los límites por visitante y la que se
/// manda a FEP.Api. Solo si la conexión es de Cloudflare: la cabecera de cualquier otro se la puede inventar.
/// </summary>
public static class VisitanteCloudflare
{
    private const string Cabecera = "CF-Connecting-IP";

    /// <summary>
    /// Las redes de Cloudflare (https://www.cloudflare.com/ips-v4 e ips-v6, a 28/12/2026). Si añaden alguna y aquí falta, a
    /// quien entre por ella se le cuenta por la dirección de Cloudflare, como si no hubiera cabecera.
    /// </summary>
    private static readonly IPNetwork[] Redes =
    [
        .. new[]
        {
            "173.245.48.0/20", "103.21.244.0/22", "103.22.200.0/22", "103.31.4.0/22", "141.101.64.0/18", "108.162.192.0/18",
            "190.93.240.0/20", "188.114.96.0/20", "197.234.240.0/22", "198.41.128.0/17", "162.158.0.0/15", "104.16.0.0/13",
            "104.24.0.0/14", "172.64.0.0/13", "131.0.72.0/22",
            "2400:cb00::/32", "2606:4700::/32", "2803:f800::/32", "2405:b500::/32", "2405:8100::/32", "2a06:98c0::/29", "2c0f:f248::/32",
        }.Select(r => IPNetwork.Parse(r)),
    ];

    /// <summary>Va lo primero, antes de nada que mire la dirección del visitante.</summary>
    public static void UseVisitanteCloudflare(this IApplicationBuilder app) => app.Use((http, siguiente) =>
    {
        http.Connection.RemoteIpAddress = Visitante(http.Connection.RemoteIpAddress, http.Request.Headers[Cabecera]);
        return siguiente(http);
    });

    /// <summary>La dirección del visitante: la de la cabecera si la conexión es de Cloudflare; si no, la de la conexión.</summary>
    internal static IPAddress? Visitante(IPAddress? conexion, string? cabecera)
    {
        if (conexion is null)
        {
            return null;
        }

        var directa = conexion.IsIPv4MappedToIPv6 ? conexion.MapToIPv4() : conexion;
        return Array.Exists(Redes, r => r.Contains(directa)) && IPAddress.TryParse(cabecera, out var visitante) ? PorRed(visitante) : conexion;
    }

    /// <summary>En IPv6, la red (/64): cada visitante tiene una entera y puede cambiar de dirección dentro de ella.</summary>
    private static IPAddress PorRed(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6)
        {
            return ip.MapToIPv4();
        }

        var bytes = ip.GetAddressBytes();
        if (bytes.Length == 16)
        {
            Array.Clear(bytes, 8, 8);
        }

        return new IPAddress(bytes);
    }
}
