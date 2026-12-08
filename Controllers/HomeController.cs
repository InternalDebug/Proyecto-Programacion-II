using System.Diagnostics;
using FairPlay.Models;
using FairPlay.Seguridad;
using FairPlay.Services;
using FairPlay.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace FairPlay.Controllers;

public class HomeController : Controller
{
    /// <summary>
    /// NUEVO (Paso 8): únicos códigos que tienen texto propio. Cualquier otro valor que alguien escriba en la
    /// dirección (/Home/Error?codigo=lo-que-sea) se trata como un error genérico (500): así la página nunca
    /// muestra datos que vengan de la dirección.
    /// </summary>
    private static readonly int[] CodigosConPagina = { 400, 403, 404, 429 };

    private readonly IServicioTorneos _torneos;
    private readonly IServicioPartidos _partidos;

    public HomeController(IServicioTorneos torneos, IServicioPartidos partidos)
    {
        _torneos = torneos;
        _partidos = partidos;
    }

    /// <summary>
    /// Inicio (REDISEÑO, Bloque 2). Dos pantallas según haya sesión o no:
    ///   - Sin sesión: la presentación pública de FairPlay (Views/Home/Index.cshtml). No consulta nada.
    ///   - Con sesión: un panel personal (Views/Home/Panel.cshtml) con los torneos del usuario y los
    ///     partidos que le toca arbitrar. Reutiliza servicios que ya existen; no agrega consultas nuevas.
    /// </summary>
    public async Task<IActionResult> Index()
    {
        var idUsuario = User.ObtenerIdUsuario();

        if (idUsuario is null)
        {
            return View();
        }

        var torneos = await _torneos.ObtenerDeOrganizadorAsync(idUsuario.Value);
        var arbitrados = await _partidos.ListarArbitradosAsync(idUsuario.Value);

        return View("Panel", HomePanelViewModel.Crear(User.Identity?.Name, torneos, arbitrados));
    }

    public IActionResult Privacy()
    {
        return View();
    }

    /// <summary>
    /// NUEVO (Paso 8, P8-3). Página "Ayuda y Soporte": preguntas frecuentes por rol y correo de contacto.
    /// Es PÚBLICA (sin [Authorize]): cualquiera puede leerla, tenga o no sesión iniciada.
    /// Ruta: /Ayuda (ruta por atributo; los enlaces la generan con asp-controller="Home" asp-action="Ayuda").
    /// </summary>
    [HttpGet("/Ayuda")]
    public IActionResult Ayuda()
    {
        return View();
    }

    /// <summary>
    /// Página de error. La llaman dos mecanismos de Program.cs:
    ///   - UseExceptionHandler("/Home/Error")                       -> excepciones no controladas (500), sin parámetro.
    ///   - UseStatusCodePagesWithReExecute("/Home/Error", "?codigo={0}") -> 400, 403, 404, 429... con su código.
    /// En ambos casos el código HTTP de la respuesta ya está puesto; aquí solo elegimos qué texto mostrar.
    /// </summary>
    // IgnoreAntiforgeryToken: si el error ocurrió en un POST, la petición se re-ejecuta con el mismo método POST
    // hacia esta acción; sin este atributo el filtro global de CSRF intentaría validar el token otra vez
    // y podría producir un segundo error encima del primero.
    [IgnoreAntiforgeryToken]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error(int? codigo = null)
    {
        int codigoMostrado = codigo is int c && CodigosConPagina.Contains(c) ? c : 500;

        // Lo deja el limitador de intentos (LimitadorAcceso.OnRejected) cuando responde 429.
        int? espera = HttpContext.Items[LimitadorAcceso.ClaveEspera] as int?;

        return View(new ErrorViewModel
        {
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier,
            Codigo = codigoMostrado,
            EsperaSegundos = espera
        });
    }
}
