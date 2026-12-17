using System.Globalization;
using FEP.Web.Certificados;
using FEP.Web.Licencias;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Alta de la licencia de jugador de La Rioja, que tramita la FEP desde enero de 2027 (antes Licencias_Nueva2.asp y
/// Licencias_Intro.asp). FEP.Api comprueba los datos, da el número y el precio, y devuelve el formulario de Redsys (la vuelta es
/// licencia-pago) o guarda el justificante de la transferencia. Quien ya ha tenido licencia la renueva en renovar-licencia.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestFormLimits(MultipartBodyLengthLimit = RenovarLicenciaModel.MaximoJustificante + 512 * 1024)]
[RequestSizeLimit(RenovarLicenciaModel.MaximoJustificante + 512 * 1024)]
public sealed class AltaLicenciaModel(
    ClienteCertificados api, LimiteCertificados limite, TramiteLicencias tramite, ILogger<AltaLicenciaModel> log) : PageModel
{
    public const int Espana = 71;

    [BindProperty] public string? IdClub { get; set; }
    [BindProperty] public string? Dni { get; set; }
    [BindProperty] public string? Nombre { get; set; }
    [BindProperty] public string? Apellido1 { get; set; }
    [BindProperty] public string? Apellido2 { get; set; }
    [BindProperty] public string? Genero { get; set; }
    [BindProperty] public string? Nacimiento { get; set; }
    [BindProperty] public int? Nacionalidad { get; set; } = Espana;
    [BindProperty] public int? SegundaNacionalidad { get; set; }
    [BindProperty] public bool Residente { get; set; }
    [BindProperty] public bool ResidenciaPermanente { get; set; }
    [BindProperty] public string? Tutor { get; set; }
    [BindProperty] public string? DniTutor { get; set; }
    [BindProperty] public bool AutorizaTutor { get; set; }
    [BindProperty] public string? Domicilio { get; set; }
    [BindProperty] public string? Localidad { get; set; }
    [BindProperty] public string? Cp { get; set; }
    [BindProperty] public string? Telefono { get; set; }
    [BindProperty] public string? Email { get; set; }
    [BindProperty] public string? FormaPago { get; set; }
    [BindProperty] public bool AceptaCondiciones { get; set; }
    [BindProperty] public IFormFile? Justificante { get; set; }

    public FormularioAltaWeb? Datos { get; private set; }

    public IReadOnlyList<PaisWeb> Paises { get; private set; } = [];

    public LicenciaPedidaWeb? Pedida { get; private set; }

    public string? Error { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (!tramite.RiojaAbierta)
        {
            return Redirect("/renovar-licencia");
        }

        await CargarAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!tramite.RiojaAbierta)
        {
            return Redirect("/renovar-licencia");
        }

        if (Justificante is { Length: > RenovarLicenciaModel.MaximoJustificante })
        {
            Error = $"El justificante no puede pasar de {RenovarLicenciaModel.MaximoJustificante / 1024 / 1024} MB.";
        }
        else if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
        }
        else
        {
            try
            {
                byte[]? archivo = null;
                if (FormaPago == "T" && Justificante is { Length: > 0 })
                {
                    using var memoria = new MemoryStream();
                    await Justificante.CopyToAsync(memoria, ct);
                    archivo = memoria.ToArray();
                }

                var datos = new AltaLicenciaWeb(
                    Dni, Nombre, Apellido1, Apellido2, Genero,
                    DateOnly.TryParseExact(Nacimiento, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var n) ? n : null,
                    Nacionalidad, SegundaNacionalidad, Residente, ResidenciaPermanente, IdClub, Domicilio, Localidad, Cp, Telefono, Email,
                    Tutor, DniTutor, AutorizaTutor, FormaPago, AceptaCondiciones);
                var (pedida, fallo) = await api.AltaLicenciaAsync(datos, archivo, Justificante is null ? null : Path.GetFileName(Justificante.FileName),
                    BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
                if (pedida is not null)
                {
                    Pedida = pedida;
                    return Page();
                }

                Error = fallo?.Mensaje;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                log.LogWarning(ex, "FEP.Api no ha respondido a un alta de licencia.");
                Error = "Ahora mismo no se puede dar de alta la licencia. Prueba en unos minutos.";
            }
        }

        await CargarAsync(ct);
        return Page();
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        try
        {
            Datos = await api.FormularioAltaAsync(ct);
            Paises = await api.PaisesAsync(ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al formulario de alta de licencia.");
            Datos = null;
        }
    }
}
