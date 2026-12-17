using System.Net;
using System.Text.Json;
using System.Threading.RateLimiting;
using FEP.Web.Api;
using FEP.Web.Formularios;
using Microsoft.Extensions.Options;

namespace FEP.Web.Licencias;

/// <summary>La ficha de «Consultar tu licencia» (<c>FichaLicenciaDto</c> de FEP.Api). Lleva datos personales: no se guarda.</summary>
public sealed record FichaLicenciaWeb(
    string Nombre, int Anio, string? FotoUrl, DatosFichaWeb Datos, IReadOnlyList<LicenciaFichaWeb> Licencias, bool RecibeComunicaciones,
    ClubNacionalWeb? ClubNacional, CarneLicenciaWeb Carne, IReadOnlyList<SancionFichaWeb> Sanciones,
    IReadOnlyList<InscripcionFichaWeb> Inscripciones, IReadOnlyList<TorneoJugadoWeb> Historico)
{
    /// <summary>Su licencia de jugador, si la tiene.</summary>
    public LicenciaFichaWeb? Jugador => Licencias.FirstOrDefault(l => l.Tipo == "J");
}

/// <summary>Datos personales (<c>DatosFichaDto</c>); la cuenta, solo con las cuatro últimas cifras.</summary>
public sealed record DatosFichaWeb(
    string? Dni, string? Nombre, string? Apellido1, string? Apellido2, string? Genero, DateOnly? FechaNacimiento, string? Domicilio,
    string? CodigoPostal, string? Localidad, string? Provincia, string? Comunidad, string? Telefono, string? Movil, string? Email,
    string? FormaPago, string? Cuenta);

/// <summary>Una licencia (<c>LicenciaFichaDto</c>): J jugador, T técnico, A juez-árbitro o S silla.</summary>
public sealed record LicenciaFichaWeb(
    string Tipo, int Numero, int? UltimoAnio, bool Tramitada, string? Federacion, string? Categoria, string? ClubAutonomico,
    string? TipoTecnico, bool? Prelicencia);

/// <summary>Club de competición nacional (<c>ClubNacionalDto</c>).</summary>
public sealed record ClubNacionalWeb(string? Nombre, bool SePuedeCambiar, string? Motivo, IReadOnlyList<ClubElegibleWeb> Clubes);

/// <summary>Club que se puede elegir (<c>ClubAltaDto</c>).</summary>
public sealed record ClubElegibleWeb(string IdClub, string Nombre, string? Localidad);

/// <summary>Datos del carné (<c>CarneLicenciaDto</c>).</summary>
public sealed record CarneLicenciaWeb(bool Disponible, string? Motivo, int? Licencia, DateOnly? ValidoHasta, string? Expide);

/// <summary>Sanción (<c>SancionFichaDto</c>).</summary>
public sealed record SancionFichaWeb(DateOnly? Fecha, string? Torneo, string? Sancion, bool InhabilitaNacional, bool InhabilitaProvincial);

/// <summary>Torneo en el que está inscrito (<c>InscripcionFichaDto</c>): <c>abierta</c>, <c>cerrada</c> o <c>en-juego</c>.</summary>
public sealed record InscripcionFichaWeb(
    int IdTorneo, string Torneo, string? Categoria, DateOnly? FechaInicio, DateOnly? FechaFin, DateTime? FinInscripcion, string Estado);

/// <summary>Torneo jugado (<c>TorneoJugadoDto</c>).</summary>
public sealed record TorneoJugadoWeb(int IdTorneo, string Torneo, DateOnly? FechaFin, string? Categoria, string? Nivel, string? Ronda);

/// <summary>Lo que se cambia (<c>CambiarFichaLicenciaDto</c>); lo que va a <c>null</c> no se toca.</summary>
public sealed record CambioFichaWeb(int Licencia, string Clave, string? ClaveNueva = null, bool? RecibeComunicaciones = null, string? IdClubNacional = null);

/// <summary>«Consultar tu licencia» en FEP.Api, con la licencia y la clave en cada petición.</summary>
public sealed class ClienteConsultaLicencia(HttpClient http)
{
    private const string Ruta = "api/v1/licencias/consulta";
    private const string Generico = "Ahora mismo no se puede consultar la licencia.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>La ficha, o el mensaje de por qué no. Lanza si la API no responde.</summary>
    public Task<(FichaLicenciaWeb? Ficha, string? Error)> ConsultarAsync(int licencia, string clave, string ip, CancellationToken ct) =>
        PedirAsync(Ruta, JsonContent.Create(new { licencia, clave }, options: Json), ip, ct);

    /// <summary>Guarda los cambios y devuelve la ficha como queda, o el mensaje de por qué no. Lanza si la API no responde.</summary>
    public Task<(FichaLicenciaWeb? Ficha, string? Error)> CambiarAsync(CambioFichaWeb cambio, string ip, CancellationToken ct) =>
        PedirAsync(Ruta + "/cambios", JsonContent.Create(cambio, options: Json), ip, ct);

    private async Task<(FichaLicenciaWeb? Ficha, string? Error)> PedirAsync(string ruta, HttpContent cuerpo, string ip, CancellationToken ct)
    {
        using var peticion = new HttpRequestMessage(HttpMethod.Post, new Uri(ruta, UriKind.Relative)) { Content = cuerpo };
        peticion.Headers.Accept.ParseAdd("application/json");
        peticion.Headers.TryAddWithoutValidation("X-Forwarded-For", ip);
        using var respuesta = await http.SendAsync(peticion, ct).ConfigureAwait(false);
        if (respuesta.IsSuccessStatusCode)
        {
            return (await respuesta.Content.ReadFromJsonAsync<FichaLicenciaWeb>(Json, ct).ConfigureAwait(false)
                ?? throw new HttpRequestException("La API devolvió una respuesta vacía."), null);
        }

        if ((int)respuesta.StatusCode >= 500)
        {
            respuesta.EnsureSuccessStatusCode();
        }

        string? mensaje = null;
        try
        {
            var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>(Json, ct).ConfigureAwait(false);
            if (problema.ValueKind == JsonValueKind.Object && problema.TryGetProperty("detail", out var d) && d.ValueKind == JsonValueKind.String)
            {
                mensaje = d.GetString();
            }
        }
        catch (JsonException)
        {
            // Sin cuerpo o con otro formato: mensaje genérico.
        }

        return (null, mensaje ?? (respuesta.StatusCode == HttpStatusCode.TooManyRequests
            ? "Demasiados intentos seguidos. Espera unos minutos y vuelve a intentarlo."
            : Generico));
    }
}

/// <summary>
/// Foto de la ficha para el carné: la baja el servidor de la carpeta de fotos de la web actual (ninguna otra dirección).
/// </summary>
public sealed class FotosCarne(HttpClient http, ILogger<FotosCarne> log)
{
    private const string Carpeta = "https://www.padelfederacion.es/gESTION/Fotos/";
    internal const int Maximo = 4 * 1024 * 1024;

    /// <summary>La foto en JPEG, o <c>null</c> si no tiene o no se puede usar: el carné sale sin ella.</summary>
    public async Task<byte[]?> BajarAsync(string? url, CancellationToken ct)
    {
        if (url is null || !url.StartsWith(Carpeta, StringComparison.Ordinal))
        {
            return null;
        }

        try
        {
            var foto = await http.GetByteArrayAsync(new Uri(url), ct).ConfigureAwait(false);
            if (foto is not [0xFF, 0xD8, 0xFF, ..])
            {
                return null;
            }

            _ = Certificados.PdfCertificado.Jpeg(foto);   // lanza si no es un JPEG que entienda el PDF
            return foto;
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidDataException || (ex is TaskCanceledException && !ct.IsCancellationRequested))
        {
            log.LogWarning("No se ha podido usar la foto de un carné ({Error}).", ex.GetType().Name);
            return null;
        }
    }
}

/// <summary>
/// Límite de consultas y cambios por visitante: 10 por minuto y 60 por hora. FEP.Api limita además las claves equivocadas
/// por licencia.
/// </summary>
public sealed class LimiteConsultaLicencia : IDisposable
{
    internal const int PorMinuto = 10;
    internal const int PorHora = 60;

    private readonly PartitionedRateLimiter<string> limitador = PartitionedRateLimiter.Create<string, string>(ip =>
        RateLimitPartition.Get(ip, _ => RateLimiter.CreateChained(
            new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions { PermitLimit = PorMinuto, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }),
            new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions { PermitLimit = PorHora, Window = TimeSpan.FromHours(1), QueueLimit = 0 }))));

    /// <summary>Si este visitante puede hacer otra petición ahora (y la cuenta).</summary>
    public bool Permitir(HttpContext http)
    {
        using var permiso = limitador.AttemptAcquire(BuscoPareja.LimiteBuscoPareja.Ip(http));
        return permiso.IsAcquired;
    }

    public void Dispose() => limitador.Dispose();
}

/// <summary>Registro y textos de «Consultar tu licencia».</summary>
public static class ConsultaLicenciaExtensions
{
    /// <summary>Pasos del panel que acompaña al acceso.</summary>
    public static PanelFormulario Panel { get; } = new(
    [
        new("Entra", "Con tu número de licencia y tu clave personal."),
        new("Mira tu licencia", "Tus datos, tus torneos y tu carné."),
        new("Cambia lo que necesites", "Tu clave, las comunicaciones y tu club nacional."),
    ], Licencia: true);

    public static IServiceCollection AddConsultaLicencia(this IServiceCollection services)
    {
        services.AddHttpClient<ClienteConsultaLicencia>((sp, http) =>
        {
            var o = sp.GetRequiredService<IOptions<OpcionesFepApi>>().Value;
            http.BaseAddress = o.Base;
            http.Timeout = TimeSpan.FromSeconds(Math.Max(o.TiempoMaximoSegundos, 15));
        });
        services.AddHttpClient<FotosCarne>(http =>
        {
            http.Timeout = TimeSpan.FromSeconds(5);
            http.MaxResponseContentBufferSize = FotosCarne.Maximo;
        }).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
        services.AddSingleton<LimiteConsultaLicencia>();
        return services;
    }
}
