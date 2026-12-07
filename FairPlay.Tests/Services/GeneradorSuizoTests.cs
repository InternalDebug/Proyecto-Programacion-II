using FairPlay.Models;
using FairPlay.Models.Enums;
using FairPlay.Services;

namespace FairPlay.Tests;

/// <summary>
/// Pruebas de GeneradorSuizo (el emparejamiento del Sistema Suizo). Es una clase pura: recibe equipos con su
/// rendimiento y devuelve emparejamientos.
///
/// Dos tipos de prueba:
///   1) Casos pequeños escritos a mano, donde se sabe exactamente qué debe salir.
///   2) "Barridos": se SIMULAN torneos completos (4 a 32 equipos, muchas semillas) y se comprueba lo que siempre
///      debe cumplirse: todos juegan en cada ronda, nadie repite rival y nadie descansa dos veces.
///      Las semillas son fijas (partiendo de 12345), así que un fallo siempre se puede repetir (decisión D6).
/// </summary>
public class GeneradorSuizoTests
{
    private const int SemillaBase = 12345;

    // ------------------------------------------------------------------
    // Ayudas
    // ------------------------------------------------------------------

    /// <summary>Crea un EquipoSuizo con valores por defecto para escribir solo lo que importa en cada prueba.</summary>
    private static EquipoSuizo Eq(
        int id,
        int? semilla = null,
        int puntos = 0,
        int dg = 0,
        int gf = 0,
        bool yaDescanso = false,
        int locales = 0,
        int visitantes = 0,
        int[]? rivales = null) =>
        new(id, semilla ?? id, puntos, dg, gf, yaDescanso, locales, visitantes,
            new HashSet<int>(rivales ?? Array.Empty<int>()));

    private static EmparejamientoLiga Par(int local, int? visitante) => new(local, visitante);

    /// <summary>Lo que acumula un equipo durante una simulación.</summary>
    private sealed class Acumulado
    {
        public int Puntos;
        public int Gf;
        public int Gc;
        public int Locales;
        public int Visitantes;
        public bool YaDescanso;
        public HashSet<int> Rivales { get; } = new();
    }

    /// <summary>
    /// Juega una ronda en la simulación con marcadores al azar (0 a 4 goles). Un descanso cuenta como victoria 0-0,
    /// igual que en la vista vw_tabla_posiciones para las fases suizas.
    /// </summary>
    private static void JugarRonda(
        IReadOnlyList<EmparejamientoLiga> ronda, Dictionary<int, Acumulado> estado, Random azar)
    {
        foreach (var partido in ronda)
        {
            var local = estado[partido.IdLocal];

            if (partido.IdVisitante is null)
            {
                local.YaDescanso = true;
                local.Puntos += 3;
                continue;
            }

            var visitante = estado[partido.IdVisitante.Value];

            int golesLocal = azar.Next(5);
            int golesVisitante = azar.Next(5);

            local.Gf += golesLocal;
            local.Gc += golesVisitante;
            visitante.Gf += golesVisitante;
            visitante.Gc += golesLocal;

            local.Locales++;
            visitante.Visitantes++;

            local.Rivales.Add(partido.IdVisitante.Value);
            visitante.Rivales.Add(partido.IdLocal);

            if (golesLocal > golesVisitante)
            {
                local.Puntos += 3;
            }
            else if (golesLocal < golesVisitante)
            {
                visitante.Puntos += 3;
            }
            else
            {
                local.Puntos += 1;
                visitante.Puntos += 1;
            }
        }
    }

    private static List<EquipoSuizo> AEquipos(Dictionary<int, Acumulado> estado) =>
        estado
            .Select(par => new EquipoSuizo(
                par.Key,
                par.Key, // semilla: el id coincide con la posición del sorteo
                par.Value.Puntos,
                par.Value.Gf - par.Value.Gc,
                par.Value.Gf,
                par.Value.YaDescanso,
                par.Value.Locales,
                par.Value.Visitantes,
                new HashSet<int>(par.Value.Rivales)))
            .ToList();

    /// <summary>
    /// Simula un torneo suizo completo de "equipos" y "rondas". Devuelve las rondas generadas, o null en
    /// "ronda" si el generador no pudo armar alguna (el mensaje dice cuál).
    /// </summary>
    private static (List<IReadOnlyList<EmparejamientoLiga>> Rondas, string? Fallo) SimularTorneo(
        int equipos, int rondas, int semilla)
    {
        var azar = new Random(semilla);
        var ids = Enumerable.Range(1, equipos).ToList();
        var estado = ids.ToDictionary(id => id, _ => new Acumulado());
        var resultado = new List<IReadOnlyList<EmparejamientoLiga>>();

        var primera = GeneradorSuizo.PrimeraRonda(ids);
        resultado.Add(primera);
        JugarRonda(primera, estado, azar);

        for (int numero = 2; numero <= rondas; numero++)
        {
            // rondasRestantes = las que faltarán DESPUÉS de esta (activa la mirada hacia adelante).
            var siguiente = GeneradorSuizo.SiguienteRonda(AEquipos(estado), rondas - numero);

            if (siguiente is null)
            {
                return (resultado, $"equipos={equipos}, rondas={rondas}, semilla={semilla}: no se pudo armar la ronda {numero}.");
            }

            resultado.Add(siguiente);
            JugarRonda(siguiente, estado, azar);
        }

        return (resultado, null);
    }

    /// <summary>Comprueba lo que TODO torneo suizo bien armado debe cumplir. Devuelve el primer problema o null.</summary>
    private static string? ProblemaDelTorneo(int equipos, IReadOnlyList<IReadOnlyList<EmparejamientoLiga>> rondas)
    {
        var yaJugaron = new HashSet<(int, int)>();
        var descansos = new HashSet<int>();

        for (int i = 0; i < rondas.Count; i++)
        {
            var ronda = rondas[i];
            int numero = i + 1;

            // Cada equipo aparece exactamente una vez en la ronda (jugando o descansando).
            var apariciones = ronda
                .SelectMany(p => p.IdVisitante is null ? new[] { p.IdLocal } : new[] { p.IdLocal, p.IdVisitante.Value })
                .ToList();

            if (apariciones.Count != equipos || apariciones.Distinct().Count() != equipos)
            {
                return $"Ronda {numero}: no aparecen todos los equipos exactamente una vez.";
            }

            // Con número par nadie descansa; con impar descansa exactamente uno.
            int cantidadDescansos = ronda.Count(p => p.IdVisitante is null);

            if (cantidadDescansos != equipos % 2)
            {
                return $"Ronda {numero}: hay {cantidadDescansos} descanso(s) y se esperaban {equipos % 2}.";
            }

            // El descanso va al final de la ronda.
            if (cantidadDescansos == 1 && ronda[ronda.Count - 1].IdVisitante is not null)
            {
                return $"Ronda {numero}: el descanso no está al final.";
            }

            foreach (var partido in ronda)
            {
                if (partido.IdVisitante is null)
                {
                    if (!descansos.Add(partido.IdLocal))
                    {
                        return $"Ronda {numero}: el equipo {partido.IdLocal} descansa por segunda vez.";
                    }

                    continue;
                }

                var pareja = (Math.Min(partido.IdLocal, partido.IdVisitante.Value),
                              Math.Max(partido.IdLocal, partido.IdVisitante.Value));

                if (!yaJugaron.Add(pareja))
                {
                    return $"Ronda {numero}: {pareja.Item1} y {pareja.Item2} ya se habían enfrentado.";
                }
            }
        }

        return null;
    }

    // ------------------------------------------------------------------
    // PrimeraRonda
    // ------------------------------------------------------------------

    [Fact]
    public void PrimeraRonda_CuatroEquipos_EmparejaPrimeroConLaMitadMasUnoYAlternaLaLocalia()
    {
        var ronda = GeneradorSuizo.PrimeraRonda(new[] { 1, 2, 3, 4 });

        // Mesa 0: 1 vs 3 (el 1 de local). Mesa 1: 2 vs 4, pero la localía se alterna (el 4 de local).
        Assert.Equal(new[] { Par(1, 3), Par(4, 2) }, ronda);
    }

    [Fact]
    public void PrimeraRonda_SeisEquipos_UsaLaMitadMasUnoEnCadaMesa()
    {
        var ronda = GeneradorSuizo.PrimeraRonda(new[] { 1, 2, 3, 4, 5, 6 });

        Assert.Equal(new[] { Par(1, 4), Par(5, 2), Par(3, 6) }, ronda);
    }

    [Fact]
    public void PrimeraRonda_NumeroImpar_ElUltimoDescansaYVaAlFinal()
    {
        var ronda = GeneradorSuizo.PrimeraRonda(new[] { 10, 20, 30, 40, 50 });

        Assert.Equal(new[] { Par(10, 30), Par(40, 20), Par(50, null) }, ronda);
    }

    [Fact]
    public void PrimeraRonda_UnSoloEquipo_Descansa()
    {
        var ronda = GeneradorSuizo.PrimeraRonda(new[] { 7 });

        Assert.Equal(new[] { Par(7, null) }, ronda);
    }

    [Fact]
    public void PrimeraRonda_SinEquipos_DevuelveListaVacia()
    {
        Assert.Empty(GeneradorSuizo.PrimeraRonda(Array.Empty<int>()));
    }

    [Fact]
    public void PrimeraRonda_UsaElOrdenRecibido_NoElValorDeLosIds()
    {
        // El orden de la lista ES el sorteo: el primero (id 9) se enfrenta al de la mitad + 1 (id 5), sin importar los ids.
        var ronda = GeneradorSuizo.PrimeraRonda(new[] { 9, 2, 5, 1 });

        Assert.Equal(new[] { Par(9, 5), Par(1, 2) }, ronda);
    }

    [Fact]
    public void PrimeraRonda_Barrido_TodosJueganUnaVezYSoloElImparDescansa()
    {
        for (int equipos = 1; equipos <= 40; equipos++)
        {
            var ids = Enumerable.Range(1, equipos).ToList();
            var ronda = GeneradorSuizo.PrimeraRonda(ids);

            string? problema = ProblemaDelTorneo(equipos, new[] { ronda });

            Assert.True(problema is null, $"{equipos} equipos: {problema}");
        }
    }

    // ------------------------------------------------------------------
    // SiguienteRonda: criterios de orden
    // ------------------------------------------------------------------

    [Fact]
    public void SiguienteRonda_LosPuntosPesanMasQueLaSemilla()
    {
        // El equipo 4 (peor semilla) tiene 3 puntos: va primero y se empareja con el 1.
        var equipos = new List<EquipoSuizo>
        {
            Eq(1), Eq(2), Eq(3), Eq(4, puntos: 3)
        };

        var ronda = GeneradorSuizo.SiguienteRonda(equipos);

        Assert.Equal(new[] { Par(4, 1), Par(2, 3) }, ronda);
    }

    [Fact]
    public void SiguienteRonda_ConMismosPuntos_DesempataLaDiferenciaDeGol()
    {
        var equipos = new List<EquipoSuizo>
        {
            Eq(1), Eq(2), Eq(3, dg: 2), Eq(4)
        };

        var ronda = GeneradorSuizo.SiguienteRonda(equipos);

        // Orden: 3, 1, 2, 4 -> (3 vs 1) y (2 vs 4).
        Assert.Equal(new[] { Par(3, 1), Par(2, 4) }, ronda);
    }

    [Fact]
    public void SiguienteRonda_ConMismosPuntosYDiferencia_DesempataLosGolesAFavor()
    {
        var equipos = new List<EquipoSuizo>
        {
            Eq(1), Eq(2, gf: 5), Eq(3), Eq(4)
        };

        var ronda = GeneradorSuizo.SiguienteRonda(equipos);

        // Orden: 2, 1, 3, 4 -> (2 vs 1) y (3 vs 4).
        Assert.Equal(new[] { Par(2, 1), Par(3, 4) }, ronda);
    }

    [Fact]
    public void SiguienteRonda_ConTodoIgual_DesempataLaSemillaYLuegoElId()
    {
        // Las semillas empatan (todas 1): decide el id, sin importar el orden en que llegue la lista.
        var equipos = new List<EquipoSuizo>
        {
            Eq(4, semilla: 1), Eq(3, semilla: 1), Eq(2, semilla: 1), Eq(1, semilla: 1)
        };

        var ronda = GeneradorSuizo.SiguienteRonda(equipos);

        Assert.Equal(new[] { Par(1, 2), Par(3, 4) }, ronda);
    }

    [Fact]
    public void SiguienteRonda_ElOrdenDeLaListaDeEntradaNoCambiaElResultado()
    {
        var equipos = new List<EquipoSuizo>
        {
            Eq(1, puntos: 3, dg: 1, gf: 1, rivales: new[] { 3 }),
            Eq(2, puntos: 0, dg: -1, rivales: new[] { 4 }),
            Eq(3, puntos: 0, dg: -1, rivales: new[] { 1 }),
            Eq(4, puntos: 3, dg: 1, gf: 1, rivales: new[] { 2 })
        };

        var normal = GeneradorSuizo.SiguienteRonda(equipos);
        var alReves = GeneradorSuizo.SiguienteRonda(equipos.AsEnumerable().Reverse().ToList());

        Assert.NotNull(normal);
        Assert.Equal(normal, alReves);
    }

    [Fact]
    public void SiguienteRonda_MismosDatos_DaSiempreElMismoResultado()
    {
        var equipos = Enumerable.Range(1, 9)
            .Select(id => Eq(id, puntos: id % 3, dg: id % 2))
            .ToList();

        var primera = GeneradorSuizo.SiguienteRonda(equipos, rondasRestantes: 2);
        var segunda = GeneradorSuizo.SiguienteRonda(equipos, rondasRestantes: 2);

        Assert.NotNull(primera);
        Assert.Equal(primera, segunda);
    }

    // ------------------------------------------------------------------
    // SiguienteRonda: no repetir rival y backtracking
    // ------------------------------------------------------------------

    [Fact]
    public void SiguienteRonda_NoRepiteRival_BuscaAlSiguienteMejor()
    {
        // 1 y 2 ya jugaron: el 1 se empareja con el 3 y el 2 con el 4.
        var equipos = new List<EquipoSuizo>
        {
            Eq(1, rivales: new[] { 2 }),
            Eq(2, rivales: new[] { 1 }),
            Eq(3),
            Eq(4)
        };

        var ronda = GeneradorSuizo.SiguienteRonda(equipos);

        Assert.Equal(new[] { Par(1, 3), Par(2, 4) }, ronda);
    }

    [Fact]
    public void SiguienteRonda_SiElPrimerEmparejamientoDejaSinParejaAOtros_RetrocedeYProbaOtro()
    {
        // Lo "natural" sería 1-2 y 3-4, pero el 3 y el 4 ya jugaron entre sí: hay que retroceder y armar 1-3 y 2-4.
        var equipos = new List<EquipoSuizo>
        {
            Eq(1),
            Eq(2),
            Eq(3, rivales: new[] { 4 }),
            Eq(4, rivales: new[] { 3 })
        };

        var ronda = GeneradorSuizo.SiguienteRonda(equipos);

        Assert.Equal(new[] { Par(1, 3), Par(2, 4) }, ronda);
    }

    [Fact]
    public void SiguienteRonda_TodosYaSeEnfrentaron_DevuelveNull()
    {
        var equipos = new List<EquipoSuizo>
        {
            Eq(1, rivales: new[] { 2, 3, 4 }),
            Eq(2, rivales: new[] { 1, 3, 4 }),
            Eq(3, rivales: new[] { 1, 2, 4 }),
            Eq(4, rivales: new[] { 1, 2, 3 })
        };

        Assert.Null(GeneradorSuizo.SiguienteRonda(equipos));
    }

    [Fact]
    public void SiguienteRonda_NumeroImparYTodosYaDescansaron_DevuelveNull()
    {
        // Con 3 equipos alguien debe descansar, pero los tres ya tuvieron su descanso.
        var equipos = new List<EquipoSuizo>
        {
            Eq(1, yaDescanso: true),
            Eq(2, yaDescanso: true),
            Eq(3, yaDescanso: true)
        };

        Assert.Null(GeneradorSuizo.SiguienteRonda(equipos));
    }

    [Fact]
    public void SiguienteRonda_SinEquipos_DevuelveListaVacia()
    {
        var ronda = GeneradorSuizo.SiguienteRonda(new List<EquipoSuizo>());

        Assert.NotNull(ronda);
        Assert.Empty(ronda);
    }

    // ------------------------------------------------------------------
    // SiguienteRonda: descanso con número impar
    // ------------------------------------------------------------------

    [Fact]
    public void SiguienteRonda_NumeroImpar_DescansaElPeorClasificadoQueNoHayaDescansado()
    {
        // Orden: 1, 4 (3 puntos), 5 (3 puntos pero menos diferencia), 2, 3. El peor es el 3.
        var equipos = new List<EquipoSuizo>
        {
            Eq(1, puntos: 3, dg: 1, gf: 1, rivales: new[] { 3 }),
            Eq(2, puntos: 0, dg: -1, rivales: new[] { 4 }),
            Eq(3, puntos: 0, dg: -1, rivales: new[] { 1 }),
            Eq(4, puntos: 3, dg: 1, gf: 1, rivales: new[] { 2 }),
            Eq(5, puntos: 3, yaDescanso: true)
        };

        var ronda = GeneradorSuizo.SiguienteRonda(equipos);

        Assert.NotNull(ronda);
        Assert.Equal(Par(3, null), ronda[ronda.Count - 1]);
        Assert.Equal(new[] { Par(1, 4), Par(5, 2), Par(3, null) }, ronda);
    }

    [Fact]
    public void SiguienteRonda_SiElPeorYaDescanso_ElDescansoPasaAlSiguientePeor()
    {
        var equipos = new List<EquipoSuizo>
        {
            Eq(1, puntos: 3, dg: 1, gf: 1, rivales: new[] { 3 }),
            Eq(2, puntos: 0, dg: -1, rivales: new[] { 4 }),
            Eq(3, puntos: 0, dg: -1, yaDescanso: true, rivales: new[] { 1 }),
            Eq(4, puntos: 3, dg: 1, gf: 1, rivales: new[] { 2 }),
            Eq(5, puntos: 3)
        };

        var ronda = GeneradorSuizo.SiguienteRonda(equipos);

        Assert.NotNull(ronda);
        Assert.Equal(Par(2, null), ronda[ronda.Count - 1]);
        Assert.DoesNotContain(ronda, p => p.IdLocal == 3 && p.IdVisitante is null);
    }

    [Fact]
    public void SiguienteRonda_SiElPeorNoPuedeDescansarPorqueDejariaAlRestoSinPareja_DescansaOtro()
    {
        // 5 equipos. Ya se jugaron: 1-2, 1-3, 1-4 y 2-3. Por eso:
        //   - Si descansa el 5 (el peor), el 1 no tiene rival posible (ya jugó con 2, 3 y 4).
        //   - Si descansa el 4, el 2 y el 3 quedan solos frente a frente, y ya jugaron entre sí.
        //   - Si descansa el 3, queda 1-5 y 2-4: es la primera opción que funciona.
        var equipos = new List<EquipoSuizo>
        {
            Eq(1, puntos: 9, rivales: new[] { 2, 3, 4 }),
            Eq(2, puntos: 6, rivales: new[] { 1, 3 }),
            Eq(3, puntos: 3, rivales: new[] { 1, 2 }),
            Eq(4, puntos: 1, rivales: new[] { 1 }),
            Eq(5, puntos: 0)
        };

        var ronda = GeneradorSuizo.SiguienteRonda(equipos);

        Assert.NotNull(ronda);
        Assert.Equal(3, ronda.Count);

        // Descansa el 3 (al final de la ronda).
        Assert.Equal(Par(3, null), ronda[ronda.Count - 1]);

        // El 1 solo podía enfrentar al 5, y el 2 al 4.
        Assert.Contains(ronda, p =>
            (p.IdLocal == 1 && p.IdVisitante == 5) || (p.IdLocal == 5 && p.IdVisitante == 1));
        Assert.Contains(ronda, p =>
            (p.IdLocal == 2 && p.IdVisitante == 4) || (p.IdLocal == 4 && p.IdVisitante == 2));
    }

    // ------------------------------------------------------------------
    // SiguienteRonda: localía
    // ------------------------------------------------------------------

    [Fact]
    public void SiguienteRonda_EsLocalElQueTieneMenosPartidosComoLocal()
    {
        // El 1 (mejor clasificado) ya fue local dos veces; el 2 fue visitante dos veces: el 2 juega en casa.
        var equipos = new List<EquipoSuizo>
        {
            Eq(1, locales: 2, visitantes: 0),
            Eq(2, locales: 0, visitantes: 2)
        };

        var ronda = GeneradorSuizo.SiguienteRonda(equipos);

        Assert.Equal(new[] { Par(2, 1) }, ronda);
    }

    [Fact]
    public void SiguienteRonda_ConElMismoBalanceDeLocalia_EsLocalElMejorClasificado()
    {
        var equipos = new List<EquipoSuizo>
        {
            Eq(1, locales: 1, visitantes: 1),
            Eq(2, locales: 3, visitantes: 3)
        };

        var ronda = GeneradorSuizo.SiguienteRonda(equipos);

        Assert.Equal(new[] { Par(1, 2) }, ronda);
    }

    // ------------------------------------------------------------------
    // SiguienteRonda: mirada hacia adelante
    // ------------------------------------------------------------------

    [Fact]
    public void SiguienteRonda_ConRondasRestantesSinSalida_AunAsiDevuelveUnaRondaValida()
    {
        // 1-2 y 3-4 ya se jugaron. Quedan solo 2 emparejamientos completos posibles (1-3/2-4 y 1-4/2-3),
        // así que pedir 2 rondas MÁS después de esta es imposible. El generador no debe dejar atascado al
        // organizador: reintenta sin mirar hacia adelante.
        var equipos = new List<EquipoSuizo>
        {
            Eq(1, rivales: new[] { 2 }),
            Eq(2, rivales: new[] { 1 }),
            Eq(3, rivales: new[] { 4 }),
            Eq(4, rivales: new[] { 3 })
        };

        var ronda = GeneradorSuizo.SiguienteRonda(equipos, rondasRestantes: 2);

        Assert.NotNull(ronda);
        Assert.Equal(2, ronda.Count);

        // No se repite ninguno de los dos partidos ya jugados (1-2 y 3-4), en ningún sentido.
        Assert.DoesNotContain(ronda, p =>
            (p.IdLocal, p.IdVisitante) is (1, 2) or (2, 1) or (3, 4) or (4, 3));
    }

    // ------------------------------------------------------------------
    // CrearRonda
    // ------------------------------------------------------------------

    [Fact]
    public void CrearRonda_ArmaLaRondaConNombreYPartidosEnElMismoOrden()
    {
        var ronda = GeneradorSuizo.CrearRonda(3, new[] { Par(1, 2), Par(3, 4), Par(5, null) });
        var partidos = ronda.Partidos.ToList();

        Assert.Equal(3, ronda.Numero);
        Assert.Equal("Ronda 3", ronda.Nombre);
        Assert.Equal(3, partidos.Count);

        Assert.Equal(1, partidos[0].IdLocal);
        Assert.Equal(2, partidos[0].IdVisitante);
        Assert.Equal(3, partidos[1].IdLocal);
        Assert.Equal(4, partidos[1].IdVisitante);
        Assert.Equal(5, partidos[2].IdLocal);
        Assert.Null(partidos[2].IdVisitante);
    }

    [Fact]
    public void CrearRonda_ElDescansoNaceFinalizadoSinMarcador_ElRestoProgramado()
    {
        var ronda = GeneradorSuizo.CrearRonda(1, new[] { Par(1, 2), Par(3, null) });
        var partidos = ronda.Partidos.ToList();

        Assert.Equal(EstadoPartido.Programado, partidos[0].Estado);

        Assert.Equal(EstadoPartido.Finalizado, partidos[1].Estado);
        Assert.Null(partidos[1].GolesLocal);
        Assert.Null(partidos[1].GolesVisitante);
        Assert.True(partidos[1].EsDescanso);
    }

    [Fact]
    public void CrearRonda_SinEmparejamientos_DaUnaRondaVacia()
    {
        var ronda = GeneradorSuizo.CrearRonda(2, Array.Empty<EmparejamientoLiga>());

        Assert.Equal("Ronda 2", ronda.Nombre);
        Assert.Empty(ronda.Partidos);
    }

    // ------------------------------------------------------------------
    // Barridos: torneos completos simulados
    // ------------------------------------------------------------------

    /// <summary>Tamaños de 4 a 32 equipos (pares e impares).</summary>
    public static IEnumerable<object[]> TamanosDeTorneo() =>
        Enumerable.Range(4, 29).Select(n => new object[] { n });

    /// <summary>Tamaños de 4 a 16 equipos, para los barridos más pesados.</summary>
    public static IEnumerable<object[]> TamanosPequenos() =>
        Enumerable.Range(4, 13).Select(n => new object[] { n });

    [Theory]
    [MemberData(nameof(TamanosDeTorneo))]
    public void Barrido_ConLasRondasSugeridas_NadieRepiteRivalNiDescansaDosVeces(int equipos)
    {
        int rondas = ReglasSuizo.RondasSugeridas(equipos);

        // 15 semillas distintas por tamaño: 15 torneos diferentes (otros resultados, otros desempates).
        for (int k = 0; k < 15; k++)
        {
            int semilla = SemillaBase + k;
            var (jugadas, fallo) = SimularTorneo(equipos, rondas, semilla);

            Assert.True(fallo is null, fallo);

            string? problema = ProblemaDelTorneo(equipos, jugadas);

            Assert.True(problema is null, $"equipos={equipos}, rondas={rondas}, semilla={semilla}: {problema}");
        }
    }

    [Theory]
    [MemberData(nameof(TamanosPequenos))]
    public void Barrido_ConElMaximoDeRondas_NadieRepiteRivalNiDescansaDosVeces(int equipos)
    {
        // El máximo de rondas es el caso más duro: con N par es una liga completa (N-1 rondas) y el generador
        // debe encontrar los emparejamientos que quedan sin repetir ninguno. ReglasSuizo.MaxRondas promete que se puede.
        int rondas = ReglasSuizo.MaxRondas(equipos);

        for (int k = 0; k < 5; k++)
        {
            int semilla = SemillaBase + k;
            var (jugadas, fallo) = SimularTorneo(equipos, rondas, semilla);

            Assert.True(fallo is null, fallo);

            string? problema = ProblemaDelTorneo(equipos, jugadas);

            Assert.True(problema is null, $"equipos={equipos}, rondas={rondas}, semilla={semilla}: {problema}");
        }
    }
}
