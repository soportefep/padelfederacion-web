using System.Text.Json;
using FEP.Web.BuscoPareja;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// «Busco pareja» de un torneo de menores (antes Busco-Pareja, Contactar-BuscoPareja y Acceso-BuscoPareja de la web de
/// menores): lista de quien busca pareja, alta, contacto por correo y cambios o baja con la clave personal.
/// <c>?id=</c> (o <c>?IdTorneo=</c> de la web de menores); <c>&amp;jugador=…&amp;accion=contactar|modificar</c>.
/// Las reglas las pone FEP.Api; aquí se limita cuántos envíos hace cada visitante.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BuscoParejaModel(ClienteBuscoPareja api, LimiteBuscoPareja limite, ILogger<BuscoParejaModel> log) : PageModel
{
    /// <summary>Página para pedir la clave personal de la licencia.</summary>
    public const string UrlSolicitaClave = "solicitar-clave";

    [BindProperty(SupportsGet = true)] public int? Id { get; set; }

    [BindProperty(SupportsGet = true, Name = "idtorneo")] public int? IdTorneo { get; set; }

    /// <summary>Alta con la que se quiere contactar o que se quiere modificar.</summary>
    [BindProperty(SupportsGet = true)] public int? Jugador { get; set; }

    /// <summary>contactar o modificar (sin ella: lista y alta).</summary>
    [BindProperty(SupportsGet = true)] public string? Accion { get; set; }

    [BindProperty] public FormularioAlta Alta { get; set; } = new();

    [BindProperty] public FormularioContacto Contacto { get; set; } = new();

    /// <summary>Clave personal (acceso, cambio y baja).</summary>
    [BindProperty] public string? Clave { get; set; }

    public int? IdPedido => Id ?? IdTorneo;

    public BuscoParejaTorneoWeb? Lista { get; private set; }

    /// <summary>Jugador de <see cref="Jugador"/>, si sigue en la lista.</summary>
    public JugadorBuscoParejaWeb? Seleccionado { get; private set; }

    /// <summary>Datos del alta tras dar bien la clave (para el formulario de cambio).</summary>
    public AltaBuscoParejaDatosWeb? Datos { get; private set; }

    /// <summary>Lo que ha salido bien (alta hecha, contacto enviado…).</summary>
    public string? Exito { get; private set; }

    /// <summary>Por qué no se ha podido (dato mal, clave mal, límite, API caída).</summary>
    public string? Error { get; private set; }

    /// <summary>La API no responde.</summary>
    public bool ApiCaida { get; private set; }

    public bool Contactando => string.Equals(Accion, "contactar", StringComparison.OrdinalIgnoreCase) && Seleccionado is not null;

    public bool Modificando => string.Equals(Accion, "modificar", StringComparison.OrdinalIgnoreCase) && Seleccionado is not null;

    public string EnlaceFicha => $"torneo?id={IdPedido}";

    public async Task<IActionResult> OnGetAsync(CancellationToken ct) => await CargarAsync(ct) ? Page() : NoEncontrado();

    public async Task<IActionResult> OnPostAltaAsync(CancellationToken ct)
    {
        if (!await CargarAsync(ct))
        {
            return NoEncontrado();
        }

        if (!string.IsNullOrWhiteSpace(Alta.Web))
        {
            Exito = "Gracias.";
            return Page();
        }

        if (Alta.Licencia is not > 0)
        {
            Error = "Escribe el número de licencia del jugador o la jugadora.";
            return Page();
        }

        var r = await LlamarAsync(ip => api.AltaAsync(IdPedido!.Value, Alta.Licencia.Value, Alta.Clave,
            new DatosAltaWeb(Alta.Categoria, Alta.Lado, Alta.Provincia, Alta.Email, Alta.Observaciones), ip, ct));
        if (r?.Ok == true)
        {
            Exito = "Ya estás en la lista de «Busco pareja» de este torneo. Te avisaremos por correo cuando alguien quiera contactar contigo.";
            Alta = new FormularioAlta();
            await CargarAsync(ct);
        }
        return Page();
    }

    public async Task<IActionResult> OnPostContactarAsync(CancellationToken ct)
    {
        Accion = "contactar";
        if (!await CargarAsync(ct))
        {
            return NoEncontrado();
        }

        if (!string.IsNullOrWhiteSpace(Contacto.Web))
        {
            Exito = "Mensaje enviado.";
            return Page();
        }

        if (Seleccionado is null)
        {
            return Page();
        }

        if (Contacto.Licencia is not > 0)
        {
            Error = "Escribe tu número de licencia.";
            return Page();
        }

        var r = await LlamarAsync(ip => api.ContactarAsync(IdPedido!.Value, Seleccionado.Id, Contacto.Licencia.Value, Contacto.Clave, Contacto.Email, Contacto.Mensaje, ip, ct));
        if (r?.Ok == true)
        {
            Exito = $"Hemos enviado tu mensaje a {Seleccionado.Jugador}. Si le interesa, te responderá a tu email.";
            Contacto = new FormularioContacto();
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAccesoAsync(CancellationToken ct)
    {
        Accion = "modificar";
        if (!await CargarAsync(ct))
        {
            return NoEncontrado();
        }

        if (Seleccionado is null || !Permitido())
        {
            return Page();
        }

        try
        {
            var (datos, r) = await api.AccesoAsync(IdPedido!.Value, Seleccionado.Id, Clave, LimiteBuscoPareja.Ip(HttpContext), ct);
            Datos = datos;
            Error = r.Ok ? null : r.Mensaje;
        }
        catch (Exception ex) when (EsFalloApi(ex, ct))
        {
            Caida(ex);
        }
        return Page();
    }

    public async Task<IActionResult> OnPostModificarAsync(CancellationToken ct)
    {
        Accion = "modificar";
        if (!await CargarAsync(ct))
        {
            return NoEncontrado();
        }

        if (Seleccionado is null)
        {
            return Page();
        }

        var datos = new DatosAltaWeb(Alta.Categoria, Alta.Lado, Alta.Provincia, Alta.Email, Alta.Observaciones);
        var r = await LlamarAsync(ip => api.ModificarAsync(IdPedido!.Value, Seleccionado.Id, Clave, datos, ip, ct));
        if (r?.Ok == true)
        {
            Exito = "Hemos guardado los cambios.";
            Accion = null;
            await CargarAsync(ct);
        }
        else
        {
            // Se vuelve a enseñar el formulario con lo que había escrito.
            Datos = new AltaBuscoParejaDatosWeb(Seleccionado.Id, IdPedido!.Value, Seleccionado.Licencia, Seleccionado.Jugador,
                Alta.Categoria, Alta.Lado, Alta.Provincia, Alta.Email, Alta.Observaciones);
        }
        return Page();
    }

    public async Task<IActionResult> OnPostBajaAsync(CancellationToken ct)
    {
        Accion = "modificar";
        if (!await CargarAsync(ct))
        {
            return NoEncontrado();
        }

        if (Seleccionado is null)
        {
            return Page();
        }

        var r = await LlamarAsync(ip => api.BajaAsync(IdPedido!.Value, Seleccionado.Id, Clave, ip, ct));
        if (r?.Ok == true)
        {
            Exito = "Te has dado de baja de «Busco pareja» de este torneo.";
            Accion = null;
            await CargarAsync(ct);
        }
        return Page();
    }

    /// <summary>Lista del torneo y jugador elegido. Falso si el torneo no existe (o el id no vale).</summary>
    private async Task<bool> CargarAsync(CancellationToken ct)
    {
        if (IdPedido is not { } id || id <= 0)
        {
            return false;
        }

        try
        {
            Lista = await api.ListaAsync(id, ct);
        }
        catch (Exception ex) when (EsFalloApi(ex, ct))
        {
            Caida(ex);
            return true;
        }

        if (Lista is null)
        {
            return false;
        }

        Seleccionado = Jugador is { } j ? Lista.Jugadores.FirstOrDefault(x => x.Id == j) : null;
        if (Jugador is not null && Seleccionado is null && Accion is not null && Lista.Abierto)
        {
            Error = "Ese jugador ya no está en «Busco pareja» de este torneo (se ha inscrito o se ha dado de baja).";
        }
        return true;
    }

    /// <summary>Hace un envío a la API si el visitante no ha superado su límite; deja el error para la página.</summary>
    private async Task<RespuestaBuscoParejaWeb?> LlamarAsync(Func<string, Task<RespuestaBuscoParejaWeb>> llamada)
    {
        if (ApiCaida || !Permitido())
        {
            return null;
        }

        try
        {
            var r = await llamada(LimiteBuscoPareja.Ip(HttpContext));
            Error = r.Ok ? null : r.Mensaje;
            return r;
        }
        catch (Exception ex) when (EsFalloApi(ex, HttpContext.RequestAborted))
        {
            Caida(ex);
            return null;
        }
    }

    private bool Permitido()
    {
        if (limite.Permitir(HttpContext))
        {
            return true;
        }

        Error = "Has hecho muchos envíos seguidos. Espera un minuto y vuelve a intentarlo.";
        return false;
    }

    private void Caida(Exception ex)
    {
        log.LogWarning(ex, "FEP.Api no ha respondido a «Busco pareja».");
        ApiCaida = true;
        Error = "«Busco pareja» no está disponible ahora mismo. Prueba en unos minutos.";
    }

    private static bool EsFalloApi(Exception ex, CancellationToken ct) =>
        (ex is HttpRequestException or TaskCanceledException or JsonException) && !ct.IsCancellationRequested;

    private PageResult NoEncontrado()
    {
        Response.StatusCode = StatusCodes.Status404NotFound;
        return Page();
    }

    /// <summary>Formulario de alta (y de cambio: sin licencia). <c>Web</c> es el campo trampa para robots.</summary>
    public sealed class FormularioAlta
    {
        public int? Licencia { get; set; }
        public string? Clave { get; set; }
        public string? Categoria { get; set; }
        public string? Lado { get; set; }
        public string? Provincia { get; set; }
        public string? Email { get; set; }
        public string? Observaciones { get; set; }
        public string? Web { get; set; }
    }

    /// <summary>Formulario de contacto. <c>Web</c> es el campo trampa para robots.</summary>
    public sealed class FormularioContacto
    {
        public int? Licencia { get; set; }
        public string? Clave { get; set; }
        public string? Email { get; set; }
        public string? Mensaje { get; set; }
        public string? Web { get; set; }
    }
}
