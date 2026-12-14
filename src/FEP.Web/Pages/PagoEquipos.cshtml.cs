using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Pago con tarjeta de los torneos por equipos: la preinscripción del club (antes Camp_Equipos_TPV.asp) y la cuota de cada
/// equipo (antes Camp_Liga_TPV.asp). Tres momentos en la misma dirección:
/// <list type="bullet">
/// <item><c>GET ?preinscripcion=ID</c> o <c>?equipo=ID</c> (el enlace del email o de «Equipos de mi club»): botón para empezar.</item>
/// <item><c>POST</c> con <c>Tipo</c> e <c>Id</c>: FEP.Api crea un pedido nuevo y la página da el formulario de Redsys.</item>
/// <item>Vuelta de Redsys (URLOK y URLKO, <c>Ds_*</c> por GET o POST): se manda a FEP.Api la respuesta firmada y solo cuenta
/// si la firma es la del comercio (las páginas _Ok del ASP lo daban por pagado con solo visitarlas).</item>
/// </list>
/// Crear el pedido no se hace en el GET para que una visita (o un robot) no gaste números de pedido.
/// </summary>
[IgnoreAntiforgeryToken]   // Redsys vuelve con un POST desde su dominio; lo que vale es su firma.
public sealed class PagoEquiposModel(ClienteCertificados api, ILogger<PagoEquiposModel> log) : PageModel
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

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (HayRespuestaRedsys)
        {
            return await ConfirmarAsync(ct);
        }

        (Tipo, Id) = IdEquipo is > 0 ? (Equipo, IdEquipo) : IdEmpresa is > 0 ? (Empresa, IdEmpresa) : IdPreinscripcion is > 0 ? (Preinscripcion, IdPreinscripcion) : (null, null);
        return Page();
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
