using FairPlay.Models;
using FairPlay.Models.Enums;

namespace FairPlay.Services;

/// <summary>
/// Un equipo tal como lo necesita el emparejamiento suizo: su rendimiento hasta ahora y con quién ya jugó.
/// </summary>
/// <param name="Semilla">Posición del sorteo inicial (1 = primero). Es el último criterio de desempate.</param>
/// <param name="YaDescanso">true si ya tuvo su descanso (cada equipo descansa como máximo una vez).</param>
/// <param name="Locales">Partidos jugados o programados como local (sirve para repartir la localía).</param>
/// <param name="Visitantes">Partidos jugados o programados como visitante.</param>
/// <param name="Rivales">Ids de los equipos contra los que ya jugó o tiene programado jugar.</param>
public record EquipoSuizo(
    int IdEquipo,
    int Semilla,
    int Puntos,
    int Dg,
    int Gf,
    bool YaDescanso,
    int Locales,
    int Visitantes,
    IReadOnlySet<int> Rivales);

/// <summary>
/// Genera las rondas del Sistema Suizo. Es una clase pura (no usa la base de datos): recibe datos y devuelve
/// emparejamientos, igual que GeneradorLiga y GeneradorLlave.
///
/// Reglas (aprobadas en la entrega E):
///   - Ronda 1: por el sorteo. El 1.º juega contra el de la mitad + 1, el 2.º contra el de la mitad + 2... Si hay un
///     número impar de equipos, el último de la lista descansa.
///   - Rondas siguientes: se ordena por puntos, diferencia de gol, goles a favor y posición del sorteo. Cada equipo
///     se empareja con el mejor clasificado que todavía no haya enfrentado. Si eso deja a alguien sin pareja, se
///     retrocede y se prueba otra combinación (BACKTRACKING).
///   - Descanso (número impar): lo recibe el equipo con MENOS puntos que todavía no haya descansado.
///   - MIRADA HACIA ADELANTE: solo se acepta una ronda si todavía se pueden armar las rondas que faltan sin repetir
///     rival. Evita quedarse sin rivales al final (ver SiguienteRonda).
///   - Si no existe ninguna combinación sin repetir rival, devuelve null y el servicio avisa al organizador.
/// </summary>
public static class GeneradorSuizo
{
    /// <summary>
    /// Tope de combinaciones que se prueban antes de rendirse. Con torneos pequeños no se alcanza nunca; evita que
    /// un caso sin solución con muchos equipos deje la página colgada.
    /// </summary>
    private const int LimitePasos = 500_000;

    /// <summary>Nodos máximos que se gastan comprobando UNA ronda candidata hacia el futuro.</summary>
    private const int PresupuestoChequeo = 100_000;

    /// <summary>Nodos máximos de mirada hacia adelante en toda una generación (después se acepta sin comprobar).</summary>
    private const int PresupuestoTotal = 1_000_000;

    // ------------------------------------------------------------------
    // Ronda 1
    // ------------------------------------------------------------------

    /// <summary>Ronda 1 a partir de los ids de los equipos ordenados por su posición en el sorteo.</summary>
    public static IReadOnlyList<EmparejamientoLiga> PrimeraRonda(IReadOnlyList<int> idsEnOrden)
    {
        var ids = idsEnOrden.ToList();
        int? descansa = null;

        // Con número impar, el último de la lista (la peor posición del sorteo) descansa.
        if (ids.Count % 2 == 1)
        {
            descansa = ids[^1];
            ids.RemoveAt(ids.Count - 1);
        }

        int mitad = ids.Count / 2;
        var partidos = new List<EmparejamientoLiga>();

        for (int i = 0; i < mitad; i++)
        {
            int a = ids[i];
            int b = ids[i + mitad];

            // La localía se alterna entre mesas para que no sea siempre el mejor sembrado quien juegue en casa.
            partidos.Add(i % 2 == 0 ? new EmparejamientoLiga(a, b) : new EmparejamientoLiga(b, a));
        }

        if (descansa.HasValue)
        {
            partidos.Add(new EmparejamientoLiga(descansa.Value, null));
        }

        return partidos;
    }

    // ------------------------------------------------------------------
    // Rondas siguientes
    // ------------------------------------------------------------------

    /// <summary>
    /// Emparejamientos de la siguiente ronda, o null si ya no se puede emparejar a todos sin repetir rival.
    ///
    /// "rondasRestantes" son las rondas que faltarán DESPUÉS de esta (0 = es la última, o no se sabe). Con un valor
    /// mayor que 0 el generador MIRA HACIA ADELANTE: solo acepta emparejamientos tras los cuales todavía se puedan
    /// armar esas rondas sin repetir rival. Así evita el "callejón sin salida" de elegir bien cada ronda por separado
    /// y dejar sin rivales posibles a los equipos en las últimas (ejemplo: dos tríos de equipos que ya jugaron entre
    /// sí, y que solo pueden enfrentar a los del otro trío... con quienes ya jugaron).
    /// Si ninguna ronda "segura" existe (un torneo que ya venía mal encaminado), reintenta sin mirar hacia adelante,
    /// para no dejar atascado al organizador.
    /// </summary>
    public static IReadOnlyList<EmparejamientoLiga>? SiguienteRonda(
        IReadOnlyList<EquipoSuizo> equipos, int rondasRestantes = 0)
    {
        if (rondasRestantes > 0)
        {
            var segura = Generar(equipos, rondasRestantes);

            if (segura is not null)
            {
                return segura;
            }
        }

        return Generar(equipos, 0);
    }

    /// <summary>Estado de una generación: lo que comparten las búsquedas (se usa en lugar de muchos parámetros "ref").</summary>
    private sealed class Contexto
    {
        public required IReadOnlyList<EquipoSuizo> Equipos { get; init; }
        public required int Restantes { get; init; }

        /// <summary>Equipo que descansa en el emparejamiento que se está probando (solo con número impar).</summary>
        public int? Descansa { get; set; }

        /// <summary>Combinaciones probadas hasta ahora (tope: LimitePasos).</summary>
        public int Pasos { get; set; }

        /// <summary>Nodos gastados mirando hacia adelante en toda la generación (tope: PresupuestoTotal).</summary>
        public int VistaGastada { get; set; }
    }

    private static IReadOnlyList<EmparejamientoLiga>? Generar(IReadOnlyList<EquipoSuizo> equipos, int restantes)
    {
        // De mejor a peor. El id al final asegura un orden siempre igual (la firma de la vista previa depende de ello).
        var ordenados = equipos
            .OrderByDescending(e => e.Puntos)
            .ThenByDescending(e => e.Dg)
            .ThenByDescending(e => e.Gf)
            .ThenBy(e => e.Semilla)
            .ThenBy(e => e.IdEquipo)
            .ToList();

        var ctx = new Contexto { Equipos = equipos, Restantes = restantes };

        if (ordenados.Count % 2 == 0)
        {
            var parejas = Emparejar(ordenados, ctx);

            return parejas is null ? null : ConvertirAPartidos(parejas, null);
        }

        // Número impar: alguien descansa. Se prueba desde el peor clasificado hacia arriba, saltando a quienes
        // ya descansaron; el primero que deje al resto emparejable se lleva el descanso.
        for (int i = ordenados.Count - 1; i >= 0; i--)
        {
            var candidato = ordenados[i];

            if (candidato.YaDescanso)
            {
                continue;
            }

            var resto = ordenados.Where(e => e.IdEquipo != candidato.IdEquipo).ToList();

            ctx.Descansa = candidato.IdEquipo;
            var parejas = Emparejar(resto, ctx);

            if (parejas is not null)
            {
                return ConvertirAPartidos(parejas, candidato.IdEquipo);
            }

            if (ctx.Pasos > LimitePasos)
            {
                return null;
            }
        }

        return null;
    }

    /// <summary>Intenta emparejar a todos. La lista ya viene ordenada de mejor a peor.</summary>
    private static List<(EquipoSuizo A, EquipoSuizo B)>? Emparejar(List<EquipoSuizo> lista, Contexto ctx)
    {
        var usado = new bool[lista.Count];
        var parejas = new List<(EquipoSuizo A, EquipoSuizo B)>();

        return Buscar(lista, usado, parejas, ctx) ? parejas : null;
    }

    /// <summary>
    /// Backtracking: toma al primer equipo sin pareja y prueba con cada rival posible (de mejor a peor). Si el resto
    /// no se puede emparejar, deshace la pareja y prueba con el siguiente. Termina porque cada llamada tiene
    /// dos equipos menos que la anterior. Cuando la ronda queda completa, además se comprueba que el FUTURO siga
    /// siendo posible (MiradaHaciaAdelante); si no lo es, se sigue probando otra combinación.
    /// </summary>
    private static bool Buscar(
        List<EquipoSuizo> lista, bool[] usado, List<(EquipoSuizo A, EquipoSuizo B)> parejas, Contexto ctx)
    {
        int i = Array.IndexOf(usado, false);

        if (i < 0)
        {
            // Todos tienen pareja: la ronda es válida. ¿Y las que faltan?
            return ctx.Restantes == 0 || MiradaHaciaAdelante(parejas, ctx);
        }

        usado[i] = true;

        for (int j = i + 1; j < lista.Count; j++)
        {
            if (usado[j] || lista[i].Rivales.Contains(lista[j].IdEquipo))
            {
                continue; // ya está emparejado en esta ronda o ya se enfrentaron antes
            }

            if (++ctx.Pasos > LimitePasos)
            {
                usado[i] = false;
                return false;
            }

            usado[j] = true;
            parejas.Add((lista[i], lista[j]));

            if (Buscar(lista, usado, parejas, ctx))
            {
                return true;
            }

            parejas.RemoveAt(parejas.Count - 1);
            usado[j] = false;
        }

        usado[i] = false;
        return false;
    }

    // ------------------------------------------------------------------
    // Mirada hacia adelante
    // ------------------------------------------------------------------

    /// <summary>
    /// ¿Después de esta ronda se pueden armar "Restantes" rondas más sin repetir rival (sin mirar los resultados,
    /// que aún no se conocen)? Es decir: ¿existen esa cantidad de emparejamientos completos DISTINTOS entre los pares
    /// que todavía no se han enfrentado? Con número impar se agrega un equipo "fantasma": quien lo enfrenta, descansa.
    /// Si el presupuesto de cálculo se agota la respuesta es "sí": no se bloquea al organizador por no saber.
    /// </summary>
    private static bool MiradaHaciaAdelante(List<(EquipoSuizo A, EquipoSuizo B)> parejas, Contexto ctx)
    {
        if (ctx.VistaGastada >= PresupuestoTotal)
        {
            return true;
        }

        var equipos = ctx.Equipos;
        int n = equipos.Count;
        bool impar = n % 2 == 1;
        int m = impar ? n + 1 : n; // el fantasma ocupa la posición n

        var indice = new Dictionary<int, int>();
        for (int k = 0; k < n; k++)
        {
            indice[equipos[k].IdEquipo] = k;
        }

        var jugado = new bool[m, m];

        foreach (var e in equipos)
        {
            int a = indice[e.IdEquipo];

            foreach (var rival in e.Rivales)
            {
                if (indice.TryGetValue(rival, out int b))
                {
                    jugado[a, b] = true;
                    jugado[b, a] = true;
                }
            }

            if (impar && e.YaDescanso)
            {
                jugado[a, n] = true;
                jugado[n, a] = true;
            }
        }

        // La ronda que se está probando también cuenta como ya jugada.
        foreach (var (x, y) in parejas)
        {
            int a = indice[x.IdEquipo];
            int b = indice[y.IdEquipo];
            jugado[a, b] = true;
            jugado[b, a] = true;
        }

        if (impar && ctx.Descansa.HasValue)
        {
            int a = indice[ctx.Descansa.Value];
            jugado[a, n] = true;
            jugado[n, a] = true;
        }

        var verificador = new Verificador(jugado, m);
        bool posible = verificador.Ronda(ctx.Restantes);

        ctx.VistaGastada += PresupuestoChequeo - verificador.Presupuesto;

        return posible;
    }

    /// <summary>
    /// Busca k emparejamientos completos disjuntos entre los pares no jugados (backtracking). Dos ideas lo hacen rápido:
    /// siempre se empareja primero al equipo con MENOS rivales posibles, y como las rondas son intercambiables se exige
    /// que el rival del equipo 0 vaya creciendo de ronda en ronda (así no se repiten las mismas rondas en otro orden).
    /// </summary>
    private sealed class Verificador
    {
        private readonly bool[,] _jugado;
        private readonly int _n;
        private readonly List<int> _socio0 = new() { -1 }; // rival del equipo 0 en la ronda anterior

        public int Presupuesto { get; private set; } = PresupuestoChequeo;

        public Verificador(bool[,] jugado, int n)
        {
            _jugado = jugado;
            _n = n;
        }

        public bool Ronda(int k)
        {
            if (k == 0)
            {
                return true;
            }

            // Para armar k rondas cada equipo necesita al menos k rivales sin jugar.
            for (int i = 0; i < _n; i++)
            {
                int libres = 0;

                for (int j = 0; j < _n; j++)
                {
                    if (j != i && !_jugado[i, j])
                    {
                        libres++;
                    }
                }

                if (libres < k)
                {
                    return false;
                }
            }

            return Emparejar(new bool[_n], k);
        }

        private bool Emparejar(bool[] usado, int k)
        {
            // El equipo sin pareja con menos opciones va primero (si algo falla, falla pronto).
            int mejor = -1;
            int minimo = int.MaxValue;

            for (int i = 0; i < _n; i++)
            {
                if (usado[i])
                {
                    continue;
                }

                int opciones = 0;

                for (int j = 0; j < _n; j++)
                {
                    if (j != i && !usado[j] && !_jugado[i, j])
                    {
                        opciones++;
                    }
                }

                if (opciones < minimo)
                {
                    minimo = opciones;
                    mejor = i;
                }
            }

            if (mejor == -1)
            {
                return Ronda(k - 1); // ronda completa: faltan k-1
            }

            if (minimo == 0)
            {
                return false;
            }

            if (--Presupuesto <= 0)
            {
                return true; // no se pudo decidir: no se bloquea
            }

            int a = mejor;
            usado[a] = true;

            for (int b = 0; b < _n; b++)
            {
                if (usado[b] || _jugado[a, b])
                {
                    continue;
                }

                int previo = _socio0[^1];

                if ((a == 0 && b <= previo) || (b == 0 && a <= previo))
                {
                    continue; // rompe la simetría entre rondas
                }

                usado[b] = true;
                _jugado[a, b] = true;
                _jugado[b, a] = true;

                bool toca0 = a == 0 || b == 0;

                if (toca0)
                {
                    _socio0.Add(a == 0 ? b : a);
                }

                bool correcto = Emparejar(usado, k);

                if (toca0)
                {
                    _socio0.RemoveAt(_socio0.Count - 1);
                }

                _jugado[a, b] = false;
                _jugado[b, a] = false;
                usado[b] = false;

                if (correcto)
                {
                    usado[a] = false;
                    return true;
                }
            }

            usado[a] = false;
            return false;
        }
    }

    /// <summary>
    /// Decide quién es local: el que tenga menos partidos de local que de visitante. Si están igual, el mejor
    /// clasificado (el primero de la pareja). El descanso va al final de la ronda.
    /// </summary>
    private static List<EmparejamientoLiga> ConvertirAPartidos(
        List<(EquipoSuizo A, EquipoSuizo B)> parejas, int? idDescansa)
    {
        var partidos = new List<EmparejamientoLiga>();

        foreach (var (a, b) in parejas)
        {
            int balanceA = a.Locales - a.Visitantes;
            int balanceB = b.Locales - b.Visitantes;

            partidos.Add(balanceA <= balanceB
                ? new EmparejamientoLiga(a.IdEquipo, b.IdEquipo)
                : new EmparejamientoLiga(b.IdEquipo, a.IdEquipo));
        }

        if (idDescansa.HasValue)
        {
            partidos.Add(new EmparejamientoLiga(idDescansa.Value, null));
        }

        return partidos;
    }

    // ------------------------------------------------------------------
    // Construcción de la ronda (en memoria, sin guardar)
    // ------------------------------------------------------------------

    /// <summary>
    /// Arma una Ronda con sus partidos. La usan ServicioCalendario (ronda 1) y ServicioSuizo (las siguientes).
    /// Un descanso nace Finalizado y sin marcador, como en la Liga (así lo exige el modelo de datos).
    /// </summary>
    public static Ronda CrearRonda(int numero, IEnumerable<EmparejamientoLiga> partidos)
    {
        var ronda = new Ronda { Numero = numero, Nombre = ReglasSuizo.NombreRonda(numero) };

        foreach (var emparejamiento in partidos)
        {
            ronda.Partidos.Add(new Partido
            {
                IdLocal = emparejamiento.IdLocal,
                IdVisitante = emparejamiento.IdVisitante,
                Estado = emparejamiento.IdVisitante is null ? EstadoPartido.Finalizado : EstadoPartido.Programado
            });
        }

        return ronda;
    }
}
