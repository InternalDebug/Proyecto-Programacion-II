using FairPlay.Models;
using FairPlay.Models.Enums;

namespace FairPlay.Services;

/// <summary>Una fase de eliminatoria armada en memoria, con sus conteos para el mensaje de confirmación.</summary>
public record FaseEliminatoria(Fase Fase, int Rondas, int Partidos, int PasanDirecto);

/// <summary>
/// Arma EN MEMORIA (sin guardar) una fase de eliminación directa. Antes este código estaba dentro de
/// ServicioCalendario; en la entrega D se movió aquí porque ahora lo usan dos servicios:
///   - ServicioCalendario: al iniciar una Copa (fase 1).
///   - ServicioGrupos: al cerrar la fase de grupos de Grupos + Copa (fase 2).
///
/// Crea una ronda por etapa (cuartos, semifinales, final...) y un cruce por enfrentamiento. Todos los cruces
/// se crean ya, enlazados entre sí (cruce siguiente), pero los PARTIDOS solo se crean para los cruces cuyos
/// dos equipos ya se conocen: los de la primera ronda y los de la segunda cuando dos equipos pasaron directo.
/// Los demás nacen cuando avanza el ganador (ServicioEliminatoria). La final es siempre a partido único.
/// </summary>
public static class FabricaEliminatoria
{
    /// <param name="idsPorSemilla">Los equipos ordenados por semilla: el primero es la semilla 1.</param>
    /// <param name="ordenFase">1 en una Copa; 2 cuando viene después de la fase de grupos.</param>
    public static FaseEliminatoria Crear(
        int idTorneo, int ordenFase, IReadOnlyList<int> idsPorSemilla, bool idaYVuelta)
    {
        var llave = GeneradorLlave.Generar(idsPorSemilla);

        var fase = new Fase
        {
            IdTorneo = idTorneo,
            Orden = ordenFase,
            Nombre = "Eliminatoria",
            Tipo = TipoFase.Eliminatoria,
            IdaYVuelta = idaYVuelta,
            Estado = EstadoFase.EnCurso
        };

        // La semilla guarda la posición con la que cada equipo entra a la llave.
        for (int i = 0; i < idsPorSemilla.Count; i++)
        {
            fase.Participantes.Add(new ParticipanteFase { IdEquipo = idsPorSemilla[i], Semilla = i + 1 });
        }

        // Cruces de cada ronda, en orden de posición: sirven para enlazar cada cruce con el de la ronda siguiente.
        var crucesPorRonda = new List<List<Cruce>>();
        int partidos = 0;
        int pasanDirecto = 0;

        for (int r = 0; r < llave.Count; r++)
        {
            var generada = llave[r];
            var ronda = new Ronda { Numero = generada.Numero, Nombre = generada.Nombre };
            var cruces = new List<Cruce>();

            // La final (última ronda) es siempre a partido único.
            bool esFinal = r == llave.Count - 1;
            bool dosPartidos = idaYVuelta && !esFinal;

            foreach (var c in generada.Cruces)
            {
                var cruce = new Cruce { Posicion = c.Posicion, IdEquipoA = c.IdEquipoA, IdEquipoB = c.IdEquipoB };

                if (c.PasaDirecto)
                {
                    // Bye: sin rival, el equipo A ya es el ganador y avanza solo (no se crea partido).
                    cruce.IdGanador = c.IdEquipoA;
                    pasanDirecto++;
                }

                ronda.Cruces.Add(cruce);
                cruces.Add(cruce);

                if (c.IdEquipoA.HasValue && c.IdEquipoB.HasValue)
                {
                    foreach (var partido in ReglasEliminatoria.PartidosDelCruce(c.IdEquipoA.Value, c.IdEquipoB.Value, dosPartidos))
                    {
                        // El partido cuelga de la ronda y del cruce; EF rellena id_ronda e id_cruce al guardar.
                        ronda.Partidos.Add(partido);
                        cruce.Partidos.Add(partido);
                        partidos++;
                    }
                }
            }

            fase.Rondas.Add(ronda);
            crucesPorRonda.Add(cruces);
        }

        // Enlace del cuadro: el cruce de índice i avanza al cruce de índice i / 2 de la ronda siguiente
        // (posición p -> posición (p + 1) / 2; el índice empieza en 0).
        for (int r = 0; r < crucesPorRonda.Count - 1; r++)
        {
            for (int i = 0; i < crucesPorRonda[r].Count; i++)
            {
                crucesPorRonda[r][i].CruceSiguiente = crucesPorRonda[r + 1][i / 2];
            }
        }

        return new FaseEliminatoria(fase, llave.Count, partidos, pasanDirecto);
    }
}
