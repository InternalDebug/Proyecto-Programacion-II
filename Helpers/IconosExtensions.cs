using System.Net;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;

// Namespace raíz (FairPlay): las vistas lo ven sin agregar ningún @using.
namespace FairPlay;

/// <summary>
/// Iconos del sitio como SVG en línea: no necesitan librerías, fuentes ni red.
/// Son trazos simples de 24x24 que toman el color del texto (currentColor), así que se adaptan solos al
/// modo claro y oscuro.
///
/// Uso en una vista:
///   @Html.Icono("trofeo")
///   @Html.Icono("check", "fp-icon--lg")      // clase extra opcional
///
/// Son decorativos (aria-hidden): el texto que los acompaña es el que se anuncia. Si un icono va solo
/// dentro de un botón o enlace, ese botón o enlace debe tener aria-label.
/// </summary>
public static class IconosExtensions
{
    // Nombre -> contenido del <svg> (solo los trazos). Se arma una vez y se reutiliza.
    private static readonly Dictionary<string, string> Trazos = new(StringComparer.OrdinalIgnoreCase)
    {
        ["check"] = "<path d=\"M20 6 9 17l-5-5\"/>",
        ["x"] = "<path d=\"M18 6 6 18\"/><path d=\"m6 6 12 12\"/>",
        ["plus"] = "<path d=\"M5 12h14\"/><path d=\"M12 5v14\"/>",
        ["buscar"] = "<circle cx=\"11\" cy=\"11\" r=\"8\"/><path d=\"m21 21-4.3-4.3\"/>",
        ["menu"] = "<path d=\"M4 6h16\"/><path d=\"M4 12h16\"/><path d=\"M4 18h16\"/>",
        ["flecha"] = "<path d=\"M5 12h14\"/><path d=\"m12 5 7 7-7 7\"/>",
        ["flecha-izquierda"] = "<path d=\"M19 12H5\"/><path d=\"m12 19-7-7 7-7\"/>",
        ["chevron-abajo"] = "<path d=\"m6 9 6 6 6-6\"/>",
        ["inicio"] = "<path d=\"m3 9 9-7 9 7v11a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z\"/><path d=\"M9 22V12h6v10\"/>",
        ["general"] = "<rect x=\"3\" y=\"3\" width=\"7\" height=\"9\" rx=\"1\"/><rect x=\"14\" y=\"3\" width=\"7\" height=\"5\" rx=\"1\"/><rect x=\"14\" y=\"12\" width=\"7\" height=\"9\" rx=\"1\"/><rect x=\"3\" y=\"16\" width=\"7\" height=\"5\" rx=\"1\"/>",
        ["calendario"] = "<rect x=\"3\" y=\"4\" width=\"18\" height=\"18\" rx=\"2\"/><path d=\"M16 2v4\"/><path d=\"M8 2v4\"/><path d=\"M3 10h18\"/>",
        ["trofeo"] = "<path d=\"M6 9H4.5a2.5 2.5 0 0 1 0-5H6\"/><path d=\"M18 9h1.5a2.5 2.5 0 0 0 0-5H18\"/><path d=\"M4 22h16\"/><path d=\"M10 14.66V17c0 .55-.47.98-1.97 1.21C7.85 18.75 7 20.24 7 22\"/><path d=\"M14 14.66V17c0 .55.47.98 1.97 1.21C16.15 18.75 17 20.24 17 22\"/><path d=\"M18 2H6v7a6 6 0 0 0 12 0V2Z\"/>",
        ["equipo"] = "<path d=\"M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2\"/><circle cx=\"9\" cy=\"7\" r=\"4\"/><path d=\"M22 21v-2a4 4 0 0 0-3-3.87\"/><path d=\"M16 3.13a4 4 0 0 1 0 7.75\"/>",
        ["usuario"] = "<path d=\"M19 21v-2a4 4 0 0 0-4-4H9a4 4 0 0 0-4 4v2\"/><circle cx=\"12\" cy=\"7\" r=\"4\"/>",
        ["tabla"] = "<rect x=\"3\" y=\"3\" width=\"18\" height=\"18\" rx=\"2\"/><path d=\"M3 9h18\"/><path d=\"M3 15h18\"/><path d=\"M12 3v18\"/>",
        ["llave"] = "<path d=\"M3 5h6v7\"/><path d=\"M3 19h6v-7\"/><path d=\"M9 12h6\"/><rect x=\"15\" y=\"9\" width=\"6\" height=\"6\" rx=\"1\"/>",
        ["balon"] = "<circle cx=\"12\" cy=\"12\" r=\"10\"/><path d=\"m12 8 3.5 2.5-1.3 4H9.8l-1.3-4z\"/><path d=\"M12 8V2.2\"/><path d=\"m15.5 10.5 5.7-1.8\"/><path d=\"m14.2 14.5 3.5 4.8\"/><path d=\"m9.8 14.5-3.5 4.8\"/><path d=\"M8.5 10.5 2.8 8.7\"/>",
        ["tarjeta"] = "<rect x=\"6\" y=\"3\" width=\"12\" height=\"18\" rx=\"2\"/>",
        ["estadisticas"] = "<path d=\"M3 3v16a2 2 0 0 0 2 2h16\"/><path d=\"M18 17V9\"/><path d=\"M13 17V5\"/><path d=\"M8 17v-3\"/>",
        ["lista"] = "<path d=\"M8 6h13\"/><path d=\"M8 12h13\"/><path d=\"M8 18h13\"/><path d=\"M3 6h.01\"/><path d=\"M3 12h.01\"/><path d=\"M3 18h.01\"/>",
        ["historial"] = "<circle cx=\"12\" cy=\"12\" r=\"10\"/><path d=\"M12 6v6l4 2\"/>",
        ["arbitro"] = "<path d=\"M4 15s1-1 4-1 5 2 8 2 4-1 4-1V3s-1 1-4 1-5-2-8-2-4 1-4 1z\"/><path d=\"M4 22v-7\"/>",
        ["editar"] = "<path d=\"M12 20h9\"/><path d=\"M16.5 3.5a2.121 2.121 0 0 1 3 3L7 19l-4 1 1-4z\"/>",
        ["ajustes"] = "<path d=\"M4 21v-7\"/><path d=\"M4 10V3\"/><path d=\"M12 21v-9\"/><path d=\"M12 8V3\"/><path d=\"M20 21v-5\"/><path d=\"M20 12V3\"/><path d=\"M1 14h6\"/><path d=\"M9 8h6\"/><path d=\"M17 16h6\"/>",
        ["capas"] = "<path d=\"m12 2 10 5-10 5L2 7z\"/><path d=\"m2 17 10 5 10-5\"/><path d=\"m2 12 10 5 10-5\"/>",
        ["candado"] = "<rect x=\"3\" y=\"11\" width=\"18\" height=\"11\" rx=\"2\"/><path d=\"M7 11V7a5 5 0 0 1 10 0v4\"/>",
        ["escudo-check"] = "<path d=\"M20 13c0 5-3.5 7.5-7.66 8.95a1 1 0 0 1-.67-.01C7.5 20.5 4 18 4 13V6a1 1 0 0 1 1-1c2 0 4.5-1.2 6.24-2.72a1.17 1.17 0 0 1 1.52 0C14.51 3.81 17 5 19 5a1 1 0 0 1 1 1z\"/><path d=\"m9 12 2 2 4-4\"/>",
        ["info"] = "<circle cx=\"12\" cy=\"12\" r=\"10\"/><path d=\"M12 16v-4\"/><path d=\"M12 8h.01\"/>",
        ["ayuda"] = "<circle cx=\"12\" cy=\"12\" r=\"10\"/><path d=\"M9.09 9a3 3 0 0 1 5.83 1c0 2-3 3-3 3\"/><path d=\"M12 17h.01\"/>",
        ["sol"] = "<circle cx=\"12\" cy=\"12\" r=\"4\"/><path d=\"M12 2v2\"/><path d=\"M12 20v2\"/><path d=\"m4.93 4.93 1.41 1.41\"/><path d=\"m17.66 17.66 1.41 1.41\"/><path d=\"M2 12h2\"/><path d=\"M20 12h2\"/><path d=\"m6.34 17.66-1.41 1.41\"/><path d=\"m19.07 4.93-1.41 1.41\"/>",
        ["luna"] = "<path d=\"M12 3a6 6 0 0 0 9 9 9 9 0 1 1-9-9Z\"/>"
    };

    /// <summary>Dibuja el icono. Si el nombre no existe, dibuja un círculo vacío en lugar de romper la vista.</summary>
    public static IHtmlContent Icono(this IHtmlHelper html, string nombre, string? clase = null)
    {
        var trazos = Trazos.TryGetValue(nombre, out var encontrado)
            ? encontrado
            : "<circle cx=\"12\" cy=\"12\" r=\"9\"/>";

        // La clase la escribe el programador (no el usuario), pero se codifica igual por seguridad.
        var claseExtra = string.IsNullOrWhiteSpace(clase) ? string.Empty : " " + WebUtility.HtmlEncode(clase);

        return new HtmlString(
            $"<svg class=\"fp-icon{claseExtra}\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"currentColor\" " +
            "stroke-width=\"1.75\" stroke-linecap=\"round\" stroke-linejoin=\"round\" " +
            $"aria-hidden=\"true\" focusable=\"false\">{trazos}</svg>");
    }
}
