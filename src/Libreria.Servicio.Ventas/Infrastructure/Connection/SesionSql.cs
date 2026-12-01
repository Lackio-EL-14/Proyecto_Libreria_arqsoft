using System.Data;
using System.Data.Common;

namespace Libreria.Servicio.Ventas.Infrastructure.Connection;

/// <summary>
/// La conexión y la transacción de la unidad de trabajo de este <i>scope</i> (US-145). Los repositorios y el
/// Outbox piden sus comandos aquí, así comparten <b>una sola conexión y una sola transacción</b> (sin
/// <c>TransactionScope</c>, que con dos conexiones abiertas se promovería a distribuida y en Linux falla).
/// </summary>
public sealed class SesionSql : IAsyncDisposable, IDisposable
{
    private readonly IDbConnectionFactory _conexiones;
    private DbConnection? _conexion;
    private DbTransaction? _transaccion;

    public SesionSql(IDbConnectionFactory conexiones)
    {
        _conexiones = conexiones;
    }

    /// <summary>Hay una transacción abierta (estamos dentro de <c>IUnidadDeTrabajo.EjecutarAsync</c>).</summary>
    public bool EnTransaccion => _transaccion is not null;

    /// <summary>
    /// Un comando enlazado a la conexión y la transacción de la unidad de trabajo. Fuera de una unidad de
    /// trabajo lanza: lo que debe ser atómico no puede escribirse por fuera.
    /// </summary>
    public DbCommand CrearComando()
    {
        if (_conexion is null || _transaccion is null)
        {
            throw new InvalidOperationException(
                "No hay una transacción abierta: use IUnidadDeTrabajo.EjecutarAsync.");
        }

        var comando = _conexion.CreateCommand();
        comando.Transaction = _transaccion;
        return comando;
    }

    internal async Task IniciarAsync(CancellationToken cancellationToken)
    {
        if (_transaccion is not null)
        {
            throw new InvalidOperationException("La transacción ya está abierta.");
        }

        _conexion = _conexiones.CreateConnection();
        _transaccion = await _conexion.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
    }

    internal async Task ConfirmarAsync(CancellationToken cancellationToken)
    {
        await _transaccion!.CommitAsync(cancellationToken);
        await CerrarAsync();
    }

    internal async Task RevertirAsync()
    {
        try
        {
            if (_transaccion is not null)
            {
                await _transaccion.RollbackAsync(CancellationToken.None);
            }
        }
        finally
        {
            await CerrarAsync();
        }
    }

    private async Task CerrarAsync()
    {
        if (_transaccion is not null)
        {
            await _transaccion.DisposeAsync();
            _transaccion = null;
        }

        if (_conexion is not null)
        {
            await _conexion.DisposeAsync();
            _conexion = null;
        }
    }

    public async ValueTask DisposeAsync() => await CerrarAsync();

    /// <summary>Liberación síncrona (un <i>scope</i> que no se libera con <c>await</c>). Sin commit, SQL Server revierte.</summary>
    public void Dispose()
    {
        _transaccion?.Dispose();
        _transaccion = null;
        _conexion?.Dispose();
        _conexion = null;
    }
}
