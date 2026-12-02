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

/// <summary>Calendario de una federación y un año (<c>CalendarioDto</c>).</summary>
public sealed record CalendarioDto(int Federacion, int Anio, IReadOnlyList<PruebaCalendarioDto> Pruebas);

/// <summary>Prueba del calendario (<c>PruebaCalendarioDto</c>).</summary>
/// <param name="IdTorneo">Torneo con su página, si lo tiene.</param>
/// <param name="Grupos">absoluto, menores, veteranos, silla (varios o ninguno).</param>
public sealed record PruebaCalendarioDto(
    int Id, DateOnly FechaInicio, DateOnly? FechaFin, string Campeonato, string? Sede, int? IdTorneo, IReadOnlyList<string>? Grupos);

/// <summary>Torneo en un listado (<c>TorneoResumenDto</c>).</summary>
/// <param name="FinInscripcion">Fin del plazo de inscripción, en hora de Madrid (sin zona).</param>
/// <param name="Tipo">PAREJAS, EQUIPOS…</param>
/// <param name="CartelUrl">Cartel del torneo, si lo tiene.</param>
/// <param name="Grupos">absoluto, menores, veteranos, silla (de su prueba del calendario; varios o ninguno).</param>
public sealed record TorneoResumenDto(
    int Id, string Nombre, DateOnly? FechaInicio, DateOnly? FechaFin, DateTime? FinInscripcion, string? Ciudad,
    string? Club = null, string? Tipo = null, string? CartelUrl = null, IReadOnlyList<string>? Grupos = null);

/// <summary>Licencia encontrada por el buscador (<c>LicenciaEncontradaDto</c>): solo número y nombre.</summary>
/// <param name="Numero">Número tal como se muestra («PS» delante en las de silla).</param>
public sealed record LicenciaEncontradaDto(int Licencia, string Numero, string? Nombre, string? Apellido1, string? Apellido2);

/// <summary>Resultado del buscador de licencias (<c>BusquedaLicenciasDto</c>).</summary>
/// <param name="HayMas">Había más de las que se devuelven (50): hay que afinar.</param>
public sealed record BusquedaLicenciasDto(IReadOnlyList<LicenciaEncontradaDto> Licencias, bool HayMas);

/// <summary>Un ranking de una federación (<c>RankingDto</c>).</summary>
public sealed record RankingDto(int Federacion, int Tipo, string Nombre, string? Modalidad, string? Genero, string? Categoria);

/// <summary>Puesto de un jugador en una clasificación (<c>PuestoRankingDto</c>).</summary>
/// <param name="PuntosAverage">Puntos que ordenan la clasificación.</param>
public sealed record PuestoRankingDto(int? Posicion, int Licencia, string Jugador, int? Torneos, decimal? Puntos, int? TorneosAverage, decimal? PuntosAverage);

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
public sealed record FederacionDto(int Id, string Nombre, string? Abreviatura, string? Web, string? BanderaUrl);
