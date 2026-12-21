using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Excel con los posibles clasificados de la Copa (antes Camp_Equipos_Copa_Excell.asp, Camp_Equipos_Copa_Mandar.asp y
/// Camp_Equipos_Copa_EnvioOK.asp / _EnvioKO.asp): la federación lo manda con su clave y lo recibe competición. La clave dice
/// de qué federación es. El «enviado» sale solo en la respuesta al mandarlo, cuando la API confirma que el email ha salido:
/// no hay una dirección que lo enseñe sin haber mandado nada (la actual lo enseñaba con abrir EnvioOK.asp, y también si
/// fallaba la subida o el correo).
/// </summary>
[RequestFormLimits(MultipartBodyLengthLimit = PreinscribirClubModel.MaximoPdf + (512 * 1024))]
[RequestSizeLimit(PreinscribirClubModel.MaximoPdf + (512 * 1024))]
public sealed class ExcelCopaModel(ClienteCertificados api, LimiteCertificados limite, ILogger<ExcelCopaModel> log) : PageModel
{
    /// <summary>Tamaño máximo del Excel (el de la API).</summary>
    public const int MaximoExcel = PreinscribirClubModel.MaximoPdf;

    /// <summary>Torneo (<c>?torneo=</c>, o <c>?idtorneo=</c> de la dirección antigua).</summary>
    [BindProperty(SupportsGet = true, Name = "torneo")] public int? Torneo { get; set; }

    [BindProperty(SupportsGet = true, Name = "idtorneo")] public int? IdTorneoAntiguo { get; set; }

    /// <summary>Clave de la federación en la Copa.</summary>
    [BindProperty] public string? Clave { get; set; }

    /// <summary>El Excel.</summary>
    [BindProperty] public IFormFile? Excel { get; set; }

    public ExcelCopaWeb? Datos { get; private set; }

    /// <summary>Recibido y mandado a competición.</summary>
    public ExcelCopaEnviadoWeb? Enviado { get; private set; }

    public string? Error { get; private set; }

    public bool ApiCaida { get; private set; }

    public int? IdTorneo => Torneo ?? IdTorneoAntiguo;

    public Task<IActionResult> OnGetAsync(CancellationToken ct) => CargarAsync(ct);

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (IdTorneo is not > 0)
        {
            return await CargarAsync(ct);
        }

        var extension = Path.GetExtension(Excel?.FileName ?? "").ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(Clave))
        {
            Error = "Escribe la clave de tu federación para la Copa.";
        }
        else if (Excel is not { Length: > 0 })
        {
            Error = "Adjunta el Excel con los posibles clasificados.";
        }
        else if (extension is not (".xlsx" or ".xls"))
        {
            Error = "El archivo tiene que ser un Excel (.xlsx o .xls).";
        }
        else if (Excel.Length > MaximoExcel)
        {
            Error = $"El Excel no puede pasar de {MaximoExcel / 1024 / 1024} MB.";
        }
        else if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
        }
        else
        {
            try
            {
                var (enviado, fallo) = await api.MandarExcelCopaAsync(IdTorneo.Value, Clave, await PreinscribirClubModel.LeerAsync(Excel, ct),
                    Path.GetFileName(Excel.FileName), BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
                if (enviado is not null)
                {
                    Enviado = enviado;
                    return Page();
                }

                Error = fallo?.Mensaje ?? "No se ha podido mandar el Excel.";
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                log.LogWarning(ex, "FEP.Api no ha respondido al mandar el Excel de la Copa.");
                Error = "Ahora mismo no podemos mandar el Excel. Prueba en unos minutos.";
            }
        }

        return await CargarAsync(ct);
    }

    private async Task<IActionResult> CargarAsync(CancellationToken ct)
    {
        if (IdTorneo is not > 0)
        {
            return Page();
        }

        try
        {
            Datos = await api.ExcelCopaAsync(IdTorneo.Value, ct);
            if (Datos is null)
            {
                Response.StatusCode = StatusCodes.Status404NotFound;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido con la Copa del Excel.");
            ApiCaida = true;
        }

        return Page();
    }
}
