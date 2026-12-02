using FairPlay.Models;
using FairPlay.Services;

namespace FairPlay.ViewModels;

/// <summary>Datos de la vista previa "Generar siguiente ronda" del Sistema Suizo (solo organizador).</summary>
public class SiguienteRondaViewModel
{
    public Torneo Torneo { get; set; } = null!;

    /// <summary>Número de la ronda que se va a generar.</summary>
    public int NumeroRonda { get; set; }

    /// <summary>Rondas que tendrá el torneo en total.</summary>
    public int TotalRondas { get; set; }

    public List<PartidoPrevisto> Partidos { get; set; } = new();

    /// <summary>Se envía al confirmar para comprobar que nada cambió desde la vista previa.</summary>
    public string Firma { get; set; } = string.Empty;
}
