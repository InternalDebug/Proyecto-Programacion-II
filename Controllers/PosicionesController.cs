using FairPlay.Services;
using FairPlay.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FairPlay.Controllers;

/// <summary>
/// Estadísticas de un torneo (Paso 7). Controlador "delgado": llama al servicio y muestra la vista.
///
/// Rutas (el torneo se identifica por su CÓDIGO). Las tres son PÚBLICAS:
///   GET /Torneos/{código}/Posiciones  -> Tabla de posiciones y campeón
///   GET /Torneos/{código}/Goleadores  -> Goleadores
///   GET /Torneos/{código}/Disciplina  -> Tarjetas por equipo y por jugador
/// </summary>
[AllowAnonymous] // conocer el código del torneo es la "llave" para verlas, igual que los partidos y la llave
public class PosicionesController : ControladorBase
{
    private readonly IServicioPosiciones _posiciones;

    public PosicionesController(IServicioPosiciones posiciones)
    {
        _posiciones = posiciones;
    }

    // GET: /Torneos/ABCD2345/Posiciones
    [HttpGet("Torneos/{codigoTorneo}/Posiciones")]
    public async Task<IActionResult> Index(string codigoTorneo)
    {
        var resultado = await _posiciones.ObtenerPosicionesAsync(codigoTorneo);

        var error = RespuestaDeError(resultado);
        if (error is not null)
        {
            return error;
        }

        var datos = resultado.Valor!;

        return View(new PosicionesViewModel
        {
            Torneo = datos.Torneo,
            Tablas = datos.Tablas.ToList(),
            Campeon = datos.Campeon
        });
    }

    // GET: /Torneos/ABCD2345/Goleadores
    [HttpGet("Torneos/{codigoTorneo}/Goleadores")]
    public async Task<IActionResult> Goleadores(string codigoTorneo)
    {
        var resultado = await _posiciones.ObtenerGoleadoresAsync(codigoTorneo);

        var error = RespuestaDeError(resultado);
        if (error is not null)
        {
            return error;
        }

        var datos = resultado.Valor!;

        return View(new GoleadoresViewModel
        {
            Torneo = datos.Torneo,
            Filas = datos.Filas.ToList()
        });
    }

    // GET: /Torneos/ABCD2345/Disciplina
    [HttpGet("Torneos/{codigoTorneo}/Disciplina")]
    public async Task<IActionResult> Disciplina(string codigoTorneo)
    {
        var resultado = await _posiciones.ObtenerDisciplinaAsync(codigoTorneo);

        var error = RespuestaDeError(resultado);
        if (error is not null)
        {
            return error;
        }

        var datos = resultado.Valor!;

        return View(new DisciplinaViewModel
        {
            Torneo = datos.Torneo,
            Equipos = datos.Equipos.ToList(),
            Jugadores = datos.Jugadores.ToList()
        });
    }
}
