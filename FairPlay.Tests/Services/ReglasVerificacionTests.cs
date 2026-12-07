using FairPlay.Services;

namespace FairPlay.Tests;

/// <summary>
/// Pruebas de ReglasVerificacion (P8-4): el código de 6 dígitos, su formato, su caducidad y las esperas entre envíos.
/// Todo es determinista (se le pasa la hora "ahora" a cada método) salvo GenerarCodigo, que es aleatorio por diseño.
/// </summary>
public class ReglasVerificacionTests
{
    private static readonly DateTime Ahora = new(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc);

    // ------------------------------------------------------------------
    // Constantes
    // ------------------------------------------------------------------

    [Fact]
    public void Constantes_TienenLosValoresAprobados()
    {
        Assert.Equal(6, ReglasVerificacion.LongitudCodigo);
        Assert.Equal(15, ReglasVerificacion.MinutosCaducidad);
        Assert.Equal(5, ReglasVerificacion.MaxIntentos);
        Assert.Equal(60, ReglasVerificacion.SegundosEsperaReenvio);
        Assert.Equal(5, ReglasVerificacion.MaxEnviosPorHora);
    }

    // ------------------------------------------------------------------
    // GenerarCodigo
    // ------------------------------------------------------------------

    [Fact]
    public void GenerarCodigo_Barrido_SiempreSeisDigitos()
    {
        for (int i = 0; i < 2000; i++)
        {
            string codigo = ReglasVerificacion.GenerarCodigo();

            Assert.Equal(6, codigo.Length);
            Assert.All(codigo, c => Assert.True(char.IsAsciiDigit(c), $"'{codigo}' tiene un carácter que no es dígito."));
        }
    }

    [Fact]
    public void GenerarCodigo_Barrido_ElCodigoGeneradoSiempreTieneFormatoValido()
    {
        for (int i = 0; i < 500; i++)
        {
            string codigo = ReglasVerificacion.GenerarCodigo();

            Assert.Null(ReglasVerificacion.ErrorFormatoCodigo(codigo));
        }
    }

    [Fact]
    public void GenerarCodigo_ConservaLosCerosAIzquierda()
    {
        // Uno de cada diez códigos empieza con 0: en 500 intentos es prácticamente seguro ver al menos uno.
        bool hayConCeroAlInicio = Enumerable.Range(0, 500).Any(_ => ReglasVerificacion.GenerarCodigo().StartsWith('0'));

        Assert.True(hayConCeroAlInicio, "En 500 códigos ninguno empezó con 0: ¿se están perdiendo los ceros a la izquierda?");
    }

    [Fact]
    public void GenerarCodigo_NoDevuelveSiempreElMismoCodigo()
    {
        var distintos = Enumerable.Range(0, 200).Select(_ => ReglasVerificacion.GenerarCodigo()).Distinct().Count();

        Assert.True(distintos > 100, $"Solo {distintos} códigos distintos en 200 intentos.");
    }

    // ------------------------------------------------------------------
    // NormalizarCodigo
    // ------------------------------------------------------------------

    [Theory]
    [InlineData("123456", "123456")]
    [InlineData("123 456", "123456")]
    [InlineData("123-456", "123456")]
    [InlineData(" 123 - 456 ", "123456")]
    [InlineData("12 34-56", "123456")]
    [InlineData("\t123456\n", "123456")]
    [InlineData("abc", "abc")]          // no valida: solo limpia
    [InlineData("   ", "")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void NormalizarCodigo_QuitaEspaciosYGuiones(string? entrada, string esperado)
    {
        Assert.Equal(esperado, ReglasVerificacion.NormalizarCodigo(entrada));
    }

    // ------------------------------------------------------------------
    // ErrorFormatoCodigo
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void ErrorFormatoCodigo_Vacio_PideElCodigo(string? codigo)
    {
        string? error = ReglasVerificacion.ErrorFormatoCodigo(codigo);

        Assert.NotNull(error);
        Assert.StartsWith("Escribe el código", error);
    }

    [Theory]
    [InlineData("123456")]
    [InlineData("000000")]
    [InlineData("004215")]
    public void ErrorFormatoCodigo_SeisDigitos_EsValido(string codigo)
    {
        Assert.Null(ReglasVerificacion.ErrorFormatoCodigo(codigo));
    }

    [Theory]
    [InlineData("12345")]       // 5 dígitos
    [InlineData("1234567")]     // 7 dígitos
    [InlineData("12345a")]      // una letra
    [InlineData("abcdef")]
    [InlineData("12 345")]      // con espacio (el texto debe llegar ya normalizado)
    [InlineData("123-456")]
    [InlineData("+12345")]
    [InlineData("١٢٣٤٥٦")]      // dígitos arábigos: solo cuentan los dígitos ASCII
    public void ErrorFormatoCodigo_NoSonSeisDigitosAscii_DaError(string codigo)
    {
        string? error = ReglasVerificacion.ErrorFormatoCodigo(codigo);

        Assert.NotNull(error);
        Assert.Contains("6 dígitos", error);
    }

    [Theory]
    [InlineData("123 456")]
    [InlineData("123-456")]
    [InlineData("  123456  ")]
    public void ErrorFormatoCodigo_DespuesDeNormalizar_AceptaLoQueLaGentePega(string pegado)
    {
        string normalizado = ReglasVerificacion.NormalizarCodigo(pegado);

        Assert.Null(ReglasVerificacion.ErrorFormatoCodigo(normalizado));
    }

    // ------------------------------------------------------------------
    // HaCaducado
    // ------------------------------------------------------------------

    [Fact]
    public void HaCaducado_AntesDeLaCaducidad_NoHaCaducado()
    {
        var caducidad = Ahora.AddMinutes(ReglasVerificacion.MinutosCaducidad);

        Assert.False(ReglasVerificacion.HaCaducado(caducidad, Ahora));
        Assert.False(ReglasVerificacion.HaCaducado(caducidad, caducidad.AddSeconds(-1)));
    }

    [Fact]
    public void HaCaducado_JustoEnElInstanteDeCaducidad_CuentaComoCaducado()
    {
        Assert.True(ReglasVerificacion.HaCaducado(Ahora, Ahora));
    }

    [Fact]
    public void HaCaducado_DespuesDeLaCaducidad_HaCaducado()
    {
        Assert.True(ReglasVerificacion.HaCaducado(Ahora, Ahora.AddSeconds(1)));
        Assert.True(ReglasVerificacion.HaCaducado(Ahora, Ahora.AddDays(3)));
    }

    // ------------------------------------------------------------------
    // SegundosParaReenviar
    // ------------------------------------------------------------------

    [Fact]
    public void SegundosParaReenviar_NuncaSePidioUnCodigo_PuedeReenviarYa()
    {
        Assert.Equal(0, ReglasVerificacion.SegundosParaReenviar(null, Ahora));
    }

    [Theory]
    [InlineData(0, 60)]     // recién enviado: faltan los 60
    [InlineData(1, 59)]
    [InlineData(30, 30)]
    [InlineData(59, 1)]
    [InlineData(60, 0)]     // justo a los 60 segundos ya se puede
    [InlineData(61, 0)]
    [InlineData(3600, 0)]
    public void SegundosParaReenviar_DescuentaLosSegundosTranscurridos(int transcurridos, int esperado)
    {
        var ultimo = Ahora.AddSeconds(-transcurridos);

        Assert.Equal(esperado, ReglasVerificacion.SegundosParaReenviar(ultimo, Ahora));
    }

    [Theory]
    [InlineData(0.2, 60)]   // faltan 59.8 s: se redondea hacia arriba
    [InlineData(59.5, 1)]   // falta 0.5 s: se muestra 1
    public void SegundosParaReenviar_RedondeaHaciaArriba(double transcurridos, int esperado)
    {
        var ultimo = Ahora.AddSeconds(-transcurridos);

        Assert.Equal(esperado, ReglasVerificacion.SegundosParaReenviar(ultimo, Ahora));
    }

    [Fact]
    public void SegundosParaReenviar_ElUltimoCodigoTieneFechaFutura_NuncaPideEsperarMasDe60()
    {
        // Si el reloj del servidor se atrasó, el "último código" parecería del futuro: la espera se acota a 60 s.
        var ultimo = Ahora.AddSeconds(10);

        Assert.Equal(60, ReglasVerificacion.SegundosParaReenviar(ultimo, Ahora));
    }

    [Fact]
    public void SegundosParaReenviar_Barrido_SiempreEntreCeroYSesenta()
    {
        for (int transcurridos = -300; transcurridos <= 300; transcurridos++)
        {
            int segundos = ReglasVerificacion.SegundosParaReenviar(Ahora.AddSeconds(-transcurridos), Ahora);

            Assert.InRange(segundos, 0, ReglasVerificacion.SegundosEsperaReenvio);
        }
    }

    // ------------------------------------------------------------------
    // SuperaEnviosPorHora
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(4, false)]
    [InlineData(5, true)]    // el quinto envío ya llega al máximo: el siguiente se rechaza
    [InlineData(6, true)]
    [InlineData(100, true)]
    public void SuperaEnviosPorHora_SeAlcanzaAlLlegarAlMaximo(int envios, bool esperado)
    {
        Assert.Equal(esperado, ReglasVerificacion.SuperaEnviosPorHora(envios));
    }
}
