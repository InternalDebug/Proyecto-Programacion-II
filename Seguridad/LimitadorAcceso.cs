using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace FairPlay.Seguridad;

/// <summary>
/// NUEVO (Paso 8, P8-1). Limitador de intentos para las acciones de acceso (iniciar sesión y registrarse).
///
/// ¿Para qué? Sin límite, un programa puede probar miles de contraseñas por minuto contra una cuenta
/// ("fuerza bruta") o crear cuentas falsas en masa. Con el límite, cada dirección IP puede enviar como
/// máximo N formularios de acceso por minuto; el siguiente recibe la página "Demasiados intentos"
/// (código HTTP 429) hasta que pase el minuto.
///
/// Cómo funciona (ventana fija): se cuentan las peticiones de cada IP dentro de un minuto. Al llegar al
/// límite se rechaza el resto; cuando termina el minuto el contador vuelve a cero. Todo se guarda en
/// memoria, sin tocar la base de datos (si reinicias la aplicación, los contadores se reinician).
///
/// Se aplica con el atributo [EnableRateLimiting(LimitadorAcceso.Politica)] en las acciones POST de
/// CuentaController. Las acciones sin el atributo no tienen ningún límite.
/// </summary>
public static class LimitadorAcceso
{
    /// <summary>Nombre de la política; es el que se escribe en el atributo [EnableRateLimiting].</summary>
    public const string Politica = "acceso";

    /// <summary>Intentos por minuto y por IP si appsettings.json no dice otra cosa.</summary>
    public const int IntentosPorDefecto = 5;

    /// <summary>
    /// Clave con la que guardamos en HttpContext.Items cuántos segundos faltan para poder reintentar,
    /// para que la página de error pueda mostrarlo (HomeController.Error la lee).
    /// </summary>
    public const string ClaveEspera = "FairPlay.EsperaSegundos";

    /// <summary>
    /// Se usa en Program.cs: builder.Services.AddLimitadorAcceso(builder.Configuration);
    /// El límite se puede cambiar SIN recompilar agregando a appsettings.json:
    ///   "Seguridad": { "IntentosAccesoPorMinuto": 10 }
    /// </summary>
    public static IServiceCollection AddLimitadorAcceso(this IServiceCollection servicios, IConfiguration configuracion)
    {
        int limite = configuracion.GetValue("Seguridad:IntentosAccesoPorMinuto", IntentosPorDefecto);
        if (limite < 1)
        {
            limite = IntentosPorDefecto; // un valor absurdo (0 o negativo) bloquearía a todo el mundo
        }

        servicios.AddRateLimiter(opciones =>
        {
            // Cada IP tiene su propio contador (la "partición").
            opciones.AddPolicy(Politica, contexto =>
            {
                string ip = contexto.Connection.RemoteIpAddress?.ToString() ?? "ip-desconocida";

                return RateLimitPartition.GetFixedWindowLimiter(ip, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limite,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,            // no hacer cola: si se pasó del límite, se rechaza
                    AutoReplenishment = true   // el contador se reinicia solo al terminar la ventana
                });
            });

            // Qué pasa cuando se rechaza una petición.
            opciones.OnRejected = (rechazo, _) =>
            {
                var http = rechazo.HttpContext;
                http.Response.StatusCode = StatusCodes.Status429TooManyRequests;

                if (rechazo.Lease.TryGetMetadata(MetadataName.RetryAfter, out var espera))
                {
                    int segundos = (int)Math.Ceiling(espera.TotalSeconds);
                    http.Response.Headers.RetryAfter = segundos.ToString(CultureInfo.InvariantCulture);
                    http.Items[ClaveEspera] = segundos;
                }

                // Queda en el registro (consola) para poder ver si alguien está insistiendo.
                var registro = http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("FairPlay.LimitadorAcceso");
                registro.LogWarning("Límite de accesos superado por la IP {Ip} en {Ruta}.",
                    http.Connection.RemoteIpAddress, http.Request.Path);

                // No escribimos cuerpo: la página amigable la pone UseStatusCodePagesWithReExecute.
                return ValueTask.CompletedTask;
            };
        });

        return servicios;
    }
}
