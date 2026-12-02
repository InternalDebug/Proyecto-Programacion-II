using FairPlay.Models;

namespace FairPlay.Services;

/// <summary>Lo que la pantalla del torneo necesita saber sobre la fase de grupos.</summary>
/// <param name="Cerrada">La fase de grupos ya está cerrada (existe la eliminatoria).</param>
/// <param name="PuedeCerrar">Se cumplen todas las condiciones para cerrarla ahora.</param>
/// <param name="MotivoNoCerrar">Explicación cuando no se puede cerrar.</param>
/// <param name="PuedeReabrir">Se puede deshacer el cierre (la eliminatoria no tiene actividad).</param>
/// <param name="MotivoNoReabrir">Explicación cuando no se puede reabrir.</param>
public record EstadoFaseGrupos(
    bool Cerrada,
    bool PuedeCerrar,
    string? MotivoNoCerrar,
    bool PuedeReabrir,
    string? MotivoNoReabrir);

/// <summary>Un cruce de la primera ronda tal como quedará. EquipoB null = el equipo A pasa directo.</summary>
public record CrucePrevisto(int Posicion, EquipoClasificado EquipoA, EquipoClasificado? EquipoB);

/// <summary>Lo que el organizador revisa ANTES de cerrar la fase de grupos.</summary>
/// <param name="Firma">
/// Resume quiénes clasifican y en qué orden. Se envía de vuelta al confirmar: si los resultados cambiaron
/// mientras tanto, la firma ya no coincide y no se cierra nada sin que el organizador lo vea.
/// </param>
public record VistaPreviaCierre(
    Torneo Torneo,
    IReadOnlyList<EquipoClasificado> Clasificados,
    string NombreRonda,
    IReadOnlyList<CrucePrevisto> Cruces,
    string Firma);

/// <summary>Resultado de cerrar la fase de grupos, para el mensaje de confirmación.</summary>
public record ResumenCierreGrupos(Torneo Torneo, string RondaInicial, int Partidos, int PasanDirecto);

/// <summary>
/// Cierre y reapertura de la fase de grupos del formato Grupos + Copa (entrega D).
/// Solo el organizador puede ver la vista previa, cerrar y reabrir.
/// </summary>
public interface IServicioGrupos
{
    /// <summary>
    /// Consulta (no guarda). Devuelve null si el torneo no es Grupos + Copa o todavía no tiene grupos.
    /// No comprueba permisos.
    /// </summary>
    Task<EstadoFaseGrupos?> ObtenerEstadoAsync(Torneo torneo);

    /// <summary>Calcula (sin guardar) los clasificados y los cruces de la primera ronda.</summary>
    Task<ResultadoServicio<VistaPreviaCierre>> PrepararCierreAsync(int idUsuario, string? codigoTorneo);

    /// <summary>
    /// Cierra la fase de grupos: marca a los clasificados y crea la fase 2 (eliminatoria).
    /// Todo en una sola transacción. El torneo sigue En curso.
    /// </summary>
    Task<ResultadoServicio<ResumenCierreGrupos>> CerrarAsync(
        int idUsuario, string? codigoTorneo, bool idaYVuelta, string? firma);

    /// <summary>
    /// Borra la eliminatoria (con sus fechas y árbitros) y vuelve a abrir la fase de grupos.
    /// Solo mientras la eliminatoria no tenga actividad.
    /// </summary>
    Task<ResultadoServicio<Torneo>> ReabrirAsync(int idUsuario, string? codigoTorneo);
}
