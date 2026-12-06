namespace FairPlay.Models;

/// <summary>
/// Modelo de la página de error (Views/Shared/Error.cshtml). Viene de la plantilla de
/// ASP.NET Core MVC y NO tiene tabla en la base de datos: es solo un modelo de vista.
/// HomeController.Error() lo usa, por eso debe existir aunque Models/ ahora represente la BD.
/// </summary>
public class ErrorViewModel
{
    public string? RequestId { get; set; }

    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);

    /// <summary>
    /// NUEVO (Paso 8): código HTTP que se explica en la página (400, 403, 404, 429 o 500).
    /// La vista elige el título y el texto según este valor.
    /// </summary>
    public int Codigo { get; set; } = 500;

    /// <summary>NUEVO (Paso 8): solo en el 429; segundos que faltan para poder volver a intentarlo.</summary>
    public int? EsperaSegundos { get; set; }
}
