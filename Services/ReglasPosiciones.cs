using FairPlay.Models;
using FairPlay.Models.Enums;

namespace FairPlay.Services;

/// <summary>
/// Reglas de las estadísticas (Paso 7). Igual que ReglasPartido o ReglasEliminatoria, son estáticas y
/// puras: no consultan la base de datos, solo reciben datos y devuelven un resultado.
///
/// Orden de la tabla de posiciones:
///   1. Puntos.
///   2. Diferencia de gol.
///   3. Goles a favor.
///   4. Enfrentamiento directo: una "minitabla" (puntos, diferencia y goles a favor) con los partidos
///      jugados ENTRE los empatados. Solo se aplica cuando todos los partidos entre ellos ya finalizaron.
///      Si son tres o más y solo se separan algunos, se repite con los que sigan empatados.
///   5. Posición del sorteo inicial (semilla). Si no hay semilla, orden alfabético.
/// </summary>
public static class ReglasPosiciones
{
    /// <summary>Resultado de un equipo en la minitabla del enfrentamiento directo.</summary>
    private readonly record struct Directo(int Puntos, int Dg, int Gf);

    // ------------------------------------------------------------------
    // Qué se puede ver
    // ------------------------------------------------------------------

    /// <summary>Las estadísticas existen desde que el torneo empieza (En curso o Finalizado).</summary>
    public static bool EstadisticasDisponibles(EstadoTorneo estado) =>
        estado == EstadoTorneo.EnCurso || estado == EstadoTorneo.Finalizado;

    /// <summary>Una Copa es solo eliminación directa: no tiene tabla de posiciones (tiene llave).</summary>
    public static bool FormatoConTabla(FormatoTorneo formato) => formato != FormatoTorneo.Copa;

    /// <summary>
    /// El campeón se muestra solo con el torneo Finalizado. La Liga y el Sistema Suizo lo deciden con la tabla
    /// (el primero); la Copa y Grupos + Copa, con la final.
    /// </summary>
    public static bool HayCampeonPorTabla(Torneo torneo) =>
        (torneo.Formato == FormatoTorneo.Liga || torneo.Formato == FormatoTorneo.Suizo)
        && torneo.Estado == EstadoTorneo.Finalizado;

    // ------------------------------------------------------------------
    // Orden de la tabla
    // ------------------------------------------------------------------

    /// <summary>
    /// Ordena las filas de UNA tabla y les asigna la posición.
    /// "partidos" son todos los partidos de la fase (también los no finalizados: hacen falta para saber
    /// si el enfrentamiento directo ya está completo). "torneo" aporta los puntos por victoria, empate y derrota.
    /// </summary>
    public static List<FilaPosicion> Ordenar(
        IEnumerable<FilaPosicion> filas, IReadOnlyCollection<Partido> partidos, Torneo torneo)
    {
        // Criterios 1 a 3: cada "bloque" son los equipos que empatan en puntos, diferencia y goles a favor.
        var bloques = filas
            .GroupBy(f => (f.Puntos, f.Dg, f.Gf))
            .OrderByDescending(b => b.Key.Puntos)
            .ThenByDescending(b => b.Key.Dg)
            .ThenByDescending(b => b.Key.Gf);

        var ordenadas = new List<FilaPosicion>();

        foreach (var bloque in bloques)
        {
            ordenadas.AddRange(DesempatarPorEnfrentamientoDirecto(bloque.ToList(), partidos, torneo));
        }

        // "with" crea una copia del record cambiando solo la posición.
        return ordenadas
            .Select((fila, indice) => fila with { Posicion = indice + 1 })
            .ToList();
    }

    /// <summary>
    /// Grupos + Copa: marca quiénes clasifican. Con la fase CERRADA se usa lo que quedó guardado
    /// (participante_fase.clasificado). Con la fase abierta es provisional: los primeros "cupos" de la
    /// tabla, y solo cuando el grupo ya jugó algún partido.
    /// </summary>
    public static List<FilaPosicion> MarcarClasificacion(
        List<FilaPosicion> filas, int cupos, bool faseCerrada, IReadOnlySet<int> idsClasificados)
    {
        bool hayPartidos = filas.Any(f => f.Pj > 0);

        return filas
            .Select(f => f with
            {
                Clasificacion = faseCerrada
                    ? (idsClasificados.Contains(f.IdEquipo) ? SituacionClasificacion.Clasificado : SituacionClasificacion.Ninguna)
                    : (hayPartidos && f.Posicion <= cupos ? SituacionClasificacion.EnZona : SituacionClasificacion.Ninguna)
            })
            .ToList();
    }

    /// <summary>
    /// Criterio 4. Es RECURSIVO: si la minitabla separa solo a algunos, vuelve a llamarse con cada grupo
    /// que sigue empatado (usando solo los partidos entre ellos). Siempre termina, porque cada llamada
    /// recibe menos equipos que la anterior.
    /// </summary>
    private static List<FilaPosicion> DesempatarPorEnfrentamientoDirecto(
        List<FilaPosicion> empatados, IReadOnlyCollection<Partido> partidos, Torneo torneo)
    {
        if (empatados.Count < 2)
        {
            return empatados;
        }

        var ids = empatados.Select(f => f.IdEquipo).ToHashSet();

        var entreEllos = partidos
            .Where(p => p.IdVisitante.HasValue && ids.Contains(p.IdLocal) && ids.Contains(p.IdVisitante.Value))
            .ToList();

        if (!EnfrentamientosCompletos(ids.Count, entreEllos))
        {
            return OrdenPorSorteo(empatados);
        }

        var subgrupos = empatados
            .GroupBy(f => CalcularDirecto(f.IdEquipo, entreEllos, torneo))
            .OrderByDescending(g => g.Key.Puntos)
            .ThenByDescending(g => g.Key.Dg)
            .ThenByDescending(g => g.Key.Gf)
            .Select(g => g.ToList())
            .ToList();

        // La minitabla no separó a nadie: decide el sorteo.
        if (subgrupos.Count == 1)
        {
            return OrdenPorSorteo(empatados);
        }

        return subgrupos
            .SelectMany(grupo => DesempatarPorEnfrentamientoDirecto(grupo, partidos, torneo))
            .ToList();
    }

    /// <summary>
    /// ¿Todos los empatados ya jugaron entre sí? Cada pareja debe tener al menos un partido y ninguno
    /// puede estar pendiente (así, en ida y vuelta, no se decide con solo la ida).
    /// </summary>
    private static bool EnfrentamientosCompletos(int cantidadEquipos, List<Partido> entreEllos)
    {
        int parejasNecesarias = cantidadEquipos * (cantidadEquipos - 1) / 2;

        // (menor, mayor) hace que A-B y B-A cuenten como la misma pareja.
        int parejasConPartido = entreEllos
            .Select(p => (Math.Min(p.IdLocal, p.IdVisitante!.Value), Math.Max(p.IdLocal, p.IdVisitante!.Value)))
            .Distinct()
            .Count();

        return parejasConPartido == parejasNecesarias
            && entreEllos.All(p => p.Estado == EstadoPartido.Finalizado);
    }

    /// <summary>Suma lo que hizo un equipo en los partidos de la minitabla. Los penales no cuentan.</summary>
    private static Directo CalcularDirecto(int idEquipo, List<Partido> entreEllos, Torneo torneo)
    {
        int puntos = 0;
        int golesFavor = 0;
        int golesContra = 0;

        foreach (var partido in entreEllos)
        {
            bool esLocal = partido.IdLocal == idEquipo;

            if (!esLocal && partido.IdVisitante != idEquipo)
            {
                continue; // este partido es de otros dos equipos del empate
            }

            int propios = (esLocal ? partido.GolesLocal : partido.GolesVisitante) ?? 0;
            int ajenos = (esLocal ? partido.GolesVisitante : partido.GolesLocal) ?? 0;

            golesFavor += propios;
            golesContra += ajenos;

            puntos += propios > ajenos ? torneo.PuntosVictoria
                : propios == ajenos ? torneo.PuntosEmpate
                : torneo.PuntosDerrota;
        }

        return new Directo(puntos, golesFavor - golesContra, golesFavor);
    }

    /// <summary>Criterio 5 (y último): semilla; sin semilla, nombre. El id asegura un orden siempre igual.</summary>
    private static List<FilaPosicion> OrdenPorSorteo(List<FilaPosicion> empatados) =>
        empatados
            .OrderBy(f => f.Semilla ?? int.MaxValue)
            .ThenBy(f => f.NombreEquipo, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(f => f.IdEquipo)
            .ToList();

    // ------------------------------------------------------------------
    // Orden de los goleadores
    // ------------------------------------------------------------------

    /// <summary>
    /// Ordena por goles (de más a menos) y, con los mismos goles, por nombre. Quienes empatan COMPARTEN
    /// la posición y después se salta: 1, 1, 3.
    /// </summary>
    public static List<FilaGoleador> NumerarGoleadores(IEnumerable<FilaGoleador> filas)
    {
        var ordenadas = filas
            .OrderByDescending(f => f.Goles)
            .ThenBy(f => f.NombreJugador, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(f => f.IdJugador)
            .ToList();

        var numeradas = new List<FilaGoleador>();

        for (int i = 0; i < ordenadas.Count; i++)
        {
            int posicion = i > 0 && ordenadas[i].Goles == ordenadas[i - 1].Goles
                ? numeradas[i - 1].Posicion
                : i + 1;

            numeradas.Add(ordenadas[i] with { Posicion = posicion });
        }

        return numeradas;
    }
}
