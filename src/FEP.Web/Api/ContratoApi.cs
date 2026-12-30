namespace FEP.Web.Api;

// Forma de las respuestas de FEP.Api que usa la web (contrato: fep-api/docs/api/openapi.json).
// Solo los campos que la web pinta: los que la API añada en el futuro se ignoran, como pide el contrato.

/// <summary>Página de un listado paginado.</summary>
public sealed record PaginaDto<T>(int Total, int Pagina, int Limite, IReadOnlyList<T> Items);

/// <summary>Noticia en un listado (<c>NoticiaResumenDto</c>).</summary>
/// <param name="Enlace">Adónde lleva: la noticia en la web antigua o una web externa; <c>null</c> si es solo un titular.</param>
/// <param name="Externo">Si el enlace es a otra web.</param>
public sealed record NoticiaResumenDto(
    int Id, string Titulo, string? Resumen, DateTime? Fecha, string? ImagenUrl, string? Enlace, bool Externo,
    IReadOnlyList<string>? Etiquetas);

/// <summary>Noticia completa (<c>NoticiaDto</c>).</summary>
/// <param name="CuerpoHtml">Cuerpo en HTML ya saneado por la API.</param>
/// <param name="FechaModificacion">Última modificación (la que enseñaba la web antigua).</param>
/// <param name="ImagenCuerpoUrl">Imagen sobre el cuerpo, solo en la plantilla que la usa.</param>
/// <param name="Relacionadas">Hasta 6 noticias del mismo tema.</param>
/// <param name="CircuitoMenores">Es de la web del circuito de menores, no de la de la FEP.</param>
public sealed record NoticiaDto(
    int Id, string Titulo, string? Resumen, string? CuerpoHtml, DateTime? Fecha, DateTime? FechaModificacion, string? ImagenUrl,
    string? ImagenCuerpoUrl, IReadOnlyList<string>? Etiquetas, IReadOnlyList<AdjuntoNoticiaDto>? Adjuntos,
    IReadOnlyList<NoticiaResumenDto>? Relacionadas, bool CircuitoMenores = false);

/// <summary>Adjunto de una noticia (<c>AdjuntoNoticiaDto</c>).</summary>
/// <param name="Tipo"><c>pdf</c>, <c>web</c>, <c>you</c>… si lo tiene.</param>
public sealed record AdjuntoNoticiaDto(string Titulo, string? Url, string? Tipo);

/// <summary>Calendario de una federación y un año (<c>CalendarioDto</c>).</summary>
/// <param name="Documentos">Ficheros del calendario (solo en la federación 0).</param>
/// <param name="SolicitudOrganizacionAbierta">Está abierto el plazo para pedir la organización de pruebas.</param>
public sealed record CalendarioDto(
    int Federacion, int Anio, IReadOnlyList<PruebaCalendarioDto> Pruebas,
    DocumentosCalendarioDto? Documentos = null, bool SolicitudOrganizacionAbierta = false);

/// <summary>Ficheros del calendario de la FEP (<c>DocumentosCalendarioDto</c>).</summary>
/// <param name="CalendarioUrl">PDF del calendario.</param>
/// <param name="Actualizado">Cuándo se subió el PDF del calendario.</param>
/// <param name="LicitacionUrl">Calendario de pruebas que se licitan (el del año siguiente).</param>
/// <param name="CalendarioLicitacionUrl">Bases de la licitación.</param>
public sealed record DocumentosCalendarioDto(string? CalendarioUrl, DateTime? Actualizado, string? LicitacionUrl, string? CalendarioLicitacionUrl);

/// <summary>Prueba del calendario (<c>PruebaCalendarioDto</c>).</summary>
/// <param name="IdTorneo">Torneo con su página, si lo tiene.</param>
/// <param name="Grupos">absoluto, menores, veteranos, silla (varios o ninguno).</param>
/// <param name="Categoria">Texto de la categoría (Absoluta, Menores FFAA, Sub 23…).</param>
/// <param name="TipoPuntuable">No viene de la API: tipo de la prueba si está en la relación de puntuables de menores (<c>PuntuablesMenores</c>).</param>
public sealed record PruebaCalendarioDto(
    int Id, DateOnly FechaInicio, DateOnly? FechaFin, string Campeonato, string? Sede, int? IdTorneo, IReadOnlyList<string>? Grupos,
    int? IdCategoria = null, string? Categoria = null, string? TipoPuntuable = null);

/// <summary>Ficha de un torneo (<c>TorneoDetalleDto</c>), sin cuadros.</summary>
/// <param name="FinInscripcion">Fin del plazo (en equipos, el de la preinscripción), en hora de Madrid.</param>
/// <param name="FinInscripcionJugadores">Solo equipos: fin del plazo para inscribir jugadores, en hora de Madrid.</param>
/// <param name="InfoAdicional">Texto de la gestión, que puede traer HTML.</param>
/// <param name="Notificaciones">Notificaciones de la gestión, en HTML ya saneado por la API (lista blanca).</param>
/// <param name="InscripcionWeb">La pareja se inscribe y paga en esta web (formulario «inscribirse»); si no, en la web actual.</param>
/// <param name="Empresas">Torneo de empresas: ya no se organizan, solo queda su histórico.</param>
/// <param name="ClaseEquipos">De quién son los equipos (CLUBES, AUTONOMICA…); <c>null</c> si no es por equipos o la API es anterior.</param>
/// <param name="FinPreinscripcionClub">Hasta cuándo puede un club preinscribirse; <c>null</c> si aquí no se preinscriben clubes.</param>
/// <param name="Copa">Copa de España de Ligas Autonómicas: los equipos los crea y los paga cada federación.</param>
/// <param name="Liga">Liga, por equipos o por parejas.</param>
/// <param name="Inclusivo">Circuito inclusivo por parejas: su inscripción no se cobra por la web.</param>
/// <param name="Clasificatorios">Clasificatorios de menores de cada federación que cuelgan de este torneo; <c>null</c> si la API es anterior.</param>
/// <param name="CopaParejas">Copa por parejas: a cada pareja la inscribe su federación, con su clave, y después paga la pareja.</param>
/// <param name="Grupos">Grupo del torneo, como en el listado (los de silla tienen la modalidad ABSOLUTO); <c>null</c> si la API es anterior.</param>
public sealed record TorneoDetalleDto(
    int Id, int Federacion, string Nombre, DateOnly? FechaInicio, DateOnly? FechaFin, DateTime? FinInscripcion,
    DateTime? FinInscripcionJugadores, string? Tipo, string? Modalidad, string? Ciudad, ClubTorneoDto? Club, string? CartelUrl,
    bool PagoTpv, bool Wildcard, int Entrenadores, string? InfoAdicional, string? InfoInscripcion, string? Observaciones,
    IReadOnlyList<CategoriaInscripcionDto>? Categorias, IReadOnlyList<JuezTorneoDto>? Jueces, IReadOnlyList<DocumentoTorneoDto>? Documentos,
    string? VideoUrl = null, IReadOnlyList<MarcadorTorneoDto>? Marcadores = null, IReadOnlyList<VideoPartidoDto>? Videos = null,
    IReadOnlyList<int>? Retransmitidos = null, string? Notificaciones = null, bool InscripcionWeb = false, bool Empresas = false,
    string? ClaseEquipos = null, DateTime? FinPreinscripcionClub = null, bool Copa = false, bool Liga = false,
    bool Inclusivo = false, IReadOnlyList<ClasificatorioDto>? Clasificatorios = null, bool CopaParejas = false,
    IReadOnlyList<string>? Grupos = null);

/// <summary>Clasificatorio de menores de una federación (<c>ClasificatorioDto</c>), con su propia ficha.</summary>
public sealed record ClasificatorioDto(
    int Id, int Federacion, string? NombreFederacion, string Nombre, DateOnly? FechaInicio, DateOnly? FechaFin, string? Ciudad);

/// <summary>Marcador on-line de un partido (<c>MarcadorTorneoDto</c>): página del marcador en directo para un iframe.</summary>
public sealed record MarcadorTorneoDto(int? IdPartido, string Url, bool? EnJuego = null);

/// <summary>Retransmisión en YouTube de un partido (<c>VideoPartidoDto</c>), del arbitraje activo de la gestión.</summary>
public sealed record VideoPartidoDto(int IdPartido, string Url);

/// <summary>Club sede de un torneo (<c>ClubTorneoDto</c>).</summary>
public sealed record ClubTorneoDto(string Id, string Nombre, string? Direccion, string? Web, decimal? Latitud, decimal? Longitud);

/// <summary>Categoría en la que se puede inscribir (<c>CategoriaInscripcionDto</c>), con los requisitos que la web enseña.</summary>
/// <param name="Genero">M, F o X.</param>
/// <param name="RankingDesde">Puesto mínimo exigido (0 = sin límite).</param>
public sealed record CategoriaInscripcionDto(
    string Id, string Nombre, string? Genero, decimal? Cuota, int? AnioNacimientoDesde, int? AnioNacimientoHasta,
    int? RankingDesde, int? RankingHasta, bool ExigeLicenciaRenovada, string? ComunidadResidencia = null, string? ComunidadClub = null,
    string? ProvinciaResidencia = null, string? ProvinciaClub = null);

/// <summary>Juez de un torneo (<c>JuezTorneoDto</c>), sin datos de contacto.</summary>
public sealed record JuezTorneoDto(string Nombre, string? Tipo, int? Id = null, bool? Firmado = null);

/// <summary>Documento de un torneo (<c>DocumentoTorneoDto</c>).</summary>
public sealed record DocumentoTorneoDto(string Nombre, string Url);

/// <summary>Torneo en un listado (<c>TorneoResumenDto</c>).</summary>
/// <param name="FinInscripcion">Fin del plazo de inscripción, en hora de Madrid (sin zona).</param>
/// <param name="Tipo">PAREJAS, EQUIPOS…</param>
/// <param name="CartelUrl">Cartel del torneo, si lo tiene.</param>
/// <param name="Grupos">absoluto, menores, veteranos, silla (de su prueba del calendario; varios o ninguno).</param>
/// <param name="Modalidad">ABSOLUTO, MENORES, VETERANOS o SEL_* (selecciones autonómicas).</param>
/// <param name="Enlace">Página del torneo fuera de la FEP (Programa Impulso), si se gestiona allí.</param>
public sealed record TorneoResumenDto(
    int Id, string Nombre, DateOnly? FechaInicio, DateOnly? FechaFin, DateTime? FinInscripcion, string? Ciudad,
    string? Club = null, string? Tipo = null, string? CartelUrl = null, IReadOnlyList<string>? Grupos = null, string? Modalidad = null,
    DateTime? FinPreinscripcion = null, string? Enlace = null);

/// <summary>Licencia encontrada por el buscador (<c>LicenciaEncontradaDto</c>): solo número y nombre.</summary>
/// <param name="Numero">Número tal como se muestra («PS» delante en las de silla).</param>
public sealed record LicenciaEncontradaDto(int Licencia, string Numero, string? Nombre, string? Apellido1, string? Apellido2);

/// <summary>Resultado del buscador de licencias (<c>BusquedaLicenciasDto</c>).</summary>
/// <param name="HayMas">Había más de las que se devuelven (50): hay que afinar.</param>
public sealed record BusquedaLicenciasDto(IReadOnlyList<LicenciaEncontradaDto> Licencias, bool HayMas);

/// <summary>Un ranking de una federación (<c>RankingDto</c>).</summary>
/// <param name="FechaActualizacion">Última vez que se calculó (los campos opcionales pueden no venir si la API es anterior).</param>
/// <param name="Jugadores">Jugadores clasificados.</param>
/// <param name="Pruebas">Pruebas que están sumando.</param>
/// <param name="PdfUrl">Ranking completo en PDF.</param>
/// <param name="MejoresResultados">Resultados que forman el average.</param>
public sealed record RankingDto(
    int Federacion, int Tipo, string Nombre, string? Modalidad, string? Genero, string? Categoria,
    DateOnly? FechaActualizacion = null, int? Jugadores = null, int? Pruebas = null, string? PdfUrl = null, int? MejoresResultados = null);

/// <summary>Puesto de un jugador en una clasificación (<c>PuestoRankingDto</c>).</summary>
/// <param name="PuntosAverage">Puntos que ordenan la clasificación.</param>
/// <param name="Sube">Puestos que ha subido (negativo: bajado) desde la actualización anterior.</param>
/// <param name="JornadasPuesto">Actualizaciones seguidas en ese puesto.</param>
public sealed record PuestoRankingDto(
    int? Posicion, int Licencia, string Jugador, int? Torneos, decimal? Puntos, int? TorneosAverage, decimal? PuntosAverage,
    int? Sube = null, int? JornadasPuesto = null, string? FotoUrl = null);

/// <summary>Resultado de un jugador en un torneo de un ranking (<c>ResultadoRankingDto</c>).</summary>
/// <param name="Suma">El torneo entra en su average.</param>
/// <param name="EnPeriodo">El torneo está dentro del periodo que puntúa (los 12 meses anteriores a la actualización).</param>
public sealed record ResultadoRankingDto(
    int IdTorneo, int? Anio, string? Torneo, DateOnly? FechaFin, string? Ronda, string? Extra, decimal? Puntos, string? Observaciones,
    bool Suma, bool? EnPeriodo = null);

/// <summary>Estadísticas públicas de un jugador (<c>GET /api/v1/competicion/rankings/jugadores/{licencia}/estadisticas</c>).</summary>
public sealed record EstadisticasJugadorDto(
    int Licencia, string Jugador, string? Categoria, string? ClubAutonomico, string? ClubNacional, string? FotoUrl,
    BalanceDto? Partidos, BalanceDto? Sets, BalanceDto? Juegos, string? UltimaPareja, MejorResultadoDto? MejorResultado,
    IReadOnlyList<EvolucionRankingDto> Evolucion, IReadOnlyList<TorneoEquiposDto> TorneosEquipos,
    int? TorneosJugados = null, IReadOnlyList<PalmaresDto>? Palmares = null, IReadOnlyList<CompaneroDto>? Companeros = null,
    EvolucionRankingDto? MejorPuesto = null);

/// <summary>Veces que su mejor ronda en un torneo fue <paramref name="Ronda"/> (<c>PalmaresDto</c>).</summary>
public sealed record PalmaresDto(string Ronda, int Veces);

/// <summary>Pareja habitual y torneos jugados juntos (<c>CompaneroDto</c>).</summary>
public sealed record CompaneroDto(string Jugador, int Torneos);

/// <summary>Ganados y perdidos.</summary>
public sealed record BalanceDto(int Ganados, int Perdidos)
{
    public int Total => Ganados + Perdidos;

    /// <summary>Porcentaje ganado (0–100), o <c>null</c> sin datos.</summary>
    public decimal? Porcentaje => Total == 0 ? null : Math.Round(Ganados * 100m / Total, 1);
}

/// <summary>Mejor resultado en un torneo del ranking único y cuántas veces lo ha conseguido.</summary>
public sealed record MejorResultadoDto(string Ronda, string? Nivel, int Veces);

/// <summary>Puesto y puntos de un jugador en una actualización del ranking único.</summary>
public sealed record EvolucionRankingDto(DateOnly Fecha, int? Posicion, decimal? Puntos);

/// <summary>Campeonato por equipos en el que ha estado inscrito.</summary>
public sealed record TorneoEquiposDto(int IdTorneo, int? Anio, string Torneo, DateOnly? FechaFin, bool Juega, bool Puntua);

/// <summary>Aviso de la web (<c>AvisoDto</c>, tabla <c>SFEP_Avisos</c>).</summary>
/// <param name="TextoHtml">Texto, ya saneado por la API.</param>
/// <param name="Enlace">Adónde lleva, si tiene enlace.</param>
public sealed record AvisoDto(DateTime? Fecha, string? TextoHtml, string? Enlace, string? Ventana);

/// <summary>Patrocinador de la FEP (<c>PatrocinadorDto</c>).</summary>
/// <param name="Nivel">principal, patrocinador u homologado; <c>null</c> si no se ha indicado.</param>
public sealed record PatrocinadorDto(string Nombre, string? LogoUrl, string? Enlace, int? Orden, string? Nivel = null);

/// <summary>Opción del menú de la web (<c>OpcionMenuDto</c>, tabla <c>SFEP_Web_Menu</c>), con sus subopciones.</summary>
/// <param name="Enlace">Adónde lleva; <c>null</c> si solo agrupa subopciones.</param>
public sealed record OpcionMenuDto(int Id, string Texto, string? Enlace, IReadOnlyList<OpcionMenuDto>? Hijos);

/// <summary>Curso de formación con la inscripción abierta (<c>ConvocatoriaDto</c>, tabla <c>SFEP_Formacion_Calendario</c>).</summary>
/// <param name="FechaLimiteInscripcion">Tope de inscripción, en hora de España (sin zona).</param>
public sealed record ConvocatoriaDto(string Titulo, DateTime FechaLimiteInscripcion);

/// <summary>Federación en el listado (<c>FederacionDto</c>): 0 = FEP, 1–22 autonómicas, con su web y su bandera.</summary>
public sealed record FederacionDto(int Id, string Nombre, string? Abreviatura, string? Web, string? BanderaUrl, int? IdComunidad = null);

/// <summary>Parejas inscritas en un torneo, por categoría (<c>GET /api/v1/competicion/torneos/{id}/inscritos</c>). Sin datos personales.</summary>
/// <param name="Coaches">Coach (técnicos/as) que las parejas han pedido acreditar, con su licencia de técnico del año; sin número de licencia.</param>
public sealed record InscritosTorneoDto(int IdTorneo, IReadOnlyList<CategoriaInscritosDto>? Categorias, IReadOnlyList<CoachInscritoDto>? Coaches = null);

/// <summary>Coach inscrito: su nombre, si ha aceptado las cláusulas del torneo y una inscripción suya con la que firmarlas.</summary>
/// <param name="Puesto">Si en esa inscripción es el primer coach (1) o el segundo (2, torneos de menores).</param>
public sealed record CoachInscritoDto(string? Nombre, bool AceptaClausulas, int? Insc = null, int Puesto = 1);

/// <summary>Inscritos de una categoría.</summary>
/// <param name="Genero">M, F o X, como en la base de datos.</param>
/// <param name="Nombre">Texto de la categoría («Absoluta masculina»).</param>
public sealed record CategoriaInscritosDto(string Categoria, string? Genero, string? Nombre, IReadOnlyList<ParejaInscritaDto>? Parejas);

/// <summary>Pareja inscrita.</summary>
/// <param name="FechaInscripcion">Cuándo se inscribió (hora de Madrid).</param>
public sealed record ParejaInscritaDto(int? IdPareja, IReadOnlyList<JugadorPublicoDto>? Jugadores, decimal? Puntos, DateTime? FechaInscripcion = null);

/// <summary>Equipos inscritos en un torneo por equipos (<c>GET /api/v1/competicion/torneos/{id}/equipos</c>). Sin capitán ni contacto.</summary>
public sealed record EquiposInscritosDto(int IdTorneo, IReadOnlyList<GrupoEquiposDto>? Grupos);

/// <summary>Equipos de un género y una categoría.</summary>
/// <param name="Categoria">«Primera categoría», «Cadete»…; <c>null</c> si el torneo no tiene categorías.</param>
/// <param name="Nombre">«Masculino · Primera categoría».</param>
/// <param name="MaxJugadores">Máximo de jugadores por equipo de este género (<c>NumJugMax</c> del desglose); <c>null</c> si no lo hay.</param>
public sealed record GrupoEquiposDto(string Genero, string? Categoria, string? Nombre, IReadOnlyList<EquipoInscritoDto>? Equipos, int? MaxJugadores = null);

/// <summary>Equipo inscrito: nombre, club, comunidad, puntos, capitán/a (solo el nombre), sus jugadores, sus coach y cuándo se inscribió.</summary>
public sealed record EquipoInscritoDto(
    int Id, string? Nombre, string? Club, string? Comunidad, decimal? Puntos, IReadOnlyList<JugadorPublicoDto>? Jugadores,
    string? Capitan = null, IReadOnlyList<CoachEquipoDto>? Coaches = null, DateTime? FechaInscripcion = null, bool? CapitanFirmado = null);

/// <summary>Coach de un equipo (<c>CoachEquipoDto</c>): licencia de técnico del año, Registro Nacional de Técnicos y si ha firmado.</summary>
public sealed record CoachEquipoDto(string? Nombre, bool LicenciaAlDia, bool RegistroTecnicos, bool Firmado, int? Hueco = null);

/// <summary>
/// Jugador de una pareja o un equipo: nombre, federación, ranking, puntos y (en los equipos) licencia, categoría por edad,
/// número de inscripción (<c>IdTJ</c>) y si ha firmado las autorizaciones.
/// </summary>
public sealed record JugadorPublicoDto(
    string Nombre, string? Federacion, int? Ranking, decimal? Puntos, int? Licencia = null, string? Categoria = null,
    int? IdInscripcion = null, bool? Firmado = null);

/// <summary>Cuadro de una categoría, género, nivel y fase (<c>GET /api/v1/competicion/torneos/{id}/cuadros</c>).</summary>
public sealed record CuadroDto(
    string Categoria, string? Genero, int Nivel, string? Fase, string Titulo, string? Observaciones,
    IReadOnlyList<RondaDto>? Rondas, ParejaCuadroDto? Campeon, ParejaCuadroDto? Finalista);

/// <summary>Ronda de un cuadro («Cuartos», «Semifinales», «Final»).</summary>
public sealed record RondaDto(int Avance, string? Nombre, IReadOnlyList<PartidoDto>? Partidos);

/// <summary>Partido de un cuadro.</summary>
/// <param name="Ganador">1, 2 o <c>null</c> si no se ha jugado.</param>
/// <param name="Horario">Día y hora, con la zona de Madrid.</param>
/// <param name="Enfrentamiento">Por equipos: los partidos de la eliminatoria (parejas y sets de cada uno).</param>
public sealed record PartidoDto(
    int? IdPartido, int Posicion, ParejaCuadroDto? Pareja1, ParejaCuadroDto? Pareja2, int? Ganador, string? Resultado,
    DateTimeOffset? Horario, string? Lugar, string? Pista, string? StreamingUrl, string? Incidencia, bool Streaming = false,
    IReadOnlyList<PartidoEliminatoriaDto>? Enfrentamiento = null);

/// <summary>Partido de una eliminatoria por equipos: la pareja de cada equipo, el ganador y los sets («7/6-6/2», de arriba/abajo).</summary>
public sealed record PartidoEliminatoriaDto(
    int Numero, IReadOnlyList<string>? Jugadores1, IReadOnlyList<string>? Jugadores2, int? Ganador, string? Resultado, string? Incidencia,
    string? Incidencia1 = null, string? Incidencia2 = null);

/// <summary>Pareja en un cuadro: nombres de los jugadores y su cabeza de serie.</summary>
public sealed record ParejaCuadroDto(int? IdPareja, IReadOnlyList<string>? Jugadores, int? CabezaDeSerie);

/// <summary>Jugadores encontrados en un ranking, con su puesto (<c>BusquedaRankingDto</c>).</summary>
public sealed record BusquedaRankingDto(RankingDto Ranking, int Total, IReadOnlyList<PuestoRankingDto> Puestos);

/// <summary>Ficha de una federación (<c>GET /api/v1/federacion/federaciones/{id}</c>): presidencia, dirección y contacto.</summary>
public sealed record FederacionDetalleDto(
    int Id, string Nombre, string? Abreviatura, int? IdComunidad, string? Presidente, string? Direccion, string? CodigoPostal,
    string? Localidad, IReadOnlyList<string>? Telefonos, string? Email, string? Web, string? BanderaUrl);

/// <summary>
/// Licencias y clubes del año de una federación, 0 = toda España (<c>GET /api/v1/federacion/federaciones/{id}/estadisticas</c>).
/// </summary>
/// <param name="Puesto">Puesto entre las autonómicas por licencias de jugador; <c>null</c> para la FEP.</param>
/// <param name="Evolucion">Licencias de jugador por año, con el actual al final.</param>
/// <param name="Categorias">Licencias de jugador por categoría de edad, de BENJAMIN a CAT-60; <c>null</c> si la API aún no las da.</param>
public sealed record EstadisticasFederacionDto(
    int Anio, int LicenciasJugador, int? Puesto, int LicenciasTecnico, int LicenciasArbitro, int Clubes,
    LicenciasPorGeneroDto Genero, LicenciasPorEdadDto Edades, IReadOnlyList<LicenciasAnioDto> Evolucion,
    IReadOnlyList<LicenciasCategoriaDto>? Categorias = null);

/// <summary>Licencias de jugador de una categoría de edad (años cumplidos en el año; <c>EdadHasta</c> null = «o más»).</summary>
public sealed record LicenciasCategoriaDto(string Categoria, int EdadDesde, int? EdadHasta, int Licencias);

/// <summary>Licencias de jugador por género.</summary>
public sealed record LicenciasPorGeneroDto(int Masculino, int Femenino);

/// <summary>Licencias de jugador por tramo de edad: hasta 18, 19–23, 24–39 y más de 39.</summary>
public sealed record LicenciasPorEdadDto(int Menores, int Sub23, int Senior, int Veteranos);

/// <summary>Licencias de jugador de un año.</summary>
public sealed record LicenciasAnioDto(int Anio, int Licencias);

/// <summary>Provincia (<c>GET /api/v1/territorios/provincias</c>).</summary>
public sealed record ProvinciaDto(int Id, string Nombre, int? IdComunidad);

/// <summary>Club en el buscador (<c>GET /api/v1/clubes</c>): los clubes con la afiliación en vigor.</summary>
public sealed record ClubResumenDto(
    string IdClub, string Nombre, int? IdProvincia, string? Provincia, string? Localidad, string? Direccion,
    string? CodigoPostal, string? Telefono, string? Email, string? Web, decimal? Latitud, decimal? Longitud, bool Renovado);

/// <summary>Tipo de pista y cuántas tiene el club.</summary>
public sealed record InstalacionDto(string Tipo, int Pistas);

/// <summary>Servicios que ofrece el club.</summary>
public sealed record ServiciosClubDto(bool Escuela, bool Tpv, bool ReservaWeb, bool ReservaSms, bool ReservaTelefono, bool OrganizaPartidos);

/// <summary>Ficha de un club (<c>GET /api/v1/clubes/{id}</c>): contacto, situación, pistas, servicios e imágenes.</summary>
public sealed record ClubDetalleDto(
    string IdClub, string Nombre, int? IdProvincia, string? Provincia, string? Localidad, string? Direccion,
    string? CodigoPostal, IReadOnlyList<string>? Telefonos, IReadOnlyList<string>? Emails, string? Web,
    decimal? Latitud, decimal? Longitud, IReadOnlyList<InstalacionDto>? Instalaciones, ServiciosClubDto? Servicios,
    IReadOnlyList<string>? Imagenes, string? LogoUrl);

/// <summary>Documento de un apartado de normativa (<c>DocumentoWebDto</c>): estatutos, reglamentos, memorias…</summary>
public sealed record DocumentoWebDto(string Titulo, string? Revision, string? Url, string? Tipo);

/// <summary>Documentos de una categoría, en el orden de la web (<c>DocumentosCategoriaDto</c>).</summary>
public sealed record DocumentosCategoriaDto(string Categoria, IReadOnlyList<DocumentoWebDto> Elementos);

/// <summary>Circular de la FEP (<c>CircularDto</c>).</summary>
public sealed record CircularDto(int Id, string Referencia, string? Asunto, DateTime? Fecha, string? Url);

/// <summary>Galería de fotos o vídeos (<c>GaleriaDto</c>).</summary>
/// <param name="Tipo">fotos o videos.</param>
/// <param name="Categoria">absoluto, menores, veteranos, mujer o varios.</param>
public sealed record GaleriaDto(int Id, string Titulo, DateTime? Fecha, string? Tipo, string? Categoria, string? PortadaUrl, string? UrlExterna);

/// <summary>Foto o vídeo de una galería (<c>ElementoGaleriaDto</c>).</summary>
public sealed record ElementoGaleriaDto(string? Url, string? Subtitulo, string? YoutubeId);

/// <summary>Galería con sus fotos o vídeos (<c>GaleriaDetalleDto</c>).</summary>
public sealed record GaleriaDetalleDto(GaleriaDto Galeria, IReadOnlyList<ElementoGaleriaDto> Elementos);
