using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.RateLimiting;
using FEP.Web.Api;
using Microsoft.Extensions.Options;

namespace FEP.Web.Certificados;

/// <summary>Datos del certificado de participación (<c>CertificadoParticipacionDto</c> de FEP.Api). Lleva el DNI.</summary>
public sealed record CertificadoWeb(
    int Id, string Jugador, string? Dni, int Licencia, int IdTorneo, string Torneo, int? Temporada, string? Lugar,
    DateOnly? FechaInicio, DateOnly? FechaFin);

/// <summary>Por qué la API no da el certificado: código HTTP, su mensaje y, si lo dice, el motivo (<c>sin-firmar</c>…).</summary>
public sealed record FalloCertificado(int Estado, string Mensaje, string? Motivo);

/// <summary>
/// Certificados de participación desde FEP.Api (<c>POST /api/v1/competicion/certificados/equipos/{id}</c> y
/// <c>…/parejas/{id}</c>), desde el
/// servidor de la web: el navegador nunca habla con la API. Manda la IP del visitante en <c>X-Forwarded-For</c>.
/// </summary>
public sealed class ClienteCertificados(HttpClient http)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Los datos con la clave personal, o por qué no. Lanza si la API no responde o falla (5xx salvo 503).</summary>
    public Task<(CertificadoWeb? Datos, FalloCertificado? Fallo)> EquiposAsync(int id, string? clave, string ip, CancellationToken ct) =>
        PedirAsync(string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/certificados/equipos/{id}"), JsonContent.Create(new { clave }, options: Json), ip, ct);

    /// <summary>
    /// Los datos del jugador de la pareja <paramref name="id"/> con esa licencia y su clave personal, o por qué no. Lanza si
    /// la API no responde o falla (5xx salvo 503).
    /// </summary>
    public Task<(CertificadoWeb? Datos, FalloCertificado? Fallo)> ParejasAsync(int id, int? licencia, string? clave, string ip, CancellationToken ct) =>
        PedirAsync(string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/certificados/parejas/{id}"), JsonContent.Create(new { licencia, clave }, options: Json), ip, ct);

    private async Task<(CertificadoWeb? Datos, FalloCertificado? Fallo)> PedirAsync(string ruta, HttpContent cuerpo, string ip, CancellationToken ct)
    {
        using var peticion = new HttpRequestMessage(HttpMethod.Post, new Uri(ruta, UriKind.Relative)) { Content = cuerpo };
        peticion.Headers.Accept.ParseAdd("application/json");
        peticion.Headers.TryAddWithoutValidation("X-Forwarded-For", ip);
        using var respuesta = await http.SendAsync(peticion, ct).ConfigureAwait(false);
        if (respuesta.IsSuccessStatusCode)
        {
            return (await respuesta.Content.ReadFromJsonAsync<CertificadoWeb>(Json, ct).ConfigureAwait(false)
                ?? throw new HttpRequestException("La API devolvió un certificado vacío."), null);
        }

        if ((int)respuesta.StatusCode >= 500 && respuesta.StatusCode != HttpStatusCode.ServiceUnavailable)
        {
            respuesta.EnsureSuccessStatusCode();
        }

        string? mensaje = null, motivo = null;
        try
        {
            var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>(Json, ct).ConfigureAwait(false);
            if (problema.ValueKind == JsonValueKind.Object)
            {
                if (problema.TryGetProperty("detail", out var d) && d.ValueKind == JsonValueKind.String)
                {
                    mensaje = d.GetString();
                }
                if (problema.TryGetProperty("motivo", out var m) && m.ValueKind == JsonValueKind.String)
                {
                    motivo = m.GetString();
                }
            }
        }
        catch (JsonException)
        {
            // Sin cuerpo o con otro formato: mensaje genérico.
        }

        mensaje ??= respuesta.StatusCode switch
        {
            HttpStatusCode.Forbidden => "La clave no es la de la licencia de este jugador.",
            HttpStatusCode.NotFound => "No hay ninguna inscripción con ese número.",
            HttpStatusCode.TooManyRequests => "Demasiados intentos seguidos. Espera unos minutos y vuelve a intentarlo.",
            HttpStatusCode.ServiceUnavailable => "Ahora mismo no se puede descargar el certificado. Vuelve a intentarlo más tarde.",
            _ => "Ahora mismo no se puede descargar el certificado.",
        };
        return (null, new FalloCertificado((int)respuesta.StatusCode, mensaje, motivo));
    }
}

/// <summary>
/// Límite de peticiones de certificado por visitante: 5 por minuto y 20 por hora. Hace falta aquí porque FEP.Api ve
/// todas las peticiones de la web desde la IP de este servidor; la API limita además las claves equivocadas por licencia.
/// </summary>
public sealed class LimiteCertificados : IDisposable
{
    internal const int PorMinuto = 5;
    internal const int PorHora = 20;

    private readonly PartitionedRateLimiter<string> limitador = PartitionedRateLimiter.Create<string, string>(ip =>
        RateLimitPartition.Get(ip, _ => RateLimiter.CreateChained(
            new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions { PermitLimit = PorMinuto, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }),
            new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions { PermitLimit = PorHora, Window = TimeSpan.FromHours(1), QueueLimit = 0 }))));

    /// <summary>Si este visitante puede pedir otro certificado ahora (y lo cuenta).</summary>
    public bool Permitir(HttpContext http)
    {
        using var permiso = limitador.AttemptAcquire(BuscoPareja.LimiteBuscoPareja.Ip(http));
        return permiso.IsAcquired;
    }

    public void Dispose() => limitador.Dispose();
}

/// <summary>Registro de los certificados en la web.</summary>
public static class CertificadosExtensions
{
    public static IServiceCollection AddCertificados(this IServiceCollection services)
    {
        services.AddHttpClient<ClienteCertificados>((sp, http) =>
        {
            var o = sp.GetRequiredService<IOptions<OpcionesFepApi>>().Value;
            http.BaseAddress = o.Base;
            http.Timeout = TimeSpan.FromSeconds(Math.Max(o.TiempoMaximoSegundos, 10));
        });
        services.AddSingleton<LimiteCertificados>();
        return services;
    }
}
