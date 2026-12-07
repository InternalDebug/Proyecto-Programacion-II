using System.Globalization;
using System.Security.Cryptography;

namespace FairPlay.Services;

/// <summary>
/// NUEVO (Paso 8, P8-4). Reglas de los códigos de verificación (verificar el correo y recuperar la contraseña).
/// Es una clase estática y pura (no usa la base de datos ni el correo): recibe valores y devuelve valores,
/// así se puede probar sola. ServicioVerificacion aplica estas reglas.
/// </summary>
public static class ReglasVerificacion
{
    /// <summary>Cantidad de dígitos del código (decisión D3: 6 dígitos).</summary>
    public const int LongitudCodigo = 6;

    /// <summary>Minutos que dura un código antes de caducar (D4).</summary>
    public const int MinutosCaducidad = 15;

    /// <summary>Veces que se puede probar un mismo código; al llegar al límite hay que pedir uno nuevo (D4).</summary>
    public const int MaxIntentos = 5;

    /// <summary>Segundos que deben pasar entre un código y el siguiente (D4).</summary>
    public const int SegundosEsperaReenvio = 60;

    /// <summary>Máximo de códigos que se pueden pedir en una hora, por usuario y propósito (D4).</summary>
    public const int MaxEnviosPorHora = 5;

    /// <summary>
    /// Genera un código de 6 dígitos con un generador CRIPTOGRÁFICO (RandomNumberGenerator), no con Random:
    /// Random es predecible y un código predecible no sirve para verificar a nadie.
    /// Los ceros a la izquierda se conservan ("004215").
    /// </summary>
    public static string GenerarCodigo() =>
        RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D" + LongitudCodigo, CultureInfo.InvariantCulture);

    /// <summary>Quita espacios y guiones que la gente pega junto al código ("123 456" o "123-456").</summary>
    public static string NormalizarCodigo(string? codigo) =>
        (codigo ?? string.Empty).Replace(" ", string.Empty).Replace("-", string.Empty).Trim();

    /// <summary>Devuelve null si el texto tiene la forma de un código (6 dígitos); si no, el mensaje de error.</summary>
    public static string? ErrorFormatoCodigo(string? codigoNormalizado)
    {
        if (string.IsNullOrEmpty(codigoNormalizado))
        {
            return "Escribe el código que recibiste por correo.";
        }

        if (codigoNormalizado.Length != LongitudCodigo || !codigoNormalizado.All(char.IsAsciiDigit))
        {
            return $"El código tiene {LongitudCodigo} dígitos.";
        }

        return null;
    }

    /// <summary>true si el código ya caducó (justo en el instante de caducidad cuenta como caducado).</summary>
    public static bool HaCaducado(DateTime fechaCaducidadUtc, DateTime ahoraUtc) => ahoraUtc >= fechaCaducidadUtc;

    /// <summary>
    /// Segundos que faltan para poder pedir otro código. 0 = ya se puede.
    /// fechaUltimoCodigoUtc es null si nunca se pidió uno.
    /// </summary>
    public static int SegundosParaReenviar(DateTime? fechaUltimoCodigoUtc, DateTime ahoraUtc)
    {
        if (fechaUltimoCodigoUtc is null)
        {
            return 0;
        }

        var transcurridos = (ahoraUtc - fechaUltimoCodigoUtc.Value).TotalSeconds;
        var faltan = (int)Math.Ceiling(SegundosEsperaReenvio - transcurridos);

        return Math.Clamp(faltan, 0, SegundosEsperaReenvio);
    }

    /// <summary>true si ya se alcanzó el máximo de códigos pedidos en la última hora.</summary>
    public static bool SuperaEnviosPorHora(int enviosEnLaUltimaHora) => enviosEnLaUltimaHora >= MaxEnviosPorHora;
}
