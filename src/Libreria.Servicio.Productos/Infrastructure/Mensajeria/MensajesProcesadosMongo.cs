using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Infrastructure.Transacciones;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;

namespace Libreria.Servicio.Productos.Infrastructure.Mensajeria;

/// <summary>Un mensaje ya procesado (colección <c>mensajesProcesados</c>, US-146).</summary>
public sealed class DocumentoMensajeProcesado
{
    public const string Coleccion = "mensajesProcesados";

    [BsonId]
    public ObjectId Id { get; set; }

    /// <summary>El <c>messageId</c> del evento (como texto); índice único.</summary>
    [BsonElement("messageId")]
    public string MessageId { get; set; } = string.Empty;

    [BsonElement("routingKey")]
    public string RoutingKey { get; set; } = string.Empty;

    [BsonElement("fechaProcesado")]
    public DateTime FechaProcesado { get; set; }
}

/// <summary>
/// Adaptador MongoDB de <see cref="IMensajesProcesados"/> (US-146): inserta el <c>messageId</c> en
/// <c>mensajesProcesados</c> con la sesión de la transacción en curso (<see cref="SesionMongo"/>). El índice
/// único lo crea <see cref="PrepararAsync"/> antes de consumir (no se puede crear dentro de una transacción).
/// </summary>
public sealed class MensajesProcesadosMongo : IMensajesProcesados
{
    private readonly SesionMongo _sesion;
    private readonly IMongoCollection<DocumentoMensajeProcesado> _procesados;

    public MensajesProcesadosMongo(SesionMongo sesion, IMongoDatabase baseDeDatos)
    {
        _sesion = sesion;
        _procesados = baseDeDatos.GetCollection<DocumentoMensajeProcesado>(DocumentoMensajeProcesado.Coleccion);
    }

    public async Task<bool> RegistrarAsync(Guid messageId, string routingKey, CancellationToken cancellationToken = default)
    {
        if (!_sesion.EnTransaccion)
        {
            throw new InvalidOperationException(
                "Los mensajes procesados se registran dentro de una transacción (IUnidadDeTrabajo.EjecutarAsync), junto con el cambio.");
        }

        var id = messageId.ToString("D");

        // Se consulta primero para no provocar un error de escritura, que en Mongo aborta la transacción.
        var yaProcesado = await _procesados
            .Find(_sesion.Sesion, documento => documento.MessageId == id)
            .AnyAsync(cancellationToken);
        if (yaProcesado)
        {
            return false;
        }

        try
        {
            await _procesados.InsertOneAsync(
                _sesion.Sesion,
                new DocumentoMensajeProcesado
                {
                    Id = ObjectId.GenerateNewId(),
                    MessageId = id,
                    RoutingKey = routingKey,
                    FechaProcesado = DateTime.UtcNow
                },
                cancellationToken: cancellationToken);
            return true;
        }
        catch (MongoWriteException excepcion) when (excepcion.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            // Otra copia del mismo mensaje se registró al mismo tiempo: el índice único la frenó.
            return false;
        }
    }

    public async Task PrepararAsync(CancellationToken cancellationToken = default)
    {
        await _procesados.Indexes.CreateOneAsync(
            new CreateIndexModel<DocumentoMensajeProcesado>(
                Builders<DocumentoMensajeProcesado>.IndexKeys.Ascending(documento => documento.MessageId),
                new CreateIndexOptions { Unique = true, Name = "UQ_mensajesProcesados_messageId" }),
            cancellationToken: cancellationToken);
    }
}
