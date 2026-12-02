using FairPlay.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FairPlay.Controllers;

/// <summary>
/// Cierre y reapertura de un torneo (Paso 7). Los botones están en el detalle del torneo.
///
/// Rutas (las dos exigen sesión; el servicio además exige ser el organizador):
///   POST /Torneos/{código}/Cerrar   -> Finaliza la Liga o el Sistema Suizo
///   POST /Torneos/{código}/Reabrir  -> La devuelve a En curso
/// </summary>
[Authorize]
public class CierreController : ControladorBase
{
    private readonly IServicioCierre _cierre;

    public CierreController(IServicioCierre cierre)
    {
        _cierre = cierre;
    }

    // POST: /Torneos/ABCD2345/Cerrar
    [HttpPost("Torneos/{codigoTorneo}/Cerrar")]
    [ValidateAntiForgeryToken] // rechaza formularios que no vengan de nuestra propia página (CSRF)
    public async Task<IActionResult> Cerrar(string codigoTorneo)
    {
        var resultado = await _cierre.CerrarAsync(IdUsuarioActual, codigoTorneo);

        var error = RespuestaDeError(resultado);
        if (error is not null)
        {
            return error;
        }

        if (!resultado.Exito) // Invalido: hay partidos pendientes, el torneo no está En curso...
        {
            TempData["Error"] = resultado.Mensaje;
        }
        else
        {
            var resumen = resultado.Valor!;

            TempData["Mensaje"] = resumen.NombreCampeon is null
                ? "El torneo finalizó."
                : $"El torneo finalizó. Campeón: {resumen.NombreCampeon}.";
        }

        return VolverAlTorneo(codigoTorneo);
    }

    // POST: /Torneos/ABCD2345/Reabrir
    [HttpPost("Torneos/{codigoTorneo}/Reabrir")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reabrir(string codigoTorneo)
    {
        var resultado = await _cierre.ReabrirAsync(IdUsuarioActual, codigoTorneo);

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
            TempData["Mensaje"] = "El torneo volvió a estar En curso: ya puedes reabrir y corregir sus partidos.";
        }

        return VolverAlTorneo(codigoTorneo);
    }

    /// <summary>En TorneosController el parámetro de la ruta se llama "id" (y contiene el código).</summary>
    private IActionResult VolverAlTorneo(string codigoTorneo) =>
        RedirectToAction("Details", "Torneos", new { id = codigoTorneo });
}
