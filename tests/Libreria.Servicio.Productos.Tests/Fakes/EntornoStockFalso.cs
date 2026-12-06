using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Domain.Entities;

namespace Libreria.Servicio.Productos.Tests.Fakes;

internal sealed class EntornoStockFalso :
    IStockRepository,
    IMovimientoStockRepository,
    IUnidadDeTrabajo,
    IUsuarioActual
{
    public Dictionary<string, Producto> Productos { get; } =
        new(StringComparer.Ordinal);

    public List<MovimientoStock> Movimientos { get; } = [];

    public bool EnTransaccion { get; private set; }

    public int IntentosCambio { get; private set; }

    public int? FallarEnMovimiento { get; set; }

    public int? FallarEnCambio { get; set; }

    public int? UsuarioId { get; set; } = 2;

    public string? NombreUsuario => "vendedor";

    public string? Iniciales => "V";

    public void Agregar(
        string id,
        string nombre,
        int stock,
        bool estado = true)
    {
        Productos.Add(id, new Producto
        {
            Id = id,
            Nombre = nombre,
            Stock = stock,
            Estado = estado,
            UsuarioCreacionId = 1,
            FechaCreacion = DateTime.UtcNow
        });
    }

    private static Producto Copiar(Producto producto) => new()
    {
        Id = producto.Id,
        Nombre = producto.Nombre,
        Stock = producto.Stock,
        Estado = producto.Estado,
        UsuarioCreacionId = producto.UsuarioCreacionId,
        UsuarioModificacionId = producto.UsuarioModificacionId,
        FechaCreacion = producto.FechaCreacion,
        FechaModificacion = producto.FechaModificacion
    };

    private void ExigirTransaccion(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        if (!EnTransaccion)
            throw new InvalidOperationException(
                "No existe una transacción activa.");
    }

    public Task<IReadOnlyList<Producto>> ObtenerPorIdsAsync(
        IReadOnlyCollection<string> ids,
        CancellationToken cancellationToken = default)
    {
        ExigirTransaccion(cancellationToken);

        IReadOnlyList<Producto> encontrados = ids
            .Where(Productos.ContainsKey)
            .Select(id => Copiar(Productos[id]))
            .ToArray();

        return Task.FromResult(encontrados);
    }

    public Task<bool> AplicarCambioAsync(
        string productoId,
        int cantidad,
        TipoMovimientoStock tipo,
        int usuarioId,
        DateTime fecha,
        CancellationToken cancellationToken = default)
    {
        ExigirTransaccion(cancellationToken);

        IntentosCambio++;

        if (IntentosCambio == FallarEnCambio)
            return Task.FromResult(false);

        if (!Productos.TryGetValue(productoId, out var producto))
            return Task.FromResult(false);

        if (cantidad <= 0 || usuarioId <= 0)
            throw new ArgumentOutOfRangeException();

        if (tipo == TipoMovimientoStock.Venta)
        {
            if (!producto.Estado || producto.Stock < cantidad)
                return Task.FromResult(false);

            producto.Stock -= cantidad;
        }
        else if (tipo == TipoMovimientoStock.Anulacion)
        {
            if (producto.Stock < 0 ||
                (long)producto.Stock + cantidad > int.MaxValue)
            {
                return Task.FromResult(false);
            }

            producto.Stock += cantidad;
        }
        else
        {
            throw new ArgumentOutOfRangeException(nameof(tipo));
        }

        producto.UsuarioModificacionId = usuarioId;
        producto.FechaModificacion = fecha;

        return Task.FromResult(true);
    }

    public Task RegistrarAsync(
        MovimientoStock movimiento,
        CancellationToken cancellationToken = default)
    {
        ExigirTransaccion(cancellationToken);

        if (Movimientos.Count + 1 == FallarEnMovimiento)
        {
            throw new InvalidOperationException(
                "Falla simulada al registrar el movimiento.");
        }

        Movimientos.Add(movimiento);

        return Task.CompletedTask;
    }

    public async Task<TResultado> EjecutarAsync<TResultado>(
        Func<CancellationToken, Task<TResultado>> operacion,
        CancellationToken cancellationToken = default)
        where TResultado : Result
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (EnTransaccion)
            return await operacion(cancellationToken);

        var productosAnteriores = Productos.ToDictionary(
            par => par.Key,
            par => Copiar(par.Value),
            StringComparer.Ordinal);

        var movimientosAnteriores = Movimientos.ToArray();

        EnTransaccion = true;
        var confirmado = false;

        try
        {
            var resultado = await operacion(cancellationToken);

            confirmado = resultado.IsSuccess;

            return resultado;
        }
        finally
        {
            if (!confirmado)
            {
                Productos.Clear();

                foreach (var par in productosAnteriores)
                    Productos.Add(par.Key, par.Value);

                Movimientos.Clear();
                Movimientos.AddRange(movimientosAnteriores);
            }

            EnTransaccion = false;
        }
    }
}
