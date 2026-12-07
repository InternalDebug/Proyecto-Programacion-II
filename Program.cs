using FairPlay.Data;
using FairPlay.Models;
using FairPlay.Seguridad;
using FairPlay.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews(opciones =>
{
    // NUEVO (Paso 8, P8-1): protección CSRF GLOBAL. Todo POST (y PUT/DELETE) exige el token antifalsificación
    // aunque a la acción se le olvide [ValidateAntiForgeryToken]. Hoy las 31 acciones POST ya lo tienen,
    // así que esto no cambia nada visible: es una red de seguridad para las acciones que se agreguen después.
    // Los GET no se validan (por eso se llama "Auto").
    opciones.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});

// NUEVO (Paso 8, P8-1): límite de intentos por IP para iniciar sesión y registrarse (ver Seguridad/LimitadorAcceso.cs).
builder.Services.AddLimitadorAcceso(builder.Configuration);

// --- Base de datos (SQLite + EF Core) ---
// Ajusta "FairPlay" si tu cadena de conexión tiene otro nombre en appsettings.json
var cadenaConexion = builder.Configuration.GetConnectionString("FairPlay")
    ?? throw new InvalidOperationException("Falta la cadena de conexión 'FairPlay' en appsettings.json.");
builder.Services.AddDbContext<FairPlayContext>(o => o.UseSqlite(cadenaConexion));

// --- Servicios de la aplicación ---
builder.Services.AddSingleton<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();
builder.Services.AddScoped<IServicioCuentas, ServicioCuentas>();

// --- Verificación de correo y "Olvidé mi contraseña" (Paso 8, P8-4) ---
// El envío de correo se elige UNA vez al arrancar:
//  - Con credenciales en la sección "Correo" (Correo:Usuario y Correo:Password, guardadas con User Secrets): SMTP real (Gmail) con MailKit.
//  - Sin credenciales: MODO DESARROLLO, el correo (con su código) se escribe en la consola y no se envía nada.
// Si cambias los secretos, reinicia la aplicación (esto se lee solo al arrancar).
builder.Services.Configure<OpcionesCorreo>(builder.Configuration.GetSection(OpcionesCorreo.Seccion));

var opcionesCorreo = builder.Configuration.GetSection(OpcionesCorreo.Seccion).Get<OpcionesCorreo>() ?? new OpcionesCorreo();

if (opcionesCorreo.EstaConfigurado)
{
    builder.Services.AddSingleton<IServicioCorreo, ServicioCorreoSmtp>();
}
else
{
    builder.Services.AddSingleton<IServicioCorreo, ServicioCorreoConsola>();
}

builder.Services.AddScoped<IServicioVerificacion, ServicioVerificacion>();

// --- Servicio de gestion de torneos ---
builder.Services.AddScoped<IServicioTorneos, ServicioTorneos>();

// --- Equipos, jugadores y escudos (Paso 3) ---
builder.Services.AddScoped<IServicioEquipos, ServicioEquipos>();
builder.Services.AddScoped<IServicioJugadores, ServicioJugadores>();
builder.Services.AddSingleton<IAlmacenEscudos, AlmacenEscudos>();

// --- Partidos, árbitro y cambios de estado (Paso 4) ---
builder.Services.AddScoped<IServicioPartidos, ServicioPartidos>();

// --- Eventos del partido: goles y tarjetas (Paso 5) ---
builder.Services.AddScoped<IServicioEventos, ServicioEventos>();

// --- Calendario: iniciar el torneo, generar la Liga o la Copa y editar jornadas (Paso 6) ---
builder.Services.AddScoped<IServicioCalendario, ServicioCalendario>();

// --- Eliminatoria: llave, penales y avance de ganadores (Paso 6, entrega C) ---
// Lo usan también ServicioPartidos y ServicioEventos, así que debe estar registrado.
builder.Services.AddScoped<IServicioEliminatoria, ServicioEliminatoria>();

// --- Posiciones, goleadores, disciplina y cierre del torneo (Paso 7) ---
builder.Services.AddScoped<IServicioPosiciones, ServicioPosiciones>();
builder.Services.AddScoped<IServicioCierre, ServicioCierre>();

// --- Fase de grupos del formato Grupos + Copa (entrega D) ---
builder.Services.AddScoped<IServicioGrupos, ServicioGrupos>();

// --- Entrega E: Sistema Suizo (generar rondas, deshacer, acortar) ---
builder.Services.AddScoped<IServicioSuizo, ServicioSuizo>();

// --- Autenticación por cookies ---
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Cuenta/Login";              // a dónde mandar a quien no inició sesión
        o.AccessDeniedPath = "/Cuenta/AccesoDenegado";
        o.Cookie.Name = "FairPlay.Auth";
        o.Cookie.HttpOnly = true;                   // JavaScript no puede leer la cookie
        // NUEVO (Paso 8): SameSite=Lax => el navegador no envía la cookie en peticiones POST que vengan
        // de OTRO sitio (segunda barrera contra CSRF, además del token antifalsificación).
        o.Cookie.SameSite = SameSiteMode.Lax;
        // SameAsRequest => con HTTPS la cookie lleva el atributo Secure (solo viaja cifrada); con
        // http://localhost:5182 sigue funcionando. Se usa SameAsRequest y no Always porque con "Always"
        // el inicio de sesión dejaría de funcionar en el perfil http de desarrollo.
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        o.ExpireTimeSpan = TimeSpan.FromHours(8);
        o.SlidingExpiration = true;                 // se renueva mientras uses el sitio
    });

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// NUEVO (Paso 8, P8-1): páginas amigables para los errores HTTP sin cuerpo (404 no encontrado, 400 formulario
// caducado, 429 demasiados intentos...). Re-ejecuta /Home/Error?codigo=404 conservando el código HTTP real.
// Debe ir ANTES de las líneas que pueden producir esos errores (rate limiter, archivos, controladores).
app.UseStatusCodePagesWithReExecute("/Home/Error", "?codigo={0}");

app.UseHttpsRedirection();

// NUEVO (Paso 8, P8-1): cabeceras de seguridad en todas las respuestas (ver Seguridad/CabecerasSeguridad.cs).
app.UseCabecerasSeguridad();

// NUEVO (Paso 3): sirve los archivos de wwwroot que se agregan MIENTRAS la app corre (los escudos subidos).
// MapStaticAssets (más abajo) solo conoce los archivos que existían al compilar, así que sin esta línea
// los escudos se guardarían bien pero el navegador no podría mostrarlos (error 404).
app.UseStaticFiles();

app.UseRouting();

// NUEVO (Paso 8, P8-1): debe ir DESPUÉS de UseRouting (necesita saber a qué acción va la petición para
// aplicar el atributo [EnableRateLimiting]) y antes de la autenticación.
app.UseRateLimiter();

app.UseAuthentication();   // NUEVO: debe ir ANTES de UseAuthorization
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();