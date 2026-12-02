using FairPlay.Data;
using FairPlay.Models;
using FairPlay.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace FairPlay.Services;

public class ServicioCierre : IServicioCierre
{
    private readonly FairPlayContext _contexto;
    private readonly IServicioPosiciones _posiciones;
    private readonly ILogger<ServicioCierre> _logger;

    // ASP.NET Core entrega los tres objetos solos (inyección de dependencias).
    // _posiciones: sirve para anunciar al campeón (el primero de la tabla) al cerrar.
    public ServicioCierre(FairPlayContext contexto, IServicioPosiciones posiciones, ILogger<ServicioCierre> logger)
    {
        _contexto = contexto;
        _posiciones = posiciones;
        _logger = logger;
    }

    public async Task<EstadoCierre> ObtenerEstadoAsync(Torneo torneo)
    {
        var (partidos, pendientes) = await ContarPartidosAsync(torneo.IdTorneo);
        var (rondas, numRondas) = await ContarRondasSuizoAsync(torneo);
        var motivo = ReglasCierre.MotivoNoCerrar(torneo, partidos, pendientes, rondas, numRondas);

        return new EstadoCierre(motivo is null, ReglasCierre.PuedeReabrir(torneo), motivo);
    }

    // ------------------------------------------------------------------
    // CERRAR
    // ------------------------------------------------------------------

    public async Task<ResultadoServicio<ResumenCierre>> CerrarAsync(int idUsuario, string? codigoTorneo)
    {
        var torneo = await BuscarConFasesAsync(codigoTorneo);

        if (torneo is null)
        {
            return ResultadoServicio<ResumenCierre>.NoEncontrado();
        }

        // 1) PERMISO: solo el organizador cierra su torneo.
        if (torneo.IdOrganizador != idUsuario)
        {
            return ResultadoServicio<ResumenCierre>.SinPermiso();
        }

        // 2) ESTADO Y DATOS: formato, torneo En curso y todos los partidos finalizados.
        var (partidos, pendientes) = await ContarPartidosAsync(torneo.IdTorneo);
        var (rondas, numRondas) = await ContarRondasSuizoAsync(torneo);
        var motivo = ReglasCierre.MotivoNoCerrar(torneo, partidos, pendientes, rondas, numRondas);

        if (motivo is not null)
        {
            return ResultadoServicio<ResumenCierre>.Invalido(string.Empty, motivo);
        }

        // 3) EFECTOS: la fase y el torneo se guardan juntos en un solo SaveChanges (una transacción).
        foreach (var fase in torneo.Fases)
        {
            fase.Estado = EstadoFase.Cerrada;
        }

        torneo.Estado = EstadoTorneo.Finalizado;

        try
        {
            await _contexto.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "No se pudo cerrar el torneo {Codigo}.", torneo.Codigo);
            return ResultadoServicio<ResumenCierre>.Invalido(string.Empty, "No se pudo cerrar el torneo. Inténtalo de nuevo.");
        }

        // El campeón no se guarda: se calcula con la tabla. Como un torneo Finalizado no admite cambios
        // en partidos ni en puntos, el resultado no cambia mientras siga cerrado.
        var campeon = await _posiciones.ObtenerCampeonAsync(torneo);

        return ResultadoServicio<ResumenCierre>.Correcto(new ResumenCierre(torneo, campeon?.NombreEquipo));
    }

    // ------------------------------------------------------------------
    // REABRIR
    // ------------------------------------------------------------------

    public async Task<ResultadoServicio<Torneo>> ReabrirAsync(int idUsuario, string? codigoTorneo)
    {
        var torneo = await BuscarConFasesAsync(codigoTorneo);

        if (torneo is null)
        {
            return ResultadoServicio<Torneo>.NoEncontrado();
        }

        if (torneo.IdOrganizador != idUsuario)
        {
            return ResultadoServicio<Torneo>.SinPermiso();
        }

        if (!ReglasCierre.PuedeReabrir(torneo))
        {
            return ResultadoServicio<Torneo>.Invalido(
                string.Empty,
                "Este torneo no se puede reabrir desde aquí: solo una Liga o un Sistema Suizo finalizados.");
        }

        // Los partidos NO cambian: siguen Finalizados hasta que el organizador reabra el que quiera corregir.
        foreach (var fase in torneo.Fases)
        {
            fase.Estado = EstadoFase.EnCurso;
        }

        torneo.Estado = EstadoTorneo.EnCurso;

        try
        {
            await _contexto.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "No se pudo reabrir el torneo {Codigo}.", torneo.Codigo);
            return ResultadoServicio<Torneo>.Invalido(string.Empty, "No se pudo reabrir el torneo. Inténtalo de nuevo.");
        }

        return ResultadoServicio<Torneo>.Correcto(torneo);
    }

    // ------------------------------------------------------------------
    // Métodos auxiliares privados
    // ------------------------------------------------------------------

    /// <summary>El torneo CON seguimiento (sin AsNoTracking) y sus fases, para poder modificarlos.</summary>
    private Task<Torneo?> BuscarConFasesAsync(string? codigoTorneo)
    {
        var codigo = ReglasEquipo.NormalizarCodigo(codigoTorneo);

        return _contexto.Torneos
            .Include(t => t.Fases)
            .FirstOrDefaultAsync(t => t.Codigo == codigo);
    }

    /// <summary>
    /// Sistema Suizo: cuántas rondas se generaron y cuántas debe tener el torneo. En los demás formatos (0, 0),
    /// así que la regla de "faltan rondas" no se aplica.
    /// </summary>
    private async Task<(int Generadas, int Total)> ContarRondasSuizoAsync(Torneo torneo)
    {
        if (torneo.Formato != FormatoTorneo.Suizo)
        {
            return (0, 0);
        }

        var fase = await _contexto.Fases
            .AsNoTracking()
            .Where(f => f.IdTorneo == torneo.IdTorneo && f.Tipo == TipoFase.Suizo)
            .Select(f => new { f.NumRondas, Generadas = f.Rondas.Count })
            .FirstOrDefaultAsync();

        return fase is null ? (0, 0) : (fase.Generadas, fase.NumRondas ?? 0);
    }

    /// <summary>Cuántos partidos con rival tiene el torneo y cuántos todavía no están Finalizados.</summary>
    private async Task<(int Partidos, int Pendientes)> ContarPartidosAsync(int idTorneo)
    {
        var estados = await _contexto.Partidos
            .Where(p => p.Ronda!.Fase!.IdTorneo == idTorneo && p.IdVisitante != null)
            .Select(p => p.Estado)
            .ToListAsync();

        return (estados.Count, estados.Count(e => e != EstadoPartido.Finalizado));
    }
}
