using FairPlay.Models;
using FairPlay.Models.Enums;

namespace FairPlay.Services;

/// <summary>
/// Reglas del cierre y la reapertura de un torneo (Paso 7). Son estáticas y puras: el servicio las usa
/// para decidir y la pantalla para saber si ofrece el botón. El servicio siempre vuelve a comprobarlas.
/// </summary>
public static class ReglasCierre
{
    /// <summary>
    /// Formatos que el organizador cierra con un botón: la Liga y el Sistema Suizo. La Copa no lo necesita:
    /// finaliza sola al decidirse la final.
    /// </summary>
    public static bool FormatoConCierreManual(FormatoTorneo formato) =>
        formato == FormatoTorneo.Liga || formato == FormatoTorneo.Suizo;

    /// <summary>
    /// Motivo por el que el torneo NO se puede cerrar ahora (null = sí se puede).
    /// "partidos" y "pendientes" cuentan solo los partidos con rival: los descansos no se juegan.
    /// "rondasGeneradas" y "numRondas" solo importan en el Sistema Suizo: no se cierra con rondas sin generar.
    /// </summary>
    public static string? MotivoNoCerrar(
        Torneo torneo, int partidos, int pendientes, int rondasGeneradas = 0, int numRondas = 0)
    {
        if (!FormatoConCierreManual(torneo.Formato))
        {
            return "Este formato no se cierra manualmente.";
        }

        if (torneo.Estado != EstadoTorneo.EnCurso)
        {
            return "Solo se puede cerrar un torneo que está En curso.";
        }

        if (partidos == 0)
        {
            return "El torneo todavía no tiene partidos.";
        }

        if (torneo.Formato == FormatoTorneo.Suizo && rondasGeneradas < numRondas)
        {
            return $"Faltan rondas por generar: van {rondasGeneradas} de {numRondas}. "
                 + "Si ya no hay rivales sin repetir, puedes terminar el torneo con las rondas jugadas.";
        }

        if (pendientes > 0)
        {
            return $"Faltan {pendientes} partido(s) por finalizar. Un partido suspendido debe volver a programarse y jugarse.";
        }

        return null;
    }

    /// <summary>Solo se reabre un torneo Finalizado cuyo formato se cierra manualmente.</summary>
    public static bool PuedeReabrir(Torneo torneo) =>
        FormatoConCierreManual(torneo.Formato) && torneo.Estado == EstadoTorneo.Finalizado;
}
