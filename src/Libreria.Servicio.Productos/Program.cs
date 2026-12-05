using Libreria.Servicio.Productos.Application.Mensajeria.Manejadores;
using Libreria.Servicio.Productos.Application.Mensajeria;
using Libreria.Servicio.Productos.Application.UseCases.Stock;
using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Infrastructure.Seguridad;
using Libreria.Servicio.Productos.Infrastructure.Mongo;
using Libreria.Servicio.Productos.Infrastructure.Mensajeria;
using Libreria.Servicio.Productos.Infrastructure.Transacciones;
using MongoDB.Driver;
using Libreria.Servicio.Productos.Application.Factories;
using Libreria.Servicio.Productos.Domain.Entities;
using Libreria.Servicio.Productos.Infrastructure.Factories;
using Libreria.Servicio.Productos.Infrastructure.Repositories;
using Libreria.Servicio.Productos.Application.UseCases.Productos;
using Libreria.Servicio.Productos.Application.Validators;
using Libreria.Servicio.Productos.Application.UseCases.Categorias;
using Libreria.Servicio.Productos.Application.UseCases.Marcas;
using Libreria.Servicio.Productos.Application.UseCases.Historico;
using Libreria.Servicio.Productos.Presentation.Comun;

var builder = WebApplication.CreateBuilder(args);

MongoSerialization.Configurar();

var productosDb = builder.Configuration.GetConnectionString("ProductosDb")
    ?? throw new InvalidOperationException(
        "Falta la configuración ConnectionStrings:ProductosDb.");

var mongoUrl = new MongoUrl(productosDb);

if (string.IsNullOrWhiteSpace(mongoUrl.DatabaseName))
{
    throw new InvalidOperationException(
        "ConnectionStrings:ProductosDb debe incluir el nombre de la base de datos.");
}

builder.Services.AddSingleton<IMongoClient>(
    _ => new MongoClient(mongoUrl));

builder.Services.AddSingleton<IMongoDatabase>(sp =>
    sp.GetRequiredService<IMongoClient>()
      .GetDatabase(mongoUrl.DatabaseName));

builder.Services.AddSingleton<MongoContext>();

// Repositorios Mongo: adaptadores de salida de Clean Architecture.
builder.Services.AddScoped<IProductoRepository, MongoProductoRepository>();

// US-153: operaciones transaccionales de stock.
builder.Services.AddScoped<IStockRepository, MongoStockRepository>();

builder.Services.AddScoped<
    IMovimientoStockRepository,
    MongoMovimientoStockRepository>();

builder.Services.AddScoped<DescontarStockVentaUseCase>();
builder.Services.AddScoped<RestaurarStockVentaUseCase>();

// US-154: procesamiento transaccional de eventos de venta.
builder.Services.AddScoped<ProcesarVentaRegistradaUseCase>();
builder.Services.AddScoped<ProcesarVentaAnulacionUseCase>();

builder.Services.AddScoped<
    ICatalogoProductoRepository,
    MongoCatalogoProductoRepository>();

builder.Services.AddScoped<
    IHistoricoCostoRepository,
    MongoHistoricoCostoRepository>();

// Factory Method: Concrete Creators Mongo.
builder.Services.AddScoped<
    CrudRepositoryFactory<Producto>,
    MongoProductoRepositoryFactory>();

builder.Services.AddScoped<
    CrudRepositoryFactory<Categoria>,
    MongoCategoriaRepositoryFactory>();

builder.Services.AddScoped<
    CrudRepositoryFactory<Marca>,
    MongoMarcaRepositoryFactory>();

builder.Services.AddScoped<
    HistoricoRepositoryFactory,
    MongoHistoricoRepositoryFactory>();


builder.Services.AddScoped<ObtenerListadoProductosUseCase>();
builder.Services.AddScoped<BuscarProductosUseCase>();
builder.Services.AddScoped<ObtenerProductosParaVentaUseCase>();
builder.Services.AddScoped<ObtenerDetalleProductoUseCase>();

builder.Services.AddScoped<
    ICrudRepository<Categoria>,
    MongoCategoriaRepository>();

builder.Services.AddScoped<
    ICrudRepository<Marca>,
    MongoMarcaRepository>();
builder.Services.AddScoped<CategoriaValidator>();
builder.Services.AddScoped<MarcaValidator>();

builder.Services.AddScoped<ListarCategoriasUseCase>();
builder.Services.AddScoped<ObtenerCategoriaUseCase>();
builder.Services.AddScoped<CrearCategoriaUseCase>();
builder.Services.AddScoped<ActualizarCategoriaUseCase>();
builder.Services.AddScoped<CambiarEstadoCategoriaUseCase>();
builder.Services.AddScoped<ListarMarcasUseCase>();
builder.Services.AddScoped<ObtenerMarcaUseCase>();
builder.Services.AddScoped<CrearMarcaUseCase>();
builder.Services.AddScoped<ActualizarMarcaUseCase>();
builder.Services.AddScoped<CambiarEstadoMarcaUseCase>();
builder.Services.AddScoped<ProductoValidator>();
builder.Services.AddScoped<ObtenerFormularioProductoUseCase>();
builder.Services.AddScoped<CrearProductoUseCase>();
builder.Services.AddScoped<ObtenerProductoEdicionUseCase>();
builder.Services.AddScoped<ActualizarProductoUseCase>();
builder.Services.AddScoped<CambiarEstadoProductoUseCase>();
builder.Services.AddScoped<ObtenerHistoricoProductoUseCase>();
// Errores que no son de negocio → ProblemDetails: BD caída 503, inesperado 500 (US-139, contrato 6.5).
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ManejadorExcepciones>();

// 1. API REST + Swagger
builder.Services.AddControllers(opciones =>
{
    opciones.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
    // Parámetros con formato inválido (por ejemplo, orden=inventado) → mensaje en español.
    opciones.ModelBindingMessageProvider.SetAttemptedValueIsInvalidAccessor(
        (valor, campo) => $"El valor «{valor}» no es válido para {campo}.");
    opciones.ModelBindingMessageProvider.SetValueIsInvalidAccessor(
        valor => $"El valor «{valor}» no es válido.");
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(opciones => opciones.AgregarBearerDeKeycloak());

// US-126: todo exige el JWT de Keycloak (firma RS256, emisor, audiencia libreria-api, vencimiento)
// y los roles se aplican con [Authorize(Policy = ...)]. Ver Infrastructure/Seguridad/SeguridadJwtExtensions.cs.
builder.Services.AddSeguridadJwt(builder.Configuration, builder.Environment);

// Auditoría: identifica al usuario desde el JWT o el evento de la saga.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<UsuarioActualDesdeToken>();
builder.Services.AddScoped<UsuarioActualDesdeMensaje>();
// US-154: seleccionar el origen al consultar la identidad,
// porque el despachador se resuelve antes del contexto del mensaje.
builder.Services.AddScoped<IUsuarioActual, UsuarioActualContextual>();

// Saga (US-144): publicador, consumidor de productos.queue y despachador Strategy. Cada manejador
// de evento se registra como IManejadorEvento (US-154).
builder.Services.AddMensajeriaSaga(builder.Configuration, colaPorDefecto: "productos.queue");

// US-154: estrategias concretas de la saga en Productos.
builder.Services.AddScoped<
    IManejadorEvento,
    VentaRegistradaManejador>();

builder.Services.AddScoped<
    IManejadorEvento,
    VentaAnulacionSolicitadaManejador>();

// Unidad de trabajo (US-145): descontar o restaurar todas las líneas, movimientosStock y el evento del
// Outbox en una sola transacción de Mongo (los repositorios usan SesionMongo.Sesion).
builder.Services.AddUnidadDeTrabajoMongo();

var app = builder.Build();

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
app.MapGet("/salud", () => Results.Ok(new { servicio = "Productos", estado = "ok" }))
    .AllowAnonymous();

app.Run();

// Visible para las pruebas de la API (WebApplicationFactory).
public partial class Program;
