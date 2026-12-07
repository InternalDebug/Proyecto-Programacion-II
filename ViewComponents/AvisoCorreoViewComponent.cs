using FairPlay.Seguridad;
using FairPlay.Services;
using Microsoft.AspNetCore.Mvc;

namespace FairPlay.ViewComponents;

/// <summary>
/// NUEVO (Paso 8, P8-4). Aviso "Verifica tu correo" que aparece en TODAS las páginas mientras el usuario con sesión
/// iniciada no haya verificado su correo. No dibuja nada si no hay sesión, si el correo ya está verificado o si la
/// persona ya está en la página "Verificar correo" (ahí el aviso sobra).
///
/// Se usa en Views/Shared/_Layout.cshtml con:  @await Component.InvokeAsync("AvisoCorreo")
/// Igual que SolicitudesNav y PartidosNav, consulta la BD en cada página (una consulta por clave primaria, barata).
/// Se consulta la BD y no la cookie para que el aviso desaparezca en cuanto se verifica, sin volver a iniciar sesión.
/// </summary>
public class AvisoCorreoViewComponent : ViewComponent
{
    private readonly IServicioCuentas _cuentas;

    public AvisoCorreoViewComponent(IServicioCuentas cuentas)
    {
        _cuentas = cuentas;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var idUsuario = UserClaimsPrincipal.ObtenerIdUsuario();

        // Visitante sin sesión: no se dibuja nada.
        if (idUsuario is null)
        {
            return Content(string.Empty);
        }

        // Ya está en la página de verificación: no se repite el aviso.
        var accion = ViewContext.RouteData.Values["action"]?.ToString();
        var controlador = ViewContext.RouteData.Values["controller"]?.ToString();

        if (controlador == "Cuenta" && accion == "VerificarCorreo")
        {
            return Content(string.Empty);
        }

        var usuario = await _cuentas.ObtenerPorIdAsync(idUsuario.Value);

        if (usuario is null || usuario.EmailVerificado)
        {
            return Content(string.Empty);
        }

        return View(); // Views/Shared/Components/AvisoCorreo/Default.cshtml (no necesita modelo)
    }
}
