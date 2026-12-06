namespace FairPlay.Seguridad;

/// <summary>
/// NUEVO (Paso 8, P8-1). Agrega a TODAS las respuestas unas cabeceras HTTP que le piden al navegador
/// que sea más estricto. No cambian cómo funciona el sitio; solo cierran puertas habituales de ataque:
///
///   X-Content-Type-Options: nosniff
///        El navegador no "adivina" el tipo de un archivo. Evita que un archivo subido (por ejemplo un
///        escudo) sea tratado como script si alguien lo disfraza.
///   X-Frame-Options: DENY
///        Nadie puede incrustar FairPlay dentro de un iframe de otro sitio (ataque "clickjacking":
///        engañar al usuario para que haga clic en un botón de FairPlay escondido bajo otra página).
///   Referrer-Policy: strict-origin-when-cross-origin
///        Al ir a otro sitio solo se le informa de dónde vienes (el dominio), no la dirección completa.
///        Importa porque nuestras direcciones llevan el código del torneo (/Torneos/AB12CD34/...)
///        y ese código es lo que hace "privado" a un torneo.
///   Permissions-Policy
///        Desactiva cámara, micrófono y geolocalización, que FairPlay no usa.
///
/// NO se añade Content-Security-Policy (CSP) a propósito: es más potente, pero puede romper vistas
/// con scripts o estilos en línea. Se podría agregar en el Paso 9, al terminar las vistas.
/// </summary>
public static class CabecerasSeguridad
{
    /// <summary>Se usa en Program.cs: app.UseCabecerasSeguridad();</summary>
    public static IApplicationBuilder UseCabecerasSeguridad(this IApplicationBuilder app)
    {
        return app.Use(async (contexto, siguiente) =>
        {
            // Se asignan (no se "agregan") para que, si la petición se vuelve a ejecutar
            // (páginas de error), el valor no quede duplicado.
            var cabeceras = contexto.Response.Headers;
            cabeceras["X-Content-Type-Options"] = "nosniff";
            cabeceras["X-Frame-Options"] = "DENY";
            cabeceras["Referrer-Policy"] = "strict-origin-when-cross-origin";
            cabeceras["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

            await siguiente();
        });
    }
}
