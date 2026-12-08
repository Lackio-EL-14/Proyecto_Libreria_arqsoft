using Libreria.Servicio.Ventas.Application.Models.Mensajeria;
using Libreria.Servicio.Ventas.Application.Ports.Primary;
using Libreria.Servicio.Ventas.Domain;

namespace Libreria.Servicio.Ventas.Application.Services;

/// <summary>
/// Contexto del patrón <b>Strategy</b> (US-144): recibe por inyección todas las estrategias
/// (<see cref="IManejadorEvento"/>) y elige la que corresponde a la routing key del mensaje. No hay
/// <c>switch</c> ni <c>if/else</c> por tipo de evento: la elección es una búsqueda en un diccionario.
/// </summary>
public sealed class DespachadorEventos
{
    private readonly IReadOnlyDictionary<string, IManejadorEvento> _manejadores;

    public DespachadorEventos(IEnumerable<IManejadorEvento> manejadores)
    {
        ArgumentNullException.ThrowIfNull(manejadores);

        var porClave = new Dictionary<string, IManejadorEvento>(StringComparer.Ordinal);
        foreach (var manejador in manejadores)
        {
            if (!porClave.TryAdd(manejador.RoutingKey, manejador))
            {
                throw new InvalidOperationException(
                    $"Hay más de un manejador para la routing key «{manejador.RoutingKey}».");
            }
        }

        _manejadores = porClave;
    }

    /// <summary>Las routing keys con estrategia: son también los bindings de la cola del servicio.</summary>
    public IReadOnlyCollection<string> RoutingKeys => _manejadores.Keys.ToArray();

    public bool TieneManejador(string routingKey) => _manejadores.ContainsKey(routingKey);

    /// <summary>Ejecuta la estrategia del mensaje. Sin estrategia para esa routing key → <see cref="Result"/> de error.</summary>
    public Task<Result> DespacharAsync(MensajeSaga mensaje, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensaje);

        return _manejadores.TryGetValue(mensaje.RoutingKey, out var manejador)
            ? manejador.ManejarAsync(mensaje, cancellationToken)
            : Task.FromResult(Result.NoEncontrado($"No hay manejador para la routing key «{mensaje.RoutingKey}»."));
    }
}
