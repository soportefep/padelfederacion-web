using FEP.Web.Federacion;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Web.Pages;

/// <summary>
/// Contacto del circuito de menores (antes el Contacto de su web). Funciona como el Portal de atención al federado/a, pero
/// el mensaje llega a Competición (<c>PortalFederado:EmailMenores</c> en FEP.Api).
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ContactoMenoresModel(ClientePortalFederado api, LimitePortalFederado limite, ILogger<PortalFederadoModel> log)
    : PortalFederadoModel(api, limite, log)
{
    protected override string? Destino => "menores";
}
