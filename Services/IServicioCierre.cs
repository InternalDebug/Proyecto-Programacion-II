using FairPlay.Models;

namespace FairPlay.Services;

/// <summary>Lo que la pantalla del torneo necesita saber para mostrar los botones de cierre.</summary>
/// <param name="PuedeCerrar">Se cumplen todas las condiciones para cerrar ahora.</param>
/// <param name="PuedeReabrir">El torneo está Finalizado y se puede reabrir.</param>
/// <param name="MotivoNoCerrar">Explicación cuando no se puede cerrar (por ejemplo, partidos pendientes).</param>
public record EstadoCierre(bool PuedeCerrar, bool PuedeReabrir, string? MotivoNoCerrar);

/// <summary>Resultado de cerrar un torneo, para el mensaje de confirmación.</summary>
public record ResumenCierre(Torneo Torneo, string? NombreCampeon);

/// <summary>
/// Cierre y reapertura de un torneo (Paso 7: Liga; entrega E: Sistema Suizo). Solo el organizador puede cerrar o reabrir.
/// </summary>
public interface IServicioCierre
{
    /// <summary>Consulta (no guarda) si el torneo se puede cerrar o reabrir. No comprueba permisos.</summary>
    Task<EstadoCierre> ObtenerEstadoAsync(Torneo torneo);

    /// <summary>La fase pasa a Cerrada y el torneo a Finalizado. Exige todos los partidos finalizados.</summary>
    Task<ResultadoServicio<ResumenCierre>> CerrarAsync(int idUsuario, string? codigoTorneo);

    /// <summary>El torneo y su fase vuelven a En curso, para poder reabrir y corregir partidos.</summary>
    Task<ResultadoServicio<Torneo>> ReabrirAsync(int idUsuario, string? codigoTorneo);
}
