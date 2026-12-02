using FairPlay.Models;

namespace FairPlay.Services;

// ----------------------------------------------------------------------
// Datos que devuelve el servicio. Son "record": objetos de solo datos, listos para mostrar.
// No son tablas de la base de datos: se calculan cada vez que se piden.
// ----------------------------------------------------------------------

/// <summary>Una fila de la tabla de posiciones, ya completa (incluye a los equipos que aún no jugaron).</summary>
/// <param name="Semilla">Posición del sorteo inicial (participante_fase.semilla). Es el último criterio de desempate.</param>
public record FilaPosicion(
    int IdEquipo,
    string NombreEquipo,
    string? LogoEscudo,
    int? Semilla,
    int Pj,
    int Pg,
    int Pe,
    int Pp,
    int Gf,
    int Gc,
    int Dg,
    int Puntos)
{
    /// <summary>Lugar en la tabla (1, 2, 3...). Lo asigna ReglasPosiciones.Ordenar.</summary>
    public int Posicion { get; init; }

    /// <summary>Solo en Grupos + Copa: si está en zona de clasificación o ya clasificó.</summary>
    public SituacionClasificacion Clasificacion { get; init; }
}

/// <summary>Situación de un equipo respecto a la clasificación a la eliminatoria.</summary>
public enum SituacionClasificacion
{
    Ninguna,
    /// <summary>Provisional: hoy clasificaría, pero la fase de grupos sigue abierta.</summary>
    EnZona,
    /// <summary>Definitivo: la fase de grupos se cerró y este equipo pasó.</summary>
    Clasificado
}

/// <summary>La tabla de una fase (o de un grupo de esa fase, en Grupos + Copa).</summary>
/// <param name="NombreGrupo">"Grupo A"... (null en las tablas sin grupos).</param>
/// <param name="Cupos">Cuántos clasifican del grupo (null en las tablas sin grupos).</param>
public record TablaFase(
    int IdFase, int? IdGrupo, string Titulo, IReadOnlyList<FilaPosicion> Filas,
    string? NombreGrupo = null, int? Cupos = null);

/// <summary>Las tablas de un torneo y su campeón. El campeón es null mientras el torneo no esté Finalizado.</summary>
public record PosicionesTorneo(Torneo Torneo, IReadOnlyList<TablaFase> Tablas, FilaPosicion? Campeon);

/// <summary>Una fila de la tabla de goleadores. Con los mismos goles se comparte la posición (1, 1, 3).</summary>
public record FilaGoleador(
    int IdJugador,
    string NombreJugador,
    int IdEquipo,
    string NombreEquipo,
    string? LogoEscudo,
    int Goles)
{
    /// <summary>Lugar en la lista. Lo asigna ReglasPosiciones.NumerarGoleadores.</summary>
    public int Posicion { get; init; }
}

public record GoleadoresTorneo(Torneo Torneo, IReadOnlyList<FilaGoleador> Filas);

/// <summary>Tarjetas de un jugador en el torneo.</summary>
public record FilaDisciplinaJugador(
    int IdJugador, string NombreJugador, int IdEquipo, string NombreEquipo, int Amarillas, int Rojas);

/// <summary>Tarjetas de un equipo en el torneo (la suma de las de sus jugadores).</summary>
public record FilaDisciplinaEquipo(
    int IdEquipo, string NombreEquipo, string? LogoEscudo, int Amarillas, int Rojas);

public record DisciplinaTorneo(
    Torneo Torneo,
    IReadOnlyList<FilaDisciplinaEquipo> Equipos,
    IReadOnlyList<FilaDisciplinaJugador> Jugadores);

/// <summary>
/// Estadísticas de un torneo (Paso 7): tabla de posiciones, goleadores y disciplina.
/// Es un servicio de SOLO LECTURA: nunca guarda nada.
///
/// Las tres consultas son públicas: conocer el código del torneo es la "llave" para verlas.
/// Solo traen datos cuando el torneo está En curso o Finalizado.
/// En las tres solo cuentan los partidos FINALIZADOS.
/// </summary>
public interface IServicioPosiciones
{
    /// <summary>Tablas de las fases de liga o suizo (las eliminatorias no tienen tabla) y el campeón.</summary>
    Task<ResultadoServicio<PosicionesTorneo>> ObtenerPosicionesAsync(string? codigoTorneo);

    /// <summary>Goleadores: no cuentan los autogoles ni los goles sin jugador.</summary>
    Task<ResultadoServicio<GoleadoresTorneo>> ObtenerGoleadoresAsync(string? codigoTorneo);

    /// <summary>Tarjetas amarillas y rojas por equipo y por jugador. Es solo informativa.</summary>
    Task<ResultadoServicio<DisciplinaTorneo>> ObtenerDisciplinaAsync(string? codigoTorneo);

    /// <summary>
    /// El campeón por tabla (Liga). Devuelve null si el torneo no está Finalizado o si su formato
    /// no decide el campeón con la tabla. El campeón NO se guarda en la base de datos: se calcula.
    /// </summary>
    Task<FilaPosicion?> ObtenerCampeonAsync(Torneo torneo);
}
