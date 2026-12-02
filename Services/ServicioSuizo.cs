using FairPlay.Data;
using FairPlay.Models;
using FairPlay.Models.Enums;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FairPlay.Services;

public class ServicioSuizo : IServicioSuizo
{
    private readonly FairPlayContext _contexto;
    private readonly ILogger<ServicioSuizo> _logger;

    // ASP.NET Core entrega los dos objetos solos (inyección de dependencias).
    public ServicioSuizo(FairPlayContext contexto, ILogger<ServicioSuizo> logger)
    {
        _contexto = contexto;
        _logger = logger;
    }

    // ------------------------------------------------------------------
    // CONSULTA PARA LA PANTALLA DEL TORNEO
    // ------------------------------------------------------------------

    public async Task<EstadoSuizo?> ObtenerEstadoAsync(Torneo torneo)
    {
        if (torneo.Formato != FormatoTorneo.Suizo)
        {
            return null;
        }

        var fase = await CargarFaseAsync(torneo.IdTorneo, soloLectura: true);

        if (fase is null)
        {
            return null;
        }

        int generadas = RondasGeneradas(fase);
        int numRondas = fase.NumRondas ?? 0;
        int pendientes = Pendientes(fase);

        // ¿Se puede generar? Primero las reglas; si pasan, se comprueba que EXISTA un emparejamiento posible.
        var motivoNoGenerar = ReglasSuizo.MotivoNoGenerar(torneo, generadas, numRondas, pendientes);
        bool puedeAcortar = false;

        if (motivoNoGenerar is null && CalcularEmparejamientos(fase, torneo) is null)
        {
            motivoNoGenerar = ReglasSuizo.MensajeSinRivales;
            puedeAcortar = true;
        }

        // ¿Se puede deshacer la última ronda? Solo se consulta la actividad si hay más de una ronda.
        var ultima = UltimaRonda(fase);
        bool actividad = ultima is not null && generadas >= 2 && await HayActividadAsync(ultima.IdRonda);
        var motivoNoDeshacer = ReglasSuizo.MotivoNoDeshacer(torneo, generadas, actividad);

        return new EstadoSuizo(
            generadas,
            numRondas,
            pendientes,
            PuedeGenerar: motivoNoGenerar is null,
            MotivoNoGenerar: motivoNoGenerar,
            PuedeDeshacer: motivoNoDeshacer is null,
            MotivoNoDeshacer: motivoNoDeshacer,
            PuedeAcortar: puedeAcortar);
    }

    // ------------------------------------------------------------------
    // VISTA PREVIA DE LA SIGUIENTE RONDA (no guarda nada)
    // ------------------------------------------------------------------

    public async Task<ResultadoServicio<VistaPreviaRonda>> PrepararSiguienteRondaAsync(int idUsuario, string? codigoTorneo)
    {
        var codigo = ReglasEquipo.NormalizarCodigo(codigoTorneo);
        var torneo = await _contexto.Torneos.AsNoTracking().FirstOrDefaultAsync(t => t.Codigo == codigo);

        if (torneo is null)
        {
            return ResultadoServicio<VistaPreviaRonda>.NoEncontrado();
        }

        // 1) PERMISO
        if (torneo.IdOrganizador != idUsuario)
        {
            return ResultadoServicio<VistaPreviaRonda>.SinPermiso();
        }

        // 2) ESTADO
        var fase = torneo.Formato == FormatoTorneo.Suizo
            ? await CargarFaseAsync(torneo.IdTorneo, soloLectura: true)
            : null;

        if (fase is null)
        {
            return ResultadoServicio<VistaPreviaRonda>.Invalido(string.Empty, "Este torneo no tiene un calendario de Sistema Suizo.");
        }

        var motivo = ReglasSuizo.MotivoNoGenerar(torneo, RondasGeneradas(fase), fase.NumRondas ?? 0, Pendientes(fase));

        if (motivo is not null)
        {
            return ResultadoServicio<VistaPreviaRonda>.Invalido(string.Empty, motivo);
        }

        // 3) DATOS
        var partidos = CalcularEmparejamientos(fase, torneo);

        if (partidos is null)
        {
            return ResultadoServicio<VistaPreviaRonda>.Invalido(string.Empty, ReglasSuizo.MensajeSinRivales);
        }

        var nombres = fase.Participantes.ToDictionary(p => p.IdEquipo, p => p.Equipo!.Nombre);

        var previstos = partidos
            .Select(p => new PartidoPrevisto(
                p.IdLocal,
                nombres[p.IdLocal],
                p.IdVisitante,
                p.IdVisitante.HasValue ? nombres[p.IdVisitante.Value] : null))
            .ToList();

        return ResultadoServicio<VistaPreviaRonda>.Correcto(
            new VistaPreviaRonda(torneo, RondasGeneradas(fase) + 1, fase.NumRondas ?? 0, previstos, Firma(partidos)));
    }

    // ------------------------------------------------------------------
    // GENERAR LA SIGUIENTE RONDA
    // ------------------------------------------------------------------

    public async Task<ResultadoServicio<ResumenRonda>> GenerarSiguienteRondaAsync(
        int idUsuario, string? codigoTorneo, string? firma)
    {
        // La transacción empieza ANTES de leer: nadie puede cambiar un resultado entre que se calculan los
        // emparejamientos y se guarda la ronda. Si se sale sin CommitAsync, "await using" deshace todo.
        await using var transaccion = await _contexto.Database.BeginTransactionAsync();

        var codigo = ReglasEquipo.NormalizarCodigo(codigoTorneo);
        var torneo = await _contexto.Torneos.FirstOrDefaultAsync(t => t.Codigo == codigo);

        if (torneo is null)
        {
            return ResultadoServicio<ResumenRonda>.NoEncontrado();
        }

        // 1) PERMISO
        if (torneo.IdOrganizador != idUsuario)
        {
            return ResultadoServicio<ResumenRonda>.SinPermiso();
        }

        // 2) ESTADO (con seguimiento: la ronda nueva se agrega a la fase)
        var fase = torneo.Formato == FormatoTorneo.Suizo
            ? await CargarFaseAsync(torneo.IdTorneo, soloLectura: false)
            : null;

        if (fase is null)
        {
            return ResultadoServicio<ResumenRonda>.Invalido(string.Empty, "Este torneo no tiene un calendario de Sistema Suizo.");
        }

        int generadas = RondasGeneradas(fase);
        int total = fase.NumRondas ?? 0;

        var motivo = ReglasSuizo.MotivoNoGenerar(torneo, generadas, total, Pendientes(fase));

        if (motivo is not null)
        {
            return ResultadoServicio<ResumenRonda>.Invalido(string.Empty, motivo);
        }

        // 3) DATOS: se recalculan y se comparan con lo que el organizador vio en la vista previa.
        var partidos = CalcularEmparejamientos(fase, torneo);

        if (partidos is null)
        {
            return ResultadoServicio<ResumenRonda>.Invalido(string.Empty, ReglasSuizo.MensajeSinRivales);
        }

        if (string.IsNullOrEmpty(firma) || firma != Firma(partidos))
        {
            return ResultadoServicio<ResumenRonda>.Invalido(
                string.Empty,
                "Los resultados cambiaron desde la vista previa: revisa los emparejamientos otra vez antes de confirmar.");
        }

        // 4) EFECTOS: la ronda con todos sus partidos se guarda de una vez.
        int numero = generadas + 1;
        fase.Rondas.Add(GeneradorSuizo.CrearRonda(numero, partidos));

        try
        {
            await _contexto.SaveChangesAsync();
            await transaccion.CommitAsync();
        }
        catch (Exception ex) when (ex is DbUpdateException || ex is SqliteException)
        {
            _logger.LogError(ex, "No se pudo generar la ronda {Numero} del torneo {Codigo}.", numero, torneo.Codigo);

            return ResultadoServicio<ResumenRonda>.Invalido(
                string.Empty,
                "No se pudo generar la ronda. No se hizo ningún cambio; inténtalo de nuevo.");
        }

        var descansa = partidos.FirstOrDefault(p => p.IdVisitante is null);

        string? nombreDescansa = descansa is null
            ? null
            : fase.Participantes.First(p => p.IdEquipo == descansa.IdLocal).Equipo!.Nombre;

        return ResultadoServicio<ResumenRonda>.Correcto(
            new ResumenRonda(torneo, numero, total, partidos.Count(p => p.IdVisitante.HasValue), nombreDescansa));
    }

    // ------------------------------------------------------------------
    // DESHACER LA ÚLTIMA RONDA
    // ------------------------------------------------------------------

    public async Task<ResultadoServicio<Torneo>> DeshacerUltimaRondaAsync(int idUsuario, string? codigoTorneo)
    {
        var codigo = ReglasEquipo.NormalizarCodigo(codigoTorneo);
        var torneo = await _contexto.Torneos.AsNoTracking().FirstOrDefaultAsync(t => t.Codigo == codigo);

        if (torneo is null)
        {
            return ResultadoServicio<Torneo>.NoEncontrado();
        }

        if (torneo.IdOrganizador != idUsuario)
        {
            return ResultadoServicio<Torneo>.SinPermiso();
        }

        var fase = torneo.Formato == FormatoTorneo.Suizo
            ? await CargarFaseAsync(torneo.IdTorneo, soloLectura: true)
            : null;

        if (fase is null)
        {
            return ResultadoServicio<Torneo>.Invalido(string.Empty, "Este torneo no tiene un calendario de Sistema Suizo.");
        }

        int generadas = RondasGeneradas(fase);
        var ultima = UltimaRonda(fase);

        bool actividad = ultima is not null && generadas >= 2 && await HayActividadAsync(ultima.IdRonda);
        var motivo = ReglasSuizo.MotivoNoDeshacer(torneo, generadas, actividad);

        if (motivo is not null || ultima is null)
        {
            return ResultadoServicio<Torneo>.Invalido(string.Empty, motivo ?? "No hay ninguna ronda que deshacer.");
        }

        try
        {
            // Los partidos de la ronda se borran en cascada (ON DELETE CASCADE): no tienen actividad, no se pierde nada.
            await _contexto.Rondas.Where(r => r.IdRonda == ultima.IdRonda).ExecuteDeleteAsync();
        }
        catch (Exception ex) when (ex is DbUpdateException || ex is SqliteException)
        {
            _logger.LogError(ex, "No se pudo deshacer la ronda {Numero} del torneo {Codigo}.", ultima.Numero, torneo.Codigo);
            return ResultadoServicio<Torneo>.Invalido(string.Empty, "No se pudo deshacer la ronda. Inténtalo de nuevo.");
        }

        return ResultadoServicio<Torneo>.Correcto(torneo);
    }

    // ------------------------------------------------------------------
    // TERMINAR ANTES DE TIEMPO (ya no hay rivales sin repetir)
    // ------------------------------------------------------------------

    public async Task<ResultadoServicio<Torneo>> AcortarAsync(int idUsuario, string? codigoTorneo)
    {
        var codigo = ReglasEquipo.NormalizarCodigo(codigoTorneo);
        var torneo = await _contexto.Torneos.FirstOrDefaultAsync(t => t.Codigo == codigo);

        if (torneo is null)
        {
            return ResultadoServicio<Torneo>.NoEncontrado();
        }

        if (torneo.IdOrganizador != idUsuario)
        {
            return ResultadoServicio<Torneo>.SinPermiso();
        }

        var fase = torneo.Formato == FormatoTorneo.Suizo
            ? await CargarFaseAsync(torneo.IdTorneo, soloLectura: false)
            : null;

        if (fase is null)
        {
            return ResultadoServicio<Torneo>.Invalido(string.Empty, "Este torneo no tiene un calendario de Sistema Suizo.");
        }

        int generadas = RondasGeneradas(fase);
        int total = fase.NumRondas ?? 0;

        // Las mismas reglas que para generar: En curso, rondas por generar y la ronda actual terminada.
        var motivo = ReglasSuizo.MotivoNoGenerar(torneo, generadas, total, Pendientes(fase));

        if (motivo is not null)
        {
            return ResultadoServicio<Torneo>.Invalido(string.Empty, motivo);
        }

        // Solo se acorta si de verdad ya no hay emparejamiento posible: no sirve para "saltarse" rondas.
        if (CalcularEmparejamientos(fase, torneo) is not null)
        {
            return ResultadoServicio<Torneo>.Invalido(
                string.Empty,
                "Todavía se puede generar la siguiente ronda sin repetir rival: el torneo no se puede acortar.");
        }

        fase.NumRondas = generadas;

        try
        {
            await _contexto.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "No se pudo acortar el torneo {Codigo}.", torneo.Codigo);
            return ResultadoServicio<Torneo>.Invalido(string.Empty, "No se pudo acortar el torneo. Inténtalo de nuevo.");
        }

        return ResultadoServicio<Torneo>.Correcto(torneo);
    }

    // ------------------------------------------------------------------
    // Métodos auxiliares privados
    // ------------------------------------------------------------------

    /// <summary>
    /// La fase Suizo del torneo con sus participantes (y su equipo), sus rondas y los partidos de cada una.
    /// Con soloLectura = false EF sigue los objetos (hace falta para agregar una ronda o cambiar NumRondas).
    /// </summary>
    private async Task<Fase?> CargarFaseAsync(int idTorneo, bool soloLectura)
    {
        // AsSplitQuery: dos colecciones (participantes y rondas) en una sola consulta multiplicarían las filas.
        IQueryable<Fase> consulta = _contexto.Fases
            .Include(f => f.Participantes).ThenInclude(p => p.Equipo)
            .Include(f => f.Rondas).ThenInclude(r => r.Partidos)
            .AsSplitQuery();

        if (soloLectura)
        {
            consulta = consulta.AsNoTracking();
        }

        return await consulta.FirstOrDefaultAsync(f => f.IdTorneo == idTorneo && f.Tipo == TipoFase.Suizo);
    }

    private static int RondasGeneradas(Fase fase) =>
        fase.Rondas.Count == 0 ? 0 : fase.Rondas.Max(r => r.Numero);

    private static Ronda? UltimaRonda(Fase fase) =>
        fase.Rondas.OrderByDescending(r => r.Numero).FirstOrDefault();

    /// <summary>Partidos con rival de toda la fase que todavía no están Finalizados (los descansos no se juegan).</summary>
    private static int Pendientes(Fase fase) =>
        fase.Rondas
            .SelectMany(r => r.Partidos)
            .Count(p => p.IdVisitante != null && p.Estado != EstadoPartido.Finalizado);

    /// <summary>¿Algún partido real de la ronda se inició, se jugó, tiene marcador, historial de estados o eventos?</summary>
    private Task<bool> HayActividadAsync(int idRonda) =>
        _contexto.Partidos.AnyAsync(p =>
            p.IdRonda == idRonda
            && p.IdVisitante != null
            && (p.Estado != EstadoPartido.Programado
                || p.GolesLocal != null
                || p.CambiosEstado.Any()
                || p.Eventos.Any()));

    /// <summary>
    /// Emparejamientos de la siguiente ronda con los resultados actuales (null = ya no hay combinación posible).
    /// Se le dice al generador cuántas rondas faltarán DESPUÉS de esta, para que mire hacia adelante y no deje al
    /// torneo sin rivales posibles en las últimas rondas.
    /// </summary>
    private static IReadOnlyList<EmparejamientoLiga>? CalcularEmparejamientos(Fase fase, Torneo torneo)
    {
        int restantes = Math.Max(0, (fase.NumRondas ?? 0) - RondasGeneradas(fase) - 1);

        return GeneradorSuizo.SiguienteRonda(ConstruirEquipos(fase, torneo), restantes);
    }

    /// <summary>
    /// Resume a cada participante: puntos, diferencia y goles a favor (solo partidos Finalizados), con quién ya
    /// se enfrentó (también los partidos todavía no jugados: no se puede repetir rival), si ya descansó y cuántas
    /// veces fue local o visitante. El descanso suma una victoria 0-0, igual que la vista vw_tabla_posiciones.
    /// </summary>
    private static List<EquipoSuizo> ConstruirEquipos(Fase fase, Torneo torneo)
    {
        var partidos = fase.Rondas.SelectMany(r => r.Partidos).ToList();
        var equipos = new List<EquipoSuizo>();

        foreach (var participante in fase.Participantes)
        {
            int id = participante.IdEquipo;
            int puntos = 0, golesFavor = 0, golesContra = 0, locales = 0, visitantes = 0;
            bool yaDescanso = false;
            var rivales = new HashSet<int>();

            foreach (var partido in partidos)
            {
                bool esLocal = partido.IdLocal == id;

                if (!esLocal && partido.IdVisitante != id)
                {
                    continue; // partido de otros dos equipos
                }

                // Descanso: no tiene rival ni marcador, y cuenta como una victoria.
                if (partido.IdVisitante is null)
                {
                    yaDescanso = true;
                    puntos += torneo.PuntosVictoria;
                    continue;
                }

                rivales.Add(esLocal ? partido.IdVisitante.Value : partido.IdLocal);

                if (esLocal)
                {
                    locales++;
                }
                else
                {
                    visitantes++;
                }

                if (partido.Estado != EstadoPartido.Finalizado)
                {
                    continue; // programado, en vivo o suspendido: cuenta como rival, no como resultado
                }

                int propios = (esLocal ? partido.GolesLocal : partido.GolesVisitante) ?? 0;
                int ajenos = (esLocal ? partido.GolesVisitante : partido.GolesLocal) ?? 0;

                golesFavor += propios;
                golesContra += ajenos;

                puntos += propios > ajenos ? torneo.PuntosVictoria
                    : propios == ajenos ? torneo.PuntosEmpate
                    : torneo.PuntosDerrota;
            }

            equipos.Add(new EquipoSuizo(
                id,
                participante.Semilla ?? int.MaxValue,
                puntos,
                golesFavor - golesContra,
                golesFavor,
                yaDescanso,
                locales,
                visitantes,
                rivales));
        }

        return equipos;
    }

    /// <summary>
    /// Resumen de los emparejamientos ("3-5;4-6;7-D"; D = descanso). Dos cálculos con los mismos resultados dan
    /// la misma firma, porque el generador siempre ordena igual.
    /// </summary>
    private static string Firma(IReadOnlyList<EmparejamientoLiga> partidos) =>
        string.Join(";", partidos.Select(p => $"{p.IdLocal}-{(p.IdVisitante.HasValue ? p.IdVisitante.Value.ToString() : "D")}"));
}
