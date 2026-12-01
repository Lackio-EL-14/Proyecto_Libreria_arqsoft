using Libreria.Servicio.Productos.Domain;

namespace Libreria.Servicio.Productos.Application.Mensajeria;

/// <summary>
/// Patrón <b>Strategy</b> (US-144): una estrategia por <i>routing key</i> de la saga. El
/// <c>DespachadorEventos</c> elige cuál ejecutar según el mensaje recibido; agregar un evento nuevo es
/// agregar una clase que implemente esta interfaz (abierto/cerrado), sin <c>switch</c> ni <c>if/else</c>.
/// </summary>
/// <remarks>
/// Lo invoca el consumidor de RabbitMQ (capa de infraestructura), igual que un controlador invoca a un
/// caso de uso: cada implementación llama a casos de uso (US-153), nunca a repositorios.
/// </remarks>
public interface IManejadorEvento
{
    /// <summary>La routing key que atiende, por ejemplo <c>stock.descontado</c>. También define el binding de la cola.</summary>
    string RoutingKey { get; }

    /// <summary>
    /// Aplica el evento. Un error de negocio (transición inválida, venta inexistente) vuelve como
    /// <see cref="Result"/> y el mensaje se confirma; una excepción hace que se reintente.
    /// </summary>
    Task<Result> ManejarAsync(MensajeSaga mensaje, CancellationToken cancellationToken);
}
