using FairPlay.Models;
using FairPlay.Models.Enums;

namespace FairPlay.Services;

/// <summary>
/// NUEVO (Paso 8, P8-4). Lógica de los códigos enviados por correo: verificar el correo de una cuenta,
/// corregirlo mientras no está verificado y recuperar la contraseña ("Olvidé mi contraseña").
///
/// Todos los códigos funcionan igual (ver ReglasVerificacion): 6 dígitos, caducan en 15 minutos, 5 intentos,
/// uno nuevo cada 60 segundos y máximo 5 por hora, y en la BD solo se guarda su hash.
/// </summary>
public interface IServicioVerificacion
{
    /// <summary>
    /// Envía (o reenvía) el código para verificar el correo del usuario. Invalido(campo vacío, mensaje) si el correo
    /// ya está verificado, si hay que esperar entre envíos, si pidió demasiados en una hora o si el correo no salió.
    /// </summary>
    Task<ResultadoServicio<Usuario>> EnviarCodigoVerificacionAsync(int idUsuario);

    /// <summary>
    /// Comprueba el código. Si es correcto marca el correo como verificado. Invalido("Codigo", mensaje) si el
    /// formato es incorrecto, el código no coincide, caducó o se agotaron los intentos.
    /// </summary>
    Task<ResultadoServicio<Usuario>> VerificarCorreoAsync(int idUsuario, string? codigo);

    /// <summary>
    /// Cambia el correo de una cuenta que TODAVÍA NO está verificada (por si se escribió mal al registrarse) y envía el
    /// código al correo nuevo. Exige la contraseña actual. Invalido("PasswordActual" o "EmailNuevo", mensaje).
    /// </summary>
    Task<ResultadoServicio<Usuario>> CorregirCorreoAsync(int idUsuario, string? passwordActual, string? emailNuevo);

    /// <summary>Segundos que faltan para poder pedir otro código de ese propósito (0 = ya se puede).</summary>
    Task<int> SegundosParaReenviarAsync(int idUsuario, PropositoCodigo proposito);

    /// <summary>
    /// "Olvidé mi contraseña", paso 1: si el correo pertenece a una cuenta con el correo VERIFICADO, le envía un código.
    /// No devuelve nada a propósito: la pantalla responde lo mismo exista o no la cuenta, para no revelar qué
    /// correos están registrados.
    /// </summary>
    Task SolicitarRecuperacionAsync(string? email);

    /// <summary>
    /// "Olvidé mi contraseña", paso 2: con el correo, el código y la contraseña nueva, cambia la contraseña.
    /// Si algo del código falla, el mensaje es siempre el mismo (Invalido("Codigo", ...)): no se distingue
    /// "correo inexistente" de "código incorrecto".
    /// </summary>
    Task<ResultadoServicio<Usuario>> RestablecerPasswordAsync(string? email, string? codigo, string? passwordNueva);
}
