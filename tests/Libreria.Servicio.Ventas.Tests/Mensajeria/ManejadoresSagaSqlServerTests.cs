using System.Data.Common;
using System.Text;
using Libreria.Servicio.Ventas.Application.Factories;
using Libreria.Servicio.Ventas.Application.Manejadores;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria.Eventos;
using Libreria.Servicio.Ventas.Application.Ports.Primary;
using Libreria.Servicio.Ventas.Application.Ports.Secondary;
using Libreria.Servicio.Ventas.Application.Services;
using Libreria.Servicio.Ventas.Application.UseCases.Ventas;
using Libreria.Servicio.Ventas.Infrastructure.Connection;
using Libreria.Servicio.Ventas.Infrastructure.Factories;
using Libreria.Servicio.Ventas.Infrastructure.Mensajeria;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Libreria.Servicio.Ventas.Tests.Mensajeria;

/// <summary>US-150 contra SQL Server real: Strategy, dominio, historial, Outbox e idempotencia.</summary>
[Collection(VentasDbColeccion.Nombre)]
public sealed class ManejadoresSagaSqlServerTests
{
    private static string Cadena => Environment.GetEnvironmentVariable("ConnectionStrings__VentasDb")!;

    [VentasDbFact]
    public async Task Las_cuatro_respuestas_de_stock_persisten_su_transicion_atomica()
    {
        var ids = new[]
        {
            await InsertarVentaAsync("Pendiente"),
            await InsertarVentaAsync("Pendiente"),
            await InsertarVentaAsync("Anulando"),
            await InsertarVentaAsync("Anulando")
        };
        var mensajes = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };

        await using var proveedor = CrearProveedor();
        var procesador = new ProcesadorMensajes(
            proveedor.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<ProcesadorMensajes>.Instance);

        try
        {
            var eventos = new (string RoutingKey, EventoSaga Evento)[]
            {
                (RoutingKeysSaga.StockDescontado,
                    new StockDescontado(mensajes[0], ids[0], 7, "cesar", DateTime.UtcNow)),
                (RoutingKeysSaga.StockRechazado,
                    new StockRechazado(mensajes[1], ids[1], 7, "cesar", DateTime.UtcNow,
                        "Stock insuficiente", [])),
                (RoutingKeysSaga.StockRestaurado,
                    new StockRestaurado(mensajes[2], ids[2], 7, "cesar", DateTime.UtcNow)),
                (RoutingKeysSaga.StockRestauracionFallida,
                    new StockRestauracionFallida(mensajes[3], ids[3], 7, "cesar", DateTime.UtcNow,
                        "No se pudo restaurar el stock", []))
            };

            foreach (var (routingKey, evento) in eventos)
            {
                var salida = MensajeSalida.Crear(routingKey, evento);
                var decision = await procesador.ProcesarAsync(
                    routingKey,
                    Encoding.UTF8.GetBytes(salida.ContenidoJson),
                    0,
                    CancellationToken.None);
                Assert.Equal(DecisionMensaje.Confirmar, decision);
            }

            // La segunda entrega del mismo stock.descontado se confirma sin repetir transición ni outbox.
            var repetido = MensajeSalida.Crear(eventos[0].RoutingKey, eventos[0].Evento);
            Assert.Equal(DecisionMensaje.Confirmar, await procesador.ProcesarAsync(
                repetido.RoutingKey,
                Encoding.UTF8.GetBytes(repetido.ContenidoJson),
                0,
                CancellationToken.None));

            Assert.Equal("Completada", await EstadoAsync(ids[0]));
            Assert.Equal("Rechazada", await EstadoAsync(ids[1]));
            Assert.Equal("Anulada", await EstadoAsync(ids[2]));
            Assert.Equal("Completada", await EstadoAsync(ids[3]));
            Assert.Equal("Stock insuficiente", await MotivoRechazoAsync(ids[1]));
            Assert.Equal("No se pudo restaurar el stock", await MotivoRechazoAsync(ids[3]));

            foreach (var messageId in mensajes)
            {
                Assert.Equal(1, await ContarAsync(
                    "SELECT COUNT(1) FROM dbo.MensajesProcesados WHERE MessageId = @Valor",
                    messageId));
                Assert.Equal(1, await ContarAsync(
                    "SELECT COUNT(1) FROM dbo.HistorialEstadoVenta WHERE MessageId = @Valor AND UsuarioId = 7",
                    messageId));
            }

            Assert.Equal(1, await ContarAsync(
                "SELECT COUNT(1) FROM dbo.Outbox WHERE RoutingKey = N'venta.completada' " +
                "AND Contenido LIKE '%\"ventaId\":' + CONVERT(nvarchar(20), @Valor) + ',%'",
                ids[0]));
        }
        finally
        {
            await LimpiarAsync(ids, mensajes);
        }
    }

    private static ServiceProvider CrearProveedor()
    {
        var servicios = new ServiceCollection();
        servicios.AddSingleton<IDbConnectionFactory, FabricaSql>();
        servicios.AddScoped<SesionSql>();
        servicios.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajoSql>();
        servicios.AddScoped<IOutbox, OutboxSql>();
        servicios.AddScoped<IMensajesProcesados, MensajesProcesadosSql>();
        servicios.AddScoped<VentaRepositoryFactory, SqlVentaRepositoryFactory>();
        servicios.AddScoped<ContextoMensaje>();
        servicios.AddScoped<IUsuarioActual, UsuarioActualDesdeMensaje>();
        servicios.AddScoped<DespachadorEventos>();

        servicios.AddScoped<ITransicionVentaSagaUseCase<StockDescontado>, CompletarVentaSagaUseCase>();
        servicios.AddScoped<ITransicionVentaSagaUseCase<StockRechazado>, RechazarVentaSagaUseCase>();
        servicios.AddScoped<ITransicionVentaSagaUseCase<StockRestaurado>, ConfirmarAnulacionVentaSagaUseCase>();
        servicios.AddScoped<ITransicionVentaSagaUseCase<StockRestauracionFallida>, RegistrarRestauracionFallidaSagaUseCase>();
        servicios.AddScoped<IManejadorEvento, StockDescontadoManejador>();
        servicios.AddScoped<IManejadorEvento, StockRechazadoManejador>();
        servicios.AddScoped<IManejadorEvento, StockRestauradoManejador>();
        servicios.AddScoped<IManejadorEvento, StockRestauracionFallidaManejador>();

        return servicios.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });
    }

    private static async Task<int> InsertarVentaAsync(string estado)
    {
        await using var conexion = new SqlConnection(Cadena);
        await conexion.OpenAsync();
        await using var comando = new SqlCommand("""
            INSERT INTO dbo.Venta
                (SolicitudId, ClienteId, ClienteCiNit, ClienteRazonSocial, Total, Estado,
                 VendedorIniciales, MotivoAnulacion, UsuarioAnulacionId,
                 FechaCreacion, UsuarioCreacionId, FechaModificacion, UsuarioModificacionId)
            OUTPUT INSERTED.VentaId
            VALUES
                (@SolicitudId, 1, N'9999999', N'Cliente US-150', 25.00, @Estado,
                 N'CC', CASE WHEN @Estado = N'Anulando' THEN N'Anulación de prueba válida' END,
                 CASE WHEN @Estado = N'Anulando' THEN 7 END,
                 SYSUTCDATETIME(), 7,
                 CASE WHEN @Estado = N'Anulando' THEN SYSUTCDATETIME() END,
                 CASE WHEN @Estado = N'Anulando' THEN 7 END);
            """, conexion);
        comando.Parameters.AddWithValue("@SolicitudId", Guid.NewGuid());
        comando.Parameters.AddWithValue("@Estado", estado);
        return (int)(await comando.ExecuteScalarAsync())!;
    }

    private static async Task<string> EstadoAsync(int ventaId) =>
        await EscalarAsync<string>("SELECT Estado FROM dbo.Venta WHERE VentaId = @Valor", ventaId);

    private static async Task<string> MotivoRechazoAsync(int ventaId) =>
        await EscalarAsync<string>("SELECT MotivoRechazo FROM dbo.Venta WHERE VentaId = @Valor", ventaId);

    private static async Task<int> ContarAsync(string sql, object valor) =>
        await EscalarAsync<int>(sql, valor);

    private static async Task<T> EscalarAsync<T>(string sql, object valor)
    {
        await using var conexion = new SqlConnection(Cadena);
        await conexion.OpenAsync();
        await using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@Valor", valor);
        return (T)(await comando.ExecuteScalarAsync())!;
    }

    private static async Task LimpiarAsync(int[] ventaIds, Guid[] messageIds)
    {
        await using var conexion = new SqlConnection(Cadena);
        await conexion.OpenAsync();
        await using var comando = new SqlCommand("""
            -- Raw string: la comilla va sin barra (con \" el LIKE no coincidía y el evento quedaba pendiente).
            DELETE FROM dbo.Outbox
            WHERE Contenido LIKE '%"ventaId":' + CONVERT(nvarchar(20), @Venta1) + ',%'
               OR Contenido LIKE '%"ventaId":' + CONVERT(nvarchar(20), @Venta2) + ',%'
               OR Contenido LIKE '%"ventaId":' + CONVERT(nvarchar(20), @Venta3) + ',%'
               OR Contenido LIKE '%"ventaId":' + CONVERT(nvarchar(20), @Venta4) + ',%';
            DELETE FROM dbo.MensajesProcesados
            WHERE MessageId IN (@Mensaje1, @Mensaje2, @Mensaje3, @Mensaje4);
            DELETE FROM dbo.HistorialEstadoVenta
            WHERE VentaId IN (@Venta1, @Venta2, @Venta3, @Venta4);
            DELETE FROM dbo.DetalleVenta
            WHERE VentaId IN (@Venta1, @Venta2, @Venta3, @Venta4);
            DELETE FROM dbo.Venta
            WHERE VentaId IN (@Venta1, @Venta2, @Venta3, @Venta4);
            """, conexion);
        for (var i = 0; i < ventaIds.Length; i++)
            comando.Parameters.AddWithValue($"@Venta{i + 1}", ventaIds[i]);
        for (var i = 0; i < messageIds.Length; i++)
            comando.Parameters.AddWithValue($"@Mensaje{i + 1}", messageIds[i]);
        await comando.ExecuteNonQueryAsync();
    }

    private sealed class FabricaSql : IDbConnectionFactory
    {
        public DbConnection CreateConnection()
        {
            var conexion = new SqlConnection(Cadena);
            conexion.Open();
            return conexion;
        }
    }
}
