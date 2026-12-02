using FairPlay.Data;
using FairPlay.Models;
using FairPlay.Models.Enums;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FairPlay.Services;

public class ServicioGrupos : IServicioGrupos
{
    private readonly FairPlayContext _contexto;
    private readonly IServicioPosiciones _posiciones;
    private readonly ILogger<ServicioGrupos> _logger;

    // _posiciones: los clasificados salen de las MISMAS tablas (y desempates) que se ven en pantalla.
    public ServicioGrupos(FairPlayContext contexto, IServicioPosiciones posiciones, ILogger<ServicioGrupos> logger)
    {
        _contexto = contexto;
        _posiciones = posiciones;
        _logger = logger;
    }

    // ------------------------------------------------------------------
    // CONSULTAS
    // ------------------------------------------------------------------

    public async Task<EstadoFaseGrupos?> ObtenerEstadoAsync(Torneo torneo)
    {
        if (torneo.Formato != FormatoTorneo.GruposCopa)
        {
            return null;
        }

        var fases = await _contexto.Fases
            .AsNoTracking()
            .Where(f => f.IdTorneo == torneo.IdTorneo)
            .ToListAsync();

        var faseGrupos = FaseDeGrupos(fases);

        if (faseGrupos is null)
        {
            return null;
        }

        var (partidos, pendientes) = await ContarPartidosAsync(faseGrupos.IdFase);
        var motivoNoCerrar = ReglasGrupos.MotivoNoCerrar(torneo, faseGrupos, partidos, pendientes);
        var motivoNoReabrir = ReglasGrupos.MotivoNoReabrir(torneo, faseGrupos, await HayActividadAsync(FaseFinal(fases)));

        return new EstadoFaseGrupos(
            Cerrada: faseGrupos.Estado == EstadoFase.Cerrada,
            PuedeCerrar: motivoNoCerrar is null,
            MotivoNoCerrar: motivoNoCerrar,
            PuedeReabrir: motivoNoReabrir is null,
            MotivoNoReabrir: motivoNoReabrir);
    }

    public async Task<ResultadoServicio<VistaPreviaCierre>> PrepararCierreAsync(int idUsuario, string? codigoTorneo)
    {
        var torneo = await BuscarConFasesAsync(codigoTorneo);

        if (torneo is null)
        {
            return ResultadoServicio<VistaPreviaCierre>.NoEncontrado();
        }

        // 1) PERMISO
        if (torneo.IdOrganizador != idUsuario)
        {
            return ResultadoServicio<VistaPreviaCierre>.SinPermiso();
        }

        // 2) ESTADO
        var faseGrupos = FaseDeGrupos(torneo.Fases);
        var motivo = await MotivoNoCerrarAsync(torneo, faseGrupos);

        if (motivo is not null)
        {
            return ResultadoServicio<VistaPreviaCierre>.Invalido(string.Empty, motivo);
        }

        // 3) DATOS
        var (clasificados, error) = await CalcularClasificadosAsync(torneo, faseGrupos!);

        if (error is not null)
        {
            return ResultadoServicio<VistaPreviaCierre>.Invalido(string.Empty, error);
        }

        // La misma llave que se creará al confirmar: así lo que se ve es lo que se guarda.
        var llave = GeneradorLlave.Generar(clasificados.Select(c => c.IdEquipo).ToList());
        var porId = clasificados.ToDictionary(c => c.IdEquipo);

        var cruces = llave[0].Cruces
            .Select(c => new CrucePrevisto(
                c.Posicion,
                porId[c.IdEquipoA!.Value],
                c.IdEquipoB.HasValue ? porId[c.IdEquipoB.Value] : null))
            .ToList();

        return ResultadoServicio<VistaPreviaCierre>.Correcto(
            new VistaPreviaCierre(torneo, clasificados, llave[0].Nombre, cruces, Firma(clasificados)));
    }

    // ------------------------------------------------------------------
    // CERRAR LA FASE DE GRUPOS
    // ------------------------------------------------------------------

    public async Task<ResultadoServicio<ResumenCierreGrupos>> CerrarAsync(
        int idUsuario, string? codigoTorneo, bool idaYVuelta, string? firma)
    {
        // La transacción empieza ANTES de leer: nadie puede cambiar un resultado entre que se calculan los
        // clasificados y se guarda la llave. Si se sale sin CommitAsync, "await using" deshace todo.
        await using var transaccion = await _contexto.Database.BeginTransactionAsync();

        var torneo = await BuscarConFasesAsync(codigoTorneo);

        if (torneo is null)
        {
            return ResultadoServicio<ResumenCierreGrupos>.NoEncontrado();
        }

        // 1) PERMISO
        if (torneo.IdOrganizador != idUsuario)
        {
            return ResultadoServicio<ResumenCierreGrupos>.SinPermiso();
        }

        // 2) ESTADO
        var faseGrupos = FaseDeGrupos(torneo.Fases);
        var motivo = await MotivoNoCerrarAsync(torneo, faseGrupos);

        if (motivo is not null)
        {
            return ResultadoServicio<ResumenCierreGrupos>.Invalido(string.Empty, motivo);
        }

        // 3) DATOS: se recalcula todo y se compara con lo que el organizador vio.
        var (clasificados, error) = await CalcularClasificadosAsync(torneo, faseGrupos!);

        if (error is not null)
        {
            return ResultadoServicio<ResumenCierreGrupos>.Invalido(string.Empty, error);
        }

        if (firma != Firma(clasificados))
        {
            return ResultadoServicio<ResumenCierreGrupos>.Invalido(
                string.Empty,
                "Los resultados cambiaron desde que viste la vista previa. Revisa los cruces y confirma otra vez.");
        }

        // 4) EFECTOS
        var ids = clasificados.Select(c => c.IdEquipo).ToList();

        var participantes = await _contexto.ParticipantesFase
            .Where(p => p.IdFase == faseGrupos!.IdFase)
            .ToListAsync();

        foreach (var participante in participantes)
        {
            participante.Clasificado = ids.Contains(participante.IdEquipo);
        }

        faseGrupos!.Estado = EstadoFase.Cerrada;

        var eliminatoria = FabricaEliminatoria.Crear(torneo.IdTorneo, faseGrupos.Orden + 1, ids, idaYVuelta);
        _contexto.Fases.Add(eliminatoria.Fase);

        try
        {
            await _contexto.SaveChangesAsync();
            await transaccion.CommitAsync();
        }
        catch (Exception ex) when (ex is DbUpdateException || ex is SqliteException)
        {
            _logger.LogError(ex, "No se pudo cerrar la fase de grupos del torneo {Codigo}.", torneo.Codigo);

            return ResultadoServicio<ResumenCierreGrupos>.Invalido(
                string.Empty, "No se pudo cerrar la fase de grupos. No se hizo ningún cambio; inténtalo de nuevo.");
        }

        var rondaInicial = GeneradorLlave.Generar(ids)[0].Nombre;

        return ResultadoServicio<ResumenCierreGrupos>.Correcto(
            new ResumenCierreGrupos(torneo, rondaInicial, eliminatoria.Partidos, eliminatoria.PasanDirecto));
    }

    // ------------------------------------------------------------------
    // REABRIR LA FASE DE GRUPOS
    // ------------------------------------------------------------------

    public async Task<ResultadoServicio<Torneo>> ReabrirAsync(int idUsuario, string? codigoTorneo)
    {
        // También aquí primero la transacción: nadie puede iniciar un partido de la llave mientras se borra.
        await using var transaccion = await _contexto.Database.BeginTransactionAsync();

        var torneo = await BuscarConFasesAsync(codigoTorneo);

        if (torneo is null)
        {
            return ResultadoServicio<Torneo>.NoEncontrado();
        }

        if (torneo.IdOrganizador != idUsuario)
        {
            return ResultadoServicio<Torneo>.SinPermiso();
        }

        var faseGrupos = FaseDeGrupos(torneo.Fases);
        var faseFinal = FaseFinal(torneo.Fases);
        var motivo = ReglasGrupos.MotivoNoReabrir(torneo, faseGrupos, await HayActividadAsync(faseFinal));

        if (motivo is not null)
        {
            return ResultadoServicio<Torneo>.Invalido(string.Empty, motivo);
        }

        var participantes = await _contexto.ParticipantesFase
            .Where(p => p.IdFase == faseGrupos!.IdFase)
            .ToListAsync();

        foreach (var participante in participantes)
        {
            participante.Clasificado = false;
        }

        faseGrupos!.Estado = EstadoFase.EnCurso;

        try
        {
            if (faseFinal is not null)
            {
                // La base de datos borra en cascada sus rondas, cruces, partidos y participantes.
                await _contexto.Fases.Where(f => f.IdFase == faseFinal.IdFase).ExecuteDeleteAsync();
            }

            await _contexto.SaveChangesAsync();
            await transaccion.CommitAsync();
        }
        catch (Exception ex) when (ex is DbUpdateException || ex is SqliteException)
        {
            _logger.LogError(ex, "No se pudo reabrir la fase de grupos del torneo {Codigo}.", torneo.Codigo);

            return ResultadoServicio<Torneo>.Invalido(
                string.Empty, "No se pudo reabrir la fase de grupos. No se hizo ningún cambio; inténtalo de nuevo.");
        }

        return ResultadoServicio<Torneo>.Correcto(torneo);
    }

    // ------------------------------------------------------------------
    // Métodos auxiliares privados
    // ------------------------------------------------------------------

    private static Fase? FaseDeGrupos(IEnumerable<Fase> fases) =>
        fases.FirstOrDefault(f => f.Tipo == TipoFase.Liga);

    private static Fase? FaseFinal(IEnumerable<Fase> fases) =>
        fases.FirstOrDefault(f => f.Tipo == TipoFase.Eliminatoria);

    /// <summary>El torneo CON seguimiento (sin AsNoTracking) y sus fases, para poder modificarlos.</summary>
    private Task<Torneo?> BuscarConFasesAsync(string? codigoTorneo)
    {
        var codigo = ReglasEquipo.NormalizarCodigo(codigoTorneo);

        return _contexto.Torneos
            .Include(t => t.Fases)
            .FirstOrDefaultAsync(t => t.Codigo == codigo);
    }

    private async Task<string?> MotivoNoCerrarAsync(Torneo torneo, Fase? faseGrupos)
    {
        var (partidos, pendientes) = faseGrupos is null ? (0, 0) : await ContarPartidosAsync(faseGrupos.IdFase);

        return ReglasGrupos.MotivoNoCerrar(torneo, faseGrupos, partidos, pendientes);
    }

    /// <summary>Cuántos partidos con rival tiene la fase y cuántos todavía no están Finalizados.</summary>
    private async Task<(int Partidos, int Pendientes)> ContarPartidosAsync(int idFase)
    {
        var estados = await _contexto.Partidos
            .Where(p => p.Ronda!.IdFase == idFase && p.IdVisitante != null)
            .Select(p => p.Estado)
            .ToListAsync();

        return (estados.Count, estados.Count(e => e != EstadoPartido.Finalizado));
    }

    /// <summary>
    /// ¿Se tocó algo en la eliminatoria? Mismo criterio que para regenerar un calendario: un partido
    /// iniciado, jugado o suspendido, con marcador, historial de estados o eventos.
    /// </summary>
    private async Task<bool> HayActividadAsync(Fase? fase)
    {
        if (fase is null)
        {
            return false;
        }

        return await _contexto.Partidos.AnyAsync(p =>
            p.Ronda!.IdFase == fase.IdFase
            && (p.Estado != EstadoPartido.Programado
                || p.GolesLocal != null
                || p.CambiosEstado.Any()
                || p.Eventos.Any()));
    }

    /// <summary>Toma los primeros de cada tabla y los ordena como entrarán a la llave.</summary>
    private async Task<(List<EquipoClasificado> Clasificados, string? Error)> CalcularClasificadosAsync(
        Torneo torneo, Fase faseGrupos)
    {
        var vacio = new List<EquipoClasificado>();

        var resultado = await _posiciones.ObtenerPosicionesAsync(torneo.Codigo);

        var tablas = resultado.Valor!.Tablas
            .Where(t => t.IdFase == faseGrupos.IdFase && t.IdGrupo != null)
            .ToList();

        if (faseGrupos.ClasificanPorGrupo is not int cupos
            || cupos < 1
            || tablas.Count < ReglasGrupos.MinGrupos
            || tablas.Any(t => t.Filas.Count <= cupos))
        {
            return (vacio, "Los datos de la fase de grupos no permiten cerrarla: revisa los grupos y cuántos clasifican.");
        }

        var clasificados = tablas.SelectMany(tabla => tabla.Filas
            .Take(cupos)
            .Select(f => new EquipoClasificado(
                f.IdEquipo,
                f.NombreEquipo,
                f.LogoEscudo,
                tabla.IdGrupo!.Value,
                tabla.NombreGrupo ?? tabla.Titulo,
                f.Posicion,
                f.Pj,
                f.Puntos,
                f.Dg,
                f.Gf,
                f.Semilla)));

        return (ReglasClasificacion.Sembrar(clasificados), null);
    }

    private static string Firma(IEnumerable<EquipoClasificado> clasificados) =>
        string.Join("-", clasificados.Select(c => c.IdEquipo));
}
