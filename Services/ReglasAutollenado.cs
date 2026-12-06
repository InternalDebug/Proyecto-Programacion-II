using FairPlay.Models;
using FairPlay.Models.Enums;

namespace FairPlay.Services;

/// <summary>
/// NUEVO (Paso 8, P8-2). Reglas del "Llenado automático": crear equipos y jugadores de ejemplo
/// para probar el sitio sin tener que escribir decenas de formularios.
///
/// Es una clase ESTÁTICA y PURA, igual que ReglasSuizo o ReglasCalendario: no usa la base de datos
/// ni inyección de dependencias; solo construye objetos en memoria. Quien los guarda es el servicio
/// (ServicioTorneos.CrearAsync o ServicioEquipos.InscribirAsync). Al ser pura se puede probar
/// fácilmente (P8-5).
///
/// Se usa en dos sitios:
///   1) Crear torneo  -> casilla "Llenado automático" + cantidad de equipos (CrearEquipos).
///   2) Inscribir equipo -> casilla "Llenado automático" (CrearJugadores).
///
/// Los datos cumplen TODAS las reglas del SQL y de ReglasCalendario.ProblemasDeEquipo (7 jugadores,
/// un capitán y un arquero), así que un torneo llenado automáticamente puede iniciarse sin más pasos.
/// </summary>
public static class ReglasAutollenado
{
    /// <summary>Jugadores que se crean por equipo: justo el mínimo que exige el calendario.</summary>
    public const int JugadoresPorEquipo = ReglasCalendario.MinJugadoresPorEquipo;

    /// <summary>Menos de 2 equipos no forman ningún torneo.</summary>
    public const int MinEquipos = 2;

    /// <summary>Tope para no llenar la base con cientos de filas por error (32 equipos x 7 = 224 jugadores).</summary>
    public const int MaxEquipos = 32;

    /// <summary>Cantidad que propone el formulario al abrirse.</summary>
    public const int EquiposPorDefecto = 8;

    /// <summary>Todos los jugadores automáticos nacieron el 1 de febrero de 2008.</summary>
    public static readonly DateOnly FechaNacimientoPorDefecto = new(2008, 2, 1);

    /// <summary>
    /// Posición de cada jugador, en orden: el jugador 1 es el arquero, el 2 y el 3 son defensas,
    /// el 4 y el 5 son de medio campo y el 6 y el 7 son delanteros. Si cambias esta lista, ajusta
    /// JugadoresPorEquipo (deben coincidir; se comprueba abajo).
    /// </summary>
    private static readonly PosicionJugador[] PosicionesPorJugador =
    {
        PosicionJugador.Arquero,
        PosicionJugador.Defensa,
        PosicionJugador.Defensa,
        PosicionJugador.MedioCampo,
        PosicionJugador.MedioCampo,
        PosicionJugador.Delantero,
        PosicionJugador.Delantero
    };

    /// <summary>
    /// Mensaje de error si la cantidad de equipos pedida no sirve; null si es válida.
    /// Se usa en TorneoFormViewModel.Validate (el formulario) y también la vuelve a comprobar el servicio.
    /// </summary>
    /// <param name="cantidad">Equipos que el usuario escribió en el cuadro numérico (puede venir vacío).</param>
    /// <param name="maximoEquipos">"Máximo de equipos" del torneo, o null si no tiene límite.</param>
    public static string? ErrorCantidad(int? cantidad, int? maximoEquipos)
    {
        if (cantidad is null)
        {
            return "Indica cuántos equipos quieres crear automáticamente.";
        }

        if (cantidad < MinEquipos || cantidad > MaxEquipos)
        {
            return $"La cantidad de equipos automáticos debe estar entre {MinEquipos} y {MaxEquipos}.";
        }

        // El máximo del torneo solo cuenta equipos Aprobados y los automáticos nacen Aprobados.
        if (maximoEquipos.HasValue && cantidad > maximoEquipos.Value)
        {
            return $"No puedes crear {cantidad} equipos: el máximo de equipos del torneo es {maximoEquipos.Value}.";
        }

        return null;
    }

    /// <summary>
    /// Crea los 7 jugadores por defecto de un equipo:
    ///   Nombre "Jugador", Apellido "1".."7", dorsal 1..7, nacidos el 01/02/2008, posiciones según
    ///   PosicionesPorJugador, y UN capitán elegido al azar.
    /// Los jugadores salen sin IdEquipo: al agregarlos a equipo.Jugadores, EF completa la clave solo.
    /// </summary>
    /// <param name="azar">Generador de números aleatorios (se recibe de fuera para poder probarlo con una semilla fija).</param>
    public static List<Jugador> CrearJugadores(Random azar)
    {
        // Si alguien cambia una constante y no la otra, que falle claro y no con un error raro de la BD.
        if (PosicionesPorJugador.Length != JugadoresPorEquipo)
        {
            throw new InvalidOperationException("PosicionesPorJugador debe tener tantas posiciones como JugadoresPorEquipo.");
        }

        // Next(n) devuelve un número de 0 a n-1: es la posición del capitán dentro de la lista.
        int indiceCapitan = azar.Next(JugadoresPorEquipo);
        var jugadores = new List<Jugador>(JugadoresPorEquipo);

        for (int i = 0; i < JugadoresPorEquipo; i++)
        {
            int numero = i + 1; // 1..7: es el apellido Y el dorsal

            jugadores.Add(new Jugador
            {
                Nombre = "Jugador",
                Apellido = numero.ToString(),
                FechaNacimiento = FechaNacimientoPorDefecto,
                Posicion = PosicionesPorJugador[i],
                Dorsal = numero,
                EsCapitan = i == indiceCapitan
            });
        }

        return jugadores;
    }

    /// <summary>
    /// Crea los equipos por defecto de un torneo recién creado:
    ///   Nombre "Equipo 1".."Equipo N", sin ciudad ni escudo, responsable = el organizador,
    ///   inscripción Aprobada y sus 7 jugadores (CrearJugadores).
    /// El torneo es nuevo, así que no puede haber nombres repetidos.
    /// </summary>
    public static List<Equipo> CrearEquipos(int idTorneo, int idResponsable, int cantidad, Random azar)
    {
        var equipos = new List<Equipo>(cantidad);

        for (int n = 1; n <= cantidad; n++)
        {
            var equipo = new Equipo
            {
                IdTorneo = idTorneo,
                IdResponsable = idResponsable,
                Nombre = $"Equipo {n}",
                Ciudad = null,
                LogoEscudo = null,
                EstadoInscripcion = EstadoInscripcion.Aprobado
            };

            foreach (var jugador in CrearJugadores(azar))
            {
                equipo.Jugadores.Add(jugador);
            }

            equipos.Add(equipo);
        }

        return equipos;
    }
}
