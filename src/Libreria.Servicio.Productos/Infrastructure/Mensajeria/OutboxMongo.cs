using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Application.Mensajeria;
using Libreria.Servicio.Productos.Infrastructure.Transacciones;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;

namespace Libreria.Servicio.Productos.Infrastructure.Mensajeria;

/// <summary>Un evento en la colección <c>outbox</c> (US-145).</summary>
public sealed class DocumentoOutbox
{
    public const string Coleccion = "outbox";

    [BsonId]
    public ObjectId Id { get; set; }

    /// <summary>El mismo GUID del campo <c>messageId</c> del cuerpo (como texto).</summary>
    [BsonElement("messageId")]
    public string MessageId { get; set; } = string.Empty;

    [BsonElement("routingKey")]
    public string RoutingKey { get; set; } = string.Empty;

    [BsonElement("contenido")]
    public string Contenido { get; set; } = string.Empty;

    [BsonElement("fechaCreacion")]
    public DateTime FechaCreacion { get; set; }

    [BsonElement("fechaPublicacion")]
    public DateTime? FechaPublicacion { get; set; }

    [BsonElement("intentos")]
    public int Intentos { get; set; }

    [BsonElement("ultimoError")]
    public string? UltimoError { get; set; }
}

/// <summary>
/// Adaptador MongoDB de <see cref="IOutbox"/> (US-145): inserta el evento en la colección <c>outbox</c> con la
/// <b>misma sesión y transacción</b> de la unidad de trabajo (<see cref="SesionMongo"/>).
/// </summary>
public sealed class OutboxMongo : IOutbox
{
    private readonly SesionMongo _sesion;
    private readonly IMongoCollection<DocumentoOutbox> _outbox;

    public OutboxMongo(SesionMongo sesion, IMongoDatabase baseDeDatos)
    {
        _sesion = sesion;
        _outbox = baseDeDatos.GetCollection<DocumentoOutbox>(DocumentoOutbox.Coleccion);
    }

    public Task GuardarAsync(MensajeSalida mensaje, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mensaje);

        if (!_sesion.EnTransaccion)
        {
            throw new InvalidOperationException(
                "El outbox solo se escribe dentro de una transacción (IUnidadDeTrabajo.EjecutarAsync), junto con el cambio que avisa.");
        }

        return _outbox.InsertOneAsync(
            _sesion.Sesion,
            new DocumentoOutbox
            {
                Id = ObjectId.GenerateNewId(),
                MessageId = mensaje.MessageId.ToString("D"),
                RoutingKey = mensaje.RoutingKey,
                Contenido = mensaje.ContenidoJson,
                FechaCreacion = DateTime.UtcNow
            },
            cancellationToken: cancellationToken);
    }
}
