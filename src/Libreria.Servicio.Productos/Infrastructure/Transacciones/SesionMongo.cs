using MongoDB.Driver;

namespace Libreria.Servicio.Productos.Infrastructure.Transacciones;

/// <summary>
/// La sesión de MongoDB con transacción de la unidad de trabajo de este <i>scope</i> (US-145). Los
/// repositorios y el Outbox pasan <see cref="Sesion"/> a sus operaciones (<c>UpdateOneAsync(Sesion, …)</c>)
/// y así todo queda en <b>una sola transacción</b>: descontar o restaurar todas las líneas, los movimientos
/// de stock, el evento y los mensajes procesados. Requiere el <i>replica set</i> <c>rs0</c> (US-141).
/// </summary>
public sealed class SesionMongo : IAsyncDisposable, IDisposable
{
    private readonly IMongoClient _cliente;
    private IClientSessionHandle? _sesion;

    public SesionMongo(IMongoClient cliente)
    {
        _cliente = cliente;
    }

    /// <summary>Hay una transacción abierta (estamos dentro de <c>IUnidadDeTrabajo.EjecutarAsync</c>).</summary>
    public bool EnTransaccion => _sesion is { IsInTransaction: true };

    /// <summary>
    /// La sesión de la transacción en curso. Fuera de una unidad de trabajo lanza: lo que debe ser atómico no
    /// puede escribirse por fuera.
    /// </summary>
    public IClientSessionHandle Sesion => EnTransaccion
        ? _sesion!
        : throw new InvalidOperationException("No hay una transacción abierta: use IUnidadDeTrabajo.EjecutarAsync.");

    internal async Task IniciarAsync(CancellationToken cancellationToken)
    {
        if (_sesion is not null)
        {
            throw new InvalidOperationException("La transacción ya está abierta.");
        }

        _sesion = await _cliente.StartSessionAsync(cancellationToken: cancellationToken);
        _sesion.StartTransaction(new TransactionOptions(
            readConcern: ReadConcern.Snapshot,
            writeConcern: WriteConcern.WMajority));
    }

    internal async Task ConfirmarAsync(CancellationToken cancellationToken)
    {
        await _sesion!.CommitTransactionAsync(cancellationToken);
        Cerrar();
    }

    internal async Task RevertirAsync()
    {
        try
        {
            if (_sesion is { IsInTransaction: true })
            {
                await _sesion.AbortTransactionAsync(CancellationToken.None);
            }
        }
        finally
        {
            Cerrar();
        }
    }

    private void Cerrar()
    {
        _sesion?.Dispose();
        _sesion = null;
    }

    public async ValueTask DisposeAsync()
    {
        await RevertirAsync();
    }

    /// <summary>Liberación síncrona (un <i>scope</i> que no se libera con <c>await</c>): aborta lo que haya quedado abierto.</summary>
    public void Dispose()
    {
        try
        {
            if (_sesion is { IsInTransaction: true })
            {
                _sesion.AbortTransaction(CancellationToken.None);
            }
        }
        finally
        {
            Cerrar();
        }
    }
}
