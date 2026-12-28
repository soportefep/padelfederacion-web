using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FEP.Web.Api;
using Microsoft.Extensions.Options;

namespace FEP.Web.Certificados;

/// <summary>
/// Capitán/a, coach o juez-árbitro cuyas autorizaciones se firman (<c>AutorizacionesResponsableDto</c> de FEP.Api).
/// <c>Estado</c>: <c>abierta</c>, <c>inscripcion-abierta</c> o <c>plazo-cerrado</c>.
/// </summary>
public sealed record ResponsableWeb(
    string Rol, int Id, int? Hueco, int IdTorneo, string Torneo, string? Equipo, string Nombre, DateOnly? FechaInicio, string Estado, bool Firmado);

/// <summary>Firma de un capitán/a (con el código del equipo), coach o juez-árbitro (con la clave de su licencia).</summary>
public sealed record FirmaResponsableWeb(string? Clave, bool AceptaLopd, bool? AceptaImagenes);

/// <summary>Datos del certificado de un capitán/a, coach o juez-árbitro (<c>CertificadoResponsableDto</c>). Lleva el DNI.</summary>
public sealed record CertificadoResponsableWeb(
    string Rol, string Nombre, string? Dni, int? Licencia, int IdTorneo, string Torneo, int? Temporada, string? Lugar,
    DateOnly? FechaInicio, DateOnly? FechaFin, string? Equipo);

/// <summary>De quién es la firma o el certificado: el rol y su número en la API.</summary>
/// <param name="Rol"><c>capitan</c>, <c>coach</c> o <c>arbitro</c>.</param>
/// <param name="Id">El equipo (capitán/a y coach) o la asignación del juez-árbitro.</param>
/// <param name="Hueco">Coach de un equipo: 1 a 5. Coach de parejas: 1, o 2 si es el segundo (torneos de menores).</param>
public sealed record QuienResponsable(string Rol, int Id, int Hueco = 0)
{
    /// <summary>
    /// De los parámetros de la página (<c>?rol=…&amp;equipo=…&amp;hueco=…</c>, <c>?rol=arbitro&amp;juez=…</c> o, el coach de
    /// un torneo de parejas, <c>?rol=coach-pareja&amp;insc=…</c>, con <c>&amp;hueco=2</c> si es el segundo); <c>null</c> si no valen.
    /// </summary>
    public static QuienResponsable? De(string? rol, int? equipo, int? hueco, int? juez, int? insc = null) => rol?.Trim().ToLowerInvariant() switch
    {
        "coach-pareja" when insc is > 0 && hueco is null or 1 or 2 => new("coach-pareja", insc.Value, hueco ?? 1),
        "capitan" when equipo is > 0 => new("capitan", equipo.Value),
        "coach" when equipo is > 0 && hueco is >= 1 and <= 5 => new("coach", equipo.Value, hueco.Value),
        "arbitro" when juez is > 0 => new("arbitro", juez.Value),
        _ => null,
    };

    /// <summary>Su ruta en la API, sin la parte final (<c>/firma</c> o <c>/certificado</c>).</summary>
    public string Ruta => Rol switch
    {
        "capitan" => string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/responsables/capitan/{Id}"),
        "coach" => string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/responsables/coach/{Id}/{Hueco}"),
        "coach-pareja" when Hueco == 2 => string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/responsables/coach-pareja/{Id}/2"),
        "coach-pareja" => string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/responsables/coach-pareja/{Id}"),
        _ => string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/responsables/arbitros/{Id}"),
    };

    /// <summary>Los parámetros de la dirección de la web (<c>rol=…&amp;…</c>).</summary>
    public string Consulta => Rol switch
    {
        "capitan" => string.Create(CultureInfo.InvariantCulture, $"rol=capitan&equipo={Id}"),
        "coach" => string.Create(CultureInfo.InvariantCulture, $"rol=coach&equipo={Id}&hueco={Hueco}"),
        "coach-pareja" when Hueco == 2 => string.Create(CultureInfo.InvariantCulture, $"rol=coach-pareja&insc={Id}&hueco=2"),
        "coach-pareja" => string.Create(CultureInfo.InvariantCulture, $"rol=coach-pareja&insc={Id}"),
        _ => string.Create(CultureInfo.InvariantCulture, $"rol=arbitro&juez={Id}"),
    };

    public bool EsCapitan => Rol == "capitan";

    /// <summary>Coach de un equipo o de parejas: firma con la clave de su licencia de técnico.</summary>
    public bool EsCoach => Rol is "coach" or "coach-pareja";

    /// <summary>El coach de parejas solo firma: no tiene certificado (tampoco en la web actual).</summary>
    public bool TieneCertificado => Rol != "coach-pareja";

    /// <summary>Cómo se llama en las páginas.</summary>
    public string Nombre => Rol switch { "capitan" => "capitán/a", "coach" or "coach-pareja" => "coach", _ => "juez-árbitro" };

    /// <summary>Tipo de licencia en «Solicita tu clave» (técnico o juez-árbitro).</summary>
    public string TipoLicencia => EsCoach ? "T" : "A";
}

/// <summary>
/// Firma de las autorizaciones y certificados del capitán/a, los coach y los jueces-árbitros desde FEP.Api
/// (<c>/api/v1/competicion/responsables/…</c>), desde el servidor de la web: el navegador nunca habla con la API. Manda
/// la IP del visitante en <c>X-Forwarded-For</c>.
/// </summary>
public sealed class ClienteResponsables(HttpClient http)
{
    private static readonly JsonSerializerOptions Json = JsonApi.Opciones;

    /// <summary>El responsable; <c>null</c> si no existe. Lanza si la API no responde o falla.</summary>
    public async Task<ResponsableWeb?> ConsultarAsync(QuienResponsable quien, CancellationToken ct)
    {
        using var respuesta = await http.GetAsync(new Uri(quien.Ruta, UriKind.Relative), ct).ConfigureAwait(false);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<ResponsableWeb>(Json, ct).ConfigureAwait(false)
            ?? throw new HttpRequestException("La API devolvió una respuesta vacía.");
    }

    /// <summary>Firma las autorizaciones, o por qué no. Lanza si la API no responde o falla (5xx salvo 503).</summary>
    public Task<(ResponsableWeb? Datos, FalloCertificado? Fallo)> FirmarAsync(QuienResponsable quien, FirmaResponsableWeb firma, string ip, CancellationToken ct) =>
        PedirAsync<ResponsableWeb>(quien.Ruta + "/firma", JsonContent.Create(firma, options: Json), ip, ct, "No se han podido firmar las autorizaciones.");

    /// <summary>Los datos del certificado, o por qué no. Lanza si la API no responde o falla (5xx salvo 503).</summary>
    public Task<(CertificadoResponsableWeb? Datos, FalloCertificado? Fallo)> CertificadoAsync(QuienResponsable quien, string? clave, string ip, CancellationToken ct) =>
        PedirAsync<CertificadoResponsableWeb>(quien.Ruta + "/certificado", JsonContent.Create(new { clave }, options: Json), ip, ct,
            "Ahora mismo no se puede descargar el certificado.");

    private async Task<(T? Datos, FalloCertificado? Fallo)> PedirAsync<T>(string ruta, HttpContent cuerpo, string ip, CancellationToken ct, string generico)
    {
        using var peticion = new HttpRequestMessage(HttpMethod.Post, new Uri(ruta, UriKind.Relative)) { Content = cuerpo };
        peticion.Headers.Accept.ParseAdd("application/json");
        peticion.Headers.TryAddWithoutValidation("X-Forwarded-For", ip);
        using var respuesta = await http.SendAsync(peticion, ct).ConfigureAwait(false);
        if (respuesta.IsSuccessStatusCode)
        {
            var datos = await respuesta.Content.ReadFromJsonAsync<T>(Json, ct).ConfigureAwait(false);
            return datos is null ? throw new HttpRequestException("La API devolvió una respuesta vacía.") : (datos, null);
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
            HttpStatusCode.Forbidden => "La clave no es la buena.",
            HttpStatusCode.NotFound => "No lo encontramos: entra desde el enlace de la ficha del torneo.",
            HttpStatusCode.TooManyRequests => "Demasiados intentos seguidos. Espera unos minutos y vuelve a intentarlo.",
            HttpStatusCode.ServiceUnavailable => $"{generico} Vuelve a intentarlo más tarde.",
            _ => generico,
        };
        return (default, new FalloCertificado((int)respuesta.StatusCode, mensaje, motivo));
    }
}

/// <summary>Registro del cliente de las firmas y certificados de los responsables de los equipos.</summary>
public static class ResponsablesExtensions
{
    public static IServiceCollection AddResponsables(this IServiceCollection services)
    {
        services.AddHttpClient<ClienteResponsables>((sp, http) =>
        {
            var o = sp.GetRequiredService<IOptions<OpcionesFepApi>>().Value;
            http.BaseAddress = o.Base;
            http.Timeout = TimeSpan.FromSeconds(EsperaApi.MaximoSegundos);
        }).AddHttpMessageHandler(sp => new EsperaApi(
            TimeSpan.FromSeconds(Math.Max(sp.GetRequiredService<IOptions<OpcionesFepApi>>().Value.TiempoMaximoSegundos, 10))));
        return services;
    }
}
