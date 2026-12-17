using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using FEP.Web.Api;
using FEP.Web.MiPortal;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Options;

namespace FEP.Web.MiClub;

/// <summary>Sesión de Mi Club abierta en FEP.Api (<c>SesionClubDto</c>).</summary>
public sealed record SesionClubWeb(string Token, DateTimeOffset Caduca, string Nombre, string IdClub);

/// <summary>Ficha del club (<c>FichaClubDto</c>).</summary>
public sealed record FichaClubWeb(
    string IdClub, string Nombre, string? Provincia, string? Comunidad, bool Baja, bool? RenovadoEsteAnio, bool Asamblea, DatosClubWeb Datos,
    ResponsableClubWeb? Responsable = null, bool ResponsableDisponible = false);

/// <summary>Responsable del club para los torneos por equipos (<c>ResponsableClubDto</c>); también es su formulario.</summary>
public sealed class ResponsableClubWeb
{
    public string? Nombre { get; set; }
    public string? Apellidos { get; set; }
    public string? Dni { get; set; }
    public string? Telefono { get; set; }
    public string? Email { get; set; }

    /// <summary>Si tiene los cinco datos (los que pide la preinscripción).</summary>
    public bool Completo => new[] { Nombre, Apellidos, Dni, Telefono, Email }.All(x => !string.IsNullOrWhiteSpace(x));
}

/// <summary>Torneo por equipos de clubes con algún plazo abierto (<c>PruebaAbiertaClubDto</c>).</summary>
public sealed record PruebaAbiertaWeb(
    int IdPrueba, string Torneo, string? Sede, string? Provincia, DateTime? FechaInicio, DateTime? FechaFin, DateTime? FinPreinscripcion,
    DateTime? FinInscripcion, bool SePuedePreinscribir, bool SePuedenCrearEquipos, IReadOnlyList<PreinscripcionMiClubWeb> Preinscripciones);

/// <summary>Preinscripción del club (<c>PreinscripcionMiClubDto</c>): el código solo viene si está validada.</summary>
public sealed record PreinscripcionMiClubWeb(
    int IdAcceso, string Estado, string? Codigo, int EquiposMasculinos, int EquiposFemeninos, int EquiposMixtos, int EquiposCreados)
{
    public int EquiposPedidos => EquiposMasculinos + EquiposFemeninos + EquiposMixtos;
}

/// <summary>Datos que cambia el propio club (<c>DatosClubDto</c>); también es el formulario de «Datos del club».</summary>
public sealed class DatosClubWeb
{
    public string? Nombre { get; set; }
    public string? Direccion { get; set; }
    public string? Localidad { get; set; }
    public string? CodigoPostal { get; set; }
    public string? Telefono { get; set; }
    public string? Telefono2 { get; set; }
    public string? Fax { get; set; }
    public string? Email { get; set; }
    public string? Web { get; set; }
    public string? Contacto { get; set; }
    public string? Presidente { get; set; }
    public string? Cif { get; set; }
    public string? NumRegistro { get; set; }
    public int? PistasCubiertasCristal { get; set; }
    public int? PistasCubiertasMuro { get; set; }
    public int? PistasDescubiertasCristal { get; set; }
    public int? PistasDescubiertasMuro { get; set; }
    public int? PistasIndividuales { get; set; }
    public bool ReservaWeb { get; set; }
    public bool ReservaSms { get; set; }
    public bool ReservaTelefono { get; set; }
    public bool Clases { get; set; }
    public bool OrganizaPartidos { get; set; }
    public string? Latitud { get; set; }
    public string? Longitud { get; set; }
}

/// <summary>Torneo por equipos con equipos del club.</summary>
public sealed record TorneoClubWeb(
    int IdPrueba, string Torneo, string? Sede, string? Provincia, DateTime? FechaInicio, DateTime? FechaFin, DateTime? FinInscripcion,
    IReadOnlyList<EquipoClubWeb> Equipos);

/// <summary>Equipo del club, con su clave.</summary>
public sealed record EquipoClubWeb(
    int IdEquipo, string? Nombre, int? Numero, string? Categoria, string? Genero, string? Clave, bool? Aceptado, CapitanEquipoWeb? Capitan,
    string? Responsable, IReadOnlyList<PersonaEquipoWeb> Entrenadores, IReadOnlyList<JugadorEquipoWeb> Jugadores);

public sealed record CapitanEquipoWeb(string? Nombre, int? Licencia, string? Telefono, string? Email);

public sealed record PersonaEquipoWeb(int Licencia, string? Nombre);

public sealed record JugadorEquipoWeb(int? Licencia, string Nombre, string? Categoria, string? Genero);

/// <summary>
/// Mi Club desde el servidor de la web: inicio de sesión (<c>POST /api/v1/sesion-club</c>) y <c>/api/v1/me/club</c> con
/// el token del club. El navegador nunca habla con la API ni ve el token.
/// </summary>
public sealed class ClienteMiClub(HttpClient http)
{
    /// <summary>Abre la sesión; la sesión o por qué no. Lanza si la API no responde o falla.</summary>
    public async Task<(SesionClubWeb? Sesion, FalloPortal? Fallo)> IniciarAsync(string club, string clave, string ip, CancellationToken ct)
    {
        using var peticion = new HttpRequestMessage(HttpMethod.Post, new Uri("api/v1/sesion-club", UriKind.Relative))
        {
            Content = JsonContent.Create(new { club, clave }, options: ClienteMiPortal.Json),
        };
        peticion.Headers.TryAddWithoutValidation("X-Forwarded-For", ip);
        using var r = await http.SendAsync(peticion, ct).ConfigureAwait(false);
        if (r.IsSuccessStatusCode)
        {
            return (await r.Content.ReadFromJsonAsync<SesionClubWeb>(ClienteMiPortal.Json, ct).ConfigureAwait(false), null);
        }
        return (null, await ClienteMiPortal.FalloAsync(r, "Ahora mismo no se puede entrar en Mi Club.", ct).ConfigureAwait(false));
    }

    public Task<FichaClubWeb?> FichaAsync(string token, CancellationToken ct) => LeerAsync<FichaClubWeb>("api/v1/me/club", token, ct);

    public async Task<IReadOnlyList<TorneoClubWeb>> TorneosAsync(string token, CancellationToken ct) =>
        await LeerAsync<List<TorneoClubWeb>>("api/v1/me/club/torneos", token, ct).ConfigureAwait(false) ?? [];

    public async Task<IReadOnlyList<PruebaAbiertaWeb>> PruebasAsync(string token, CancellationToken ct) =>
        await LeerAsync<List<PruebaAbiertaWeb>>("api/v1/me/club/pruebas", token, ct).ConfigureAwait(false) ?? [];

    /// <summary>Un cambio (<c>PUT /api/v1/me/club/…</c>); <c>null</c> si se ha hecho, o por qué no.</summary>
    public async Task<FalloPortal?> CambiarAsync(string ruta, object cuerpo, string token, CancellationToken ct)
    {
        using var peticion = ClienteMiPortal.Peticion(HttpMethod.Put, "api/v1/me/club/" + ruta, token);
        peticion.Content = JsonContent.Create(cuerpo, cuerpo.GetType(), options: ClienteMiPortal.Json);
        using var r = await http.SendAsync(peticion, ct).ConfigureAwait(false);
        ClienteMiPortal.Comprobar401(r);
        return r.IsSuccessStatusCode ? null : await ClienteMiPortal.FalloAsync(r, "No se ha podido guardar el cambio. Prueba en unos minutos.", ct).ConfigureAwait(false);
    }

    private async Task<T?> LeerAsync<T>(string ruta, string token, CancellationToken ct) where T : class
    {
        using var peticion = ClienteMiPortal.Peticion(HttpMethod.Get, ruta, token);
        using var r = await http.SendAsync(peticion, ct).ConfigureAwait(false);
        ClienteMiPortal.Comprobar401(r);
        if (r.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
        r.EnsureSuccessStatusCode();
        return await r.Content.ReadFromJsonAsync<T>(ClienteMiPortal.Json, ct).ConfigureAwait(false);
    }
}

/// <summary>Registro de Mi Club: cliente de la API y su propia cookie de sesión (aparte de la de Mi Portal).</summary>
public static class MiClubExtensions
{
    /// <summary>Esquema y nombre de la cookie de sesión del club.</summary>
    public const string Esquema = "MiClub";

    public const string Cookie = "fep_mi_club";

    /// <summary>Página de gestión de un equipo en la web actual (pide la clave del equipo; nunca va en el enlace).</summary>
    public static string GestionEquipo(int idEquipo, int idPrueba) =>
        string.Create(CultureInfo.InvariantCulture, $"https://www.padelfederacion.es/Camp_Equipos_ModificarEquipo.asp?Idequipo={idEquipo}&IdTorneo={idPrueba}");

    public static IServiceCollection AddMiClub(this IServiceCollection services, IHostEnvironment entorno)
    {
        services.AddHttpClient<ClienteMiClub>((sp, http) =>
        {
            var o = sp.GetRequiredService<IOptions<OpcionesFepApi>>().Value;
            http.BaseAddress = o.Base;
            http.Timeout = TimeSpan.FromSeconds(Math.Max(o.TiempoMaximoSegundos, 10));
        });

        // Como la de Mi Portal: token cifrado (Data Protection), HttpOnly, solo HTTPS fuera de desarrollo, SameSite=Lax, 60 min.
        services.AddAuthentication()
            .AddCookie(Esquema, o =>
            {
                o.Cookie.Name = Cookie;
                o.Cookie.HttpOnly = true;
                o.Cookie.SameSite = SameSiteMode.Lax;
                o.Cookie.SecurePolicy = entorno.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
                o.Cookie.IsEssential = true;
                o.LoginPath = "/mi-club";
                o.LogoutPath = "/mi-club";
                o.AccessDeniedPath = "/mi-club";
                o.ExpireTimeSpan = TimeSpan.FromMinutes(60);
                o.SlidingExpiration = false;
            });
        return services;
    }

    public static Task EntrarAsync(HttpContext http, SesionClubWeb s)
    {
        var identidad = new ClaimsIdentity([new Claim(ClaimTypes.Name, s.Nombre), new Claim("club", s.IdClub)], Esquema);
        var propiedades = new AuthenticationProperties { IsPersistent = false, ExpiresUtc = s.Caduca, AllowRefresh = false };
        propiedades.StoreTokens([new AuthenticationToken { Name = ClienteMiPortal.NombreToken, Value = s.Token }]);
        return http.SignInAsync(Esquema, new ClaimsPrincipal(identidad), propiedades);
    }

    public static Task SalirAsync(HttpContext http) => http.SignOutAsync(Esquema);

    public static Task<string?> TokenAsync(HttpContext http) => http.GetTokenAsync(Esquema, ClienteMiPortal.NombreToken);
}
