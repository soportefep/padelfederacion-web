using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Pago de varios equipos de una federación en la Copa (antes Copa_AbonoFed.asp, que sigue funcionando como dirección,
/// Copa_AbonoFed_TPV.asp y Copa_AbonoFed_Subir.asp): se elige la federación y se entra con su clave en el torneo (si está
/// pagado cada equipo solo lo ve su federación, norma de la FEP del 22/12/2026), se marcan sus equipos sin pagar y se pagan
/// juntos, con tarjeta (un solo pedido) o por transferencia (con un justificante). Con la clave se ven también los equipos
/// eliminados porque el pago con tarjeta no se completó, que se pueden volver a inscribir mientras siga el plazo. La vuelta de Redsys es la
/// de los demás pagos de equipos (<c>pago-equipos</c>).
/// </summary>
[RequestFormLimits(MultipartBodyLengthLimit = PreinscribirClubModel.MaximoPdf + (512 * 1024))]
[RequestSizeLimit(PreinscribirClubModel.MaximoPdf + (512 * 1024))]
public sealed class PagoCopaModel(ClienteCertificados api, LimiteCertificados limite, ILogger<PagoCopaModel> log) : PageModel
{
    /// <summary>Torneo (<c>?torneo=</c>, o <c>?idtorneo=</c> de la dirección antigua).</summary>
    [BindProperty(SupportsGet = true, Name = "torneo")] public int? Torneo { get; set; }

    [BindProperty(SupportsGet = true, Name = "idtorneo")] public int? IdTorneoAntiguo { get; set; }

    /// <summary>Federación elegida (<c>?federacion=</c>, o <c>?fed=</c> de la dirección antigua).</summary>
    [BindProperty(SupportsGet = true, Name = "federacion")] public int? Federacion { get; set; }

    [BindProperty(SupportsGet = true, Name = "fed")] public int? FederacionAntigua { get; set; }

    /// <summary>Equipos marcados.</summary>
    [BindProperty] public List<int> Equipos { get; set; } = [];

    /// <summary><c>P</c> con tarjeta, <c>T</c> por transferencia.</summary>
    [BindProperty] public string? FormaPago { get; set; }

    /// <summary>Clave de la federación en el torneo: para ver sus equipos y pagarlos.</summary>
    [BindProperty] public string? Clave { get; set; }

    /// <summary>Justificante de la transferencia.</summary>
    [BindProperty] public IFormFile? Justificante { get; set; }

    public PagoCopaWeb? Datos { get; private set; }

    /// <summary>Justificante recibido.</summary>
    public TransferenciaHechaWeb? Transferencia { get; private set; }

    /// <summary>Lo que se va a pagar, listo para Redsys.</summary>
    public PagoEquiposWeb? Pago { get; private set; }

    public string? Error { get; private set; }

    public bool ApiCaida { get; private set; }

    /// <summary>Si se ha entrado con la clave de la federación (y <see cref="Datos"/> trae sus equipos).</summary>
    public bool ConClave { get; private set; }

    public int? IdTorneo => Torneo ?? IdTorneoAntiguo;

    public int? IdFederacion => Federacion ?? FederacionAntigua;

    public Task<IActionResult> OnGetAsync(CancellationToken ct) => CargarAsync(ct);

    /// <summary>Entrar con la clave de la federación para ver sus equipos y si están pagados.</summary>
    public async Task<IActionResult> OnPostEntrarAsync(CancellationToken ct)
    {
        if (IdTorneo is not > 0 || IdFederacion is not > 0)
        {
            Error = IdTorneo is > 0 ? "Elige la federación." : null;
            return await CargarAsync(ct);
        }

        if (string.IsNullOrWhiteSpace(Clave))
        {
            Error = "Escribe la clave de la federación en este torneo.";
            return await CargarAsync(ct);
        }

        if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
            return await CargarAsync(ct);
        }

        return await EntrarAsync(IdTorneo.Value, IdFederacion.Value, ct);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (IdTorneo is not > 0 || IdFederacion is not > 0)
        {
            return await CargarAsync(ct);
        }

        if (FormaPago == "T")
        {
            return await TransferirAsync(IdTorneo.Value, IdFederacion.Value, ct);
        }

        try
        {
            var (pago, fallo) = await api.PagarCopaAsync(IdTorneo.Value, IdFederacion.Value, Equipos, Clave, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            if (pago is not null)
            {
                Pago = pago;
                return Page();
            }

            Error = fallo?.Mensaje;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al preparar el pago de equipos de la Copa.");
            ApiCaida = true;
            return Page();
        }

        return await RecargarAsync(IdTorneo.Value, IdFederacion.Value, ct);
    }

    private async Task<IActionResult> TransferirAsync(int torneo, int federacion, CancellationToken ct)
    {
        if (Equipos.Count == 0)
        {
            Error = "Marca al menos un equipo para pagar.";
        }
        else if (string.IsNullOrWhiteSpace(Clave))
        {
            Error = "Escribe la clave de la federación en este torneo.";
        }
        else if (Justificante is not { Length: > 0 })
        {
            Error = "Adjunta el justificante de la transferencia.";
        }
        else if (Justificante.Length > PreinscribirClubModel.MaximoPdf)
        {
            Error = $"El justificante no puede pasar de {PreinscribirClubModel.MaximoPdf / 1024 / 1024} MB.";
        }
        else if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
        }
        else
        {
            try
            {
                var (hecha, fallo) = await api.TransferenciaCopaAsync(torneo, federacion, Equipos, Clave, await PreinscribirClubModel.LeerAsync(Justificante, ct),
                    Path.GetFileName(Justificante.FileName), BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
                if (hecha is not null)
                {
                    Transferencia = hecha;
                    return Page();
                }

                Error = fallo?.Mensaje;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                log.LogWarning(ex, "FEP.Api no ha respondido al mandar el justificante de equipos de la Copa.");
                Error = "Ahora mismo no podemos guardar el justificante. Prueba en unos minutos.";
            }
        }

        return await RecargarAsync(torneo, federacion, ct);
    }

    /// <summary>Con la clave buena: los equipos de la federación. Si no, la lista de federaciones y por qué no.</summary>
    private async Task<IActionResult> EntrarAsync(int torneo, int federacion, CancellationToken ct)
    {
        try
        {
            var (datos, fallo) = await api.CopaFederacionAsync(torneo, federacion, Clave, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            if (datos is not null)
            {
                Datos = datos;
                ConClave = true;
                return Page();
            }

            Error = fallo?.Mensaje ?? "No se han podido cargar los equipos.";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido con los equipos de la federación en la Copa.");
            ApiCaida = true;
            return Page();
        }

        Clave = null;
        return await CargarAsync(ct);
    }

    /// <summary>Tras un pago que no ha salido: otra vez sus equipos con la clave (sin perder el error), o la lista si no vale.</summary>
    private async Task<IActionResult> RecargarAsync(int torneo, int federacion, CancellationToken ct)
    {
        var error = Error;
        if (string.IsNullOrWhiteSpace(Clave))
        {
            return await CargarAsync(ct);
        }

        var r = await EntrarAsync(torneo, federacion, ct);
        Error = error ?? Error;
        return r;
    }

    private async Task<IActionResult> CargarAsync(CancellationToken ct)
    {
        if (IdTorneo is not > 0)
        {
            return Page();
        }

        try
        {
            Datos = await api.CopaAsync(IdTorneo.Value, IdFederacion, ct);
            if (Datos is null)
            {
                Response.StatusCode = StatusCodes.Status404NotFound;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido con los equipos de la Copa.");
            ApiCaida = true;
        }

        return Page();
    }
}
