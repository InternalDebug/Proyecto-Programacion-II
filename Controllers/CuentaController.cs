using System.Security.Claims;
using FairPlay.Models;
using FairPlay.Seguridad;
using FairPlay.Services;
using FairPlay.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FairPlay.Controllers;

/// <summary>
/// Registro, inicio y cierre de sesión y (Paso 8) la página "Mi cuenta". Es un controlador "delgado": valida lo básico del
/// formulario y delega el trabajo real en IServicioCuentas.
/// Rutas: /Cuenta/Registro, /Cuenta/Login, /Cuenta/Logout, /Cuenta/Perfil (Mi cuenta),
/// /Cuenta/CambiarNombre, /Cuenta/CambiarPassword, /Cuenta/EliminarCuenta
/// </summary>
public class CuentaController : ControladorBase
{
    private readonly IServicioCuentas _cuentas;
    private readonly ILogger<CuentaController> _logger;

    public CuentaController(IServicioCuentas cuentas, ILogger<CuentaController> logger)
    {
        _cuentas = cuentas;
        _logger = logger;
    }

    // ------------------------------------------------------------------
    // REGISTRO
    // ------------------------------------------------------------------

    // GET: /Cuenta/Registro  -> muestra el formulario vacío
    [HttpGet]
    public IActionResult Registro()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Home");
        }

        return View(new RegistroViewModel());
    }

    // POST: /Cuenta/Registro  -> procesa el formulario
    [HttpPost]
    [ValidateAntiForgeryToken] // rechaza formularios que no vengan de nuestra propia página (CSRF)
    [EnableRateLimiting(LimitadorAcceso.Politica)] // NUEVO (Paso 8): máximo de intentos por minuto y por IP
    public async Task<IActionResult> Registro(RegistroViewModel modelo)
    {
        // 1) Validaciones de los atributos del ViewModel (largo, formato, contraseñas iguales...)
        if (!ModelState.IsValid)
        {
            return View(modelo);
        }

        // 2) Regla de negocio: el servicio revisa duplicados, genera el hash y guarda.
        var resultado = await _cuentas.RegistrarAsync(modelo.NombreUsuario, modelo.Email, modelo.Password);

        if (!resultado.Exito)
        {
            // El error se asocia al campo correspondiente (o al formulario completo si Campo es vacío).
            ModelState.AddModelError(resultado.Campo ?? string.Empty, resultado.MensajeError ?? "No se pudo completar el registro.");
            return View(modelo);
        }

        // 3) Registro correcto: iniciamos sesión de inmediato.
        await IniciarSesionAsync(resultado.Usuario!, recordarme: false);

        TempData["Mensaje"] = $"¡Bienvenido a FairPlay, {resultado.Usuario!.NombreUsuario}!";
        return RedirectToAction("Index", "Home");
    }

    // ------------------------------------------------------------------
    // INICIO DE SESIÓN
    // ------------------------------------------------------------------

    // GET: /Cuenta/Login?returnUrl=/Torneos
    // ASP.NET nos manda aquí (con returnUrl) cuando se visita una página con [Authorize] sin sesión.
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Home");
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    // POST: /Cuenta/Login
    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(LimitadorAcceso.Politica)] // NUEVO (Paso 8): frena la fuerza bruta de contraseñas
    public async Task<IActionResult> Login(LoginViewModel modelo)
    {
        if (!ModelState.IsValid)
        {
            return View(modelo);
        }

        var usuario = await _cuentas.ValidarCredencialesAsync(modelo.UsuarioOCorreo, modelo.Password);

        if (usuario is null)
        {
            // NUEVO (Paso 8): dejamos constancia del intento fallido. Se registra solo la IP, NUNCA lo que se
            // escribió en el formulario: mucha gente teclea su contraseña en el campo de usuario por error
            // y no debe acabar guardada en los registros.
            _logger.LogWarning("Inicio de sesión fallido desde la IP {Ip}.", HttpContext.Connection.RemoteIpAddress);

            // Mensaje único y genérico: no revelamos si falló el usuario o la contraseña.
            ModelState.AddModelError(string.Empty, "Usuario o contraseña incorrectos.");
            return View(modelo);
        }

        await IniciarSesionAsync(usuario, modelo.Recordarme);

        // Solo volvemos a direcciones de NUESTRO sitio. Si no, un enlace malicioso del tipo
        // /Cuenta/Login?returnUrl=https://sitio-falso.com nos llevaría a otro sitio (open redirect).
        if (!string.IsNullOrEmpty(modelo.ReturnUrl) && Url.IsLocalUrl(modelo.ReturnUrl))
        {
            return LocalRedirect(modelo.ReturnUrl);
        }

        return RedirectToAction("Index", "Home");
    }

    // ------------------------------------------------------------------
    // CIERRE DE SESIÓN
    // ------------------------------------------------------------------

    // Es POST (no GET) para que nadie pueda cerrarte la sesión con solo un enlace o una imagen.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    // ------------------------------------------------------------------
    // MI CUENTA (Paso 8, P8-3)
    // ------------------------------------------------------------------

    // GET: /Cuenta/Perfil  -> página "Mi cuenta": datos, cambiar nombre, cambiar contraseña y eliminar cuenta.
    // Se mantiene la ruta /Cuenta/Perfil (el menú de usuario la enlaza como "Mi cuenta").
    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Perfil()
    {
        var modelo = await ConstruirModeloAsync();

        // La cookie existe pero el usuario ya no está en la BD: cerramos esa sesión inválida.
        return modelo is null ? await CerrarSesionInvalidaAsync() : View(modelo);
    }

    // POST: /Cuenta/CambiarNombre
    // [Bind(Prefix = ...)] toma solo los campos "CambioNombre.*" del formulario (ver MiCuentaViewModel).
    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(LimitadorAcceso.Politica)] // pide la contraseña actual: también es un punto de fuerza bruta
    public async Task<IActionResult> CambiarNombre([Bind(Prefix = nameof(MiCuentaViewModel.CambioNombre))] CambiarNombreViewModel formulario)
    {
        if (!ModelState.IsValid)
        {
            return await MostrarConErroresAsync(m => m.CambioNombre = formulario);
        }

        var resultado = await _cuentas.CambiarNombreUsuarioAsync(IdUsuarioActual, formulario.PasswordActual, formulario.NombreNuevo);

        if (resultado.Estado == EstadoResultado.NoEncontrado)
        {
            return await CerrarSesionInvalidaAsync();
        }

        if (!resultado.Exito)
        {
            AgregarError(nameof(MiCuentaViewModel.CambioNombre), resultado);
            return await MostrarConErroresAsync(m => m.CambioNombre = formulario);
        }

        // El nombre de usuario viaja DENTRO de la cookie (claim Name): hay que emitir una cookie nueva
        // para que la barra de navegación muestre el nombre nuevo. Se conserva si la sesión era persistente.
        await IniciarSesionAsync(resultado.Valor!, await SesionEsPersistenteAsync());

        TempData["Mensaje"] = $"Listo: ahora tu nombre de usuario es {resultado.Valor!.NombreUsuario}.";
        return RedirectToAction(nameof(Perfil));
    }

    // POST: /Cuenta/CambiarPassword
    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(LimitadorAcceso.Politica)]
    public async Task<IActionResult> CambiarPassword([Bind(Prefix = nameof(MiCuentaViewModel.CambioPassword))] CambiarPasswordViewModel formulario)
    {
        if (!ModelState.IsValid)
        {
            return await MostrarConErroresAsync(m => m.CambioPassword = formulario);
        }

        var resultado = await _cuentas.CambiarPasswordAsync(IdUsuarioActual, formulario.PasswordActual, formulario.PasswordNueva);

        if (resultado.Estado == EstadoResultado.NoEncontrado)
        {
            return await CerrarSesionInvalidaAsync();
        }

        if (!resultado.Exito)
        {
            AgregarError(nameof(MiCuentaViewModel.CambioPassword), resultado);
            return await MostrarConErroresAsync(m => m.CambioPassword = formulario);
        }

        // La sesión actual sigue abierta (la cookie no guarda la contraseña).
        TempData["Mensaje"] = "Contraseña actualizada.";
        return RedirectToAction(nameof(Perfil));
    }

    // POST: /Cuenta/EliminarCuenta
    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(LimitadorAcceso.Politica)]
    public async Task<IActionResult> EliminarCuenta([Bind(Prefix = nameof(MiCuentaViewModel.Eliminacion))] EliminarCuentaViewModel formulario)
    {
        // Sin la casilla marcada no se continúa (el formulario también lo exige en el navegador, pero un POST puede enviarse a mano).
        if (!formulario.Confirmo)
        {
            ModelState.AddModelError(
                $"{nameof(MiCuentaViewModel.Eliminacion)}.{nameof(EliminarCuentaViewModel.Confirmo)}",
                "Marca la casilla para confirmar que entiendes que los datos se perderán.");
        }

        if (!ModelState.IsValid)
        {
            return await MostrarConErroresAsync(m => m.Eliminacion = formulario, abrirEliminacion: true);
        }

        var resultado = await _cuentas.EliminarCuentaAsync(IdUsuarioActual, formulario.PasswordActual);

        if (resultado.Estado == EstadoResultado.NoEncontrado)
        {
            return await CerrarSesionInvalidaAsync();
        }

        if (!resultado.Exito)
        {
            AgregarError(nameof(MiCuentaViewModel.Eliminacion), resultado);
            return await MostrarConErroresAsync(m => m.Eliminacion = formulario, abrirEliminacion: true);
        }

        // La cuenta ya no existe: cerramos la sesión y volvemos al inicio.
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["Mensaje"] = "Tu cuenta y sus datos se eliminaron. ¡Gracias por haber usado FairPlay!";
        return RedirectToAction("Index", "Home");
    }

    // GET: /Cuenta/AccesoDenegado -> ASP.NET redirige aquí si hay sesión pero faltan permisos.
    // Lo usaremos cuando apliquemos los permisos por rol (organizador, árbitro...).
    [HttpGet]
    public IActionResult AccesoDenegado()
    {
        return View();
    }

    // ------------------------------------------------------------------
    // Método auxiliar privado
    // ------------------------------------------------------------------

    /// <summary>
    /// Arma el modelo de "Mi cuenta" con los datos actuales de la BD. Devuelve null si el usuario ya no existe.
    /// </summary>
    private async Task<MiCuentaViewModel?> ConstruirModeloAsync()
    {
        // El id sale de la cookie (claim); los demás datos se leen de la base de datos.
        var idUsuario = User.ObtenerIdUsuario();
        var usuario = idUsuario is null ? null : await _cuentas.ObtenerPorIdAsync(idUsuario.Value);

        if (usuario is null)
        {
            return null;
        }

        return new MiCuentaViewModel
        {
            NombreUsuario = usuario.NombreUsuario,
            Email = usuario.Email,
            FechaRegistro = usuario.FechaRegistro,
            Resumen = await _cuentas.ObtenerResumenAsync(usuario.IdUsuario)
        };
    }

    /// <summary>
    /// Vuelve a mostrar "Mi cuenta" con los errores del formulario que falló. Los otros dos formularios
    /// quedan vacíos (y nunca se vuelve a escribir una contraseña en pantalla).
    /// </summary>
    private async Task<IActionResult> MostrarConErroresAsync(Action<MiCuentaViewModel> colocarFormulario, bool abrirEliminacion = false)
    {
        var modelo = await ConstruirModeloAsync();

        if (modelo is null)
        {
            return await CerrarSesionInvalidaAsync();
        }

        colocarFormulario(modelo);
        ViewData["AbrirEliminacion"] = abrirEliminacion; // la vista deja desplegado el bloque de "Eliminar cuenta"
        return View(nameof(Perfil), modelo);
    }

    /// <summary>Asocia el error del servicio al campo del formulario (o al formulario completo si no hay campo).</summary>
    private void AgregarError(string prefijo, ResultadoServicio<Usuario> resultado)
    {
        var clave = string.IsNullOrEmpty(resultado.Campo) ? string.Empty : $"{prefijo}.{resultado.Campo}";
        ModelState.AddModelError(clave, resultado.Mensaje ?? "No se pudo completar la operación.");
    }

    private async Task<IActionResult> CerrarSesionInvalidaAsync()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    /// <summary>true si la cookie actual es persistente (se marcó "Mantener la sesión iniciada").</summary>
    private async Task<bool> SesionEsPersistenteAsync()
    {
        var autenticacion = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return autenticacion.Properties?.IsPersistent ?? false;
    }

    /// <summary>
    /// Crea la cookie de sesión. Solo guardamos la identidad (id y nombre); NO guardamos roles
    /// porque en FairPlay los roles dependen del torneo, equipo o partido (son contextuales).
    /// </summary>
    private async Task IniciarSesionAsync(Usuario usuario, bool recordarme)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, usuario.IdUsuario.ToString()),
            new(ClaimTypes.Name, usuario.NombreUsuario)
        };

        var identidad = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identidad);

        var propiedades = new AuthenticationProperties
        {
            // IsPersistent = true -> la cookie sobrevive aunque cierres el navegador.
            IsPersistent = recordarme,
            ExpiresUtc = recordarme ? DateTimeOffset.UtcNow.AddDays(14) : null
        };

        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, propiedades);
    }
}
