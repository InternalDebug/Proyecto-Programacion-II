using FairPlay.Models;

namespace FairPlay.Services;

/// <summary>Lo que la pantalla del torneo necesita saber sobre el Sistema Suizo para mostrar sus botones.</summary>
/// <param name="RondasGeneradas">Cuántas rondas existen ya.</param>
/// <param name="NumRondas">Cuántas rondas tendrá el torneo en total (lo eligió el organizador al iniciar).</param>
/// <param name="Pendientes">Partidos con rival que todavía no están Finalizados.</param>
/// <param name="PuedeGenerar">Se puede generar la siguiente ronda ahora.</param>
/// <param name="MotivoNoGenerar">Explicación cuando no se puede generar.</param>
/// <param name="PuedeDeshacer">Se puede borrar la última ronda (no tiene actividad).</param>
/// <param name="MotivoNoDeshacer">Explicación cuando no se puede deshacer.</param>
/// <param name="PuedeAcortar">
/// Ya no hay forma de emparejar sin repetir rival: el organizador puede terminar el torneo con las rondas jugadas.
/// </param>
public record EstadoSuizo(
    int RondasGeneradas,
    int NumRondas,
    int Pendientes,
    bool PuedeGenerar,
    string? MotivoNoGenerar,
    bool PuedeDeshacer,
    string? MotivoNoDeshacer,
    bool PuedeAcortar);

/// <summary>Un partido de la ronda tal como quedará. IdVisitante null = el equipo local descansa.</summary>
public record PartidoPrevisto(int IdLocal, string NombreLocal, int? IdVisitante, string? NombreVisitante);

/// <summary>
/// Lo que el organizador revisa ANTES de generar la siguiente ronda.
/// La Firma resume los emparejamientos: se envía de vuelta al confirmar y, si los resultados cambiaron mientras
/// tanto, ya no coincide y no se guarda nada sin que el organizador lo vea.
/// </summary>
public record VistaPreviaRonda(
    Torneo Torneo,
    int NumeroRonda,
    int TotalRondas,
    IReadOnlyList<PartidoPrevisto> Partidos,
    string Firma);

/// <summary>Resultado de generar una ronda, para el mensaje de confirmación.</summary>
public record ResumenRonda(Torneo Torneo, int NumeroRonda, int TotalRondas, int Partidos, string? Descansa);

/// <summary>
/// Sistema Suizo después de iniciar el torneo (entrega E): generar la siguiente ronda (con vista previa),
/// deshacer la última y terminar antes de tiempo si ya no hay rivales. La ronda 1 la crea ServicioCalendario
/// al iniciar el torneo. Todas las operaciones son solo del organizador (el torneo se identifica por su CÓDIGO).
/// </summary>
public interface IServicioSuizo
{
    /// <summary>
    /// Consulta (no guarda). Devuelve null si el torneo no es Suizo o todavía no tiene calendario.
    /// No comprueba permisos.
    /// </summary>
    Task<EstadoSuizo?> ObtenerEstadoAsync(Torneo torneo);

    /// <summary>Calcula (sin guardar) los emparejamientos de la siguiente ronda.</summary>
    Task<ResultadoServicio<VistaPreviaRonda>> PrepararSiguienteRondaAsync(int idUsuario, string? codigoTorneo);

    /// <summary>
    /// Genera y guarda la siguiente ronda. "firma" es la de la vista previa que el organizador confirmó.
    /// </summary>
    Task<ResultadoServicio<ResumenRonda>> GenerarSiguienteRondaAsync(int idUsuario, string? codigoTorneo, string? firma);

    /// <summary>Borra la última ronda (con sus partidos). Solo mientras no tenga actividad y no sea la ronda 1.</summary>
    Task<ResultadoServicio<Torneo>> DeshacerUltimaRondaAsync(int idUsuario, string? codigoTorneo);

    /// <summary>
    /// Reduce el número de rondas del torneo a las que ya se generaron. Solo si ya no se puede emparejar
    /// sin repetir rival; después el torneo se finaliza con el cierre normal.
    /// </summary>
    Task<ResultadoServicio<Torneo>> AcortarAsync(int idUsuario, string? codigoTorneo);
}
