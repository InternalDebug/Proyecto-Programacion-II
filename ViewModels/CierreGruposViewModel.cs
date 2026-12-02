using FairPlay.Models;
using FairPlay.Services;

namespace FairPlay.ViewModels;

/// <summary>Datos de la vista previa "Cerrar fase de grupos" (solo organizador).</summary>
public class CierreGruposViewModel
{
    public Torneo Torneo { get; set; } = null!;

    /// <summary>En orden de siembra (1 = mejor).</summary>
    public List<EquipoClasificado> Clasificados { get; set; } = new();

    /// <summary>Nombre de la primera ronda de la eliminatoria (Cuartos de final, Semifinales...).</summary>
    public string NombreRonda { get; set; } = string.Empty;

    public List<CrucePrevisto> Cruces { get; set; } = new();

    /// <summary>Se envía al confirmar para comprobar que nada cambió desde la vista previa.</summary>
    public string Firma { get; set; } = string.Empty;
}
