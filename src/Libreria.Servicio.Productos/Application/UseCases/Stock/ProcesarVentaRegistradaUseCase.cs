using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Application.Mensajeria;
using Libreria.Servicio.Productos.Application.Mensajeria.Eventos;
using Libreria.Servicio.Productos.Domain;

namespace Libreria.Servicio.Productos.Application.UseCases.Stock;

/// <summary>
/// Procesa una venta registrada y guarda su respuesta
/// en el Outbox dentro de la misma transacción.
/// </summary>
public sealed class ProcesarVentaRegistradaUseCase(
    DescontarStockVentaUseCase descontarStock,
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

            var resultado = await descontarStock.EjecutarAsync(
                mensaje.VentaId,
                mensaje.MessageId,
                lineas,
                ct);

            var messageId = Guid.NewGuid();
            var fecha = DateTime.UtcNow;

            var salida = resultado.IsSuccess
                ? MensajeSalida.Crear(
                    RoutingKeysSaga.StockDescontado,
                    new StockDescontado(
                        messageId,
                        mensaje.VentaId,
                        mensaje.UsuarioId,
                        mensaje.NombreUsuario,
                        fecha))
                : MensajeSalida.Crear(
                    RoutingKeysSaga.StockRechazado,
                    new StockRechazado(
                        messageId,
                        mensaje.VentaId,
                        mensaje.UsuarioId,
                        mensaje.NombreUsuario,
                        fecha,
                        resultado.Motivo,
                        resultado.ProductosConProblema));

            await outbox.GuardarAsync(salida, ct);

            // El rechazo de negocio también es un
            // procesamiento exitoso si quedó registrado.
            return Result.Success();
        }, cancellationToken);
}
