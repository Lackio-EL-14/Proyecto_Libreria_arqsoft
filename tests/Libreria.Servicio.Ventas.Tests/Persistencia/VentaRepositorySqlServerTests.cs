using System.Data.Common;
using Libreria.Servicio.Ventas.Application.Models.Ventas;
using Libreria.Servicio.Ventas.Domain;
using Libreria.Servicio.Ventas.Domain.Entities;
using Libreria.Servicio.Ventas.Infrastructure.Connection;
using Libreria.Servicio.Ventas.Infrastructure.Repositories;
using Libreria.Servicio.Ventas.Tests.Mensajeria;
using Microsoft.Data.SqlClient;

namespace Libreria.Servicio.Ventas.Tests.Persistencia;

[Collection(VentasDbColeccion.Nombre)]
public sealed class VentaRepositorySqlServerTests
{
    private static string Cadena => Environment.GetEnvironmentVariable("ConnectionStrings__VentasDb")!;

    [VentasDbFact]
    public async Task Crear_leer_y_cambiar_estado_conserva_agregado_e_historial()
    {
        var solicitudId = Guid.NewGuid();
        var mensajeId = Guid.NewGuid();
        var venta = Venta.Crear(solicitudId, 1, "9999999", "Cliente de integración",
            [DetalleVenta.Crear("6750d0000000000000000001", "Cuaderno", 2, 15m, 10m).Valor],
            "CI", 2).Valor;

        try
        {
            await EnTransaccionAsync(async (repositorio, ct) =>
            {
                await repositorio.CrearAsync(venta, ct);
                return Result.Success();
            });

            var guardada = await RepositorioLectura().ObtenerPorSolicitudIdAsync(solicitudId);
            Assert.NotNull(guardada);
            Assert.Equal(30m, guardada.Total);
            Assert.Single(guardada.Detalles);
            Assert.Single(guardada.Historial);

            await EnTransaccionAsync(async (repositorio, ct) =>
            {
                var bloqueada = await repositorio.ObtenerPorIdParaActualizarAsync(guardada.VentaId, ct);
                Assert.NotNull(bloqueada);
                Assert.True(bloqueada.Completar(2, mensajeId).IsSuccess);
                Assert.True(await repositorio.ActualizarEstadoAsync(bloqueada, ct));
                return Result.Success();
            });

            var completada = await RepositorioLectura().ObtenerPorIdAsync(guardada.VentaId);
            Assert.NotNull(completada);
            Assert.Equal(EstadoVenta.Completada, completada.Estado);
            Assert.Equal(2, completada.Historial.Count);
            Assert.Equal(mensajeId, completada.Historial[^1].MessageId);
        }
        finally
        {
            await LimpiarAsync(solicitudId);
        }
    }

    [VentasDbFact]
    public async Task Listar_aplica_rango_estado_y_orden_en_sql_server()
    {
        var repositorio = RepositorioLectura();

        var ventas = await repositorio.ListarAsync(new FiltroVentas(
            new DateOnly(2026, 11, 25),
            new DateOnly(2026, 11, 26),
            EstadoVenta.Completada,
            OrdenVentas.Total,
            Descendente: false));

        Assert.Equal([2, 1], ventas.Select(v => v.Id));
        Assert.All(ventas, venta => Assert.Equal("Completada", venta.Estado));
        Assert.True(ventas[0].Total < ventas[1].Total);
    }

    private static async Task EnTransaccionAsync(
        Func<VentaRepository, CancellationToken, Task<Result>> operacion)
    {
        var conexiones = new FabricaSql();
        await using var sesion = new SesionSql(conexiones);
        var repositorio = new VentaRepository(conexiones, sesion);
        var unidad = new UnidadDeTrabajoSql(sesion);
        var resultado = await unidad.EjecutarAsync(ct => operacion(repositorio, ct));
        Assert.True(resultado.IsSuccess);
    }

    private static VentaRepository RepositorioLectura()
    {
        var conexiones = new FabricaSql();
        return new VentaRepository(conexiones, new SesionSql(conexiones));
    }

    private static async Task LimpiarAsync(Guid solicitudId)
    {
        await using var conexion = new SqlConnection(Cadena);
        await conexion.OpenAsync();
        await using var comando = new SqlCommand("""
            DECLARE @VentaId INT = (SELECT VentaId FROM dbo.Venta WHERE SolicitudId = @SolicitudId);
            DELETE FROM dbo.HistorialEstadoVenta WHERE VentaId = @VentaId;
            DELETE FROM dbo.DetalleVenta WHERE VentaId = @VentaId;
            DELETE FROM dbo.Venta WHERE VentaId = @VentaId;
            """, conexion);
        comando.Parameters.AddWithValue("@SolicitudId", solicitudId);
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
