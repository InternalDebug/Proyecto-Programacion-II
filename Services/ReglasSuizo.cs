using FairPlay.Models;
using FairPlay.Models.Enums;

namespace FairPlay.Services;

/// <summary>
/// Configuración del Sistema Suizo que muestra la pantalla "Preparar": cuántas rondas se proponen y entre
/// qué valores puede elegir el organizador.
/// </summary>
public record ConfiguracionSuizo(int NumeroRondas, int MinRondas, int MaxRondas);

/// <summary>
/// Reglas del Sistema Suizo (entrega E). Igual que ReglasGrupos o ReglasCierre, son estáticas y puras:
/// las usan el servicio, el controlador y las vistas, y el servicio siempre vuelve a comprobarlas.
///
/// Qué es el Sistema Suizo: un torneo de un número FIJO de rondas en el que nadie queda eliminado y nadie
/// repite rival. La ronda 1 sale del sorteo; cada ronda siguiente enfrenta a equipos con puntos parecidos.
/// </summary>
public static class ReglasSuizo
{
    /// <summary>Mínimo de equipos aprobados para jugar un Suizo (con menos, casi no hay rondas posibles).</summary>
    public const int MinEquipos = 4;

    /// <summary>Mínimo de rondas que puede tener un torneo suizo.</summary>
    public const int MinRondas = 1;

    /// <summary>
    /// Tope de rondas de un torneo suizo, sin importar cuántos equipos haya. Un suizo con tantas rondas como
    /// equipos es en realidad una liga, y ahí el emparejamiento sin repetir rival deja de estar garantizado
    /// (con 32 equipos y 20 rondas falló en las simulaciones). Con 15 o menos, 0 fallos de 240 torneos de 4 a 100 equipos.
    /// </summary>
    public const int MaxRondasTorneo = 15;

    public const string MensajePartidoBloqueado =
        "Este partido es de una ronda anterior: la ronda siguiente ya se generó con sus resultados y no se puede cambiar. "
        + "Si necesitas corregirlo, el organizador debe deshacer primero la última ronda (mientras no tenga actividad).";

    public const string MensajeSinRivales =
        "Ya no es posible emparejar a todos los equipos sin repetir rival. "
        + "Es raro (el generador mira hacia adelante para evitarlo), pero puede pasar en torneos armados con una versión anterior. "
        + "El organizador puede terminar el torneo con las rondas que ya se jugaron.";

    // ------------------------------------------------------------------
    // Número de rondas
    // ------------------------------------------------------------------

    /// <summary>
    /// Rondas que se proponen por defecto: el logaritmo en base 2 del número de equipos, redondeado hacia
    /// arriba (4 equipos = 2 rondas, 8 = 3, 16 = 4). Es lo que hace falta para que un equipo se destaque.
    /// </summary>
    public static int RondasSugeridas(int equipos)
    {
        int rondas = 0;
        int capacidad = 1;

        while (capacidad < equipos)
        {
            capacidad *= 2;
            rondas++;
        }

        return Math.Clamp(rondas, MinRondas, MaxRondas(equipos));
    }

    /// <summary>
    /// Máximo de rondas: con N equipos pares cada uno puede jugar contra los otros N-1 (una vez cada uno);
    /// con N impar hay un descanso por ronda, así que caben N rondas. Nunca más de MaxRondasTorneo.
    /// </summary>
    public static int MaxRondas(int equipos) =>
        Math.Max(MinRondas, Math.Min(equipos % 2 == 0 ? equipos - 1 : equipos, MaxRondasTorneo));

    /// <summary>Rondas propuestas y límites para la pantalla "Preparar".</summary>
    public static ConfiguracionSuizo ConfiguracionSugerida(int equipos) =>
        new(RondasSugeridas(equipos), MinRondas, MaxRondas(equipos));

    /// <summary>Mensaje de error si el número de rondas no es válido para esa cantidad de equipos; null si lo es.</summary>
    public static string? ValidarRondas(int equipos, int? rondas)
    {
        if (rondas is null)
        {
            return "Indica cuántas rondas tendrá el torneo suizo.";
        }

        int maximo = MaxRondas(equipos);

        if (rondas < MinRondas || rondas > maximo)
        {
            return $"Con {equipos} equipos el torneo suizo puede tener entre {MinRondas} y {maximo} rondas (para que nadie repita rival).";
        }

        return null;
    }

    public static string NombreRonda(int numero) => $"Ronda {numero}";

    // ------------------------------------------------------------------
    // Generar, deshacer
    // ------------------------------------------------------------------

    /// <summary>
    /// Motivo por el que NO se puede generar la siguiente ronda (null = sí se puede).
    /// "pendientes" son los partidos con rival que todavía no están Finalizados (los descansos no cuentan).
    /// </summary>
    public static string? MotivoNoGenerar(Torneo torneo, int rondasGeneradas, int numRondas, int pendientes)
    {
        if (torneo.Formato != FormatoTorneo.Suizo)
        {
            return "Este torneo no es de formato Suizo.";
        }

        if (torneo.Estado != EstadoTorneo.EnCurso)
        {
            return "Solo se puede generar una ronda con el torneo En curso.";
        }

        if (rondasGeneradas >= numRondas)
        {
            return $"Ya se generaron las {numRondas} rondas del torneo. Cuando se jueguen todos los partidos podrás finalizarlo.";
        }

        if (pendientes > 0)
        {
            return $"Faltan {pendientes} partido(s) de la ronda actual por finalizar. "
                 + "Un partido suspendido debe volver a programarse y jugarse.";
        }

        return null;
    }

    /// <summary>Motivo por el que NO se puede deshacer la última ronda (null = sí se puede).</summary>
    public static string? MotivoNoDeshacer(Torneo torneo, int rondasGeneradas, bool hayActividadEnUltima)
    {
        if (torneo.Formato != FormatoTorneo.Suizo)
        {
            return "Este torneo no es de formato Suizo.";
        }

        if (torneo.Estado != EstadoTorneo.EnCurso)
        {
            return "Solo se puede deshacer una ronda con el torneo En curso.";
        }

        if (rondasGeneradas < 2)
        {
            return "La ronda 1 no se deshace: para rehacerla usa \"Regenerar calendario\" (solo mientras no se haya jugado nada).";
        }

        if (hayActividadEnUltima)
        {
            return "La última ronda ya tiene partidos iniciados, jugados o con eventos: no se puede deshacer.";
        }

        return null;
    }

    // ------------------------------------------------------------------
    // Rondas superadas
    // ------------------------------------------------------------------

    /// <summary>
    /// Un partido de una ronda ANTERIOR a la última generada ya no cambia: la última ronda se emparejó con
    /// sus resultados. Para corregirlo hay que deshacer primero las rondas posteriores.
    /// Requiere el partido con Ronda -> Fase -> Rondas cargados (ReglasPartido.PartidoDeTorneo lo hace). Si las
    /// rondas de la fase no están cargadas devuelve false. El patrón "is { ... }" también da false si algo es null.
    /// </summary>
    public static bool PartidoBloqueado(Partido partido) =>
        partido.Ronda is { Fase: { Tipo: TipoFase.Suizo, Rondas.Count: > 0 } fase } ronda
        && ronda.Numero < fase.Rondas.Max(r => r.Numero);
}
