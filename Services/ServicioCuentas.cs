using FairPlay.Data;
using FairPlay.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FairPlay.Services;

public class ServicioCuentas : IServicioCuentas
{
    private readonly FairPlayContext _contexto;
    private readonly IPasswordHasher<Usuario> _hasher;
    private readonly IAlmacenEscudos _escudos; // NUEVO (P8-3): para borrar las imágenes al eliminar una cuenta
    private readonly ILogger<ServicioCuentas> _logger;

    // Los objetos los entrega ASP.NET Core automáticamente (inyección de dependencias),
    // porque en Program.cs registramos el contexto, el hasher, el almacén de escudos y este servicio.
    public ServicioCuentas(
        FairPlayContext contexto,
        IPasswordHasher<Usuario> hasher,
        IAlmacenEscudos escudos,
        ILogger<ServicioCuentas> logger)
    {
        _contexto = contexto;
        _hasher = hasher;
        _escudos = escudos;
        _logger = logger;
    }

    // Set<Usuario>() funciona sin importar cómo se llame el DbSet dentro de FairPlayContext.
    private DbSet<Usuario> Usuarios => _contexto.Set<Usuario>();

    public async Task<ResultadoRegistro> RegistrarAsync(string nombreUsuario, string email, string password)
    {
        // El formulario no recorta espacios; lo hacemos aquí antes de guardar.
        nombreUsuario = nombreUsuario.Trim();
        email = email.Trim();

        // 1) Comprobamos antes de insertar para dar un mensaje claro.
        //    En SQLite las columnas nombre_usuario y email se comparan con COLLATE NOCASE
        //    (así lo define el script SQL), por lo que "Juan" y "juan" cuentan como el mismo.
        if (await Usuarios.AnyAsync(u => u.NombreUsuario == nombreUsuario))
        {
            return ResultadoRegistro.Fallo(nameof(Usuario.NombreUsuario), "Ese nombre de usuario ya está en uso.");
        }

        if (await Usuarios.AnyAsync(u => u.Email == email))
        {
            return ResultadoRegistro.Fallo(nameof(Usuario.Email), "Ya existe una cuenta con ese correo.");
        }

        // 2) Creamos el usuario. La contraseña NUNCA se guarda: solo su hash
        //    (PBKDF2 con sal aleatoria, incluido en ASP.NET Core).
        var usuario = new Usuario
        {
            NombreUsuario = nombreUsuario,
            Email = email,
            FechaRegistro = DateTime.UtcNow
        };
        usuario.PasswordHash = _hasher.HashPassword(usuario, password);

        Usuarios.Add(usuario);

        // 3) Aunque ya comprobamos arriba, dos personas pueden registrarse a la vez con el
        //    mismo nombre: entonces el índice único de la base de datos rechaza el segundo
        //    INSERT y EF lanza DbUpdateException. Lo atrapamos para no mostrar una pantalla de error.
        try
        {
            await _contexto.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogWarning(ex, "No se pudo registrar al usuario {NombreUsuario}.", nombreUsuario);
            return ResultadoRegistro.Fallo(
                string.Empty,
                "No se pudo completar el registro. Es posible que el usuario o el correo ya existan; inténtalo de nuevo.");
        }

        return ResultadoRegistro.Correcto(usuario);
    }

    public async Task<Usuario?> ValidarCredencialesAsync(string usuarioOCorreo, string password)
    {
        var valor = usuarioOCorreo.Trim();

        // Un nombre de usuario no puede contener '@' (lo prohíbe la expresión regular del modelo),
        // así que un valor nunca puede coincidir con el nombre de un usuario y con el correo de otro.
        var usuario = await Usuarios
            .AsNoTracking() // solo lectura: EF no necesita "seguir" este objeto
            .FirstOrDefaultAsync(u => u.NombreUsuario == valor || u.Email == valor);

        if (usuario is null)
        {
            return null;
        }

        // Failed = contraseña incorrecta. Success y SuccessRehashNeeded = contraseña correcta
        // (el segundo significa que el algoritmo de hash fue actualizado; lo aceptamos igual).
        return PasswordCorrecta(usuario, password) ? usuario : null;
    }

    public async Task<Usuario?> ObtenerPorIdAsync(int idUsuario)
    {
        return await Usuarios
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.IdUsuario == idUsuario);
    }

    // ------------------------------------------------------------------
    // NUEVO (Paso 8, P8-3): MI CUENTA
    // ------------------------------------------------------------------

    public async Task<ResumenCuenta> ObtenerResumenAsync(int idUsuario)
    {
        var torneos = await _contexto.Torneos.CountAsync(t => t.IdOrganizador == idUsuario);

        // Equipos dentro de los torneos que organiza (de cualquier responsable): se irán con ellos.
        var enSusTorneos = await _contexto.Equipos.CountAsync(e => e.Torneo!.IdOrganizador == idUsuario);

        // Equipos que inscribió él en torneos de OTRAS personas: según el estado del torneo se borran o se traspasan.
        var estadosAjenos = await _contexto.Equipos
            .Where(e => e.IdResponsable == idUsuario && e.Torneo!.IdOrganizador != idUsuario)
            .Select(e => e.Torneo!.Estado)
            .ToListAsync();

        var traspasan = estadosAjenos.Count(ReglasEquipo.TorneoEnJuego);

        return new ResumenCuenta(torneos, enSusTorneos, estadosAjenos.Count - traspasan, traspasan);
    }

    public async Task<ResultadoServicio<Usuario>> CambiarPasswordAsync(int idUsuario, string passwordActual, string passwordNueva)
    {
        // Para modificar se consulta SIN AsNoTracking.
        var usuario = await Usuarios.FirstOrDefaultAsync(u => u.IdUsuario == idUsuario);

        if (usuario is null)
        {
            return ResultadoServicio<Usuario>.NoEncontrado();
        }

        // Permiso: quien cambia la contraseña debe conocer la actual (así, una sesión abierta
        // en un equipo ajeno no basta para quedarse con la cuenta).
        if (!PasswordCorrecta(usuario, passwordActual))
        {
            return ResultadoServicio<Usuario>.Invalido("PasswordActual", ReglasCuenta.MensajePasswordIncorrecta);
        }

        // Validación de la contraseña nueva (mismas reglas que el registro).
        var error = ReglasCuenta.ErrorPassword(passwordNueva);
        if (error is not null)
        {
            return ResultadoServicio<Usuario>.Invalido("PasswordNueva", error);
        }

        if (passwordNueva == passwordActual)
        {
            return ResultadoServicio<Usuario>.Invalido("PasswordNueva", "La contraseña nueva debe ser distinta de la actual.");
        }

        // Efecto: guardamos solo el hash de la nueva (la contraseña nunca se guarda).
        usuario.PasswordHash = _hasher.HashPassword(usuario, passwordNueva);

        try
        {
            await _contexto.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "No se pudo cambiar la contraseña del usuario {IdUsuario}.", idUsuario);
            return ResultadoServicio<Usuario>.Invalido(string.Empty, "No se pudo cambiar la contraseña; inténtalo de nuevo.");
        }

        return ResultadoServicio<Usuario>.Correcto(usuario);
    }

    public async Task<ResultadoServicio<Usuario>> CambiarNombreUsuarioAsync(int idUsuario, string passwordActual, string nombreNuevo)
    {
        var usuario = await Usuarios.FirstOrDefaultAsync(u => u.IdUsuario == idUsuario);

        if (usuario is null)
        {
            return ResultadoServicio<Usuario>.NoEncontrado();
        }

        if (!PasswordCorrecta(usuario, passwordActual))
        {
            return ResultadoServicio<Usuario>.Invalido("PasswordActual", ReglasCuenta.MensajePasswordIncorrecta);
        }

        nombreNuevo = (nombreNuevo ?? string.Empty).Trim();

        var error = ReglasCuenta.ErrorNombreUsuario(nombreNuevo);
        if (error is not null)
        {
            return ResultadoServicio<Usuario>.Invalido("NombreNuevo", error);
        }

        // Sin cambios (idéntico, letra por letra): no hay nada que guardar. Si solo cambian las
        // mayúsculas ("juan" -> "Juan") SÍ se permite: es la misma persona cambiando cómo se escribe.
        if (string.Equals(nombreNuevo, usuario.NombreUsuario, StringComparison.Ordinal))
        {
            return ResultadoServicio<Usuario>.Invalido("NombreNuevo", "Ese ya es tu nombre de usuario.");
        }

        // La columna es NOCASE: "Juan" y "juan" cuentan como el mismo nombre. Excluimos al propio usuario.
        if (await Usuarios.AnyAsync(u => u.NombreUsuario == nombreNuevo && u.IdUsuario != idUsuario))
        {
            return ResultadoServicio<Usuario>.Invalido("NombreNuevo", "Ese nombre de usuario ya está en uso.");
        }

        usuario.NombreUsuario = nombreNuevo;

        try
        {
            await _contexto.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            // Dos personas pueden elegir el mismo nombre a la vez: el índice único de la BD rechaza la segunda.
            _logger.LogWarning(ex, "No se pudo cambiar el nombre del usuario {IdUsuario}.", idUsuario);
            return ResultadoServicio<Usuario>.Invalido(
                "NombreNuevo",
                "No se pudo cambiar el nombre. Es posible que ya esté en uso; inténtalo con otro.");
        }

        return ResultadoServicio<Usuario>.Correcto(usuario);
    }

    public async Task<ResultadoServicio<Usuario>> EliminarCuentaAsync(int idUsuario, string password)
    {
        var usuario = await Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.IdUsuario == idUsuario);

        if (usuario is null)
        {
            return ResultadoServicio<Usuario>.NoEncontrado();
        }

        if (!PasswordCorrecta(usuario, password))
        {
            return ResultadoServicio<Usuario>.Invalido("PasswordActual", ReglasCuenta.MensajePasswordIncorrecta);
        }

        // Rutas de los escudos que quedarán sin equipo: se borran del disco SOLO si la transacción termina bien.
        var escudos = new List<string>();

        // Varios pasos que dependen unos de otros -> transacción explícita (todo o nada).
        await using var tx = await _contexto.Database.BeginTransactionAsync();

        try
        {
            // 1) Equipos que inscribió en torneos de OTRAS personas. La BD no deja borrar un usuario
            //    mientras sea responsable de un equipo (ON DELETE RESTRICT), así que hay que resolverlos primero.
            var ajenos = await _contexto.Equipos
                .Include(e => e.Torneo)
                .Where(e => e.IdResponsable == idUsuario && e.Torneo!.IdOrganizador != idUsuario)
                .ToListAsync();

            foreach (var equipo in ajenos)
            {
                if (ReglasEquipo.TorneoEnJuego(equipo.Torneo!.Estado))
                {
                    // El torneo ya tiene calendario o resultados: borrar el equipo rompería los datos de
                    // otras personas. El equipo pasa a su organizador (igual que los equipos de llenado automático).
                    equipo.IdResponsable = equipo.Torneo.IdOrganizador;
                }
                else
                {
                    // Torneo en Borrador o Inscripción: el equipo no tiene partidos; se borra con sus jugadores (cascada de la BD).
                    if (!string.IsNullOrEmpty(equipo.LogoEscudo))
                    {
                        escudos.Add(equipo.LogoEscudo);
                    }

                    _contexto.Equipos.Remove(equipo);
                }
            }

            await _contexto.SaveChangesAsync();

            // 2) Escudos de los equipos que se irán junto con sus torneos (hay que leerlos ANTES de borrar).
            escudos.AddRange(await _contexto.Equipos
                .Where(e => e.Torneo!.IdOrganizador == idUsuario && e.LogoEscudo != null)
                .Select(e => e.LogoEscudo!)
                .ToListAsync());

            // 3) Torneos que organiza: la BD borra en cascada fases, equipos, jugadores, rondas, cruces,
            //    partidos y eventos (ON DELETE CASCADE), igual que al eliminar un torneo desde "Mis torneos".
            await _contexto.Torneos.Where(t => t.IdOrganizador == idUsuario).ExecuteDeleteAsync();

            // 4) Por fin el usuario. En partidos, cambios de estado y eventos su id pasa a NULL (ON DELETE SET NULL).
            await Usuarios.Where(u => u.IdUsuario == idUsuario).ExecuteDeleteAsync();

            await tx.CommitAsync();
        }
        catch (Exception ex) when (ex is DbUpdateException or SqliteException)
        {
            // Al salir sin Commit, la transacción se deshace sola: no queda nada a medias.
            _logger.LogError(ex, "No se pudo eliminar la cuenta del usuario {IdUsuario}.", idUsuario);
            return ResultadoServicio<Usuario>.Invalido(
                string.Empty,
                "No se pudo eliminar la cuenta. No se borró nada; inténtalo de nuevo.");
        }

        // Fuera de la transacción: un escudo huérfano en el disco no es grave, pero ya no hace falta.
        foreach (var ruta in escudos)
        {
            _escudos.Eliminar(ruta);
        }

        return ResultadoServicio<Usuario>.Correcto(usuario);
    }

    /// <summary>true si la contraseña escrita coincide con el hash guardado del usuario.</summary>
    private bool PasswordCorrecta(Usuario usuario, string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return false;
        }

        var resultado = _hasher.VerifyHashedPassword(usuario, usuario.PasswordHash, password);

        // Failed = incorrecta. Success y SuccessRehashNeeded = correcta.
        return resultado != PasswordVerificationResult.Failed;
    }
}
