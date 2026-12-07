using System.ComponentModel.DataAnnotations;
using FairPlay.Services;

namespace FairPlay.ViewModels;

/// <summary>
/// NUEVO (Paso 8, P8-3). Modelo de la página "Mi cuenta" (Views/Cuenta/Perfil.cshtml).
///
/// La página tiene TRES formularios (cambiar nombre, cambiar contraseña y eliminar cuenta). Cada uno
/// tiene su propio ViewModel como propiedad de este, y su acción POST lo recibe con
/// [Bind(Prefix = ...)]: así los campos se llaman "CambioPassword.PasswordActual", "Eliminacion.PasswordActual",
/// etc. y no se mezclan entre sí aunque tengan el mismo nombre. Si un formulario falla, la página
/// se vuelve a mostrar con sus errores y los otros dos formularios quedan vacíos.
/// </summary>
public class MiCuentaViewModel
{
    // Datos de solo lectura (nunca se muestra el hash de la contraseña).
    public string NombreUsuario { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    /// <summary>NUEVO (P8-4): si el correo ya se verificó con el código enviado por correo.</summary>
    public bool EmailVerificado { get; set; }

    public DateTime FechaRegistro { get; set; }

    /// <summary>Qué se perderá al eliminar la cuenta (se usa en el aviso).</summary>
    public ResumenCuenta Resumen { get; set; } = new(0, 0, 0, 0);

    public CambiarNombreViewModel CambioNombre { get; set; } = new();
    public CambiarPasswordViewModel CambioPassword { get; set; } = new();
    public EliminarCuentaViewModel Eliminacion { get; set; } = new();
}

/// <summary>Formulario "Cambiar nombre de usuario".</summary>
public class CambiarNombreViewModel
{
    [Required(ErrorMessage = "El nombre de usuario es obligatorio.")]
    [StringLength(ReglasCuenta.NombreMax, MinimumLength = ReglasCuenta.NombreMin,
        ErrorMessage = "El nombre de usuario debe tener entre {2} y {1} caracteres.")]
    [RegularExpression(ReglasCuenta.PatronNombre,
        ErrorMessage = "El nombre de usuario solo puede tener letras, números, '_', '.' y '-'.")]
    [Display(Name = "Nuevo nombre de usuario")]
    public string NombreNuevo { get; set; } = string.Empty;

    [Required(ErrorMessage = "Escribe tu contraseña actual para confirmar el cambio.")]
    [DataType(DataType.Password)]
    [Display(Name = "Contraseña actual")]
    public string PasswordActual { get; set; } = string.Empty;
}

/// <summary>Formulario "Cambiar contraseña".</summary>
public class CambiarPasswordViewModel
{
    [Required(ErrorMessage = "Escribe tu contraseña actual.")]
    [DataType(DataType.Password)]
    [Display(Name = "Contraseña actual")]
    public string PasswordActual { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña nueva es obligatoria.")]
    [StringLength(ReglasCuenta.PasswordMax, MinimumLength = ReglasCuenta.PasswordMin,
        ErrorMessage = "La contraseña debe tener entre {2} y {1} caracteres.")]
    [RegularExpression(ReglasCuenta.PatronPassword, ErrorMessage = "La contraseña debe tener al menos una letra y un número.")]
    [DataType(DataType.Password)]
    [Display(Name = "Contraseña nueva")]
    public string PasswordNueva { get; set; } = string.Empty;

    [Required(ErrorMessage = "Debes confirmar la contraseña nueva.")]
    [Compare(nameof(PasswordNueva), ErrorMessage = "Las contraseñas no coinciden.")]
    [DataType(DataType.Password)]
    [Display(Name = "Confirmar contraseña nueva")]
    public string ConfirmarPasswordNueva { get; set; } = string.Empty;
}

/// <summary>Formulario "Eliminar cuenta": contraseña + casilla de confirmación.</summary>
public class EliminarCuentaViewModel
{
    [Required(ErrorMessage = "Escribe tu contraseña para confirmar.")]
    [DataType(DataType.Password)]
    [Display(Name = "Contraseña")]
    public string PasswordActual { get; set; } = string.Empty;

    // Casilla de confirmación. Que esté marcada se comprueba en CuentaController.EliminarCuenta (y en el
    // navegador con data-val-required en la vista): un atributo de validación para "bool = true" da
    // problemas con la validación del lado del cliente.
    [Display(Name = "Entiendo que se perderán los datos")]
    public bool Confirmo { get; set; }
}
