using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.RateLimiting;
using FEP.Web.Api;
using Microsoft.Extensions.Options;

namespace FEP.Web.Federacion;

/// <summary>Consulta del formulario (<c>ConsultaFederadoDto</c> de FEP.Api).</summary>
public sealed record ConsultaFederadoWeb(string? Nombre, string? Telefono, string? Email, string? Asunto, string? Consulta, bool AceptaPrivacidad, string? Destino = null);

/// <summary>Respuesta de la API: si ha ido bien y, si no, el mensaje para quien escribe y el campo con el error (400).</summary>
public sealed record RespuestaConsultaWeb(bool Ok, string? Mensaje = null, string? Campo = null);

/// <summary>
/// «Portal de atención al federado/a»: manda la consulta a FEP.Api (<c>/api/v1/federacion/portal-federado/consultas</c>),
/// que la reenvía por correo a la FEP. Desde el servidor de la web, con la IP del visitante en <c>X-Forwarded-For</c>.
/// No lanza por errores de la API (devuelve su mensaje); sí si no responde o falla del todo.
/// </summary>
public sealed class ClientePortalFederado(HttpClient http)
{
    private const string Ruta = "api/v1/federacion/portal-federado/consultas";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<RespuestaConsultaWeb> EnviarAsync(ConsultaFederadoWeb consulta, string ip, CancellationToken ct)
    {
        using var peticion = new HttpRequestMessage(HttpMethod.Post, new Uri(Ruta, UriKind.Relative))
        {
            Content = JsonContent.Create(consulta, options: Json),
        };
        peticion.Headers.Accept.ParseAdd("application/json");
        peticion.Headers.TryAddWithoutValidation("X-Forwarded-For", ip);
        using var respuesta = await http.SendAsync(peticion, ct).ConfigureAwait(false);
        if (respuesta.IsSuccessStatusCode)
        {
            return new(true);
        }

        if ((int)respuesta.StatusCode >= 500 && respuesta.StatusCode != HttpStatusCode.ServiceUnavailable)
        {
            respuesta.EnsureSuccessStatusCode();
        }

        string? mensaje = null, campo = null;
        try
        {
            var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>(Json, ct).ConfigureAwait(false);
            if (problema.ValueKind == JsonValueKind.Object)
            {
                if (problema.TryGetProperty("errors", out var errores) && errores.ValueKind == JsonValueKind.Object)
                {
                    foreach (var c in errores.EnumerateObject())
                    {
                        if (c.Value.ValueKind == JsonValueKind.Array && c.Value.GetArrayLength() > 0)
                        {
                            (campo, mensaje) = (c.Name, c.Value[0].GetString());
                            break;
                        }
                    }
                }
                if (mensaje is null && problema.TryGetProperty("detail", out var detalle) && detalle.ValueKind == JsonValueKind.String)
                {
                    mensaje = detalle.GetString();
                }
            }
        }
        catch (JsonException)
        {
        }

        return new(false, mensaje ?? (respuesta.StatusCode == HttpStatusCode.TooManyRequests
            ? "Has enviado muchas consultas seguidas. Espera un rato y vuelve a intentarlo."
            : "No hemos podido enviar tu consulta. Revisa los datos y vuelve a intentarlo."), campo);
    }
}

/// <summary>Consultas por visitante (IP): pocas, para que nadie use el formulario para llenar el buzón de la FEP.</summary>
public sealed class LimitePortalFederado : IDisposable
{
    internal const int PorMinuto = 3;
    internal const int PorHora = 10;

    private readonly PartitionedRateLimiter<string> limitador = PartitionedRateLimiter.Create<string, string>(ip =>
        RateLimitPartition.Get(ip, _ => RateLimiter.CreateChained(
            new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions { PermitLimit = PorMinuto, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }),
            new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions { PermitLimit = PorHora, Window = TimeSpan.FromHours(1), QueueLimit = 0 }))));

    /// <summary>Si este visitante puede mandar otra consulta ahora (y la cuenta).</summary>
    public bool Permitir(HttpContext http)
    {
        using var permiso = limitador.AttemptAcquire(BuscoPareja.LimiteBuscoPareja.Ip(http));
        return permiso.IsAcquired;
    }

    public void Dispose() => limitador.Dispose();
}

/// <summary>Registro del Portal de atención al federado/a en la web.</summary>
public static class PortalFederadoExtensions
{
    public static IServiceCollection AddPortalFederado(this IServiceCollection services)
    {
        services.AddHttpClient<ClientePortalFederado>((sp, http) =>
        {
            var o = sp.GetRequiredService<IOptions<OpcionesFepApi>>().Value;
            http.BaseAddress = o.Base;
            http.Timeout = TimeSpan.FromSeconds(Math.Max(o.TiempoMaximoSegundos, 15));   // el correo puede tardar
        });
        services.AddSingleton<LimitePortalFederado>();
        return services;
    }
}
