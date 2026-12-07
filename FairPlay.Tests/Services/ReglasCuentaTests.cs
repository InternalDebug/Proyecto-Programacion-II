using System.Text.RegularExpressions;
using FairPlay.Services;

namespace FairPlay.Tests;

/// <summary>
/// Pruebas de ReglasCuenta (P8-3 y P8-4): validación del nombre de usuario, del correo y de la contraseña.
/// Cada método devuelve null si el texto es válido, o el mensaje de error.
/// </summary>
public class ReglasCuentaTests
{
    // ------------------------------------------------------------------
    // Constantes y mensajes
    // ------------------------------------------------------------------

    [Fact]
    public void Constantes_TienenLosValoresDelSql()
    {
        Assert.Equal(3, ReglasCuenta.NombreMin);
        Assert.Equal(30, ReglasCuenta.NombreMax);
        Assert.Equal(8, ReglasCuenta.PasswordMin);
        Assert.Equal(100, ReglasCuenta.PasswordMax);
        Assert.Equal(254, ReglasCuenta.EmailMax);
    }

    [Fact]
    public void Mensajes_NoEstanVaciosYDicenLoEsencial()
    {
        Assert.False(string.IsNullOrWhiteSpace(ReglasCuenta.MensajePasswordIncorrecta));
        Assert.Contains("contraseña", ReglasCuenta.MensajePasswordIncorrecta);

        Assert.False(string.IsNullOrWhiteSpace(ReglasCuenta.MensajeCorreoSinVerificar));
        Assert.Contains("Verifica", ReglasCuenta.MensajeCorreoSinVerificar);
    }

    // ------------------------------------------------------------------
    // ErrorNombreUsuario
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ErrorNombreUsuario_Vacio_EsObligatorio(string? nombre)
    {
        string? error = ReglasCuenta.ErrorNombreUsuario(nombre);

        Assert.NotNull(error);
        Assert.Contains("obligatorio", error);
    }

    [Theory]
    [InlineData("a")]
    [InlineData("ab")]
    public void ErrorNombreUsuario_MuyCorto_DaErrorDeLargo(string nombre)
    {
        string? error = ReglasCuenta.ErrorNombreUsuario(nombre);

        Assert.NotNull(error);
        Assert.Contains("entre 3 y 30", error);
    }

    [Fact]
    public void ErrorNombreUsuario_MuyLargo_DaErrorDeLargo()
    {
        string? error = ReglasCuenta.ErrorNombreUsuario(new string('a', 31));

        Assert.NotNull(error);
        Assert.Contains("entre 3 y 30", error);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(30)]
    public void ErrorNombreUsuario_LosLimitesExactosSonValidos(int largo)
    {
        Assert.Null(ReglasCuenta.ErrorNombreUsuario(new string('a', largo)));
    }

    [Theory]
    [InlineData("juan")]
    [InlineData("JUAN")]
    [InlineData("juan.perez")]
    [InlineData("juan_perez")]
    [InlineData("juan-perez")]
    [InlineData("juan.perez_1-x")]
    [InlineData("123")]
    public void ErrorNombreUsuario_LetrasNumerosYGuionesPermitidos_EsValido(string nombre)
    {
        Assert.Null(ReglasCuenta.ErrorNombreUsuario(nombre));
    }

    [Theory]
    [InlineData("juan perez")]   // espacio en medio
    [InlineData("juan@perez")]
    [InlineData("juan!")]
    [InlineData("ñandú")]        // solo letras ASCII
    [InlineData("juan/perez")]
    [InlineData(" juan")]        // el que llama debe recortar antes; con espacio al inicio no es válido
    [InlineData("juan ")]
    public void ErrorNombreUsuario_ConCaracteresNoPermitidos_DaError(string nombre)
    {
        string? error = ReglasCuenta.ErrorNombreUsuario(nombre);

        Assert.NotNull(error);
        Assert.Contains("solo puede tener", error);
    }

    // ------------------------------------------------------------------
    // POSIBLE BUG (prueba que se espera ROJA, ver LEEME-P8-5.md)
    // ------------------------------------------------------------------

    /// <summary>
    /// En .NET, el "$" de una expresión regular también acepta un salto de línea FINAL ("abc\n" encaja con
    /// "^[A-Za-z0-9_.-]+$"). Si es así, un POST armado a mano con un nombre de usuario terminado en salto de línea
    /// pasaría la validación. Un formulario normal no lo envía, pero el servicio "siempre vuelve a comprobar".
    /// La corrección sería usar "\z" en lugar de "$" en PatronNombre (y revisar PatronPassword).
    /// </summary>
    [Fact]
    public void ErrorNombreUsuario_ConSaltoDeLineaAlFinal_DeberiaSerInvalido()
    {
        string? error = ReglasCuenta.ErrorNombreUsuario("abc\n");

        Assert.NotNull(error);
    }

    // ------------------------------------------------------------------
    // ErrorEmail
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ErrorEmail_Vacio_EsObligatorio(string? email)
    {
        string? error = ReglasCuenta.ErrorEmail(email);

        Assert.NotNull(error);
        Assert.Contains("obligatorio", error);
    }

    [Theory]
    [InlineData("usuario@dominio.com")]
    [InlineData("a@b.co")]
    [InlineData("nombre.apellido@sub.dominio.org")]
    [InlineData("nombre+etiqueta@dominio.com")]
    public void ErrorEmail_ConFormatoUsuarioArrobaDominioPunto_EsValido(string email)
    {
        Assert.Null(ReglasCuenta.ErrorEmail(email));
    }

    [Theory]
    [InlineData("usuario.dominio.com")]  // sin arroba
    [InlineData("usuario@dominio")]      // sin punto en el dominio
    [InlineData("@dominio.com")]         // sin usuario
    [InlineData("usuario@")]             // sin dominio
    [InlineData("usuario@.com")]         // dominio vacío antes del punto
    [InlineData("usuario@dominio.")]     // nada después del punto
    [InlineData("a@@b.com")]             // dos arrobas
    public void ErrorEmail_ConFormatoInvalido_DaError(string email)
    {
        string? error = ReglasCuenta.ErrorEmail(email);

        Assert.NotNull(error);
        Assert.Contains("formato válido", error);
    }

    [Fact]
    public void ErrorEmail_MasDe254Caracteres_DaErrorDeLargo()
    {
        string email = new string('a', 250) + "@b.co"; // 255 caracteres

        string? error = ReglasCuenta.ErrorEmail(email);

        Assert.NotNull(error);
        Assert.Contains("254", error);
    }

    // ------------------------------------------------------------------
    // ErrorPassword
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void ErrorPassword_Vacia_EsObligatoria(string? password)
    {
        string? error = ReglasCuenta.ErrorPassword(password);

        Assert.NotNull(error);
        Assert.Contains("obligatoria", error);
    }

    [Theory]
    [InlineData("abc1")]
    [InlineData("abcdef1")]  // 7 caracteres
    public void ErrorPassword_MuyCorta_DaErrorDeLargo(string password)
    {
        string? error = ReglasCuenta.ErrorPassword(password);

        Assert.NotNull(error);
        Assert.Contains("entre 8 y 100", error);
    }

    [Fact]
    public void ErrorPassword_MuyLarga_DaErrorDeLargo()
    {
        string? error = ReglasCuenta.ErrorPassword("a1" + new string('x', 99)); // 101 caracteres

        Assert.NotNull(error);
        Assert.Contains("entre 8 y 100", error);
    }

    [Fact]
    public void ErrorPassword_LosLimitesExactosSonValidos()
    {
        Assert.Null(ReglasCuenta.ErrorPassword("abcdefg1"));                       // 8
        Assert.Null(ReglasCuenta.ErrorPassword("a1" + new string('x', 98)));       // 100
    }

    [Theory]
    [InlineData("abcdefgh")]   // sin número
    [InlineData("12345678")]   // sin letra
    [InlineData("        ")]   // solo espacios
    [InlineData("!!!!!!!!")]   // solo símbolos
    public void ErrorPassword_SinLetraONumero_DaError(string password)
    {
        string? error = ReglasCuenta.ErrorPassword(password);

        Assert.NotNull(error);
        Assert.Contains("al menos una letra y un número", error);
    }

    [Theory]
    [InlineData("abcdefg1")]
    [InlineData("1abcdefg")]
    [InlineData("Clave segura 2026")]   // con espacios
    [InlineData("p@ssw0rd!")]
    [InlineData("ABCDEFG1")]
    public void ErrorPassword_ConLetraYNumero_EsValida(string password)
    {
        Assert.Null(ReglasCuenta.ErrorPassword(password));
    }

    // ------------------------------------------------------------------
    // Los patrones públicos (los usan los ViewModels) dicen lo mismo que los métodos
    // ------------------------------------------------------------------

    [Theory]
    [InlineData("juan.perez", true)]
    [InlineData("juan perez", false)]
    [InlineData("ñandú", false)]
    public void PatronNombre_ConcuerdaConLoQueAceptaErrorNombreUsuario(string nombre, bool esperado)
    {
        Assert.Equal(esperado, Regex.IsMatch(nombre, ReglasCuenta.PatronNombre));
        Assert.Equal(esperado, ReglasCuenta.ErrorNombreUsuario(nombre) is null);
    }

    [Theory]
    [InlineData("abcdefg1", true)]
    [InlineData("abcdefgh", false)]
    [InlineData("12345678", false)]
    public void PatronPassword_ConcuerdaConLoQueAceptaErrorPassword(string password, bool esperado)
    {
        Assert.Equal(esperado, Regex.IsMatch(password, ReglasCuenta.PatronPassword));
        Assert.Equal(esperado, ReglasCuenta.ErrorPassword(password) is null);
    }
}
