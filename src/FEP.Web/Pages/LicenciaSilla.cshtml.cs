using System.Globalization;
using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Alta o renovación de la licencia de pádel en silla, pagada con tarjeta: sustituye al formulario de silla de
/// Licencias_Intro.asp y a Licencias_TPVN.asp. FEP.Api reconoce a la persona por su DNI y sus datos (si ya tiene licencia de
/// silla, la renueva con su número) y devuelve el formulario de Redsys; la vuelta es licencia-pago.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class LicenciaSillaModel(ClienteCertificados api, LimiteCertificados limite, ILogger<LicenciaSillaModel> log) : PageModel
{
    [BindProperty] public string? Dni { get; set; }
    [BindProperty] public string? Nombre { get; set; }
    [BindProperty] public string? Apellido1 { get; set; }
    [BindProperty] public string? Apellido2 { get; set; }
    [BindProperty] public string? Genero { get; set; }
    [BindProperty] public string? Nacimiento { get; set; }
    [BindProperty] public int? Nacionalidad { get; set; } = 71;
    [BindProperty] public int? Comunidad { get; set; }
    [BindProperty] public int? Provincia { get; set; }
    [BindProperty] public string? Domicilio { get; set; }
    [BindProperty] public string? Localidad { get; set; }
    [BindProperty] public string? Cp { get; set; }
    [BindProperty] public string? Telefono { get; set; }
    [BindProperty] public string? Email { get; set; }
    [BindProperty] public int? Funcionalidad { get; set; }
    [BindProperty] public bool Residente { get; set; }
    [BindProperty] public bool AceptaCondiciones { get; set; }

    public FormularioSillaWeb? Datos { get; private set; }

    public IReadOnlyList<TerritorioWeb> Paises { get; private set; } = [];

    public IReadOnlyList<TerritorioWeb> Comunidades { get; private set; } = [];

    public IReadOnlyList<TerritorioWeb> Provincias { get; private set; } = [];

    public LicenciaPedidaWeb? Pedida { get; private set; }

    public string? Error { get; private set; }

    public bool ApiCaida { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        await CargarAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
        }
        else
        {
            try
            {
                var datos = new LicenciaSillaWeb(Dni, Nombre, Apellido1, Apellido2, Genero,
                    DateOnly.TryParseExact(Nacimiento, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var n) ? n : null,
                    Nacionalidad, Comunidad, Provincia, Domicilio, Localidad, Cp, Telefono, Email, Funcionalidad, Residente, AceptaCondiciones);
                var (pedida, fallo) = await api.PedirSillaAsync(datos, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
                if (pedida is not null)
                {
                    Pedida = pedida;
                    return Page();
                }

                Error = fallo?.Mensaje;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                log.LogWarning(ex, "FEP.Api no ha respondido a una licencia de silla.");
                Error = "Ahora mismo no se puede pedir la licencia. Prueba en unos minutos.";
            }
        }

        await CargarAsync(ct);
        return Page();
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        try
        {
            Datos = await api.FormularioSillaAsync(ct);
            (Paises, Comunidades, Provincias) = await api.TerritoriosAsync(ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al formulario de la licencia de silla.");
            ApiCaida = true;
        }
    }
}
