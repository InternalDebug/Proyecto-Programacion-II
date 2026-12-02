using FairPlay.Models;
using FairPlay.Models.Enums;

namespace FairPlay.Services;

/// <summary>Lo que el organizador elige al armar la fase de grupos.</summary>
public record ConfiguracionGrupos(int NumeroGrupos, int ClasificanPorGrupo);

/// <summary>
/// Reglas de la fase de grupos del formato Grupos + Copa (entrega D). Igual que ReglasPartido o ReglasCierre,
/// son estáticas y puras: no consultan la base de datos. Las comparten los servicios y las vistas, y el
/// servicio SIEMPRE vuelve a comprobarlas (un POST puede enviarse a mano).
///
/// Reglas decididas:
///   - Mínimo 2 grupos, 3 equipos por grupo y 4 clasificados en total.
///   - Los tamaños de los grupos se diferencian como máximo en un equipo.
///   - En cada grupo queda al menos un equipo eliminado.
///   - Cerrada la fase de grupos, sus partidos ya no cambian (ni estados ni eventos).
/// </summary>
public static class ReglasGrupos
{
    public const int MinGrupos = 2;

    /// <summary>Los grupos se nombran con letras (Grupo A ... Grupo Z).</summary>
    public const int MaxGruposConLetra = 26;

    public const int MinEquiposPorGrupo = 3;

    public const int MinClasificadosTotal = 4;

    /// <summary>Equipos mínimos para jugar Grupos + Copa (2 grupos de 3).</summary>
    public const int MinEquiposTotal = MinGrupos * MinEquiposPorGrupo;

    public const string MensajePartidoBloqueado =
        "La fase de grupos ya está cerrada: sus partidos no se pueden cambiar. "
        + "Si la eliminatoria todavía no empezó, el organizador puede reabrir la fase de grupos.";

    // ------------------------------------------------------------------
    // Configuración y reparto
    // ------------------------------------------------------------------

    /// <summary>Cuántos grupos se pueden formar como máximo con esa cantidad de equipos.</summary>
    public static int MaxGrupos(int equipos) => Math.Min(equipos / MinEquiposPorGrupo, MaxGruposConLetra);

    /// <summary>1 -> "Grupo A", 2 -> "Grupo B"... ('A' + 1 es 'B' porque las letras son números por dentro).</summary>
    public static string NombreGrupo(int numero) => $"Grupo {(char)('A' + numero - 1)}";

    /// <summary>
    /// Valores con los que aparece el formulario: grupos de unos 4 equipos y 2 clasificados por grupo.
    /// Para cualquier cantidad desde 6 equipos el resultado cumple las reglas.
    /// </summary>
    public static ConfiguracionGrupos ConfiguracionSugerida(int equipos)
    {
        int grupos = Math.Clamp(equipos / 4, MinGrupos, Math.Max(MinGrupos, MaxGrupos(equipos)));

        return new ConfiguracionGrupos(grupos, 2);
    }

    /// <summary>
    /// Grupo (1, 2, 3...) del equipo que ocupa el lugar "indice" (desde 0) en una lista: se reparte uno a
    /// cada grupo y se vuelve a empezar. Así los grupos quedan siempre parejos.
    /// </summary>
    public static int GrupoParaIndice(int indice, int numeroGrupos) => indice % numeroGrupos + 1;

    /// <summary>Motivo por el que la configuración no es válida (null = es válida).</summary>
    public static string? ValidarConfiguracion(int equipos, ConfiguracionGrupos configuracion)
    {
        if (equipos < MinEquiposTotal)
        {
            return $"Grupos + Copa necesita al menos {MinEquiposTotal} equipos aprobados (hay {equipos}).";
        }

        var (grupos, clasifican) = configuracion; // "deconstrucción": saca los dos datos del record

        int maximo = MaxGrupos(equipos);

        if (grupos < MinGrupos || grupos > maximo)
        {
            return maximo == MinGrupos
                ? $"Con {equipos} equipos solo puedes formar {MinGrupos} grupos."
                : $"Con {equipos} equipos puedes formar de {MinGrupos} a {maximo} grupos.";
        }

        // Con grupos parejos, el grupo más pequeño tiene la división entera.
        int menor = equipos / grupos;

        if (clasifican < 1 || clasifican > menor - 1)
        {
            return $"Pueden clasificar de 1 a {menor - 1} equipo(s) por grupo: en cada grupo debe quedar al menos "
                 + $"un eliminado (el grupo más pequeño tiene {menor} equipos).";
        }

        if (grupos * clasifican < MinClasificadosTotal)
        {
            return $"Deben clasificar al menos {MinClasificadosTotal} equipos en total y ahora serían "
                 + $"{grupos * clasifican}. Aumenta los clasificados por grupo o el número de grupos.";
        }

        return null;
    }

    /// <summary>
    /// Motivo por el que el reparto de equipos no es válido (null = es válido). Cada equipo debe estar en un
    /// grupo existente y entre el grupo más grande y el más pequeño no puede haber más de un equipo.
    /// </summary>
    public static string? ValidarReparto(IReadOnlyList<PosicionEquipo> posiciones, int numeroGrupos)
    {
        if (posiciones.Any(p => p.Grupo < 1 || p.Grupo > numeroGrupos))
        {
            return $"Con {numeroGrupos} grupos, cada equipo debe estar entre el {NombreGrupo(1)} y el "
                 + $"{NombreGrupo(numeroGrupos)}.";
        }

        // Se cuenta grupo por grupo (también los que hayan quedado vacíos).
        var tamanos = Enumerable.Range(1, numeroGrupos)
            .Select(g => posiciones.Count(p => p.Grupo == g))
            .ToList();

        if (tamanos.Max() - tamanos.Min() > 1)
        {
            var detalle = string.Join(", ", tamanos.Select((cantidad, i) => $"{NombreGrupo(i + 1)}: {cantidad}"));

            return $"Los grupos deben quedar parejos (como máximo un equipo de diferencia). Ahora: {detalle}.";
        }

        return null;
    }

    // ------------------------------------------------------------------
    // Bloqueo, cierre y reapertura
    // ------------------------------------------------------------------

    /// <summary>
    /// ¿Es un partido de una fase de grupos ya cerrada? Entonces no cambia: la eliminatoria se armó con esos
    /// resultados. Requiere el partido con Ronda -> Fase -> Torneo cargados (PartidoDeTorneo lo hace).
    /// El patrón "is { ... }" da false si algo de esa cadena es null.
    /// </summary>
    public static bool PartidoBloqueado(Partido partido) =>
        partido.Ronda?.Fase is
        {
            Tipo: TipoFase.Liga,
            Estado: EstadoFase.Cerrada,
            Torneo.Formato: FormatoTorneo.GruposCopa
        };

    /// <summary>
    /// Motivo por el que NO se puede cerrar la fase de grupos (null = sí se puede).
    /// "partidos" y "pendientes" cuentan solo los partidos con rival: los descansos no se juegan.
    /// </summary>
    public static string? MotivoNoCerrar(Torneo torneo, Fase? faseGrupos, int partidos, int pendientes)
    {
        if (torneo.Formato != FormatoTorneo.GruposCopa)
        {
            return "Este formato no tiene fase de grupos.";
        }

        if (torneo.Estado != EstadoTorneo.EnCurso)
        {
            return "La fase de grupos solo se cierra con el torneo En curso.";
        }

        if (faseGrupos is null || partidos == 0)
        {
            return "El torneo todavía no tiene partidos de grupos.";
        }

        if (faseGrupos.Estado == EstadoFase.Cerrada)
        {
            return "La fase de grupos ya está cerrada.";
        }

        if (pendientes > 0)
        {
            return $"Faltan {pendientes} partido(s) de grupos por finalizar. "
                 + "Un partido suspendido debe volver a programarse y jugarse.";
        }

        return null;
    }

    /// <summary>
    /// Motivo por el que NO se puede reabrir la fase de grupos (null = sí se puede). Reabrir borra la
    /// eliminatoria, así que solo se permite mientras no se haya jugado nada en ella.
    /// </summary>
    public static string? MotivoNoReabrir(Torneo torneo, Fase? faseGrupos, bool eliminatoriaConActividad)
    {
        if (torneo.Formato != FormatoTorneo.GruposCopa)
        {
            return "Este formato no tiene fase de grupos.";
        }

        if (torneo.Estado != EstadoTorneo.EnCurso)
        {
            return "La fase de grupos solo se reabre con el torneo En curso.";
        }

        if (faseGrupos is null || faseGrupos.Estado != EstadoFase.Cerrada)
        {
            return "La fase de grupos no está cerrada.";
        }

        if (eliminatoriaConActividad)
        {
            return "La eliminatoria ya tiene partidos iniciados, jugados o suspendidos: "
                 + "la fase de grupos ya no se puede reabrir.";
        }

        return null;
    }
}
