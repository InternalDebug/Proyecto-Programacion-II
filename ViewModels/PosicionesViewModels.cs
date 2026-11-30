using FairPlay.Models;
using FairPlay.Services;

namespace FairPlay.ViewModels;

/// <summary>Datos de la pantalla "Tabla de posiciones" (pública para quien conozca el código).</summary>
public class PosicionesViewModel
{
    public Torneo Torneo { get; set; } = null!;

    /// <summary>Una tabla por fase (o por grupo).</summary>
    public List<TablaFase> Tablas { get; set; } = new();

    /// <summary>Solo tiene valor con el torneo Finalizado.</summary>
    public FilaPosicion? Campeon { get; set; }
}

/// <summary>Datos de la pantalla "Goleadores".</summary>
public class GoleadoresViewModel
{
    public Torneo Torneo { get; set; } = null!;

    public List<FilaGoleador> Filas { get; set; } = new();
}

/// <summary>Datos de la pantalla "Disciplina".</summary>
public class DisciplinaViewModel
{
    public Torneo Torneo { get; set; } = null!;

    public List<FilaDisciplinaEquipo> Equipos { get; set; } = new();

    public List<FilaDisciplinaJugador> Jugadores { get; set; } = new();
}
