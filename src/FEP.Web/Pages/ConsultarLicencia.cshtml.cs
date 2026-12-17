using System.Globalization;
using FEP.Web.Licencias;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// «Consultar tu licencia»: con el número de licencia y la clave personal se ven los datos, las licencias, las sanciones y los
/// torneos, se descarga el carné y se cambian la clave, el envío de comunicaciones y el club de competición nacional. Sustituye
/// a Licencias_TuLicencia.asp, Licencias_TuLicenciaOk.asp, Licencias_TuLicenciaAct.asp y gestion/Carnet0.asp. Sin cookie ni sesión: la
/// clave viaja en el formulario de cada acción y FEP.Api la comprueba siempre. No es «Mi Portal».
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ConsultarLicenciaModel(
    ClienteConsultaLicencia api, FotosCarne fotos, LimiteConsultaLicencia limite, ILogger<ConsultarLicenciaModel> log) : PageModel
{
    private const string SinRespuesta = "Ahora mismo no se puede consultar la licencia. Prueba en unos minutos.";

    [BindProperty] public int? Licencia { get; set; }
    [BindProperty] public string? Clave { get; set; }
    [BindProperty] public string? ClaveNueva { get; set; }
    [BindProperty] public string? ClaveRepetida { get; set; }
    [BindProperty] public bool Comunicaciones { get; set; }
    [BindProperty] public string? IdClub { get; set; }

    public FichaLicenciaWeb? Ficha { get; private set; }

    public string? Error { get; private set; }

    /// <summary>Lo que se acaba de guardar.</summary>
    public string? Hecho { get; private set; }

    public void OnGet()
    {
    }

    /// <summary>Entrar.</summary>
    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        await PedirAsync((licencia, clave, ip) => api.ConsultarAsync(licencia, clave, ip, ct), ct);
        return Page();
    }

    /// <summary>Cambiar la clave personal.</summary>
    public Task<IActionResult> OnPostClaveAsync(CancellationToken ct) =>
        string.IsNullOrEmpty(ClaveNueva) ? FalloAsync("Escribe la clave nueva.", ct)
        : ClaveNueva != ClaveRepetida ? FalloAsync("Las dos claves nuevas no son iguales.", ct)
        : CambiarAsync((l, c) => new(l, c, ClaveNueva: ClaveNueva), "Tu clave personal se ha cambiado. Úsala la próxima vez que entres.", ct);

    /// <summary>Recibir o no las comunicaciones de la FEP.</summary>
    public Task<IActionResult> OnPostComunicacionesAsync(CancellationToken ct) =>
        CambiarAsync((l, c) => new(l, c, RecibeComunicaciones: Comunicaciones),
            Comunicaciones ? "Recibirás las comunicaciones de la FEP." : "Ya no recibirás las comunicaciones de la FEP.", ct);

    /// <summary>Cambiar el club de competición nacional.</summary>
    public Task<IActionResult> OnPostClubAsync(CancellationToken ct) =>
        string.IsNullOrWhiteSpace(IdClub) ? FalloAsync("Elige un club de la lista.", ct)
        : CambiarAsync((l, c) => new(l, c, IdClubNacional: IdClub), "Tu club de competición nacional se ha cambiado.", ct);

    /// <summary>Descargar el carné en PDF.</summary>
    public async Task<IActionResult> OnPostCarneAsync(CancellationToken ct)
    {
        await PedirAsync((licencia, clave, ip) => api.ConsultarAsync(licencia, clave, ip, ct), ct);
        if (Ficha is null)
        {
            return Page();
        }

        if (!Ficha.Carne.Disponible)
        {
            Error = Ficha.Carne.Motivo;
            return Page();
        }

        return File(PdfCarne.Crear(Ficha, await fotos.BajarAsync(Ficha.FotoUrl, ct)), "application/pdf",
            string.Create(CultureInfo.InvariantCulture, $"carne-fep-{Ficha.Anio}-{Ficha.Carne.Licencia}.pdf"));
    }

    private async Task<IActionResult> CambiarAsync(Func<int, string, CambioFichaWeb> cambio, string hecho, CancellationToken ct)
    {
        await PedirAsync((licencia, clave, ip) => api.CambiarAsync(cambio(licencia, clave), ip, ct), ct);
        if (Ficha is null)
        {
            // Si la clave vale, vuelve a enseñar la ficha con el motivo del fallo.
            return await FalloAsync(Error ?? SinRespuesta, ct);
        }

        Hecho = hecho;
        Clave = ClaveNueva is { Length: > 0 } ? ClaveNueva : Clave;   // para la siguiente acción de la página
        return Page();
    }

    /// <summary>La ficha otra vez, con un error.</summary>
    private async Task<IActionResult> FalloAsync(string error, CancellationToken ct)
    {
        await PedirAsync((licencia, clave, ip) => api.ConsultarAsync(licencia, clave, ip, ct), ct);
        Error = Ficha is null ? Error ?? error : error;
        return Page();
    }

    private async Task PedirAsync(Func<int, string, string, Task<(FichaLicenciaWeb? Ficha, string? Error)>> pedir, CancellationToken ct)
    {
        if (Licencia is not > 0 || string.IsNullOrWhiteSpace(Clave))
        {
            Error = "Escribe tu número de licencia y tu clave personal.";
            return;
        }

        if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
            return;
        }

        try
        {
            (Ficha, Error) = await pedir(Licencia.Value, Clave, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido a «Consultar tu licencia».");
            Error = SinRespuesta;
        }
    }
}
