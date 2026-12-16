using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.RateLimiting;
using FEP.Web.Api;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace FEP.Web.MiPortal;

/// <summary>Sesión abierta en FEP.Api (<c>SesionDto</c>). El token se guarda cifrado en la cookie de la web, nunca en el navegador en claro.</summary>
public sealed record SesionWeb(string Token, DateTimeOffset Caduca, string Nombre, int Licencia, string Tipo);

/// <summary>Ficha y licencias (<c>PerfilDto</c> de FEP.Api).</summary>
public sealed record PerfilWeb(
    string Nombre, string? Apellido1, string? Apellido2, string? Dni, DateOnly? FechaNacimiento, string? Genero, string? FotoUrl,
    ContactoWeb Contacto, bool ContactoEditable, string? FederacionGestora, IReadOnlyList<LicenciaWeb> Licencias, IReadOnlyList<SancionWeb> Sanciones)
{
    public string NombreCompleto => string.Join(' ', new[] { Nombre, Apellido1, Apellido2 }.Where(s => !string.IsNullOrWhiteSpace(s)));
}

public sealed record ContactoWeb(
    string? Domicilio, string? Localidad, string? CodigoPostal, int? IdProvincia, string? Provincia, string? Comunidad,
    string? Telefono, string? Movil, string? Email, bool RecibirComunicaciones);

public sealed record LicenciaWeb(
    string Tipo, string TipoNombre, int Numero, int? Temporada, bool Tramitada, bool Vigente, string? Federacion, string? Categoria,
    string? ClubLicencia, string? ClubNacional, string? IdClubNacional, bool PuedeCambiarClubNacional, bool Prelicencia, bool Carnet);

public sealed record SancionWeb(DateTime? Fecha, string? Torneo, string? Sancion, bool InhabilitaNacional, bool InhabilitaProvincial);

/// <summary>Competición (<c>CompeticionPortalDto</c> de FEP.Api).</summary>
public sealed record CompeticionWeb(
    IReadOnlyList<InscripcionWeb> Inscripciones, IReadOnlyList<TorneoWeb> EnJuego, IReadOnlyList<TorneoWeb> Abiertos, IReadOnlyList<HistorialWeb> Historial);

public sealed record InscripcionWeb(
    int IdPrueba, string? Torneo, string? Club, DateTime? FechaInicio, DateTime? FechaFin, DateTime? FinInscripcion, string? Categoria,
    string? Genero, string? Pareja, string? Codigo);

public sealed record TorneoWeb(int IdPrueba, string? Torneo, string? Club, string? Provincia, DateTime? FechaInicio, DateTime? FechaFin, DateTime? FinInscripcion);

public sealed record HistorialWeb(string? Torneo, DateTime? FechaFin, bool Nacional, string? Categoria, string? Cuadro, string? Resultado);

/// <summary>Provincia (<c>ProvinciaDto</c>).</summary>
public sealed record ProvinciaWeb(int Id, string Nombre, int? IdComunidad);

/// <summary>Club encontrado (<c>ClubResumenDto</c>, solo lo que se enseña).</summary>
public sealed record ClubWeb(string IdClub, string Nombre, string? Provincia, string? Localidad);

/// <summary>Por qué la API no ha hecho algo: el campo (si lo dice) y su mensaje.</summary>
public sealed record FalloPortal(int Estado, string Mensaje, string? Campo = null);

/// <summary>El token ya no vale (caducado o firmado con otra clave): hay que volver a entrar.</summary>
public sealed class SesionCaducadaException() : Exception("La sesión de Mi Portal ha caducado.");

/// <summary>
/// Mi Portal desde el servidor de la web: inicio de sesión (<c>POST /api/v1/sesion</c>) y <c>/api/v1/me</c> con el token
/// de la persona. El navegador nunca habla con la API ni ve el token.
/// </summary>
public sealed class ClienteMiPortal(HttpClient http, IMemoryCache cache)
{
    /// <summary>Nombre del token en las propiedades de la cookie.</summary>
    public const string NombreToken = "fep_api";

    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Abre la sesión; la sesión o por qué no. Lanza si la API no responde o falla.</summary>
    public async Task<(SesionWeb? Sesion, FalloPortal? Fallo)> IniciarAsync(int licencia, string clave, string ip, CancellationToken ct)
    {
        using var peticion = new HttpRequestMessage(HttpMethod.Post, new Uri("api/v1/sesion", UriKind.Relative))
        {
            Content = JsonContent.Create(new { licencia, clave }, options: Json),
        };
        peticion.Headers.TryAddWithoutValidation("X-Forwarded-For", ip);
        using var r = await http.SendAsync(peticion, ct).ConfigureAwait(false);
        if (r.IsSuccessStatusCode)
        {
            return (await r.Content.ReadFromJsonAsync<SesionWeb>(Json, ct).ConfigureAwait(false), null);
        }
        return (null, await FalloAsync(r, "Ahora mismo no se puede entrar en Mi Portal.", ct).ConfigureAwait(false));
    }

    public Task<PerfilWeb?> PerfilAsync(string token, CancellationToken ct) => LeerAsync<PerfilWeb>("api/v1/me/perfil", token, ct);

    public Task<CompeticionWeb?> CompeticionAsync(string token, CancellationToken ct) => LeerAsync<CompeticionWeb>("api/v1/me/competicion", token, ct);

    /// <summary>El carné en PDF y su nombre; <c>null</c> si no tiene esa licencia vigente.</summary>
    public async Task<(byte[] Pdf, string Nombre)?> CarnetAsync(string token, string tipo, CancellationToken ct)
    {
        using var peticion = Peticion(HttpMethod.Get, "api/v1/me/carnet/" + Uri.EscapeDataString(tipo), token);
        using var r = await http.SendAsync(peticion, ct).ConfigureAwait(false);
        Comprobar401(r);
        if (r.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
        r.EnsureSuccessStatusCode();
        var nombre = r.Content.Headers.ContentDisposition?.FileNameStar ?? r.Content.Headers.ContentDisposition?.FileName?.Trim('"') ?? "carnet-fep.pdf";
        return (await r.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false), nombre);
    }

    /// <summary>Un cambio (<c>PUT /api/v1/me/…</c>); <c>null</c> si se ha hecho, o por qué no.</summary>
    public async Task<FalloPortal?> CambiarAsync(string ruta, object cuerpo, string token, CancellationToken ct)
    {
        using var peticion = Peticion(HttpMethod.Put, "api/v1/me/" + ruta, token);
        peticion.Content = JsonContent.Create(cuerpo, cuerpo.GetType(), options: Json);
        using var r = await http.SendAsync(peticion, ct).ConfigureAwait(false);
        Comprobar401(r);
        return r.IsSuccessStatusCode ? null : await FalloAsync(r, "No se ha podido guardar el cambio. Prueba en unos minutos.", ct).ConfigureAwait(false);
    }

    /// <summary>Provincias (públicas; se guardan una hora).</summary>
    public async Task<IReadOnlyList<ProvinciaWeb>> ProvinciasAsync(CancellationToken ct) =>
        await cache.GetOrCreateAsync("mp-provincias", async e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1);
            var lista = await http.GetFromJsonAsync<List<ProvinciaWeb>>(new Uri("api/v1/territorios/provincias", UriKind.Relative), Json, ct).ConfigureAwait(false) ?? [];
            return (IReadOnlyList<ProvinciaWeb>)[.. lista.OrderBy(p => p.Nombre, StringComparer.Create(CultureInfo.GetCultureInfo("es-ES"), true))];
        }).ConfigureAwait(false) ?? [];

    /// <summary>Clubes cuyo nombre contiene el texto (como mucho 30).</summary>
    public async Task<IReadOnlyList<ClubWeb>> BuscarClubesAsync(string texto, CancellationToken ct)
    {
        var ruta = "api/v1/clubes?limite=30&texto=" + Uri.EscapeDataString(texto);
        var pagina = await http.GetFromJsonAsync<PaginaDto<ClubWeb>>(new Uri(ruta, UriKind.Relative), Json, ct).ConfigureAwait(false);
        return pagina?.Items ?? [];
    }

    private async Task<T?> LeerAsync<T>(string ruta, string token, CancellationToken ct) where T : class
    {
        using var peticion = Peticion(HttpMethod.Get, ruta, token);
        using var r = await http.SendAsync(peticion, ct).ConfigureAwait(false);
        Comprobar401(r);
        if (r.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
        r.EnsureSuccessStatusCode();
        return await r.Content.ReadFromJsonAsync<T>(Json, ct).ConfigureAwait(false);
    }

    internal static HttpRequestMessage Peticion(HttpMethod metodo, string ruta, string token)
    {
        var p = new HttpRequestMessage(metodo, new Uri(ruta, UriKind.Relative));
        p.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        p.Headers.Accept.ParseAdd("application/json");
        return p;
    }

    internal static void Comprobar401(HttpResponseMessage r)
    {
        if (r.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new SesionCaducadaException();
        }
    }

    internal static async Task<FalloPortal> FalloAsync(HttpResponseMessage r, string generico, CancellationToken ct)
    {
        if ((int)r.StatusCode >= 500 && r.StatusCode != HttpStatusCode.ServiceUnavailable)
        {
            r.EnsureSuccessStatusCode();
        }

        string? mensaje = null, campo = null;
        try
        {
            var p = await r.Content.ReadFromJsonAsync<JsonElement>(Json, ct).ConfigureAwait(false);
            if (p.ValueKind == JsonValueKind.Object)
            {
                if (p.TryGetProperty("errors", out var errores) && errores.ValueKind == JsonValueKind.Object)
                {
                    foreach (var e in errores.EnumerateObject())
                    {
                        campo = e.Name;
                        mensaje = e.Value.ValueKind == JsonValueKind.Array && e.Value.GetArrayLength() > 0 ? e.Value[0].GetString() : null;
                        break;
                    }
                }
                mensaje ??= p.TryGetProperty("detail", out var d) ? d.GetString() : null;
                campo ??= p.TryGetProperty("campo", out var c) ? c.GetString() : null;
            }
        }
        catch (JsonException)
        {
        }
        return new FalloPortal((int)r.StatusCode, string.IsNullOrWhiteSpace(mensaje) ? generico : mensaje, campo);
    }
}

/// <summary>Intentos de entrar por visitante: 10 por minuto y 40 por hora (la API además bloquea la licencia tras 5 fallos).</summary>
public sealed class LimiteMiPortal : IDisposable
{
    private readonly PartitionedRateLimiter<string> limitador = PartitionedRateLimiter.Create<string, string>(ip =>
        RateLimitPartition.Get(ip, _ => RateLimiter.CreateChained(
            new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }),
            new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions { PermitLimit = 40, Window = TimeSpan.FromHours(1), QueueLimit = 0 }))));

    public bool Permitir(HttpContext http)
    {
        using var permiso = limitador.AttemptAcquire(BuscoPareja.LimiteBuscoPareja.Ip(http));
        return permiso.IsAcquired;
    }

    public void Dispose() => limitador.Dispose();
}

/// <summary>Registro de Mi Portal: cliente de la API y cookie de sesión.</summary>
public static class MiPortalExtensions
{
    /// <summary>Nombre de la cookie de sesión.</summary>
    public const string Cookie = "fep_mi_portal";

    public static IServiceCollection AddMiPortal(this IServiceCollection services, IHostEnvironment entorno)
    {
        services.AddHttpClient<ClienteMiPortal>((sp, http) =>
        {
            var o = sp.GetRequiredService<IOptions<OpcionesFepApi>>().Value;
            http.BaseAddress = o.Base;
            http.Timeout = TimeSpan.FromSeconds(Math.Max(o.TiempoMaximoSegundos, 10));
        });
        services.AddSingleton<LimiteMiPortal>();

        // La cookie lleva el token de la API cifrado (Data Protection): HttpOnly, solo HTTPS fuera de desarrollo y
        // SameSite=Lax (los formularios llevan además el antifalsificación de Razor Pages). Dura lo que el token.
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(o =>
            {
                o.Cookie.Name = Cookie;
                o.Cookie.HttpOnly = true;
                o.Cookie.SameSite = SameSiteMode.Lax;
                o.Cookie.SecurePolicy = entorno.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
                o.Cookie.IsEssential = true;
                o.LoginPath = "/mi-portal";
                o.LogoutPath = "/mi-portal";
                o.AccessDeniedPath = "/mi-portal";
                o.ExpireTimeSpan = TimeSpan.FromMinutes(60);
                o.SlidingExpiration = false;
            });
        services.AddAuthorization();
        return services;
    }

    /// <summary>Guarda la sesión en la cookie (el token, en sus propiedades cifradas).</summary>
    public static Task EntrarAsync(HttpContext http, SesionWeb s)
    {
        var identidad = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.Name, s.Nombre),
                new Claim("licencia", s.Licencia.ToString(CultureInfo.InvariantCulture)),
                new Claim("tipo", s.Tipo),
            ], CookieAuthenticationDefaults.AuthenticationScheme);
        var propiedades = new AuthenticationProperties { IsPersistent = false, ExpiresUtc = s.Caduca, AllowRefresh = false };
        propiedades.StoreTokens([new AuthenticationToken { Name = ClienteMiPortal.NombreToken, Value = s.Token }]);
        return http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identidad), propiedades);
    }

    public static Task SalirAsync(HttpContext http) => http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

    /// <summary>El token de la sesión, o <c>null</c> sin sesión.</summary>
    public static Task<string?> TokenAsync(HttpContext http) => http.GetTokenAsync(CookieAuthenticationDefaults.AuthenticationScheme, ClienteMiPortal.NombreToken);
}
