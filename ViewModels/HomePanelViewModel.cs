using FairPlay.Models;
using FairPlay.Models.Enums;

namespace FairPlay.ViewModels;

/// <summary>
/// Datos del panel de inicio (Views/Home/Panel.cshtml), que ve quien tiene la sesión iniciada.
/// Solo reúne información que los servicios ya devuelven; no hace consultas.
/// </summary>
public sealed class HomePanelViewModel
{
    /// <summary>Cuántos torneos y partidos se muestran como máximo en cada bloque del panel.</summary>
    public const int MaximoTorneos = 4;
    public const int MaximoPartidos = 4;

    /// <summary>Nombre de usuario para el saludo.</summary>
    public string Usuario { get; init; } = string.Empty;

    /// <summary>Los torneos más recientes del usuario (máximo MaximoTorneos).</summary>
    public IReadOnlyList<Torneo> TorneosRecientes { get; init; } = Array.Empty<Torneo>();

    /// <summary>Cuántos torneos organiza en total.</summary>
    public int TotalTorneos { get; init; }

    /// <summary>Cuántos de esos torneos están en curso.</summary>
    public int TorneosEnCurso { get; init; }

    /// <summary>
    /// Partidos que le toca arbitrar y todavía no terminan: primero los que se están jugando y después
    /// los programados por fecha (máximo MaximoPartidos). Llegan ya con Local, Visitante, Ronda, Fase y Torneo.
    /// </summary>
    public IReadOnlyList<Partido> ProximosPartidos { get; init; } = Array.Empty<Partido>();

    /// <summary>Cuántos partidos pendientes arbitra en total (los de arriba son solo los primeros).</summary>
    public int TotalPartidosPendientes { get; init; }

    /// <summary>
    /// Arma el modelo a partir de las listas completas. Se separa en un método estático para que la
    /// vista no tenga que filtrar ni contar nada.
    /// </summary>
    /// <param name="usuario">Nombre del usuario (puede venir vacío; se muestra "usuario").</param>
    /// <param name="torneos">Torneos del organizador, del más nuevo al más antiguo.</param>
    /// <param name="arbitrados">Partidos que arbitra, ya ordenados por estado y fecha.</param>
    public static HomePanelViewModel Crear(string? usuario, IReadOnlyList<Torneo> torneos, IReadOnlyList<Partido> arbitrados)
    {
        var pendientes = arbitrados
            .Where(p => p.Estado is EstadoPartido.EnVivo or EstadoPartido.Programado)
            .ToList();

        return new HomePanelViewModel
        {
            Usuario = string.IsNullOrWhiteSpace(usuario) ? "usuario" : usuario,
            TorneosRecientes = torneos.Take(MaximoTorneos).ToList(),
            TotalTorneos = torneos.Count,
            TorneosEnCurso = torneos.Count(t => t.Estado == EstadoTorneo.EnCurso),
            ProximosPartidos = pendientes.Take(MaximoPartidos).ToList(),
            TotalPartidosPendientes = pendientes.Count
        };
    }
}
