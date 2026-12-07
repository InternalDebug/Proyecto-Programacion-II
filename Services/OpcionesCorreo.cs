namespace FairPlay.Services;

/// <summary>
/// NUEVO (Paso 8, P8-4). Configuración del envío de correo. Se lee de la sección "Correo" de la configuración.
///
/// IMPORTANTE: el usuario y la contraseña de aplicación de Gmail NO van en appsettings.json (ese archivo se sube a
/// Git). Se guardan con "User Secrets" (un archivo fuera del proyecto, en tu carpeta de usuario):
///     dotnet user-secrets set "Correo:Usuario" "tu_cuenta@gmail.com"
///     dotnet user-secrets set "Correo:Password" "tu contraseña de aplicación de 16 caracteres"
/// Si faltan, la aplicación arranca en MODO DESARROLLO: no envía nada y escribe el código en la consola
/// (ver ServicioCorreoConsola).
/// </summary>
public class OpcionesCorreo
{
    /// <summary>Nombre de la sección en la configuración (Correo:Usuario, Correo:Password...).</summary>
    public const string Seccion = "Correo";

    /// <summary>Servidor SMTP. Gmail: smtp.gmail.com.</summary>
    public string Servidor { get; set; } = "smtp.gmail.com";

    /// <summary>Puerto SMTP. 587 = conexión que se cifra con STARTTLS (el puerto recomendado para Gmail).</summary>
    public int Puerto { get; set; } = 587;

    /// <summary>Cuenta de Gmail que envía los correos (también es el remitente).</summary>
    public string Usuario { get; set; } = string.Empty;

    /// <summary>
    /// CONTRASEÑA DE APLICACIÓN de Google (no la contraseña normal de la cuenta). Google la muestra en grupos
    /// de 4 letras separados por espacios; aquí se aceptan con o sin espacios.
    /// </summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>Nombre que ve quien recibe el correo como remitente.</summary>
    public string NombreRemitente { get; set; } = "FairPlay";

    /// <summary>true si hay usuario y contraseña: solo entonces se envían correos de verdad.</summary>
    public bool EstaConfigurado =>
        !string.IsNullOrWhiteSpace(Usuario) && !string.IsNullOrWhiteSpace(Password);
}
