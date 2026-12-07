using FairPlay.Models;
using FairPlay.Models.Enums;
using FairPlay.Services;

namespace FairPlay.Tests;

/// <summary>
/// Pruebas de ReglasSuizo: cuántas rondas se proponen, qué rondas son válidas y cuándo se puede (o no)
/// generar y deshacer una ronda. ReglasSuizo es estática y pura, así que no hace falta base de datos.
///
/// Nombres: Metodo_Condicion_Resultado (decisión D5).
/// </summary>
public class ReglasSuizoTests
{
    // ------------------------------------------------------------------
    // Ayudas para armar datos
    // ------------------------------------------------------------------

    private static Torneo CrearTorneo(FormatoTorneo formato, EstadoTorneo estado) =>
        new() { Formato = formato, Estado = estado };

    /// <summary>Una fase suiza con las rondas 1..cantidad, cada una enlazada a su fase (como las deja EF con Include).</summary>
    private static Fase CrearFaseSuiza(int cantidadRondas)
    {
        var fase = new Fase { Tipo = TipoFase.Suizo, NumRondas = cantidadRondas };

        for (int numero = 1; numero <= cantidadRondas; numero++)
        {
            fase.Rondas.Add(new Ronda { Numero = numero, Nombre = $"Ronda {numero}", Fase = fase });
        }

        return fase;
    }

    private static Partido PartidoEnRonda(Fase fase, int numeroRonda) =>
        new()
        {
            IdLocal = 1,
            IdVisitante = 2,
            Ronda = fase.Rondas.Single(r => r.Numero == numeroRonda)
        };

    // ------------------------------------------------------------------
    // Constantes
    // ------------------------------------------------------------------

    [Fact]
    public void Constantes_TienenLosValoresAprobados()
    {
        Assert.Equal(4, ReglasSuizo.MinEquipos);
        Assert.Equal(1, ReglasSuizo.MinRondas);
        Assert.Equal(15, ReglasSuizo.MaxRondasTorneo);
    }

    // ------------------------------------------------------------------
    // RondasSugeridas
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(1, 1)]    // un solo equipo: nunca menos de 1 ronda
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    [InlineData(4, 2)]
    [InlineData(5, 3)]
    [InlineData(6, 3)]
    [InlineData(7, 3)]
    [InlineData(8, 3)]
    [InlineData(9, 4)]
    [InlineData(16, 4)]
    [InlineData(17, 5)]
    [InlineData(32, 5)]
    [InlineData(33, 6)]
    [InlineData(100, 7)]
    [InlineData(40000, 15)] // log2 = 16, pero el tope del torneo es 15
    public void RondasSugeridas_EsElLogaritmoBase2HaciaArribaAcotado(int equipos, int esperado)
    {
        Assert.Equal(esperado, ReglasSuizo.RondasSugeridas(equipos));
    }

    [Fact]
    public void RondasSugeridas_SiempreEstaEntreElMinimoYElMaximo()
    {
        for (int equipos = 1; equipos <= 300; equipos++)
        {
            int sugeridas = ReglasSuizo.RondasSugeridas(equipos);

            Assert.InRange(sugeridas, ReglasSuizo.MinRondas, ReglasSuizo.MaxRondas(equipos));
        }
    }

    // ------------------------------------------------------------------
    // MaxRondas
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(0, 1)]    // caso raro: nunca devuelve menos de 1
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(3, 3)]    // impar: caben N rondas (hay un descanso por ronda)
    [InlineData(4, 3)]    // par: caben N-1 rondas
    [InlineData(5, 5)]
    [InlineData(6, 5)]
    [InlineData(8, 7)]
    [InlineData(14, 13)]
    [InlineData(15, 15)]
    [InlineData(16, 15)]  // tope del torneo
    [InlineData(17, 15)]
    [InlineData(32, 15)]
    [InlineData(100, 15)]
    public void MaxRondas_ImparNRondas_ParNMenos1_ConTopeDe15(int equipos, int esperado)
    {
        Assert.Equal(esperado, ReglasSuizo.MaxRondas(equipos));
    }

    [Fact]
    public void MaxRondas_NuncaSuperaElTopeDelTorneo()
    {
        for (int equipos = 0; equipos <= 500; equipos++)
        {
            Assert.InRange(ReglasSuizo.MaxRondas(equipos), ReglasSuizo.MinRondas, ReglasSuizo.MaxRondasTorneo);
        }
    }

    // ------------------------------------------------------------------
    // ConfiguracionSugerida
    // ------------------------------------------------------------------

    [Fact]
    public void ConfiguracionSugerida_OchoEquipos_ProponeTresRondasEntreUnoYSiete()
    {
        var configuracion = ReglasSuizo.ConfiguracionSugerida(8);

        Assert.Equal(3, configuracion.NumeroRondas);
        Assert.Equal(1, configuracion.MinRondas);
        Assert.Equal(7, configuracion.MaxRondas);
    }

    [Fact]
    public void ConfiguracionSugerida_EsCoherenteConRondasSugeridasYMaxRondas()
    {
        for (int equipos = ReglasSuizo.MinEquipos; equipos <= 64; equipos++)
        {
            var configuracion = ReglasSuizo.ConfiguracionSugerida(equipos);

            Assert.Equal(ReglasSuizo.RondasSugeridas(equipos), configuracion.NumeroRondas);
            Assert.Equal(ReglasSuizo.MaxRondas(equipos), configuracion.MaxRondas);
            Assert.InRange(configuracion.NumeroRondas, configuracion.MinRondas, configuracion.MaxRondas);
        }
    }

    // ------------------------------------------------------------------
    // ValidarRondas
    // ------------------------------------------------------------------

    [Fact]
    public void ValidarRondas_SinNumero_PideQueSeIndique()
    {
        string? error = ReglasSuizo.ValidarRondas(8, null);

        Assert.NotNull(error);
        Assert.StartsWith("Indica cuántas rondas", error);
    }

    [Theory]
    [InlineData(4, 1)]
    [InlineData(4, 3)]    // el máximo con 4 equipos
    [InlineData(5, 5)]    // con impar el máximo es N
    [InlineData(32, 15)]  // el tope del torneo
    public void ValidarRondas_DentroDelRango_NoDaError(int equipos, int rondas)
    {
        Assert.Null(ReglasSuizo.ValidarRondas(equipos, rondas));
    }

    [Theory]
    [InlineData(4, 0)]
    [InlineData(4, -1)]
    [InlineData(4, 4)]    // con 4 equipos solo caben 3 rondas
    [InlineData(32, 16)]  // sobre el tope de 15
    public void ValidarRondas_FueraDelRango_DaErrorConElRango(int equipos, int rondas)
    {
        string? error = ReglasSuizo.ValidarRondas(equipos, rondas);

        Assert.NotNull(error);
        Assert.Contains($"entre {ReglasSuizo.MinRondas} y {ReglasSuizo.MaxRondas(equipos)} rondas", error);
    }

    // ------------------------------------------------------------------
    // NombreRonda
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(1, "Ronda 1")]
    [InlineData(12, "Ronda 12")]
    public void NombreRonda_UsaElNumero(int numero, string esperado)
    {
        Assert.Equal(esperado, ReglasSuizo.NombreRonda(numero));
    }

    // ------------------------------------------------------------------
    // MotivoNoGenerar
    // ------------------------------------------------------------------

    [Fact]
    public void MotivoNoGenerar_TodoEnOrden_DevuelveNull()
    {
        var torneo = CrearTorneo(FormatoTorneo.Suizo, EstadoTorneo.EnCurso);

        Assert.Null(ReglasSuizo.MotivoNoGenerar(torneo, rondasGeneradas: 1, numRondas: 3, pendientes: 0));
    }

    [Theory]
    [InlineData(FormatoTorneo.Liga)]
    [InlineData(FormatoTorneo.Copa)]
    [InlineData(FormatoTorneo.GruposCopa)]
    public void MotivoNoGenerar_FormatoDistintoDeSuizo_Rechaza(FormatoTorneo formato)
    {
        var torneo = CrearTorneo(formato, EstadoTorneo.EnCurso);

        string? motivo = ReglasSuizo.MotivoNoGenerar(torneo, 1, 3, 0);

        Assert.NotNull(motivo);
        Assert.Contains("formato Suizo", motivo);
    }

    [Theory]
    [InlineData(EstadoTorneo.Borrador)]
    [InlineData(EstadoTorneo.Inscripcion)]
    [InlineData(EstadoTorneo.Finalizado)]
    public void MotivoNoGenerar_TorneoQueNoEstaEnCurso_Rechaza(EstadoTorneo estado)
    {
        var torneo = CrearTorneo(FormatoTorneo.Suizo, estado);

        string? motivo = ReglasSuizo.MotivoNoGenerar(torneo, 1, 3, 0);

        Assert.NotNull(motivo);
        Assert.Contains("En curso", motivo);
    }

    [Theory]
    [InlineData(3, 3)]
    [InlineData(4, 3)]   // si por error hubiera más rondas que las previstas, tampoco se genera otra
    public void MotivoNoGenerar_YaEstanTodasLasRondas_Rechaza(int generadas, int total)
    {
        var torneo = CrearTorneo(FormatoTorneo.Suizo, EstadoTorneo.EnCurso);

        string? motivo = ReglasSuizo.MotivoNoGenerar(torneo, generadas, total, 0);

        Assert.NotNull(motivo);
        Assert.Contains($"Ya se generaron las {total} rondas", motivo);
    }

    [Fact]
    public void MotivoNoGenerar_HayPartidosPendientes_IndicaCuantos()
    {
        var torneo = CrearTorneo(FormatoTorneo.Suizo, EstadoTorneo.EnCurso);

        string? motivo = ReglasSuizo.MotivoNoGenerar(torneo, 1, 3, pendientes: 2);

        Assert.NotNull(motivo);
        Assert.Contains("Faltan 2 partido(s)", motivo);
    }

    [Fact]
    public void MotivoNoGenerar_VariosProblemas_SeInformaElPrimeroEnElOrdenDeLasReglas()
    {
        // Orden: formato -> estado -> rondas completas -> pendientes.
        var liga = CrearTorneo(FormatoTorneo.Liga, EstadoTorneo.Borrador);
        var borrador = CrearTorneo(FormatoTorneo.Suizo, EstadoTorneo.Borrador);
        var enCurso = CrearTorneo(FormatoTorneo.Suizo, EstadoTorneo.EnCurso);

        Assert.Contains("formato Suizo", ReglasSuizo.MotivoNoGenerar(liga, 3, 3, 5));
        Assert.Contains("En curso", ReglasSuizo.MotivoNoGenerar(borrador, 3, 3, 5));
        Assert.Contains("Ya se generaron", ReglasSuizo.MotivoNoGenerar(enCurso, 3, 3, 5));
    }

    // ------------------------------------------------------------------
    // MotivoNoDeshacer
    // ------------------------------------------------------------------

    [Fact]
    public void MotivoNoDeshacer_TodoEnOrden_DevuelveNull()
    {
        var torneo = CrearTorneo(FormatoTorneo.Suizo, EstadoTorneo.EnCurso);

        Assert.Null(ReglasSuizo.MotivoNoDeshacer(torneo, rondasGeneradas: 2, hayActividadEnUltima: false));
    }

    [Fact]
    public void MotivoNoDeshacer_FormatoDistintoDeSuizo_Rechaza()
    {
        var torneo = CrearTorneo(FormatoTorneo.Liga, EstadoTorneo.EnCurso);

        string? motivo = ReglasSuizo.MotivoNoDeshacer(torneo, 2, false);

        Assert.NotNull(motivo);
        Assert.Contains("formato Suizo", motivo);
    }

    [Theory]
    [InlineData(EstadoTorneo.Borrador)]
    [InlineData(EstadoTorneo.Inscripcion)]
    [InlineData(EstadoTorneo.Finalizado)]
    public void MotivoNoDeshacer_TorneoQueNoEstaEnCurso_Rechaza(EstadoTorneo estado)
    {
        var torneo = CrearTorneo(FormatoTorneo.Suizo, estado);

        string? motivo = ReglasSuizo.MotivoNoDeshacer(torneo, 2, false);

        Assert.NotNull(motivo);
        Assert.Contains("En curso", motivo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void MotivoNoDeshacer_ConMenosDeDosRondas_NoSePuedeDeshacerLaPrimera(int generadas)
    {
        var torneo = CrearTorneo(FormatoTorneo.Suizo, EstadoTorneo.EnCurso);

        string? motivo = ReglasSuizo.MotivoNoDeshacer(torneo, generadas, false);

        Assert.NotNull(motivo);
        Assert.Contains("La ronda 1 no se deshace", motivo);
    }

    [Fact]
    public void MotivoNoDeshacer_LaUltimaRondaTieneActividad_Rechaza()
    {
        var torneo = CrearTorneo(FormatoTorneo.Suizo, EstadoTorneo.EnCurso);

        string? motivo = ReglasSuizo.MotivoNoDeshacer(torneo, rondasGeneradas: 3, hayActividadEnUltima: true);

        Assert.NotNull(motivo);
        Assert.Contains("ya tiene partidos iniciados", motivo);
    }

    [Fact]
    public void MotivoNoDeshacer_VariosProblemas_SeInformaElPrimeroEnElOrdenDeLasReglas()
    {
        // Orden: formato -> estado -> menos de 2 rondas -> actividad.
        var liga = CrearTorneo(FormatoTorneo.Liga, EstadoTorneo.Borrador);
        var borrador = CrearTorneo(FormatoTorneo.Suizo, EstadoTorneo.Borrador);
        var enCurso = CrearTorneo(FormatoTorneo.Suizo, EstadoTorneo.EnCurso);

        Assert.Contains("formato Suizo", ReglasSuizo.MotivoNoDeshacer(liga, 1, true));
        Assert.Contains("En curso", ReglasSuizo.MotivoNoDeshacer(borrador, 1, true));
        Assert.Contains("La ronda 1 no se deshace", ReglasSuizo.MotivoNoDeshacer(enCurso, 1, true));
    }

    // ------------------------------------------------------------------
    // PartidoBloqueado
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(1, true)]   // rondas anteriores a la última: bloqueadas
    [InlineData(2, true)]
    [InlineData(3, false)]  // la última ronda sí se puede editar
    public void PartidoBloqueado_SoloLasRondasAnterioresALaUltima(int numeroRonda, bool esperado)
    {
        var fase = CrearFaseSuiza(3);
        var partido = PartidoEnRonda(fase, numeroRonda);

        Assert.Equal(esperado, ReglasSuizo.PartidoBloqueado(partido));
    }

    [Fact]
    public void PartidoBloqueado_FaseConUnaSolaRonda_NoBloquea()
    {
        var fase = CrearFaseSuiza(1);

        Assert.False(ReglasSuizo.PartidoBloqueado(PartidoEnRonda(fase, 1)));
    }

    [Fact]
    public void PartidoBloqueado_PartidoSinRonda_DevuelveFalse()
    {
        var partido = new Partido { IdLocal = 1, IdVisitante = 2, Ronda = null };

        Assert.False(ReglasSuizo.PartidoBloqueado(partido));
    }

    [Fact]
    public void PartidoBloqueado_RondaSinFaseCargada_DevuelveFalse()
    {
        var partido = new Partido
        {
            IdLocal = 1,
            IdVisitante = 2,
            Ronda = new Ronda { Numero = 1, Fase = null }
        };

        Assert.False(ReglasSuizo.PartidoBloqueado(partido));
    }

    [Fact]
    public void PartidoBloqueado_FaseSinLasRondasCargadas_DevuelveFalse()
    {
        var fase = new Fase { Tipo = TipoFase.Suizo, NumRondas = 3 }; // Rondas vacía
        var partido = new Partido
        {
            IdLocal = 1,
            IdVisitante = 2,
            Ronda = new Ronda { Numero = 1, Fase = fase }
        };

        Assert.False(ReglasSuizo.PartidoBloqueado(partido));
    }

    [Theory]
    [InlineData(TipoFase.Liga)]
    [InlineData(TipoFase.Eliminatoria)]
    public void PartidoBloqueado_FaseQueNoEsSuiza_NuncaBloquea(TipoFase tipo)
    {
        var fase = CrearFaseSuiza(3);
        fase.Tipo = tipo;
        fase.NumRondas = null;

        Assert.False(ReglasSuizo.PartidoBloqueado(PartidoEnRonda(fase, 1)));
    }
}
