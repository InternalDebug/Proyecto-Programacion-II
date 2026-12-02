namespace FairPlay.Services;

/// <summary>Un equipo que clasificó de su grupo, con los datos que deciden su lugar en la llave.</summary>
/// <param name="Puesto">Lugar en que terminó en su grupo (1 = primero).</param>
/// <param name="Semilla">Número del sorteo inicial (último criterio de desempate).</param>
public record EquipoClasificado(
    int IdEquipo,
    string NombreEquipo,
    string? LogoEscudo,
    int IdGrupo,
    string NombreGrupo,
    int Puesto,
    int Pj,
    int Puntos,
    int Dg,
    int Gf,
    int? Semilla)
{
    /// <summary>Posición con la que entra a la llave (1 = mejor). Lo asigna ReglasClasificacion.Sembrar.</summary>
    public int Siembra { get; init; }

    /// <summary>true si se movió de su orden por rendimiento para evitar un cruce del mismo grupo.</summary>
    public bool FueReubicado { get; init; }
}

/// <summary>
/// Decide en qué lugar de la llave entra cada clasificado (entrega D). Es una clase pura.
///
///   1. Primero todos los 1.º de grupo, después todos los 2.º, y así sucesivamente.
///   2. Dentro de cada puesto, por rendimiento POR PARTIDO: puntos, diferencia de gol y goles a favor.
///      Se usan promedios porque en un grupo más grande se juegan más partidos. Al final, el sorteo.
///   3. Si en la primera ronda se cruzarían dos equipos del mismo grupo, se intercambian lugares SOLO entre
///      equipos que terminaron en el mismo puesto.
/// </summary>
public static class ReglasClasificacion
{
    /// <summary>Devuelve los clasificados en orden de siembra, con Siembra y FueReubicado asignados.</summary>
    public static List<EquipoClasificado> Sembrar(IEnumerable<EquipoClasificado> clasificados)
    {
        var porRendimiento = clasificados
            .OrderBy(c => c.Puesto)
            .ThenBy(c => c, Comparer<EquipoClasificado>.Create(CompararRendimiento))
            .ToList();

        // Si no hubiera forma de evitar el cruce, se respeta el orden por rendimiento.
        var ordenFinal = EvitarMismoGrupo(porRendimiento) ?? porRendimiento;

        return ordenFinal
            .Select((c, indice) => c with
            {
                Siembra = indice + 1,
                FueReubicado = porRendimiento[indice].IdEquipo != c.IdEquipo
            })
            .ToList();
    }

    /// <summary>Negativo = "a" va antes que "b" (convención de los comparadores de C#).</summary>
    private static int CompararRendimiento(EquipoClasificado a, EquipoClasificado b)
    {
        int resultado = CompararPromedio(a.Puntos, a.Pj, b.Puntos, b.Pj);

        if (resultado == 0)
        {
            resultado = CompararPromedio(a.Dg, a.Pj, b.Dg, b.Pj);
        }

        if (resultado == 0)
        {
            resultado = CompararPromedio(a.Gf, a.Pj, b.Gf, b.Pj);
        }

        if (resultado == 0)
        {
            resultado = (a.Semilla ?? int.MaxValue).CompareTo(b.Semilla ?? int.MaxValue);
        }

        if (resultado == 0)
        {
            resultado = string.Compare(a.NombreEquipo, b.NombreEquipo, StringComparison.CurrentCultureIgnoreCase);
        }

        return resultado != 0 ? resultado : a.IdEquipo.CompareTo(b.IdEquipo);
    }

    /// <summary>
    /// Compara dos promedios (total / partidos), de mayor a menor, SIN usar decimales: a/pjA es mayor que
    /// b/pjB exactamente cuando a*pjB es mayor que b*pjA. Así no hay errores de redondeo.
    /// </summary>
        private static int CompararPromedio(int totalA, int pjA, int totalB, int pjB)
        {
            int partidosA = Math.Max(pjA, 1); // evita multiplicar por 0 (no debería pasar al cerrar grupos)
            int partidosB = Math.Max(pjB, 1);

            return (totalB * partidosA).CompareTo(totalA * partidosB);
        }

    /// <summary>
    /// "Vuelta atrás" (backtracking): se llenan los lugares 1, 2, 3... de la llave. En cada uno se prueba el
    /// mejor equipo disponible DEL MISMO PUESTO; si choca con su rival (mismo grupo) se prueba el siguiente,
    /// y si ninguno sirve se vuelve al lugar anterior. Devuelve null si no existe ninguna solución.
    /// </summary>
    private static List<EquipoClasificado>? EvitarMismoGrupo(List<EquipoClasificado> porRendimiento)
    {
        int cantidad = porRendimiento.Count;
        var rival = RivalesDePrimeraRonda(cantidad);
        var elegidos = new EquipoClasificado[cantidad];
        var usados = new bool[cantidad];

        bool Llenar(int lugar) // "lugar" empieza en 0 (siembra = lugar + 1)
        {
            if (lugar == cantidad)
            {
                return true;
            }

            // Como la lista viene ordenada por puesto, cada lugar pertenece a un puesto fijo.
            int puestoDelLugar = porRendimiento[lugar].Puesto;

            for (int i = 0; i < cantidad; i++)
            {
                var candidato = porRendimiento[i];

                if (usados[i] || candidato.Puesto != puestoDelLugar)
                {
                    continue;
                }

                // Solo se puede comprobar si el rival ya tiene equipo (su lugar es anterior a este).
                if (rival.TryGetValue(lugar, out int otro) && otro < lugar && elegidos[otro].IdGrupo == candidato.IdGrupo)
                {
                    continue;
                }

                usados[i] = true;
                elegidos[lugar] = candidato;

                if (Llenar(lugar + 1))
                {
                    return true;
                }

                usados[i] = false; // se deshace y se prueba con el siguiente candidato
            }

            return false;
        }

        return Llenar(0) ? elegidos.ToList() : null;
    }

    /// <summary>
    /// Quién se cruza con quién en la primera ronda, usando la MISMA siembra que GeneradorLlave.
    /// Las claves y valores son lugares desde 0. Quien pasa directo no tiene rival.
    /// </summary>
    private static Dictionary<int, int> RivalesDePrimeraRonda(int cantidad)
    {
        int tamano = 2;

        while (tamano < cantidad)
        {
            tamano *= 2;
        }

        var orden = GeneradorLlave.OrdenDeSemillas(tamano);
        var rival = new Dictionary<int, int>();

        for (int i = 0; i < tamano; i += 2)
        {
            int a = orden[i];
            int b = orden[i + 1];

            if (a <= cantidad && b <= cantidad)
            {
                rival[a - 1] = b - 1;
                rival[b - 1] = a - 1;
            }
        }

        return rival;
    }
}
