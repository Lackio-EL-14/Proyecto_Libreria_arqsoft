using System.Data;
using System.Data.Common;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria;
using Libreria.Servicio.Ventas.Application.Ports.Secondary;
using Libreria.Servicio.Ventas.Infrastructure.Connection;

namespace Libreria.Servicio.Ventas.Infrastructure.Mensajeria;

/// <summary>
/// Adaptador SQL Server de <see cref="IOutbox"/> (US-145): inserta el evento en <c>dbo.Outbox</c> con la
/// <b>misma conexión y transacción</b> de la unidad de trabajo (<see cref="SesionSql"/>).
/// </summary>
public sealed class OutboxSql : IOutbox
{
    private readonly SesionSql _sesion;

    public OutboxSql(SesionSql sesion)
    {
        _sesion = sesion;
    }

    public async Task GuardarAsync(MensajeSalida mensaje, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mensaje);

        if (!_sesion.EnTransaccion)
        {
            throw new InvalidOperationException(
                "El outbox solo se escribe dentro de una transacción (IUnidadDeTrabajo.EjecutarAsync), junto con el cambio que avisa.");
        }

        await using var comando = _sesion.CrearComando();
        comando.CommandText = """
            INSERT INTO dbo.Outbox (MessageId, RoutingKey, Contenido)
            VALUES (@MessageId, @RoutingKey, @Contenido);
            """;
        Agregar(comando, "@MessageId", mensaje.MessageId, DbType.Guid);
        Agregar(comando, "@RoutingKey", mensaje.RoutingKey, DbType.String, 100);
        Agregar(comando, "@Contenido", mensaje.ContenidoJson, DbType.String, -1);

        await comando.ExecuteNonQueryAsync(cancellationToken);
    }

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
