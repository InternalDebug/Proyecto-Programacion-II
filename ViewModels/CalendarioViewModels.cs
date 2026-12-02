using FairPlay.Models;
using FairPlay.Services;

namespace FairPlay.ViewModels;

/// <summary>Una fila de la pantalla "Preparar calendario": un equipo aprobado con su posición en el sorteo.</summary>
public class EquipoPreparacionViewModel
{
    public int IdEquipo { get; set; }

    public string Nombre { get; set; } = string.Empty;

    public int Jugadores { get; set; }

    /// <summary>Posición (semilla) en el sorteo: 1 = primero. El organizador puede editarla.</summary>
    public int Posicion { get; set; }

    /// <summary>Lo que le falta al equipo para poder iniciar el torneo (vacía = equipo completo).</summary>
    public List<string> Problemas { get; set; } = new();

    /// <summary>Solo en Grupos + Copa: grupo elegido (1 = Grupo A).</summary>
    public int Grupo { get; set; }
}

/// <summary>Datos de la pantalla "Preparar calendario" (iniciar el torneo o regenerar el calendario).</summary>
public class PreparacionCalendarioViewModel
{
    public Torneo Torneo { get; set; } = null!;

    /// <summary>true si el torneo ya está en curso y se está rehaciendo el calendario.</summary>
    public bool EsRegeneracion { get; set; }

    public bool IdaYVuelta { get; set; }

    /// <summary>Solicitudes pendientes que se rechazarán automáticamente al iniciar.</summary>
    public int PendientesARechazar { get; set; }

    /// <summary>Problemas que no son de un equipo en particular (por ejemplo, faltan equipos).</summary>
    public List<string> ProblemasGenerales { get; set; } = new();

    public List<EquipoPreparacionViewModel> Equipos { get; set; } = new();

    // --- Solo Grupos + Copa (en los demás formatos quedan en null y 0) ---

    public int? NumeroGrupos { get; set; }

    public int? ClasificanPorGrupo { get; set; }

    public int MaxGrupos { get; set; }

    // --- Solo Sistema Suizo (en los demás formatos quedan en null y 0) ---

    /// <summary>Rondas del torneo (propuestas o elegidas por el organizador).</summary>
    public int? NumeroRondas { get; set; }

    public int MinRondas { get; set; }

    public int MaxRondas { get; set; }

    /// <summary>
    /// El botón "Iniciar" solo se ofrece si no hay ningún problema.
    /// (El servicio vuelve a comprobarlo: un POST puede enviarse a mano.)
    /// </summary>
    public bool PuedeIniciar => ProblemasGenerales.Count == 0 && Equipos.All(e => e.Problemas.Count == 0);

    /// <summary>
    /// Convierte el resultado del servicio en el modelo de la vista.
    /// Si se indica idaYVuelta se usa ese valor (lo que el organizador marcó) en lugar del actual.
    /// En Grupos + Copa las filas se muestran ordenadas por grupo.
    /// </summary>
    public static PreparacionCalendarioViewModel Desde(PreparacionCalendario datos, bool? idaYVuelta = null) => new()
    {
        Torneo = datos.Torneo,
        EsRegeneracion = datos.EsRegeneracion,
        IdaYVuelta = idaYVuelta ?? datos.IdaYVueltaActual,
        PendientesARechazar = datos.PendientesARechazar,
        ProblemasGenerales = datos.ProblemasGenerales.ToList(),
        NumeroGrupos = datos.Grupos?.NumeroGrupos,
        ClasificanPorGrupo = datos.Grupos?.ClasificanPorGrupo,
        MaxGrupos = datos.MaxGrupos,
        NumeroRondas = datos.Suizo?.NumeroRondas,
        MinRondas = datos.Suizo?.MinRondas ?? 0,
        MaxRondas = datos.Suizo?.MaxRondas ?? 0,
        Equipos = datos.Equipos
            .OrderBy(e => e.Grupo) // sin grupos todos valen 0 y se conserva el orden por posición
            .ThenBy(e => e.Posicion)
            .Select(e => new EquipoPreparacionViewModel
            {
                IdEquipo = e.IdEquipo,
                Nombre = e.Nombre,
                Jugadores = e.Jugadores,
                Posicion = e.Posicion,
                Problemas = e.Problemas.ToList(),
                Grupo = e.Grupo
            })
            .ToList()
    };
}

/// <summary>Una posición enviada por el formulario (campos Posiciones[0].IdEquipo y Posiciones[0].Posicion).</summary>
public class PosicionEquipoFormViewModel
{
    public int IdEquipo { get; set; }

    public int Posicion { get; set; }

    /// <summary>Solo en Grupos + Copa (campo Posiciones[0].Grupo).</summary>
    public int Grupo { get; set; }
}

/// <summary>Lo que envía el formulario de la pantalla "Preparar calendario".</summary>
public class IniciarCalendarioFormViewModel
{
    public bool IdaYVuelta { get; set; }

    public List<PosicionEquipoFormViewModel> Posiciones { get; set; } = new();

    /// <summary>Solo en Grupos + Copa.</summary>
    public int? NumeroGrupos { get; set; }

    /// <summary>Solo en Grupos + Copa.</summary>
    public int? ClasificanPorGrupo { get; set; }

    /// <summary>Solo en el Sistema Suizo: cuántas rondas tendrá el torneo.</summary>
    public int? NumeroRondas { get; set; }
}

/// <summary>Datos del panel "Gestionar calendario" (solo organizador).</summary>
public class GestionCalendarioViewModel
{
    public Torneo Torneo { get; set; } = null!;

    public List<RondaGestion> Rondas { get; set; } = new();

    public bool PuedeRegenerar { get; set; }

    /// <summary>Por qué no se puede regenerar (null si sí se puede).</summary>
    public string? MotivoNoRegenerar { get; set; }
}

/// <summary>Lo que envía el formulario de edición de una jornada. La fecha es opcional.</summary>
public class EditarRondaFormViewModel
{
    public string? Nombre { get; set; }

    public DateOnly? FechaInicio { get; set; }
}
