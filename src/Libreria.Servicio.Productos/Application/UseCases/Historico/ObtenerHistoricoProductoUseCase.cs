using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Application.Factories;
using Libreria.Servicio.Productos.Application.Models.Historico;

namespace Libreria.Servicio.Productos.Application.UseCases.Historico;

public sealed class ObtenerHistoricoProductoUseCase
{
    private readonly HistoricoRepositoryFactory _factory;

    public ObtenerHistoricoProductoUseCase(
        HistoricoRepositoryFactory factory)
    {
        _factory = factory;
    }

    public async Task<Result<HistoricoProducto>> EjecutarAsync(
        string productoId)
    {
        if (!IdentificadorMongo.EsValido(productoId))
        {
            return Result<HistoricoProducto>.Fallo(
                Result.Validacion(
                    "ProductoId",
                    "Seleccione un producto válido."));
        }

        var repository = _factory.CrearRepositorio();

        var producto =
            await repository.ObtenerProductoAsync(
                productoId);

        if (producto is null)
        {
            return Result<HistoricoProducto>.Fallo(
                Result.NoEncontrado(
                    "El producto no existe."));
        }

        var registros =
            await repository.ObtenerHistoricoAsync(
                productoId);

        // Calculamos costo anterior y variación cronológicamente.
        var ordenados = registros
            .OrderBy(item => item.FechaVigencia)
            .ToList();

        var historial =
            new List<HistoricoCostoItem>();

        decimal? costoAnterior = null;

        foreach (var item in ordenados)
        {
            var variacion = costoAnterior.HasValue
                ? item.CostoAdquisicion - costoAnterior.Value
                : (decimal?)null;

            historial.Add(
                new HistoricoCostoItem(
                    item.FechaVigencia,
                    item.CostoAdquisicion,
                    costoAnterior,
                    variacion,
                    item.FechaVencimiento,
                    item.Motivo,
                    item.UsuarioCreacionId <= 0
                        ? null
                        : item.UsuarioCreacionId.ToString()));

            costoAnterior = item.CostoAdquisicion;
        }

        // En pantalla mostramos lo más reciente primero.
        historial.Reverse();

        return Result<HistoricoProducto>.Exito(
            new HistoricoProducto(
                producto.Id,
                producto.Nombre,
                producto.Estado,
                historial));
    }
}