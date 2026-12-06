using Libreria.Servicio.Ventas.Application.Factories;
using Libreria.Servicio.Ventas.Application.Models.Ventas;
using Libreria.Servicio.Ventas.Application.Ports.Primary;
using Libreria.Servicio.Ventas.Domain;
using Libreria.Servicio.Ventas.Domain.Entities;

namespace Libreria.Servicio.Ventas.Application.UseCases.Ventas;

public sealed class ObtenerEstadoVentaUseCase(VentaRepositoryFactory fabrica)
    : IObtenerEstadoVentaUseCase
{
    public async Task<Result<VentaEstado>> EjecutarAsync(
        int ventaId,
        CancellationToken cancellationToken = default)
    {
        if (ventaId <= 0)
        {
            return Result<VentaEstado>.Fallo(
                Result.Validacion(nameof(ventaId), "El identificador de la venta no es válido."));
        }

        var venta = await fabrica.CrearRepositorio().ObtenerPorIdAsync(ventaId, cancellationToken);
        if (venta is null)
            return Result<VentaEstado>.Fallo(Result.NoEncontrado("La venta no existe."));

        var motivo = venta.Estado switch
        {
            EstadoVenta.Rechazada => venta.MotivoRechazo,
            EstadoVenta.Anulando or EstadoVenta.Anulada => venta.MotivoAnulacion,
            _ => null
        };
        return Result<VentaEstado>.Exito(new VentaEstado(venta.VentaId, venta.Estado.ToString(), motivo));
    }
}
