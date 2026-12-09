namespace FairPlay.Services;

/// <summary>
/// NUEVO (Paso 8, P8-4). Envía correos. Hay dos implementaciones y Program.cs elige una al arrancar:
///  - ServicioCorreoSmtp:    envía por SMTP (Gmail) con MailKit. Se usa si hay credenciales en la configuración.
///  - ServicioCorreoConsola: no envía nada; escribe el correo en la consola. Se usa si NO hay credenciales
///                           (modo desarrollo), para que registrarse y recuperar la contraseña funcionen igual.
/// El resto de la aplicación solo conoce esta interfaz, así que no sabe (ni le importa) cuál se usa.
/// </summary>
public interface IServicioCorreo
{
    /// <summary>
    /// Envía un correo. Siempre lleva una versión de texto plano (cuerpoTexto) y, si se indica, una versión con
    /// diseño (cuerpoHtml). Con las dos, el correo viaja como "multipart/alternative": el programa de correo muestra
    /// el HTML y, si no puede (o la persona lo desactivó), el texto plano.
    /// Devuelve true si salió (o, en modo desarrollo, si se escribió en la consola) y false si falló.
    /// Nunca lanza excepciones por fallos de envío: los registra y devuelve false.
    /// </summary>
    Task<bool> EnviarAsync(string destinatario, string asunto, string cuerpoTexto, string? cuerpoHtml = null);
}
