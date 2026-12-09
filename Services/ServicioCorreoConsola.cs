namespace FairPlay.Services;

/// <summary>
/// NUEVO (Paso 8, P8-4). MODO DESARROLLO: en vez de enviar el correo, lo escribe en la consola donde corre la
/// aplicación (la ventana de "dotnet run"). Copia el código de ahí y escríbelo en la página.
///
/// Se usa solo cuando no hay credenciales de correo configuradas (ver OpcionesCorreo y Program.cs).
/// OJO: en un servidor real esto dejaría los códigos en los registros; ahí hay que configurar el SMTP.
/// </summary>
public class ServicioCorreoConsola : IServicioCorreo
{
    private readonly ILogger<ServicioCorreoConsola> _logger;

    public ServicioCorreoConsola(ILogger<ServicioCorreoConsola> logger)
    {
        _logger = logger;
    }

    // En consola solo se escribe la versión de texto plano (el HTML no se lee bien en una terminal).
    public Task<bool> EnviarAsync(string destinatario, string asunto, string cuerpoTexto, string? cuerpoHtml = null)
    {
        // Un solo argumento: así la plantilla del log no depende del orden ni de repetir nombres.
        var texto = string.Join(Environment.NewLine,
            "[MODO DESARROLLO: correo NO enviado; no hay credenciales en 'Correo:Usuario' y 'Correo:Password']",
            $"Para: {destinatario}",
            $"Asunto: {asunto}",
            cuerpoTexto);

        _logger.LogWarning("{Correo}", texto);

        return Task.FromResult(true);
    }
}
