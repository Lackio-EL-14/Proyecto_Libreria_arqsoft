using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Domain;

namespace Libreria.Servicio.Productos.Application.UseCases.Productos;

public sealed class CambiarEstadoProductoUseCase
{
    private readonly IUsuarioActual _usuarioActual;
    private readonly IProductoRepository _productos;

    public CambiarEstadoProductoUseCase(
        IProductoRepository productos,
        IUsuarioActual usuarioActual)
    {
        _usuarioActual = usuarioActual;
        _productos = productos;
    }

    public async Task<Result> EjecutarAsync(
        string id,
        bool nuevoEstado)
    {
        if (!IdentificadorMongo.EsValido(id))
        {
            return Result.Validacion(
                nameof(id),
                "El identificador debe tener 24 caracteres hexadecimales en minúscula.");
        }

        if (_usuarioActual.UsuarioId is not int usuarioId || usuarioId <= 0)
        {
            return Result.Validacion(
                nameof(IUsuarioActual.UsuarioId),
                "No se pudo identificar al usuario que realiza la operación.");
        }

        var actual =
            await _productos.ObtenerPorIdAsync(
                id,
                !nuevoEstado);

        if (actual is null)
        {
            return Result.NoEncontrado(
                "El producto no existe o ya tiene ese estado.");
        }

        var cambiado =
            await _productos.CambiarEstadoAsync(
                id,
                nuevoEstado);

        return cambiado
            ? Result.Exito()
            : Result.Conflicto(
                "Estado",
                "No fue posible cambiar el estado del producto.");
    }
}