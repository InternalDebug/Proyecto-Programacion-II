using FairPlay.ViewModels;
using Microsoft.AspNetCore.Mvc;

// Namespace raíz (FairPlay): las vistas lo ven sin agregar ningún @using.
namespace FairPlay;

/// <summary>
/// Arma la barra lateral de la ventana Partido (General, Eventos, Arbitrajes, Historial) y decide cuál
/// sección se muestra. Igual que PanelTorneo: solo decide qué se dibuja; los permisos reales siguen
/// en el controlador y en los servicios.
///
/// La sección se elige con ?seccion=eventos (misma acción GET, sin rutas nuevas). Un valor desconocido,
/// o una sección que este usuario no puede ver, cae en General.
///
/// Uso en la vista:
///   var seccion = PanelPartido.Resolver(Context.Request.Query["seccion"], Model);
///   ViewData["Panel"] = PanelPartido.Construir(Url, Model, seccion);
/// </summary>
public static class PanelPartido
{
    public const string General = "general";
    public const string Eventos = "eventos";
    public const string Arbitrajes = "arbitrajes";
    public const string Historial = "historial";

    // Qué secciones existen para este partido y este usuario.
    private static bool EventosVisible(PartidoDetalleViewModel m) => !m.Partido.EsDescanso;
    private static bool ArbitrajesVisible(PartidoDetalleViewModel m) => m.EsOrganizador && !m.Partido.EsDescanso;
    private static bool HistorialVisible(PartidoDetalleViewModel m) => m.EsOrganizador && !m.Partido.EsDescanso;

    /// <summary>Convierte el valor de ?seccion= en una sección válida y permitida (por defecto, General).</summary>
    public static string Resolver(string? pedida, PartidoDetalleViewModel m)
    {
        var valor = (pedida ?? string.Empty).Trim().ToLowerInvariant();

        return valor switch
        {
            Eventos when EventosVisible(m) => Eventos,
            Arbitrajes when ArbitrajesVisible(m) => Arbitrajes,
            Historial when HistorialVisible(m) => Historial,
            _ => General
        };
    }

    public static PanelLateralViewModel Construir(IUrlHelper url, PartidoDetalleViewModel m, string activa)
    {
        string codigo = m.Torneo.Codigo;
        int idPartido = m.Partido.IdPartido;

        // General va sin parámetro (es la dirección "limpia" del partido); las demás llevan ?seccion=
        string Enlace(string seccion) => seccion == General
            ? url.Action("Details", "Partidos", new { codigoTorneo = codigo, idPartido })!
            : url.Action("Details", "Partidos", new { codigoTorneo = codigo, idPartido, seccion })!;

        return new PanelLateralViewModel
        {
            Etiqueta = "Secciones del partido",
            Elementos = new[]
            {
                new ElementoPanel("General", "general", Enlace(General), activa == General),
                new ElementoPanel("Eventos", "balon", Enlace(Eventos), activa == Eventos,
                    Visible: EventosVisible(m),
                    Insignia: m.Eventos.Count > 0 ? m.Eventos.Count.ToString() : null),
                new ElementoPanel("Arbitrajes", "arbitro", Enlace(Arbitrajes), activa == Arbitrajes, Visible: ArbitrajesVisible(m)),
                new ElementoPanel("Historial", "historial", Enlace(Historial), activa == Historial, Visible: HistorialVisible(m))
            }
        };
    }
}
