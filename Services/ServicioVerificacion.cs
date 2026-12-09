using FairPlay.Data;
using FairPlay.Models;
using FairPlay.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FairPlay.Services;

/// <summary>
/// NUEVO (Paso 8, P8-4). Ver IServicioVerificacion. Resumen del ciclo de vida de un código:
///
///   1) CREAR:   se genera (6 dígitos, aleatorio criptográfico), se guarda SOLO su hash y se envía por correo.
///               Los códigos anteriores del mismo propósito quedan descartados (usado = 1): solo vale el último.
///   2) PROBAR:  cada intento se cuenta ANTES de comparar, con un UPDATE atómico de la BD ("suma 1 si intentos < 5").
///               Así, aunque alguien dispare muchas peticiones a la vez, no puede probar más de 5 códigos.
///   3) CANJEAR: el código correcto se marca como usado con otro UPDATE atómico ("usado = 1 si aún no lo estaba"),
///               así dos peticiones simultáneas no pueden canjear el mismo código dos veces.
/// </summary>
public class ServicioVerificacion : IServicioVerificacion
{
    private const string MensajeCodigoInvalido = "El código no es válido o caducó. Pide uno nuevo.";

    private readonly FairPlayContext _contexto;
    private readonly IPasswordHasher<Usuario> _hasher;
    private readonly IServicioCorreo _correo;
    private readonly ILogger<ServicioVerificacion> _logger;

    public ServicioVerificacion(
        FairPlayContext contexto,
        IPasswordHasher<Usuario> hasher,
        IServicioCorreo correo,
        ILogger<ServicioVerificacion> logger)
    {
        _contexto = contexto;
        _hasher = hasher;
        _correo = correo;
        _logger = logger;
    }

    private DbSet<Usuario> Usuarios => _contexto.Set<Usuario>();
    private DbSet<CodigoVerificacion> Codigos => _contexto.Set<CodigoVerificacion>();

    // ------------------------------------------------------------------
    // VERIFICAR EL CORREO
    // ------------------------------------------------------------------

    public async Task<ResultadoServicio<Usuario>> EnviarCodigoVerificacionAsync(int idUsuario)
    {
        try
        {
            var usuario = await Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.IdUsuario == idUsuario);

            if (usuario is null)
            {
                return ResultadoServicio<Usuario>.NoEncontrado();
            }

            if (usuario.EmailVerificado)
            {
                return ResultadoServicio<Usuario>.Invalido(string.Empty, "Tu correo ya está verificado.");
            }

            var error = await CrearYEnviarAsync(usuario, PropositoCodigo.VerificarCorreo, ignorarEspera: false);

            return error is null
                ? ResultadoServicio<Usuario>.Correcto(usuario)
                : ResultadoServicio<Usuario>.Invalido(string.Empty, error);
        }
        catch (Exception ex) when (ex is DbUpdateException or SqliteException)
        {
            _logger.LogError(ex, "No se pudo enviar el código de verificación al usuario {IdUsuario}.", idUsuario);
            return ResultadoServicio<Usuario>.Invalido(string.Empty, "No se pudo enviar el código; inténtalo de nuevo.");
        }
    }

    public async Task<ResultadoServicio<Usuario>> VerificarCorreoAsync(int idUsuario, string? codigo)
    {
        try
        {
            // Para modificar se consulta SIN AsNoTracking.
            var usuario = await Usuarios.FirstOrDefaultAsync(u => u.IdUsuario == idUsuario);

            if (usuario is null)
            {
                return ResultadoServicio<Usuario>.NoEncontrado();
            }

            // Ya verificado (por ejemplo, abrió la página dos veces): no hay nada que hacer.
            if (usuario.EmailVerificado)
            {
                return ResultadoServicio<Usuario>.Correcto(usuario);
            }

            var normalizado = ReglasVerificacion.NormalizarCodigo(codigo);
            var errorFormato = ReglasVerificacion.ErrorFormatoCodigo(normalizado);

            if (errorFormato is not null)
            {
                return ResultadoServicio<Usuario>.Invalido("Codigo", errorFormato);
            }

            // Aquí el usuario ya inició sesión, así que se pueden dar mensajes detallados (intentos que quedan).
            var errorCodigo = await ComprobarYCanjearAsync(usuario, PropositoCodigo.VerificarCorreo, normalizado, detallado: true);

            if (errorCodigo is not null)
            {
                return ResultadoServicio<Usuario>.Invalido("Codigo", errorCodigo);
            }

            usuario.EmailVerificado = true;
            await _contexto.SaveChangesAsync();

            return ResultadoServicio<Usuario>.Correcto(usuario);
        }
        catch (Exception ex) when (ex is DbUpdateException or SqliteException)
        {
            _logger.LogError(ex, "No se pudo verificar el correo del usuario {IdUsuario}.", idUsuario);
            return ResultadoServicio<Usuario>.Invalido(string.Empty, "No se pudo verificar el correo; inténtalo de nuevo.");
        }
    }

    public async Task<ResultadoServicio<Usuario>> CorregirCorreoAsync(int idUsuario, string? passwordActual, string? emailNuevo)
    {
        try
        {
            var usuario = await Usuarios.FirstOrDefaultAsync(u => u.IdUsuario == idUsuario);

            if (usuario is null)
            {
                return ResultadoServicio<Usuario>.NoEncontrado();
            }

            // Permiso: se exige la contraseña actual (una sesión abierta en un equipo ajeno no basta).
            if (string.IsNullOrEmpty(passwordActual)
                || _hasher.VerifyHashedPassword(usuario, usuario.PasswordHash, passwordActual) == PasswordVerificationResult.Failed)
            {
                return ResultadoServicio<Usuario>.Invalido("PasswordActual", ReglasCuenta.MensajePasswordIncorrecta);
            }

            // Estado: solo mientras no esté verificado (decisión D6). Un correo verificado no se cambia por ahora.
            if (usuario.EmailVerificado)
            {
                return ResultadoServicio<Usuario>.Invalido(string.Empty, "Tu correo ya está verificado y por ahora no se puede cambiar.");
            }

            // Validación
            var correoNuevo = (emailNuevo ?? string.Empty).Trim();
            var errorEmail = ReglasCuenta.ErrorEmail(correoNuevo);

            if (errorEmail is not null)
            {
                return ResultadoServicio<Usuario>.Invalido("EmailNuevo", errorEmail);
            }

            if (string.Equals(correoNuevo, usuario.Email, StringComparison.Ordinal))
            {
                return ResultadoServicio<Usuario>.Invalido("EmailNuevo", "Ese ya es tu correo. Pide un código nuevo si no te llegó.");
            }

            // La columna es NOCASE: "Ana@x.com" y "ana@x.com" son el mismo correo. Se excluye al propio usuario.
            if (await Usuarios.AnyAsync(u => u.Email == correoNuevo && u.IdUsuario != idUsuario))
            {
                return ResultadoServicio<Usuario>.Invalido("EmailNuevo", "Ya existe una cuenta con ese correo.");
            }

            // Efecto
            usuario.Email = correoNuevo;

            try
            {
                await _contexto.SaveChangesAsync();
            }
            catch (DbUpdateException ex)
            {
                // Dos personas pueden elegir el mismo correo a la vez: el índice único de la BD rechaza la segunda.
                _logger.LogWarning(ex, "No se pudo corregir el correo del usuario {IdUsuario}.", idUsuario);
                return ResultadoServicio<Usuario>.Invalido("EmailNuevo", "No se pudo guardar el correo. Es posible que ya esté en uso.");
            }

            // Se envía el código al correo NUEVO. Se salta la espera de 60 s (la persona acaba de corregirse y no
            // debe esperar), pero el máximo de 5 códigos por hora sigue valiendo.
            var errorEnvio = await CrearYEnviarAsync(usuario, PropositoCodigo.VerificarCorreo, ignorarEspera: true);

            return errorEnvio is null
                ? ResultadoServicio<Usuario>.Correcto(usuario)
                : ResultadoServicio<Usuario>.Invalido(string.Empty, $"Guardamos tu nuevo correo, pero no se pudo enviar el código. {errorEnvio}");
        }
        catch (Exception ex) when (ex is DbUpdateException or SqliteException)
        {
            _logger.LogError(ex, "No se pudo corregir el correo del usuario {IdUsuario}.", idUsuario);
            return ResultadoServicio<Usuario>.Invalido(string.Empty, "No se pudo cambiar el correo; inténtalo de nuevo.");
        }
    }

    public async Task<int> SegundosParaReenviarAsync(int idUsuario, PropositoCodigo proposito)
    {
        var ultimo = await UltimoCodigoAsync(idUsuario, proposito);
        return ReglasVerificacion.SegundosParaReenviar(ultimo?.FechaCreacion, AhoraUtc());
    }

    // ------------------------------------------------------------------
    // OLVIDÉ MI CONTRASEÑA
    // ------------------------------------------------------------------

    public async Task SolicitarRecuperacionAsync(string? email)
    {
        try
        {
            var correo = (email ?? string.Empty).Trim();

            if (ReglasCuenta.ErrorEmail(correo) is not null)
            {
                return;
            }

            // Solo cuentas con el correo VERIFICADO (decisión D7).
            var usuario = await Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Email == correo && u.EmailVerificado);

            if (usuario is null)
            {
                // No se avisa a quien preguntó: la pantalla responde igual exista o no la cuenta.
                _logger.LogInformation("Recuperación de contraseña pedida para un correo sin cuenta verificada.");
                return;
            }

            var error = await CrearYEnviarAsync(usuario, PropositoCodigo.RecuperarPassword, ignorarEspera: false);

            if (error is not null)
            {
                _logger.LogInformation("No se envió el código de recuperación al usuario {IdUsuario}: {Motivo}", usuario.IdUsuario, error);
            }
        }
        catch (Exception ex) when (ex is DbUpdateException or SqliteException)
        {
            _logger.LogError(ex, "Falló la solicitud de recuperación de contraseña.");
        }
    }

    public async Task<ResultadoServicio<Usuario>> RestablecerPasswordAsync(string? email, string? codigo, string? passwordNueva)
    {
        try
        {
            // 1) La contraseña nueva se valida primero: no revela nada y no gasta un intento del código.
            var errorPassword = ReglasCuenta.ErrorPassword(passwordNueva);

            if (errorPassword is not null)
            {
                return ResultadoServicio<Usuario>.Invalido("PasswordNueva", errorPassword);
            }

            var normalizado = ReglasVerificacion.NormalizarCodigo(codigo);
            var errorFormato = ReglasVerificacion.ErrorFormatoCodigo(normalizado);

            if (errorFormato is not null)
            {
                return ResultadoServicio<Usuario>.Invalido("Codigo", errorFormato);
            }

            // 2) Correo + código. Todo fallo da el MISMO mensaje: no se distingue "no existe esa cuenta" de "código malo".
            var correo = (email ?? string.Empty).Trim();
            var usuario = await Usuarios.FirstOrDefaultAsync(u => u.Email == correo && u.EmailVerificado);

            if (usuario is null)
            {
                return ResultadoServicio<Usuario>.Invalido("Codigo", MensajeCodigoInvalido);
            }

            var errorCodigo = await ComprobarYCanjearAsync(usuario, PropositoCodigo.RecuperarPassword, normalizado, detallado: false);

            if (errorCodigo is not null)
            {
                return ResultadoServicio<Usuario>.Invalido("Codigo", errorCodigo);
            }

            // 3) Efecto: se guarda el hash de la contraseña nueva y se descartan los demás códigos de recuperación.
            usuario.PasswordHash = _hasher.HashPassword(usuario, passwordNueva!);
            await _contexto.SaveChangesAsync();

            await Codigos
                .Where(c => c.IdUsuario == usuario.IdUsuario && c.Proposito == PropositoCodigo.RecuperarPassword && !c.Usado)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.Usado, true));

            return ResultadoServicio<Usuario>.Correcto(usuario);
        }
        catch (Exception ex) when (ex is DbUpdateException or SqliteException)
        {
            _logger.LogError(ex, "No se pudo restablecer la contraseña.");
            return ResultadoServicio<Usuario>.Invalido(string.Empty, "No se pudo restablecer la contraseña; inténtalo de nuevo.");
        }
    }

    // ------------------------------------------------------------------
    // PIEZAS COMUNES
    // ------------------------------------------------------------------

    /// <summary>
    /// Crea un código nuevo, lo guarda (solo su hash) y lo envía por correo. Devuelve null si todo salió bien o el
    /// mensaje de error para mostrar. Lo llaman todos los flujos que envían códigos.
    /// </summary>
    private async Task<string?> CrearYEnviarAsync(Usuario usuario, PropositoCodigo proposito, bool ignorarEspera)
    {
        var ahora = AhoraUtc();

        // Límites: una espera entre códigos y un máximo por hora (frenan el uso de FairPlay para llenar un buzón ajeno).
        if (!ignorarEspera)
        {
            var ultimo = await UltimoCodigoAsync(usuario.IdUsuario, proposito);
            var espera = ReglasVerificacion.SegundosParaReenviar(ultimo?.FechaCreacion, ahora);

            if (espera > 0)
            {
                return $"Espera {espera} segundos antes de pedir otro código.";
            }
        }

        var desde = ahora.AddHours(-1);
        var enviosEnLaHora = await Codigos.CountAsync(c =>
            c.IdUsuario == usuario.IdUsuario && c.Proposito == proposito && c.FechaCreacion > desde);

        if (ReglasVerificacion.SuperaEnviosPorHora(enviosEnLaHora))
        {
            return "Pediste demasiados códigos en la última hora. Inténtalo más tarde.";
        }

        // Solo vale el último código: los anteriores sin usar se descartan.
        await Codigos
            .Where(c => c.IdUsuario == usuario.IdUsuario && c.Proposito == proposito && !c.Usado)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Usado, true));

        var codigo = ReglasVerificacion.GenerarCodigo();

        var fila = new CodigoVerificacion
        {
            IdUsuario = usuario.IdUsuario,
            Proposito = proposito,
            CodigoHash = _hasher.HashPassword(usuario, codigo), // se guarda el HASH, nunca el código
            FechaCreacion = ahora,
            FechaCaducidad = ahora.AddMinutes(ReglasVerificacion.MinutosCaducidad)
        };

        Codigos.Add(fila);
        await _contexto.SaveChangesAsync();

        var (asunto, cuerpo, html) = proposito == PropositoCodigo.VerificarCorreo
            ? PlantillasCorreo.VerificarCorreo(usuario.NombreUsuario, codigo)
            : PlantillasCorreo.RecuperarPassword(usuario.NombreUsuario, codigo);

        var enviado = await _correo.EnviarAsync(usuario.Email, asunto, cuerpo, html);

        if (!enviado)
        {
            // Un código que nunca llegó no sirve de nada ni debe gastar el cupo por hora de la persona.
            Codigos.Remove(fila);
            await _contexto.SaveChangesAsync();

            return "No pudimos enviar el correo. Revisa que la dirección sea correcta e inténtalo de nuevo en unos minutos.";
        }

        return null;
    }

    /// <summary>
    /// Comprueba el código escrito contra el último código vigente del usuario y, si coincide, lo canjea (lo marca
    /// como usado). Devuelve null si todo salió bien o el mensaje de error.
    /// detallado = true (usuario con sesión) dice cuántos intentos quedan; false (recuperación, sin sesión) da siempre el
    /// mismo mensaje para no filtrar información.
    /// </summary>
    private async Task<string?> ComprobarYCanjearAsync(Usuario usuario, PropositoCodigo proposito, string codigoNormalizado, bool detallado)
    {
        var fila = await Codigos
            .AsNoTracking()
            .Where(c => c.IdUsuario == usuario.IdUsuario && c.Proposito == proposito && !c.Usado)
            .OrderByDescending(c => c.IdCodigo)
            .FirstOrDefaultAsync();

        if (fila is null || ReglasVerificacion.HaCaducado(fila.FechaCaducidad, AhoraUtc()))
        {
            return detallado ? "El código caducó o no existe. Pide uno nuevo con «Reenviar código»." : MensajeCodigoInvalido;
        }

        // El intento se cuenta ANTES de comparar y de forma atómica: "suma 1 solo si intentos < máximo".
        var contados = await Codigos
            .Where(c => c.IdCodigo == fila.IdCodigo && !c.Usado && c.Intentos < ReglasVerificacion.MaxIntentos)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Intentos, c => c.Intentos + 1));

        if (contados == 0)
        {
            return detallado ? "Superaste el número de intentos. Pide un código nuevo con «Reenviar código»." : MensajeCodigoInvalido;
        }

        var coincide = _hasher.VerifyHashedPassword(usuario, fila.CodigoHash, codigoNormalizado) != PasswordVerificationResult.Failed;

        if (!coincide)
        {
            if (!detallado)
            {
                return MensajeCodigoInvalido;
            }

            var quedan = ReglasVerificacion.MaxIntentos - (fila.Intentos + 1);

            return quedan > 0
                ? $"Código incorrecto. Te quedan {quedan} intento(s)."
                : "Código incorrecto. Superaste el número de intentos: pide un código nuevo con «Reenviar código».";
        }

        // Canje atómico: si dos peticiones llegan a la vez con el código correcto, solo una lo consigue.
        var canjeados = await Codigos
            .Where(c => c.IdCodigo == fila.IdCodigo && !c.Usado)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Usado, true));

        return canjeados == 1
            ? null
            : (detallado ? "Ese código ya se usó. Pide uno nuevo con «Reenviar código»." : MensajeCodigoInvalido);
    }

    private Task<CodigoVerificacion?> UltimoCodigoAsync(int idUsuario, PropositoCodigo proposito) =>
        Codigos
            .AsNoTracking()
            .Where(c => c.IdUsuario == idUsuario && c.Proposito == proposito)
            .OrderByDescending(c => c.IdCodigo)
            .FirstOrDefaultAsync();

    /// <summary>
    /// Ahora en UTC SIN fracciones de segundo: la BD guarda las fechas con segundos ("yyyy-MM-dd HH:mm:ss"), y así lo
    /// guardado y lo comparado en memoria coinciden exactamente.
    /// </summary>
    private static DateTime AhoraUtc()
    {
        var ahora = DateTime.UtcNow;
        return new DateTime(ahora.Ticks - ahora.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc);
    }
}
