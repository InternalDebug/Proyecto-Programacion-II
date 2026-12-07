using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using FairPlay.Models.Enums;

namespace FairPlay.Models;

/// <summary>
/// NUEVO (Paso 8, P8-4). Un código de 6 dígitos enviado por correo (verificar el correo o recuperar la contraseña).
/// SQL: tabla  codigo_verificacion.
///
/// Seguridad: NUNCA se guarda el código, solo su HASH (igual que las contraseñas). Quien lea la base de
/// datos no puede usar los códigos. Cada código caduca, tiene un número máximo de intentos y se descarta
/// al usarse o cuando se pide uno nuevo (ver Services/ServicioVerificacion.cs).
/// </summary>
[Table("codigo_verificacion")]
public class CodigoVerificacion
{
    /// <summary>SQL: id_codigo INTEGER PRIMARY KEY AUTOINCREMENT.</summary>
    [Key]
    [Column("id_codigo")]
    public int IdCodigo { get; set; }

    /// <summary>SQL: id_usuario INTEGER NOT NULL REFERENCES usuario ON DELETE CASCADE.</summary>
    [Column("id_usuario")]
    public int IdUsuario { get; set; }

    /// <summary>SQL: proposito TEXT NOT NULL CHECK (IN ('VerificarCorreo','RecuperarPassword')).</summary>
    [Column("proposito")]
    public PropositoCodigo Proposito { get; set; }

    /// <summary>SQL: codigo_hash TEXT NOT NULL. Hash (PBKDF2 con sal) del código; nunca el código.</summary>
    [Required]
    [Column("codigo_hash")]
    public string CodigoHash { get; set; } = string.Empty;

    /// <summary>SQL: fecha_creacion TEXT NOT NULL DEFAULT (datetime('now')). UTC, "yyyy-MM-dd HH:mm:ss".</summary>
    [Column("fecha_creacion")]
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;

    /// <summary>SQL: fecha_caducidad TEXT NOT NULL (CHECK mayor que fecha_creacion). UTC.</summary>
    [Column("fecha_caducidad")]
    public DateTime FechaCaducidad { get; set; }

    /// <summary>SQL: intentos INTEGER NOT NULL DEFAULT 0. Veces que se probó un código contra este registro.</summary>
    [Column("intentos")]
    public int Intentos { get; set; }

    /// <summary>SQL: usado INTEGER NOT NULL DEFAULT 0 (0/1). true = ya se canjeó o lo reemplazó un código más nuevo.</summary>
    [Column("usado")]
    public bool Usado { get; set; }

    /// <summary>Usuario dueño del código (FK id_usuario).</summary>
    [ForeignKey(nameof(IdUsuario))]
    public Usuario? Usuario { get; set; }
}
