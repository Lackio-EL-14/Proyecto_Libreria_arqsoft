using MongoDB.Bson;
using MongoDB.Driver;

namespace Libreria.Servicio.Productos.Infrastructure.Mensajeria;

/// <summary>Un evento del Outbox que todavía no se publicó.</summary>
public sealed record PendienteOutbox(string Id, Guid MessageId, string RoutingKey, string Contenido, int Intentos);

/// <summary>Lectura y marcado de los pendientes del Outbox (lo usa solo el <see cref="ProcesadorOutbox"/>).</summary>
public interface IAlmacenOutbox
{
    /// <summary>Los pendientes más antiguos, en el orden en que se guardaron.</summary>
    Task<IReadOnlyList<PendienteOutbox>> ObtenerPendientesAsync(int maximo, CancellationToken cancellationToken);

    Task MarcarPublicadoAsync(string id, CancellationToken cancellationToken);

    Task RegistrarFallaAsync(string id, string error, CancellationToken cancellationToken);
}

/// <summary>
/// Adaptador MongoDB de <see cref="IAlmacenOutbox"/> sobre la colección <c>outbox</c>. La primera vez crea sus
/// índices (idempotente): <c>messageId</c> único y uno para buscar los pendientes en orden.
/// </summary>
public sealed class AlmacenOutboxMongo : IAlmacenOutbox
{
    private const int LargoMaximoError = 500;
    private static readonly SemaphoreSlim IndicesCreados = new(1, 1);
    private static bool _indicesListos;

    private readonly IMongoCollection<DocumentoOutbox> _outbox;

    public AlmacenOutboxMongo(IMongoDatabase baseDeDatos)
    {
        _outbox = baseDeDatos.GetCollection<DocumentoOutbox>(DocumentoOutbox.Coleccion);
    }

    public async Task<IReadOnlyList<PendienteOutbox>> ObtenerPendientesAsync(int maximo, CancellationToken cancellationToken)
    {
        await AsegurarIndicesAsync(cancellationToken);

        var documentos = await _outbox
            .Find(documento => documento.FechaPublicacion == null)
            .SortBy(documento => documento.Id)
            .Limit(maximo)
            .ToListAsync(cancellationToken);

        return documentos
            .Select(documento => new PendienteOutbox(
                documento.Id.ToString(),
                Guid.Parse(documento.MessageId),
                documento.RoutingKey,
                documento.Contenido,
                documento.Intentos))
            .ToList();
    }

    public Task MarcarPublicadoAsync(string id, CancellationToken cancellationToken) =>
        _outbox.UpdateOneAsync(
            documento => documento.Id == ObjectId.Parse(id) && documento.FechaPublicacion == null,
            Builders<DocumentoOutbox>.Update
                .Set(documento => documento.FechaPublicacion, DateTime.UtcNow)
                .Set(documento => documento.UltimoError, null),
            cancellationToken: cancellationToken);

    public Task RegistrarFallaAsync(string id, string error, CancellationToken cancellationToken) =>
        _outbox.UpdateOneAsync(
            documento => documento.Id == ObjectId.Parse(id),
            Builders<DocumentoOutbox>.Update
                .Inc(documento => documento.Intentos, 1)
                .Set(documento => documento.UltimoError, error.Length <= LargoMaximoError ? error : error[..LargoMaximoError]),
            cancellationToken: cancellationToken);

    private async Task AsegurarIndicesAsync(CancellationToken cancellationToken)
    {
        if (_indicesListos)
        {
            return;
        }

        await IndicesCreados.WaitAsync(cancellationToken);
        try
        {
            if (_indicesListos)
            {
                return;
            }

            await _outbox.Indexes.CreateManyAsync(
            [
                new CreateIndexModel<DocumentoOutbox>(
                    Builders<DocumentoOutbox>.IndexKeys.Ascending(documento => documento.MessageId),
                    new CreateIndexOptions { Unique = true, Name = "UQ_outbox_messageId" }),
                new CreateIndexModel<DocumentoOutbox>(
                    Builders<DocumentoOutbox>.IndexKeys
                        .Ascending(documento => documento.FechaPublicacion)
                        .Ascending(documento => documento.Id),
                    new CreateIndexOptions { Name = "IX_outbox_pendientes" })
            ], cancellationToken);

            _indicesListos = true;
        }
        finally
        {
            IndicesCreados.Release();
        }
    }
}
