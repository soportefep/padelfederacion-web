using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace FEP.Web.BuscoPareja;

/// <summary>«Busco pareja» de un torneo (<c>BuscoParejaTorneoDto</c> de FEP.Api).</summary>
/// <param name="Abierto">Se admiten altas y contactos (torneo de menores con la inscripción abierta).</param>
public sealed record BuscoParejaTorneoWeb(
    int IdTorneo, string Torneo, bool Abierto, IReadOnlyList<JugadorBuscoParejaWeb> Jugadores,
    IReadOnlyList<string> Categorias, IReadOnlyList<string> Lados, IReadOnlyList<string> Provincias);

/// <summary>Jugador que busca pareja (<c>JugadorBuscoParejaDto</c>): sin email.</summary>
public sealed record JugadorBuscoParejaWeb(
    int Id, string? Genero, string? Categoria, int Licencia, string Jugador, string? Lado, string? Provincia, string? Observaciones,
    DateTime? Fecha);

/// <summary>Datos de un alta para modificarla (<c>AltaBuscoParejaDatosDto</c>), con su email: solo tras dar la clave.</summary>
public sealed record AltaBuscoParejaDatosWeb(
    int Id, int IdTorneo, int Licencia, string Jugador, string? Categoria, string? Lado, string? Provincia, string? Email, string? Observaciones);

/// <summary>Datos del formulario de alta o de cambio.</summary>
public sealed record DatosAltaWeb(string? Categoria, string? Lado, string? Provincia, string? Email, string? Observaciones);

/// <summary>Respuesta de una escritura: si ha ido bien y, si no, el mensaje para quien rellena el formulario.</summary>
/// <param name="Estado">Código HTTP de la API.</param>
/// <param name="Campo">Campo con el error, si la API lo dice (400).</param>
public sealed record RespuestaBuscoParejaWeb(bool Ok, int Estado, string? Mensaje, string? Campo = null);

/// <summary>
/// Llamadas de «Busco pareja» a FEP.Api (<c>/api/v1/competicion/torneos/{id}/busco-pareja</c>), desde el servidor de la
/// web: el navegador nunca habla con la API. Manda la IP del visitante en <c>X-Forwarded-For</c>, como el proxy del
/// asistente. Las escrituras no lanzan por errores de la API (devuelven su mensaje); sí si no responde.
/// </summary>
public sealed class ClienteBuscoPareja(HttpClient http)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static string Ruta(int idTorneo, string resto = "") =>
        string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/torneos/{idTorneo}/busco-pareja{resto}");

    /// <summary>Lista y opciones; <c>null</c> si el torneo no existe (404). Lanza si la API falla.</summary>
    public async Task<BuscoParejaTorneoWeb?> ListaAsync(int idTorneo, CancellationToken ct)
    {
        using var respuesta = await http.GetAsync(new Uri(Ruta(idTorneo), UriKind.Relative), ct).ConfigureAwait(false);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<BuscoParejaTorneoWeb>(Json, ct).ConfigureAwait(false)
            ?? throw new HttpRequestException("La API devolvió una respuesta vacía en «Busco pareja».");
    }

    /// <summary>Alta en la lista.</summary>
    public Task<RespuestaBuscoParejaWeb> AltaAsync(int idTorneo, int licencia, string? clave, DatosAltaWeb datos, string ip, CancellationToken ct) =>
        EnviarAsync(HttpMethod.Post, Ruta(idTorneo), new
        {
            licencia, clave, datos.Categoria, datos.Lado, datos.Provincia, datos.Email, datos.Observaciones,
        }, ip, ct);

    /// <summary>Datos de un alta (con su email) si la clave es la de su licencia.</summary>
    public async Task<(AltaBuscoParejaDatosWeb? Datos, RespuestaBuscoParejaWeb Respuesta)> AccesoAsync(
        int idTorneo, int id, string? clave, string ip, CancellationToken ct)
    {
        using var peticion = Peticion(HttpMethod.Post, Ruta(idTorneo, $"/{id.ToString(CultureInfo.InvariantCulture)}/acceso"), new { clave }, ip);
        using var respuesta = await http.SendAsync(peticion, ct).ConfigureAwait(false);
        if (respuesta.IsSuccessStatusCode)
        {
            var datos = await respuesta.Content.ReadFromJsonAsync<AltaBuscoParejaDatosWeb>(Json, ct).ConfigureAwait(false);
            return (datos, new RespuestaBuscoParejaWeb(datos is not null, (int)respuesta.StatusCode, null));
        }
        return (null, await FalloAsync(respuesta, ct).ConfigureAwait(false));
    }

    /// <summary>Cambia los datos de un alta.</summary>
    public Task<RespuestaBuscoParejaWeb> ModificarAsync(int idTorneo, int id, string? clave, DatosAltaWeb datos, string ip, CancellationToken ct) =>
        EnviarAsync(HttpMethod.Put, Ruta(idTorneo, $"/{id.ToString(CultureInfo.InvariantCulture)}"), new
        {
            clave, datos.Categoria, datos.Lado, datos.Provincia, datos.Email, datos.Observaciones,
        }, ip, ct);

    /// <summary>Saca un alta de la lista.</summary>
    public Task<RespuestaBuscoParejaWeb> BajaAsync(int idTorneo, int id, string? clave, string ip, CancellationToken ct) =>
        EnviarAsync(HttpMethod.Post, Ruta(idTorneo, $"/{id.ToString(CultureInfo.InvariantCulture)}/baja"), new { clave }, ip, ct);

    /// <summary>Manda el contacto por correo al jugador del alta.</summary>
    public Task<RespuestaBuscoParejaWeb> ContactarAsync(
        int idTorneo, int id, int licencia, string? clave, string? email, string? mensaje, string ip, CancellationToken ct) =>
        EnviarAsync(HttpMethod.Post, Ruta(idTorneo, $"/{id.ToString(CultureInfo.InvariantCulture)}/contacto"), new { licencia, clave, email, mensaje }, ip, ct);

    private async Task<RespuestaBuscoParejaWeb> EnviarAsync(HttpMethod metodo, string ruta, object cuerpo, string ip, CancellationToken ct)
    {
        using var peticion = Peticion(metodo, ruta, cuerpo, ip);
        using var respuesta = await http.SendAsync(peticion, ct).ConfigureAwait(false);
        return respuesta.IsSuccessStatusCode
            ? new RespuestaBuscoParejaWeb(true, (int)respuesta.StatusCode, null)
            : await FalloAsync(respuesta, ct).ConfigureAwait(false);
    }

    private static HttpRequestMessage Peticion(HttpMethod metodo, string ruta, object cuerpo, string ip)
    {
        var peticion = new HttpRequestMessage(metodo, new Uri(ruta, UriKind.Relative)) { Content = JsonContent.Create(cuerpo, options: Json) };
        peticion.Headers.Accept.ParseAdd("application/json");
        peticion.Headers.TryAddWithoutValidation("X-Forwarded-For", ip);
        return peticion;
    }

    /// <summary>Mensaje de un error de la API: el del campo (400) o el <c>detail</c> de ProblemDetails. Lanza con 5xx que no sean 503.</summary>
    private static async Task<RespuestaBuscoParejaWeb> FalloAsync(HttpResponseMessage respuesta, CancellationToken ct)
    {
        var estado = (int)respuesta.StatusCode;
        if (estado >= 500 && respuesta.StatusCode != HttpStatusCode.ServiceUnavailable)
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
            // Sin cuerpo o con otro formato: mensaje genérico.
        }

        mensaje ??= respuesta.StatusCode switch
        {
            HttpStatusCode.TooManyRequests => "Se están enviando muchas peticiones. Espera un minuto y vuelve a intentarlo.",
            HttpStatusCode.ServiceUnavailable => "Ahora mismo no se puede enviar. Vuelve a intentarlo más tarde.",
            HttpStatusCode.NotFound => "Ese jugador ya no está en «Busco pareja» de este torneo.",
            _ => "Revisa los datos del formulario.",
        };
        return new RespuestaBuscoParejaWeb(false, estado, mensaje, campo);
    }
}
