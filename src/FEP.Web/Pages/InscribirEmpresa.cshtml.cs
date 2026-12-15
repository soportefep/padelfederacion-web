using System.Globalization;
using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Inscripción de una empresa en un torneo de empresas: sustituye a Empr_Equipos.asp (que sigue funcionando como dirección),
/// Empr_Equipos_IntroPrevia, _Jugadores, _IntroJug, _Intro, Empr_Parejas_* y Empr_Equipos_Resumen.asp. En una sola página:
/// la empresa, la modalidad (masculina por equipo de jugadores, femenina por parejas), los jugadores (con su licencia o, si
/// no tienen, con sus datos) y la forma de pago (tarjeta, en pago-equipos, o transferencia con justificante). FEP.Api lo
/// comprueba y lo guarda todo de una vez y manda el resguardo con el número de inscripción.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestFormLimits(MultipartBodyLengthLimit = MaximoJustificante + 512 * 1024)]
[RequestSizeLimit(MaximoJustificante + 512 * 1024)]
public sealed class InscribirEmpresaModel(ClienteCertificados api, LimiteCertificados limite, ILogger<InscribirEmpresaModel> log) : PageModel
{
    /// <summary>Tamaño máximo del justificante (el mismo que en FEP.Api).</summary>
    public const int MaximoJustificante = 5 * 1024 * 1024;

    /// <summary>Filas de jugadores de la masculina y de jugadoras de la femenina (dos por pareja).</summary>
    public const int FilasMasculina = 16, FilasFemenina = 20;

    /// <summary>Fila del formulario de un jugador/a.</summary>
    public sealed class Fila
    {
        public string? Licencia { get; set; }
        public string? Dni { get; set; }
        public string? Nombre { get; set; }
        public string? Apellido1 { get; set; }
        public string? Apellido2 { get; set; }
        public string? Nacimiento { get; set; }
        public string? Telefono { get; set; }
        public string? Email { get; set; }
        public string? Talla { get; set; }
        public bool Vinculado { get; set; }
        public bool Publicidad { get; set; }

        public bool Vacia => string.IsNullOrWhiteSpace(Licencia) && string.IsNullOrWhiteSpace(Dni) && string.IsNullOrWhiteSpace(Nombre);
    }

    [BindProperty(SupportsGet = true)] public int? Torneo { get; set; }

    /// <summary>El torneo en la dirección antigua (<c>Empr_Equipos.asp?idtorneo=</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? IdTorneo { get; set; }

    [BindProperty] public string? Empresa { get; set; }
    [BindProperty] public string? Cif { get; set; }
    [BindProperty] public string? Domicilio { get; set; }
    [BindProperty] public string? Cp { get; set; }
    [BindProperty] public string? Localidad { get; set; }
    [BindProperty] public string? Responsable { get; set; }
    [BindProperty] public string? Email { get; set; }
    [BindProperty] public string? Telefono { get; set; }
    [BindProperty] public string? Genero { get; set; }
    [BindProperty] public string? FormaPago { get; set; }
    [BindProperty] public bool AceptaCondiciones { get; set; }
    [BindProperty] public IFormFile? Justificante { get; set; }
    [BindProperty] public List<Fila> Masculina { get; set; } = [];
    [BindProperty] public List<Fila> Femenina { get; set; } = [];

    public FormularioEmpresaWeb? Datos { get; private set; }

    public InscripcionEmpresaHechaWeb? Hecha { get; private set; }

    public string? Error { get; private set; }

    public bool ApiCaida { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        Torneo ??= IdTorneo;
        await CargarAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        Torneo ??= IdTorneo;
        if (Torneo is not > 0)
        {
            return Page();
        }

        if (Justificante is { Length: > MaximoJustificante })
        {
            Error = $"El justificante no puede pasar de {MaximoJustificante / 1024 / 1024} MB.";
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

                var datos = new InscribirEmpresaWeb(Empresa, Cif, Domicilio, Cp, Localidad, Responsable, Email, Telefono, Genero, FormaPago,
                    AceptaCondiciones, Jugadores());
                var (hecha, fallo) = await api.InscribirEmpresaAsync(Torneo.Value, datos, archivo, Justificante is null ? null : Path.GetFileName(Justificante.FileName),
                    BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
                if (hecha is not null)
                {
                    Hecha = hecha;
                    await CargarAsync(ct);
                    return Page();
                }

                Error = fallo?.Mensaje;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                log.LogWarning(ex, "FEP.Api no ha respondido a una inscripción de empresa.");
                Error = "Ahora mismo no se puede hacer la inscripción. Prueba en unos minutos.";
            }
        }

        await CargarAsync(ct);
        return Page();
    }

    /// <summary>Los jugadores de la modalidad elegida, sin las filas vacías; en femenina, la pareja según la fila (1-2, 3-4…).</summary>
    internal List<JugadorEmpresaWeb> Jugadores()
    {
        var femenina = string.Equals(Genero, "F", StringComparison.OrdinalIgnoreCase);
        var filas = femenina ? Femenina : Masculina;
        return [.. filas.Select((f, i) => (f, i)).Where(x => x.f is not null && !x.f.Vacia).Select(x => new JugadorEmpresaWeb(
            int.TryParse(x.f.Licencia?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var l) && l > 0 ? l : null,
            x.f.Dni, x.f.Nombre, x.f.Apellido1, x.f.Apellido2,
            DateOnly.TryParseExact(x.f.Nacimiento, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var n) ? n : null,
            x.f.Telefono, x.f.Email, x.f.Talla, x.f.Vinculado, x.f.Publicidad, femenina ? (x.i / 2) + 1 : null))];
    }

    /// <summary>La fila <paramref name="i"/> de la modalidad (vacía si no se ha mandado), para volver a pintar el formulario.</summary>
    public Fila FilaDe(bool femenina, int i)
    {
        var lista = femenina ? Femenina : Masculina;
        return i < lista.Count && lista[i] is { } f ? f : new Fila();
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        if (Torneo is not > 0)
        {
            return;
        }

        try
        {
            Datos = await api.FormularioEmpresaAsync(Torneo.Value, ct);
            if (Datos is null)
            {
                Response.StatusCode = StatusCodes.Status404NotFound;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al formulario de empresas.");
            ApiCaida = true;
        }
    }
}
