using Libreria.Servicio.Reportes.Application.Abstractions;
using Libreria.Servicio.Reportes.Application.Facades;
using Libreria.Servicio.Reportes.Application.UseCases.Reportes;
using Libreria.Servicio.Reportes.Infrastructure.Charts;
using Libreria.Servicio.Reportes.Infrastructure.Export;
using Libreria.Servicio.Reportes.Infrastructure.Http;
using Libreria.Servicio.Reportes.Infrastructure.Resiliencia;
using Libreria.Servicio.Reportes.Infrastructure.Seguridad;
using Libreria.Servicio.Reportes.Presentation.Comun;
using Microsoft.AspNetCore.HttpOverrides;

// MS Reportes (sprint final): Clean Architecture, sin BD propia. Arma los reportes consultando a
// Ventas, Clientes y Productos (docs/planning_sagas.md, sección 10). Esqueleto de US-142: los casos
// de uso, los adaptadores HTTP, ReporteFacade, QuestPDF y ScottPlot los agrega US-161 y siguientes.
var builder = WebApplication.CreateBuilder(args);

// 1. API REST + Swagger.
builder.Services.AddControllers(opciones =>
    opciones.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(opciones => opciones.AgregarBearerDeKeycloak());

// 2. Todo exige el JWT de Keycloak con el claim usuario_id.
builder.Services.AddSeguridadJwt(builder.Configuration, builder.Environment);

// Errores que no son de negocio → ProblemDetails: servicio dependiente caído 503, inesperado 500.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ManejadorExcepciones>();

// 3. Usuario que genera el reporte: sale del claim usuario_id del JWT.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IUsuarioActual, UsuarioActualDesdeToken>();

// Adaptadores HTTP (los tres servicios conservan su Id puro) y generación común del PDF.
builder.Services.AddTransient<ReenviarAutorizacionHandler>();
builder.Services.AddHttpClient<IVentasReportesApi, VentasReportesHttpAdapter>(cliente =>
        cliente.BaseAddress = new Uri(builder.Configuration["Servicios:Ventas"]!))
    .AddHttpMessageHandler<ReenviarAutorizacionHandler>()
    .AddResilienciaHttp(builder.Configuration);
builder.Services.AddHttpClient<IClientesReportesApi, ClientesReportesHttpAdapter>(cliente =>
        cliente.BaseAddress = new Uri(builder.Configuration["Servicios:Clientes"]!))
    .AddHttpMessageHandler<ReenviarAutorizacionHandler>()
    .AddResilienciaHttp(builder.Configuration);
builder.Services.AddHttpClient<IProductosReportesApi, ProductosReportesHttpAdapter>(cliente =>
        cliente.BaseAddress = new Uri(builder.Configuration["Servicios:Productos"]!))
    .AddHttpMessageHandler<ReenviarAutorizacionHandler>()
    .AddResilienciaHttp(builder.Configuration);
builder.Services.AddSingleton<IReportePdfGenerator, ReportePdfGenerator>();
builder.Services.AddSingleton<IReportChartRenderer, ScottPlotChartRenderer>();
builder.Services.AddScoped<ObtenerComprobanteReporteUseCase>();
builder.Services.AddScoped<ObtenerVentasPorClienteUseCase>();
builder.Services.AddScoped<ObtenerVentasPorCategoriaUseCase>();
builder.Services.AddScoped<ReporteFacade>();

// Detrás del gateway: YARP envía X-Forwarded-*.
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
app.MapGet("/salud", () => Results.Ok(new { servicio = "Reportes", estado = "ok" }))
    .AllowAnonymous();

app.Run();

// Visible para las pruebas de la API (WebApplicationFactory).
public partial class Program;
