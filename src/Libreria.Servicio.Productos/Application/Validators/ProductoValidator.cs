using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Application.Models.Productos;

namespace Libreria.Servicio.Productos.Application.Validators;

public sealed class ProductoValidator
{
    private readonly IProductoRepository _productos;
    private readonly ICatalogoProductoRepository _catalogos;

    public ProductoValidator(
        IProductoRepository productos,
        ICatalogoProductoRepository catalogos)
    {
        _productos = productos;
        _catalogos = catalogos;
    }

    public async Task<Result> ValidarAsync(
        ProductoInput input,
        string? excluirId = null)
    {
        var errores = new Dictionary<string, string>();

        input.Nombre = Texto.Normalizar(input.Nombre);
        input.DescripcionEspecifica =
            Texto.NormalizarOpcional(input.DescripcionEspecifica);

        if (string.IsNullOrWhiteSpace(input.Nombre))
        {
            errores["Nombre"] =
                "El nombre del producto es obligatorio.";
        }

        if (input.Stock < 0)
        {
            errores["Stock"] =
                "El stock no puede ser negativo.";
        }

        if (input.PrecioVenta < 0)
        {
            errores["PrecioVenta"] =
                "El precio de venta no puede ser negativo.";
        }

        if (input.CostoAdquisicion < 0)
        {
            errores["CostoAdquisicion"] =
                "El costo de adquisición no puede ser negativo.";
        }

        if (input.EsPerecedero
            && input.FechaVencimiento is null)
        {
            errores["FechaVencimiento"] =
                "Ingrese la fecha de vencimiento del producto perecedero.";
        }

        if (!input.EsPerecedero)
        {
            input.FechaVencimiento = null;
        }

        if (!IdentificadorMongo.EsValido(input.CategoriaId))
        {
            errores["CategoriaId"] =
                "Seleccione una categoría.";
        }
        else if (!await _catalogos.ExisteCategoriaActivaAsync(
                     input.CategoriaId))
        {
            errores["CategoriaId"] =
                "La categoría seleccionada no existe o está inactiva.";
        }

        if (!IdentificadorMongo.EsValido(input.MarcaId))
        {
            errores["MarcaId"] =
                "Seleccione una marca.";
        }
        else if (!await _catalogos.ExisteMarcaActivaAsync(
                     input.MarcaId))
        {
            errores["MarcaId"] =
                "La marca seleccionada no existe o está inactiva.";
        }

        if (!string.IsNullOrWhiteSpace(input.Nombre)
            && await _productos.ExisteValorAsync(
                "Nombre",
                input.Nombre,
                excluirId))
        {
            errores["Nombre"] =
                "Ya existe un producto con ese nombre.";
        }

        return errores.Count == 0
            ? Result.Exito()
            : Result.Validacion(errores);
    }
}