using FairPlay.Models;
using FairPlay.Models.Enums;
using FairPlay.Services;

namespace FairPlay.Tests;

/// <summary>
/// Pruebas de ReglasAutollenado (P8-2): los equipos y jugadores de ejemplo que crea el "Llenado automático".
/// El generador de números aleatorios se recibe de fuera, así que aquí se usa con semilla fija.
/// </summary>
public class ReglasAutollenadoTests
{
    private const int SemillaBase = 12345;

    // ------------------------------------------------------------------
    // Constantes
    // ------------------------------------------------------------------

    [Fact]
    public void Constantes_TienenLosValoresAprobados()
    {
        Assert.Equal(7, ReglasAutollenado.JugadoresPorEquipo);
        Assert.Equal(2, ReglasAutollenado.MinEquipos);
        Assert.Equal(32, ReglasAutollenado.MaxEquipos);
        Assert.Equal(8, ReglasAutollenado.EquiposPorDefecto);
        Assert.Equal(new DateOnly(2008, 2, 1), ReglasAutollenado.FechaNacimientoPorDefecto);
    }

    [Fact]
    public void JugadoresPorEquipo_EsElMinimoQueExigeElCalendario()
    {
        Assert.Equal(ReglasCalendario.MinJugadoresPorEquipo, ReglasAutollenado.JugadoresPorEquipo);
    }

    [Fact]
    public void EquiposPorDefecto_EstaDentroDelRangoPermitido()
    {
        Assert.InRange(ReglasAutollenado.EquiposPorDefecto, ReglasAutollenado.MinEquipos, ReglasAutollenado.MaxEquipos);
    }

    // ------------------------------------------------------------------
    // ErrorCantidad
    // ------------------------------------------------------------------

    [Fact]
    public void ErrorCantidad_SinCantidad_PideQueSeIndique()
    {
        string? error = ReglasAutollenado.ErrorCantidad(null, null);

        Assert.NotNull(error);
        Assert.StartsWith("Indica cuántos equipos", error);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(8)]
    [InlineData(32)]
    public void ErrorCantidad_DentroDelRangoYSinLimiteDelTorneo_NoDaError(int cantidad)
    {
        Assert.Null(ReglasAutollenado.ErrorCantidad(cantidad, null));
    }

    [Theory]
    [InlineData(-5)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(33)]
    [InlineData(1000)]
    public void ErrorCantidad_FueraDeDosATreintaYDos_DaError(int cantidad)
    {
        string? error = ReglasAutollenado.ErrorCantidad(cantidad, null);

        Assert.NotNull(error);
        Assert.Contains("entre 2 y 32", error);
    }

    [Fact]
    public void ErrorCantidad_MasQueElMaximoDelTorneo_DaErrorConElMaximo()
    {
        string? error = ReglasAutollenado.ErrorCantidad(10, maximoEquipos: 8);

        Assert.NotNull(error);
        Assert.Contains("el máximo de equipos del torneo es 8", error);
    }

    [Theory]
    [InlineData(8, 8)]   // justo el máximo: permitido
    [InlineData(4, 8)]
    [InlineData(2, 2)]
    public void ErrorCantidad_NoSuperaElMaximoDelTorneo_NoDaError(int cantidad, int maximo)
    {
        Assert.Null(ReglasAutollenado.ErrorCantidad(cantidad, maximo));
    }

    [Fact]
    public void ErrorCantidad_ElRangoSeRevisaAntesQueElMaximoDelTorneo()
    {
        // 33 está fuera del rango aunque el torneo permita 100: se informa el rango, no el máximo.
        string? error = ReglasAutollenado.ErrorCantidad(33, maximoEquipos: 100);

        Assert.NotNull(error);
        Assert.Contains("entre 2 y 32", error);
    }

    // ------------------------------------------------------------------
    // CrearJugadores
    // ------------------------------------------------------------------

    [Fact]
    public void CrearJugadores_CreaSieteJugadoresNumeradosDelUnoAlSiete()
    {
        var jugadores = ReglasAutollenado.CrearJugadores(new Random(SemillaBase));

        Assert.Equal(7, jugadores.Count);
        Assert.All(jugadores, j => Assert.Equal("Jugador", j.Nombre));
        Assert.Equal(new[] { "1", "2", "3", "4", "5", "6", "7" }, jugadores.Select(j => j.Apellido).ToArray());
        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6, 7 }, jugadores.Select(j => j.Dorsal).ToArray());
    }

    [Fact]
    public void CrearJugadores_TodosNacieronElPrimeroDeFebreroDe2008()
    {
        var jugadores = ReglasAutollenado.CrearJugadores(new Random(SemillaBase));

        Assert.All(jugadores, j => Assert.Equal(new DateOnly(2008, 2, 1), j.FechaNacimiento));
    }

    [Fact]
    public void CrearJugadores_LasPosicionesSonUnArqueroDosDefensasDosMediosYDosDelanteros()
    {
        var jugadores = ReglasAutollenado.CrearJugadores(new Random(SemillaBase));

        Assert.Equal(
            new[]
            {
                PosicionJugador.Arquero,
                PosicionJugador.Defensa, PosicionJugador.Defensa,
                PosicionJugador.MedioCampo, PosicionJugador.MedioCampo,
                PosicionJugador.Delantero, PosicionJugador.Delantero
            },
            jugadores.Select(j => j.Posicion).ToArray());
    }

    [Fact]
    public void CrearJugadores_Barrido_SiempreHayExactamenteUnCapitan()
    {
        for (int k = 0; k < 200; k++)
        {
            var jugadores = ReglasAutollenado.CrearJugadores(new Random(SemillaBase + k));

            Assert.Equal(1, jugadores.Count(j => j.EsCapitan));
        }
    }

    [Fact]
    public void CrearJugadores_ElCapitanSaleDelAzar_ConLaMismaSemillaEsElMismo()
    {
        int primero = ReglasAutollenado.CrearJugadores(new Random(SemillaBase)).Single(j => j.EsCapitan).Dorsal;
        int segundo = ReglasAutollenado.CrearJugadores(new Random(SemillaBase)).Single(j => j.EsCapitan).Dorsal;

        Assert.Equal(primero, segundo);
    }

    [Fact]
    public void CrearJugadores_Barrido_ConDistintasSemillasElCapitanNoEsSiempreElMismo()
    {
        var dorsalesDeCapitan = Enumerable.Range(0, 200)
            .Select(k => ReglasAutollenado.CrearJugadores(new Random(SemillaBase + k)).Single(j => j.EsCapitan).Dorsal)
            .ToHashSet();

        Assert.True(dorsalesDeCapitan.Count > 1, "El capitán salió siempre el mismo con 200 semillas distintas.");
        Assert.All(dorsalesDeCapitan, dorsal => Assert.InRange(dorsal, 1, 7));
    }

    [Fact]
    public void CrearJugadores_CadaLlamadaCreaJugadoresNuevos()
    {
        var azar = new Random(SemillaBase);

        var primeros = ReglasAutollenado.CrearJugadores(azar);
        var segundos = ReglasAutollenado.CrearJugadores(azar);

        Assert.Empty(primeros.Intersect(segundos, ReferenceEqualityComparer.Instance as IEqualityComparer<Jugador>));
    }

    // ------------------------------------------------------------------
    // CrearEquipos
    // ------------------------------------------------------------------

    [Fact]
    public void CrearEquipos_NombraLosEquiposDelUnoAlN()
    {
        var equipos = ReglasAutollenado.CrearEquipos(idTorneo: 42, idResponsable: 7, cantidad: 5, new Random(SemillaBase));

        Assert.Equal(
            new[] { "Equipo 1", "Equipo 2", "Equipo 3", "Equipo 4", "Equipo 5" },
            equipos.Select(e => e.Nombre).ToArray());
    }

    [Fact]
    public void CrearEquipos_AsignaTorneoYResponsable_SinCiudadNiEscudo_Aprobados()
    {
        var equipos = ReglasAutollenado.CrearEquipos(idTorneo: 42, idResponsable: 7, cantidad: 4, new Random(SemillaBase));

        Assert.All(equipos, equipo =>
        {
            Assert.Equal(42, equipo.IdTorneo);
            Assert.Equal(7, equipo.IdResponsable);
            Assert.Null(equipo.Ciudad);
            Assert.Null(equipo.LogoEscudo);
            Assert.Equal(EstadoInscripcion.Aprobado, equipo.EstadoInscripcion);
        });
    }

    [Fact]
    public void CrearEquipos_CadaEquipoTieneSusSieteJugadoresConUnCapitanYUnArquero()
    {
        var equipos = ReglasAutollenado.CrearEquipos(1, 1, 6, new Random(SemillaBase));

        Assert.All(equipos, equipo =>
        {
            Assert.Equal(7, equipo.Jugadores.Count);
            Assert.Equal(1, equipo.Jugadores.Count(j => j.EsCapitan));
            Assert.Equal(1, equipo.Jugadores.Count(j => j.Posicion == PosicionJugador.Arquero));
            Assert.Equal(7, equipo.Jugadores.Select(j => j.Dorsal).Distinct().Count()); // dorsales sin repetir
        });
    }

    [Fact]
    public void CrearEquipos_LosEquiposAutomaticosYaCumplenLasReglasParaIniciarElTorneo()
    {
        var equipos = ReglasAutollenado.CrearEquipos(1, 1, ReglasAutollenado.MaxEquipos, new Random(SemillaBase));

        Assert.All(equipos, equipo => Assert.Empty(ReglasCalendario.ProblemasDeEquipo(equipo)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(32)]
    public void CrearEquipos_CreaExactamenteLaCantidadPedida(int cantidad)
    {
        var equipos = ReglasAutollenado.CrearEquipos(1, 1, cantidad, new Random(SemillaBase));

        Assert.Equal(cantidad, equipos.Count);
        Assert.Equal(cantidad, equipos.Select(e => e.Nombre).Distinct().Count());
    }

    [Fact]
    public void CrearEquipos_NingunJugadorSeComparteEntreEquipos()
    {
        var equipos = ReglasAutollenado.CrearEquipos(1, 1, 32, new Random(SemillaBase));

        var todos = equipos.SelectMany(e => e.Jugadores).ToList();

        Assert.Equal(32 * 7, todos.Count);
        Assert.Equal(todos.Count, todos.Distinct(ReferenceEqualityComparer.Instance as IEqualityComparer<Jugador>).Count());
    }
}
