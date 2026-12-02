using FairPlay.Services;
using FairPlay.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FairPlay.Controllers;

/// <summary>
/// Sistema Suizo después de iniciar el torneo (entrega E): generar la siguiente ronda (con vista previa),
/// deshacer la última y terminar antes de tiempo si ya no hay rivales sin repetir.
/// La ronda 1 se crea al iniciar el torneo (CalendarioController). Controlador "delgado".
///
/// Rutas (todas exigen sesión; el servicio además exige ser el organizador):
///   GET  /Torneos/{código}/Suizo/Siguiente   -> Vista previa de los emparejamientos de la siguiente ronda
///   POST /Torneos/{código}/Suizo/Generar     -> Guarda la ronda (con la firma de la vista previa)
///   POST /Torneos/{código}/Suizo/Deshacer    -> Borra la última ronda (si no tiene actividad)
///   POST /Torneos/{código}/Suizo/Acortar     -> Termina con las rondas jugadas (sin rivales posibles)
/// </summary>
[Authorize]
public class SuizoController : ControladorBase
{
    private readonly IServicioSuizo _suizo;

    public SuizoController(IServicioSuizo suizo)
    {
        _suizo = suizo;
    }

    // GET: /Torneos/ABCD2345/Suizo/Siguiente
    [HttpGet("Torneos/{codigoTorneo}/Suizo/Siguiente")]
    public async Task<IActionResult> Siguiente(string codigoTorneo)
    {
        var resultado = await _suizo.PrepararSiguienteRondaAsync(IdUsuarioActual, codigoTorneo);

        var error = RespuestaDeError(resultado);
        if (error is not null)
        {
            return error;
        }

        if (!resultado.Exito) // Invalido: faltan partidos por finalizar, ya están todas las rondas, sin rivales...
        {
            TempData["Error"] = resultado.Mensaje;
            return VolverAlTorneo(codigoTorneo);
        }

        var vista = resultado.Valor!;

        return View(new SiguienteRondaViewModel
        {
            Torneo = vista.Torneo,
            NumeroRonda = vista.NumeroRonda,
            TotalRondas = vista.TotalRondas,
            Partidos = vista.Partidos.ToList(),
            Firma = vista.Firma
        });
    }

    // POST: /Torneos/ABCD2345/Suizo/Generar
    [HttpPost("Torneos/{codigoTorneo}/Suizo/Generar")]
    [ValidateAntiForgeryToken] // rechaza formularios que no vengan de nuestra propia página (CSRF)
    public async Task<IActionResult> Generar(string codigoTorneo, string? firma)
    {
        var resultado = await _suizo.GenerarSiguienteRondaAsync(IdUsuarioActual, codigoTorneo, firma);

        var error = RespuestaDeError(resultado);
        if (error is not null)
        {
            return error;
        }

        if (!resultado.Exito)
        {
            TempData["Error"] = resultado.Mensaje;

            // La vista previa se vuelve a calcular; si ya no se puede generar, ella redirige al torneo.
            return RedirectToAction(nameof(Siguiente), new { codigoTorneo });
        }

        var resumen = resultado.Valor!;

        var mensaje = $"Ronda {resumen.NumeroRonda} de {resumen.TotalRondas} generada: {resumen.Partidos} partido(s).";

        if (resumen.Descansa is not null)
        {
            mensaje += $" Descansa {resumen.Descansa} (cuenta como victoria 0-0).";
        }

        TempData["Mensaje"] = mensaje;
        return RedirectToAction("Index", "Calendario", new { codigoTorneo });
    }

    // POST: /Torneos/ABCD2345/Suizo/Deshacer
    [HttpPost("Torneos/{codigoTorneo}/Suizo/Deshacer")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Deshacer(string codigoTorneo)
    {
        var resultado = await _suizo.DeshacerUltimaRondaAsync(IdUsuarioActual, codigoTorneo);

        var error = RespuestaDeError(resultado);
        if (error is not null)
        {
            return error;
        }

        TempData[resultado.Exito ? "Mensaje" : "Error"] = resultado.Exito
            ? "Se deshizo la última ronda. Ya puedes corregir los resultados de la ronda anterior y generarla otra vez."
            : resultado.Mensaje;

        return VolverAlTorneo(codigoTorneo);
    }

    // POST: /Torneos/ABCD2345/Suizo/Acortar
    [HttpPost("Torneos/{codigoTorneo}/Suizo/Acortar")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Acortar(string codigoTorneo)
    {
        var resultado = await _suizo.AcortarAsync(IdUsuarioActual, codigoTorneo);

        var error = RespuestaDeError(resultado);
        if (error is not null)
        {
            return error;
        }

        TempData[resultado.Exito ? "Mensaje" : "Error"] = resultado.Exito
            ? "El torneo se acortó a las rondas ya jugadas. Cuando todos los partidos estén finalizados, podrás finalizarlo."
            : resultado.Mensaje;

        return VolverAlTorneo(codigoTorneo);
    }

    /// <summary>Vuelve a la página del torneo (el "id" de esa ruta es el código).</summary>
    private IActionResult VolverAlTorneo(string codigoTorneo) =>
        RedirectToAction("Details", "Torneos", new { id = codigoTorneo });
}
