using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Application.Mensajeria.Eventos;
using Libreria.Servicio.Productos.Application.Models.Stock;
using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Domain.Entities;

namespace Libreria.Servicio.Productos.Application.UseCases.Stock;

/// <summary>
/// Lógica compartida por el descuento y la restauración.
/// Valida todas las líneas antes de realizar escrituras.
/// </summary>
internal static class OperacionStockVenta
{
    internal static async Task<ResultadoStock> EjecutarAsync(
        IStockRepository stock,
        IMovimientoStockRepository movimientos,
        IUnidadDeTrabajo unidadDeTrabajo,
        IUsuarioActual usuarioActual,
        int ventaId,
        Guid messageId,
        IReadOnlyList<LineaEvento>? lineas,
        TipoMovimientoStock tipo,
        CancellationToken cancellationToken)
    {
        var errores = new Dictionary<string, string>(
            StringComparer.Ordinal);

        if (ventaId <= 0)
            errores["ventaId"] = "El identificador de venta no es válido.";

        if (messageId == Guid.Empty)
            errores["messageId"] = "El identificador del mensaje no es válido.";

        var usuarioId = usuarioActual.UsuarioId.GetValueOrDefault();

        if (usuarioId <= 0)
            errores["usuarioId"] = "No existe un usuario válido para la operación.";

        if (lineas is null || lineas.Count == 0)
            errores["lineas"] = "La venta debe contener al menos un producto.";

        var cantidades = new Dictionary<string, long>(
            StringComparer.Ordinal);

        if (lineas is not null)
        {
            for (var i = 0; i < lineas.Count; i++)
            {
                var linea = lineas[i];

                if (linea is null ||
                    !IdentificadorMongo.EsValido(linea.ProductoId))
                {
                    errores[$"lineas[{i}]"] =
                        "El identificador del producto no es válido.";

                    continue;
                }

                if (linea.Cantidad <= 0)
                {
                    errores[linea.ProductoId] =
                        "La cantidad solicitada debe ser mayor a cero.";

                    continue;
                }

                cantidades[linea.ProductoId] =
                    cantidades.GetValueOrDefault(linea.ProductoId)
                    + linea.Cantidad;
            }
        }

        foreach (var (productoId, cantidad) in cantidades)
        {
            if (cantidad > int.MaxValue)
            {
                errores[productoId] =
                    "La cantidad total solicitada excede el máximo permitido.";
            }
        }

        if (errores.Count > 0)
        {
            return ResultadoStock.Rechazado(
                errores,
                TipoError.Validacion);
        }

        return await unidadDeTrabajo.EjecutarAsync(async ct =>
        {
            var productos = await stock.ObtenerPorIdsAsync(
                cantidades.Keys.ToArray(), ct);

            var porId = productos.ToDictionary(
                producto => producto.Id,
                StringComparer.Ordinal);

            // Primera etapa: validar todas las líneas.
            // Todavía no se modifica ningún documento.
            foreach (var (productoId, cantidad) in cantidades)
            {
                if (!porId.TryGetValue(productoId, out var producto))
                {
                    errores[productoId] =
                        $"No existe el producto con Id «{productoId}».";

                    continue;
                }

                if (producto.Stock < 0)
                {
                    errores[productoId] =
                        $"El stock de «{producto.Nombre}» no es válido.";

                    continue;
                }

                if (tipo == TipoMovimientoStock.Venta)
                {
                    if (!producto.Estado)
                    {
                        errores[productoId] =
                            $"El producto «{producto.Nombre}» está inactivo.";
                    }
                    else if (producto.Stock < cantidad)
                    {
                        errores[productoId] =
                            $"Stock insuficiente para «{producto.Nombre}»: " +
                            $"hay {producto.Stock} y se pidieron {cantidad}.";
                    }
                }
                else if (producto.Stock + cantidad > int.MaxValue)
                {
                    errores[productoId] =
                        $"La restauración de «{producto.Nombre}» " +
                        "excede el stock máximo permitido.";
                }
            }

            if (errores.Count > 0)
                return ResultadoStock.Rechazado(errores);

            // Segunda etapa: todas las líneas fueron validadas.
            var fecha = DateTime.UtcNow;

            foreach (var (productoId, cantidad) in cantidades
                .OrderBy(par => par.Key, StringComparer.Ordinal))
            {
                var cantidadEntera = checked((int)cantidad);

                var actualizado = await stock.AplicarCambioAsync(
                    productoId,
                    cantidadEntera,
                    tipo,
                    usuarioId,
                    fecha,
                    ct);

                if (!actualizado)
                {
                    // Después de comenzar las escrituras no se devuelve
                    // un rechazo de negocio: la transacción exterior
                    // debe revertirse completamente.
                    throw new InvalidOperationException(
                        $"No se pudo actualizar el stock del producto " +
                        $"«{productoId}» después de validarlo.");
                }

                await movimientos.RegistrarAsync(
                    new MovimientoStock
                    {
                        VentaId = ventaId,
                        ProductoId = productoId,
                        Cantidad = cantidadEntera,
                        Tipo = tipo,
                        UsuarioId = usuarioId,
                        Fecha = fecha,
                        MessageId = messageId
                    },
                    ct);
            }

            return ResultadoStock.Correcto();
        }, cancellationToken);
    }
}
