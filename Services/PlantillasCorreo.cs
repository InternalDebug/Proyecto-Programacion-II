using System.Net;

namespace FairPlay.Services;

/// <summary>
/// Textos de los correos que envía FairPlay (en español).
/// Cada plantilla devuelve TRES cosas: el asunto, una versión de texto plano y una versión HTML con el mismo estilo
/// visual del sitio (verde "césped", tarjeta blanca, tipografía limpia). El texto plano es el respaldo para los
/// programas de correo que no muestran HTML.
///
/// Notas sobre el HTML de un correo (es distinto al de una página web):
///  - Los programas de correo (Gmail, Outlook...) ignoran muchas cosas de CSS, por eso el diseño usa tablas y
///    estilos escritos "en línea" (style="...") en cada elemento, y no archivos .css.
///  - Todo dato que viene de una persona (como su nombre de usuario) se pasa por WebUtility.HtmlEncode antes de
///    meterlo en el HTML, para que un nombre con símbolos como &lt; o &amp; no rompa el diseño ni inyecte HTML.
///  - El bloque &lt;style&gt; del encabezado solo agrega el modo oscuro para los programas que lo entienden
///    (Apple Mail, Outlook móvil...). Si el programa lo ignora, el correo se ve claro y legible igual.
/// </summary>
public static class PlantillasCorreo
{
    /// <summary>Correo con el código para verificar la dirección de correo.</summary>
    public static (string Asunto, string Texto, string Html) VerificarCorreo(string nombreUsuario, string codigo) => (
        "Tu código de verificación de FairPlay",
        $"""
        Hola {nombreUsuario}:

        Tu código para verificar tu correo en FairPlay es:

            {codigo}

        El código caduca en {ReglasVerificacion.MinutosCaducidad} minutos. Escríbelo en la página "Verificar correo".

        Si no creaste una cuenta en FairPlay, ignora este mensaje: nadie podrá usar tu correo sin este código.

        — FairPlay
        """,
        ConstruirHtml(
            titulo: "Tu código de verificación de FairPlay",
            etiqueta: "Verificar correo",
            nombreUsuario: nombreUsuario,
            introduccion: "Tu código para verificar tu correo en FairPlay es:",
            codigo: codigo,
            instruccionHtml: "Escríbelo en la página <strong>Verificar correo</strong> para confirmar que esta dirección es tuya.",
            aviso: "Si no creaste una cuenta en FairPlay, ignora este mensaje: nadie podrá usar tu correo sin este código."));

    /// <summary>Correo con el código para restablecer la contraseña.</summary>
    public static (string Asunto, string Texto, string Html) RecuperarPassword(string nombreUsuario, string codigo) => (
        "Código para restablecer tu contraseña de FairPlay",
        $"""
        Hola {nombreUsuario}:

        Recibimos una solicitud para restablecer la contraseña de tu cuenta de FairPlay. Tu código es:

            {codigo}

        El código caduca en {ReglasVerificacion.MinutosCaducidad} minutos. Escríbelo en la página "Restablecer contraseña", junto con tu nueva contraseña.

        Si no fuiste tú, ignora este mensaje: tu contraseña actual sigue funcionando y nadie puede cambiarla sin este código.

        — FairPlay
        """,
        ConstruirHtml(
            titulo: "Código para restablecer tu contraseña de FairPlay",
            etiqueta: "Recuperar acceso",
            nombreUsuario: nombreUsuario,
            introduccion: "Recibimos una solicitud para restablecer la contraseña de tu cuenta de FairPlay. Tu código es:",
            codigo: codigo,
            instruccionHtml: "Escríbelo en la página <strong>Restablecer contraseña</strong>, junto con tu nueva contraseña.",
            aviso: "Si no fuiste tú, ignora este mensaje: tu contraseña actual sigue funcionando y nadie puede cambiarla sin este código."));

    // ------------------------------------------------------------------
    // Diseño común de los correos
    // ------------------------------------------------------------------

    /// <summary>
    /// Plantilla HTML con marcadores [[ASI]] que se reemplazan en ConstruirHtml. Se usan marcadores y no "$" para no
    /// tener que duplicar cada llave del CSS (en una cadena interpolada, "{" se escribe "{{").
    /// Colores = los del sitio: verde #15803d, tinta #0f1a14, papel #f6f7f4, línea #e3e7e1, verde suave #e7f4ec.
    /// </summary>
    private const string Plantilla = """
        <!DOCTYPE html>
        <html lang="es">
        <head>
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <meta name="color-scheme" content="light dark">
        <meta name="supported-color-schemes" content="light dark">
        <title>[[TITULO]]</title>
        <style>
          @media (prefers-color-scheme: dark) {
            .fp-fondo   { background-color: #0c1310 !important; }
            .fp-tarjeta { background-color: #131c17 !important; border-color: #223029 !important; }
            .fp-tinta   { color: #eef3ee !important; }
            .fp-suave   { color: #94a39a !important; }
            .fp-verde   { color: #3fb96a !important; }
            .fp-codigo  { background-color: #14281d !important; color: #5fd088 !important; }
            .fp-linea   { border-color: #223029 !important; }
            .fp-aro     { border-color: #eef3ee !important; }
            .fp-punto   { background-color: #3fb96a !important; }
          }
          @media only screen and (max-width: 480px) {
            .fp-relleno { padding: 24px 20px !important; }
            .fp-numero  { font-size: 28px !important; letter-spacing: 6px !important; }
          }
        </style>
        </head>
        <body class="fp-fondo" style="margin:0;padding:0;background-color:#f6f7f4;">
        <!-- Texto de vista previa (lo que se ve junto al asunto en la bandeja de entrada) -->
        <div style="display:none;max-height:0;overflow:hidden;opacity:0;color:#f6f7f4;font-size:1px;line-height:1px;">[[PREVISTA]]</div>
        <table role="presentation" class="fp-fondo" width="100%" cellpadding="0" cellspacing="0" border="0" style="background-color:#f6f7f4;">
          <tr>
            <td align="center" style="padding:32px 12px;">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="max-width:560px;">

                <!-- Marca -->
                <tr>
                  <td style="padding:0 4px 18px 4px;font-family:Inter,'Segoe UI',Roboto,Helvetica,Arial,sans-serif;">
                    <table role="presentation" cellpadding="0" cellspacing="0" border="0">
                      <tr>
                        <td valign="middle">
                          <table role="presentation" class="fp-aro" width="24" height="24" cellpadding="0" cellspacing="0" border="0" style="width:24px;height:24px;border:2px solid #0f1a14;border-radius:50%;">
                            <tr><td align="center" valign="middle"><div class="fp-punto" style="width:8px;height:8px;border-radius:50%;background-color:#15803d;font-size:0;line-height:0;">&nbsp;</div></td></tr>
                          </table>
                        </td>
                        <td valign="middle" class="fp-tinta" style="padding-left:10px;font-size:20px;font-weight:800;letter-spacing:-0.02em;color:#0f1a14;">FairPlay</td>
                      </tr>
                    </table>
                  </td>
                </tr>

                <!-- Tarjeta -->
                <tr>
                  <td class="fp-tarjeta fp-relleno" style="background-color:#ffffff;border:1px solid #e3e7e1;border-radius:14px;padding:32px 32px 28px 32px;font-family:Inter,'Segoe UI',Roboto,Helvetica,Arial,sans-serif;">

                    <div class="fp-verde" style="font-size:12px;font-weight:700;letter-spacing:0.12em;text-transform:uppercase;color:#15803d;margin:0 0 8px 0;">[[ETIQUETA]]</div>
                    <h1 class="fp-tinta" style="margin:0 0 16px 0;font-size:24px;line-height:1.25;font-weight:800;letter-spacing:-0.02em;color:#0f1a14;">Hola, [[NOMBRE]]</h1>
                    <p class="fp-tinta" style="margin:0 0 20px 0;font-size:16px;line-height:1.55;color:#0f1a14;">[[INTRODUCCION]]</p>

                    <!-- Código -->
                    <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">
                      <tr>
                        <td align="center" class="fp-codigo fp-numero" style="background-color:#e7f4ec;border-radius:10px;padding:18px 12px;font-family:'SFMono-Regular',Menlo,Consolas,'Courier New',monospace;font-size:34px;font-weight:700;letter-spacing:10px;color:#0f6b31;">[[CODIGO]]</td>
                      </tr>
                    </table>

                    <p class="fp-suave" style="margin:16px 0 0 0;font-size:14px;line-height:1.5;color:#5d6863;">El código caduca en <strong>[[MINUTOS]] minutos</strong>. [[INSTRUCCION]]</p>

                    <!-- Aviso de seguridad -->
                    <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin-top:24px;">
                      <tr>
                        <td class="fp-linea" style="border-top:1px solid #e3e7e1;padding-top:18px;">
                          <p class="fp-suave" style="margin:0;font-size:13px;line-height:1.5;color:#5d6863;">[[AVISO]]</p>
                        </td>
                      </tr>
                    </table>

                  </td>
                </tr>

                <!-- Pie -->
                <tr>
                  <td align="center" class="fp-suave" style="padding:20px 8px 0 8px;font-family:Inter,'Segoe UI',Roboto,Helvetica,Arial,sans-serif;font-size:12px;line-height:1.5;color:#5d6863;">
                    Este mensaje se envió automáticamente desde FairPlay; no hace falta responderlo.<br>
                    Una plataforma para organizar y gestionar torneos de fútbol.
                  </td>
                </tr>

              </table>
            </td>
          </tr>
        </table>
        </body>
        </html>
        """;

    /// <summary>
    /// Arma el HTML reemplazando los marcadores. instruccionHtml es un texto escrito por nosotros (lleva &lt;strong&gt;);
    /// lo demás se codifica con HtmlEncode. El nombre se reemplaza al FINAL: así, aunque trajera algo parecido a un
    /// marcador, ya no habría más reemplazos que lo toquen.
    /// </summary>
    private static string ConstruirHtml(
        string titulo, string etiqueta, string nombreUsuario, string introduccion,
        string codigo, string instruccionHtml, string aviso)
    {
        var codigoSeguro = WebUtility.HtmlEncode(codigo);

        return Plantilla
            .Replace("[[TITULO]]", WebUtility.HtmlEncode(titulo))
            .Replace("[[PREVISTA]]", $"Tu código es {codigoSeguro}. Caduca en {ReglasVerificacion.MinutosCaducidad} minutos.")
            .Replace("[[ETIQUETA]]", WebUtility.HtmlEncode(etiqueta))
            .Replace("[[INTRODUCCION]]", WebUtility.HtmlEncode(introduccion))
            .Replace("[[CODIGO]]", codigoSeguro)
            .Replace("[[MINUTOS]]", ReglasVerificacion.MinutosCaducidad.ToString())
            .Replace("[[INSTRUCCION]]", instruccionHtml)
            .Replace("[[AVISO]]", WebUtility.HtmlEncode(aviso))
            .Replace("[[NOMBRE]]", WebUtility.HtmlEncode(nombreUsuario));
    }
}
