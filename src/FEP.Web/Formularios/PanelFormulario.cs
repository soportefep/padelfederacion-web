using Microsoft.AspNetCore.Html;

namespace FEP.Web.Formularios;

/// <summary>Un paso del trámite, en el panel oscuro que acompaña a cada formulario.</summary>
/// <param name="Titulo">Qué se hace.</param>
/// <param name="Texto">Explicación corta.</param>
public sealed record PasoFormulario(string Titulo, string Texto);

/// <summary>
/// Panel de los formularios (Pages/Shared/_PanelFormulario.cshtml): los pasos del trámite y a dónde ir si hace falta ayuda.
/// </summary>
/// <param name="Pasos">Los pasos, en orden.</param>
/// <param name="Licencia">Enseña los accesos para buscar la licencia y pedir la clave personal.</param>
/// <param name="Actual">Paso en el que está el usuario (desde 1); los anteriores salen como hechos. <c>null</c>: no se marca.</param>
public sealed record PanelFormulario(IReadOnlyList<PasoFormulario> Pasos, bool Licencia = false, int? Actual = null)
{
    private static readonly PasoFormulario PagoTarjeta = new("Paga con tarjeta", "En la pasarela segura de pago (Redsys).");

    private static PasoFormulario ClaveDe(Competicion.TitularEquipos titular) =>
        new($"Escribe la clave {titular.Del}", $"La mandamos al email del responsable {titular.Del}.");

    /// <summary>Renovación de la licencia de jugador.</summary>
    public static PanelFormulario Renovar { get; } = new(
    [
        new("Entra", "Con tu número de licencia y tu clave personal."),
        PagoTarjeta,
        new("Termina el pago", "Tu licencia queda pendiente hasta que se complete."),
        new("La tramitamos", "En cuanto esté tramitada podrás descargarla."),
    ], Licencia: true);

    /// <summary>Alta de la licencia de jugador de La Rioja.</summary>
    public static PanelFormulario Alta { get; } = new(
    [
        new("Rellena tus datos", "Tal como están en tu DNI o NIE, y elige tu club."),
        PagoTarjeta,
        new("La tramitamos", "En cuanto esté tramitada podrás descargarla."),
    ], Licencia: true);

    /// <summary>Alta o renovación de un club de La Rioja.</summary>
    public static PanelFormulario ClubRioja { get; } = new(
    [
        new("Rellena los datos", "Elige tu club o da de alta uno nuevo."),
        PagoTarjeta,
        new("La FEP activa el club", "Desde entonces sale en las licencias de jugador."),
    ]);

    /// <summary>Altas y renovaciones que hace cada federación autonómica.</summary>
    public static PanelFormulario Territorial { get; } = new(
    [
        new("Busca tu federación", "La de la comunidad autónoma de tu licencia."),
        new("Pídela en su web", "Ella hace las altas y las renovaciones."),
        new("Consúltala aquí", "Cuando esté tramitada, la encontrarás en «Buscar mi licencia»."),
    ], Licencia: true);

    /// <summary>Solicitud de la clave personal.</summary>
    public static PanelFormulario Clave { get; } = new(
    [
        new("Identifícate", "Con tu licencia, tu DNI y tu fecha de nacimiento."),
        new("Mira tu correo", "Mandamos la clave al email de tu licencia."),
        new("Úsala", "Para firmar autorizaciones y descargar certificados."),
    ]);

    /// <summary>Solicitud de certificados.</summary>
    public static PanelFormulario Certificados { get; } = new(
    [
        new("Elige el certificado", "Y dinos quién lo pide y dónde te avisamos."),
        PagoTarjeta,
        new("Recíbelo por email", "La federación lo prepara y te lo envía."),
    ], Licencia: true);

    /// <summary>Descarga del certificado de participación.</summary>
    public static PanelFormulario Participacion { get; } = new(
    [
        new("Firma las autorizaciones", "Hasta 24 horas antes del inicio del torneo."),
        new("Escribe tu clave", "La clave personal de tu licencia."),
        new("Descarga el PDF", "Disponible después del sorteo del torneo."),
    ], Licencia: true);

    /// <summary>Firma de las autorizaciones.</summary>
    public static PanelFormulario Firma { get; } = new(
    [
        new("Lee las cláusulas", "Protección de datos y cesión de imágenes."),
        new("Firma con tu clave", "La clave personal de tu licencia."),
        new("Descarga el certificado", "Después del sorteo del torneo."),
    ], Licencia: true);

    /// <summary>Inscripción de una pareja.</summary>
    public static PanelFormulario Inscripcion { get; } = new(
    [
        new("Datos de la pareja", "Tal como están en vuestra licencia."),
        PagoTarjeta,
        new("Recibid el resguardo", "Por email, con el código de la inscripción."),
    ], Licencia: true);

    /// <summary>La misma inscripción cuando no hay nada que pagar aquí (silla o 0 €).</summary>
    private static PanelFormulario InscripcionSinPago { get; } = new(
    [
        new("Datos de la pareja", "Tal como están en vuestra licencia."),
        new("Inscripción hecha", "Cuenta al momento y os mandamos el resguardo por email."),
    ], Licencia: true);

    /// <summary>Los pasos de la inscripción de una pareja, con pago o sin él.</summary>
    public static PanelFormulario InscripcionDe(bool sinPago) => sinPago ? InscripcionSinPago : Inscripcion;

    /// <summary>Eliminar o modificar la inscripción de una pareja.</summary>
    public static PanelFormulario EliminarPareja { get; } = new(
    [
        new("Busca el código", "Os lo mandamos por email al inscribiros."),
        new("Elimina la inscripción", "Si estaba pagada, la federación devuelve el importe."),
        new("Inscribíos de nuevo", "Solo si queréis jugar. Si se paga, se paga otra vez."),
    ]);

    /// <summary>Lo mismo en silla y en los torneos de 0 €, que no llevan código.</summary>
    public static PanelFormulario EliminarLlamando { get; } = new(
    [
        new("Llama a la federación", "91 510 34 00. Ten a mano el torneo y vuestras licencias."),
        new("La federación la elimina", "En estos torneos no se puede hacer desde la web."),
        new("Inscribíos de nuevo", "Solo si queréis jugar, antes del cierre."),
    ]);

    /// <summary>Los pasos para eliminar una pareja, con código o sin él.</summary>
    public static PanelFormulario EliminarParejaDe(bool sinCodigo) => sinCodigo ? EliminarLlamando : EliminarPareja;

    /// <summary>Modificar o eliminar un equipo.</summary>
    public static PanelFormulario Equipo { get; } = new(
    [
        new("Busca el código", "El que mandamos por email al crear el equipo."),
        new("Haz los cambios", "Comprobamos cada licencia antes de guardar."),
        new("Guarda", "Mandamos el resguardo por email."),
    ]);

    /// <summary>Crear un equipo con la clave del club o de la federación.</summary>
    public static PanelFormulario EquipoNuevo(Competicion.TitularEquipos titular) => new(
    [
        ClaveDe(titular),
        new("Rellena el equipo", "Capitán/a, técnicos/as y jugadores/as. Comprobamos cada licencia."),
        new("Guarda su código", "Lo mandamos por email: sirve para cambiar el equipo y para las alineaciones."),
    ]);

    /// <summary>Alineaciones de un equipo.</summary>
    public static PanelFormulario Alineaciones { get; } = new(
    [
        new("Pulsa tu equipo en el cuadro", "En el partido que vas a jugar."),
        new("Escribe el código", "El que mandamos por email al inscribir el equipo."),
        new("Pon las parejas y guarda", "Hasta la hora límite del partido. Comprobamos las normas."),
    ]);

    /// <summary>Elegir quién puntúa en un equipo.</summary>
    public static PanelFormulario Puntua { get; } = new(
    [
        new("Pulsa «Quién puntúa» en tu equipo", "En los inscritos de la ficha del torneo."),
        new("Escribe el código", "El que mandamos por email al inscribir el equipo."),
        new("Marca quién puntúa y guarda", "Hasta la fecha límite del torneo."),
    ]);

    /// <summary>Equipos de mi club o de mi federación.</summary>
    public static PanelFormulario MisEquipos(Competicion.TitularEquipos titular) => new(
    [
        ClaveDe(titular),
        new("Mira tus equipos", $"Solo los ve tu {titular.Nombre}."),
        new("Modifica o paga", "Hasta el cierre de la inscripción."),
    ]);

    /// <summary>Preinscripción de un club.</summary>
    public static PanelFormulario Preinscripcion { get; } = new(
    [
        new("Rellena los datos", "Club, equipos, responsable y autorización firmada."),
        new("Paga", "Con tarjeta o por transferencia. Sin pagar, queda sin finalizar."),
        new("Recibe la clave", "La mandamos al email del responsable."),
        new("Crea los equipos", "Con la clave del club."),
    ]);

    /// <summary>Pagar la preinscripción de un club.</summary>
    public static PanelFormulario PagoPreinscripcion { get; } = new(
    [
        new("Elige cómo pagar", "Con tarjeta o por transferencia."),
        new("Paga", "En la pasarela segura (Redsys) o mandando el justificante."),
        new("Recibe la clave", "La mandamos al email del responsable."),
    ]);

    /// <summary>Pagar la cuota de un equipo.</summary>
    public static PanelFormulario PagoEquipo { get; } = new(
    [
        new("Elige cómo pagar", "Con tarjeta o por transferencia."),
        new("Paga", "En la pasarela segura (Redsys) o mandando el justificante."),
        new("Listo", "El equipo queda como pagado."),
    ]);

    /// <summary>Excel de posibles clasificados de la Copa.</summary>
    public static PanelFormulario ExcelCopa { get; } = new(
    [
        new("Rellena la plantilla", "Con los posibles equipos y sus jugadores/as."),
        new("Mándala con tu clave", "La clave de tu federación en la Copa."),
        new("Crea después los equipos", "Cuando sepas los clasificados, uno a uno."),
    ]);

    /// <summary>Pago de los equipos de una federación en la Copa.</summary>
    public static PanelFormulario Copa { get; } = new(
    [
        new("Elige la federación", "Entra con su clave: verás sus equipos y si están pagados."),
        new("Marca los equipos", "El total se calcula solo."),
        new("Paga", "Con tarjeta o por transferencia."),
    ]);

    /// <summary>Pago con tarjeta y vuelta de la pasarela.</summary>
    public static PanelFormulario Pago { get; } = new(
    [
        new("Comprueba el importe", "Antes de ir a la pasarela."),
        PagoTarjeta,
        new("Vuelve a la web", "Te confirmamos si el pago se ha completado."),
    ]);

    /// <summary>«Busco pareja» de menores.</summary>
    public static PanelFormulario BuscoPareja { get; } = new(
    [
        new("Apúntate", "Con tu licencia y tu clave personal."),
        new("Te contactan", "Te llega un correo; tus datos no se publican."),
        new("Inscribíos", "Al inscribiros, salís de la lista."),
    ], Licencia: true);

    /// <summary>Buscador de licencias.</summary>
    public static PanelFormulario BuscarLicencia { get; } = new(
    [
        new("Elige el tipo", "Jugador, técnico, árbitro…"),
        new("Escribe tus datos", "Tu nombre, tu fecha de nacimiento o las dos cosas."),
        new("Anota tu número", "Lo necesitas para pedir tu clave personal."),
    ]);
}

/// <summary>Iconos de línea de los formularios. Son decorativos: el texto va siempre al lado.</summary>
public static class IconoFormulario
{
    private static readonly Dictionary<string, string> Trazos = new(StringComparer.Ordinal)
    {
        ["tarjeta"] = "<rect x=\"3\" y=\"5\" width=\"18\" height=\"14\" rx=\"2\"/><path d=\"M3 10h18M7 15h4\"/>",
        ["banco"] = "<path d=\"M3 9.5 12 4l9 5.5zM5 10v8m4.7-8v8m4.6-8v8m4.7-8v8M3 20h18\"/>",
        ["equipo"] = "<circle cx=\"9\" cy=\"8\" r=\"3.5\"/><path d=\"M2.5 20a6.5 6.5 0 0 1 13 0M16 4.8a3.5 3.5 0 0 1 0 6.4M18.5 14.5a6.5 6.5 0 0 1 3 5.5\"/>",
        ["persona"] = "<circle cx=\"12\" cy=\"8\" r=\"4\"/><path d=\"M4.5 21a7.5 7.5 0 0 1 15 0\"/>",
        ["silla"] = "<circle cx=\"10\" cy=\"4.5\" r=\"1.8\"/><path d=\"M10 8v6h6l3 5M10 10.5h5M7.2 11.5a5 5 0 1 0 7 6.5\"/>",
        ["tecnico"] = "<path d=\"M9 3h6v3H9zM9 4.5H5V21h14V4.5h-4M8.5 13l2.5 2.5 4.5-5\"/>",
        ["club"] = "<path d=\"M4 21V9l8-5 8 5v12M9 21v-6h6v6M3 21h18\"/>",
        ["licencia"] = "<rect x=\"3\" y=\"5\" width=\"18\" height=\"14\" rx=\"2\"/><circle cx=\"8.5\" cy=\"11\" r=\"2\"/><path d=\"M5.5 16a3 3 0 0 1 6 0M14 10h4m-4 4h4\"/>",
        ["copa"] = "<path d=\"M7 4h10v5a5 5 0 0 1-10 0zM7 6H4a3 3 0 0 0 3.5 4M17 6h3a3 3 0 0 1-3.5 4M12 14v4m-4 3h8m-6-3h4\"/>",
        ["ranking"] = "<path d=\"M4 20v-6h4v6zM10 20V5h4v15zM16 20v-9h4v9z\"/>",
        ["escudo"] = "<path d=\"M12 3l8 3v6c0 4.5-3.4 7.8-8 9-4.6-1.2-8-4.5-8-9V6z\"/><path d=\"m8.5 12 2.5 2.5 4.5-5\"/>",
        ["documento"] = "<path d=\"M6 3h8l5 5v13H6zM14 3v5h5M9 13h6m-6 4h6\"/>",
        ["si"] = "<circle cx=\"12\" cy=\"12\" r=\"9\"/><path d=\"m8 12.5 2.8 2.8L16 9.5\"/>",
        ["no"] = "<circle cx=\"12\" cy=\"12\" r=\"9\"/><path d=\"m9 9 6 6m0-6-6 6\"/>",
        ["llave"] = "<circle cx=\"8\" cy=\"15\" r=\"4\"/><path d=\"m11 12 9-9m-4 4 3 3\"/>",
        ["lupa"] = "<circle cx=\"11\" cy=\"11\" r=\"7\"/><path d=\"m20 20-4-4\"/>",
        ["telefono"] = "<path d=\"M5 3h4l2 5-2.5 1.5a11 11 0 0 0 6 6L16 13l5 2v4a2 2 0 0 1-2 2A16 16 0 0 1 3 5a2 2 0 0 1 2-2z\"/>",
        ["lapiz"] = "<path d=\"m4 20 1-4L16 5l3 3L8 19zM14 7l3 3\"/>",
        ["papelera"] = "<path d=\"M4 7h16M9 7V4h6v3M6.5 7l1 14h9l1-14M10 11v6m4-6v6\"/>",
        ["lista"] = "<path d=\"M9 6h11M9 12h11M9 18h11M4 6h.01M4 12h.01M4 18h.01\"/>",
        ["mas"] = "<circle cx=\"12\" cy=\"12\" r=\"9\"/><path d=\"M12 8v8M8 12h8\"/>",
    };

    /// <summary>El icono con ese nombre, o el de documento si no existe.</summary>
    /// <param name="nombre">Nombre del icono.</param>
    public static IHtmlContent Svg(string nombre) =>
        new HtmlString($"<svg class=\"i\" viewBox=\"0 0 24 24\" aria-hidden=\"true\">{Trazos.GetValueOrDefault(nombre, Trazos["documento"])}</svg>");

    /// <summary>Icono de un tipo de certificado o de quien lo pide, por la clave que da la API.</summary>
    /// <param name="clave">Clave de la opción.</param>
    public static IHtmlContent DeCertificado(string clave) => Svg(clave switch
    {
        "Federado" => "persona",
        "Silla" => "silla",
        "Tecnico" => "tecnico",
        "Club" => "club",
        "Resultados" => "copa",
        "Ranking" => "ranking",
        _ when clave.Contains("licencia", StringComparison.OrdinalIgnoreCase) => "licencia",
        _ when clave.Contains("sanci", StringComparison.OrdinalIgnoreCase) => "escudo",
        _ => "documento",
    });
}
