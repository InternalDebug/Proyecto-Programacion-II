using System.ComponentModel.DataAnnotations;

namespace FairPlay.ViewModels;

/// <summary>
/// Formulario de INSCRIPCIÓN de un equipo: los datos del equipo (heredados) más los datos del
/// PRIMER JUGADOR.
///
/// ¿Por qué el primer jugador va aquí? Porque un equipo debe tener al menos un jugador desde
/// que se inscribe. Equipo y jugador se guardan juntos, en una sola operación: o se crean los
/// dos o no se crea ninguno. (En modo Automática el equipo queda aprobado al instante, por lo que
/// no se puede "agregar el jugador después".)
/// </summary>
public class InscribirEquipoViewModel : EquipoFormViewModel
{
    /// <summary>Se inicializa vacío para que el formulario muestre sus campos.</summary>
    public JugadorFormViewModel PrimerJugador { get; set; } = new();

    /// <summary>
    /// NUEVO (Paso 8, P8-2): casilla "Llenado automático". Si está marcada se IGNORA el formulario del
    /// primer jugador y el equipo se crea con los 7 jugadores por defecto (ver ReglasAutollenado).
    /// </summary>
    [Display(Name = "Llenado automático de jugadores")]
    public bool LlenadoAutomatico { get; set; }
}
