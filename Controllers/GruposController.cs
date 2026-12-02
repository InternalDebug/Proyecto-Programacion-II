using FairPlay.Services;
using FairPlay.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FairPlay.Controllers;

/// <summary>
/// Fase de grupos de Grupos + Copa (entrega D): cierre (con vista previa) y reapertura.
/// Controlador "delgado": llama al servicio y traduce el resultado a una respuesta HTTP.
///
/// Rutas (todas exigen sesión; el servicio además exige ser el organizador):
///   GET  /Torneos/{código}/Grupos/Cierre    -> Vista previa: clasificados y cruces
///   POST /Torneos/{código}/Grupos/Cerrar    -> Cierra los grupos y crea la eliminatoria
///   POST /Torneos/{código}/Grupos/Reabrir   -> Borra la eliminatoria y reabre los grupos
/// </summary>
[Authorize]
public class GruposController : ControladorBase
{
    private readonly IServicioGrupos _grupos;

    public GruposController(IServicioGrupos grupos)
    {
        _grupos = grupos;
    }

    // GET: /Torneos/ABCD2345/Grupos/Cierre
    [HttpGet("Torneos/{codigoTorneo}/Grupos/Cierre")]
    public async Task<IActionResult> Cierre(string codigoTorneo)
    {
        var resultado = await _grupos.PrepararCierreAsync(IdUsuarioActual, codigoTorneo);

        var error = RespuestaDeError(resultado);
        if (error is not null)
        {
            return error;
        }

        if (!resultado.Exito) // Invalido: faltan partidos, ya está cerrada...
        {
            TempData["Error"] = resultado.Mensaje;
            return VolverAlTorneo(codigoTorneo);
        }

        var vista = resultado.Valor!;

        return View(new CierreGruposViewModel
        {
            Torneo = vista.Torneo,
            Clasificados = vista.Clasificados.ToList(),
            NombreRonda = vista.NombreRonda,
            Cruces = vista.Cruces.ToList(),
            Firma = vista.Firma
        });
    }

    // POST: /Torneos/ABCD2345/Grupos/Cerrar
    [HttpPost("Torneos/{codigoTorneo}/Grupos/Cerrar")]
    [ValidateAntiForgeryToken] // rechaza formularios que no vengan de nuestra propia página (CSRF)
    public async Task<IActionResult> Cerrar(string codigoTorneo, bool idaYVuelta, string? firma)
    {
        var resultado = await _grupos.CerrarAsync(IdUsuarioActual, codigoTorneo, idaYVuelta, firma);

        var error = RespuestaDeError(resultado);
        if (error is not null)
        {
            return error;
        }

        if (!resultado.Exito)
        {
            TempData["Error"] = resultado.Mensaje;

            // La vista previa se vuelve a calcular; si ya no se puede cerrar, ella redirige al torneo.
            return RedirectToAction(nameof(Cierre), new { codigoTorneo });
        }

        var resumen = resultado.Valor!;

        var mensaje = $"Fase de grupos cerrada. La eliminatoria empieza en: {resumen.RondaInicial} "
                    + $"({resumen.Partidos} partido(s) creados).";

        if (resumen.PasanDirecto > 0)
        {
            mensaje += $" {resumen.PasanDirecto} equipo(s) pasan directo a la siguiente ronda.";
        }

        TempData["Mensaje"] = mensaje;
        return RedirectToAction("Llave", "Eliminatoria", new { codigoTorneo = resumen.Torneo.Codigo });
    }

    // POST: /Torneos/ABCD2345/Grupos/Reabrir
    [HttpPost("Torneos/{codigoTorneo}/Grupos/Reabrir")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reabrir(string codigoTorneo)
    {
        var resultado = await _grupos.ReabrirAsync(IdUsuarioActual, codigoTorneo);

        var error = RespuestaDeError(resultado);
        if (error is not null)
        {
            return error;
        }

        if (!resultado.Exito)
        {
            TempData["Error"] = resultado.Mensaje;
        }
        else
        {
            TempData["Mensaje"] = "Se borró la eliminatoria y la fase de grupos está abierta otra vez: "
                                + "ya puedes corregir sus partidos.";
        }

        return VolverAlTorneo(codigoTorneo);
    }

    /// <summary>En TorneosController el parámetro de la ruta se llama "id" (y contiene el código).</summary>
    private IActionResult VolverAlTorneo(string codigoTorneo) =>
        RedirectToAction("Details", "Torneos", new { id = codigoTorneo });
}
