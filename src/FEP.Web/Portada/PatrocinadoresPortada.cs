using FEP.Web.Api;

namespace FEP.Web.Portada;

/// <summary>
/// Las tres franjas de patrocinadores de la portada, según el nivel de cada uno en la BD (columna <c>Nivel</c> de
/// <c>SFEP_Patrocinadores</c>): principales, patrocinadores y productos homologados. Sin nivel, va a «Patrocinadores».
/// </summary>
public sealed record PatrocinadoresPortada(
    IReadOnlyList<PatrocinadorDto> Principales, IReadOnlyList<PatrocinadorDto> Patrocinadores, IReadOnlyList<PatrocinadorDto> Homologados)
{
    /// <summary>
    /// Reparte por nivel (la API ya los da por orden). Devuelve <c>null</c> si ninguno tiene nivel todavía (sistemas no ha
    /// creado la columna o comunicación no los ha clasificado): con todos en una sola franja la portada quedaría mal, así
    /// que se siguen pintando las barras de la maqueta. Los que no tienen logo no se pintan.
    /// </summary>
    internal static PatrocinadoresPortada? Construir(IEnumerable<PatrocinadorDto> patrocinadores)
    {
        var lista = patrocinadores.Where(p => !string.IsNullOrWhiteSpace(p.LogoUrl)).ToList();
        if (!lista.Exists(p => p.Nivel is not null))
        {
            return null;
        }

        return new(
            [.. lista.Where(p => p.Nivel == "principal")],
            [.. lista.Where(p => p.Nivel is null or "patrocinador")],
            [.. lista.Where(p => p.Nivel == "homologado")]);
    }
}
