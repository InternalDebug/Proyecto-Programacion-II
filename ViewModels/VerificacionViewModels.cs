using System.ComponentModel.DataAnnotations;
using FairPlay.Services;

namespace FairPlay.ViewModels;

/// <summary>
/// NUEVO (Paso 8, P8-4). Modelo de la página "Verificar correo" (Views/Cuenta/VerificarCorreo.cshtml).
/// Igual que "Mi cuenta", la página tiene varios formularios (escribir el código y corregir el correo); cada uno
/// es una propiedad con su propio ViewModel y su acción POST lo recibe con [Bind(Prefix = ...)].
/// </summary>
public class VerificarCorreoViewModel
{
    /// <summary>Correo al que se envió el código (solo se muestra).</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>Segundos que faltan para poder pedir otro código (0 = ya se puede reenviar).</summary>
    public int SegundosEspera { get; set; }

    public CodigoViewModel Verificacion { get; set; } = new();
    public CorregirCorreoViewModel CorreccionCorreo { get; set; } = new();
}

/// <summary>Formulario "Escribe el código".</summary>
public class CodigoViewModel
{
    [Required(ErrorMessage = "Escribe el código que recibiste por correo.")]
    [StringLength(20, ErrorMessage = "El código es demasiado largo.")] // largo holgado: se aceptan espacios y guiones
    [Display(Name = "Código de verificación")]
    public string Codigo { get; set; } = string.Empty;
}

/// <summary>Formulario "Me equivoqué de correo" (solo mientras la cuenta no está verificada).</summary>
public class CorregirCorreoViewModel
{
    [Required(ErrorMessage = "El correo es obligatorio.")]
    [StringLength(ReglasCuenta.EmailMax, ErrorMessage = "El correo no puede superar {1} caracteres.")]
    [EmailAddress(ErrorMessage = "El correo no tiene un formato válido.")]
    [RegularExpression(@"^.+@.+\..+$", ErrorMessage = "El correo debe tener el formato usuario@dominio.ext.")]
    [Display(Name = "Correo correcto")]
    public string EmailNuevo { get; set; } = string.Empty;

    [Required(ErrorMessage = "Escribe tu contraseña para confirmar el cambio.")]
    [DataType(DataType.Password)]
    [Display(Name = "Contraseña actual")]
    public string PasswordActual { get; set; } = string.Empty;
}

/// <summary>Formulario "Olvidé mi contraseña", paso 1: pedir el código por correo.</summary>
public class OlvideMiPasswordViewModel
{
    [Required(ErrorMessage = "Escribe el correo de tu cuenta.")]
    [StringLength(ReglasCuenta.EmailMax, ErrorMessage = "El correo no puede superar {1} caracteres.")]
    [EmailAddress(ErrorMessage = "El correo no tiene un formato válido.")]
    [RegularExpression(@"^.+@.+\..+$", ErrorMessage = "El correo debe tener el formato usuario@dominio.ext.")]
    [Display(Name = "Correo electrónico")]
    public string Email { get; set; } = string.Empty;
}

/// <summary>Formulario "Olvidé mi contraseña", paso 2: código + contraseña nueva.</summary>
public class RestablecerPasswordViewModel
{
    [Required(ErrorMessage = "Escribe el correo de tu cuenta.")]
    [StringLength(ReglasCuenta.EmailMax, ErrorMessage = "El correo no puede superar {1} caracteres.")]
    [EmailAddress(ErrorMessage = "El correo no tiene un formato válido.")]
    [RegularExpression(@"^.+@.+\..+$", ErrorMessage = "El correo debe tener el formato usuario@dominio.ext.")]
    [Display(Name = "Correo electrónico")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Escribe el código que recibiste por correo.")]
    [StringLength(20, ErrorMessage = "El código es demasiado largo.")]
    [Display(Name = "Código")]
    public string Codigo { get; set; } = string.Empty;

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
