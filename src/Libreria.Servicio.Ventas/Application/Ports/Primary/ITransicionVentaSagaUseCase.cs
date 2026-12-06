using Libreria.Servicio.Ventas.Application.Models.Mensajeria.Eventos;
using Libreria.Servicio.Ventas.Domain;

namespace Libreria.Servicio.Ventas.Application.Ports.Primary;

/// <summary>
/// Puerto primario especializado por evento. Cada estrategia depende únicamente de la transición
/// que necesita y no de un servicio con operaciones que no utiliza.
/// </summary>
public interface ITransicionVentaSagaUseCase<in TEvento> where TEvento : EventoSaga
{
    Task<Result> EjecutarAsync(TEvento evento, CancellationToken cancellationToken = default);
}
