using System.Data.Common;
using System.Text.Json;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria.Eventos;
using Libreria.Servicio.Ventas.Application.Models.Ventas;
using Libreria.Servicio.Ventas.Application.Ports.Secondary;
using Libreria.Servicio.Ventas.Application.UseCases.Ventas;
using Libreria.Servicio.Ventas.Infrastructure.Connection;
using Libreria.Servicio.Ventas.Infrastructure.Factories;
using Libreria.Servicio.Ventas.Infrastructure.Mensajeria;
using Libreria.Servicio.Ventas.Tests.Fakes;
using Libreria.Servicio.Ventas.Tests.Mensajeria;
using Microsoft.Data.SqlClient;

namespace Libreria.Servicio.Ventas.Tests.Persistencia;

[Collection(VentasDbColeccion.Nombre)]
public sealed class RegistrarVentaSqlServerTests
{
    private static string Cadena => Environment.GetEnvironmentVariable("ConnectionStrings__VentasDb")!;

    [VentasDbFact]
    public async Task Registro_es_idempotente_y_guarda_agregado_historial_y_outbox_juntos()
    {
        var solicitudId = Guid.NewGuid();
        try
        {
            var input = Input(solicitudId);

            // Dos scopes simulan dos réplicas recibiendo el mismo doble clic al mismo tiempo.
            var resultados = await Task.WhenAll(
                CrearCasoDeUso().EjecutarAsync(input),
                CrearCasoDeUso().EjecutarAsync(input));
            var primera = resultados[0];
            var segunda = resultados[1];

            Assert.True(primera.IsSuccess);
            Assert.Equal(primera.Valor, segunda.Valor);
            Assert.Equal("Pendiente", primera.Valor.Estado);
            Assert.Equal(1, await ContarAsync(
                "SELECT COUNT(1) FROM dbo.Venta WHERE SolicitudId = @SolicitudId",
                solicitudId));
            Assert.Equal(1, await ContarAsync(
                "SELECT COUNT(1) FROM dbo.DetalleVenta WHERE VentaId = @VentaId",
                primera.Valor.Id));
            Assert.Equal(1, await ContarAsync(
                "SELECT COUNT(1) FROM dbo.HistorialEstadoVenta " +
                "WHERE VentaId = @VentaId AND EstadoNuevo = N'Pendiente' AND UsuarioId = 1",
                primera.Valor.Id));
            Assert.Equal(1, await ContarAsync(
                "SELECT COUNT(1) FROM dbo.Outbox WHERE RoutingKey = N'venta.registrada' " +
                "AND Contenido LIKE '%\"ventaId\":' + CONVERT(nvarchar(20), @VentaId) + ',%'",
                primera.Valor.Id));

            var contenido = await EscalarAsync<string>(
                "SELECT TOP 1 Contenido FROM dbo.Outbox WHERE RoutingKey = N'venta.registrada' " +
                "AND Contenido LIKE '%\"ventaId\":' + CONVERT(nvarchar(20), @VentaId) + ',%'",
                primera.Valor.Id);
            var evento = JsonSerializer.Deserialize<VentaRegistrada>(
                contenido,
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            Assert.Equal(1, evento!.UsuarioId);
            Assert.Equal(ProductosPortFalso.ProductoId, Assert.Single(evento.Lineas).ProductoId);
        }
        finally
        {
            await LimpiarAsync(solicitudId);
        }
    }

    [VentasDbFact]
    public async Task Si_falla_outbox_se_revierte_la_venta_completa()
    {
        var solicitudId = Guid.NewGuid();
        try
        {
            var caso = CrearCasoDeUso(new OutboxQueFalla());

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                caso.EjecutarAsync(Input(solicitudId)));

            Assert.Equal(0, await ContarAsync(
                "SELECT COUNT(1) FROM dbo.Venta WHERE SolicitudId = @SolicitudId",
                solicitudId));
        }
        finally
        {
            await LimpiarAsync(solicitudId);
        }
    }

    private static RegistrarVentaUseCase CrearCasoDeUso(IOutbox? outbox = null)
    {
        var conexiones = new FabricaSql();
        var sesion = new SesionSql(conexiones);
        return new RegistrarVentaUseCase(
            new SqlVentaRepositoryFactory(conexiones, sesion),
            new UnidadDeTrabajoSql(sesion),
            outbox ?? new OutboxSql(sesion),
            new UsuarioActualFalso(),
            new ClientesPortFalso(),
            new ProductosPortFalso());
    }

    private static RegistrarVentaInput Input(Guid solicitudId) => new(
        solicitudId,
        1,
        [new LineaVentaInput(ProductosPortFalso.ProductoId, 2)]);

    private static async Task<int> ContarAsync(string sql, object valor)
    {
        await using var conexion = new SqlConnection(Cadena);
        await conexion.OpenAsync();
        await using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddWithValue(valor is Guid ? "@SolicitudId" : "@VentaId", valor);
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

    private static async Task LimpiarAsync(Guid solicitudId)
    {
        await using var conexion = new SqlConnection(Cadena);
        await conexion.OpenAsync();
        await using var comando = new SqlCommand("""
            DECLARE @VentaId int = (SELECT VentaId FROM dbo.Venta WHERE SolicitudId = @SolicitudId);
            IF @VentaId IS NOT NULL
            BEGIN
                DELETE FROM dbo.Outbox
                WHERE Contenido LIKE '%"ventaId":' + CONVERT(nvarchar(20), @VentaId) + ',%';
                DELETE FROM dbo.HistorialEstadoVenta WHERE VentaId = @VentaId;
                DELETE FROM dbo.DetalleVenta WHERE VentaId = @VentaId;
                DELETE FROM dbo.Venta WHERE VentaId = @VentaId;
            END
            """, conexion);
        comando.Parameters.AddWithValue("@SolicitudId", solicitudId);
        await comando.ExecuteNonQueryAsync();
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
