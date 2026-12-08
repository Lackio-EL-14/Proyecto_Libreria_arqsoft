using Libreria.Servicio.Ventas.Application.Models.Mensajeria;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria.Eventos;
using Libreria.Servicio.Ventas.Application.Ports.Primary;
using Libreria.Servicio.Ventas.Application.Ports.Secondary;
using Libreria.Servicio.Ventas.Application.Services;
using Libreria.Servicio.Ventas.Domain;
using Libreria.Servicio.Ventas.Infrastructure.Connection;
using Libreria.Servicio.Ventas.Infrastructure.Mensajeria;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Libreria.Servicio.Ventas.Tests.Mensajeria;

/// <summary>
/// US-146 contra <c>ventas-db</c>: el mismo mensaje entregado dos veces cambia la venta y guarda su evento
/// <b>una sola vez</b> (MessageId en MensajesProcesados, en la misma transacción); y la BD no admite dos
/// ventas con el mismo <c>SolicitudId</c>.
/// </summary>
[Collection(VentasDbColeccion.Nombre)]
public sealed class IdempotenciaSqlServerTests
{
    private static string Cadena => Environment.GetEnvironmentVariable("ConnectionStrings__VentasDb")!;

    [VentasDbFact]
    public async Task El_mismo_stock_descontado_dos_veces_completa_la_venta_y_publica_venta_completada_una_sola_vez()
    {
        var solicitudId = Guid.NewGuid();
        var ventaId = await InsertarVentaPendienteAsync(solicitudId);
        var manejador = new RegistroCompletar();
        var procesador = CrearProcesador(manejador);
        var entrante = Guid.NewGuid();
        var json = MensajesDePrueba.Json(entrante.ToString(), ventaId: ventaId);

        try
        {
            var primera = await procesador.ProcesarAsync(RoutingKeysSaga.StockDescontado, MensajesDePrueba.Bytes(json), 0, CancellationToken.None);
            var segunda = await procesador.ProcesarAsync(RoutingKeysSaga.StockDescontado, MensajesDePrueba.Bytes(json), 0, CancellationToken.None);

            Assert.Equal(DecisionMensaje.Confirmar, primera);
            Assert.Equal(DecisionMensaje.Confirmar, segunda);
            Assert.Equal(1, manejador.Ejecuciones);
            Assert.Equal("Completada", await EscalarAsync<string>("SELECT Estado FROM dbo.Venta WHERE VentaId = @Id", ventaId));
            Assert.Equal(1, await EscalarAsync<int>("SELECT COUNT(1) FROM dbo.Outbox WHERE RoutingKey = 'venta.completada' AND Contenido LIKE '%\"ventaId\":' + CONVERT(nvarchar(20), @Id) + ',%'", ventaId));
            Assert.Equal(1, await EscalarAsync<int>("SELECT COUNT(1) FROM dbo.MensajesProcesados WHERE MessageId = @Id", entrante));
        }
        finally
        {
            await EjecutarAsync(
                "DELETE FROM dbo.Outbox WHERE RoutingKey = 'venta.completada' AND Contenido LIKE '%\"ventaId\":' + CONVERT(nvarchar(20), @Venta) + ',%';" +
                "DELETE FROM dbo.MensajesProcesados WHERE MessageId = @Mensaje; DELETE FROM dbo.Venta WHERE VentaId = @Venta;",
                ("@Venta", ventaId), ("@Mensaje", entrante));
        }
    }

    [VentasDbFact]
    public async Task Si_la_estrategia_falla_el_MessageId_no_queda_y_el_reintento_la_procesa()
    {
        var solicitudId = Guid.NewGuid();
        var ventaId = await InsertarVentaPendienteAsync(solicitudId);
        var manejador = new RegistroCompletar { FallarPrimeraVez = true };
        var procesador = CrearProcesador(manejador);
        var entrante = Guid.NewGuid();
        var json = MensajesDePrueba.Json(entrante.ToString(), ventaId: ventaId);

        try
        {
            Assert.Equal(DecisionMensaje.Reintentar, await procesador.ProcesarAsync(RoutingKeysSaga.StockDescontado, MensajesDePrueba.Bytes(json), 0, CancellationToken.None));
            Assert.Equal(0, await EscalarAsync<int>("SELECT COUNT(1) FROM dbo.MensajesProcesados WHERE MessageId = @Id", entrante));
            Assert.Equal("Pendiente", await EscalarAsync<string>("SELECT Estado FROM dbo.Venta WHERE VentaId = @Id", ventaId));

            Assert.Equal(DecisionMensaje.Confirmar, await procesador.ProcesarAsync(RoutingKeysSaga.StockDescontado, MensajesDePrueba.Bytes(json), 1, CancellationToken.None));
            Assert.Equal("Completada", await EscalarAsync<string>("SELECT Estado FROM dbo.Venta WHERE VentaId = @Id", ventaId));
            Assert.Equal(1, await EscalarAsync<int>("SELECT COUNT(1) FROM dbo.MensajesProcesados WHERE MessageId = @Id", entrante));
        }
        finally
        {
            await EjecutarAsync(
                "DELETE FROM dbo.Outbox WHERE RoutingKey = 'venta.completada' AND Contenido LIKE '%\"ventaId\":' + CONVERT(nvarchar(20), @Venta) + ',%';" +
                "DELETE FROM dbo.MensajesProcesados WHERE MessageId = @Mensaje; DELETE FROM dbo.Venta WHERE VentaId = @Venta;",
                ("@Venta", ventaId), ("@Mensaje", entrante));
        }
    }

    [VentasDbFact]
    public async Task La_BD_no_admite_dos_ventas_con_el_mismo_SolicitudId()
    {
        var solicitudId = Guid.NewGuid();
        var ventaId = await InsertarVentaPendienteAsync(solicitudId);

        try
        {
            var error = await Assert.ThrowsAsync<SqlException>(() => InsertarVentaPendienteAsync(solicitudId));

            Assert.Equal(2627, error.Number);
            Assert.Equal(1, await EscalarAsync<int>("SELECT COUNT(1) FROM dbo.Venta WHERE SolicitudId = @Id", solicitudId));
        }
        finally
        {
            await EjecutarAsync("DELETE FROM dbo.Venta WHERE VentaId = @Venta;", ("@Venta", ventaId));
        }
    }

    private static ProcesadorMensajes CrearProcesador(RegistroCompletar manejador)
    {
        var servicios = new ServiceCollection();
        servicios.AddSingleton<IDbConnectionFactory, FabricaSql>();
        servicios.AddScoped<SesionSql>();
        servicios.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajoSql>();
        servicios.AddScoped<IOutbox, OutboxSql>();
        servicios.AddScoped<IMensajesProcesados, MensajesProcesadosSql>();
        servicios.AddScoped<ContextoMensaje>();
        servicios.AddScoped<IUsuarioActual, UsuarioActualDesdeMensaje>();
        servicios.AddScoped<DespachadorEventos>();
        servicios.AddSingleton(manejador);
        servicios.AddScoped<IManejadorEvento, ManejadorCompletarDePrueba>();

        var proveedor = servicios.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        return new ProcesadorMensajes(proveedor.GetRequiredService<IServiceScopeFactory>(), NullLogger<ProcesadorMensajes>.Instance);
    }

    /// <summary>Lo que haría el manejador de stock.descontado (US-150): completar la venta y avisar venta.completada.</summary>
    private sealed class ManejadorCompletarDePrueba(
        IUnidadDeTrabajo unidadDeTrabajo, SesionSql sesion, IOutbox outbox, IUsuarioActual usuario, RegistroCompletar registro) : IManejadorEvento
    {
        public string RoutingKey => RoutingKeysSaga.StockDescontado;

        public Task<Result> ManejarAsync(MensajeSaga mensaje, CancellationToken cancellationToken) =>
            unidadDeTrabajo.EjecutarAsync(async ct =>
            {
                registro.Ejecuciones++;

                await using (var comando = sesion.CrearComando())
                {
                    comando.CommandText = "UPDATE dbo.Venta SET Estado = N'Completada', UsuarioModificacionId = @Usuario WHERE VentaId = @Id AND Estado = N'Pendiente';";
                    comando.Parameters.Add(new SqlParameter("@Id", mensaje.VentaId));
                    comando.Parameters.Add(new SqlParameter("@Usuario", usuario.UsuarioId!.Value));
                    await comando.ExecuteNonQueryAsync(ct);
                }

                await outbox.GuardarAsync(MensajeSalida.Crear(
                    RoutingKeysSaga.VentaCompletada,
                    new VentaCompletada(Guid.NewGuid(), mensaje.VentaId, mensaje.UsuarioId, mensaje.NombreUsuario, DateTime.UtcNow, 1m, 1)), ct);

                if (registro.FallarPrimeraVez && registro.Ejecuciones == 1)
                {
                    throw new InvalidOperationException("Falla después de escribir: todo debe revertirse.");
                }

                return Result.Success();
            }, cancellationToken);
    }

    private sealed class RegistroCompletar
    {
        public int Ejecuciones { get; set; }
        public bool FallarPrimeraVez { get; init; }
    }

    private static async Task<int> InsertarVentaPendienteAsync(Guid solicitudId)
    {
        await using var conexion = new SqlConnection(Cadena);
        await conexion.OpenAsync();
        await using var comando = new SqlCommand("""
            INSERT INTO dbo.Venta (SolicitudId, ClienteId, ClienteCiNit, ClienteRazonSocial, Total, VendedorIniciales, UsuarioCreacionId)
            OUTPUT INSERTED.VentaId
            VALUES (@SolicitudId, 1, N'9999999', N'Prueba de idempotencia', 1, N'V', 2);
            """, conexion);
        comando.Parameters.AddWithValue("@SolicitudId", solicitudId);
        return (int)(await comando.ExecuteScalarAsync())!;
    }

    private static async Task<T> EscalarAsync<T>(string consulta, object id)
    {
        await using var conexion = new SqlConnection(Cadena);
        await conexion.OpenAsync();
        await using var comando = new SqlCommand(consulta, conexion);
        comando.Parameters.AddWithValue("@Id", id);
        return (T)(await comando.ExecuteScalarAsync())!;
    }

    private static async Task EjecutarAsync(string sentencia, params (string Nombre, object Valor)[] parametros)
    {
        await using var conexion = new SqlConnection(Cadena);
        await conexion.OpenAsync();
        await using var comando = new SqlCommand(sentencia, conexion);
        foreach (var (nombre, valor) in parametros)
        {
            comando.Parameters.AddWithValue(nombre, valor);
        }

        await comando.ExecuteNonQueryAsync();
    }

    private sealed class FabricaSql : IDbConnectionFactory
    {
        public System.Data.Common.DbConnection CreateConnection()
        {
            var conexion = new SqlConnection(Cadena);
            conexion.Open();
            return conexion;
        }
    }
}
