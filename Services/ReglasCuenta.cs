using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace FairPlay.Services;

/// <summary>
/// NUEVO (Paso 8, P8-3). Reglas de las cuentas de usuario que se comparten entre los ViewModels
/// (validación del formulario) y ServicioCuentas (que vuelve a comprobarlas, porque un POST puede
/// enviarse a mano sin pasar por el formulario).
///
/// Es una clase estática y pura: no usa la base de datos ni ningún servicio, solo recibe un texto
/// y devuelve un mensaje de error (o null si el texto es válido). Así se puede probar fácilmente.
///
/// Son las MISMAS reglas que ya usan Models/Usuario.cs y RegistroViewModel (que a su vez copian
/// los CHECK de fairplay.sql).
/// </summary>
public static class ReglasCuenta
{
    // Constantes: los atributos de los ViewModels ([StringLength], [RegularExpression]) solo
    // aceptan valores constantes, por eso viven aquí como "const".
    public const int NombreMin = 3;
    public const int NombreMax = 30;
    public const string PatronNombre = @"^[A-Za-z0-9_.-]+$";

    public const int PasswordMin = 8;
    public const int PasswordMax = 100;
    public const string PatronPassword = @"^(?=.*[A-Za-z])(?=.*\d).+$";

    /// <summary>Mensaje que se muestra cuando la contraseña actual escrita no coincide.</summary>
    public const string MensajePasswordIncorrecta = "La contraseña actual no es correcta.";

    /// <summary>
    /// NUEVO (P8-4). Mensaje cuando alguien con el correo sin verificar intenta crear un torneo o inscribir un equipo.
    /// Lo usan ServicioTorneos, ServicioEquipos y TorneosController.
    /// </summary>
    public const string MensajeCorreoSinVerificar =
        "Verifica tu correo electrónico para crear torneos e inscribir equipos. Pide o escribe tu código en «Verificar correo».";

    /// <summary>Largo máximo de un correo (el CHECK del SQL y el estándar de correo).</summary>
    public const int EmailMax = 254;

    private static readonly Regex RegexNombre = new(PatronNombre, RegexOptions.Compiled);
    private static readonly Regex RegexPassword = new(PatronPassword, RegexOptions.Compiled);
    private static readonly Regex RegexEmail = new(@"^.+@.+\..+$", RegexOptions.Compiled);

    /// <summary>
    /// Devuelve null si el nombre de usuario es válido (ya sin espacios al inicio y al final),
    /// o el mensaje de error en caso contrario.
    /// </summary>
    public static string? ErrorNombreUsuario(string? nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            return "El nombre de usuario es obligatorio.";
        }

        if (nombre.Length < NombreMin || nombre.Length > NombreMax)
        {
            return $"El nombre de usuario debe tener entre {NombreMin} y {NombreMax} caracteres.";
        }

        if (!RegexNombre.IsMatch(nombre))
        {
            return "El nombre de usuario solo puede tener letras, números, '_', '.' y '-'.";
        }

        return null;
    }

    /// <summary>
    /// NUEVO (P8-4). Devuelve null si el correo tiene un formato válido (usuario@dominio.ext), o el mensaje de error.
    /// Mismas reglas que Models/Usuario.cs y RegistroViewModel (que copian el CHECK del SQL).
    /// </summary>
    public static string? ErrorEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return "El correo es obligatorio.";
        }

        if (email.Length > EmailMax)
        {
            return $"El correo no puede superar {EmailMax} caracteres.";
        }

        if (!RegexEmail.IsMatch(email) || !new EmailAddressAttribute().IsValid(email))
        {
            return "El correo no tiene un formato válido.";
        }

        return null;
    }

    /// <summary>Devuelve null si la contraseña nueva cumple las reglas, o el mensaje de error.</summary>
    public static string? ErrorPassword(string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return "La contraseña es obligatoria.";
        }

        if (password.Length < PasswordMin || password.Length > PasswordMax)
        {
            return $"La contraseña debe tener entre {PasswordMin} y {PasswordMax} caracteres.";
        }

        if (!RegexPassword.IsMatch(password))
        {
            return "La contraseña debe tener al menos una letra y un número.";
        }

        return null;
    }
}
