using Libreria.Servicio.Ventas.Application.Models.Mensajeria;
using Libreria.Servicio.Ventas.Application.Ports.Secondary;
using Libreria.Servicio.Ventas.Domain;

namespace Libreria.Servicio.Ventas.Tests.Fakes;

internal sealed class UnidadDeTrabajoDirecta : IUnidadDeTrabajo
{
    public Task<TResultado> EjecutarAsync<TResultado>(
        Func<CancellationToken, Task<TResultado>> operacion,
        CancellationToken cancellationToken = default)
        where TResultado : Result =>
        operacion(cancellationToken);
}

internal sealed class OutboxEnMemoria : IOutbox
{
    public List<MensajeSalida> Mensajes { get; } = [];

    public Task GuardarAsync(
        MensajeSalida mensaje,
        CancellationToken cancellationToken = default)
    {
        Mensajes.Add(mensaje);
        return Task.CompletedTask;
    }
}
