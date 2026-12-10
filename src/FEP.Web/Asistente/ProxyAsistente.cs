using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Threading.RateLimiting;
using FEP.Web.Api;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace FEP.Web.Asistente;

/// <summary>
/// Asistente FEPi (burbuja de chat, <c>assets/js/fepi.js</c>). El navegador nunca habla con FEP.Api: pregunta a esta
/// misma web en <c>POST /api/v1/asistente/chat</c> y el servidor reenvía la conversación a
/// <c>POST /api/v1/asistente/chat</c> de FEP.Api tal cual (mismo contrato) y devuelve su respuesta.
/// </summary>
internal static partial class ProxyAsistente
{
    public const string Ruta = "/api/v1/asistente/chat";
    private const string RutaApi = "api/v1/asistente/chat";
    private const string Politica = "asistente";
    private const string UrlContacto = "https://www.padelfederacion.es/Contacto";

    /// <summary>Tamaño máximo de la conversación que se acepta (20 mensajes de hasta 6000 caracteres caben de sobra).</summary>
    private const int BytesMaximos = 256 * 1024;

    /// <summary>
    /// Mismos límites que FEP.Api por defecto (<c>Asistente:PreguntasPorMinuto</c> = 6 y <c>PreguntasPorHora</c> = 60),
    /// pero contados aquí por visitante: la API recibe todas las preguntas desde la IP de este servidor.
    /// </summary>
    private const int PreguntasPorMinuto = 6;
    private const int PreguntasPorHora = 60;

    public static IServiceCollection AddProxyAsistente(this IServiceCollection services)
    {
        // Cliente propio: la respuesta puede tardar (varias búsquedas en la normativa), no los 3 s de la portada.
        services.AddHttpClient(nameof(ProxyAsistente), (sp, http) =>
        {
            http.BaseAddress = sp.GetRequiredService<IOptions<OpcionesFepApi>>().Value.Base;
            http.Timeout = TimeSpan.FromSeconds(95);
        });

        services.AddRateLimiter(o =>
        {
            o.AddPolicy(Politica, http => RateLimitPartition.Get(IpVisitante(http), _ => RateLimiter.CreateChained(
                new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions { PermitLimit = PreguntasPorMinuto, Window = TimeSpan.FromMinutes(1) }),
                new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions { PermitLimit = PreguntasPorHora, Window = TimeSpan.FromHours(1) }))));
            o.OnRejected = async (contexto, ct) =>
            {
                var respuesta = contexto.HttpContext.Response;
                if (contexto.Lease.TryGetMetadata(MetadataName.RetryAfter, out var espera))
                {
                    respuesta.Headers.RetryAfter = ((int)Math.Ceiling(espera.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                await Problema(contexto.HttpContext, StatusCodes.Status429TooManyRequests,
                    "Demasiadas preguntas seguidas. Espera un momento y vuelve a intentarlo.").ConfigureAwait(false);
            };
        });

        return services;
    }

    public static IEndpointRouteBuilder MapProxyAsistente(this IEndpointRouteBuilder app)
    {
        app.MapPost(Ruta, ReenviarAsync).RequireRateLimiting(Politica).DisableAntiforgery();
        return app;
    }

    private static async Task ReenviarAsync(HttpContext http, IHttpClientFactory fabrica, ILoggerFactory logs)
    {
        var ct = http.RequestAborted;
        http.Response.Headers.CacheControl = "no-store";

        if (http.Request.ContentType is not { } tipo || !tipo.StartsWith("application/json", StringComparison.OrdinalIgnoreCase))
        {
            await Problema(http, StatusCodes.Status415UnsupportedMediaType, "La conversación se envía en JSON.").ConfigureAwait(false);
            return;
        }

        if (http.Request.ContentLength > BytesMaximos)
        {
            await Problema(http, StatusCodes.Status413PayloadTooLarge, "La conversación es demasiado larga.").ConfigureAwait(false);
            return;
        }

        // Se lee con tope aunque no venga Content-Length (envío por trozos).
        using var cuerpo = new MemoryStream();
        var buffer = new byte[16 * 1024];
        int leidos;
        while ((leidos = await http.Request.Body.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
        {
            if (cuerpo.Length + leidos > BytesMaximos)
            {
                await Problema(http, StatusCodes.Status413PayloadTooLarge, "La conversación es demasiado larga.").ConfigureAwait(false);
                return;
            }
            await cuerpo.WriteAsync(buffer.AsMemory(0, leidos), ct).ConfigureAwait(false);
        }

        using var peticion = new HttpRequestMessage(HttpMethod.Post, RutaApi)
        {
            Content = new ByteArrayContent(cuerpo.ToArray()) { Headers = { ContentType = new MediaTypeHeaderValue("application/json") } },
        };
        peticion.Headers.Accept.ParseAdd("application/json");
        peticion.Headers.TryAddWithoutValidation("X-Forwarded-For", IpVisitante(http));

        try
        {
            using var respuesta = await fabrica.CreateClient(nameof(ProxyAsistente))
                .SendAsync(peticion, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);

            http.Response.StatusCode = (int)respuesta.StatusCode;
            http.Response.ContentType = respuesta.Content.Headers.ContentType?.ToString() ?? "application/json";
            if (respuesta.Headers.RetryAfter?.Delta is { } espera)
            {
                http.Response.Headers.RetryAfter = ((int)espera.TotalSeconds).ToString(CultureInfo.InvariantCulture);
            }
            await respuesta.Content.CopyToAsync(http.Response.Body, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !ct.IsCancellationRequested))
        {
            ApiNoResponde(logs.CreateLogger(nameof(ProxyAsistente)), ex);
            await Problema(http, StatusCodes.Status503ServiceUnavailable,
                "El asistente no está disponible en este momento. Puedes escribir a la FEP desde el formulario de contacto.").ConfigureAwait(false);
        }
    }

    /// <summary>Error con la misma forma que los de FEP.Api (ProblemDetails + <c>urlContacto</c>), que es lo que lee fepi.js.</summary>
    private static Task Problema(HttpContext http, int estado, string titulo)
    {
        http.Response.StatusCode = estado;
        return http.Response.WriteAsJsonAsync(
            new { status = estado, title = titulo, urlContacto = UrlContacto },
            options: null, contentType: "application/problem+json", http.RequestAborted);
    }

    private static string IpVisitante(HttpContext http) => http.Connection.RemoteIpAddress?.ToString() ?? IPAddress.None.ToString();

    [LoggerMessage(Level = LogLevel.Warning, Message = "FEPi: FEP.Api no responde al chat del asistente")]
    private static partial void ApiNoResponde(ILogger logger, Exception ex);
}
