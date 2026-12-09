using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace FairPlay.Services;

/// <summary>
/// NUEVO (Paso 8, P8-4). Envía el correo por SMTP con la librería MailKit (la recomendada por Microsoft;
/// la clase System.Net.Mail.SmtpClient está marcada como obsoleta para código nuevo).
///
/// Cómo funciona con Gmail:
///  1) Se abre una conexión con smtp.gmail.com:587 y se pasa a modo cifrado (STARTTLS).
///  2) Se inicia sesión con la cuenta y su CONTRASEÑA DE APLICACIÓN (Google la pide cuando la cuenta tiene la
///     verificación en dos pasos; la contraseña normal de la cuenta no sirve).
///  3) Se envía el mensaje y se cierra la conexión.
/// Gmail exige que el remitente (From) sea la propia cuenta, por eso From = Usuario.
/// </summary>
public class ServicioCorreoSmtp : IServicioCorreo
{
    // Si el servidor no responde, no dejamos a la persona esperando indefinidamente.
    private const int TiempoMaximoMs = 15_000;

    private readonly OpcionesCorreo _opciones;
    private readonly ILogger<ServicioCorreoSmtp> _logger;

    // IOptions<OpcionesCorreo> entrega la sección "Correo" de la configuración (la registra Program.cs).
    public ServicioCorreoSmtp(IOptions<OpcionesCorreo> opciones, ILogger<ServicioCorreoSmtp> logger)
    {
        _opciones = opciones.Value;
        _logger = logger;
    }

    public async Task<bool> EnviarAsync(string destinatario, string asunto, string cuerpoTexto, string? cuerpoHtml = null)
    {
        try
        {
            var mensaje = new MimeMessage();
            mensaje.From.Add(new MailboxAddress(_opciones.NombreRemitente, _opciones.Usuario));
            mensaje.To.Add(MailboxAddress.Parse(destinatario));
            mensaje.Subject = asunto;

            // BodyBuilder arma el cuerpo: solo texto, o texto + HTML (multipart/alternative) si hay versión con diseño.
            var cuerpo = new BodyBuilder { TextBody = cuerpoTexto };
            if (!string.IsNullOrWhiteSpace(cuerpoHtml))
            {
                cuerpo.HtmlBody = cuerpoHtml;
            }
            mensaje.Body = cuerpo.ToMessageBody();

            using var cancelacion = new CancellationTokenSource(TiempoMaximoMs);
            using var cliente = new SmtpClient { Timeout = TiempoMaximoMs };

            await cliente.ConnectAsync(_opciones.Servidor, _opciones.Puerto, SecureSocketOptions.StartTls, cancelacion.Token);

            // Google muestra la contraseña de aplicación con espacios ("abcd efgh ijkl mnop"); sin ellos también funciona.
            await cliente.AuthenticateAsync(_opciones.Usuario, _opciones.Password.Replace(" ", string.Empty), cancelacion.Token);

            await cliente.SendAsync(mensaje, cancelacion.Token);
            await cliente.DisconnectAsync(true, cancelacion.Token);

            return true;
        }
        catch (Exception ex)
        {
            // Cualquier fallo (credenciales mal, sin internet, dirección inválida, tiempo agotado) se registra y se
            // devuelve false: la persona verá "no pudimos enviar el correo" y podrá reintentar.
            // No se registra la dirección del destinatario (es un dato personal).
            _logger.LogError(ex, "No se pudo enviar un correo por SMTP ({Servidor}:{Puerto}).", _opciones.Servidor, _opciones.Puerto);
            return false;
        }
    }
}
