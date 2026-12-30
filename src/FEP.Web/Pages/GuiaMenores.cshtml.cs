using FEP.Web.Competicion;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Guía del circuito de menores para las familias: categorías, cómo se entra en un nacional, inscripción, Campeonato de
/// España, Máster, ranking y día del partido. El texto es de la temporada <see cref="Norma"/>; al cambiar de temporada hay que revisarlo.
/// </summary>
public sealed class GuiaMenoresModel(ContenidoCompeticion contenido) : PageModel
{
    internal TemporadaMenores Norma { get; private set; } = TemporadaMenores.Todas[0];

    /// <summary>Año de nacimiento que sale elegido.</summary>
    public const int EdadDeEjemplo = 13;

    public void OnGet() => Norma = TemporadaMenores.Vigente(contenido.Ahora.Year);
}
