using Libreria.Servicio.Ventas.Application.Ports.Secondary;
using Libreria.Servicio.Ventas.Application.Factories;
using Libreria.Servicio.Ventas.Application.Facades;
using Libreria.Servicio.Ventas.Application.Manejadores;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria.Eventos;
using Libreria.Servicio.Ventas.Application.Ports.Primary;
using Libreria.Servicio.Ventas.Application.UseCases.Ventas;
using Libreria.Servicio.Ventas.Controllers.Comun;
using Libreria.Servicio.Ventas.Infrastructure.Connection;
using Libreria.Servicio.Ventas.Infrastructure.Factories;
using Libreria.Servicio.Ventas.Infrastructure.Http;
using Libreria.Servicio.Ventas.Infrastructure.Mensajeria;
using Libreria.Servicio.Ventas.Infrastructure.Resiliencia;
using Libreria.Servicio.Ventas.Infrastructure.Seguridad;
using Microsoft.AspNetCore.HttpOverrides;

// MS Ventas (sprint final): Hexagonal sobre SQL Server (LibreriaVentas). Inicia y cierra la saga
// coreografiada con Productos (docs/planning_sagas.md, sección 3). Esqueleto de US-142: el dominio,
// los casos de uso y los controladores los agrega US-148 y siguientes; la mensajería, US-144 a US-146.
var builder = WebApplication.CreateBuilder(args);

// 1. API REST + Swagger. Sin [Required] implícito: los campos nulos llegan a las validaciones
//    del dominio y vuelven como Result con mensajes en español.
builder.Services.AddControllers(opciones =>
    opciones.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(opciones => opciones.AgregarBearerDeKeycloak());

// 2. Todo exige el JWT de Keycloak con el claim usuario_id (bitácora con el Id puro del usuario).
builder.Services.AddSeguridadJwt(builder.Configuration, builder.Environment);

// Errores que no son de negocio → ProblemDetails: BD caída 503, inesperado 500.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ManejadorExcepciones>();

// 3. Cadena de conexión (Singleton) y fábrica de conexiones SQL Server. appsettings no trae la
//    contraseña: la cadena real llega por ConnectionStrings__VentasDb (run-all.ps1 o user-secrets).
var cadenaVentas = builder.Configuration.GetConnectionString("VentasDb");
if (string.IsNullOrWhiteSpace(cadenaVentas))
{
    throw new InvalidOperationException(
        "Falta la cadena de conexión: defina ConnectionStrings__VentasDb o ConnectionStrings:VentasDb.");
}

var conexiones = ConnectionStringSingleton.Instancia;
conexiones.Configurar(cadenaVentas);
builder.Services.AddSingleton(conexiones);
builder.Services.AddScoped<IDbConnectionFactory, SqlConnectionFactory>();

// Unidad de trabajo (US-145): venta, detalle, historial y el evento del Outbox en una sola conexión y
// transacción. Los repositorios piden sus comandos a SesionSql.CrearComando().
builder.Services.AddScoped<SesionSql>();
builder.Services.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajoSql>();
builder.Services.AddScoped<VentaRepositoryFactory, SqlVentaRepositoryFactory>();
builder.Services.AddScoped<IVentaConsultasFacade, VentaConsultasFacade>();
builder.Services.AddScoped<IAnularVentaUseCase, AnularVentaUseCase>();
builder.Services.AddScoped<IRegistrarVentaUseCase, RegistrarVentaUseCase>();
builder.Services.AddScoped<IObtenerEstadoVentaUseCase, ObtenerEstadoVentaUseCase>();

// Puertos hacia Clientes y Productos: el adaptador reenvía el JWT y US-160 aporta retry solo para
// GET, timeout por intento y circuit breaker. El caso de uso no depende de HttpClient.
builder.Services.AddHttpContextAccessor();
builder.Services.AddTransient<ReenviarAutorizacionHandler>();
builder.Services.AddHttpClient<IClientesPort, ClientesHttpAdapter>(cliente =>
        cliente.BaseAddress = new Uri(builder.Configuration["Servicios:Clientes"]!))
    .AddHttpMessageHandler<ReenviarAutorizacionHandler>()
    .AddResilienciaHttp(builder.Configuration);
builder.Services.AddHttpClient<IProductosPort, ProductosHttpAdapter>(cliente =>
        cliente.BaseAddress = new Uri(builder.Configuration["Servicios:Productos"]!))
    .AddHttpMessageHandler<ReenviarAutorizacionHandler>()
    .AddResilienciaHttp(builder.Configuration);

// 4. Saga (US-144): publicador, consumidor de ventas.queue y despachador Strategy. Cada manejador
//    de evento se registra como IManejadorEvento (US-150).
builder.Services.AddMensajeriaSaga(builder.Configuration, colaPorDefecto: "ventas.queue");
builder.Services.AddScoped<ITransicionVentaSagaUseCase<StockDescontado>, CompletarVentaSagaUseCase>();
builder.Services.AddScoped<ITransicionVentaSagaUseCase<StockRechazado>, RechazarVentaSagaUseCase>();
builder.Services.AddScoped<ITransicionVentaSagaUseCase<StockRestaurado>, ConfirmarAnulacionVentaSagaUseCase>();
builder.Services.AddScoped<ITransicionVentaSagaUseCase<StockRestauracionFallida>, RegistrarRestauracionFallidaSagaUseCase>();
builder.Services.AddScoped<IManejadorEvento, StockDescontadoManejador>();
builder.Services.AddScoped<IManejadorEvento, StockRechazadoManejador>();
builder.Services.AddScoped<IManejadorEvento, StockRestauradoManejador>();
builder.Services.AddScoped<IManejadorEvento, StockRestauracionFallidaManejador>();

// 5. Usuario actual de la bitácora: en HTTP sale del claim usuario_id del JWT; dentro de la saga,
//    del usuarioId del evento (quien inició la operación).
builder.Services.AddScoped<UsuarioActualDesdeToken>();
builder.Services.AddScoped<UsuarioActualDesdeMensaje>();
builder.Services.AddScoped<IUsuarioActual>(sp =>
    sp.GetRequiredService<ContextoMensaje>().HayMensaje
        ? sp.GetRequiredService<UsuarioActualDesdeMensaje>()
        : sp.GetRequiredService<UsuarioActualDesdeToken>());

// Detrás del gateway: YARP envía X-Forwarded-*; así el Location de las respuestas apunta al gateway.
builder.Services.Configure<ForwardedHeadersOptions>(opciones =>
    opciones.ForwardedHeaders = ForwardedHeaders.XForwardedFor
        | ForwardedHeaders.XForwardedProto
        | ForwardedHeaders.XForwardedHost);

var app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/salud", () => Results.Ok(new { servicio = "Ventas", estado = "ok" }))
    .AllowAnonymous();

app.Run();

// Visible para las pruebas de la API (WebApplicationFactory).
public partial class Program;
