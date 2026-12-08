using System.Data.Common;
using System.Text.Json;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria.Eventos;
using Libreria.Servicio.Ventas.Application.Models.Ventas;
using Libreria.Servicio.Ventas.Application.Ports.Secondary;
using Libreria.Servicio.Ventas.Application.UseCases.Ventas;
using Libreria.Servicio.Ventas.Domain;
using Libreria.Servicio.Ventas.Infrastructure.Connection;
using Libreria.Servicio.Ventas.Infrastructure.Factories;
using Libreria.Servicio.Ventas.Infrastructure.Mensajeria;
using Libreria.Servicio.Ventas.Tests.Mensajeria;
using Microsoft.Data.SqlClient;

namespace Libreria.Servicio.Ventas.Tests.Persistencia;

[Collection(VentasDbColeccion.Nombre)]
public sealed class AnularVentaSqlServerTests
{
    private static string Cadena => Environment.GetEnvironmentVariable("ConnectionStrings__VentasDb")!;

    [VentasDbFact]
    public async Task Anular_cambia_estado_historial_y_outbox_en_una_transaccion()
    {
        var ventaId = await InsertarVentaCompletadaAsync();

        try
        {
            var casoDeUso = CrearCasoDeUso(new UsuarioFalso(), out var _);

            var resultado = await casoDeUso.EjecutarAsync(
                ventaId,
                new AnularVentaInput("Pedido duplicado por error del cliente."));
            var repetido = await casoDeUso.EjecutarAsync(
                ventaId,
                new AnularVentaInput("Segundo intento de anulación válido."));

            Assert.True(resultado.IsSuccess);
            Assert.Equal("Anulando", resultado.Valor.Estado);
            Assert.Equal(TipoError.Conflicto, repetido.Tipo);
            Assert.Equal("Anulando", await EscalarAsync<string>(
                "SELECT Estado FROM dbo.Venta WHERE VentaId = @VentaId", ventaId));
            Assert.Equal(1, await EscalarAsync<int>(
                "SELECT UsuarioModificacionId FROM dbo.Venta WHERE VentaId = @VentaId", ventaId));
            Assert.Equal("Pedido duplicado por error del cliente.", await EscalarAsync<string>(
                "SELECT MotivoAnulacion FROM dbo.Venta WHERE VentaId = @VentaId", ventaId));
            Assert.Equal(1, await EscalarAsync<int>(
                "SELECT COUNT(1) FROM dbo.HistorialEstadoVenta " +
                "WHERE VentaId = @VentaId AND EstadoNuevo = N'Anulando' AND UsuarioId = 1",
                ventaId));
            Assert.Equal(1, await EscalarAsync<int>(
                "SELECT COUNT(1) FROM dbo.Outbox " +
                "WHERE RoutingKey = N'venta.anulacion_solicitada' " +
                "AND Contenido LIKE '%\"ventaId\":' + CONVERT(nvarchar(20), @VentaId) + ',%'",
                ventaId));

            var contenido = await EscalarAsync<string>(
                "SELECT TOP 1 Contenido FROM dbo.Outbox " +
                "WHERE RoutingKey = N'venta.anulacion_solicitada' " +
                "AND Contenido LIKE '%\"ventaId\":' + CONVERT(nvarchar(20), @VentaId) + ',%'",
                ventaId);
            var evento = JsonSerializer.Deserialize<VentaAnulacionSolicitada>(
                contenido,
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Assert.Equal(1, evento!.UsuarioId);
            var linea = Assert.Single(evento.Lineas);
            Assert.Equal("000000000000000000000001", linea.ProductoId);
            Assert.Equal(2, linea.Cantidad);
        }
        finally
        {
            await LimpiarAsync(ventaId);
        }
    }

    [VentasDbFact]
    public async Task Si_falla_el_outbox_se_revierten_estado_e_historial()
    {
        var ventaId = await InsertarVentaCompletadaAsync();

        try
        {
            var casoDeUso = CrearCasoDeUso(new UsuarioFalso(), out var unidad, new OutboxQueFalla());

            await Assert.ThrowsAsync<InvalidOperationException>(() => casoDeUso.EjecutarAsync(
                ventaId,
                new AnularVentaInput("Pedido duplicado por error del cliente.")));

            Assert.False(unidad is null);
            Assert.Equal("Completada", await EscalarAsync<string>(
                "SELECT Estado FROM dbo.Venta WHERE VentaId = @VentaId", ventaId));
            Assert.Equal(0, await EscalarAsync<int>(
                "SELECT COUNT(1) FROM dbo.HistorialEstadoVenta " +
                "WHERE VentaId = @VentaId AND EstadoNuevo = N'Anulando'",
                ventaId));
            Assert.Equal(0, await EscalarAsync<int>(
                "SELECT COUNT(1) FROM dbo.Outbox " +
                "WHERE RoutingKey = N'venta.anulacion_solicitada' " +
                "AND Contenido LIKE '%\"ventaId\":' + CONVERT(nvarchar(20), @VentaId) + ',%'",
                ventaId));
        }
        finally
        {
            await LimpiarAsync(ventaId);
        }
    }

    private static AnularVentaUseCase CrearCasoDeUso(
        IUsuarioActual usuario,
        out UnidadDeTrabajoSql unidad,
        IOutbox? outbox = null)
    {
        var conexiones = new FabricaSql();
        var sesion = new SesionSql(conexiones);
        unidad = new UnidadDeTrabajoSql(sesion);
        return new AnularVentaUseCase(
            new SqlVentaRepositoryFactory(conexiones, sesion),
            unidad,
            outbox ?? new OutboxSql(sesion),
            usuario);
    }

    private static async Task<int> InsertarVentaCompletadaAsync()
    {
        await using var conexion = new SqlConnection(Cadena);
        await conexion.OpenAsync();
        await using var comando = new SqlCommand("""
            SET NOCOUNT ON;
            DECLARE @Venta TABLE (VentaId INT);
            INSERT INTO dbo.Venta
                (SolicitudId, ClienteId, ClienteCiNit, ClienteRazonSocial, Total, Estado,
                 VendedorIniciales, FechaCreacion, UsuarioCreacionId,
                 FechaModificacion, UsuarioModificacionId)
            OUTPUT INSERTED.VentaId INTO @Venta
            VALUES
                (@SolicitudId, 1, N'9999999', N'Cliente US-151', 50.00, N'Completada',
                 N'AD', SYSUTCDATETIME(), 1, SYSUTCDATETIME(), 1);

            DECLARE @VentaId INT = (SELECT VentaId FROM @Venta);
            INSERT INTO dbo.DetalleVenta
                (VentaId, ProductoId, ProductoNombre, Cantidad, PrecioUnitario, CostoUnitario)
            VALUES
                (@VentaId, '000000000000000000000001', N'Producto US-151', 2, 25.00, 20.00);
            INSERT INTO dbo.HistorialEstadoVenta
                (VentaId, EstadoAnterior, EstadoNuevo, UsuarioId, Fecha, MessageId)
            VALUES
                (@VentaId, NULL, N'Pendiente', 1, DATEADD(second, -1, SYSUTCDATETIME()), NULL),
                (@VentaId, N'Pendiente', N'Completada', 1, SYSUTCDATETIME(), @MessageId);
            SELECT @VentaId;
            """, conexion);
        comando.Parameters.AddWithValue("@SolicitudId", Guid.NewGuid());
        comando.Parameters.AddWithValue("@MessageId", Guid.NewGuid());
        return (int)(await comando.ExecuteScalarAsync())!;
    }

    private static async Task<T> EscalarAsync<T>(string sql, int ventaId)
    {
        await using var conexion = new SqlConnection(Cadena);
        await conexion.OpenAsync();
        await using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@VentaId", ventaId);
        return (T)(await comando.ExecuteScalarAsync())!;
    }

    private static async Task LimpiarAsync(int ventaId)
    {
        await using var conexion = new SqlConnection(Cadena);
        await conexion.OpenAsync();
        await using var comando = new SqlCommand("""
            DELETE FROM dbo.Outbox
            WHERE Contenido LIKE '%"ventaId":' + CONVERT(nvarchar(20), @VentaId) + ',%';
            DELETE FROM dbo.HistorialEstadoVenta WHERE VentaId = @VentaId;
            DELETE FROM dbo.DetalleVenta WHERE VentaId = @VentaId;
            DELETE FROM dbo.Venta WHERE VentaId = @VentaId;
            """, conexion);
        comando.Parameters.AddWithValue("@VentaId", ventaId);
        await comando.ExecuteNonQueryAsync();
    }

    private sealed class UsuarioFalso : IUsuarioActual
    {
        public int? UsuarioId => 1;
        public string? NombreUsuario => "admin";
        public string? Iniciales => "AD";
    }

    private sealed class OutboxQueFalla : IOutbox
    {
        public Task GuardarAsync(
            MensajeSalida mensaje,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Falla simulada del Outbox.");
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
