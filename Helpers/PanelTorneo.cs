using System.Security.Claims;
using FairPlay.Models;
using FairPlay.Models.Enums;
using FairPlay.Seguridad;
using FairPlay.Services;
using FairPlay.ViewModels;
using Microsoft.AspNetCore.Mvc;

// Namespace raíz (FairPlay): las vistas lo ven sin agregar ningún @using.
namespace FairPlay;

/// <summary>
/// Arma la barra lateral de la ventana Torneo (General, Equipos, Calendario, Partidos, Llave, Estadísticas).
///
/// Todas las páginas del torneo la usan, así las reglas de "qué sección se ve y cuándo" viven en UN solo lugar
/// y no se repiten en cada vista. No consulta la base de datos ni cambia permisos: solo decide qué enlaces
/// se dibujan. La seguridad real sigue en los controladores y servicios, que vuelven a comprobar todo.
///
/// Uso en una vista (arriba del todo):
///   @{
///       Layout = "_LayoutShell";
///       ViewData["Panel"] = PanelTorneo.Construir(Url, Model.Torneo, PanelTorneo.Partidos, User);
///   }
/// </summary>
public static class PanelTorneo
{
    // Identificadores de sección: lo que cada vista pasa para marcar su elemento como activo.
    public const string General = "general";
    public const string Equipos = "equipos";
    public const string Calendario = "calendario";
    public const string Partidos = "partidos";
    public const string Llave = "llave";
    public const string Estadisticas = "estadisticas";

    /// <summary>true si el usuario con sesión iniciada es el organizador del torneo (un visitante anónimo da false).</summary>
    public static bool EsOrganizador(this ClaimsPrincipal usuario, Torneo torneo) =>
        usuario.ObtenerIdUsuario() == torneo.IdOrganizador;

    /// <param name="url">El Url de la vista (sirve para armar las direcciones sin escribirlas a mano).</param>
    /// <param name="torneo">El torneo que se está viendo.</param>
    /// <param name="activa">Una de las constantes de esta clase: la sección que se está mostrando.</param>
    /// <param name="usuario">El User de la vista, para saber si es el organizador.</param>
    public static PanelLateralViewModel Construir(IUrlHelper url, Torneo torneo, string activa, ClaimsPrincipal usuario)
    {
        bool esOrganizador = usuario.EsOrganizador(torneo);
        bool enMarcha = torneo.Estado == EstadoTorneo.EnCurso || torneo.Estado == EstadoTorneo.Finalizado;
        string codigo = torneo.Codigo;

        // Calendario: solo del organizador. En Inscripción lleva a "Preparar" (iniciar el torneo);
        // con el torneo en marcha, a la gestión del calendario.
        bool verCalendario = esOrganizador
            && (enMarcha || (torneo.Estado == EstadoTorneo.Inscripcion && ReglasCalendario.FormatoDisponible(torneo.Formato)));
        string urlCalendario = enMarcha
            ? url.Action("Index", "Calendario", new { codigoTorneo = codigo })!
            : url.Action("Preparar", "Calendario", new { codigoTorneo = codigo })!;

        // Llave: solo en Copa y Grupos + Copa, y desde que el torneo empieza.
        bool verLlave = (torneo.Formato == FormatoTorneo.Copa || torneo.Formato == FormatoTorneo.GruposCopa) && enMarcha;

        // Estadísticas: desde que el torneo empieza. La Copa no tiene tabla, así que entra por Goleadores.
        bool verEstadisticas = ReglasPosiciones.EstadisticasDisponibles(torneo.Estado);
        string accionEstadisticas = ReglasPosiciones.FormatoConTabla(torneo.Formato) ? "Index" : "Goleadores";

        return new PanelLateralViewModel
        {
            Etiqueta = "Secciones del torneo",
            Elementos = new[]
            {
                new ElementoPanel("General", "general",
                    url.Action("Details", "Torneos", new { id = codigo })!, activa == General),
                new ElementoPanel("Equipos", "equipo",
                    url.Action("Details", "Torneos", new { id = codigo, seccion = "equipos" })!, activa == Equipos),
                new ElementoPanel("Calendario", "calendario", urlCalendario, activa == Calendario, Visible: verCalendario),
                new ElementoPanel("Partidos", "balon",
                    url.Action("Index", "Partidos", new { codigoTorneo = codigo })!, activa == Partidos),
                new ElementoPanel("Llave", "llave",
                    url.Action("Llave", "Eliminatoria", new { codigoTorneo = codigo })!, activa == Llave, Visible: verLlave),
                new ElementoPanel("Estadísticas", "estadisticas",
                    url.Action(accionEstadisticas, "Posiciones", new { codigoTorneo = codigo })!, activa == Estadisticas, Visible: verEstadisticas)
            }
        };
    }
}
