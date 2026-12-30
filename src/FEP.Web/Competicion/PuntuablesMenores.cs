using System.Globalization;
using FEP.Web.Api;

namespace FEP.Web.Competicion;

/// <summary>
/// Pruebas de cada federación autonómica que puntúan en el ranking de menores de la FEP, de la relación que envía Competición.
/// Está aquí porque la mayoría de las federaciones no carga su calendario en la gestión. Se une a lo que da la API: la prueba que ya
/// está se completa (fechas, sede si falta y que puntúa) y la que no está se añade.
/// </summary>
/// <param name="Tipo">Clave de <see cref="TipoTorneoMenores"/>: CA (nivel II), CI (nivel III o clasificatorio), PR (nivel IV) o PT (previa del Campeonato de España).</param>
/// <param name="Inicio"><c>null</c>, fecha por confirmar.</param>
/// <param name="Sede"><c>null</c>, por confirmar. «Club - Localidad» si se saben las dos.</param>
internal sealed record PuntuableMenores(int Id, int Federacion, string Tipo, DateOnly? Inicio, DateOnly? Fin, string Nombre, string? Sede);

internal static class PuntuablesMenores
{
    internal const string SedePorConfirmar = "Sede por confirmar";

    // Una línea por prueba: federación | tipo | inicio | fin | nombre | sede. En las que se juegan en dos fines de semana, el nombre dice cuáles.
    private const string Relacion2027 = """
        1|CI|2027-01-02|2027-01-05|Prueba de menores de enero|Mad4Pádel
        1|CI|2027-01-22|2027-01-24|1.º Clasificatorio autonómico · Nacional 1|
        1|CI|2027-02-19|2027-02-21|2.º Clasificatorio autonómico · Nacional 2|
        1|CI|2027-03-11|2027-03-14|Prueba de menores de marzo|
        1|CI|2027-04-09|2027-04-11|3.º Clasificatorio autonómico · Nacional 3|
        1|CI|2027-05-13|2027-05-16|Prueba de menores de mayo|
        1|CA|2027-06-03|2027-06-06|Campeonato autonómico de menores FMP|
        1|CI|2027-06-24|2027-06-27|Prueba de menores de junio|
        1|CI|2027-07-01|2027-07-04|Prueba de menores de julio|
        1|PT|2027-07-26|2027-08-01|Clasificatorio autonómico del Campeonato de España de menores|
        1|CI|2027-09-24|2027-09-26|4.º Clasificatorio autonómico · Nacional 6|
        1|CI|||Prueba de menores, con la fecha por confirmar|
        2|CI|2027-01-22|2027-01-24|1.º Clasificatorio autonómico · Nacional 1|Club Més K Pàdel - Tarragona
        2|CI|2027-02-19|2027-02-21|2.º Clasificatorio autonómico · Nacional 2|Club Pàdel Park Llavaneres - Mataró (Barcelona)
        2|CI|2027-02-26|2027-03-13|I Súper Gran Slam (26-28 feb y 12-13 mar)|
        2|CI|2027-04-09|2027-04-11|3.º Clasificatorio autonómico · Nacional 3|Club Bela Padel Center - Barcelona
        2|CI|2027-04-30|2027-05-09|II Súper Gran Slam (30 abr-2 may y 7-9 may)|
        2|CA|2027-05-28|2027-06-06|Campeonato de Cataluña benjamín, infantil y júnior (28-30 may y 4-6 jun)|
        2|CA|2027-06-11|2027-06-20|Campeonato de Cataluña alevín y cadete (11-13 jun y 18-20 jun)|
        2|CI|2027-06-27|2027-07-04|III Súper Gran Slam|
        2|CI|2027-09-03|2027-09-12|IV Súper Gran Slam (3-5 sep y 10-12 sep)|
        2|CI|2027-09-24|2027-09-26|4.º Clasificatorio autonómico · Nacional 6|Club Pàdel Cambrils - Tarragona
        2|CI|2027-10-29|2027-11-14|V Súper Gran Slam (29-31 oct y 12-14 nov)|
        3|CI|2027-01-18|2027-01-24|I CVM · Clasificatorio Nacional 1|
        3|CI|2027-02-15|2027-02-21|II CVM · Clasificatorio Nacional 2|
        3|CI|2027-03-08|2027-03-14|III CVM|
        3|CI|2027-04-05|2027-04-11|IV CVM · Clasificatorio Nacional 3|
        3|CA|2027-04-26|2027-05-02|Campeonatos territoriales de menores|
        3|CA|2027-05-10|2027-05-16|Campeonato de Euskadi de menores|
        3|PT|2027-07-26|2027-08-01|Clasificatorio autonómico del Campeonato de España de menores|
        3|CI|2027-09-20|2027-09-26|V CVM · Clasificatorio Nacional 6|
        3|CI|2027-11-08|2027-11-14|VI CVM|
        6|CI|2027-01-22|2027-01-24|1.ª prueba Circuito Andaluz · Clasificatorio Nacional 1|Global Pádel - Jerez de la Frontera
        6|CI|2027-02-12|2027-02-14|Torneo de menores Diputación de Cádiz|Global Pádel - Jerez de la Frontera
        6|CI|2027-02-19|2027-02-21|2.ª prueba Circuito Andaluz · Clasificatorio Nacional 2|Panorámico / Pádel 7 - Huelva
        6|CI|2027-03-12|2027-03-14|3.ª prueba Circuito Andaluz|Almería
        6|CI|2027-04-02|2027-04-04|Torneo de menores de Jaén|Padelaka - Jaén
        6|CI|2027-04-09|2027-04-11|4.ª prueba Circuito Andaluz · Clasificatorio Nacional 3|Club de Pádel Icónico Sports - Sevilla
        6|PR|2027-04-23|2027-04-25|Torneo de menores de Las Cabezas de San Juan|Las Cabezas de San Juan
        6|CA|2027-05-05|2027-05-09|5.ª prueba Circuito Andaluz · FIP Promises|Centro Deportivo La Quinta - Antequera
        6|CI|2027-05-14|2027-05-16|Torneo de menores de Armilla|Ciudad Deportiva, Diputación de Granada - Armilla
        6|CI|2027-05-27|2027-05-30|Torneo de menores de Alhaurín de la Torre|Pistas municipales Francis Ceballos - Alhaurín de la Torre
        6|CI|2027-06-04|2027-06-06|6.ª prueba Circuito Andaluz|Cerrado del Águila / Raquetas de Mijas - Mijas
        6|CA|2027-06-25|2027-06-27|Campeonato de Andalucía de menores|Jacaranda - Jerez de la Frontera
        6|CI|2027-07-02|2027-07-04|Torneo de menores de Málaga|Málaga
        6|CI|2027-07-09|2027-07-11|Torneo de menores de Huelva|Panorámico - Huelva
        6|PR|2027-07-23|2027-07-25|Torneo de menores Reyes Magos|Las Salinas - San Fernando
        6|PT|2027-07-26|2027-08-01|Clasificatorio autonómico del Campeonato de España de menores|Centro Deportivo La Quinta - Antequera
        6|CI|2027-09-10|2027-09-12|7.ª prueba Circuito Andaluz|El Mirador - Marbella
        6|CI|2027-09-24|2027-09-26|8.ª prueba Circuito Andaluz · Clasificatorio Nacional 6|Córdoba
        6|CI|2027-10-29|2027-10-31|Torneo de menores de Écija|Pádel Indoor Écija - Écija
        7|CI|2027-01-08|2027-01-10|I Torneo Circuito de Menores de Asturias|World Padel Center (Ría de Avilés)
        7|CI|2027-01-22|2027-01-24|II Torneo Circuito de Menores de Asturias · Clasificatorio Nacional 1|Norpádel - Gijón
        7|CI|2027-02-19|2027-02-21|III Torneo Circuito de Menores de Asturias · Clasificatorio Nacional 2|Pádel Soto - Llaneras
        7|CI|2027-03-12|2027-03-14|IV Torneo Circuito de Menores de Asturias|Pádel Oviedo
        7|CI|2027-04-09|2027-04-11|V Torneo Circuito de Menores de Asturias · Clasificatorio Nacional 3|Lateral - Avilés
        7|CA|2027-05-07|2027-05-09|Campeonato de Asturias de menores|Padel Tech - Noreña
        7|CI|2027-06-25|2027-06-27|VI Torneo Circuito de Menores de Asturias|Iberpádel - Llaneras
        7|PT|2027-07-26|2027-08-01|Clasificatorio autonómico del Campeonato de España de menores|WPC - Avilés
        7|CI|2027-09-24|2027-09-26|VII Torneo Circuito de Menores de Asturias · Clasificatorio Nacional 6|Pal Pádel - Langreo
        8|CI|2027-01-22|2027-01-24|1.º Clasificatorio autonómico · Nacional 1|
        8|CI|2027-02-19|2027-02-21|2.º Clasificatorio autonómico · Nacional 2|
        8|CI|2027-04-09|2027-04-11|3.º Clasificatorio autonómico · Nacional 3|
        8|PT|2027-07-26|2027-08-01|Clasificatorio autonómico del Campeonato de España de menores|
        8|CI|2027-09-24|2027-09-26|4.º Clasificatorio autonómico · Nacional 6|
        9|CI|2027-01-22|2027-01-24|1.º Clasificatorio autonómico · Nacional 1|
        9|CI|2027-02-19|2027-02-21|2.º Clasificatorio autonómico · Nacional 2|
        9|CI|2027-04-09|2027-04-11|3.º Clasificatorio autonómico · Nacional 3|
        9|CI|||Torneo de menores, por definir entre el 8-11 y el 15-18 de julio|
        9|PT|2027-07-26|2027-08-01|Clasificatorio autonómico del Campeonato de España de menores|
        9|CI|2027-09-24|2027-09-26|4.º Clasificatorio autonómico · Nacional 6|
        9|CI|2027-10-24|2027-10-24|Torneo de menores de octubre|
        10|CI|2027-01-08|2027-01-10|1.ª prueba Circuito Navarro|Navarra Máster Pádel Club - Mutilva
        10|CI|2027-01-22|2027-01-24|2.ª prueba Circuito Navarro · Clasificatorio Nacional 1|La Bandeja Pádel Club - Mutilva
        10|CI|2027-02-19|2027-02-21|3.ª prueba Circuito Navarro · Clasificatorio Nacional 2|Itaroa PSSC - Huarte
        10|CI|2027-04-09|2027-04-11|4.ª prueba Circuito Navarro · Clasificatorio Nacional 3|Pádel Reyno de Navarra - Beriáin
        10|CI|2027-05-14|2027-05-16|5.ª prueba Circuito Navarro|La Bandeja Pádel Club - Mutilva
        10|CA|2027-06-18|2027-06-20|Campeonato navarro de menores|Itaroa Pablo Semprún Sport Center - Huarte
        10|PT|2027-07-26|2027-08-01|6.ª prueba Circuito Navarro · Clasificatorio del Campeonato de España|Pádel Reyno de Navarra - Beriáin
        10|CI|2027-09-24|2027-09-26|7.ª prueba Circuito Navarro · Clasificatorio Nacional 6|Itaroa Pablo Semprún Sport Center - Huarte
        10|CI|2027-11-12|2027-11-14|8.ª prueba Circuito Navarro|Pádel Reyno de Navarra - Beriáin
        11|CI|2027-01-22|2027-01-24|1.º Clasificatorio autonómico · Nacional 1|Paddel Plaza
        11|CI|2027-02-19|2027-02-21|2.º Clasificatorio autonómico · Nacional 2|Urban Sport Zaragoza
        11|CI|2027-03-12|2027-03-14|CAM 3 · Circuito Aragonés de Menores|Indoor Huesca
        11|CI|2027-04-09|2027-04-11|3.º Clasificatorio autonómico · Nacional 3|Montecanal Centro Deportivo
        11|CA|2027-06-25|2027-06-27|CAM 6 · Campeonato de Aragón por parejas de menores|Ranillas Soccerworld
        11|PT|2027-07-26|2027-08-01|Clasificatorio autonómico del Campeonato de España de menores|Pádel Zaragoza
        11|CI|2027-09-10|2027-09-12|CAM 8 · Circuito Aragonés de Menores|Pádel Indoor Aragón
        11|CI|2027-09-24|2027-09-26|4.º Clasificatorio autonómico · Nacional 6|Real Zaragoza Club de Tenis
        11|CI|2027-11-12|2027-11-14|CAM 11 · Circuito Aragonés de Menores|Pádel Figueruelas
        12|CI|2027-01-23|2027-01-24|Circuito Burger King de Menores · Clasificatorio Nacional 1|Es+Pádel - Mérida
        12|CI|2027-02-20|2027-02-21|Circuito Burger King de Menores · Clasificatorio Nacional 2|C.P. El Encinar - Cáceres
        12|CI|2027-04-09|2027-04-11|Circuito Burger King de Menores · Clasificatorio Nacional 3|Padelmérida - Mérida
        12|CA|2027-05-01|2027-05-02|Campeonato de Extremadura de menores por parejas|Es+Pádel - Mérida
        12|CI|2027-05-29|2027-05-30|Circuito Burger King de Menores|S.H.L. - Badajoz
        12|CI|2027-07-03|2027-07-04|Circuito Burger King de Menores|Liceo Sportcenter - Plasencia
        12|PT|2027-07-26|2027-08-01|Clasificatorio autonómico del Campeonato de España de menores|
        12|CI|2027-09-25|2027-09-26|4.º Clasificatorio autonómico · Nacional 6|Ochentasport - Badajoz
        12|CI|2027-10-16|2027-10-17|Circuito Burger King de Menores|CTYP Navalmoral - Navalmoral de la Mata
        12|CI|2027-11-27|2027-11-28|Circuito Burger King de Menores|Atavas / Padelcenter - Don Benito
        13|CI|2027-01-22|2027-01-24|1.º Clasificatorio autonómico · Nacional 1|IMD Santander - Santander
        13|CI|2027-02-19|2027-02-21|2.º Clasificatorio autonómico · Nacional 2|
        13|CI|2027-04-09|2027-04-11|3.º Clasificatorio autonómico · Nacional 3|
        13|CI|2027-05-07|2027-05-09|4.ª prueba Circuito Cántabro de Menores|
        13|CA|2027-06-25|2027-06-27|5.ª prueba · Campeonato regional de menores|
        13|CI|2027-07-16|2027-07-18|6.ª prueba Circuito Cántabro de Menores|
        13|PT|2027-07-26|2027-08-01|7.ª prueba · Clasificatorio autonómico del Campeonato de España|
        13|CI|2027-08-20|2027-08-22|8.ª prueba Circuito Cántabro de Menores|
        13|CI|2027-09-24|2027-09-26|9.ª prueba Circuito Cántabro de Menores · Clasificatorio Nacional 6|
        13|CI|2027-10-15|2027-10-17|10.ª prueba Circuito Cántabro de Menores|
        14|CI|2027-01-22|2027-01-24|1.º Clasificatorio autonómico FPCV · Nacional 1|
        14|CI|2027-02-19|2027-02-21|2.º Clasificatorio autonómico FPCV · Nacional 2|
        14|CI|2027-03-12|2027-03-14|Torneo autonómico de menores FPCV n.º 3|
        14|CI|2027-04-09|2027-04-11|3.º Clasificatorio autonómico FPCV · Nacional 3|
        14|CI|2027-05-07|2027-05-09|Torneo autonómico de menores FPCV n.º 5|
        14|CA|2027-06-18|2027-06-20|Campeonato autonómico de menores FPCV|
        14|PT|2027-07-26|2027-08-01|Previa territorial del Campeonato de España|
        14|CI|2027-09-24|2027-09-26|4.º Clasificatorio autonómico FPCV · Nacional 6|
        14|CI|2027-10-15|2027-10-17|Torneo autonómico de menores FPCV n.º 9|
        14|CI|2027-11-05|2027-11-07|Torneo autonómico de menores FPCV n.º 10|
        15|CI|2027-01-22|2027-01-24|1.º Clasificatorio autonómico · Nacional 1|Pádel Indoor - Las Torres de Cotillas
        15|CI|2027-02-19|2027-02-21|2.º Clasificatorio autonómico · Nacional 2|Villaescusa Sport - San Javier
        15|CI|2027-03-12|2027-03-14|Autonómico 1|Padelón - Murcia
        15|CI|2027-04-09|2027-04-11|3.º Clasificatorio autonómico · Nacional 3|Club de Tenis Torre Pacheco - Torre Pacheco
        15|CI|2027-05-07|2027-05-09|Autonómico 2|MMGR Mar Menor Golf Resort
        15|CI|2027-06-11|2027-06-13|Autonómico 3|Club Montepádel - Murcia
        15|PT|2027-07-26|2027-08-01|Clasificatorio autonómico del Campeonato de España de menores|Tupádel - Sucina
        15|CI|2027-08-20|2027-08-22|Autonómico 4|Pinatar Arena - San Pedro del Pinatar
        15|CI|2027-09-24|2027-09-26|4.º Clasificatorio autonómico · Nacional 6|Real Sociedad Club de Campo - Murcia
        15|CA|2027-10-15|2027-10-17|Campeonato autonómico de menores|Club Cordillera - Murcia
        17|CI|2027-01-22|2027-01-24|I Prueba Circuito de Menores · Clasificatorio Nacional 1|Indoor Manacor / Rafa Nadal Sports - Manacor
        17|PR|2027-01-22|2027-01-24|I Prueba Circuito Iniciación de Menores|Indoor Manacor / Rafa Nadal Sports - Manacor
        17|CI|2027-02-19|2027-02-21|II Prueba Circuito de Menores · Clasificatorio Nacional 2|Smash Pádel - Alcúdia
        17|PR|2027-02-19|2027-02-21|II Prueba Circuito Iniciación de Menores|Smash Pádel - Alcúdia
        17|CI|2027-03-11|2027-03-14|FIP Promises One Palma de Mallorca|Palma de Mallorca
        17|CI|2027-03-26|2027-03-28|III Prueba Circuito de Menores|Freedom
        17|CI|2027-04-09|2027-04-11|IV Prueba Circuito de Menores · Clasificatorio Nacional 3|Club Fit Point
        17|PR|2027-04-09|2027-04-11|III Prueba Circuito Iniciación de Menores|Club Fit Point
        17|CI|2027-05-14|2027-05-16|V Prueba Circuito de Menores|Nou Poliesportiu Sa Cabana
        17|CA|2027-06-25|2027-06-27|VI Prueba Circuito de Menores · Campeonato de Baleares|Club Fit Point
        17|PT|2027-07-26|2027-08-01|VII Prueba Circuito de Menores · Clasificatorio del Campeonato de España|Freedom
        17|CI|2027-09-24|2027-09-26|VIII Prueba Circuito de Menores · Clasificatorio Nacional 6|Smash Pádel Colonia
        17|PR|2027-09-24|2027-09-26|IV Prueba Circuito Iniciación de Menores|Smash Pádel Colonia
        17|CI|2027-12-11|2027-12-14|X Prueba Circuito de Menores|Udyr Sport
        18|CI|2027-01-22|2027-01-24|Clasificatorio de Canarias · Nacional 1|Tenerife
        18|CI|2027-02-05|2027-02-07|Torneo de menores 1|
        18|CI|2027-02-19|2027-02-21|Clasificatorio de Canarias · Nacional 2|Tenerife
        18|CI|2027-03-12|2027-03-14|Torneo de menores Corsua|
        18|CI|2027-04-09|2027-04-11|Clasificatorio de Canarias Frimancha · Nacional 3|Gran Canaria
        18|CI|2027-05-14|2027-05-16|Torneo de menores 3|
        18|CI|2027-06-04|2027-06-06|Torneo de menores de junio|
        18|CA|2027-06-25|2027-06-27|XIII Campeonato de Canarias de menores|Gran Canaria
        18|PT|2027-07-26|2027-08-01|Clasificatorio de Canarias del Campeonato de España de menores|Tenerife
        18|CI|2027-09-24|2027-09-26|Clasificatorio de Canarias Livvo · Nacional 6|Gran Canaria
        18|CI|2027-10-01|2027-10-03|Torneo de menores 5|
        18|CI|2027-10-22|2027-10-24|Torneo de menores Otagua|
        21|CI|2027-01-22|2027-01-24|1.º Clasificatorio autonómico · Nacional 1|Saque - Palencia
        21|CI|2027-02-19|2027-02-21|2.º Clasificatorio autonómico · Nacional 2|Domus - Valladolid
        21|CI|2027-03-13|2027-03-14|Torneo nacional de menores de León|Tenis5PadelPrix - León
        21|CI|2027-04-09|2027-04-11|3.º Clasificatorio autonómico · Nacional 3|Club Raqueta - Valladolid
        21|CI|2027-05-08|2027-05-09|Torneo nacional de menores de Renedo de Esgueva|Renedo de Esgueva (Valladolid)
        21|CI|2027-06-12|2027-06-13|Torneo nacional de menores de Burgos|Padelite - Burgos
        21|CA|2027-06-26|2027-06-27|Campeonato de Castilla y León de menores|PadelYou - Salamanca
        21|CI|2027-07-10|2027-07-11|Torneo nacional de menores de Guijuelo|Guijuelo (Salamanca)
        21|PT|2027-07-31|2027-08-01|Clasificatorio autonómico del Campeonato de España de menores|PadelYou - Salamanca
        21|CI|2027-09-24|2027-09-26|4.º Clasificatorio autonómico · Nacional 6|The Players - Valladolid
        21|CI|2027-10-02|2027-10-03|Torneo nacional de menores de Aranda de Duero|Prado Sport - Aranda de Duero (Burgos)
        21|CI|2027-10-23|2027-10-24|Torneo nacional de menores de San Román de Bembibre|DST Sport Center - San Román de Bembibre (León)
        22|CI|2027-01-22|2027-01-24|1.º Clasificatorio autonómico · Nacional 1|
        22|CI|2027-02-19|2027-02-21|2.º Clasificatorio autonómico · Nacional 2|
        22|CI|2027-03-06|2027-03-07|Prueba de menores de marzo|
        22|CI|2027-04-09|2027-04-11|3.º Clasificatorio autonómico · Nacional 3|
        22|CI|2027-05-15|2027-05-16|Prueba de menores de mayo|
        22|CA|2027-06-05|2027-06-05|Campeonato regional de menores|
        22|CI|2027-09-24|2027-09-26|4.º Clasificatorio autonómico · Nacional 6|
        22|CI|2027-10-16|2027-10-17|Prueba de menores de octubre|
        22|CI|2027-11-13|2027-11-14|Prueba de menores de noviembre|
        22|CI|2027-12-11|2027-12-12|Prueba de menores de diciembre|
        """;

    private static readonly Dictionary<int, ILookup<int, PuntuableMenores>> PorAnio = new() { [2027] = Leer(Relacion2027) };

    /// <summary>Las de una federación y un año; ninguna si no hay relación de ese año.</summary>
    internal static IEnumerable<PuntuableMenores> De(int federacion, int anio) => PorAnio.TryGetValue(anio, out var r) ? r[federacion] : [];

    /// <summary>El calendario de una federación con sus puntuables de menores completadas o añadidas.</summary>
    internal static CalendarioDto Unir(CalendarioDto cal, int federacion, int anio)
    {
        var relacion = De(federacion, anio).ToList();
        if (relacion.Count == 0)
        {
            return cal;
        }
        var territorio = Federaciones.Territorio(federacion, "");
        var pruebas = cal.Pruebas.ToList();
        foreach (var r in relacion)
        {
            var inicio = r.Inicio ?? new DateOnly(anio, 1, 1);
            var fin = r.Fin ?? new DateOnly(anio, 12, 31);   // así se guardan en la gestión las que no tienen fecha
            // Se busca también fuera del grupo: alguna de menores está cargada como de veteranos.
            var i = r.Inicio is null ? -1 : pruebas.FindIndex(p => p.TipoPuntuable is null
                && (EsMenores(p) || p.Campeonato.Contains("menores", StringComparison.OrdinalIgnoreCase))
                && p.FechaInicio <= fin && (p.FechaFin ?? p.FechaInicio) >= inicio
                && PruebasMenores.Territorial(p.Campeonato, territorio)?.Tipo == r.Tipo);
            if (i < 0)
            {
                pruebas.Add(new(-r.Id, inicio, fin, r.Nombre, r.Sede ?? SedePorConfirmar, null, ["menores"], Categoria: "Menores", TipoPuntuable: r.Tipo));
                continue;
            }
            var suya = pruebas[i];
            pruebas[i] = suya with
            {
                FechaInicio = inicio,
                FechaFin = fin,
                Sede = string.IsNullOrWhiteSpace(suya.Sede) ? r.Sede ?? SedePorConfirmar : suya.Sede,
                Grupos = EsMenores(suya) ? suya.Grupos : ["menores"],
                IdCategoria = EsMenores(suya) ? suya.IdCategoria : null,
                Categoria = EsMenores(suya) ? suya.Categoria : "Menores",
                TipoPuntuable = r.Tipo,
            };
            // La misma prueba, cargada dos veces en la gestión.
            pruebas.RemoveAll(p => p.TipoPuntuable is null && EsMenores(p) && p.Campeonato == suya.Campeonato && p.FechaInicio == suya.FechaInicio && p.FechaFin == suya.FechaFin);
        }
        return cal with { Pruebas = pruebas };
    }

    private static bool EsMenores(PruebaCalendarioDto p) => p.Grupos?.Contains("menores", StringComparer.OrdinalIgnoreCase) == true;

    private static ILookup<int, PuntuableMenores> Leer(string relacion) => relacion
        .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select((linea, i) =>
        {
            var c = linea.Split('|');
            return new PuntuableMenores(i + 1, int.Parse(c[0], CultureInfo.InvariantCulture), c[1], Fecha(c[2]), Fecha(c[3]), c[4], c[5].Length == 0 ? null : c[5]);
        })
        .ToLookup(p => p.Federacion);

    private static DateOnly? Fecha(string s) => s.Length == 0 ? null : DateOnly.ParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
