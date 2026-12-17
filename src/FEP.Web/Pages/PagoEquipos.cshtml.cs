using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Pago de los torneos por equipos, con tarjeta o por transferencia: la preinscripción del club (antes Camp_Equipos_TPV.asp)
/// y la cuota de cada equipo (antes Camp_Liga_TPV.asp). En la misma dirección:
/// <list type="bullet">
/// <item><c>GET ?preinscripcion=ID</c> o <c>?equipo=ID</c> (desde la preinscripción o «Equipos de mi club»): cómo está y cómo se puede pagar.</item>
/// <item><c>POST</c> con <c>Tipo</c> e <c>Id</c>: FEP.Api crea un pedido nuevo y la página da el formulario de Redsys.</item>
/// <item><c>POST ?handler=Transferencia</c>: paga por transferencia con el justificante y el DNI del responsable de la
/// preinscripción o el código del equipo.</item>
/// <item>Vuelta de Redsys (URLOK y URLKO, <c>Ds_*</c> por GET o POST): se manda a FEP.Api la respuesta firmada y solo cuenta
/// si la firma es la del comercio (las páginas _Ok del ASP lo daban por pagado con solo visitarlas).</item>
/// </list>
/// Crear el pedido no se hace en el GET para que una visita (o un robot) no gaste números de pedido.
/// </summary>
[IgnoreAntiforgeryToken]   // Redsys vuelve con un POST desde su dominio; lo que vale es su firma.
[RequestFormLimits(MultipartBodyLengthLimit = PreinscribirClubModel.MaximoPdf + (512 * 1024))]
[RequestSizeLimit(PreinscribirClubModel.MaximoPdf + (512 * 1024))]
public sealed class PagoEquiposModel(
    ClienteCertificados api, Competicion.ContenidoCompeticion contenido, LimiteCertificados limite, Microsoft.Extensions.Caching.Memory.IMemoryCache cache, ILogger<PagoEquiposModel> log) : PageModel
{
    public const string Preinscripcion = "preinscripcion";
    public const string Equipo = "equipo";

    /// <summary>Inscripción de una empresa en un torneo de empresas.</summary>
    public const string Empresa = "empresa";

    [BindProperty(SupportsGet = true, Name = "Ds_SignatureVersion")] public string? VersionFirma { get; set; }
    [BindProperty(SupportsGet = true, Name = "Ds_MerchantParameters")] public string? Parametros { get; set; }
    [BindProperty(SupportsGet = true, Name = "Ds_Signature")] public string? Firma { get; set; }

    /// <summary><c>preinscripcion</c> o <c>equipo</c> (del formulario).</summary>
    [BindProperty] public string? Tipo { get; set; }

    /// <summary>La preinscripción o el equipo (del formulario).</summary>
    [BindProperty] public int? Id { get; set; }

    /// <summary>Preinscripción del enlace (<c>?preinscripcion=</c>).</summary>
    [BindProperty(SupportsGet = true, Name = "preinscripcion")] public int? IdPreinscripcion { get; set; }

    /// <summary>Equipo del enlace (<c>?equipo=</c>).</summary>
    [BindProperty(SupportsGet = true, Name = "equipo")] public int? IdEquipo { get; set; }

    /// <summary>Inscripción de empresa del enlace del resguardo (<c>?empresa=</c>).</summary>
    [BindProperty(SupportsGet = true, Name = "empresa")] public int? IdEmpresa { get; set; }

    /// <summary>DNI del responsable de la preinscripción (para la transferencia).</summary>
    [BindProperty] public string? Dni { get; set; }

    /// <summary>Código del equipo (para la transferencia).</summary>
    [BindProperty] public string? Codigo { get; set; }

    /// <summary>Justificante de la transferencia.</summary>
    [BindProperty] public IFormFile? Justificante { get; set; }

    /// <summary>La preinscripción o el equipo que se quiere pagar: importe, estado y formas de pago.</summary>
    public PagoPendienteWeb? Pendiente { get; private set; }

    /// <summary>Justificante recibido.</summary>
    public TransferenciaHechaWeb? Transferencia { get; private set; }

    /// <summary>Qué le pasa al justificante, al DNI o al código.</summary>
    public string? ErrorTransferencia { get; private set; }

    /// <summary>Lo que se va a pagar, listo para Redsys.</summary>
    public PagoEquiposWeb? Pago { get; private set; }

    /// <summary>Cómo ha quedado el pago, tras volver de Redsys.</summary>
    public PagoEquiposHechoWeb? Hecho { get; private set; }

    /// <summary>Si es la vuelta de Redsys (haya ido bien o no).</summary>
    public bool EsVuelta { get; private set; }

    /// <summary>Ya estaba pagado (al intentar pagar otra vez).</summary>
    public bool YaPagado { get; private set; }

    public string? Error { get; private set; }

    public bool ApiCaida { get; private set; }

    /// <summary>Cómo se llama dar de alta un club en este torneo (con o sin preinscripción).</summary>
    public Competicion.AltaClub Alta { get; private set; } = Competicion.AltaClub.ConPreinscripcion;

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (HayRespuestaRedsys)
        {
            return await ConfirmarAsync(ct);
        }

        (Tipo, Id) = IdEquipo is > 0 ? (Equipo, IdEquipo) : IdEmpresa is > 0 ? (Empresa, IdEmpresa) : IdPreinscripcion is > 0 ? (Preinscripcion, IdPreinscripcion) : (null, null);
        await CargarPendienteAsync(ct);
        return Page();
    }

    /// <summary>Paga por transferencia una preinscripción o la cuota de un equipo.</summary>
    public async Task<IActionResult> OnPostTransferenciaAsync(CancellationToken ct)
    {
        if (Id is not > 0)
        {
            Tipo = null;
            return Page();
        }

        Tipo = Tipo == Equipo ? Equipo : Preinscripcion;
        if (Justificante is not { Length: > 0 })
        {
            ErrorTransferencia = "Adjunta el justificante de la transferencia.";
        }
        else if (Justificante.Length > PreinscribirClubModel.MaximoPdf)
        {
            ErrorTransferencia = $"El justificante no puede pasar de {PreinscribirClubModel.MaximoPdf / 1024 / 1024} MB.";
        }
        else if (!limite.Permitir(HttpContext))
        {
            ErrorTransferencia = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
        }
        else
        {
            try
            {
                var archivo = await PreinscribirClubModel.LeerAsync(Justificante, ct);
                var (nombre, ip) = (Path.GetFileName(Justificante.FileName), BuscoPareja.LimiteBuscoPareja.Ip(HttpContext));
                var (hecha, fallo) = Tipo == Equipo
                    ? await api.TransferenciaEquipoAsync(Id.Value, Codigo, archivo, nombre, ip, ct)
                    : await api.TransferenciaPreinscripcionAsync(Id.Value, Dni, archivo, nombre, ip, ct);
                Transferencia = hecha;
                Alta = await contenido.AltaClubAsync(hecha?.IdTorneo, ct);
                ErrorTransferencia = fallo?.Mensaje;
                if (hecha is not null)
                {
                    cache.Remove(ClubesPreinscritosModel.ClaveCache(hecha.IdTorneo));
                    return Page();
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                log.LogWarning(ex, "FEP.Api no ha respondido al mandar el justificante de un pago de equipos.");
                ErrorTransferencia = "Ahora mismo no podemos guardar el justificante. Prueba en unos minutos.";
            }
        }

        await CargarPendienteAsync(ct);
        return Page();
    }

    /// <summary>Importe, estado y formas de pago. Si la API falla, queda el botón de pagar con tarjeta.</summary>
    private async Task CargarPendienteAsync(CancellationToken ct)
    {
        if (Tipo is not (Preinscripcion or Equipo) || Id is not > 0)
        {
            return;
        }

        try
        {
            var equipo = Tipo == Equipo;
            Pendiente = equipo ? await api.EquipoPendienteAsync(Id.Value, ct) : await api.PreinscripcionPendienteAsync(Id.Value, ct);
            Alta = await contenido.AltaClubAsync(Pendiente?.IdTorneo, ct);
            if (Pendiente is null)
            {
                Response.StatusCode = StatusCodes.Status404NotFound;
                Error = equipo ? "No hay ningún equipo con una cuota que pagar con ese número." : "No hay ninguna preinscripción pendiente de pago con ese número.";
            }
            else if (Pendiente.Estado == "pagada")
            {
                YaPagado = true;
                Error = equipo ? "La cuota de este equipo ya está pagada." : $"Esta {Alta.Inscripcion} ya está pagada.";
            }
            else if (Pendiente.Estado == "fuera-de-plazo")
            {
                Error = ErrorTransferencia
                    ?? $"El plazo de {Alta.Inscripcion} ya ha terminado y han pasado más de 5 minutos sin completar el pago: la {Alta.Inscripcion} no es válida.";
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha dicho cómo está el pago de una preinscripción o de un equipo.");
        }
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (HayRespuestaRedsys)
        {
            return await ConfirmarAsync(ct);
        }

        if (Tipo is not (Preinscripcion or Equipo or Empresa) || Id is not > 0)
        {
            Tipo = null;
            Id = null;
            return Page();
        }

        try
        {
            var (pago, fallo) = await api.PagarEquiposAsync(Tipo, Id.Value, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            Pago = pago;
            Alta = await contenido.AltaClubAsync(pago?.IdTorneo, ct);
            YaPagado = fallo?.Motivo == "ya-pagado";
            Error = fallo?.Mensaje;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al preparar el pago de un torneo por equipos.");
            ApiCaida = true;
        }

        return Page();
    }

    private bool HayRespuestaRedsys => !string.IsNullOrWhiteSpace(Parametros) || !string.IsNullOrWhiteSpace(Firma);

    private async Task<IActionResult> ConfirmarAsync(CancellationToken ct)
    {
        EsVuelta = true;
        try
        {
            var (hecho, fallo) = await api.ConfirmarPagoEquiposAsync(VersionFirma, Parametros, Firma, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            Hecho = hecho;
            Alta = await contenido.AltaClubAsync(hecho?.IdTorneo, ct);
            if (hecho is { Pagado: true, Tipo: Preinscripcion })
            {
                cache.Remove(ClubesPreinscritosModel.ClaveCache(hecho.IdTorneo));   // que la lista deje ya de enseñarla sin finalizar
            }
            Error = fallo?.Mensaje;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al confirmar el pago de un torneo por equipos.");
            ApiCaida = true;
        }

        return Page();
    }
}
