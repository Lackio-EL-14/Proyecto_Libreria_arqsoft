using Libreria.Servicio.Ventas.Application.Factories;
using Libreria.Servicio.Ventas.Application.Models.Ventas;
using Libreria.Servicio.Ventas.Application.Ports.Primary;
using Libreria.Servicio.Ventas.Domain;
using Libreria.Servicio.Ventas.Domain.Entities;

namespace Libreria.Servicio.Ventas.Application.Facades;

/// <summary>Fachada de lectura: valida filtros y arma las respuestas sin exponer el repositorio.</summary>
public sealed class VentaConsultasFacade : IVentaConsultasFacade
{
    private readonly VentaRepositoryFactory _fabrica;

    public VentaConsultasFacade(VentaRepositoryFactory fabrica)
    {
        _fabrica = fabrica;
    }

    public async Task<Result<IReadOnlyList<VentaResumen>>> ListarAsync(
        FiltroVentasInput filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        var validacion = ValidarFiltro(filtro);
        if (validacion.IsError)
            return Result<IReadOnlyList<VentaResumen>>.Fallo(validacion);

        var ventas = await _fabrica.CrearRepositorio()
            .ListarAsync(validacion.Valor, cancellationToken);
        return Result<IReadOnlyList<VentaResumen>>.Exito(ventas);
    }

    public async Task<Result<VentaDetalle>> ObtenerDetalleAsync(
        int ventaId,
        bool incluirGanancia,
        CancellationToken cancellationToken = default)
    {
        if (ventaId <= 0)
            return Result<VentaDetalle>.Fallo(
                Result.Validacion(nameof(ventaId), "El identificador de la venta no es válido."));

        var venta = await _fabrica.CrearRepositorio().ObtenerPorIdAsync(ventaId, cancellationToken);
        if (venta is null)
            return Result<VentaDetalle>.Fallo(Result.NoEncontrado("La venta no existe."));

        var lineas = venta.Detalles.Select(linea => new DetalleVentaConsulta(
            linea.DetalleVentaId,
            linea.ProductoId,
            linea.ProductoNombre,
            linea.Cantidad,
            linea.PrecioUnitario,
            linea.Importe,
            incluirGanancia ? linea.Ganancia : null)).ToArray();
        var historial = venta.Historial.Select(item => new HistorialEstadoVentaConsulta(
            item.EstadoAnterior?.ToString(),
            item.EstadoNuevo.ToString(),
            item.Motivo,
            item.UsuarioId,
            item.Fecha)).ToArray();

        var detalle = new VentaDetalle(
            venta.VentaId,
            venta.FechaCreacion,
            venta.ClienteId,
            venta.ClienteCiNit,
            venta.ClienteRazonSocial,
            venta.Total,
            venta.Estado.ToString(),
            venta.VendedorIniciales,
            venta.MotivoRechazo,
            venta.FechaAnulacion,
            venta.MotivoAnulacion,
            venta.UsuarioAnulacionId,
            venta.UsuarioCreacionId,
            venta.FechaModificacion,
            venta.UsuarioModificacionId,
            incluirGanancia ? venta.Detalles.Sum(linea => linea.Ganancia) : null,
            lineas,
            historial);
        return Result<VentaDetalle>.Exito(detalle);
    }

    public async Task<Result<ComprobanteVenta>> ObtenerComprobanteAsync(
        int ventaId,
        CancellationToken cancellationToken = default)
    {
        if (ventaId <= 0)
            return Result<ComprobanteVenta>.Fallo(
                Result.Validacion(nameof(ventaId), "El identificador de la venta no es válido."));

        var venta = await _fabrica.CrearRepositorio().ObtenerPorIdAsync(ventaId, cancellationToken);
        if (venta is null)
            return Result<ComprobanteVenta>.Fallo(Result.NoEncontrado("La venta no existe."));
        if (venta.Estado is not (EstadoVenta.Completada or EstadoVenta.Anulada))
            return Result<ComprobanteVenta>.Fallo(Result.Conflicto(nameof(venta.Estado),
                "El comprobante solo está disponible para ventas completadas o anuladas."));

        var comprobante = new ComprobanteVenta(
            venta.VentaId,
            venta.FechaCreacion,
            venta.ClienteCiNit,
            venta.ClienteRazonSocial,
            venta.VendedorIniciales,
            venta.Estado.ToString(),
            venta.Total,
            venta.Detalles.Select(linea => new LineaComprobanteVenta(
                linea.Cantidad,
                linea.ProductoNombre,
                linea.PrecioUnitario,
                linea.Importe)).ToArray());
        return Result<ComprobanteVenta>.Exito(comprobante);
    }

    private static Result<FiltroVentas> ValidarFiltro(FiltroVentasInput input)
    {
        var errores = new Dictionary<string, string>();
        if (input.Desde.HasValue && input.Hasta.HasValue && input.Hasta < input.Desde)
            errores[nameof(input.Hasta)] = "La fecha hasta no puede ser anterior a la fecha desde.";

        var estadoTexto = Texto.Normalizar(input.Estado);
        EstadoVenta? estado = null;
        if (estadoTexto.Length > 0)
        {
            if (Enum.TryParse<EstadoVenta>(estadoTexto, true, out var estadoValido))
                estado = estadoValido;
            else
                errores[nameof(input.Estado)] = "El estado de la venta no es válido.";
        }

        var ordenTexto = Texto.Normalizar(input.Orden);
        var orden = OrdenVentas.Fecha;
        if (ordenTexto.Length > 0 && !Enum.TryParse(ordenTexto, true, out orden))
            errores[nameof(input.Orden)] = "El orden solicitado no es válido.";

        return errores.Count > 0
            ? Result<FiltroVentas>.Fallo(Result.Validacion(errores))
            : Result<FiltroVentas>.Exito(
                new FiltroVentas(input.Desde, input.Hasta, estado, orden, input.Descendente));
    }
}
