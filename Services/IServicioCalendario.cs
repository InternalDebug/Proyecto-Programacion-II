using FairPlay.Models;

namespace FairPlay.Services;

/// <summary>Un equipo aprobado en la pantalla de preparación, con su posición en el sorteo y sus problemas.</summary>
/// <param name="Grupo">Grupo propuesto (1 = Grupo A). Es 0 en los formatos sin grupos.</param>
public record EquipoPreparacion(
    int IdEquipo,
    string Nombre,
    int Jugadores,
    int Posicion,
    IReadOnlyList<string> Problemas,
    int Grupo = 0);

/// <summary>
/// Todo lo que la pantalla "Preparar calendario" necesita mostrar.
/// ProblemasGenerales: cosas que impiden iniciar y no son de un equipo concreto (por ejemplo, faltan equipos).
/// Grupos y MaxGrupos solo se usan en Grupos + Copa (en los demás formatos son null y 0).
/// Suizo (rondas propuestas y sus límites) solo se usa en el Sistema Suizo (en los demás es null).
/// </summary>
public record PreparacionCalendario(
    Torneo Torneo,
    bool EsRegeneracion,
    bool IdaYVueltaActual,
    IReadOnlyList<EquipoPreparacion> Equipos,
    int PendientesARechazar,
    IReadOnlyList<string> ProblemasGenerales,
    ConfiguracionGrupos? Grupos = null,
    int MaxGrupos = 0,
    ConfiguracionSuizo? Suizo = null);

/// <summary>
/// Posición (semilla) elegida para un equipo en el sorteo: 1 = primero.
/// En Grupos + Copa, Grupo indica en qué grupo juega (1 = Grupo A).
/// </summary>
public record PosicionEquipo(int IdEquipo, int Posicion, int Grupo = 0);

/// <summary>
/// Resumen de lo que se generó al iniciar el torneo (para el mensaje de confirmación).
/// En una Copa, Jornadas son las rondas de la llave y PasanDirecto los equipos que avanzan sin jugar (bye).
/// En Grupos + Copa, Grupos es la cantidad de grupos y Jornadas suma las jornadas de todos ellos.
/// En el Sistema Suizo, Jornadas es 1 (solo se genera la ronda 1) y TotalRondas son las rondas del torneo.
/// </summary>
public record ResumenInicio(
    Torneo Torneo, int Jornadas, int Partidos, int Descansos, int EquiposRechazados,
    int PasanDirecto = 0, int Grupos = 0, int TotalRondas = 0);

/// <summary>Una jornada en el panel de gestión del calendario.</summary>
public record RondaGestion(
    int IdRonda,
    int Numero,
    string Nombre,
    DateOnly? FechaInicio,
    string NombreFase,
    int Partidos,
    int Descansos,
    string? NombreGrupo);

/// <summary>Datos del panel de gestión del calendario (solo organizador).</summary>
public record CalendarioGestion(
    Torneo Torneo,
    IReadOnlyList<RondaGestion> Rondas,
    bool PuedeRegenerar,
    string? MotivoNoRegenerar);

/// <summary>
/// Lógica de negocio del calendario (Paso 6, entregas A a E: base común + Liga + Copa + Grupos + Copa + Suizo).
/// Todas las operaciones son solo para el organizador del torneo (el torneo se identifica por su CÓDIGO).
/// </summary>
public interface IServicioCalendario
{
    /// <summary>
    /// Datos para la pantalla de preparación: equipos aprobados con sus problemas y posiciones iniciales
    /// (orden alfabético). Sirve para iniciar el torneo (estado Inscripción) o para regenerar el calendario
    /// (estado EnCurso, solo si todavía no se jugó ningún partido).
    /// </summary>
    Task<ResultadoServicio<PreparacionCalendario>> PrepararAsync(int idUsuario, string? codigoTorneo);

    /// <summary>
    /// Igual que PrepararAsync, pero con las posiciones sorteadas al azar (no guarda nada).
    /// En Grupos + Copa también reparte los equipos en "numeroGrupos" grupos parejos.
    /// </summary>
    Task<ResultadoServicio<PreparacionCalendario>> SortearAsync(int idUsuario, string? codigoTorneo, int? numeroGrupos = null);

    /// <summary>
    /// Inicia el torneo (o regenera el calendario): rechaza las solicitudes pendientes, pasa el torneo a EnCurso
    /// y crea la fase, los participantes, las jornadas y los partidos. Todo en una sola transacción.
    /// "grupos" solo se usa (y es obligatorio) en Grupos + Copa. "numeroRondas" solo se usa (y es obligatorio)
    /// en el Sistema Suizo, que además ignora "idaYVuelta" (nunca se repite rival). En el Suizo solo se genera
    /// la ronda 1; las siguientes las genera IServicioSuizo.
    /// </summary>
    Task<ResultadoServicio<ResumenInicio>> IniciarAsync(
        int idUsuario, string? codigoTorneo, bool idaYVuelta, IReadOnlyList<PosicionEquipo> posiciones,
        ConfiguracionGrupos? grupos = null, int? numeroRondas = null);

    /// <summary>Panel de gestión: las jornadas del torneo y si se puede regenerar el calendario.</summary>
    Task<ResultadoServicio<CalendarioGestion>> ObtenerGestionAsync(int idUsuario, string? codigoTorneo);

    /// <summary>Cambia el nombre y la fecha de inicio (opcional) de una jornada.</summary>
    Task<ResultadoServicio<Ronda>> EditarRondaAsync(
        int idUsuario, string? codigoTorneo, int idRonda, string? nombre, DateOnly? fechaInicio);
}
