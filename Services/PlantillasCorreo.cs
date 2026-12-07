namespace FairPlay.Services;

/// <summary>
/// NUEVO (Paso 8, P8-4). Textos de los correos que envía FairPlay (decisión D10: texto plano, en español).
/// Se separan del servicio para poder cambiarlos sin tocar la lógica. El pulido visual (correo con HTML)
/// queda para el Paso 9 si se quiere.
/// </summary>
public static class PlantillasCorreo
{
    /// <summary>Correo con el código para verificar la dirección de correo.</summary>
    public static (string Asunto, string Cuerpo) VerificarCorreo(string nombreUsuario, string codigo) => (
        "Tu código de verificación de FairPlay",
        $"""
        Hola {nombreUsuario}:

        Tu código para verificar tu correo en FairPlay es:

            {codigo}

        El código caduca en {ReglasVerificacion.MinutosCaducidad} minutos. Escríbelo en la página "Verificar correo".

        Si no creaste una cuenta en FairPlay, ignora este mensaje: nadie podrá usar tu correo sin este código.

        — FairPlay
        """);

    /// <summary>Correo con el código para restablecer la contraseña.</summary>
    public static (string Asunto, string Cuerpo) RecuperarPassword(string nombreUsuario, string codigo) => (
        "Código para restablecer tu contraseña de FairPlay",
        $"""
        Hola {nombreUsuario}:

        Recibimos una solicitud para restablecer la contraseña de tu cuenta de FairPlay. Tu código es:

            {codigo}

        El código caduca en {ReglasVerificacion.MinutosCaducidad} minutos. Escríbelo en la página "Restablecer contraseña", junto con tu nueva contraseña.

        Si no fuiste tú, ignora este mensaje: tu contraseña actual sigue funcionando y nadie puede cambiarla sin este código.

        — FairPlay
        """);
}
