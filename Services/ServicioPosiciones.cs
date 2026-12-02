using FairPlay.Data;
using FairPlay.Models;
using FairPlay.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace FairPlay.Services;

public class ServicioPosiciones : IServicioPosiciones
{
    private readonly FairPlayContext _contexto;

    // ASP.NET Core entrega el contexto solo (inyección de dependencias).
    public ServicioPosiciones(FairPlayContext contexto)
    {
        _contexto = contexto;
    }

    // ------------------------------------------------------------------
    // TABLA DE POSICIONES
    // ------------------------------------------------------------------

    public async Task<ResultadoServicio<PosicionesTorneo>> ObtenerPosicionesAsync(string? codigoTorneo)
    {
        var torneo = await BuscarTorneoAsync(codigoTorneo);

        if (torneo is null)
        {
            return ResultadoServicio<PosicionesTorneo>.NoEncontrado();
        }

        var tablas = ReglasPosiciones.EstadisticasDisponibles(torneo.Estado)
            ? await CalcularTablasAsync(torneo)
            : new List<TablaFase>();

        // El campeón es el primero de la tabla, y solo se muestra con el torneo Finalizado.
        var campeon = ReglasPosiciones.HayCampeonPorTabla(torneo)
            ? PrimeroDeLaTabla(tablas)
            : null;

        return ResultadoServicio<PosicionesTorneo>.Correcto(new PosicionesTorneo(torneo, tablas, campeon));
    }

    public async Task<FilaPosicion?> ObtenerCampeonAsync(Torneo torneo)
    {
        if (!ReglasPosiciones.HayCampeonPorTabla(torneo))
        {
            return null;
        }

        return PrimeroDeLaTabla(await CalcularTablasAsync(torneo));
    }

    private static FilaPosicion? PrimeroDeLaTabla(IReadOnlyList<TablaFase> tablas) =>
        tablas.FirstOrDefault()?.Filas.FirstOrDefault();

    /// <summary>
    /// Arma una tabla por cada fase de liga o suizo (y por cada grupo, si los hay).
    /// La vista SQL vw_tabla_posiciones hace las sumas, pero tiene dos límites que se resuelven aquí:
    ///   - Solo trae equipos con al menos un partido finalizado: los demás se agregan con todo en 0.
    ///   - No ordena: el orden y los desempates los decide ReglasPosiciones.
    /// </summary>
    private async Task<List<TablaFase>> CalcularTablasAsync(Torneo torneo)
    {
        var tablas = new List<TablaFase>();

        // Las eliminatorias se excluyen: la vista también suma sus partidos, pero no tienen tabla.
        var fases = await _contexto.Fases
            .AsNoTracking()
            .Where(f => f.IdTorneo == torneo.IdTorneo && f.Tipo != TipoFase.Eliminatoria)
            .OrderBy(f => f.Orden)
            .ToListAsync();

        if (fases.Count == 0)
        {
            return tablas;
        }

        var idsFases = fases.Select(f => f.IdFase).ToList();

        // 1) Quiénes juegan cada fase (aunque todavía no hayan jugado).
        var participantes = await _contexto.ParticipantesFase
            .AsNoTracking()
            .Include(p => p.Equipo)
            .Include(p => p.Grupo)
            .Where(p => idsFases.Contains(p.IdFase))
            .ToListAsync();

        // 2) Las sumas que calcula la vista SQL (PJ, PG, PE, PP, GF, GC, DG y puntos).
        var sumas = await _contexto.TablaPosiciones
            .Where(t => idsFases.Contains(t.IdFase))
            .ToListAsync();

        // 3) Los partidos, para el enfrentamiento directo.
        var partidos = await _contexto.Partidos
            .AsNoTracking()
            .Include(p => p.Ronda)
            .Where(p => idsFases.Contains(p.Ronda!.IdFase))
            .ToListAsync();

        // ToLookup crea un "diccionario" (fase, equipo) -> filas de la vista. Si no hay, devuelve vacío.
        var sumasPorEquipo = sumas.ToLookup(s => (s.IdFase, s.IdEquipo));

        foreach (var fase in fases)
        {
            var partidosDeLaFase = partidos.Where(p => p.Ronda!.IdFase == fase.IdFase).ToList();

            // Una tabla por grupo. Sin grupos (Liga y Suizo) queda un solo bloque con IdGrupo = null.
            var bloques = participantes
                .Where(p => p.IdFase == fase.IdFase)
                .GroupBy(p => p.IdGrupo)
                .OrderBy(g => g.First().Grupo?.Nombre);

            foreach (var bloque in bloques)
            {
                var filas = bloque.Select(p => CrearFila(p, sumasPorEquipo[(fase.IdFase, p.IdEquipo)].ToList()));

                var grupo = bloque.First().Grupo;
                var titulo = grupo is null ? fase.Nombre : $"{fase.Nombre} · {grupo.Nombre}";

                var ordenadas = ReglasPosiciones.Ordenar(filas, partidosDeLaFase, torneo);
                int? cupos = grupo is null ? null : fase.ClasificanPorGrupo;

                if (cupos is int cantidad)
                {
                    var clasificados = bloque.Where(p => p.Clasificado).Select(p => p.IdEquipo).ToHashSet();

                    ordenadas = ReglasPosiciones.MarcarClasificacion(
                        ordenadas, cantidad, fase.Estado == EstadoFase.Cerrada, clasificados);
                }

                tablas.Add(new TablaFase(
                    fase.IdFase,
                    bloque.Key,
                    titulo,
                    ordenadas,
                    grupo?.Nombre,
                    cupos));
            }
        }

        return tablas;
    }

    /// <summary>Une a un participante con sus sumas. Sin filas en la vista, Sum() devuelve 0.</summary>
    private static FilaPosicion CrearFila(ParticipanteFase participante, List<TablaPosicion> sumas) =>
        new(
            participante.IdEquipo,
            participante.Equipo!.Nombre,
            participante.Equipo.LogoEscudo,
            participante.Semilla,
            sumas.Sum(s => s.Pj),
            sumas.Sum(s => s.Pg),
            sumas.Sum(s => s.Pe),
            sumas.Sum(s => s.Pp),
            sumas.Sum(s => s.Gf),
            sumas.Sum(s => s.Gc),
            sumas.Sum(s => s.Dg),
            sumas.Sum(s => s.Puntos));

    // ------------------------------------------------------------------
    // GOLEADORES
    // ------------------------------------------------------------------

    public async Task<ResultadoServicio<GoleadoresTorneo>> ObtenerGoleadoresAsync(string? codigoTorneo)
    {
        var torneo = await BuscarTorneoAsync(codigoTorneo);

        if (torneo is null)
        {
            return ResultadoServicio<GoleadoresTorneo>.NoEncontrado();
        }

        if (!ReglasPosiciones.EstadisticasDisponibles(torneo.Estado))
        {
            return ResultadoServicio<GoleadoresTorneo>.Correcto(new GoleadoresTorneo(torneo, new List<FilaGoleador>()));
        }

        // No se usa la vista vw_goleadores porque también cuenta partidos En vivo y Suspendidos,
        // y la regla decidida es contar solo los FINALIZADOS. Por eso se consulta con LINQ.
        // Tipo == Gol deja fuera los autogoles; IdJugador != null deja fuera los goles sin jugador.
        var goles = await _contexto.EventosPartido
            .AsNoTracking()
            .Where(e => e.Tipo == TipoEvento.Gol
                     && e.IdJugador != null
                     && e.Partido!.Estado == EstadoPartido.Finalizado
                     && e.Partido!.Ronda!.Fase!.IdTorneo == torneo.IdTorneo)
            .Select(e => new
            {
                e.Jugador!.IdJugador,
                e.Jugador!.Nombre,
                e.Jugador!.Apellido,
                e.Jugador!.IdEquipo,
                NombreEquipo = e.Jugador!.Equipo!.Nombre,
                e.Jugador!.Equipo!.LogoEscudo
            })
            .ToListAsync();

        // Cada elemento es UN gol: se agrupan por jugador y se cuentan (en memoria).
        var filas = goles
            .GroupBy(g => g.IdJugador)
            .Select(grupo =>
            {
                var datos = grupo.First();

                return new FilaGoleador(
                    grupo.Key,
                    $"{datos.Nombre} {datos.Apellido}",
                    datos.IdEquipo,
                    datos.NombreEquipo,
                    datos.LogoEscudo,
                    grupo.Count());
            });

        return ResultadoServicio<GoleadoresTorneo>.Correcto(
            new GoleadoresTorneo(torneo, ReglasPosiciones.NumerarGoleadores(filas)));
    }

    // ------------------------------------------------------------------
    // DISCIPLINA
    // ------------------------------------------------------------------

    public async Task<ResultadoServicio<DisciplinaTorneo>> ObtenerDisciplinaAsync(string? codigoTorneo)
    {
        var torneo = await BuscarTorneoAsync(codigoTorneo);

        if (torneo is null)
        {
            return ResultadoServicio<DisciplinaTorneo>.NoEncontrado();
        }

        if (!ReglasPosiciones.EstadisticasDisponibles(torneo.Estado))
        {
            return ResultadoServicio<DisciplinaTorneo>.Correcto(new DisciplinaTorneo(
                torneo, new List<FilaDisciplinaEquipo>(), new List<FilaDisciplinaJugador>()));
        }

        var tarjetas = await _contexto.EventosPartido
            .AsNoTracking()
            .Where(e => (e.Tipo == TipoEvento.Amarilla || e.Tipo == TipoEvento.Roja)
                     && e.IdJugador != null
                     && e.Partido!.Estado == EstadoPartido.Finalizado
                     && e.Partido!.Ronda!.Fase!.IdTorneo == torneo.IdTorneo)
            .Select(e => new
            {
                e.Tipo,
                e.Jugador!.IdJugador,
                e.Jugador!.Nombre,
                e.Jugador!.Apellido,
                e.Jugador!.IdEquipo,
                NombreEquipo = e.Jugador!.Equipo!.Nombre
            })
            .ToListAsync();

        // Todos los equipos que participan en el torneo, para que también salgan los que tienen 0 tarjetas.
        // Distinct: en Grupos + Copa un equipo participa en dos fases.
        var equipos = await _contexto.ParticipantesFase
            .AsNoTracking()
            .Where(p => p.Fase!.IdTorneo == torneo.IdTorneo)
            .Select(p => new { p.IdEquipo, p.Equipo!.Nombre, p.Equipo!.LogoEscudo })
            .Distinct()
            .ToListAsync();

        // Orden: primero más rojas, después más amarillas y al final por nombre.
        var porEquipo = equipos
            .Select(e => new FilaDisciplinaEquipo(
                e.IdEquipo,
                e.Nombre,
                e.LogoEscudo,
                tarjetas.Count(t => t.IdEquipo == e.IdEquipo && t.Tipo == TipoEvento.Amarilla),
                tarjetas.Count(t => t.IdEquipo == e.IdEquipo && t.Tipo == TipoEvento.Roja)))
            .OrderByDescending(f => f.Rojas)
            .ThenByDescending(f => f.Amarillas)
            .ThenBy(f => f.NombreEquipo, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var porJugador = tarjetas
            .GroupBy(t => t.IdJugador)
            .Select(grupo =>
            {
                var datos = grupo.First();

                return new FilaDisciplinaJugador(
                    grupo.Key,
                    $"{datos.Nombre} {datos.Apellido}",
                    datos.IdEquipo,
                    datos.NombreEquipo,
                    grupo.Count(t => t.Tipo == TipoEvento.Amarilla),
                    grupo.Count(t => t.Tipo == TipoEvento.Roja));
            })
            .OrderByDescending(f => f.Rojas)
            .ThenByDescending(f => f.Amarillas)
            .ThenBy(f => f.NombreJugador, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return ResultadoServicio<DisciplinaTorneo>.Correcto(new DisciplinaTorneo(torneo, porEquipo, porJugador));
    }

    // ------------------------------------------------------------------
    // Métodos auxiliares privados
    // ------------------------------------------------------------------

    private Task<Torneo?> BuscarTorneoAsync(string? codigoTorneo)
    {
        var codigo = ReglasEquipo.NormalizarCodigo(codigoTorneo);

        return _contexto.Torneos.AsNoTracking().FirstOrDefaultAsync(t => t.Codigo == codigo);
    }
}
