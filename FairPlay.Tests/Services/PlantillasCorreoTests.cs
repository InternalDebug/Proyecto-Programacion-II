using FairPlay.Services;

namespace FairPlay.Tests;

/// <summary>
/// Pruebas de PlantillasCorreo: los correos llevan texto plano Y HTML, el código aparece en ambos y el HTML
/// no se rompe (ni deja pasar etiquetas) con nombres que traen símbolos.
/// </summary>
public class PlantillasCorreoTests
{
    [Fact]
    public void VerificarCorreo_LlevaCodigoNombreYCaducidadEnTextoYHtml()
    {
        var (asunto, texto, html) = PlantillasCorreo.VerificarCorreo("ana", "004215");

        Assert.Contains("verificación", asunto);

        Assert.Contains("004215", texto);
        Assert.Contains("ana", texto);

        Assert.Contains("004215", html);
        Assert.Contains("Hola, ana", html);
        Assert.Contains($"{ReglasVerificacion.MinutosCaducidad} minutos", html);
    }

    [Fact]
    public void RecuperarPassword_LlevaCodigoEnTextoYHtml()
    {
        var (asunto, texto, html) = PlantillasCorreo.RecuperarPassword("ana", "123456");

        Assert.Contains("contraseña", asunto);
        Assert.Contains("123456", texto);
        Assert.Contains("123456", html);
        Assert.Contains("Restablecer contraseña", html);
    }

    [Fact]
    public void Html_CodificaElNombreDeUsuario()
    {
        // Un nombre con etiquetas no debe llegar tal cual al HTML (evita romper el diseño o inyectar contenido).
        var (_, _, html) = PlantillasCorreo.VerificarCorreo("<b>x</b>&", "111111");

        Assert.DoesNotContain("<b>x</b>", html);
        Assert.Contains("&lt;b&gt;x&lt;/b&gt;&amp;", html);
    }

    [Fact]
    public void Html_NoDejaMarcadoresSinReemplazar()
    {
        var (_, _, verificar) = PlantillasCorreo.VerificarCorreo("ana", "222222");
        var (_, _, recuperar) = PlantillasCorreo.RecuperarPassword("ana", "333333");

        Assert.DoesNotContain("[[", verificar);
        Assert.DoesNotContain("[[", recuperar);
    }

    [Fact]
    public void Html_IncluyeModoOscuroYVistaPrevia()
    {
        var (_, _, html) = PlantillasCorreo.VerificarCorreo("ana", "444444");

        Assert.Contains("prefers-color-scheme: dark", html);
        Assert.Contains("Tu código es 444444", html);
    }
}
