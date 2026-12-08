namespace FairPlay.Tests;

/// <summary>
/// Pruebas de EscudoVisual: iniciales y color estable del escudo por defecto.
/// Los índices esperados se calcularon aparte con FNV-1a de 32 bits sobre el nombre en mayúscula (UTF-8).
///
/// Nombres: Metodo_Condicion_Resultado (mismo estilo del resto de las pruebas).
/// </summary>
public class EscudoVisualTests
{
    [Theory]
    [InlineData("Tigres", "TI")]
    [InlineData("Furias Suizo", "FS")]
    [InlineData("Real de Madrid", "RM")]
    [InlineData("  club   deportivo  ", "CD")]
    [InlineData("Equipo 7", "E7")]
    [InlineData("A", "A")]
    [InlineData("de la", "DL")]
    [InlineData("", "?")]
    [InlineData("   ", "?")]
    [InlineData(null, "?")]
    public void Iniciales_SegunElNombre_DevuelveLasLetrasEsperadas(string? nombre, string esperado)
    {
        Assert.Equal(esperado, EscudoVisual.Iniciales(nombre));
    }

    [Theory]
    [InlineData("Tigres", 11)]
    [InlineData("Cóndores", 11)]
    [InlineData("Furias Suizo", 9)]
    [InlineData("a", 0)]
    [InlineData("", 1)]
    public void Tono_ConUnNombreConocido_DevuelveElIndiceEsperado(string nombre, int esperado)
    {
        Assert.Equal(esperado, EscudoVisual.Tono(nombre));
    }

    [Fact]
    public void Tono_ConMayusculasYEspacios_EsElMismoQueSinEllos()
    {
        Assert.Equal(EscudoVisual.Tono("Tigres"), EscudoVisual.Tono("  TIGRES "));
        Assert.Equal(EscudoVisual.Tono("Tigres"), EscudoVisual.Tono("tigres"));
    }

    [Fact]
    public void Tono_ConCualquierNombre_QuedaDentroDeLaPaleta()
    {
        foreach (var nombre in new[] { "Tigres", "Cóndores", "Ñandú FC", "日本", "🙂", "x", "Un nombre bastante largo para probar" })
        {
            var tono = EscudoVisual.Tono(nombre);
            Assert.InRange(tono, 0, EscudoVisual.CantidadTonos - 1);
        }
    }

    [Fact]
    public void ClaseTono_ConUnNombre_UsaElPrefijoDeLaPaleta()
    {
        Assert.Equal("fp-escudo--t11", EscudoVisual.ClaseTono("Tigres"));
    }
}
