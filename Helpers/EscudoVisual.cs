using System.Text;

// Namespace raíz (FairPlay) a propósito: así las vistas ven estas clases sin agregar ningún @using,
// porque Views/_ViewImports.cshtml ya importa "FairPlay" (mismo patrón de EscudoUrlExtensions).
namespace FairPlay;

/// <summary>
/// Datos que recibe el parcial Views/Shared/_Escudo.cshtml.
///
/// Uso en una vista:
///   &lt;partial name="_Escudo" model="@(new EscudoModelo(e.Nombre, e.LogoEscudo, "sm"))" /&gt;
/// </summary>
/// <param name="Nombre">Nombre del equipo (de él salen las iniciales y el color).</param>
/// <param name="Logo">Ruta relativa del escudo subido ("escudos/xxx.png") o null/vacío si no tiene.</param>
/// <param name="Tamano">"sm" (32 px), "md" (40 px) o "lg" (96 px).</param>
/// <param name="Decorativo">
/// true (por defecto): el escudo va junto al nombre del equipo, así que se oculta a los lectores de
/// pantalla para que no repitan el nombre. false: el escudo va solo y se anuncia como "Escudo de ...".
/// </param>
public sealed record EscudoModelo(string Nombre, string? Logo, string Tamano = "md", bool Decorativo = true);

/// <summary>
/// Escudo por defecto de un equipo: sus iniciales sobre un color que sale del nombre.
/// Son funciones puras (sin base de datos ni HTTP), así que se pueden probar con xUnit.
/// </summary>
public static class EscudoVisual
{
    /// <summary>Cantidad de colores de la paleta (clases fp-escudo--t0 ... t11 en site.css).</summary>
    public const int CantidadTonos = 12;

    // Palabras que no aportan a las iniciales: "Real de Madrid" -> "RM", no "RD".
    private static readonly HashSet<string> Conectores = new(StringComparer.OrdinalIgnoreCase)
    {
        "de", "del", "la", "las", "los", "el", "y", "e"
    };

    /// <summary>
    /// Iniciales para mostrar dentro del escudo (máximo 2 letras, en mayúscula).
    ///   "Tigres" -> "TI" · "Furias Suizo" -> "FS" · "Real de Madrid" -> "RM" · "" -> "?"
    /// Solo cuentan letras y dígitos, así que los emojis y los signos se ignoran.
    /// </summary>
    public static string Iniciales(string? nombre)
    {
        var palabras = Palabras(nombre);

        if (palabras.Count == 0)
        {
            return "?";
        }

        // Se quitan los conectores, pero solo si queda al menos una palabra ("De La" no se queda vacío).
        var utiles = palabras.Where(p => !Conectores.Contains(p)).ToList();
        if (utiles.Count == 0)
        {
            utiles = palabras;
        }

        var texto = utiles.Count == 1
            ? (utiles[0].Length >= 2 ? utiles[0][..2] : utiles[0])
            : new string(new[] { utiles[0][0], utiles[1][0] });

        return texto.ToUpperInvariant();
    }

    /// <summary>
    /// Índice de color (0 a CantidadTonos - 1) que sale del nombre: el mismo nombre siempre da el mismo
    /// color. Usa FNV-1a sobre el nombre en mayúscula y sin espacios en los extremos; NO usa
    /// string.GetHashCode(), que cambia en cada ejecución de la aplicación.
    /// </summary>
    public static int Tono(string? nombre)
    {
        var clave = (nombre ?? string.Empty).Trim().ToUpperInvariant();

        uint hash = 2166136261; // base de FNV-1a de 32 bits
        foreach (var b in Encoding.UTF8.GetBytes(clave))
        {
            hash ^= b;
            hash = unchecked(hash * 16777619);
        }

        return (int)(hash % CantidadTonos);
    }

    /// <summary>Clase CSS del color: "fp-escudo--t0" ... "fp-escudo--t11".</summary>
    public static string ClaseTono(string? nombre) => $"fp-escudo--t{Tono(nombre)}";

    // Separa el nombre en palabras formadas solo por letras y dígitos.
    private static List<string> Palabras(string? nombre)
    {
        var resultado = new List<string>();
        if (string.IsNullOrWhiteSpace(nombre))
        {
            return resultado;
        }

        var actual = new StringBuilder();
        foreach (var c in nombre)
        {
            if (char.IsLetterOrDigit(c))
            {
                actual.Append(c);
            }
            else if (actual.Length > 0)
            {
                resultado.Add(actual.ToString());
                actual.Clear();
            }
        }

        if (actual.Length > 0)
        {
            resultado.Add(actual.ToString());
        }

        return resultado;
    }
}
