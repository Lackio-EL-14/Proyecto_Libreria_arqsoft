using Libreria.Servicio.Ventas.Application.Factories;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria.Eventos;
using Libreria.Servicio.Ventas.Application.Models.Ventas;
using Libreria.Servicio.Ventas.Application.Ports.Primary;
using Libreria.Servicio.Ventas.Application.Ports.Secondary;
using Libreria.Servicio.Ventas.Domain;
using Libreria.Servicio.Ventas.Domain.Entities;

namespace Libreria.Servicio.Ventas.Application.UseCases.Ventas;

/// <summary>
/// Inicia la saga coreografiada. Consulta las copias vigentes fuera de la transacción y luego guarda
/// Venta, DetalleVenta, historial y venta.registrada en una única transacción local.
/// </summary>
public sealed class RegistrarVentaUseCase(
    VentaRepositoryFactory fabrica,
    IUnidadDeTrabajo unidadDeTrabajo,
    IOutbox outbox,
    IUsuarioActual usuarioActual,
    IClientesPort clientes,
    IProductosPort productos) : IRegistrarVentaUseCase
{
    public async Task<Result<VentaRegistroIniciado>> EjecutarAsync(
        RegistrarVentaInput? input,
        CancellationToken cancellationToken = default)
    {
        var validacion = Validar(input);
        if (validacion is not null)
            return Result<VentaRegistroIniciado>.Fallo(validacion);

        var solicitud = input!;
        var repositorio = fabrica.CrearRepositorio();
        var existente = await repositorio.ObtenerPorSolicitudIdAsync(
            solicitud.SolicitudId,
            cancellationToken);
        if (existente is not null)
            return Respuesta(existente);

        if (usuarioActual.UsuarioId is not int usuarioId || usuarioId <= 0)
        {
            return Result<VentaRegistroIniciado>.Fallo(Result.Validacion(
                nameof(IUsuarioActual.UsuarioId),
                "No se pudo identificar al usuario que registra la venta."));
        }

        var clienteResultado = await clientes.ObtenerAsync(solicitud.ClienteId, cancellationToken);
        if (clienteResultado.IsError)
            return FalloCliente(clienteResultado);

        var cliente = clienteResultado.Valor;
        if (!cliente.Estado)
        {
            return Result<VentaRegistroIniciado>.Fallo(Result.Validacion(
                nameof(RegistrarVentaInput.ClienteId),
                "El cliente seleccionado está inactivo."));
        }

        var lineasInput = solicitud.Lineas!;
        var ids = lineasInput
            .Select(linea => IdentificadorProducto.Normalizar(linea.ProductoId))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var productosResultado = await productos.ObtenerParaVentaAsync(ids, cancellationToken);
        if (productosResultado.IsError)
            return Result<VentaRegistroIniciado>.Fallo(productosResultado);

        var productosPorId = productosResultado.Valor
            .ToDictionary(producto => IdentificadorProducto.Normalizar(producto.Id), StringComparer.Ordinal);
        var detallesResultado = CrearDetalles(lineasInput, productosPorId);
        if (detallesResultado.IsError)
            return Result<VentaRegistroIniciado>.Fallo(detallesResultado);

        var ventaResultado = Venta.Crear(
            solicitud.SolicitudId,
            cliente.Id,
            cliente.CiNit,
            cliente.RazonSocial,
            detallesResultado.Valor,
            usuarioActual.Iniciales,
            usuarioId);
        if (ventaResultado.IsError)
            return Result<VentaRegistroIniciado>.Fallo(ventaResultado);

        return await unidadDeTrabajo.EjecutarAsync(async ct =>
        {
            // Segunda comprobación dentro del límite transaccional: evita duplicar en reintentos normales.
            var repetida = await repositorio.ObtenerPorSolicitudIdParaCrearAsync(
                solicitud.SolicitudId,
                ct);
            if (repetida is not null)
                return Respuesta(repetida);

            var venta = ventaResultado.Valor;
            await repositorio.CrearAsync(venta, ct);

            var evento = new VentaRegistrada(
                Guid.NewGuid(),
                venta.VentaId,
                usuarioId,
                usuarioActual.NombreUsuario ?? string.Empty,
                venta.FechaCreacion,
                venta.Detalles.Select(linea =>
                    new LineaEvento(linea.ProductoId, linea.Cantidad)).ToArray());
            await outbox.GuardarAsync(
                MensajeSalida.Crear(RoutingKeysSaga.VentaRegistrada, evento),
                ct);

            return Respuesta(venta);
        }, cancellationToken);
    }

    private static Result? Validar(RegistrarVentaInput? input)
    {
        if (input is null)
            return Result.Validacion(nameof(input), "Debe enviar los datos de la venta.");

        var errores = new Dictionary<string, string>();
        if (input.SolicitudId == Guid.Empty)
            errores[nameof(input.SolicitudId)] = "La solicitud necesita un identificador.";
        if (input.ClienteId <= 0)
            errores[nameof(input.ClienteId)] = "El cliente no es válido.";
        if (input.Lineas is null || input.Lineas.Count == 0)
            errores[nameof(input.Lineas)] = "La venta debe contener al menos una línea.";
        else
        {
            for (var indice = 0; indice < input.Lineas.Count; indice++)
            {
                var linea = input.Lineas[indice];
                if (!IdentificadorProducto.EsValido(linea.ProductoId))
                    errores[$"Lineas[{indice}].ProductoId"] =
                        "El identificador del producto debe tener 24 caracteres hexadecimales.";
                if (linea.Cantidad <= 0)
                    errores[$"Lineas[{indice}].Cantidad"] = "La cantidad debe ser mayor que cero.";
            }

            if (input.Lineas
                .GroupBy(linea => IdentificadorProducto.Normalizar(linea.ProductoId))
                .Any(grupo => grupo.Count() > 1))
            {
                errores[nameof(input.Lineas)] = "Un producto no puede repetirse en la venta.";
            }
        }

        return errores.Count == 0 ? null : Result.Validacion(errores);
    }

    private static Result<VentaRegistroIniciado> FalloCliente(Result<ClienteParaVenta> resultado) =>
        resultado.Tipo == TipoError.NoEncontrado
            ? Result<VentaRegistroIniciado>.Fallo(Result.Validacion(
                nameof(RegistrarVentaInput.ClienteId),
                "El cliente seleccionado no existe."))
            : Result<VentaRegistroIniciado>.Fallo(resultado);

    private static Result<IReadOnlyList<DetalleVenta>> CrearDetalles(
        IReadOnlyList<LineaVentaInput> lineas,
        IReadOnlyDictionary<string, ProductoParaVenta> productos)
    {
        var detalles = new List<DetalleVenta>(lineas.Count);
        for (var indice = 0; indice < lineas.Count; indice++)
        {
            var linea = lineas[indice];
            var id = IdentificadorProducto.Normalizar(linea.ProductoId);
            if (!productos.TryGetValue(id, out var producto))
            {
                return Result<IReadOnlyList<DetalleVenta>>.Fallo(Result.Validacion(
                    $"Lineas[{indice}].ProductoId",
                    "El producto seleccionado no existe."));
            }
            if (!producto.Estado)
            {
                return Result<IReadOnlyList<DetalleVenta>>.Fallo(Result.Validacion(
                    $"Lineas[{indice}].ProductoId",
                    "El producto seleccionado está inactivo."));
            }

            var detalle = DetalleVenta.Crear(
                id,
                producto.Nombre,
                linea.Cantidad,
                producto.PrecioVenta,
                producto.CostoAdquisicion);
            if (detalle.IsError)
                return Result<IReadOnlyList<DetalleVenta>>.Fallo(detalle);
            detalles.Add(detalle.Valor);
        }

        return Result<IReadOnlyList<DetalleVenta>>.Exito(detalles);
    }

    private static Result<VentaRegistroIniciado> Respuesta(Venta venta) =>
        Result<VentaRegistroIniciado>.Exito(
            new VentaRegistroIniciado(venta.VentaId, venta.Estado.ToString()));
}
