using System.Data;
using System.Data.Common;
using Libreria.Servicio.Ventas.Infrastructure.Connection;

namespace Libreria.Servicio.Ventas.Infrastructure.Mensajeria;

/// <summary>Un evento del Outbox que todavía no se publicó.</summary>
public sealed record PendienteOutbox(long Id, Guid MessageId, string RoutingKey, string Contenido, int Intentos);

/// <summary>Lectura y marcado de los pendientes del Outbox (lo usa solo el <see cref="ProcesadorOutbox"/>).</summary>
public interface IAlmacenOutbox
{
    /// <summary>Los pendientes más antiguos, en el orden en que se guardaron.</summary>
    Task<IReadOnlyList<PendienteOutbox>> ObtenerPendientesAsync(int maximo, CancellationToken cancellationToken);

    Task MarcarPublicadoAsync(long id, CancellationToken cancellationToken);

    Task RegistrarFallaAsync(long id, string error, CancellationToken cancellationToken);
}

/// <summary>Adaptador SQL Server de <see cref="IAlmacenOutbox"/> sobre <c>dbo.Outbox</c>.</summary>
public sealed class AlmacenOutboxSql : IAlmacenOutbox
{
    private const int LargoMaximoError = 500;

    private readonly IDbConnectionFactory _conexiones;

    public AlmacenOutboxSql(IDbConnectionFactory conexiones)
    {
        _conexiones = conexiones;
    }

    public async Task<IReadOnlyList<PendienteOutbox>> ObtenerPendientesAsync(int maximo, CancellationToken cancellationToken)
    {
        await using var conexion = _conexiones.CreateConnection();
        await using var comando = conexion.CreateCommand();
        comando.CommandText = """
            SELECT TOP (@Maximo) OutboxId, MessageId, RoutingKey, Contenido, Intentos
            FROM dbo.Outbox
            WHERE FechaPublicacion IS NULL
            ORDER BY OutboxId;
            """;
        Agregar(comando, "@Maximo", maximo, DbType.Int32);

        var pendientes = new List<PendienteOutbox>();
        await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
        while (await lector.ReadAsync(cancellationToken))
        {
            pendientes.Add(new PendienteOutbox(
                lector.GetInt64(0),
                lector.GetGuid(1),
                lector.GetString(2),
                lector.GetString(3),
                lector.GetInt32(4)));
        }

        return pendientes;
    }

    public async Task MarcarPublicadoAsync(long id, CancellationToken cancellationToken)
    {
        await using var conexion = _conexiones.CreateConnection();
        await using var comando = conexion.CreateCommand();
        comando.CommandText = """
            UPDATE dbo.Outbox
            SET FechaPublicacion = SYSUTCDATETIME(), UltimoError = NULL
            WHERE OutboxId = @Id AND FechaPublicacion IS NULL;
            """;
        Agregar(comando, "@Id", id, DbType.Int64);
        await comando.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task RegistrarFallaAsync(long id, string error, CancellationToken cancellationToken)
    {
        await using var conexion = _conexiones.CreateConnection();
        await using var comando = conexion.CreateCommand();
        comando.CommandText = """
            UPDATE dbo.Outbox
            SET Intentos = Intentos + 1, UltimoError = @Error
            WHERE OutboxId = @Id;
            """;
        Agregar(comando, "@Id", id, DbType.Int64);
        Agregar(comando, "@Error", Recortar(error), DbType.String, LargoMaximoError);
        await comando.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string Recortar(string error) =>
        error.Length <= LargoMaximoError ? error : error[..LargoMaximoError];

    private static void Agregar(DbCommand comando, string nombre, object valor, DbType tipo, int? largo = null)
    {
        var parametro = comando.CreateParameter();
        parametro.ParameterName = nombre;
        parametro.Value = valor;
        parametro.DbType = tipo;
        if (largo.HasValue)
        {
            parametro.Size = largo.Value;
        }

        comando.Parameters.Add(parametro);
    }
}
