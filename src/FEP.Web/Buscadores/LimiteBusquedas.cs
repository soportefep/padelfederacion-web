using System.Net;
using System.Threading.RateLimiting;

namespace FEP.Web.Buscadores;

/// <summary>
/// Límite de búsquedas de personas (licencias y ranking) por visitante: 30 por minuto, como
/// <c>Limites:BusquedasSensiblesPorMinuto</c> de FEP.Api. Hace falta aquí porque la API ve todas las búsquedas de la web
/// como si vinieran de la misma dirección (la del servidor de la web).
/// </summary>
public sealed class LimiteBusquedas : IDisposable
{
    internal const int PorMinuto = 30;

    private readonly PartitionedRateLimiter<string> limitador = PartitionedRateLimiter.Create<string, string>(ip =>
        RateLimitPartition.GetFixedWindowLimiter(ip, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = PorMinuto, Window = TimeSpan.FromMinutes(1), QueueLimit = 0,
        }));

    /// <summary>Si este visitante puede hacer otra búsqueda ahora (y la cuenta).</summary>
    public bool Permitir(HttpContext http)
    {
        using var permiso = limitador.AttemptAcquire(http.Connection.RemoteIpAddress?.ToString() ?? IPAddress.None.ToString());
        return permiso.IsAcquired;
    }

    public void Dispose() => limitador.Dispose();
}
