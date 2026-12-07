using FairPlay.Models;
using FairPlay.Models.Enums;
using FairPlay.Services;

namespace FairPlay.Tests;

/// <summary>
/// Pruebas de ReglasPosiciones: el orden de la tabla (puntos, diferencia, goles a favor, enfrentamiento directo y
/// sorteo), la marca de clasificación y la numeración de los goleadores.
/// </summary>
public class ReglasPosicionesTests
{
    // ------------------------------------------------------------------
    // Ayudas para armar datos
    // ------------------------------------------------------------------

    /// <summary>Torneo con los puntos habituales: 3 por victoria, 1 por empate, 0 por derrota.</summary>
    private static Torneo TorneoNormal(FormatoTorneo formato = FormatoTorneo.Liga, EstadoTorneo estado = EstadoTorneo.EnCurso) =>
        new() { Formato = formato, Estado = estado };

    /// <summary>Una fila de la tabla. La diferencia de gol se calcula sola (gf - gc).</summary>
    private static FilaPosicion Fila(
        int id, string nombre, int puntos, int gf, int gc, int? semilla = null, int pj = 3) =>
        new(id, nombre, null, semilla, pj, 0, 0, 0, gf, gc, gf - gc, puntos);

    /// <summary>Un partido terminado entre dos equipos.</summary>
    private static Partido Terminado(int local, int visitante, int golesLocal, int golesVisitante) =>
        new()
        {
            IdLocal = local,
            IdVisitante = visitante,
            GolesLocal = golesLocal,
            GolesVisitante = golesVisitante,
            Estado = EstadoPartido.Finalizado
        };

    private static List<int> Ids(IEnumerable<FilaPosicion> filas) => filas.Select(f => f.IdEquipo).ToList();

    // ------------------------------------------------------------------
    // Qué se puede ver
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(EstadoTorneo.Borrador, false)]
    [InlineData(EstadoTorneo.Inscripcion, false)]
    [InlineData(EstadoTorneo.EnCurso, true)]
    [InlineData(EstadoTorneo.Finalizado, true)]
    public void EstadisticasDisponibles_SoloConElTorneoEnCursoOFinalizado(EstadoTorneo estado, bool esperado)
    {
        Assert.Equal(esperado, ReglasPosiciones.EstadisticasDisponibles(estado));
    }

    [Theory]
    [InlineData(FormatoTorneo.Liga, true)]
    [InlineData(FormatoTorneo.GruposCopa, true)]
    [InlineData(FormatoTorneo.Suizo, true)]
    [InlineData(FormatoTorneo.Copa, false)] // la Copa tiene llave, no tabla
    public void FormatoConTabla_TodosMenosLaCopa(FormatoTorneo formato, bool esperado)
    {
        Assert.Equal(esperado, ReglasPosiciones.FormatoConTabla(formato));
    }

    [Theory]
    [InlineData(FormatoTorneo.Liga, EstadoTorneo.Finalizado, true)]
    [InlineData(FormatoTorneo.Suizo, EstadoTorneo.Finalizado, true)]
    [InlineData(FormatoTorneo.Liga, EstadoTorneo.EnCurso, false)]
    [InlineData(FormatoTorneo.Suizo, EstadoTorneo.EnCurso, false)]
    [InlineData(FormatoTorneo.Copa, EstadoTorneo.Finalizado, false)]       // el campeón sale de la final
    [InlineData(FormatoTorneo.GruposCopa, EstadoTorneo.Finalizado, false)] // el campeón sale de la final
    public void HayCampeonPorTabla_SoloLigaYSuizoYSoloFinalizados(FormatoTorneo formato, EstadoTorneo estado, bool esperado)
    {
        var torneo = TorneoNormal(formato, estado);

        Assert.Equal(esperado, ReglasPosiciones.HayCampeonPorTabla(torneo));
    }

    // ------------------------------------------------------------------
    // Ordenar: criterios 1 a 3
    // ------------------------------------------------------------------

    [Fact]
    public void Ordenar_PrimeroPorPuntos()
    {
        var filas = new[]
        {
            Fila(1, "A", puntos: 3, gf: 1, gc: 1),
            Fila(2, "B", puntos: 6, gf: 1, gc: 1),
            Fila(3, "C", puntos: 0, gf: 1, gc: 1)
        };

        var tabla = ReglasPosiciones.Ordenar(filas, Array.Empty<Partido>(), TorneoNormal());

        Assert.Equal(new[] { 2, 1, 3 }, Ids(tabla));
    }

    [Fact]
    public void Ordenar_ConMismosPuntos_DesempataLaDiferenciaDeGol()
    {
        var filas = new[]
        {
            Fila(1, "A", puntos: 4, gf: 3, gc: 3),  // dg 0
            Fila(2, "B", puntos: 4, gf: 5, gc: 2),  // dg +3
            Fila(3, "C", puntos: 4, gf: 1, gc: 4)   // dg -3
        };

        var tabla = ReglasPosiciones.Ordenar(filas, Array.Empty<Partido>(), TorneoNormal());

        Assert.Equal(new[] { 2, 1, 3 }, Ids(tabla));
    }

    [Fact]
    public void Ordenar_ConMismosPuntosYDiferencia_DesempataLosGolesAFavor()
    {
        var filas = new[]
        {
            Fila(1, "A", puntos: 4, gf: 2, gc: 2),  // dg 0, gf 2
            Fila(2, "B", puntos: 4, gf: 6, gc: 6),  // dg 0, gf 6
            Fila(3, "C", puntos: 4, gf: 4, gc: 4)   // dg 0, gf 4
        };

        var tabla = ReglasPosiciones.Ordenar(filas, Array.Empty<Partido>(), TorneoNormal());

        Assert.Equal(new[] { 2, 3, 1 }, Ids(tabla));
    }

    [Fact]
    public void Ordenar_AsignaLasPosicionesDelUnoAlN()
    {
        var filas = new[]
        {
            Fila(1, "A", puntos: 1, gf: 0, gc: 0),
            Fila(2, "B", puntos: 9, gf: 0, gc: 0),
            Fila(3, "C", puntos: 5, gf: 0, gc: 0),
            Fila(4, "D", puntos: 3, gf: 0, gc: 0)
        };

        var tabla = ReglasPosiciones.Ordenar(filas, Array.Empty<Partido>(), TorneoNormal());

        Assert.Equal(new[] { 1, 2, 3, 4 }, tabla.Select(f => f.Posicion).ToArray());
        Assert.Equal(new[] { 2, 3, 4, 1 }, Ids(tabla));
    }

    [Fact]
    public void Ordenar_ConservaLosDatosDeCadaFila_SoloAgregaLaPosicion()
    {
        var original = Fila(7, "Siete", puntos: 5, gf: 4, gc: 1, semilla: 3, pj: 2);

        var tabla = ReglasPosiciones.Ordenar(new[] { original }, Array.Empty<Partido>(), TorneoNormal());

        var fila = Assert.Single(tabla);
        Assert.Equal(1, fila.Posicion);
        Assert.Equal(original with { Posicion = 1 }, fila);
        Assert.Equal(0, original.Posicion); // la fila original no se modifica
    }

    [Fact]
    public void Ordenar_SinFilas_DevuelveListaVacia()
    {
        var tabla = ReglasPosiciones.Ordenar(Array.Empty<FilaPosicion>(), Array.Empty<Partido>(), TorneoNormal());

        Assert.Empty(tabla);
    }

    // ------------------------------------------------------------------
    // Ordenar: criterio 4 (enfrentamiento directo)
    // ------------------------------------------------------------------

    /// <summary>Dos equipos empatados en todo. La semilla de B es mejor (1) que la de A (2).</summary>
    private static FilaPosicion[] DosEmpatados() => new[]
    {
        Fila(1, "A", puntos: 4, gf: 3, gc: 3, semilla: 2),
        Fila(2, "B", puntos: 4, gf: 3, gc: 3, semilla: 1)
    };

    [Fact]
    public void Ordenar_SinPartidosEntreLosEmpatados_DecideElSorteo()
    {
        var tabla = ReglasPosiciones.Ordenar(DosEmpatados(), Array.Empty<Partido>(), TorneoNormal());

        Assert.Equal(new[] { 2, 1 }, Ids(tabla)); // B tiene mejor semilla
    }

    [Fact]
    public void Ordenar_ElEnfrentamientoDirectoPesaMasQueElSorteo_GanaElLocal()
    {
        var partidos = new[] { Terminado(local: 1, visitante: 2, golesLocal: 2, golesVisitante: 1) };

        var tabla = ReglasPosiciones.Ordenar(DosEmpatados(), partidos, TorneoNormal());

        Assert.Equal(new[] { 1, 2 }, Ids(tabla)); // A ganó el directo aunque B tenga mejor semilla
    }

    [Fact]
    public void Ordenar_ElEnfrentamientoDirectoPesaMasQueElSorteo_GanaElVisitante()
    {
        // A (id 1) juega de visitante en la casa de B y gana 2-0. El directo cuenta igual sin importar la localía.
        var partidos = new[] { Terminado(local: 2, visitante: 1, golesLocal: 0, golesVisitante: 2) };

        var tabla = ReglasPosiciones.Ordenar(DosEmpatados(), partidos, TorneoNormal());

        Assert.Equal(new[] { 1, 2 }, Ids(tabla));
    }

    [Fact]
    public void Ordenar_SiElPartidoDirectoNoSeTermino_NoSeUsa_DecideElSorteo()
    {
        var pendiente = new Partido
        {
            IdLocal = 1,
            IdVisitante = 2,
            Estado = EstadoPartido.Programado
        };

        var tabla = ReglasPosiciones.Ordenar(DosEmpatados(), new[] { pendiente }, TorneoNormal());

        Assert.Equal(new[] { 2, 1 }, Ids(tabla));
    }

    [Fact]
    public void Ordenar_IdaYVueltaConSoloLaIdaJugada_NoSeUsaElDirecto()
    {
        var partidos = new[]
        {
            Terminado(local: 1, visitante: 2, golesLocal: 3, golesVisitante: 0), // ida: A ganó
            new Partido { IdLocal = 2, IdVisitante = 1, Estado = EstadoPartido.Programado } // vuelta: pendiente
        };

        var tabla = ReglasPosiciones.Ordenar(DosEmpatados(), partidos, TorneoNormal());

        Assert.Equal(new[] { 2, 1 }, Ids(tabla)); // decide el sorteo
    }

    [Fact]
    public void Ordenar_IdaYVueltaCompleta_SumaLosDosPartidos()
    {
        var partidos = new[]
        {
            Terminado(local: 1, visitante: 2, golesLocal: 2, golesVisitante: 0), // A gana la ida 2-0
            Terminado(local: 2, visitante: 1, golesLocal: 1, golesVisitante: 0)  // B gana la vuelta 1-0
        };

        // Minitabla: A 3 puntos (dg +1), B 3 puntos (dg -1) -> gana A, aunque B tenga mejor semilla.
        var tabla = ReglasPosiciones.Ordenar(DosEmpatados(), partidos, TorneoNormal());

        Assert.Equal(new[] { 1, 2 }, Ids(tabla));
    }

    [Fact]
    public void Ordenar_ElDirectoEmpatado_NoSepara_DecideElSorteo()
    {
        var partidos = new[] { Terminado(local: 1, visitante: 2, golesLocal: 1, golesVisitante: 1) };

        var tabla = ReglasPosiciones.Ordenar(DosEmpatados(), partidos, TorneoNormal());

        Assert.Equal(new[] { 2, 1 }, Ids(tabla));
    }

    [Fact]
    public void Ordenar_LosPenalesNoCuentanEnElDirecto()
    {
        var empate = Terminado(local: 1, visitante: 2, golesLocal: 1, golesVisitante: 1);
        empate.PenalesLocal = 5;
        empate.PenalesVisitante = 4;

        var tabla = ReglasPosiciones.Ordenar(DosEmpatados(), new[] { empate }, TorneoNormal());

        Assert.Equal(new[] { 2, 1 }, Ids(tabla)); // el 5-4 en penales no separa: decide el sorteo
    }

    [Fact]
    public void Ordenar_LosDescansosEnLaListaDePartidosSeIgnoran()
    {
        var descanso = new Partido { IdLocal = 1, IdVisitante = null, Estado = EstadoPartido.Finalizado };

        var tabla = ReglasPosiciones.Ordenar(DosEmpatados(), new[] { descanso }, TorneoNormal());

        Assert.Equal(new[] { 2, 1 }, Ids(tabla));
    }

    [Fact]
    public void Ordenar_LosPartidosDeEquiposAjenosAlEmpate_NoCuentan()
    {
        // El partido 1-3 lo ganó el 1, pero el 3 no está empatado con ellos: el directo entre 1 y 2 sigue sin existir.
        var partidos = new[] { Terminado(local: 1, visitante: 3, golesLocal: 5, golesVisitante: 0) };

        var tabla = ReglasPosiciones.Ordenar(DosEmpatados(), partidos, TorneoNormal());

        Assert.Equal(new[] { 2, 1 }, Ids(tabla));
    }

    [Fact]
    public void Ordenar_UsaLosPuntosDelTorneoEnElDirecto()
    {
        // Tres empatados: A empató con B y con C; B le ganó 1-0 a C.
        //   Con 3-1-0 puntos: A = 2, B = 4, C = 1 -> B, A, C.
        //   Con victoria 0 y empate 1 (valores raros pero permitidos): A = 2, B = 1, C = 1 -> A primero.
        var filas = new[]
        {
            Fila(1, "A", puntos: 5, gf: 4, gc: 4, semilla: 3),
            Fila(2, "B", puntos: 5, gf: 4, gc: 4, semilla: 1),
            Fila(3, "C", puntos: 5, gf: 4, gc: 4, semilla: 2)
        };

        var partidos = new[]
        {
            Terminado(local: 1, visitante: 2, golesLocal: 0, golesVisitante: 0),
            Terminado(local: 1, visitante: 3, golesLocal: 0, golesVisitante: 0),
            Terminado(local: 2, visitante: 3, golesLocal: 1, golesVisitante: 0)
        };

        var normal = ReglasPosiciones.Ordenar(filas, partidos, TorneoNormal());
        var raro = ReglasPosiciones.Ordenar(
            filas, partidos, new Torneo { PuntosVictoria = 0, PuntosEmpate = 1, PuntosDerrota = 0 });

        Assert.Equal(new[] { 2, 1, 3 }, Ids(normal));
        Assert.Equal(new[] { 1, 2, 3 }, Ids(raro));
    }

    [Fact]
    public void Ordenar_CuatroEmpatadosEnDosSubgrupos_CadaSubgrupoSeDesempataPorSorteo()
    {
        // A y B empataron entre sí y le ganaron a C y D; C y D también empataron entre sí.
        // Minitabla: A y B = 7 puntos, C y D = 1 punto. Dentro de cada pareja decide la semilla.
        var filas = new[]
        {
            Fila(1, "A", puntos: 5, gf: 5, gc: 5, semilla: 2),
            Fila(2, "B", puntos: 5, gf: 5, gc: 5, semilla: 1),
            Fila(3, "C", puntos: 5, gf: 5, gc: 5, semilla: 4),
            Fila(4, "D", puntos: 5, gf: 5, gc: 5, semilla: 3)
        };

        var partidos = new[]
        {
            Terminado(1, 2, 0, 0),
            Terminado(3, 4, 0, 0),
            Terminado(1, 3, 1, 0),
            Terminado(1, 4, 1, 0),
            Terminado(2, 3, 1, 0),
            Terminado(2, 4, 1, 0)
        };

        var tabla = ReglasPosiciones.Ordenar(filas, partidos, TorneoNormal());

        Assert.Equal(new[] { 2, 1, 4, 3 }, Ids(tabla));
    }

    [Fact]
    public void Ordenar_ElDirectoSeRepiteSoloConLosQueSiguenEmpatados()
    {
        // Cuatro equipos empatados en todo. Resultados entre ellos (local - visitante):
        //   A-B 1-0, A-C 0-1, A-D 0-5, B-C 1-0, B-D 0-1, C-D 0-1.
        // Minitabla de los cuatro:
        //   D = 9 puntos (dg +7)
        //   B = 3 puntos, dg -1, gf 1
        //   C = 3 puntos, dg -1, gf 1   <- B y C siguen empatados
        //   A = 3 puntos, dg -5, gf 1
        // Se repite el directo solo entre B y C: B le ganó 1-0, así que B va antes que C.
        // Por semilla (C=1, B=2, A=3, D=4) el orden habría sido C, B, A, D: la prueba demuestra que NO se usó el sorteo.
        var filas = new[]
        {
            Fila(1, "A", puntos: 5, gf: 4, gc: 4, semilla: 3),
            Fila(2, "B", puntos: 5, gf: 4, gc: 4, semilla: 2),
            Fila(3, "C", puntos: 5, gf: 4, gc: 4, semilla: 1),
            Fila(4, "D", puntos: 5, gf: 4, gc: 4, semilla: 4)
        };

        var partidos = new[]
        {
            Terminado(1, 2, 1, 0),
            Terminado(1, 3, 0, 1),
            Terminado(1, 4, 0, 5),
            Terminado(2, 3, 1, 0),
            Terminado(2, 4, 0, 1),
            Terminado(3, 4, 0, 1)
        };

        var tabla = ReglasPosiciones.Ordenar(filas, partidos, TorneoNormal());

        Assert.Equal(new[] { 4, 2, 3, 1 }, Ids(tabla));
    }

    [Fact]
    public void Ordenar_ConUnaParejaSinPartidoDentroDelEmpate_NoSeUsaElDirecto()
    {
        // Tres empatados pero falta el partido entre B y C: el directo está incompleto y decide el sorteo.
        var filas = new[]
        {
            Fila(1, "A", puntos: 5, gf: 4, gc: 4, semilla: 3),
            Fila(2, "B", puntos: 5, gf: 4, gc: 4, semilla: 2),
            Fila(3, "C", puntos: 5, gf: 4, gc: 4, semilla: 1)
        };

        var partidos = new[]
        {
            Terminado(1, 2, 9, 0),
            Terminado(1, 3, 9, 0)
        };

        var tabla = ReglasPosiciones.Ordenar(filas, partidos, TorneoNormal());

        Assert.Equal(new[] { 3, 2, 1 }, Ids(tabla));
    }

    // ------------------------------------------------------------------
    // Ordenar: criterio 5 (sorteo, nombre e id)
    // ------------------------------------------------------------------

    [Fact]
    public void Ordenar_SinSemilla_DecideElNombre_IgnorandoMayusculas()
    {
        var filas = new[]
        {
            Fila(1, "beta", puntos: 3, gf: 1, gc: 1),
            Fila(2, "Alfa", puntos: 3, gf: 1, gc: 1),
            Fila(3, "Gamma", puntos: 3, gf: 1, gc: 1)
        };

        var tabla = ReglasPosiciones.Ordenar(filas, Array.Empty<Partido>(), TorneoNormal());

        Assert.Equal(new[] { 2, 1, 3 }, Ids(tabla)); // Alfa, beta, Gamma
    }

    [Fact]
    public void Ordenar_ConSemillaVaAntesQueSinSemilla()
    {
        var filas = new[]
        {
            Fila(1, "Alfa", puntos: 3, gf: 1, gc: 1, semilla: null),
            Fila(2, "Zeta", puntos: 3, gf: 1, gc: 1, semilla: 9)
        };

        var tabla = ReglasPosiciones.Ordenar(filas, Array.Empty<Partido>(), TorneoNormal());

        Assert.Equal(new[] { 2, 1 }, Ids(tabla));
    }

    [Fact]
    public void Ordenar_ConTodoIgual_ElIdAseguraUnOrdenSiempreIgual()
    {
        var filas = new[]
        {
            Fila(30, "Mismo", puntos: 3, gf: 1, gc: 1, semilla: 1),
            Fila(10, "Mismo", puntos: 3, gf: 1, gc: 1, semilla: 1),
            Fila(20, "Mismo", puntos: 3, gf: 1, gc: 1, semilla: 1)
        };

        var tabla = ReglasPosiciones.Ordenar(filas, Array.Empty<Partido>(), TorneoNormal());
        var alReves = ReglasPosiciones.Ordenar(Enumerable.Reverse(filas), Array.Empty<Partido>(), TorneoNormal());

        Assert.Equal(new[] { 10, 20, 30 }, Ids(tabla));
        Assert.Equal(Ids(tabla), Ids(alReves));
    }

    // ------------------------------------------------------------------
    // MarcarClasificacion
    // ------------------------------------------------------------------

    private static List<FilaPosicion> TablaOrdenada(int equipos, int pj = 2) =>
        Enumerable.Range(1, equipos)
            .Select(i => Fila(i, $"E{i}", puntos: 10 - i, gf: 0, gc: 0, pj: pj) with { Posicion = i })
            .ToList();

    [Fact]
    public void MarcarClasificacion_FaseAbierta_MarcaEnZonaALosPrimerosCupos()
    {
        var filas = TablaOrdenada(4);

        var marcadas = ReglasPosiciones.MarcarClasificacion(filas, cupos: 2, faseCerrada: false, new HashSet<int>());

        Assert.Equal(
            new[] { SituacionClasificacion.EnZona, SituacionClasificacion.EnZona, SituacionClasificacion.Ninguna, SituacionClasificacion.Ninguna },
            marcadas.Select(f => f.Clasificacion).ToArray());
    }

    [Fact]
    public void MarcarClasificacion_FaseAbiertaSinPartidosJugados_NoMarcaANadie()
    {
        var filas = TablaOrdenada(4, pj: 0);

        var marcadas = ReglasPosiciones.MarcarClasificacion(filas, cupos: 2, faseCerrada: false, new HashSet<int>());

        Assert.All(marcadas, f => Assert.Equal(SituacionClasificacion.Ninguna, f.Clasificacion));
    }

    [Fact]
    public void MarcarClasificacion_FaseAbiertaConAlgunPartidoJugado_YaMarcaLaZona()
    {
        // Basta con que UN equipo del grupo haya jugado para que la zona sea provisional.
        var filas = TablaOrdenada(4, pj: 0);
        filas[3] = filas[3] with { Pj = 1 };

        var marcadas = ReglasPosiciones.MarcarClasificacion(filas, cupos: 1, faseCerrada: false, new HashSet<int>());

        Assert.Equal(SituacionClasificacion.EnZona, marcadas[0].Clasificacion);
        Assert.Equal(SituacionClasificacion.Ninguna, marcadas[1].Clasificacion);
    }

    [Fact]
    public void MarcarClasificacion_FaseAbiertaConCuposCero_NoMarcaANadie()
    {
        var filas = TablaOrdenada(3);

        var marcadas = ReglasPosiciones.MarcarClasificacion(filas, cupos: 0, faseCerrada: false, new HashSet<int>());

        Assert.All(marcadas, f => Assert.Equal(SituacionClasificacion.Ninguna, f.Clasificacion));
    }

    [Fact]
    public void MarcarClasificacion_FaseCerrada_UsaLoGuardadoYNoLaPosicion()
    {
        var filas = TablaOrdenada(4);

        // Quedó guardado que clasificaron el 3 y el 1 (aunque el 3 esté tercero en la tabla).
        var marcadas = ReglasPosiciones.MarcarClasificacion(
            filas, cupos: 2, faseCerrada: true, new HashSet<int> { 3, 1 });

        Assert.Equal(
            new[] { SituacionClasificacion.Clasificado, SituacionClasificacion.Ninguna, SituacionClasificacion.Clasificado, SituacionClasificacion.Ninguna },
            marcadas.Select(f => f.Clasificacion).ToArray());
    }

    [Fact]
    public void MarcarClasificacion_FaseCerradaSinPartidosEnLaTabla_IgualUsaLoGuardado()
    {
        var filas = TablaOrdenada(3, pj: 0);

        var marcadas = ReglasPosiciones.MarcarClasificacion(
            filas, cupos: 1, faseCerrada: true, new HashSet<int> { 2 });

        Assert.Equal(SituacionClasificacion.Ninguna, marcadas[0].Clasificacion);
        Assert.Equal(SituacionClasificacion.Clasificado, marcadas[1].Clasificacion);
        Assert.Equal(SituacionClasificacion.Ninguna, marcadas[2].Clasificacion);
    }

    [Fact]
    public void MarcarClasificacion_NoModificaLasFilasOriginales_NiCambiaSuOrden()
    {
        var filas = TablaOrdenada(3);

        var marcadas = ReglasPosiciones.MarcarClasificacion(filas, cupos: 2, faseCerrada: false, new HashSet<int>());

        Assert.All(filas, f => Assert.Equal(SituacionClasificacion.Ninguna, f.Clasificacion));
        Assert.Equal(Ids(filas), Ids(marcadas));
    }

    // ------------------------------------------------------------------
    // NumerarGoleadores
    // ------------------------------------------------------------------

    private static FilaGoleador FilaDeGoleador(int idJugador, string nombre, int goles) =>
        new(idJugador, nombre, IdEquipo: 1, NombreEquipo: "Equipo", LogoEscudo: null, Goles: goles);

    [Fact]
    public void NumerarGoleadores_OrdenaPorGolesDeMayorAMenor()
    {
        var filas = new[]
        {
            FilaDeGoleador(1, "Ana", 2),
            FilaDeGoleador(2, "Beto", 7),
            FilaDeGoleador(3, "Carla", 4)
        };

        var numeradas = ReglasPosiciones.NumerarGoleadores(filas);

        Assert.Equal(new[] { 2, 3, 1 }, numeradas.Select(f => f.IdJugador).ToArray());
        Assert.Equal(new[] { 1, 2, 3 }, numeradas.Select(f => f.Posicion).ToArray());
    }

    [Fact]
    public void NumerarGoleadores_LosEmpatadosComparteLaPosicionYSeSalta_1_1_3()
    {
        var filas = new[]
        {
            FilaDeGoleador(1, "Ana", 4),
            FilaDeGoleador(2, "Beto", 4),
            FilaDeGoleador(3, "Carla", 2)
        };

        var numeradas = ReglasPosiciones.NumerarGoleadores(filas);

        Assert.Equal(new[] { 1, 1, 3 }, numeradas.Select(f => f.Posicion).ToArray());
    }

    [Fact]
    public void NumerarGoleadores_ConGolesIgualesDesempataElNombre_IgnorandoMayusculas()
    {
        var filas = new[]
        {
            FilaDeGoleador(1, "zoe", 5),
            FilaDeGoleador(2, "Ana", 5),
            FilaDeGoleador(3, "mia", 5),
            FilaDeGoleador(4, "Bob", 3)
        };

        var numeradas = ReglasPosiciones.NumerarGoleadores(filas);

        Assert.Equal(new[] { "Ana", "mia", "zoe", "Bob" }, numeradas.Select(f => f.NombreJugador).ToArray());
        Assert.Equal(new[] { 1, 1, 1, 4 }, numeradas.Select(f => f.Posicion).ToArray());
    }

    [Fact]
    public void NumerarGoleadores_ConMismoNombreYGoles_ElIdAseguraUnOrdenSiempreIgual()
    {
        var filas = new[]
        {
            FilaDeGoleador(30, "Igual", 2),
            FilaDeGoleador(10, "Igual", 2),
            FilaDeGoleador(20, "Igual", 2)
        };

        var numeradas = ReglasPosiciones.NumerarGoleadores(filas);

        Assert.Equal(new[] { 10, 20, 30 }, numeradas.Select(f => f.IdJugador).ToArray());
        Assert.All(numeradas, f => Assert.Equal(1, f.Posicion));
    }

    [Fact]
    public void NumerarGoleadores_SinFilas_DevuelveListaVacia()
    {
        Assert.Empty(ReglasPosiciones.NumerarGoleadores(Array.Empty<FilaGoleador>()));
    }

    [Fact]
    public void NumerarGoleadores_UnSoloGoleador_EsElPrimero()
    {
        var numeradas = ReglasPosiciones.NumerarGoleadores(new[] { FilaDeGoleador(1, "Ana", 1) });

        Assert.Equal(1, Assert.Single(numeradas).Posicion);
    }
}
