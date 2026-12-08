using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Application.Mensajeria;
using Libreria.Servicio.Productos.Application.Mensajeria.Eventos;
using Libreria.Servicio.Productos.Domain;

namespace Libreria.Servicio.Productos.Application.UseCases.Stock;

/// <summary>
/// Procesa la solicitud de anulación y guarda
/// el resultado de la restauración en el Outbox.
/// </summary>
public sealed class ProcesarVentaAnulacionUseCase(
    RestaurarStockVentaUseCase restaurarStock,
    IUnidadDeTrabajo unidadDeTrabajo,
    IOutbox outbox,
    IUsuarioActual usuarioActual)
{
    public Task<Result> EjecutarAsync(
        MensajeSaga mensaje,
        IReadOnlyList<LineaEvento> lineas,
        CancellationToken cancellationToken = default) =>
        unidadDeTrabajo.EjecutarAsync(async ct =>
        {
            if (usuarioActual.UsuarioId != mensaje.UsuarioId)
            {
                throw new InvalidOperationException(
                    "El usuario de auditoría no coincide " +
                    "con el usuario del evento.");
            }

            var resultado = await restaurarStock.EjecutarAsync(
                mensaje.VentaId,
                mensaje.MessageId,
                lineas,
                ct);

            var messageId = Guid.NewGuid();
            var fecha = DateTime.UtcNow;

            var salida = resultado.IsSuccess
                ? MensajeSalida.Crear(
                    RoutingKeysSaga.StockRestaurado,
                    new StockRestaurado(
                        messageId,
                        mensaje.VentaId,
                        mensaje.UsuarioId,
                        mensaje.NombreUsuario,
                        fecha))
                : MensajeSalida.Crear(
                    RoutingKeysSaga.StockRestauracionFallida,
                    new StockRestauracionFallida(
                        messageId,
                        mensaje.VentaId,
                        mensaje.UsuarioId,
                        mensaje.NombreUsuario,
                        fecha,
                        resultado.Motivo,
                        resultado.ProductosConProblema));

            await outbox.GuardarAsync(salida, ct);

            return Result.Success();
        }, cancellationToken);
}
