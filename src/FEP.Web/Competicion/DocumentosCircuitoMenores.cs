namespace FEP.Web.Competicion;

/// <summary>
/// Documentos de la web del circuito de menores (Info-General y las páginas de cada año, de 2013 a 2019, y el dosier de prensa), que ya no se
/// actualizaban. Solo se enlazan: llevan nombres de jugadores y jugadoras menores, así que no se copian a este repositorio.
/// Al apagar aquella web hay que pasar los archivos a otra carpeta del servidor y cambiar <see cref="Circuito"/>.
/// </summary>
public static class DocumentosCircuitoMenores
{
    /// <summary>Carpeta de los documentos. Va por http porque la web del circuito no responde por https.</summary>
    private const string Circuito = "http://circuitomenores.padelfederacion.es/docs/";

    private const string Microsites = "https://www.padelfederacion.es/Paginas/Microsites/";

    private const string Noticias = "https://www.padelfederacion.es/Paginas/Noticias/";

    /// <summary>Documentos de un apartado (un año o la normativa).</summary>
    public sealed record Grupo(string Titulo, IReadOnlyList<(string Texto, string Url)> Documentos);

    public static IReadOnlyList<Grupo> Todos { get; } =
    [
        new("Normativa (2015 y 2016)",
        [
            ("Modificaciones de la Normativa Técnica de Menores (Comisión Delegada, 21/03/2016)", Circuito + "Modificaciones%20NT%20Menores%20C%20D%20marzo%202016.pdf"),
            ("Modificaciones aprobadas en la Comisión Delegada del 15/12/2014", Circuito + "cambiosmenores2015aprobadosCD.pdf"),
            ("Apartado 18 de la Normativa Técnica de la FEP", Circuito + "cAPITULO18Normativa.pdf"),
        ]),
        new("Dosier y nota de prensa",
        [
            ("Dosier del Circuito Nacional de Menores adidas", Noticias + "Dosier%20Circuito%20Nacional%20de%20Menores%20adidas.pdf"),
            ("Nota de prensa del Circuito Nacional de Menores adidas", Noticias + "NP%20Circuito%20Nacional%20de%20Menores%20adidas.pdf"),
        ]),
        new("2019",
        [
            ("Informe del ciclo 1 y plazas del ciclo 2", Circuito + "Informe%20ciclo1%202019%20y%20plazas%20ciclo%202.pdf"),
        ]),
        new("2018",
        [
            ("Plazas del TyC Premium 3", Circuito + "Plazas_obtenidas_para_TyC_Premium3_2018.pdf"),
            ("Participación del ciclo 2", Circuito + "Participacion_Ciclo2_2018_270418.pdf"),
            ("Estrellas del ciclo 2", Circuito + "Estrellas_Ciclo2_2018.pdf"),
            ("Plazas del TyC Premium 2", Circuito + "Plazas_obtenidas_para_TyC_Premium2_2018.pdf"),
            ("Informe del ciclo 1", Circuito + "Participacion_Ciclo1_2018_020318.pdf"),
        ]),
        new("2017",
        [
            ("Participación del ciclo 3", Circuito + "Resumen_participaci%F3n_3er_ciclo_2017.pdf"),
            ("Plazas del TyC Premium 3 (14 de junio)", Circuito + "Plazas_obtenidas_para_TyC_Premium3_14jUNIO.pdf"),
            ("Informe final del ciclo 2 y plazas del ciclo 3", Circuito + "Informe%20Final%20ciclo%202%202017%20y%20plazas%20ciclo%203.pdf"),
            ("Participación del ciclo 2", Circuito + "Resumen%20participaci%F3n%202do%20ciclo%202017%205%20abril.pdf"),
            ("Plazas del TyC Premium 2 (6 de abril)", Circuito + "Plazas%20obtenidas%20para%20el%20TyC%20Premium2%206abril.pdf"),
            ("Informe final del ciclo 1 y plazas del ciclo 2", Circuito + "Informe_Final_ciclo1_2017_y_plazas_ciclo2.pdf"),
            ("Plazas del TyC Premium 1 (10 de febrero)", Circuito + "PlazasobtenidasparaeTyCPremium1feb10.pdf"),
            ("Informe final de 2016 y plazas del ciclo 1 de 2017", Circuito + "Informe%20Final%20Menores%202016%20y%20plazas%202017%20-%20ciclo%201.pdf"),
        ]),
        new("2016",
        [
            ("Informe final del ciclo 3", Circuito + "Informe_Final_tercer_ciclo_clasificatorio_2016.pdf"),
            ("Plazas del TyC Premium 3 (31 de mayo)", Circuito + "PlazasobtenidasTyCPremium3_31-mayo.pdf"),
            ("Informe final del ciclo 2 y plazas del ciclo 3", Circuito + "Informe_Final_ciclo2_2016yplazas_ciclo3.pdf"),
            ("Plazas del TyC Premium 2 (19 de abril)", Circuito + "Plazas_obtenidas_TyC_Premium2_19abr.pdf"),
            ("Informe final del ciclo 1 y plazas del ciclo 2", Circuito + "Informe_Final_ciclo1_2016_y_plazas_ciclo2.pdf"),
            ("Evolución del circuito de menores", Circuito + "InfCircuitodeMenores.pdf"),
            ("Comparativa de los TyC desde 2009", Circuito + "InfTyCs.pdf"),
            ("Participación del ciclo 1 (provisional, 5 de febrero)", Circuito + "ParticipacionCiclo1-2016(provisional%20feb-5).pdf"),
            ("Plazas del TyC Premium 1 (18 de febrero)", Circuito + "Plazas_TyCPremium1(18-feb).pdf"),
            ("Informe final de 2015 y plazas del ciclo 1 de 2016", Circuito + "Informe_Final_Menores_2015_Y_plazas_2016ciclo1.pdf"),
        ]),
        new("2015",
        [
            ("Plazas del TyC Premium 3", Circuito + "Plazas_obtenidas_TyCPremium3_2015.pdf"),
            ("Informe final del ciclo 2 y plazas del ciclo 3", Circuito + "Inf_Final_Menores_ciclo2_2015yplazas_ciclo3.pdf"),
            ("Plazas del TyC Premium 2", Circuito + "Plazas_obtenidas_TyCPremium2_2015_Def.pdf"),
            ("Informe final del ciclo 1 y plazas del ciclo 2", Circuito + "Inf_Final_Menores_CIclo1_%202015_y_plazas_ciclo2.pdf"),
            ("Informe final de 2014 y plazas del ciclo 1 de 2015", Circuito + "Informe_Final_Menores_2014_plazas_2015-ciclo1.pdf"),
            ("Plazas del TyC Premium 1", Circuito + "PlazasObtenidasTyCPremium1adidasTarragona200215.pdf"),
        ]),
        new("2014",
        [
            ("Informe del ciclo 3 y evolución 2009-2014", Circuito + "Inf_Final_Menores_Ciclo3_2014.pdf"),
            ("Plazas del TyC Premium 3", Circuito + "Plazas_Tyc_Premium3.pdf"),
            ("Informe final del ciclo 2 y plazas del ciclo 3", Circuito + "Inf_Final_Menoresciclo2_2014_y_plazas_ciclo3.pdf"),
            ("Plazas del TyC Premium 2", Circuito + "Plazas_Tyc_Premium2.pdf"),
            ("Informe del ciclo 2 y evolución 2009-2014", Circuito + "Inf_Final_Menores_ciclo2_2014.pdf"),
            ("Informe final del ciclo 1 y plazas del ciclo 2", Circuito + "Inf.%20Final%20Menores%20ciclo1%202014%20y%20plazas%20ciclo2.pdf"),
            ("Informe del ciclo 1 y evolución 2009-2014", Circuito + "InfFinalMenoresciclo12014yevol.pdf"),
            ("Plazas del ciclo 1", Circuito + "Informe%20Final%20Menores%202013%20y%20plazas%202014%20-%20ciclo%201.pdf"),
            ("Plazas del TyC Premium 1", Circuito + "Plazas%20obtenidas%20para%20el%20TyC%20Premium1.pdf"),
            ("Calendario de las federaciones territoriales, ciclos 1, 2 y 3", Circuito + "Calendario%20territoriales.pdf"),
        ]),
        new("2013",
        [
            ("Condiciones especiales de júnior femenino", Microsites + "Condiciones%20Junior%20Femenino.pdf"),
            ("Plazas del ciclo 1", Microsites + "Inf.%20Final%20Menores%20ciclo%203%202012%20y%20asignaci%C3%B3n%20de%20plazas.pdf"),
            ("Tabla de participación de 2012", Microsites + "Anexo%201%20-%20Tabla%20de%20participaci%C3%B3n.pdf"),
            ("Plazas del TyC Premium 1", Microsites + "Plazas%20obtenidas%20para%20el%20TyC%20Premium1%202013%20(7).pdf"),
            ("Participación del ciclo 1", Microsites + "Resumen%20participaci%C3%B3n%201er%20ciclo%202013.pdf"),
            ("Resumen del ciclo 1 y plazas del ciclo 2", Microsites + "Inf.%20Final%20Menores%20ciclo%201%202013%20y%20plazas%20ciclo%202.pdf"),
            ("Plazas del TyC Premium 2", Microsites + "Plazas%20obtenidas%20para%20el%20TyC%20Premium%202%202013(9).pdf"),
            ("Participación del ciclo 2", Microsites + "Resumen%20participaci%C3%B3n%202do%20ciclo%20clasificatorio%202013(5).pdf"),
            ("Resumen del ciclo 2 y plazas del ciclo 3", Microsites + "Inf.%20Final%20Menores%20ciclo%202%202013%20y%20plazas%20ciclo%203.pdf"),
            ("Plazas del TyC Premium 3", Microsites + "Plazas%20obtenidas%20para%20el%20TyC%20Premium%203%202013(8).pdf"),
            ("Participación del ciclo 3", Microsites + "Resumen%20participaci%C3%B3n%203er%20ciclo%202013(2).pdf"),
        ]),
    ];
}
