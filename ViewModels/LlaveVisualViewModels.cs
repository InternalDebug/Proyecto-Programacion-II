using FairPlay.Models;

namespace FairPlay.ViewModels;

// Modelos de los parciales de la llave (Views/Eliminatoria/_CruceLlave y _FilaCruce).
// Solo llevan a la vista lo que cada parcial dibuja; no tienen lógica de negocio.

/// <summary>Datos de _CruceLlave: el cruce (con sus equipos, ganador y partidos ya cargados) y su contexto.</summary>
/// <param name="Cruce">El cruce a dibujar.</param>
/// <param name="NombreRonda">"Cuartos de final", "Final"... (para el nombre accesible de la tarjeta).</param>
/// <param name="CodigoTorneo">Código del torneo, para armar el enlace a cada partido.</param>
/// <param name="EsFinal">true si es el último cruce de la llave (se dibuja destacado).</param>
public sealed record CruceLlaveModelo(Cruce Cruce, string NombreRonda, string CodigoTorneo, bool EsFinal);

/// <summary>Datos de _FilaCruce: un equipo dentro de la tarjeta (escudo, nombre, marcador y si ganó).</summary>
/// <param name="Equipo">El equipo, o null si todavía está por definir.</param>
/// <param name="Goles">Goles (en ida y vuelta, el global). Null si todavía no hay marcador.</param>
/// <param name="Penales">Penales de este equipo, o null si no hubo.</param>
/// <param name="Ganador">true si este equipo ganó el cruce.</param>
public sealed record FilaCruceModelo(Equipo? Equipo, int? Goles, int? Penales, bool Ganador);
