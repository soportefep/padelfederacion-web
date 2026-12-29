using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.RateLimiting;
using FEP.Web.Api;
using Microsoft.Extensions.Options;

namespace FEP.Web.Certificados;

/// <summary>Datos del certificado de participación (<c>CertificadoParticipacionDto</c> de FEP.Api). Lleva el DNI.</summary>
public sealed record CertificadoWeb(
    int Id, string Jugador, string? Dni, int Licencia, int IdTorneo, string Torneo, int? Temporada, string? Lugar,
    DateOnly? FechaInicio, DateOnly? FechaFin);

/// <summary>Por qué la API no da el certificado: código HTTP, su mensaje y, si lo dice, el motivo (<c>sin-firmar</c>…).</summary>
public sealed record FalloCertificado(int Estado, string Mensaje, string? Motivo);

/// <summary>
/// Inscripción cuyas autorizaciones se firman (<c>AutorizacionesInscripcionDto</c> de FEP.Api): un jugador de un equipo
/// o los dos de una pareja. <c>Estado</c>: <c>abierta</c>, <c>inscripcion-abierta</c> o <c>plazo-cerrado</c>.
/// <c>Silla</c>: la licencia que se pide es la de silla de ruedas.
/// </summary>
public sealed record AutorizacionesWeb(
    int Id, string Tipo, int IdTorneo, string Torneo, string? Equipo, DateOnly? FechaInicio, bool Menores, string Estado,
    IReadOnlyList<JugadorAutorizacionesWeb> Jugadores, bool Silla = false);

/// <summary>Jugador de la inscripción y si ya ha firmado.</summary>
public sealed record JugadorAutorizacionesWeb(string Nombre, bool Firmado);

/// <summary>Pareja inscrita, para eliminar su inscripción (<c>InscripcionParejaDto</c> de FEP.Api; sin el código).</summary>
public sealed record InscripcionParejaWeb(
    int Id, int IdTorneo, string Torneo, DateOnly? FechaInicio, DateTime? FinInscripcion, bool Abierta, IReadOnlyList<string> Jugadores,
    bool Menores = false, IReadOnlyList<CoachParejaWeb>? Coach = null, bool SinCodigo = false);

/// <summary>Coach de una pareja de menores, con su licencia de técnico (<c>CoachParejaDto</c>).</summary>
public sealed record CoachParejaWeb(int Licencia, string? Nombre);

/// <summary>Equipo inscrito, para eliminarlo (<c>InscripcionEquipoDto</c> de FEP.Api; sin el código ni el contacto).</summary>
public sealed record InscripcionEquipoWeb(
    int Id, int IdTorneo, string Torneo, DateOnly? FechaInicio, DateTime? FinInscripcion, bool Abierta, string Nombre,
    string? Genero, string? Capitan, IReadOnlyList<string> Jugadores, bool SePuedeEliminar, bool JugadoresOcultos = false);

/// <summary>Los equipos de un club en un torneo, con la clave de su preinscripción (<c>EquiposClubDto</c> de FEP.Api).</summary>
public sealed record EquiposClubWeb(
    int IdTorneo, string Torneo, string Club, DateTime? FinInscripcion, bool Abierta, IReadOnlyList<EquipoClubWeb> Equipos,
    PreinscripcionPagoWeb? Preinscripcion = null);

/// <summary>La preinscripción del club: lo que costó y si está pagada (<c>PreinscripcionPagoDto</c>).</summary>
public sealed record PreinscripcionPagoWeb(int Id, decimal? Importe, bool Pagada, bool SePuedePagar);

/// <summary>Pago con tarjeta de un torneo por equipos listo para Redsys (<c>PagoEquiposDto</c>): <c>preinscripcion</c> o <c>equipo</c>.</summary>
public sealed record PagoEquiposWeb(string Tipo, int Id, int IdTorneo, string Torneo, string Concepto, decimal Importe, PagoRedsysWeb Pago);

/// <summary>Pago de varios equipos de una federación en la Copa (<c>PagoCopaDto</c>). Sus equipos, solo con la clave.</summary>
/// <param name="Eliminados">Con la clave: los eliminados porque el pago con tarjeta no se completó.</param>
/// <param name="InscripcionAbierta">Si sigue el plazo para crear equipos (y volver a inscribir los eliminados).</param>
public sealed record PagoCopaWeb(
    int IdTorneo, string Torneo, IReadOnlyList<FederacionCopaWeb> Federaciones, FederacionCopaWeb? Federacion,
    IReadOnlyList<EquipoCopaWeb> Equipos, bool Disponible, bool ConTarjeta = true, string? Cuenta = null,
    IReadOnlyList<EquipoCopaWeb>? Eliminados = null, bool InscripcionAbierta = false);

/// <summary>Federación autonómica en la Copa (<c>FederacionCopaDto</c>).</summary>
public sealed record FederacionCopaWeb(int Id, string Nombre);

/// <summary>Equipo de una federación en la Copa (<c>EquipoCopaDto</c>).</summary>
public sealed record EquipoCopaWeb(int Id, string Nombre, string Genero, string? Categoria, decimal? Cuota, bool Pagado, bool SePuedePagar);

/// <summary>Cómo ha quedado el pago de un torneo por equipos tras volver de Redsys (<c>PagoEquiposHechoDto</c>).</summary>
/// <param name="IdFederacion">En la Copa, la federación de los equipos: «Volver a intentarlo» vuelve a su página de pago.</param>
/// <param name="Eliminados">En la Copa, los equipos eliminados porque el pago no se completó.</param>
public sealed record PagoEquiposHechoWeb(
    string Tipo, int Id, int IdTorneo, string Torneo, string Concepto, decimal Importe, bool Pagado, string? Motivo = null,
    int? IdFederacion = null, IReadOnlyList<string>? Eliminados = null);

/// <summary>Un equipo del club (<c>EquipoClubDto</c>).</summary>
public sealed record EquipoClubWeb(
    int Id, string Nombre, string? Genero, string? Capitan, IReadOnlyList<string> Jugadores, bool SePuedeCambiar,
    decimal? Cuota = null, bool Pagado = false, bool SePuedePagar = false);

/// <summary>Formulario de preinscripción de un club (<c>PreinscripcionTorneoDto</c> de FEP.Api).</summary>
public sealed record PreinscripcionTorneoWeb(
    int IdTorneo, string Torneo, DateTime? FinPreinscripcion, bool Abierta, string? Motivo, bool ClubLibre,
    IReadOnlyList<ClubPreinscribibleWeb> Clubes, IReadOnlyList<CategoriaPreinscripcionWeb> Categorias, string? Cuenta = null,
    bool SoloRenovados = false);

/// <summary>Club que se puede preinscribir, con su localidad y provincia para distinguir los que se llaman igual.</summary>
public sealed record ClubPreinscribibleWeb(
    string Id, string Nombre, string? Localidad = null, string? Provincia = null, YaPreinscritoWeb? Preinscrito = null);

/// <summary>Lo que el club ya tiene preinscrito en el torneo (<c>YaPreinscritoDto</c> de FEP.Api): se le avisa antes de hacer otra solicitud.</summary>
public sealed record YaPreinscritoWeb(int Solicitudes, int Masculinos, int Femeninos, int Mixtos);

/// <summary>Categoría en la que el club inscribe equipos, con su cuota y el máximo de equipos.</summary>
public sealed record CategoriaPreinscripcionWeb(string Clave, string Genero, string Nombre, decimal Cuota, int MaxEquipos);

/// <summary>Preinscripción que se manda a FEP.Api (<c>PreinscribirClubDto</c>), sin los ficheros.</summary>
public sealed record PreinscribirClubWeb(
    string? IdClub, string? NombreClub, string? Nombre, string? Apellidos, string? Dni, string? Telefono, string? Email,
    IReadOnlyDictionary<string, int> Equipos, bool AceptaPrivacidad, string FormaPago = "P", DateTimeOffset? Iniciada = null);

/// <summary>Preinscripción hecha (<c>PreinscripcionHechaDto</c>): con tarjeta (<c>P</c>), falta pagarla; por transferencia (<c>T</c>), ya está el justificante.</summary>
public sealed record PreinscripcionHechaWeb(
    int Id, string Club, int Equipos, decimal Importe, string UrlPago, bool EmailEnviado, string FormaPago = "P");

/// <summary>
/// Cómo está el pago de una preinscripción o de la cuota de un equipo (<c>PagoPendienteDto</c>): <c>pendiente</c>,
/// <c>en-verificacion</c> o <c>pagada</c>, y con qué se puede pagar. <c>Nombre</c> es el del club o el del equipo.
/// </summary>
public sealed record PagoPendienteWeb(
    int Id, int IdTorneo, string Torneo, string Nombre, decimal Importe, string Estado, string? Cuenta, bool ConTarjeta);

/// <summary>La Copa para mandar el Excel de posibles clasificados (<c>ExcelCopaDto</c>).</summary>
public sealed record ExcelCopaWeb(int IdTorneo, string Torneo, DateTime? FinInscripcion, bool Abierta);

/// <summary>Excel de posibles clasificados recibido y mandado a competición (<c>ExcelCopaEnviadoDto</c>).</summary>
public sealed record ExcelCopaEnviadoWeb(int IdTorneo, string Torneo, string Federacion, DateTime Enviado, bool CopiaFederacion);

/// <summary>Justificante de transferencia recibido (<c>TransferenciaHechaDto</c>).</summary>
public sealed record TransferenciaHechaWeb(int Id, int IdTorneo, string Torneo, string Nombre, decimal Importe, bool EmailEnviado);

/// <summary>
/// Equipo con sus datos para modificarlo (<c>EquipoEdicionDto</c> de FEP.Api). Solo llega con el código del equipo: lleva el
/// teléfono y el email de contacto, que nunca se guardan en la web.
/// </summary>
public sealed record EquipoEdicionWeb(
    int Id, int IdTorneo, string Torneo, string Nombre, string? Genero, DateTime? FinInscripcion, bool CapitanEsTecnico,
    CapitanEquipoWeb Capitan, string? Telefono, string? Email, string? Observaciones, IReadOnlyList<PersonaEquipoWeb> Tecnicos,
    IReadOnlyList<JugadorEquipoEdicionWeb> Jugadores, int? MinJugadores, int? MaxJugadores, SeleccionEquipoWeb? Seleccion = null,
    bool Silla = false, CopaEquipoWeb? Copa = null);

/// <summary>Capitán/a: tipo de licencia (J, T o A), licencia y nombre.</summary>
public sealed record CapitanEquipoWeb(string? TipoLicencia, int? Licencia, string? Nombre);

/// <summary>Técnico/a del equipo.</summary>
public sealed record PersonaEquipoWeb(int Licencia, string? Nombre);

/// <summary>Jugador/a del equipo.</summary>
public sealed record JugadorEquipoEdicionWeb(int Licencia, string Nombre, string? Categoria, decimal? Puntos, string? Opcion = null);

/// <summary>Cambios de un equipo (<c>ModificarEquipoDto</c> de FEP.Api).</summary>
public sealed record ModificarEquipoWeb(
    string? Codigo, string? TipoLicenciaCapitan, int? LicenciaCapitan, string? Telefono, string? Email, string? Observaciones,
    IReadOnlyList<int> Tecnicos, IReadOnlyList<int> Jugadores, bool SoloComprobar,
    IReadOnlyList<string?>? Opciones = null, IReadOnlyList<string?>? CategoriasJuego = null, string? ClubCopa = null, int? CategoriaCopa = null,
    string? NombreEquipo = null);

/// <summary>Resultado de comprobar o guardar los cambios (<c>ResultadoModificacionEquipoDto</c> de FEP.Api).</summary>
public sealed record ResultadoModificacionWeb(
    bool Guardado, bool Valido, ComprobacionPersonaWeb Capitan, IReadOnlyList<ComprobacionPersonaWeb> Tecnicos,
    IReadOnlyList<ComprobacionJugadorWeb> Jugadores, IReadOnlyList<string> Errores, IReadOnlyList<string> Avisos, bool CorreoEnviado);

/// <summary>Lo que necesita el formulario de crear un equipo (<c>FormularioEquipoNuevoDto</c> de FEP.Api).</summary>
public sealed record FormularioEquipoNuevoWeb(
    int IdTorneo, string Torneo, string Club, DateTime? FinInscripcion, bool CapitanEsTecnico, IReadOnlyList<GeneroEquipoWeb> Generos,
    SeleccionEquipoWeb? Seleccion = null, bool Silla = false, CopaEquipoWeb? Copa = null);

/// <summary>
/// Un género del torneo (M, F o X) con su mínimo y su máximo de jugadores, cuántos equipos preinscribió el club y cuántos ha
/// creado ya (<c>null</c> si no hay límite).
/// </summary>
public sealed record GeneroEquipoWeb(
    string Genero, string Nombre, int? MinJugadores, int? MaxJugadores, int? Preinscritos = null, int? Creados = null)
{
    /// <summary>El club ya ha creado todos los que preinscribió.</summary>
    public bool Completo => Preinscritos is { } p && Creados >= p;
}

/// <summary>Equipo nuevo (<c>CrearEquipoDto</c> de FEP.Api), con la clave del club.</summary>
public sealed record CrearEquipoWeb(
    string? Clave, string? Genero, string? TipoLicenciaCapitan, int? LicenciaCapitan, string? Telefono, string? Email,
    string? Observaciones, IReadOnlyList<int> Tecnicos, IReadOnlyList<int> Jugadores, bool SoloComprobar,
    IReadOnlyList<string?>? Opciones = null, IReadOnlyList<string?>? CategoriasJuego = null, string? ClubCopa = null, int? CategoriaCopa = null,
    string? NombreEquipo = null);

/// <summary>Resultado de comprobar o crear un equipo: si se ha creado, su número, su nombre y su código.</summary>
public sealed record ResultadoCreacionWeb(int? Id, string? Nombre, string? Codigo, ResultadoModificacionWeb Comprobacion, decimal? Cuota = null);

/// <summary>Una licencia comprobada (capitán/a o técnico/a): su nombre o por qué no vale.</summary>
public sealed record ComprobacionPersonaWeb(int? Licencia, string? Nombre, string? Error);

/// <summary>Un jugador/a comprobado: nombre, categoría, puntos o por qué no puede jugar en el equipo.</summary>
public sealed record ComprobacionJugadorWeb(int Licencia, string? Nombre, string? Categoria, decimal? Puntos, string? Error, bool Nuevo);

/// <summary>Plazo para elegir quién puntúa en los equipos de un torneo (<c>PlazoPuntuaDto</c> de FEP.Api).</summary>
public sealed record PlazoPuntuaWeb(int IdTorneo, DateTimeOffset? FechaLimite, bool Abierto);

/// <summary>Jugadores/as de un equipo y quiénes puntúan (<c>PuntuaEquipoDto</c> de FEP.Api). Solo llega con el código del equipo.</summary>
public sealed record PuntuaEquipoWeb(
    int IdEquipo, int IdTorneo, string Torneo, string Equipo, DateTimeOffset? FechaLimite, bool Abierto, bool Modificable, int Requeridos,
    IReadOnlyList<JugadorPuntuaWeb> Jugadores);

/// <summary>Jugador/a del equipo: si puntúa y si se puede cambiar (si no, lo fija la configuración del equipo).</summary>
public sealed record JugadorPuntuaWeb(int Licencia, string Nombre, decimal Puntos, bool Puntua, bool Variable);

/// <summary>Partidos de un equipo con su alineación (<c>AlineacionesEquipoDto</c> de FEP.Api). Solo llega con el código del equipo.</summary>
public sealed record AlineacionesEquipoWeb(
    int Id, int IdTorneo, string Torneo, string Nombre, string? Capitan, int MinutosAntes,
    IReadOnlyList<JugadorAlineacionWeb> Jugadores, IReadOnlyList<EliminatoriaEquipoWeb> Eliminatorias);

/// <summary>Jugador/a que se puede alinear (si ha firmado sus autorizaciones). La edad solo llega en veteranos.</summary>
public sealed record JugadorAlineacionWeb(int Licencia, string Nombre, string? Categoria, decimal Puntos, int? Edad, bool Firmado, string? Genero = null);

/// <summary>Eliminatoria del equipo: rival, hora, hora tope y estado (abierta, cerrada, ronda-anterior, jugada o no-disponible).</summary>
public sealed record EliminatoriaEquipoWeb(
    string Clave, string Cuadro, string Ronda, string? Rival, DateTimeOffset? Horario, string? Lugar, string? Pista,
    DateTimeOffset? Tope, string Estado, IReadOnlyList<ParejaAlineacionWeb> Parejas, string? CapitanRival = null)
{
    public bool Abierta => Estado == "abierta";
}

/// <summary>Pareja de un partido de la eliminatoria y lo que pide ese partido (edades o categoría).</summary>
public sealed record ParejaAlineacionWeb(int Partido, int? Licencia1, int? Licencia2, string? Requisito, int? EdadMinima = null, string? Genero = null);

/// <summary>Alineación que se manda a FEP.Api (<c>GuardarAlineacionDto</c>).</summary>
public sealed record GuardarAlineacionWeb(string? Codigo, string? Clave, IReadOnlyList<ParejaElegidaWeb> Parejas, bool SoloComprobar);

/// <summary>Los dos jugadores/as de un partido.</summary>
public sealed record ParejaElegidaWeb(int? Licencia1, int? Licencia2);

/// <summary>Resultado de comprobar o guardar una alineación (<c>ResultadoAlineacionDto</c>).</summary>
public sealed record ResultadoAlineacionWeb(
    bool Guardado, bool Valido, IReadOnlyList<string> Errores, IReadOnlyList<string> Avisos, bool CorreoEnviado = false);

/// <summary>Clubes preinscritos en un torneo por equipos (<c>ClubesPreinscritosDto</c> de FEP.Api).</summary>
public sealed record ClubesPreinscritosWeb(int IdTorneo, string Torneo, string? Modalidad, bool PorFederacion, IReadOnlyList<ClubPreinscritoWeb> Clubes);

/// <summary>
/// Una solicitud de un club (puede tener varias): nombre, comunidad, fecha, equipos, si ya tiene el código para crearlos y su
/// estado (<c>codigo-enviado</c>, <c>en-verificacion</c> o <c>sin-finalizar</c>).
/// </summary>
public sealed record ClubPreinscritoWeb(
    string Nombre, string? Comunidad, DateOnly? Fecha, int EquiposMasculinos, int EquiposFemeninos, int EquiposMixtos, bool CodigoEnviado,
    string? Estado = null)
{
    /// <summary>El club no llegó a pagar: solo se enseña; para participar tiene que hacer otra.</summary>
    public bool SinFinalizar => Estado == "sin-finalizar";
}

/// <summary>Firma de las autorizaciones (<c>FirmaAutorizacionesDto</c> de FEP.Api).</summary>
public sealed record FirmaWeb(int? Licencia, string? Clave, bool AceptaLopd, bool? AceptaImagenes, string? Tutor, string? DniTutor);

/// <summary>
/// Certificados de participación desde FEP.Api (<c>POST /api/v1/competicion/certificados/equipos/{id}</c> y
/// <c>…/parejas/{id}</c>), desde el
/// servidor de la web: el navegador nunca habla con la API. Manda la IP del visitante en <c>X-Forwarded-For</c>.
/// </summary>
/// <summary>
/// Formulario de inscripción de una pareja (<c>FormularioInscripcionParejaDto</c> de FEP.Api). <c>Motivo</c> si no está
/// abierta: <c>cerrada</c>, <c>web-actual</c> o <c>sin-pago</c>.
/// </summary>
public sealed record FormularioInscripcionWeb(
    int IdTorneo, string Torneo, DateTime? FinInscripcion, bool Abierta, string? Motivo, bool SoloUnJugador, int MaxObservaciones,
    int? AnioMin, int? AnioMax, string? Informacion, string? Condiciones, IReadOnlyList<CuotaInscripcionWeb> Cuotas,
    bool Veteranos = false, bool Menores = false, IReadOnlyList<FederacionInscribeWeb>? Federaciones = null, bool Silla = false)
{
    /// <summary>
    /// No se paga aquí y la inscripción queda hecha al mandarla: silla, como en la web actual, aunque haya cuota; y los torneos
    /// con todas las categorías de 0 €.
    /// </summary>
    public bool SinPago => Silla || (Cuotas.Count > 0 && Cuotas.All(c => c.Cuota == 0));

    /// <summary>De qué comunidad o provincia hay que ser, para saberlo antes de rellenar nada.</summary>
    public IReadOnlyList<string> Requisitos => Competicion.RequisitoTerritorio.Lineas(Cuotas.Select(c =>
        new Competicion.RequisitoTerritorio(c.Nombre, c.ComunidadResidencia, c.ComunidadClub, c.ProvinciaResidencia, c.ProvinciaClub)));

    /// <summary>Copa por parejas: inscribe la federación, con su clave en el torneo.</summary>
    public bool PorFederacion => Federaciones is { Count: > 0 };

    /// <summary>Se elige la categoría de edad: veteranos y menores.</summary>
    public bool PorEdad => Veteranos || Menores;

    /// <summary>Categorías de edad de un torneo de veteranos o de menores, con los años de nacimiento que admiten entre todos sus géneros.</summary>
    public IReadOnlyList<CategoriaEdadWeb> Edades =>
        [.. Cuotas.Where(c => !string.IsNullOrWhiteSpace(c.Categoria)).GroupBy(c => c.Categoria!, StringComparer.OrdinalIgnoreCase)
            .Select(g => new CategoriaEdadWeb(g.Key, FEP.Web.Competicion.DatosTorneo.NombreEdad(g.Key) ?? FEP.Web.Rankings.SeccionesRanking.TextoDeCategoria(g.Key.ToUpperInvariant()),
                g.Any(c => c.AnioMin is null) ? null : g.Min(c => c.AnioMin), g.Any(c => c.AnioMax is null) ? null : g.Max(c => c.AnioMax),
                string.Join(' ', g.Select(c => FormattableString.Invariant($"{c.Genero}:{c.AnioMin}:{c.AnioMax}")))))];
}

/// <summary>Federación que puede inscribir en una Copa por parejas (<c>FederacionCopaDto</c>).</summary>
public sealed record FederacionInscribeWeb(int Id, string Nombre);

/// <summary>
/// Categoría de edad que se puede elegir: su clave («Cat40»), cómo se lee («+40»), sus años de nacimiento y, para filtrarla en
/// el navegador, los de cada género que tiene («M:1920:1986 F:1920:1986»).
/// </summary>
public sealed record CategoriaEdadWeb(string Clave, string Nombre, int? AnioMin, int? AnioMax, string Rangos);

/// <summary>Cuota por jugador/a de un género; en veteranos, de una categoría de edad y un género.</summary>
public sealed record CuotaInscripcionWeb(string Genero, string Nombre, decimal Cuota, string? Categoria = null, int? AnioMin = null, int? AnioMax = null,
    string? ComunidadResidencia = null, string? ComunidadClub = null, string? ProvinciaResidencia = null, string? ProvinciaClub = null);

/// <summary>Jugador/a que se inscribe (<c>JugadorAltaDto</c>).</summary>
public sealed record JugadorAltaWeb(int? Licencia, string? Dni, DateOnly? FechaNacimiento, string? Movil, string? Email, int? ClasificacionFuncional = null);

/// <summary>Inscripción que se manda a FEP.Api (<c>InscribirParejaDto</c>).</summary>
public sealed record InscribirParejaWeb(JugadorAltaWeb Jugador1, JugadorAltaWeb? Jugador2, int? LicenciaCoach, string? Observaciones, bool AceptaPrivacidad,
    string? Categoria = null, bool? AceptaReubicacion = null, int? IdFederacion = null, string? ClaveFederacion = null);

/// <summary>
/// Inscripción guardada (<c>InscripcionParejaCreadaDto</c>): pendiente de pago o, sin <c>Pago</c>, ya hecha (silla o 0 €, que no
/// llevan código).
/// </summary>
/// <param name="Resguardo">Sin pago: si se ha mandado el resguardo por email; <c>null</c> si la API aún no lo dice.</param>
public sealed record InscripcionCreadaWeb(
    int IdInscripcion, int IdTorneo, string Torneo, string Categoria, IReadOnlyList<string> Jugadores, decimal Importe, PagoRedsysWeb? Pago,
    bool AvisoPago = false, bool? Resguardo = null);

/// <summary>
/// Pareja que está en la lista y aún no ha pagado (<c>InscripcionPendienteDto</c>): de un TyC Premium de menores o, con
/// <c>Federacion</c>, de la Copa por parejas (la federación que la ha inscrito).
/// </summary>
public sealed record InscripcionPendienteWeb(
    int IdInscripcion, string Categoria, IReadOnlyList<string> Jugadores, string? Plaza, decimal Importe, bool Llamar, string? Federacion = null)
{
    /// <summary>«Plaza: TYC» o «La inscribe Federación…»; vacío si no se sabe.</summary>
    public string Origen => !string.IsNullOrWhiteSpace(Federacion) ? $" · La inscribe: {Federacion.Trim()}" : Plaza is { } plaza ? $" · Plaza: {plaza}" : "";
}

/// <summary>Formulario que se manda por POST a Redsys (<c>PagoRedsysDto</c>).</summary>
public sealed record PagoRedsysWeb(string Url, string VersionFirma, string Parametros, string Firma);

/// <summary>Estado del pago tras volver de Redsys (<c>PagoInscripcionParejaDto</c>).</summary>
public sealed record PagoInscripcionWeb(
    int IdInscripcion, int IdTorneo, string Torneo, bool Pagada, string? Codigo, IReadOnlyList<string> Jugadores, string? Categoria, decimal? Importe,
    bool ConEmail = true, bool CobradaSinContar = false, bool PorPagar = false);

/// <summary>Formulario de un torneo inclusivo (<c>FormularioInclusivoDto</c>).</summary>
public sealed record FormularioInclusivoWeb(int IdTorneo, string Torneo, DateTime? FinInscripcion, bool Abierta, string? Motivo, string? Informacion,
    string? Condiciones, IReadOnlyList<ComunidadInclusivoWeb> Comunidades);

/// <summary>Comunidad autónoma (<c>ComunidadInclusivoDto</c>).</summary>
public sealed record ComunidadInclusivoWeb(int Id, string Nombre);

/// <summary>Persona que se inscribe en un torneo inclusivo (<c>InscribirInclusivoDto</c>).</summary>
public sealed record InscribirInclusivoWeb(string? Tipo, int? Licencia, string? Dni, DateOnly? FechaNacimiento, string? Nombre, string? Apellido1,
    string? Apellido2, string? Genero, int? IdComunidad, string? Movil, string? Email, bool AceptaPrivacidad);

/// <summary>Inscripción hecha en un torneo inclusivo (<c>InscripcionInclusivaDto</c>).</summary>
public sealed record InscripcionInclusivaWeb(int IdInscripcion, int IdTorneo, string Torneo, string Jugador, bool LicenciaNueva, bool Resguardo);

/// <summary>De quién es una licencia, al escribirla en el formulario (<c>NombreLicenciaDto</c>).</summary>
public sealed record NombreLicenciaWeb(bool Renovada, string? Nombre, string? Genero = null, int? Anio = null)
{
    /// <summary>« para 2027»: el año de la licencia que hace falta, el del torneo.</summary>
    public string ParaAnio => Anio is { } a ? FormattableString.Invariant($" para {a}") : "";
}

/// <summary>Opción de una lista del formulario de certificados (<c>OpcionCertificadoDto</c>).</summary>
public sealed record OpcionCertificadoWeb(string Clave, string Texto);

/// <summary>Formulario de solicitud de certificados (<c>FormularioCertificadosDto</c> de FEP.Api).</summary>
public sealed record FormularioCertificadosWeb(
    IReadOnlyList<OpcionCertificadoWeb> Tipos, IReadOnlyList<OpcionCertificadoWeb> Solicitantes, IReadOnlyList<int> Anios,
    decimal ImporteFederado, decimal ImporteNoFederado, bool Disponible);

/// <summary>Solicitud de un certificado que se manda a FEP.Api (<c>SolicitarCertificadoDto</c>).</summary>
public sealed record SolicitarCertificadoWeb(
    string? TipoCertificado, IReadOnlyList<int>? Anios, bool HistorialCompleto, DateOnly? FechaRanking, string? Detalles,
    string? TipoSolicitante, int? Licencia, string? IdClub, string? DniTutor, string? Tutor, string? Movil, string? Email);

/// <summary>Solicitud guardada, pendiente de pago (<c>CertificadoSolicitadoDto</c>).</summary>
public sealed record CertificadoSolicitadoWeb(int Id, string Solicitante, decimal Importe, bool Federado, PagoRedsysWeb Pago);

/// <summary>Estado del pago de un certificado tras volver de Redsys (<c>PagoCertificadoDto</c>).</summary>
public sealed record PagoCertificadoWeb(int Id, bool Pagado, string TipoCertificado, string Solicitante, decimal Importe);

/// <summary>Club encontrado por su nombre (de <c>ClubResumenDto</c>).</summary>
public sealed record ClubBuscadoWeb(string IdClub, string Nombre, string? Localidad, string? Provincia);

public sealed class ClienteCertificados(HttpClient http)
{
    private const string RutaCertificados = "api/v1/licencias/certificados";
    private const string RutaPagosEquipos = "api/v1/competicion/equipos/pagos";

    /// <summary>Formulario de solicitud de certificados (tipos, años y precios). Lanza si la API falla.</summary>
    public async Task<FormularioCertificadosWeb> FormularioCertificadosAsync(CancellationToken ct) =>
        await http.GetFromJsonAsync<FormularioCertificadosWeb>(new Uri(RutaCertificados + "/formulario", UriKind.Relative), Json, ct).ConfigureAwait(false)
        ?? throw new HttpRequestException("La API devolvió una respuesta vacía.");

    /// <summary>Comprueba y guarda la solicitud (pendiente de pago) y da el pago de Redsys, o por qué no.</summary>
    public Task<(CertificadoSolicitadoWeb? Datos, FalloCertificado? Fallo)> SolicitarCertificadoAsync(SolicitarCertificadoWeb solicitud, string ip, CancellationToken ct) =>
        PedirAsync<CertificadoSolicitadoWeb>(RutaCertificados, JsonContent.Create(solicitud, options: Json), ip, ct, "Ahora mismo no se puede pedir el certificado.");

    /// <summary>Copa por parejas: prepara el pago de una pareja que inscribió su federación, con el código del email, o por qué no.</summary>
    public Task<(InscripcionCreadaWeb? Datos, FalloCertificado? Fallo)> PagarConCodigoAsync(int idTorneo, string codigo, string ip, CancellationToken ct) =>
        PedirAsync<InscripcionCreadaWeb>(string.Create(CultureInfo.InvariantCulture, $"{RutaAlta}torneos/{idTorneo}/pago"),
            JsonContent.Create(new { codigo }, options: Json), ip, ct, "Ahora mismo no se puede pagar la inscripción.");

    /// <summary>Confirma la respuesta firmada de Redsys de la vuelta del pago de un certificado, o por qué no vale.</summary>
    public Task<(PagoCertificadoWeb? Datos, FalloCertificado? Fallo)> ConfirmarPagoCertificadoAsync(
        string? versionFirma, string? parametros, string? firma, string ip, CancellationToken ct) =>
        PedirAsync<PagoCertificadoWeb>(RutaCertificados + "/pago/confirmacion", JsonContent.Create(new { versionFirma, parametros, firma }, options: Json), ip, ct,
            "Ahora mismo no se puede comprobar el pago.");

    /// <summary>
    /// Prepara con un pedido nuevo el pago con tarjeta de la preinscripción de un club (<paramref name="tipo"/>
    /// <c>preinscripcion</c>) o de la cuota de un equipo (<c>equipo</c>), o por qué no.
    /// </summary>
    public Task<(PagoEquiposWeb? Datos, FalloCertificado? Fallo)> PagarEquiposAsync(string tipo, int id, string ip, CancellationToken ct) =>
        PedirAsync<PagoEquiposWeb>(string.Create(CultureInfo.InvariantCulture, $"{RutaPagosEquipos}/{(tipo == "equipo" ? "equipos" : "preinscripciones")}/{id}"),
            JsonContent.Create(new { }, options: Json), ip, ct, "Ahora mismo no se puede pagar con tarjeta.");

    /// <summary>
    /// Federaciones con equipos en la Copa y la elegida, sin sus equipos (solo con la clave: <see cref="CopaFederacionAsync"/>);
    /// <c>null</c> si el torneo no existe o no es de la Copa. Lanza si la API falla.
    /// </summary>
    public async Task<PagoCopaWeb?> CopaAsync(int idTorneo, int? federacion, CancellationToken ct)
    {
        var ruta = string.Create(CultureInfo.InvariantCulture, $"{RutaPagosEquipos}/copa/{idTorneo}{(federacion is > 0 ? "?federacion=" + federacion.Value.ToString(CultureInfo.InvariantCulture) : "")}");
        using var respuesta = await http.GetAsync(new Uri(ruta, UriKind.Relative), ct).ConfigureAwait(false);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<PagoCopaWeb>(Json, ct).ConfigureAwait(false);
    }

    /// <summary>Con la clave de la federación, sus equipos de la Copa, si están pagados y los eliminados; o por qué no.</summary>
    public Task<(PagoCopaWeb? Datos, FalloCertificado? Fallo)> CopaFederacionAsync(int idTorneo, int federacion, string? clave, string ip, CancellationToken ct) =>
        PedirAsync<PagoCopaWeb>(string.Create(CultureInfo.InvariantCulture, $"{RutaPagosEquipos}/copa/{idTorneo}/federacion"),
            JsonContent.Create(new { idFederacion = federacion, clave }, options: Json), ip, ct, "Ahora mismo no se pueden cargar los equipos.");

    /// <summary>Prepara con un pedido nuevo el pago de los equipos marcados de una federación en la Copa (con su clave), o por qué no.</summary>
    public Task<(PagoEquiposWeb? Datos, FalloCertificado? Fallo)> PagarCopaAsync(int idTorneo, int federacion, IReadOnlyList<int> equipos, string? clave, string ip, CancellationToken ct) =>
        PedirAsync<PagoEquiposWeb>(string.Create(CultureInfo.InvariantCulture, $"{RutaPagosEquipos}/copa/{idTorneo}"),
            JsonContent.Create(new { idFederacion = federacion, equipos, clave }, options: Json), ip, ct, "Ahora mismo no se puede pagar con tarjeta.");

    /// <summary>Confirma la respuesta firmada de Redsys de la vuelta del pago de un torneo por equipos, o por qué no vale.</summary>
    public Task<(PagoEquiposHechoWeb? Datos, FalloCertificado? Fallo)> ConfirmarPagoEquiposAsync(
        string? versionFirma, string? parametros, string? firma, string ip, CancellationToken ct) =>
        PedirAsync<PagoEquiposHechoWeb>(RutaPagosEquipos + "/confirmacion", JsonContent.Create(new { versionFirma, parametros, firma }, options: Json), ip, ct,
            "Ahora mismo no se puede comprobar el pago.");

    /// <summary>Clubes cuyo nombre contiene el texto (hasta 30). Lanza si la API falla.</summary>
    public async Task<IReadOnlyList<ClubBuscadoWeb>> BuscarClubesAsync(string texto, CancellationToken ct)
    {
        var pagina = await http.GetFromJsonAsync<PaginaClubes>(
            new Uri("api/v1/clubes?limite=30&texto=" + Uri.EscapeDataString(texto), UriKind.Relative), Json, ct).ConfigureAwait(false);
        return pagina?.Items ?? [];
    }

    private sealed record PaginaClubes(IReadOnlyList<ClubBuscadoWeb>? Items);

    private static readonly JsonSerializerOptions Json = JsonApi.Opciones;

    /// <summary>Los datos con la clave personal, o por qué no. Lanza si la API no responde o falla (5xx salvo 503).</summary>
    public Task<(CertificadoWeb? Datos, FalloCertificado? Fallo)> EquiposAsync(int id, string? clave, string ip, CancellationToken ct) =>
        PedirAsync(string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/certificados/equipos/{id}"), JsonContent.Create(new { clave }, options: Json), ip, ct);

    /// <summary>
    /// Los datos del jugador de la pareja <paramref name="id"/> con esa licencia y su clave personal, o por qué no. Lanza si
    /// la API no responde o falla (5xx salvo 503).
    /// </summary>
    public Task<(CertificadoWeb? Datos, FalloCertificado? Fallo)> ParejasAsync(int id, int? licencia, string? clave, string ip, CancellationToken ct) =>
        PedirAsync<CertificadoWeb>(string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/certificados/parejas/{id}"), JsonContent.Create(new { licencia, clave }, options: Json), ip, ct);

    /// <summary>
    /// La inscripción (jugador de un equipo o pareja) cuyas autorizaciones se firman; <c>null</c> si no existe. Lanza si la
    /// API no responde o falla.
    /// </summary>
    public async Task<AutorizacionesWeb?> AutorizacionesAsync(bool pareja, int id, CancellationToken ct)
    {
        using var respuesta = await http.GetAsync(new Uri(Ruta(pareja, id), UriKind.Relative), ct).ConfigureAwait(false);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<AutorizacionesWeb>(Json, ct).ConfigureAwait(false);
    }

    /// <summary>Firma las autorizaciones con la clave personal; la inscripción ya firmada, o por qué no. Lanza si la API falla.</summary>
    public Task<(AutorizacionesWeb? Datos, FalloCertificado? Fallo)> FirmarAsync(bool pareja, int id, FirmaWeb firma, string ip, CancellationToken ct) =>
        PedirAsync<AutorizacionesWeb>(Ruta(pareja, id), JsonContent.Create(firma, options: Json), ip, ct, "No se han podido firmar las autorizaciones.");

    /// <summary>Pide que se mande la clave personal al email de la licencia: a qué email (oculto en parte), o por qué no.</summary>
    public async Task<(string? Email, FalloCertificado? Fallo)> SolicitarClaveAsync(int? licencia, string? tipo, string? dni, DateOnly? fechaNacimiento,
        string ip, CancellationToken ct)
    {
        var (datos, fallo) = await PedirAsync<JsonElement>("api/v1/licencias/clave-personal",
            JsonContent.Create(new { licencia, tipo, dni, fechaNacimiento }, options: Json), ip, ct, "Ahora mismo no podemos mandarte la clave.").ConfigureAwait(false);
        return (fallo is null && datos.TryGetProperty("email", out var e) ? e.GetString() : null, fallo);
    }

    /// <summary>La pareja inscrita; <c>null</c> si no existe o ya se eliminó. Lanza si la API no responde o falla.</summary>
    public async Task<InscripcionParejaWeb?> ParejaInscritaAsync(int id, CancellationToken ct)
    {
        using var respuesta = await http.GetAsync(new Uri(RutaPareja(id), UriKind.Relative), ct).ConfigureAwait(false);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<InscripcionParejaWeb>(Json, ct).ConfigureAwait(false);
    }

    /// <summary>Elimina la inscripción de la pareja con su código de inscripción; <c>null</c> si se ha eliminado, o por qué no.</summary>
    public async Task<FalloCertificado?> EliminarInscripcionAsync(int id, string? codigo, string ip, CancellationToken ct) =>
        (await PedirAsync<JsonElement>(RutaPareja(id) + "/eliminar", JsonContent.Create(new { codigo }, options: Json), ip, ct,
            "Ahora mismo no se puede eliminar la inscripción.").ConfigureAwait(false)).Fallo;

    /// <summary>Menores: cambia los coach de la pareja con su código (sin licencia, se quita); <c>null</c> si se ha cambiado, o por qué no.</summary>
    public async Task<FalloCertificado?> CambiarCoachAsync(int id, string? codigo, int? coach, int? coach2, string ip, CancellationToken ct) =>
        (await PedirAsync<JsonElement>(RutaPareja(id) + "/coach", JsonContent.Create(new { codigo, coach, coach2 }, options: Json), ip, ct,
            "Ahora mismo no se puede cambiar el coach.").ConfigureAwait(false)).Fallo;

    /// <summary>El equipo inscrito; <c>null</c> si no existe o ya se eliminó. Lanza si la API no responde o falla.</summary>
    public async Task<InscripcionEquipoWeb?> EquipoInscritoAsync(int id, CancellationToken ct)
    {
        using var respuesta = await http.GetAsync(new Uri(RutaEquipo(id), UriKind.Relative), ct).ConfigureAwait(false);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<InscripcionEquipoWeb>(Json, ct).ConfigureAwait(false);
    }

    /// <summary>Elimina el equipo con su código de equipo; <c>null</c> si se ha eliminado, o por qué no.</summary>
    public async Task<FalloCertificado?> EliminarEquipoAsync(int id, string? codigo, string ip, CancellationToken ct) =>
        (await PedirAsync<JsonElement>(RutaEquipo(id) + "/eliminar", JsonContent.Create(new { codigo }, options: Json), ip, ct,
            "Ahora mismo no se puede eliminar el equipo.").ConfigureAwait(false)).Fallo;

    /// <summary>Los datos del equipo para modificarlo con su código, o por qué no. Lanza si la API no responde o falla.</summary>
    public Task<(EquipoEdicionWeb? Datos, FalloCertificado? Fallo)> EdicionEquipoAsync(int id, string? codigo, string ip, CancellationToken ct) =>
        PedirAsync<EquipoEdicionWeb>(RutaEquipo(id) + "/edicion", JsonContent.Create(new { codigo }, options: Json), ip, ct,
            "Ahora mismo no se puede modificar el equipo.");

    /// <summary>Con la clave del club, lo que necesita el formulario de crear un equipo, o por qué no. Lanza si la API no responde o falla.</summary>
    public Task<(FormularioEquipoNuevoWeb? Datos, FalloCertificado? Fallo)> FormularioEquipoNuevoAsync(int idTorneo, string? clave, string ip, CancellationToken ct) =>
        PedirAsync<FormularioEquipoNuevoWeb>(RutaEquipoNuevo(idTorneo) + "/formulario", JsonContent.Create(new { clave }, options: Json), ip, ct,
            "Ahora mismo no se puede crear el equipo.");

    /// <summary>Comprueba (y, si no es solo comprobar y todo vale, crea) un equipo nuevo, o por qué no.</summary>
    public Task<(ResultadoCreacionWeb? Datos, FalloCertificado? Fallo)> CrearEquipoAsync(int idTorneo, CrearEquipoWeb equipo, string ip, CancellationToken ct) =>
        PedirAsync<ResultadoCreacionWeb>(RutaEquipoNuevo(idTorneo), JsonContent.Create(equipo, options: Json), ip, ct,
            "Ahora mismo no se puede crear el equipo.");

    private static string RutaEquipoNuevo(int idTorneo) =>
        string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/inscripciones/equipos/nuevo/{idTorneo}");

    /// <summary>Comprueba (y, si no es solo comprobar y todo vale, guarda) los cambios del equipo, o por qué no.</summary>
    public Task<(ResultadoModificacionWeb? Datos, FalloCertificado? Fallo)> ModificarEquipoAsync(
        int id, ModificarEquipoWeb cambios, string ip, CancellationToken ct) =>
        PedirAsync<ResultadoModificacionWeb>(RutaEquipo(id) + "/modificar", JsonContent.Create(cambios, options: Json), ip, ct,
            "Ahora mismo no se puede modificar el equipo.");

    /// <summary>Los partidos del equipo con su alineación, con su código, o por qué no. Lanza si la API no responde o falla.</summary>
    public Task<(AlineacionesEquipoWeb? Datos, FalloCertificado? Fallo)> AlineacionesAsync(int id, string? codigo, string ip, CancellationToken ct) =>
        PedirAsync<AlineacionesEquipoWeb>(RutaEquipo(id) + "/alineaciones", JsonContent.Create(new { codigo }, options: Json), ip, ct,
            "Ahora mismo no se pueden ver las alineaciones.");

    /// <summary>Comprueba (y, si no es solo comprobar y todo vale, guarda) la alineación de una eliminatoria, o por qué no.</summary>
    public Task<(ResultadoAlineacionWeb? Datos, FalloCertificado? Fallo)> GuardarAlineacionAsync(
        int id, GuardarAlineacionWeb alineacion, string ip, CancellationToken ct) =>
        PedirAsync<ResultadoAlineacionWeb>(RutaEquipo(id) + "/alineaciones/guardar", JsonContent.Create(alineacion, options: Json), ip, ct,
            "Ahora mismo no se puede guardar la alineación.");

    /// <summary>Hasta cuándo se puede elegir quién puntúa en un torneo; <c>null</c> si no existe. Lanza si la API no responde o falla.</summary>
    public async Task<PlazoPuntuaWeb?> PlazoPuntuaAsync(int idTorneo, CancellationToken ct)
    {
        using var respuesta = await http.GetAsync(new Uri(string.Create(CultureInfo.InvariantCulture, $"{RutaPuntua}/torneo/{idTorneo}"), UriKind.Relative), ct).ConfigureAwait(false);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<PlazoPuntuaWeb>(Json, ct).ConfigureAwait(false);
    }

    /// <summary>Los jugadores/as del equipo y quiénes puntúan, con su código, o por qué no. Lanza si la API no responde o falla.</summary>
    public Task<(PuntuaEquipoWeb? Datos, FalloCertificado? Fallo)> PuntuaEquipoAsync(int id, string? codigo, string ip, CancellationToken ct) =>
        PedirAsync<PuntuaEquipoWeb>(string.Create(CultureInfo.InvariantCulture, $"{RutaPuntua}/{id}"), JsonContent.Create(new { codigo }, options: Json), ip, ct,
            "Ahora mismo no se puede ver quién puntúa.");

    /// <summary>Guarda quién puntúa (de los que se pueden cambiar) y devuelve cómo queda, o por qué no.</summary>
    public Task<(PuntuaEquipoWeb? Datos, FalloCertificado? Fallo)> GuardarPuntuaAsync(
        int id, string? codigo, IReadOnlyList<int> licencias, string ip, CancellationToken ct) =>
        PedirAsync<PuntuaEquipoWeb>(string.Create(CultureInfo.InvariantCulture, $"{RutaPuntua}/{id}/guardar"),
            JsonContent.Create(new { codigo, licencias }, options: Json), ip, ct, "Ahora mismo no se puede guardar quién puntúa.");

    private const string RutaPuntua = "api/v1/competicion/equipos/puntua";

    /// <summary>El formulario de preinscripción de un club; <c>null</c> si el torneo no existe o no es por clubes. Lanza si la API falla.</summary>
    public async Task<PreinscripcionTorneoWeb?> PreinscripcionAsync(int idTorneo, CancellationToken ct)
    {
        using var respuesta = await http.GetAsync(new Uri(string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/torneos/{idTorneo}/preinscripcion"), UriKind.Relative), ct).ConfigureAwait(false);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<PreinscripcionTorneoWeb>(Json, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Cómo está el pago de una preinscripción; <c>null</c> si no existe o no tiene importe. Lanza si la API falla.
    /// </summary>
    public Task<PagoPendienteWeb?> PreinscripcionPendienteAsync(int id, CancellationToken ct) => PendienteAsync("preinscripciones", id, ct);

    /// <summary>Cómo está el pago de la cuota de un equipo; <c>null</c> si no existe o no tiene cuota. Lanza si la API falla.</summary>
    public Task<PagoPendienteWeb?> EquipoPendienteAsync(int id, CancellationToken ct) => PendienteAsync("equipos", id, ct);

    private async Task<PagoPendienteWeb?> PendienteAsync(string que, int id, CancellationToken ct)
    {
        using var respuesta = await http.GetAsync(
            new Uri(string.Create(CultureInfo.InvariantCulture, $"{RutaPagosEquipos}/{que}/{id}"), UriKind.Relative), ct).ConfigureAwait(false);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<PagoPendienteWeb>(Json, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Termina por transferencia una preinscripción sin pagar, con el DNI del responsable y el justificante, o por qué no.
    /// Lanza si la API no responde.
    /// </summary>
    public Task<(TransferenciaHechaWeb? Datos, FalloCertificado? Fallo)> TransferenciaPreinscripcionAsync(
        int id, string? dni, byte[] justificante, string? nombreArchivo, string ip, CancellationToken ct) =>
        MandarJustificanteAsync($"preinscripciones/{id.ToString(CultureInfo.InvariantCulture)}", [("dni", dni)], justificante, nombreArchivo, ip, ct);

    /// <summary>Paga por transferencia la cuota de un equipo, con su código y el justificante, o por qué no. Lanza si la API no responde.</summary>
    public Task<(TransferenciaHechaWeb? Datos, FalloCertificado? Fallo)> TransferenciaEquipoAsync(
        int id, string? codigo, byte[] justificante, string? nombreArchivo, string ip, CancellationToken ct) =>
        MandarJustificanteAsync($"equipos/{id.ToString(CultureInfo.InvariantCulture)}", [("codigo", codigo)], justificante, nombreArchivo, ip, ct);

    /// <summary>
    /// Paga por transferencia los equipos marcados de una federación en la Copa, con la clave de la federación y un
    /// justificante, o por qué no. Lanza si la API no responde.
    /// </summary>
    public Task<(TransferenciaHechaWeb? Datos, FalloCertificado? Fallo)> TransferenciaCopaAsync(
        int idTorneo, int federacion, IReadOnlyList<int> equipos, string? clave, byte[] justificante, string? nombreArchivo, string ip, CancellationToken ct) =>
        MandarJustificanteAsync($"copa/{idTorneo.ToString(CultureInfo.InvariantCulture)}",
            [("federacion", federacion.ToString(CultureInfo.InvariantCulture)), ("clave", clave), .. equipos.Select(e => ("equipos", (string?)e.ToString(CultureInfo.InvariantCulture)))],
            justificante, nombreArchivo, ip, ct);

    /// <summary>La Copa para mandar el Excel; <c>null</c> si no existe o no es de la Copa. Lanza si la API falla.</summary>
    public async Task<ExcelCopaWeb?> ExcelCopaAsync(int idTorneo, CancellationToken ct)
    {
        using var respuesta = await http.GetAsync(new Uri(RutaExcelCopa(idTorneo), UriKind.Relative), ct).ConfigureAwait(false);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<ExcelCopaWeb>(Json, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Manda a competición el Excel de posibles clasificados de la Copa con la clave de la federación, o por qué no. Lanza si
    /// la API no responde.
    /// </summary>
    public Task<(ExcelCopaEnviadoWeb? Datos, FalloCertificado? Fallo)> MandarExcelCopaAsync(
        int idTorneo, string? clave, byte[] excel, string? nombreArchivo, string ip, CancellationToken ct)
    {
        var form = new MultipartFormDataContent { { new StringContent(clave ?? "", System.Text.Encoding.UTF8), "clave" } };
        form.Add(new ByteArrayContent(excel), "excel", string.IsNullOrWhiteSpace(nombreArchivo) ? "excel" : nombreArchivo);
        return PedirAsync<ExcelCopaEnviadoWeb>(RutaExcelCopa(idTorneo), form, ip, ct, "Ahora mismo no se puede mandar el Excel.", esperaLarga: true);
    }

    private static string RutaExcelCopa(int idTorneo) =>
        string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/equipos/copa/{idTorneo}/excel");

    private Task<(TransferenciaHechaWeb? Datos, FalloCertificado? Fallo)> MandarJustificanteAsync(
        string que, IEnumerable<(string Campo, string? Valor)> campos, byte[] justificante, string? nombreArchivo, string ip, CancellationToken ct)
    {
        var form = new MultipartFormDataContent();
        foreach (var (campo, valor) in campos)
        {
            form.Add(new StringContent(valor ?? "", System.Text.Encoding.UTF8), campo);
        }

        form.Add(new ByteArrayContent(justificante), "justificante", string.IsNullOrWhiteSpace(nombreArchivo) ? "justificante" : nombreArchivo);
        return PedirAsync<TransferenciaHechaWeb>($"{RutaPagosEquipos}/{que}/transferencia",
            form, ip, ct, "Ahora mismo no se puede mandar el justificante.", esperaLarga: true);
    }

    /// <summary>
    /// Preinscribe el club con la autorización en PDF y, si paga por transferencia, el justificante, o por qué no. Lanza si la
    /// API no responde.
    /// </summary>
    public Task<(PreinscripcionHechaWeb? Datos, FalloCertificado? Fallo)> PreinscribirAsync(
        int idTorneo, PreinscribirClubWeb datos, byte[] autorizacion, string nombreArchivo, byte[]? justificante, string? nombreJustificante,
        string ip, CancellationToken ct)
    {
        var form = new MultipartFormDataContent { { new StringContent(JsonSerializer.Serialize(datos, Json), System.Text.Encoding.UTF8), "datos" } };
        var pdf = new ByteArrayContent(autorizacion);
        pdf.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/pdf");
        form.Add(pdf, "autorizacion", string.IsNullOrWhiteSpace(nombreArchivo) ? "autorizacion.pdf" : nombreArchivo);
        if (justificante is { Length: > 0 })
        {
            form.Add(new ByteArrayContent(justificante), "justificante", string.IsNullOrWhiteSpace(nombreJustificante) ? "justificante" : nombreJustificante);
        }

        return PedirAsync<PreinscripcionHechaWeb>(string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/torneos/{idTorneo}/preinscripcion"),
            form, ip, ct, "Ahora mismo no se puede hacer la preinscripción.", esperaLarga: true);
    }

    /// <summary>La licencia de jugador y si se puede renovar (con la clave personal), o por qué no. Lanza si la API no responde.</summary>
    public Task<(LicenciaRenovableWeb? Datos, FalloCertificado? Fallo)> LicenciaRenovableAsync(int licencia, string? clave, string ip, CancellationToken ct) =>
        PedirAsync<LicenciaRenovableWeb>("api/v1/licencias/renovacion/consulta", JsonContent.Create(new { licencia, clave }, options: Json), ip, ct,
            "Ahora mismo no se puede consultar la licencia.");

    /// <summary>Renueva la licencia de jugador (con el justificante si es por transferencia), o por qué no. Lanza si la API no responde.</summary>
    public Task<(LicenciaPedidaWeb? Datos, FalloCertificado? Fallo)> RenovarLicenciaAsync(
        int licencia, string? clave, string formaPago, byte[]? justificante, string? nombreArchivo, string ip, CancellationToken ct)
    {
        var form = new MultipartFormDataContent { { new StringContent(JsonSerializer.Serialize(new { licencia, clave, formaPago }, Json), System.Text.Encoding.UTF8), "datos" } };
        if (justificante is { Length: > 0 })
        {
            form.Add(new ByteArrayContent(justificante), "justificante", string.IsNullOrWhiteSpace(nombreArchivo) ? "justificante" : nombreArchivo);
        }

        return PedirAsync<LicenciaPedidaWeb>("api/v1/licencias/renovacion", form, ip, ct, "Ahora mismo no se puede renovar la licencia.");
    }

    /// <summary>Formulario de alta de la licencia de La Rioja. Lanza si la API falla.</summary>
    public async Task<FormularioAltaWeb> FormularioAltaAsync(CancellationToken ct) =>
        await http.GetFromJsonAsync<FormularioAltaWeb>(new Uri("api/v1/licencias/alta/formulario", UriKind.Relative), Json, ct).ConfigureAwait(false)
            ?? throw new HttpRequestException("Respuesta vacía.");

    /// <summary>Países (para los desplegables). Lanza si la API falla.</summary>
    public async Task<IReadOnlyList<PaisWeb>> PaisesAsync(CancellationToken ct) =>
        await http.GetFromJsonAsync<List<PaisWeb>>(new Uri("api/v1/territorios/paises", UriKind.Relative), Json, ct).ConfigureAwait(false) ?? [];

    /// <summary>Da de alta la licencia (con el justificante si es por transferencia), o por qué no. Lanza si la API no responde.</summary>
    public Task<(LicenciaPedidaWeb? Datos, FalloCertificado? Fallo)> AltaLicenciaAsync(
        AltaLicenciaWeb datos, byte[]? justificante, string? nombreArchivo, string ip, CancellationToken ct)
    {
        var form = new MultipartFormDataContent { { new StringContent(JsonSerializer.Serialize(datos, Json), System.Text.Encoding.UTF8), "datos" } };
        if (justificante is { Length: > 0 })
        {
            form.Add(new ByteArrayContent(justificante), "justificante", string.IsNullOrWhiteSpace(nombreArchivo) ? "justificante" : nombreArchivo);
        }

        return PedirAsync<LicenciaPedidaWeb>("api/v1/licencias/alta", form, ip, ct, "Ahora mismo no se puede dar de alta la licencia.");
    }

    /// <summary>Precio y clubes de La Rioja para el alta y la renovación. Lanza si la API falla.</summary>
    public async Task<FormularioClubWeb> FormularioClubAsync(CancellationToken ct) =>
        await http.GetFromJsonAsync<FormularioClubWeb>(new Uri("api/v1/licencias/clubes/formulario", UriKind.Relative), Json, ct).ConfigureAwait(false)
            ?? throw new HttpRequestException("Respuesta vacía.");

    /// <summary>Renueva un club de La Rioja, o por qué no. Lanza si la API no responde.</summary>
    public Task<(ClubPedidoWeb? Datos, FalloCertificado? Fallo)> RenovarClubAsync(RenovarClubWeb datos, string ip, CancellationToken ct) =>
        PedirAsync<ClubPedidoWeb>("api/v1/licencias/clubes/renovacion", JsonContent.Create(datos, options: Json), ip, ct, "Ahora mismo no se puede renovar el club.");

    /// <summary>Da de alta un club de La Rioja, o por qué no. Lanza si la API no responde.</summary>
    public Task<(ClubPedidoWeb? Datos, FalloCertificado? Fallo)> AltaClubAsync(AltaClubWeb datos, string ip, CancellationToken ct) =>
        PedirAsync<ClubPedidoWeb>("api/v1/licencias/clubes/alta", JsonContent.Create(datos, options: Json), ip, ct, "Ahora mismo no se puede dar de alta el club.");

    /// <summary>Confirma la respuesta firmada de Redsys de la vuelta del pago de una licencia, o por qué no vale.</summary>
    public Task<(PagoLicenciaWeb? Datos, FalloCertificado? Fallo)> ConfirmarPagoLicenciaAsync(
        string? versionFirma, string? parametros, string? firma, string ip, CancellationToken ct) =>
        PedirAsync<PagoLicenciaWeb>("api/v1/licencias/pagos/confirmacion", JsonContent.Create(new { versionFirma, parametros, firma }, options: Json), ip, ct,
            "Ahora mismo no se puede comprobar el pago.");

    /// <summary>Con la clave de la preinscripción, los equipos de ese club en el torneo, o por qué no. Lanza si la API no responde.</summary>
    public Task<(EquiposClubWeb? Datos, FalloCertificado? Fallo)> EquiposClubAsync(int idTorneo, string? clave, string ip, CancellationToken ct) =>
        PedirAsync<EquiposClubWeb>(string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/torneos/{idTorneo}/club"),
            JsonContent.Create(new { clave }, options: Json), ip, ct, "Ahora mismo no se pueden ver los equipos del club.");

    /// <summary>Clubes preinscritos de un torneo por equipos; <c>null</c> si no existe o no es visible. Lanza si la API falla.</summary>
    public async Task<ClubesPreinscritosWeb?> ClubesPreinscritosAsync(int idTorneo, CancellationToken ct)
    {
        using var respuesta = await http.GetAsync(
            new Uri(string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/torneos/{idTorneo}/clubes-preinscritos"), UriKind.Relative), ct).ConfigureAwait(false);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<ClubesPreinscritosWeb>(Json, ct).ConfigureAwait(false);
    }

    private static string RutaEquipo(int id) => string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/inscripciones/equipos/{id}");

    private static string RutaPareja(int id) => string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/inscripciones/parejas/{id}");

    private static string Ruta(bool pareja, int id) =>
        string.Create(CultureInfo.InvariantCulture, $"api/v1/competicion/autorizaciones/{(pareja ? "parejas" : "equipos")}/{id}");

    private Task<(CertificadoWeb? Datos, FalloCertificado? Fallo)> PedirAsync(string ruta, HttpContent cuerpo, string ip, CancellationToken ct) =>
        PedirAsync<CertificadoWeb>(ruta, cuerpo, ip, ct);

    private const string RutaAlta = "api/v1/competicion/inscripciones/parejas/";

    /// <summary>El formulario de inscripción de una pareja; <c>null</c> si el torneo no existe. Lanza si la API falla.</summary>
    public async Task<FormularioInscripcionWeb?> FormularioInscripcionAsync(int idTorneo, CancellationToken ct)
    {
        using var respuesta = await http.GetAsync(new Uri(string.Create(CultureInfo.InvariantCulture, $"{RutaAlta}torneos/{idTorneo}/formulario"), UriKind.Relative), ct).ConfigureAwait(false);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<FormularioInscripcionWeb>(Json, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// De quién es una licencia de jugador/a o de técnico, para el formulario de un torneo con la inscripción abierta;
    /// <c>null</c> si no lo está. Lanza si la API no responde o falla.
    /// </summary>
    public async Task<NombreLicenciaWeb?> NombreLicenciaAsync(int idTorneo, int licencia, bool tecnico, string ip, CancellationToken ct)
    {
        using var peticion = new HttpRequestMessage(HttpMethod.Get, new Uri(string.Create(CultureInfo.InvariantCulture,
            $"{RutaAlta}torneos/{idTorneo}/licencias/{licencia}?tecnico={(tecnico ? "true" : "false")}"), UriKind.Relative));
        peticion.Headers.TryAddWithoutValidation("X-Forwarded-For", ip);
        using var respuesta = await http.SendAsync(peticion, ct).ConfigureAwait(false);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<NombreLicenciaWeb>(Json, ct).ConfigureAwait(false);
    }

    /// <summary>Comprueba y guarda la inscripción (pendiente de pago) y da el pago de Redsys, o por qué no.</summary>
    public Task<(InscripcionCreadaWeb? Datos, FalloCertificado? Fallo)> InscribirParejaAsync(
        int idTorneo, InscribirParejaWeb pareja, string ip, CancellationToken ct) =>
        PedirAsync<InscripcionCreadaWeb>(string.Create(CultureInfo.InvariantCulture, $"{RutaAlta}torneos/{idTorneo}"),
            JsonContent.Create(pareja, options: Json), ip, ct, "Ahora mismo no se puede hacer la inscripción.");

    private const string RutaInclusivo = "api/v1/competicion/inscripciones/inclusivo/torneos/";

    /// <summary>El formulario de un torneo inclusivo; <c>null</c> si el torneo no existe. Lanza si la API falla.</summary>
    public async Task<FormularioInclusivoWeb?> FormularioInclusivoAsync(int idTorneo, CancellationToken ct)
    {
        using var respuesta = await http.GetAsync(new Uri(string.Create(CultureInfo.InvariantCulture, $"{RutaInclusivo}{idTorneo}/formulario"), UriKind.Relative), ct).ConfigureAwait(false);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<FormularioInclusivoWeb>(Json, ct).ConfigureAwait(false);
    }

    /// <summary>De quién es una licencia, para el formulario inclusivo; <c>null</c> si no está abierto. Lanza si la API falla.</summary>
    public async Task<NombreLicenciaWeb?> NombreInclusivoAsync(int idTorneo, int licencia, string ip, CancellationToken ct)
    {
        using var peticion = new HttpRequestMessage(HttpMethod.Get, new Uri(string.Create(CultureInfo.InvariantCulture, $"{RutaInclusivo}{idTorneo}/licencias/{licencia}"), UriKind.Relative));
        peticion.Headers.TryAddWithoutValidation("X-Forwarded-For", ip);
        using var respuesta = await http.SendAsync(peticion, ct).ConfigureAwait(false);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<NombreLicenciaWeb>(Json, ct).ConfigureAwait(false);
    }

    /// <summary>Inscribe a una persona en un torneo inclusivo, o por qué no se puede.</summary>
    public Task<(InscripcionInclusivaWeb? Datos, FalloCertificado? Fallo)> InscribirInclusivoAsync(int idTorneo, InscribirInclusivoWeb datos, string ip, CancellationToken ct) =>
        PedirAsync<InscripcionInclusivaWeb>(string.Create(CultureInfo.InvariantCulture, $"{RutaInclusivo}{idTorneo}"),
            JsonContent.Create(datos, options: Json), ip, ct, "Ahora mismo no se puede hacer la inscripción.");

    /// <summary>
    /// Parejas del torneo que están en la lista y aún no han pagado (solo en los TyC Premium de menores, con el plazo
    /// abierto). Lanza si la API no responde o falla.
    /// </summary>
    public async Task<IReadOnlyList<InscripcionPendienteWeb>> PendientesDePagoAsync(int idTorneo, CancellationToken ct)
    {
        using var respuesta = await http.GetAsync(new Uri(string.Create(CultureInfo.InvariantCulture, $"{RutaAlta}torneos/{idTorneo}/pendientes"), UriKind.Relative), ct).ConfigureAwait(false);
        if (respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            return [];
        }

        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<IReadOnlyList<InscripcionPendienteWeb>>(Json, ct).ConfigureAwait(false) ?? [];
    }

    /// <summary>Prepara el pago de una de esas parejas, o por qué no se puede.</summary>
    public Task<(InscripcionCreadaWeb? Datos, FalloCertificado? Fallo)> PagarPendienteAsync(int idTorneo, int id, string ip, CancellationToken ct) =>
        PedirAsync<InscripcionCreadaWeb>(string.Create(CultureInfo.InvariantCulture, $"{RutaAlta}torneos/{idTorneo}/pendientes/{id}/pago"),
            JsonContent.Create(new { }, options: Json), ip, ct, "Ahora mismo no se puede pagar la inscripción.");

    /// <summary>Confirma la respuesta firmada de Redsys de la vuelta del pago, o por qué no vale.</summary>
    public Task<(PagoInscripcionWeb? Datos, FalloCertificado? Fallo)> ConfirmarPagoInscripcionAsync(
        string? versionFirma, string? parametros, string? firma, string ip, CancellationToken ct) =>
        PedirAsync<PagoInscripcionWeb>(RutaAlta + "pago/confirmacion", JsonContent.Create(new { versionFirma, parametros, firma }, options: Json), ip, ct,
            "Ahora mismo no se puede comprobar el pago.");

    private async Task<(T? Datos, FalloCertificado? Fallo)> PedirAsync<T>(string ruta, HttpContent cuerpo, string ip, CancellationToken ct,
        string generico = "Ahora mismo no se puede descargar el certificado.", bool esperaLarga = false)
    {
        using var peticion = new HttpRequestMessage(HttpMethod.Post, new Uri(ruta, UriKind.Relative)) { Content = cuerpo };
        if (esperaLarga)
        {
            peticion.Options.Set(EsperaApi.Larga, true);
        }

        peticion.Headers.Accept.ParseAdd("application/json");
        peticion.Headers.TryAddWithoutValidation("X-Forwarded-For", ip);
        using var respuesta = await http.SendAsync(peticion, ct).ConfigureAwait(false);
        if (respuesta.StatusCode == HttpStatusCode.NoContent)
        {
            return (default, null);   // Hecho, sin nada que devolver (eliminar una inscripción).
        }

        if (respuesta.IsSuccessStatusCode)
        {
            var datos = await respuesta.Content.ReadFromJsonAsync<T>(Json, ct).ConfigureAwait(false);
            return datos is null ? throw new HttpRequestException("La API devolvió una respuesta vacía.") : (datos, null);
        }

        if ((int)respuesta.StatusCode >= 500 && respuesta.StatusCode != HttpStatusCode.ServiceUnavailable)
        {
            respuesta.EnsureSuccessStatusCode();
        }

        string? mensaje = null, motivo = null;
        try
        {
            var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>(Json, ct).ConfigureAwait(false);
            if (problema.ValueKind == JsonValueKind.Object)
            {
                if (problema.TryGetProperty("detail", out var d) && d.ValueKind == JsonValueKind.String)
                {
                    mensaje = d.GetString();
                }
                if (problema.TryGetProperty("motivo", out var m) && m.ValueKind == JsonValueKind.String)
                {
                    motivo = m.GetString();
                }
            }
        }
        catch (JsonException)
        {
            // Sin cuerpo o con otro formato: mensaje genérico.
        }

        mensaje ??= respuesta.StatusCode switch
        {
            HttpStatusCode.Forbidden => "La clave no es la de la licencia de este jugador.",
            HttpStatusCode.NotFound => "No hay ninguna inscripción con ese número.",
            HttpStatusCode.TooManyRequests => "Demasiados intentos seguidos. Espera unos minutos y vuelve a intentarlo.",
            HttpStatusCode.ServiceUnavailable => $"{generico} Vuelve a intentarlo más tarde.",
            _ => generico,
        };
        return (default, new FalloCertificado((int)respuesta.StatusCode, mensaje, motivo));
    }
}

/// <summary>
/// Límite de peticiones de certificado por visitante: 5 por minuto y 20 por hora. Hace falta aquí porque FEP.Api ve
/// todas las peticiones de la web desde la IP de este servidor; la API limita además las claves equivocadas por licencia.
/// </summary>
public sealed class LimiteCertificados : IDisposable
{
    internal const int PorMinuto = 5;
    internal const int PorHora = 20;

    private readonly PartitionedRateLimiter<string> limitador = PartitionedRateLimiter.Create<string, string>(ip =>
        RateLimitPartition.Get(ip, _ => RateLimiter.CreateChained(
            new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions { PermitLimit = PorMinuto, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }),
            new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions { PermitLimit = PorHora, Window = TimeSpan.FromHours(1), QueueLimit = 0 }))));

    /// <summary>Si este visitante puede pedir otro certificado ahora (y lo cuenta).</summary>
    public bool Permitir(HttpContext http)
    {
        using var permiso = limitador.AttemptAcquire(BuscoPareja.LimiteBuscoPareja.Ip(http));
        return permiso.IsAcquired;
    }

    public void Dispose() => limitador.Dispose();
}

/// <summary>
/// Tiempo de espera de cada petición a la API. Las que suben un fichero y mandan un email con él (la preinscripción de un
/// club) esperan más que las demás: si la web cortara antes que la API, el club vería un error con todo ya guardado.
/// </summary>
internal sealed class EsperaApi(TimeSpan normal) : DelegatingHandler
{
    /// <summary>Marca de las peticiones que esperan <see cref="MaximoSegundos"/>.</summary>
    public static readonly HttpRequestOptionsKey<bool> Larga = new("FEP.EsperaLarga");

    /// <summary>Más que los 20 segundos que la API da al servidor de correo.</summary>
    public const int MaximoSegundos = 45;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Options.TryGetValue(Larga, out var larga) && larga)
        {
            return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);   // el límite es el del HttpClient
        }

        using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limite.CancelAfter(normal);
        return await base.SendAsync(request, limite.Token).ConfigureAwait(false);
    }
}

/// <summary>Registro de los certificados en la web.</summary>
public static class CertificadosExtensions
{
    public static IServiceCollection AddCertificados(this IServiceCollection services)
    {
        services.AddHttpClient<ClienteCertificados>((sp, http) =>
        {
            var o = sp.GetRequiredService<IOptions<OpcionesFepApi>>().Value;
            http.BaseAddress = o.Base;
            http.Timeout = TimeSpan.FromSeconds(EsperaApi.MaximoSegundos);
        }).AddHttpMessageHandler(sp => new EsperaApi(
            TimeSpan.FromSeconds(Math.Max(sp.GetRequiredService<IOptions<OpcionesFepApi>>().Value.TiempoMaximoSegundos, 10))));
        services.AddSingleton<LimiteCertificados>();
        return services;
    }
}

/// <summary>Licencia de jugador renovable (<c>LicenciaRenovableDto</c>).</summary>
public sealed record LicenciaRenovableWeb(
    int Licencia, string Nombre, int Anio, int? UltimoAnio, string? Federacion, string? Categoria, decimal? Precio, string Estado,
    bool PagoConTarjeta, string? Cuenta, string? Mensaje = null);

/// <summary>Licencia pedida (<c>LicenciaPedidaDto</c>).</summary>
public sealed record LicenciaPedidaWeb(
    string Tipo, int Licencia, int Anio, string Nombre, string Concepto, decimal Importe, string FormaPago, PagoRedsysWeb? Pago, bool Nueva = false);

/// <summary>Formulario de alta de la licencia (<c>FormularioAltaLicenciaDto</c>).</summary>
public sealed record FormularioAltaWeb(
    int Anio, bool Disponible, bool PagoConTarjeta, string? Cuenta, IReadOnlyList<TarifaAltaWeb> Tarifas, IReadOnlyList<ClubAltaWeb> Clubes,
    bool PrecioPendiente = false);

/// <summary>Tarifa por año de nacimiento (<c>TarifaAltaDto</c>).</summary>
public sealed record TarifaAltaWeb(string Texto, int? AnoInicial, int? AnoFinal, decimal Precio);

/// <summary>Club del alta (<c>ClubAltaDto</c>).</summary>
public sealed record ClubAltaWeb(string IdClub, string Nombre, string? Localidad);

/// <summary>Alta de la licencia (<c>AltaLicenciaJugadorDto</c>).</summary>
public sealed record AltaLicenciaWeb(
    string? Dni, string? Nombre, string? Apellido1, string? Apellido2, string? Genero, DateOnly? FechaNacimiento, int? Nacionalidad,
    int? SegundaNacionalidad, bool Residente, bool ResidenciaPermanente, string? IdClub, string? Domicilio, string? Localidad, string? Cp,
    string? Telefono, string? Email, string? Tutor, string? DniTutor, bool AutorizaTutor, string? FormaPago, bool AceptaCondiciones);

/// <summary>Alta y renovación de clubes (<c>FormularioClubDto</c>).</summary>
public sealed record FormularioClubWeb(int Anio, bool Disponible, decimal Precio, IReadOnlyList<ClubAfiliadoWeb> Clubes);

/// <summary>Club que ya consta (<c>ClubAfiliadoDto</c>).</summary>
public sealed record ClubAfiliadoWeb(string IdClub, string Nombre, string? Localidad, bool AlDia);

/// <summary>Renovación de un club (<c>RenovarClubDto</c>).</summary>
public sealed record RenovarClubWeb(string? IdClub, string? Contacto, string? Telefono, string? Email, bool AceptaCondiciones);

/// <summary>Alta de un club (<c>AltaClubDto</c>).</summary>
public sealed record AltaClubWeb(
    string? Nombre, string? Cif, string? Presidente, string? Contacto, string? Direccion, string? Localidad, string? Cp, string? Telefono,
    string? Email, string? Web, int? CristalCubiertas, int? CristalDescubiertas, int? MuroCubiertas, int? MuroDescubiertas, int? Individuales,
    bool AceptaCondiciones);

/// <summary>Club pendiente de pago (<c>ClubPedidoDto</c>).</summary>
public sealed record ClubPedidoWeb(string IdClub, int Anio, string Nombre, decimal Importe, bool Nuevo, PagoRedsysWeb Pago);

/// <summary>País (<c>PaisDto</c>).</summary>
public sealed record PaisWeb(int Id, string Nombre);

/// <summary>Pago de la licencia tras volver de Redsys (<c>PagoLicenciaHechoDto</c>).</summary>
public sealed record PagoLicenciaWeb(string Tipo, int Licencia, int Anio, string Concepto, decimal Importe, bool Pagado);

/// <summary>
/// Selección autonómica (<c>SeleccionEquipoDto</c> de FEP.Api), como Camp_Equipos_Selecciones.asp: cada jugador/a va con su
/// opción (licencia los tres últimos años por la comunidad, nacido/a en ella o residente) y, en menores, con su categoría de
/// juego.
/// </summary>
/// <param name="Anios">Los tres años de licencia que se miran («26-25-24»).</param>
/// <param name="ConCategoriaJuego">Menores: se elige la categoría en la que juega cada uno (JUN, CAD, INF o ALE).</param>
public sealed record SeleccionEquipoWeb(string Anios, bool ConCategoriaJuego);

/// <summary>
/// Copa (<c>CopaEquipoDto</c>): la federación elige uno de los clubes renovados de su comunidad, la categoría (1 a 6) y el
/// nombre del equipo. Al modificar trae los que tiene.
/// </summary>
public sealed record CopaEquipoWeb(
    IReadOnlyList<ClubCopaWeb> Clubes, IReadOnlyList<string> Categorias, string? Club = null, int? Categoria = null, string? NombreEquipo = null);

/// <summary>Un club que se puede elegir para un equipo de la Copa (<c>ClubCopaDto</c>).</summary>
public sealed record ClubCopaWeb(string Id, string Nombre);
