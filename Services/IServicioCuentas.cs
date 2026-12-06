using FairPlay.Models;

namespace FairPlay.Services;

/// <summary>
/// Lógica de negocio de las cuentas de usuario (registro, validación de credenciales y, desde el
/// Paso 8, la gestión de "Mi cuenta"). El controlador solo llama a estos métodos; no toca la base
/// de datos ni el hash.
/// </summary>
public interface IServicioCuentas
{
    /// <summary>
    /// Crea un usuario nuevo con la contraseña ya convertida en hash.
    /// Devuelve un Fallo si el nombre de usuario o el correo ya existen.
    /// </summary>
    Task<ResultadoRegistro> RegistrarAsync(string nombreUsuario, string email, string password);

    /// <summary>
    /// Busca por nombre de usuario o correo y comprueba la contraseña.
    /// Devuelve null si el usuario no existe O si la contraseña es incorrecta
    /// (a propósito no se distingue, para no revelar qué usuarios existen).
    /// </summary>
    Task<Usuario?> ValidarCredencialesAsync(string usuarioOCorreo, string password);

    /// <summary>Busca un usuario por su id (null si no existe).</summary>
    Task<Usuario?> ObtenerPorIdAsync(int idUsuario);

    // ------------------------------------------------------------------
    // NUEVO (Paso 8, P8-3): Mi cuenta
    // ------------------------------------------------------------------

    /// <summary>
    /// Cuenta cuántos torneos y equipos tiene el usuario y qué pasará con ellos si elimina su cuenta
    /// (se muestra en el aviso de la página "Mi cuenta").
    /// </summary>
    Task<ResumenCuenta> ObtenerResumenAsync(int idUsuario);

    /// <summary>
    /// Cambia la contraseña. Exige la contraseña actual. Invalido(campo) si la actual no coincide
    /// ("PasswordActual") o si la nueva no cumple las reglas / es igual a la actual ("PasswordNueva").
    /// </summary>
    Task<ResultadoServicio<Usuario>> CambiarPasswordAsync(int idUsuario, string passwordActual, string passwordNueva);

    /// <summary>
    /// Cambia el nombre de usuario. Exige la contraseña actual. Invalido(campo) si la contraseña no
    /// coincide ("PasswordActual") o si el nombre no es válido / ya existe ("NombreNuevo").
    /// </summary>
    Task<ResultadoServicio<Usuario>> CambiarNombreUsuarioAsync(int idUsuario, string passwordActual, string nombreNuevo);

    /// <summary>
    /// Elimina la cuenta y sus datos. Exige la contraseña. Qué pasa con cada cosa:
    ///  - Torneos que organiza: se borran con TODO su contenido (fases, equipos de cualquiera, jugadores, partidos).
    ///  - Equipos que inscribió en torneos ajenos que aún no empezaron: se borran con sus jugadores.
    ///  - Equipos que inscribió en torneos ajenos ya empezados o terminados: pasan a su organizador
    ///    (borrarlos rompería el calendario y los resultados de otras personas).
    ///  - Partidos que arbitraba, cambios de estado y eventos que registró: se conservan, sin autor.
    /// Todo en una sola transacción: o se hace todo o no se hace nada.
    /// </summary>
    Task<ResultadoServicio<Usuario>> EliminarCuentaAsync(int idUsuario, string password);
}
