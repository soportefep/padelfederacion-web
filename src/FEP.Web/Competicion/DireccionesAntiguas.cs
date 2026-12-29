using System.Globalization;
using System.Text.RegularExpressions;

namespace FEP.Web.Competicion;

/// <summary>
/// Direcciones de competición de la web actual que ya tienen página en la nueva: se redirigen (301, permanente) para que
/// sigan valiendo los enlaces de otras webs, los marcadores y lo que tiene Google cuando el dominio pase a la web nueva.
/// Se redirige (y no se sirve la página en las dos direcciones) para que cada página tenga una sola dirección.
/// Las de rankings y estadísticas se sirven tal cual (Program.cs, RankingsModel.RutasAntiguas): la pestaña sale de la ruta.
/// </summary>
public static class DireccionesAntiguas
{
    /// <summary>Páginas sin parámetros: ruta antigua (sin «/», con y sin .asp) → ruta nueva.</summary>
    private static readonly Dictionary<string, string> Fijas = new(StringComparer.OrdinalIgnoreCase)
    {
        ["CalendarioFEP"] = "calendario",
        ["CalendarioFT"] = "calendario-territorial",
        ["Calendario_Menores_FFAA"] = "calendario-menores-ffaa",
        ["Calendario_Veteranos_FFAA"] = "calendario-veteranos-ffaa",
        ["Campeonatos"] = "campeonatos",
        ["Empresas"] = "torneos-empresas",   // ya no se organizan: el histórico está oculto y de ahí se va a Campeonatos
        ["Empresas2"] = "torneos-empresas",
        ["Impulso"] = "programa-impulso",
        ["Programa_Impulso"] = "programa-impulso",
        ["Archivos_Multimedia"] = "multimedia",
        ["Documentos_Multimedia"] = "multimedia",
        // Las de la web del circuito de menores (circuitomenores.padelfederacion.es), para cuando su dominio pase aquí.
        ["Torneos"] = "circuito-menores",
        ["Historial"] = "circuito-menores",
        ["Presentacion"] = "circuito-menores",
        ["Info-General"] = "circuito-menores#documentos",
        ["2013-Info"] = "circuito-menores#documentos",
        ["2014-Info"] = "circuito-menores#documentos",
        ["2015-Info"] = "circuito-menores#documentos",
        ["2016-Info"] = "circuito-menores#documentos",
        ["2017-Info"] = "circuito-menores#documentos",
        ["2018-Info"] = "circuito-menores#documentos",
        ["2019-Info"] = "circuito-menores#documentos",
        ["DossierDePrensa"] = "circuito-menores#documentos",
        ["CEM-2021"] = FasesPreviasMenores.Pagina,
        ["Galeria-Multimedia"] = "multimedia?categoria=menores",
        ["Contacto"] = "contacto",
        ["Home"] = "",   // en la web del circuito, a su página (Circuito)
        ["Bullpadel"] = "circuito-menores",   // solo llevaba a la web del patrocinador
        ["IVIE"] = "circuito-menores",   // una encuesta que ya no se hace
        ["licencia-silla"] = "renovar-licencia",   // las de silla las tramita cada federación autonómica
        ["Consulta_Tu_Licencia"] = "consultar-licencia",
        ["Licencias_TuLicencia"] = "consultar-licencia",
        ["Licencias_TuLicenciaOk"] = "consultar-licencia",
        ["Licencias_TuLicenciaError"] = "consultar-licencia",
    };

    /// <summary>
    /// Clasificatorios de menores: el torneo que los agrupa va en IdTorneo y, en fed, el de la federación elegida (su número de
    /// torneo, no el de la federación).
    /// </summary>
    private const string Clasificatorio = "Camp_Clasificatorio";

    /// <summary>
    /// Las listas de inscritos por parejas (Camp_Parejas_*Inscritos*.asp) y la firma del coach llevan el torneo en id, no en
    /// idtorneo.
    /// </summary>
    private static bool TorneoEnId(string nombre) =>
        (nombre.StartsWith("Camp_Parejas_", StringComparison.OrdinalIgnoreCase) && nombre.Contains("Inscritos", StringComparison.OrdinalIgnoreCase))
        || nombre.Contains("Coach_", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Fichas de un torneo, con su número en idtorneo o IdTorneo: Torneos_Previo.asp lleva a Camp_Parejas, Camp_Silla o
    /// Camp_Equipos según el torneo, y PrevioEquipos.asp son los cuadros y horarios de una categoría de los de equipos.
    /// </summary>
    private static readonly Dictionary<string, string> Fichas = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Torneos_Previo"] = "",
        ["Camp_Parejas"] = "",
        ["Camp_Parejas_Veteranos"] = "",
        // El formulario de menores de la web de la FEP (ahora, inscribirse) y la página de los errores, que llevaba a él también
        // a las parejas absolutas con «Volver a intentar»: a la ficha, que abre la inscripción que toca en cada torneo.
        ["Camp_Parejas_Menores"] = "",
        ["Camp_Parejas_Menores_intro"] = "",
        ["Camp_Parejas_intro"] = "",
        ["Camp_Parejas_Error"] = "",
        ["Camp_Parejas_Inclusivo"] = "",
        ["Camp_Parejas_Inclusivo_intro"] = "",
        ["Camp_Parejas_Copa"] = "",
        ["Camp_Parejas_Copa_intro"] = "",
        ["Camp_Parejas_Copa_OK"] = "",
        ["Camp_Liga"] = "",   // la jornada de madres e hijas de 2022
        ["Camp_Parejas_Copa_Inscritos"] = "#inscritos",
        ["Camp_Parejas_Inscritos"] = "#inscritos",
        ["Camp_Parejas_Inscritos_Veteranos"] = "#inscritos",
        ["Camp_Parejas_Liga_Inscritos"] = "#inscritos",
        ["Camp_Parejas_CoachInscritos"] = "#inscritos",
        // La firma del coach llevaba su licencia, no una inscripción: en la nueva se entra desde su nombre en la ficha.
        ["Camp_Parejas_Coach_AccesoClausulas"] = "#coach",
        ["Aceptar_Coach_Clausulas"] = "#coach",
        ["Camp_Silla"] = "",
        ["Camp_Silla_intro"] = "",
        [Clasificatorio] = "",   // sin federación elegida, la ficha del torneo que los agrupa
        ["Campeonato"] = "",   // la ficha en la web del circuito de menores
        ["Parejas-Inscritas"] = "#inscritos",
        ["Coach-Inscritos"] = "#inscritos",
        ["Camp_Equipos"] = "",
        ["Empr_Equipos"] = "",   // la ficha de un torneo de empresas
        ["PrevioEquipos"] = "#datos",
        ["EquiposEnfrentamientos"] = "#cuadros",   // los partidos de un cruce: ahora se abren en el propio cuadro
        ["Camp_Equipos_Modificar"] = "#que-hacer",   // la lista de equipos para entrar en uno con su código
    };

    /// <summary>Alineaciones de los equipos de un torneo, una por modalidad en la web actual: con el torneo, a la página nueva.</summary>
    private static readonly HashSet<string> Alineaciones = new(StringComparer.OrdinalIgnoreCase)
    {
        "EquiposAlineaciones", "Equipos-Alineaciones-Absoluto", "Equipos-Alineaciones-Menores", "Equipos-Alineaciones-Veteranos",
    };

    /// <summary>Una galería, con su número en id: las de la web de la FEP y las de la web de menores.</summary>
    private static readonly HashSet<string> Galerias = new(StringComparer.OrdinalIgnoreCase)
    {
        "Documentos_Multimedia_Previo", "Documentos_Multimedia_Fotos", "Documentos_Multimedia_Video", "Multimedia_Previo", "Videos", "Fotos",
    };

    /// <summary>El principio del dominio de la web del circuito de menores.</summary>
    private const string DominioCircuito = "circuitomenores.";

    /// <summary>
    /// Direcciones que también tiene la web principal: solo llevan a las de menores si se entra por el dominio del circuito.
    /// </summary>
    private static readonly Dictionary<string, string> Circuito = new(StringComparer.OrdinalIgnoreCase)
    {
        [""] = "circuito-menores",
        ["Home"] = "circuito-menores",
        ["Contacto"] = "contacto-menores",
    };

    /// <summary>
    /// Páginas de un torneo de la web del circuito, con su número en IdTorneo: a la ficha; sin él, a la del circuito.
    /// Pagar-Inscripcion no está: la página nueva tiene la misma dirección y entiende sus Id e IdTorneo.
    /// </summary>
    private static readonly Dictionary<string, string> FichasCircuito = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Modificar-Foto"] = "#inscritos",   // solo se ofrecía en un torneo (16694): no se ha pasado
        ["Acreditaciones"] = "",
        ["Acreditacion_PDF"] = "",
        ["Listado_Marcadores"] = "",
        ["Marcador_Cat"] = "",
        // El final de la inscripción o del pago: llevaban la inscripción, no el torneo.
        ["Ok-Inscripcion"] = "#inscritos",
        ["Error-Inscripcion"] = "",
        ["TPV-OK"] = "#inscritos",
        ["TPV-KO"] = "",
        // Las del coach y del juez-árbitro llevaban su licencia: en la nueva se entra desde su nombre en la ficha.
        ["Autorizaciones-Coach-Acceso"] = "#coach",
        ["Autorizaciones-Coach-Firmar"] = "#coach",
        ["Certificado-Coach-Acceso"] = "#coach",
        ["Certificado-Coach-Descargar"] = "#coach",
        ["Autorizaciones-Arbitro-Acceso"] = "",
        ["Autorizaciones-Arbitro-Firmar"] = "",
        ["Certificado-Arbitro-Acceso"] = "",
        ["Certificado-Arbitro-Descargar"] = "",
    };

    /// <summary>
    /// Las que aún no tienen página propia en la nueva: la redirección es temporal (302), porque los navegadores guardan la
    /// permanente y seguirían yendo a la ficha cuando la tengan.
    /// </summary>
    private static readonly HashSet<string> Provisionales = new(StringComparer.OrdinalIgnoreCase)
    {
        "Acreditaciones", "Acreditacion_PDF",
    };

    /// <summary>
    /// Firma, certificado y cambios de una pareja del circuito: su inscripción va en Id o, en Modificar-Inscripcion, en idinsc
    /// (y el torneo, en IdTorneo).
    /// </summary>
    private static readonly Dictionary<string, string> DeUnaPareja = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Autorizaciones-Acceso"] = "firmar-autorizaciones",
        ["Autorizaciones-Firmar"] = "firmar-autorizaciones",
        ["Certificado-Acceso"] = "certificado",
        ["Certificado-Descargar"] = "certificado",
        ["Acceso-Inscripcion"] = "eliminar-inscripcion",
        ["Modificar-Inscripcion"] = "eliminar-inscripcion",
    };

    /// <summary>«Busco pareja» del circuito: el alta va en Id; el torneo solo iba en alguna.</summary>
    private static readonly Dictionary<string, string> BuscoPareja = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Acceso-BuscoPareja"] = "modificar",
        ["Modificar-BuscoPareja"] = "modificar",
        ["Contactar-BuscoPareja"] = "contactar",
        ["Torneo_BuscoPareja"] = "",   // la lista; con su otro nombre, Busco-Pareja, es ya la página nueva
    };

    /// <summary>
    /// El enlace para firmar que llevan los correos de la web actual (el del pago y el que se manda desde la gestión): en Id van la
    /// inscripción y, pegado detrás, un 1 o un 2 (jugador/a) o un 3 (coach). En la nueva se firma con licencia y clave.
    /// </summary>
    private const string FirmaDelCorreo = "Aceptar_Clausulas";

    /// <summary>La página que mandaba ese enlace por correo con el DNI: la pareja va en idinscripcion y el torneo, en id.</summary>
    private const string FirmaPorCorreo = "Camp_Parejas_MandarClausulas";

    /// <summary>
    /// El segundo paso del certificado de parejas en la web actual: en idinscripcion van la
    /// inscripción y, pegado detrás, un 1 o un 2 (jugador/a) o un 3 (coach); el torneo, en id. En la nueva se pide la clave.
    /// </summary>
    private const string DescargaCertificado = "Camp_Parejas_DescargaCertificado";

    private static readonly string TorneoPrevias = FasesPreviasMenores.TorneoPadre.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Los archivos .asp de la web del circuito que se abrían también con otro nombre (sus reglas de web.config): hay enlaces a
    /// los dos. Solo con .asp: /torneo es la página nueva.
    /// </summary>
    private static readonly Dictionary<string, string> ArchivosCircuito = new(StringComparer.OrdinalIgnoreCase)
    {
        ["index"] = "Home",
        ["Torneo"] = "Campeonato",
        ["Torneo_Inscritos"] = "Parejas-Inscritas",
        ["Torneo_Coach_Inscritos"] = "Coach-Inscritos",
        ["Torneo_BuscoPareja_Acceso"] = "Acceso-BuscoPareja",
        ["Torneo_BuscoPareja_Modificar"] = "Modificar-BuscoPareja",
        ["Torneo_BuscoPareja_Contactar"] = "Contactar-BuscoPareja",
        ["Torneo_AccesoInscripcion"] = "Acceso-Inscripcion",
        ["Torneo_CambiarInscripcion"] = "Modificar-Inscripcion",
        ["Torneo_CambiarFoto"] = "Modificar-Foto",
        ["Torneo_intro"] = "Campeonato",   // el formulario de inscripción: se abre desde la ficha
        ["Torneo_ok"] = "Ok-Inscripcion",
        ["Torneo_Error"] = "Error-Inscripcion",
        ["Torneo_TPV_OK"] = "TPV-OK",
        ["Torneo_TPV_KO"] = "TPV-KO",
        ["Marcadores"] = "Marcador_Cat",
        ["Marcadores_Listado"] = "Listado_Marcadores",
        ["CEM2021"] = "CEM-2021",
        ["Informacion"] = "Info-General",
        ["InformacionGeneral"] = "Info-General",
        ["Informacion2013"] = "2013-Info",
        ["Informacion2014"] = "2014-Info",
        ["Informacion2015"] = "2015-Info",
        ["Informacion2016"] = "2016-Info",
        ["Informacion2017"] = "2017-Info",
        ["Informacion2018"] = "2018-Info",
        ["Informacion2019"] = "2019-Info",
        ["Multimedia"] = "Galeria-Multimedia",
        ["Multimedia_Fotos"] = "Fotos",
        ["Multimedia_Videos"] = "Videos",
    };

    /// <summary>
    /// Los cuadros de un torneo, uno por tamaño en la web actual (Cuadro32.asp, CuadroPrevia16-8.asp, Liguilla4.asp,
    /// CuadroEquipos8.asp…), y las páginas que elegían el tamaño (Previo.asp y PrevioEquipos.asp). Todas llevan el cuadro en
    /// Genero, Cat, Nivel y Cuadro.
    /// </summary>
    private static bool EsCuadro(string nombre) => PaginaCuadro.IsMatch(nombre);

    private static readonly Regex PaginaCuadro = new(
        @"^(Previo|PrevioEquipos|EquiposEnfrentamientos|Cuadro(Equipos)?(Previa|PrePrevia|B)?\d+(-\d+)?[a-z]*|Liguilla\d+(Equipos)?)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>
    /// El mismo cuadro en la ficha (<see cref="CuadroTorneo.Id"/>). Si no está o no se publica, la ficha enseña el primero; si
    /// falta algún dato en la dirección, va a la sección de los cuadros.
    /// </summary>
    private static string Cuadro(int torneo, IQueryCollection consulta, string ancla)
    {
        var (categoria, genero, fase) = (consulta["cat"].FirstOrDefault()?.Trim(), consulta["genero"].FirstOrDefault()?.Trim(), consulta["cuadro"].FirstOrDefault()?.Trim());
        return string.IsNullOrEmpty(categoria) || string.IsNullOrEmpty(genero) || string.IsNullOrEmpty(fase) || Numero(consulta, "nivel") is not { } nivel
            ? string.Create(CultureInfo.InvariantCulture, $"/torneo?id={torneo}{ancla}")
            : string.Create(CultureInfo.InvariantCulture, $"/torneo?id={torneo}&cuadro={DatosTorneo.Clave($"{categoria} {genero[0]} {nivel} {fase}", null)}#cuadros");
    }

    /// <summary>El nombre de la página pedida, sin «/» ni «.asp»; <c>null</c> si va en una carpeta.</summary>
    private static string? Nombre(PathString ruta)
    {
        var nombre = ruta.Value?.Trim('/') ?? "";
        if (nombre.Contains('/', StringComparison.Ordinal)) { return null; }
        if (!nombre.EndsWith(".asp", StringComparison.OrdinalIgnoreCase)) { return nombre; }
        nombre = nombre[..^4];
        return ArchivosCircuito.GetValueOrDefault(nombre, nombre);
    }

    /// <summary>Un número mayor que cero de la consulta (las claves no distinguen mayúsculas), o <c>null</c>.</summary>
    private static int? Numero(IQueryCollection consulta, string clave) =>
        int.TryParse(consulta[clave].FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0 ? n : null;

    /// <summary>Si la redirección es permanente (301) o, en las que tendrán página propia, temporal (302).</summary>
    public static bool EsPermanente(PathString ruta) => !Provisionales.Contains(Nombre(ruta) ?? "");

    /// <summary>
    /// Adónde lleva una dirección antigua; <c>null</c> si no es una de ellas. El dominio solo cuenta en las que tienen
    /// también la web principal (<see cref="Circuito"/>).
    /// </summary>
    public static string? Destino(PathString ruta, IQueryCollection consulta, string? dominio = null)
    {
        var circuito = dominio?.StartsWith(DominioCircuito, StringComparison.OrdinalIgnoreCase) == true;
        // Sus PDF: a la lista, que enlaza cada uno donde esté.
        if (circuito && ruta.StartsWithSegments("/docs", StringComparison.OrdinalIgnoreCase)) { return "/circuito-menores#documentos"; }
        // Los cuadros se abrían también dentro de la carpeta Torneos.
        var deCuadro = ruta.StartsWithSegments("/Torneos", StringComparison.OrdinalIgnoreCase, out var resto) && resto.HasValue ? resto : ruta;
        if (Nombre(deCuadro) is { } pagina && EsCuadro(pagina))
        {
            return Numero(consulta, "idtorneo") is not { } torneoCuadro ? "/campeonatos"
                : torneoCuadro == FasesPreviasMenores.TorneoPadre ? "/" + FasesPreviasMenores.Pagina
                : Cuadro(torneoCuadro, consulta, Fichas.GetValueOrDefault(pagina, "#cuadros"));
        }
        if (Nombre(ruta) is not { } nombre) { return null; }

        if (circuito && Circuito.TryGetValue(nombre, out var propia))
        {
            return "/" + propia;
        }
        if (FichasCircuito.TryGetValue(nombre, out var parte))
        {
            return Numero(consulta, "idtorneo") is { } f
                ? string.Create(CultureInfo.InvariantCulture, $"/torneo?id={f}{parte}")
                : "/circuito-menores";
        }
        if (DeUnaPareja.TryGetValue(nombre, out var tramite))
        {
            var torneo = Numero(consulta, "idtorneo");
            return (Numero(consulta, "id") ?? Numero(consulta, "idinsc")) is { } pareja
                ? string.Create(CultureInfo.InvariantCulture, $"/{tramite}?pareja={pareja}") + (torneo is { } p ? string.Create(CultureInfo.InvariantCulture, $"&torneo={p}") : "")
                : torneo is { } s ? string.Create(CultureInfo.InvariantCulture, $"/torneo?id={s}#inscritos") : "/circuito-menores";
        }
        if (string.Equals(nombre, FirmaDelCorreo, StringComparison.OrdinalIgnoreCase))
        {
            var (inscripcion, quien) = Math.DivRem(Numero(consulta, "id") ?? 0, 10);
            return (inscripcion, quien) switch
            {
                ( > 0, 1 or 2) => string.Create(CultureInfo.InvariantCulture, $"/firmar-autorizaciones?pareja={inscripcion}"),
                ( > 0, 3) => string.Create(CultureInfo.InvariantCulture, $"/firmar-responsable?rol=coach-pareja&insc={inscripcion}"),
                _ => "/campeonatos",
            };
        }
        if (string.Equals(nombre, DescargaCertificado, StringComparison.OrdinalIgnoreCase))
        {
            var torneo = Numero(consulta, "id");
            var (inscripcion, quien) = Math.DivRem(Numero(consulta, "idinscripcion") ?? 0, 10);
            return (inscripcion, quien) switch
            {
                ( > 0, 1 or 2) => string.Create(CultureInfo.InvariantCulture, $"/certificado?pareja={inscripcion}") + (torneo is { } t ? string.Create(CultureInfo.InvariantCulture, $"&torneo={t}") : ""),
                ( > 0, 3) => string.Create(CultureInfo.InvariantCulture, $"/certificado-responsable?rol=coach-pareja&insc={inscripcion}"),
                _ => torneo is { } s ? string.Create(CultureInfo.InvariantCulture, $"/torneo?id={s}#inscritos") : "/campeonatos",
            };
        }
        if (string.Equals(nombre, FirmaPorCorreo, StringComparison.OrdinalIgnoreCase))
        {
            var torneo = Numero(consulta, "id");
            return Numero(consulta, "idinscripcion") is { } pareja
                ? string.Create(CultureInfo.InvariantCulture, $"/firmar-autorizaciones?pareja={pareja}") + (torneo is { } p ? string.Create(CultureInfo.InvariantCulture, $"&torneo={p}") : "")
                : torneo is { } s ? string.Create(CultureInfo.InvariantCulture, $"/torneo?id={s}#inscritos") : "/campeonatos";
        }
        if (BuscoPareja.TryGetValue(nombre, out var accion))
        {
            return Numero(consulta, "idtorneo") is not { } b ? "/circuito-menores"
                : accion.Length > 0 && Numero(consulta, "id") is { } alta ? string.Create(CultureInfo.InvariantCulture, $"/busco-pareja?id={b}&jugador={alta}&accion={accion}")
                : string.Create(CultureInfo.InvariantCulture, $"/busco-pareja?id={b}");
        }

        // «Campeonatos» ya es la página nueva (la ruta no distingue mayúsculas): solo se redirige Campeonatos.asp.
        if (Fijas.TryGetValue(nombre, out var fija) && !string.Equals(ruta.Value?.Trim('/'), fija, StringComparison.OrdinalIgnoreCase))
        {
            return "/" + fija;
        }
        if (Galerias.Contains(nombre))
        {
            return int.TryParse(consulta["id"].FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out var g) && g > 0
                ? string.Create(CultureInfo.InvariantCulture, $"/galeria?id={g}")
                : "/multimedia";
        }
        if (Alineaciones.Contains(nombre))
        {
            return int.TryParse(consulta["idtorneo"].FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out var t) && t > 0
                ? string.Create(CultureInfo.InvariantCulture, $"/alineaciones?torneo={t}")
                : "/campeonatos";
        }
        if (string.Equals(nombre, Clasificatorio, StringComparison.OrdinalIgnoreCase) && Numero(consulta, "fed") is { } elegido)
        {
            return string.Create(CultureInfo.InvariantCulture, $"/torneo?id={elegido}");
        }
        if (Fichas.TryGetValue(nombre, out var ancla))
        {
            var id = consulta[TorneoEnId(nombre) ? "id" : "idtorneo"].FirstOrDefault();   // las claves de la consulta no distinguen mayúsculas
            if (id == TorneoPrevias) { return "/" + FasesPreviasMenores.Pagina; }   // Torneos_Previo.asp lo mandaba a CEM-2021
            return int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0
                ? string.Create(CultureInfo.InvariantCulture, $"/torneo?id={n}{ancla}")
                : "/campeonatos";
        }
        return null;
    }

    /// <summary>Redirige las direcciones antiguas (solo GET y HEAD); el resto sigue su camino.</summary>
    public static IApplicationBuilder UseDireccionesAntiguas(this IApplicationBuilder app) => app.Use(async (contexto, siguiente) =>
    {
        if ((HttpMethods.IsGet(contexto.Request.Method) || HttpMethods.IsHead(contexto.Request.Method))
            && Destino(contexto.Request.Path, contexto.Request.Query, contexto.Request.Host.Host) is { } destino)
        {
            contexto.Response.Redirect(contexto.Request.PathBase + destino, EsPermanente(contexto.Request.Path));
            return;
        }
        await siguiente(contexto);
    });
}
