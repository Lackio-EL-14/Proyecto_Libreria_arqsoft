using System.Data;
using Libreria.Servicio.Ventas.Application.Ports.Secondary;
using Libreria.Servicio.Ventas.Infrastructure.Connection;
using Microsoft.Data.SqlClient;

namespace Libreria.Servicio.Ventas.Infrastructure.Mensajeria;

/// <summary>
/// Adaptador SQL Server de <see cref="IMensajesProcesados"/> (US-146) sobre <c>dbo.MensajesProcesados</c>
/// (clave primaria <c>MessageId</c>), con la conexión y la transacción de la unidad de trabajo.
/// </summary>
public sealed class MensajesProcesadosSql : IMensajesProcesados
{
    private const int ClaveDuplicada = 2627;
    private const int IndiceUnicoDuplicado = 2601;

    private readonly SesionSql _sesion;

    public MensajesProcesadosSql(SesionSql sesion)
    {
        _sesion = sesion;
    }

    public async Task<bool> RegistrarAsync(Guid messageId, string routingKey, CancellationToken cancellationToken = default)
    {
        if (!_sesion.EnTransaccion)
        {
            throw new InvalidOperationException(
                "Los mensajes procesados se registran dentro de una transacción (IUnidadDeTrabajo.EjecutarAsync), junto con el cambio.");
        }

        await using var comando = _sesion.CrearComando();

        // UPDLOCK + HOLDLOCK: si otra copia del mismo mensaje se está procesando, esta espera a que termine y
        // después ve la fila; así nunca se procesan las dos.
        comando.CommandText = """
            INSERT INTO dbo.MensajesProcesados (MessageId, RoutingKey)
            SELECT @MessageId, @RoutingKey
            WHERE NOT EXISTS (
                SELECT 1 FROM dbo.MensajesProcesados WITH (UPDLOCK, HOLDLOCK)
                WHERE MessageId = @MessageId);
            """;

        var id = comando.CreateParameter();
        id.ParameterName = "@MessageId";
        id.DbType = DbType.Guid;
        id.Value = messageId;
        comando.Parameters.Add(id);

        var clave = comando.CreateParameter();
        clave.ParameterName = "@RoutingKey";
        clave.DbType = DbType.String;
        clave.Size = 100;
        clave.Value = routingKey;
        comando.Parameters.Add(clave);

        try
        {
            return await comando.ExecuteNonQueryAsync(cancellationToken) == 1;
        }
        catch (SqlException excepcion) when (excepcion.Number is ClaveDuplicada or IndiceUnicoDuplicado)
        {
            return false;
        }
    }
}
