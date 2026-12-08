using System.Text;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria.Eventos;
using Libreria.Servicio.Ventas.Domain;
using Libreria.Servicio.Ventas.Infrastructure.Connection;
using Libreria.Servicio.Ventas.Infrastructure.Mensajeria;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Libreria.Servicio.Ventas.Tests.Mensajeria;

/// <summary>
/// Prueba de integración contra <c>ventas-db</c>. Se omite salvo que <c>VENTAS_DB_PRUEBAS=1</c> y
/// <c>ConnectionStrings__VentasDb</c> estén en el entorno.
/// </summary>
public sealed class VentasDbFactAttribute : FactAttribute
{
    public VentasDbFactAttribute(bool tambienRabbitMq = false)
    {
        if (Environment.GetEnvironmentVariable("VENTAS_DB_PRUEBAS") != "1"
            || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ConnectionStrings__VentasDb")))
        {
            Skip = "Defina VENTAS_DB_PRUEBAS=1 y ConnectionStrings__VentasDb para probar contra ventas-db.";
        }
        else if (tambienRabbitMq && new RabbitFactAttribute().Skip is { } motivo)
        {
            Skip = motivo;
        }
    }
}

/// <summary>
/// US-145 contra SQL Server y RabbitMQ reales: el evento se guarda en la misma transacción que el cambio
/// (commit juntos, rollback juntos) y, si RabbitMQ no está, espera en el outbox hasta que vuelve.
/// </summary>
[Collection(VentasDbColeccion.Nombre)]
public sealed class OutboxSqlServerTests
{
    private static string Cadena => Environment.GetEnvironmentVariable("ConnectionStrings__VentasDb")!;

    [VentasDbFact]
    public async Task El_cambio_y_su_evento_se_confirman_juntos()
    {
        var solicitudId = Guid.NewGuid();
        var messageId = Guid.NewGuid();

        try
        {
            var resultado = await EnUnidadDeTrabajoAsync(async (sesion, outbox, ct) =>
            {
                await InsertarVentaDePruebaAsync(sesion, solicitudId, ct);
                await outbox.GuardarAsync(Evento(messageId), ct);
                return Result.Success();
            });

            Assert.True(resultado.IsSuccess);
            Assert.Equal(1, await ContarAsync("dbo.Venta", "SolicitudId", solicitudId));
            Assert.Equal(1, await ContarAsync("dbo.Outbox", "MessageId", messageId));
        }
        finally
        {
            await LimpiarAsync(solicitudId, messageId);
        }
    }

    [VentasDbFact]
    public async Task Si_el_caso_de_uso_devuelve_error_no_queda_ni_el_cambio_ni_el_evento()
    {
        var solicitudId = Guid.NewGuid();
        var messageId = Guid.NewGuid();

        var resultado = await EnUnidadDeTrabajoAsync(async (sesion, outbox, ct) =>
        {
            await InsertarVentaDePruebaAsync(sesion, solicitudId, ct);
            await outbox.GuardarAsync(Evento(messageId), ct);
            return Result.Error("Regla de negocio incumplida.");
        });

        Assert.True(resultado.IsError);
        Assert.Equal(0, await ContarAsync("dbo.Venta", "SolicitudId", solicitudId));
        Assert.Equal(0, await ContarAsync("dbo.Outbox", "MessageId", messageId));
    }

    [VentasDbFact]
    public async Task Si_algo_lanza_a_mitad_de_camino_no_queda_ni_el_cambio_ni_el_evento()
    {
        var solicitudId = Guid.NewGuid();
        var messageId = Guid.NewGuid();

        await Assert.ThrowsAsync<InvalidOperationException>(() => EnUnidadDeTrabajoAsync<Result>(async (sesion, outbox, ct) =>
        {
            await InsertarVentaDePruebaAsync(sesion, solicitudId, ct);
            await outbox.GuardarAsync(Evento(messageId), ct);
            throw new InvalidOperationException("Falla inesperada.");
        }));

        Assert.Equal(0, await ContarAsync("dbo.Venta", "SolicitudId", solicitudId));
        Assert.Equal(0, await ContarAsync("dbo.Outbox", "MessageId", messageId));
    }

    [VentasDbFact(tambienRabbitMq: true)]
    public async Task Con_RabbitMQ_caido_el_evento_espera_en_el_outbox_y_al_volver_se_publica_solo()
    {
        var messageId = Guid.NewGuid();
        var routingKey = $"prueba.outbox.{Guid.NewGuid():N}";
        var cola = $"pruebas.outbox.{Guid.NewGuid():N}";
        using var conexionReal = new ConexionRabbitMq(Opciones(puerto: 5672));
        using (var canal = conexionReal.Obtener().CreateModel())
        {
            TopologiaSaga.DeclararExchanges(canal, TopologiaSaga.ExchangePorDefecto);
            canal.QueueDeclare(cola, durable: false, exclusive: false, autoDelete: true);
            canal.QueueBind(cola, TopologiaSaga.ExchangePorDefecto, routingKey);
        }

        try
        {
            await EnUnidadDeTrabajoAsync(async (_, outbox, ct) =>
            {
                await outbox.GuardarAsync(new MensajeSalida(messageId, routingKey, Evento(messageId).ContenidoJson), ct);
                return Result.Success();
            });

            // RabbitMQ "caído": nada escucha en el puerto 1.
            using (var conexionCaida = new ConexionRabbitMq(Opciones(puerto: 1)))
            using (var publicadorCaido = new RabbitMqEventPublisher(conexionCaida, Opciones(puerto: 1)))
            {
                await Procesador(publicadorCaido).ProcesarLoteAsync(CancellationToken.None);
            }

            var (publicado, intentos) = await EstadoAsync(messageId);
            Assert.False(publicado);
            Assert.True(intentos >= 1);

            // RabbitMQ vuelve: el siguiente lote lo publica y llega a la cola.
            using (var publicador = new RabbitMqEventPublisher(conexionReal, Opciones(puerto: 5672)))
            {
                await Procesador(publicador).ProcesarLoteAsync(CancellationToken.None);
            }

            Assert.True((await EstadoAsync(messageId)).Publicado);
            using var lectura = conexionReal.Obtener().CreateModel();
            var recibido = lectura.BasicGet(cola, autoAck: true);
            Assert.NotNull(recibido);
            Assert.Equal(messageId.ToString("D"), recibido.BasicProperties.MessageId);
            Assert.True(recibido.BasicProperties.Persistent);
            Assert.Contains(messageId.ToString(), Encoding.UTF8.GetString(recibido.Body.Span));
        }
        finally
        {
            await LimpiarAsync(Guid.Empty, messageId);
            using var canal = conexionReal.Obtener().CreateModel();
            canal.QueueDelete(cola);
        }
    }

    private static ProcesadorOutbox Procesador(RabbitMqEventPublisher publicador) =>
        new(new AlmacenOutboxSql(new FabricaSql()), publicador, NullLogger<ProcesadorOutbox>.Instance);

    private static IOptions<OpcionesRabbitMq> Opciones(int puerto) => Options.Create(new OpcionesRabbitMq
    {
        Host = "localhost",
        Port = puerto,
        User = Environment.GetEnvironmentVariable("RabbitMQ__User") ?? "sin-usuario",
        Password = Environment.GetEnvironmentVariable("RabbitMQ__Password") ?? "sin-clave"
    });

    private static MensajeSalida Evento(Guid messageId) =>
        MensajeSalida.Crear(RoutingKeysSaga.VentaRegistrada, new VentaRegistrada(
            messageId, 1, 2, "vendedor", DateTime.UtcNow, [new LineaEvento("6750d0000000000000000001", 1)]));

    private static async Task<T> EnUnidadDeTrabajoAsync<T>(
        Func<SesionSql, OutboxSql, CancellationToken, Task<T>> operacion)
        where T : Result
    {
        await using var sesion = new SesionSql(new FabricaSql());
        var outbox = new OutboxSql(sesion);
        return await new UnidadDeTrabajoSql(sesion).EjecutarAsync(ct => operacion(sesion, outbox, ct));
    }

    private static async Task InsertarVentaDePruebaAsync(SesionSql sesion, Guid solicitudId, CancellationToken ct)
    {
        await using var comando = sesion.CrearComando();
        comando.CommandText = """
            INSERT INTO dbo.Venta (SolicitudId, ClienteId, ClienteCiNit, ClienteRazonSocial, Total, VendedorIniciales, UsuarioCreacionId)
            VALUES (@SolicitudId, 1, N'9999999', N'Prueba de outbox', 1, N'V', 2);
            """;
        comando.Parameters.Add(new SqlParameter("@SolicitudId", solicitudId));
        await comando.ExecuteNonQueryAsync(ct);
    }

    private static async Task<int> ContarAsync(string tabla, string columna, Guid valor)
    {
        await using var conexion = new SqlConnection(Cadena);
        await conexion.OpenAsync();
        await using var comando = new SqlCommand($"SELECT COUNT(1) FROM {tabla} WHERE {columna} = @Valor;", conexion);
        comando.Parameters.AddWithValue("@Valor", valor);
        return (int)(await comando.ExecuteScalarAsync())!;
    }

    private static async Task<(bool Publicado, int Intentos)> EstadoAsync(Guid messageId)
    {
        await using var conexion = new SqlConnection(Cadena);
        await conexion.OpenAsync();
        await using var comando = new SqlCommand(
            "SELECT CASE WHEN FechaPublicacion IS NULL THEN 0 ELSE 1 END, Intentos FROM dbo.Outbox WHERE MessageId = @Id;", conexion);
        comando.Parameters.AddWithValue("@Id", messageId);
        await using var lector = await comando.ExecuteReaderAsync();
        await lector.ReadAsync();
        return (lector.GetInt32(0) == 1, lector.GetInt32(1));
    }

    private static async Task LimpiarAsync(Guid solicitudId, Guid messageId)
    {
        await using var conexion = new SqlConnection(Cadena);
        await conexion.OpenAsync();
        await using var comando = new SqlCommand(
            "DELETE FROM dbo.Outbox WHERE MessageId = @MessageId; DELETE FROM dbo.Venta WHERE SolicitudId = @SolicitudId;", conexion);
        comando.Parameters.AddWithValue("@MessageId", messageId);
        comando.Parameters.AddWithValue("@SolicitudId", solicitudId);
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
