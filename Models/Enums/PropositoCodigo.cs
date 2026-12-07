namespace FairPlay.Models.Enums;

/// <summary>
/// NUEVO (Paso 8, P8-4). Para qué se emitió un código enviado por correo.
/// SQL: codigo_verificacion.proposito  CHECK (proposito IN ('VerificarCorreo', 'RecuperarPassword')).
/// Como todo enum de FairPlay, se guarda como TEXTO con el nombre del miembro (ver FairPlayContext.ConfigureConventions).
/// </summary>
public enum PropositoCodigo
{
    /// <summary>Confirmar que el correo del usuario le pertenece (se pide al registrarse).</summary>
    VerificarCorreo,

    /// <summary>Restablecer la contraseña de una cuenta cuyo correo ya está verificado ("Olvidé mi contraseña").</summary>
    RecuperarPassword
}
