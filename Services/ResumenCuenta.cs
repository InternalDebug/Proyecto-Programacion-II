namespace FairPlay.Services;

/// <summary>
/// NUEVO (Paso 8, P8-3). Cuánto contenido tiene un usuario. La página "Mi cuenta" lo muestra en el
/// aviso de "Eliminar cuenta" para que la persona sepa qué se perderá antes de confirmar.
/// </summary>
/// <param name="TorneosOrganizados">Torneos que organiza (se borran con TODO su contenido).</param>
/// <param name="EquiposEnSusTorneos">Equipos inscritos en esos torneos, de cualquier responsable (se borran con ellos).</param>
/// <param name="EquiposQueSeBorran">Equipos que inscribió en torneos AJENOS que todavía no empezaron (se borran con sus jugadores).</param>
/// <param name="EquiposQueSeTraspasan">Equipos que inscribió en torneos AJENOS ya empezados o terminados (pasan al organizador de ese torneo).</param>
public record ResumenCuenta(
    int TorneosOrganizados,
    int EquiposEnSusTorneos,
    int EquiposQueSeBorran,
    int EquiposQueSeTraspasan)
{
    /// <summary>true si la cuenta no tiene torneos ni equipos (se elimina sin perder nada más).</summary>
    public bool EstaVacia =>
        TorneosOrganizados == 0 && EquiposEnSusTorneos == 0 && EquiposQueSeBorran == 0 && EquiposQueSeTraspasan == 0;
}
