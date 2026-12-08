using FairPlay.Models;
using FairPlay.Models.Enums;
using FairPlay.Services;

namespace FairPlay.ViewModels;

// Modelos de datos de los parciales reutilizables de Views/Shared. No tienen lógica de negocio:
// solo llevan a la vista lo que cada parcial necesita dibujar.

/// <summary>
/// Un enlace de la barra lateral (_PanelLateral). Sirve igual para la ventana Torneo y la ventana Partido.
/// </summary>
/// <param name="Texto">Lo que ve el usuario: "General", "Equipos"...</param>
/// <param name="Icono">Nombre de un icono de IconosExtensions ("general", "equipo"...).</param>
/// <param name="Url">Dirección de destino (la vista la arma con Url.Action).</param>
/// <param name="Activo">true si es la sección que se está viendo (se marca con aria-current="page").</param>
/// <param name="Visible">false oculta el elemento sin tener que filtrar la lista a mano.</param>
/// <param name="Insignia">Texto pequeño opcional al final (por ejemplo, un contador).</param>
public sealed record ElementoPanel(
    string Texto,
    string Icono,
    string Url,
    bool Activo = false,
    bool Visible = true,
    string? Insignia = null);

/// <summary>Lo que necesita _PanelLateral: una etiqueta accesible y la lista de elementos.</summary>
public sealed class PanelLateralViewModel
{
    /// <summary>Etiqueta para lectores de pantalla ("Secciones del torneo").</summary>
    public string Etiqueta { get; init; } = "Secciones";

    public IReadOnlyList<ElementoPanel> Elementos { get; init; } = Array.Empty<ElementoPanel>();
}

/// <summary>Datos de _EncabezadoPagina: enlace de regreso, título y subtítulo opcionales.</summary>
/// <param name="Titulo">El h1 de la página.</param>
/// <param name="Subtitulo">Línea de apoyo opcional bajo el título.</param>
/// <param name="Etiqueta">Texto pequeño sobre el título (por ejemplo, el nombre del torneo).</param>
/// <param name="VolverTexto">Texto del enlace "volver" (sin la flecha). Si es null no se dibuja.</param>
/// <param name="VolverUrl">Destino del enlace "volver".</param>
public sealed record EncabezadoPaginaModelo(
    string Titulo,
    string? Subtitulo = null,
    string? Etiqueta = null,
    string? VolverTexto = null,
    string? VolverUrl = null);

/// <summary>Un lado (equipo) de una tarjeta de partido.</summary>
public sealed record LadoPartido(string Nombre, string? Logo);

/// <summary>Datos de _TarjetaPartido.</summary>
/// <param name="Local">Equipo local.</param>
/// <param name="Visitante">Equipo visitante; null cuando el local descansa.</param>
/// <param name="Marcador">Texto ya armado: "2 - 1", "vs" o "Descansa".</param>
/// <param name="Penales">Texto de penales ("(4 - 3 pen.)") o null.</param>
/// <param name="Estado">Estado del partido (se dibuja con _EstadoPartidoBadge).</param>
/// <param name="Etiqueta">Texto corto de contexto: "Jornada 3", "Vuelta"...</param>
/// <param name="FechaTexto">Fecha y hora ya formateadas, o "Por definir".</param>
/// <param name="Url">Si tiene valor, toda la tarjeta es un enlace al detalle del partido.</param>
public sealed record TarjetaPartidoModelo(
    LadoPartido Local,
    LadoPartido? Visitante,
    string Marcador,
    string? Penales,
    EstadoPartido Estado,
    string? Etiqueta,
    string FechaTexto,
    string? Url)
{
    /// <summary>
    /// Arma la tarjeta a partir de un Partido ya consultado (con Local y Visitante incluidos).
    /// Reutiliza las reglas existentes (ReglasPartido.Marcador y ReglasEliminatoria.TextoPenales)
    /// para que el texto sea idéntico al de las tablas actuales.
    /// </summary>
    public static TarjetaPartidoModelo De(Partido p, string? url = null, string? etiqueta = null)
    {
        var penales = ReglasEliminatoria.TextoPenales(p);

        return new TarjetaPartidoModelo(
            Local: new LadoPartido(p.Local?.Nombre ?? "Por definir", p.Local?.LogoEscudo),
            Visitante: p.EsDescanso ? null : new LadoPartido(p.Visitante?.Nombre ?? "Por definir", p.Visitante?.LogoEscudo),
            Marcador: ReglasPartido.Marcador(p),
            Penales: string.IsNullOrEmpty(penales) ? null : penales,
            Estado: p.Estado,
            Etiqueta: etiqueta,
            FechaTexto: p.FechaHora?.ToString("dd/MM/yyyy HH:mm") ?? "Por definir",
            Url: url);
    }
}

/// <summary>Datos de _FilaEquipo: escudo, nombre y, si hay enlace, el nombre es un enlace.</summary>
/// <param name="Nombre">Nombre del equipo.</param>
/// <param name="Logo">Ruta del escudo subido o null.</param>
/// <param name="Url">Destino del enlace del nombre (detalle del equipo) o null.</param>
/// <param name="Detalle">Texto secundario bajo el nombre (por ejemplo, "Responsable: ana").</param>
/// <param name="Tamano">Tamaño del escudo: "sm", "md" o "lg".</param>
public sealed record FilaEquipoModelo(
    string Nombre,
    string? Logo,
    string? Url = null,
    string? Detalle = null,
    string Tamano = "md");
