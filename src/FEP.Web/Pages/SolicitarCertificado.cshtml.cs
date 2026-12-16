using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Solicitud de certificados (de licencia, resultados, ranking, sanciones u otros) con pago con tarjeta en Redsys. Sustituye
/// a Certificados.asp (formulario), Certificado_Intro.asp (alta) y Certificado_TPV.asp (paso a la pasarela). FEP.Api lo
/// comprueba todo (la licencia o el club, el tutor/a si es menor, el precio según si está federado este año), guarda la
/// solicitud pendiente de pago y firma el pago; aquí solo se pinta el formulario y, después, el botón que lleva a Redsys.
/// El club se busca por su nombre en el servidor (sin JavaScript): el navegador nunca habla con la API.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SolicitarCertificadoModel(ClienteCertificados api, LimiteCertificados limite, ILogger<SolicitarCertificadoModel> log) : PageModel
{
    [BindProperty] public string? TipoCertificado { get; set; }
    [BindProperty] public List<int> Anios { get; set; } = [];
    [BindProperty] public bool HistorialCompleto { get; set; }
    [BindProperty] public DateOnly? FechaRanking { get; set; }
    [BindProperty] public string? Detalles { get; set; }
    [BindProperty] public string? TipoSolicitante { get; set; }
    [BindProperty] public int? Licencia { get; set; }
    [BindProperty] public string? TextoClub { get; set; }
    [BindProperty] public string? IdClub { get; set; }
    [BindProperty] public string? DniTutor { get; set; }
    [BindProperty] public string? Tutor { get; set; }
    [BindProperty] public string? Movil { get; set; }
    [BindProperty] public string? Email { get; set; }
    [BindProperty] public bool AceptaPrivacidad { get; set; }

    public FormularioCertificadosWeb? Datos { get; private set; }

    /// <summary>Solicitud guardada, pendiente de pago: se pinta el botón de pago.</summary>
    public CertificadoSolicitadoWeb? Creada { get; private set; }

    /// <summary>Clubes encontrados por su nombre (<c>null</c> si no se ha buscado).</summary>
    public IReadOnlyList<ClubBuscadoWeb>? Clubes { get; private set; }

    public string? Error { get; private set; }

    public bool ApiCaida { get; private set; }

    public async Task OnGetAsync(CancellationToken ct) => await CargarAsync(ct);

    /// <summary>«Buscar» del club: vuelve a pintar el formulario, con lo escrito, y la lista de clubes con ese nombre.</summary>
    public async Task<IActionResult> OnPostBuscarClubAsync(CancellationToken ct)
    {
        await CargarAsync(ct);
        TipoSolicitante = "Club";
        var texto = TextoClub?.Trim() ?? "";
        if (texto.Length < 3)
        {
            Error = "Escribe al menos tres letras del nombre del club.";
            return Page();
        }

        if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
            return Page();
        }

        try
        {
            Clubes = await api.BuscarClubesAsync(texto, ct);
            if (Clubes.Count == 1)
            {
                IdClub = Clubes[0].IdClub;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al buscar clubes para un certificado.");
            Error = "Ahora mismo no se pueden buscar clubes. Prueba en unos minutos.";
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        await CargarAsync(ct);
        if (Datos is not { Disponible: true })
        {
            return Page();
        }

        if (!AceptaPrivacidad)
        {
            Error = "Para pedir el certificado hay que aceptar la política de privacidad.";
            return Page();
        }

        if (!limite.Permitir(HttpContext))
        {
            Error = "Has hecho muchos intentos seguidos. Espera un minuto y vuelve a intentarlo.";
            return Page();
        }

        var club = TipoSolicitante == "Club";
        if (club && string.IsNullOrWhiteSpace(IdClub))
        {
            Error = "Busca el club por su nombre y elígelo de la lista.";
            return Page();
        }

        try
        {
            var solicitud = new SolicitarCertificadoWeb(
                TipoCertificado, TipoCertificado == "Resultados" ? Anios : null, TipoCertificado == "Resultados" && HistorialCompleto,
                TipoCertificado == "Ranking" ? FechaRanking : null, Detalles?.Trim(), TipoSolicitante,
                club ? null : Licencia, club ? IdClub?.Trim() : null, club ? null : DniTutor?.Trim(), club ? null : Tutor?.Trim(),
                Movil?.Trim(), Email?.Trim());
            var (creada, fallo) = await api.SolicitarCertificadoAsync(solicitud, BuscoPareja.LimiteBuscoPareja.Ip(HttpContext), ct);
            if (creada is not null)
            {
                Creada = creada;
                return Page();
            }

            Error = fallo?.Mensaje ?? "Ahora mismo no se puede pedir el certificado.";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al pedir un certificado.");
            Error = "Ahora mismo no se puede pedir el certificado. Prueba en unos minutos.";
        }

        return Page();
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        try
        {
            Datos = await api.FormularioCertificadosAsync(ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al formulario de certificados.");
            ApiCaida = true;
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        }
    }
}
