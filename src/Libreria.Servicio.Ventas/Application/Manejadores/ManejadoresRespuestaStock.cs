using System.Text.Json;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria;
using Libreria.Servicio.Ventas.Application.Models.Mensajeria.Eventos;
using Libreria.Servicio.Ventas.Application.Ports.Primary;
using Libreria.Servicio.Ventas.Domain;

namespace Libreria.Servicio.Ventas.Application.Manejadores;

/// <summary>Adaptador común que convierte el JSON validado en el evento específico de la estrategia.</summary>
public abstract class ManejadorRespuestaStock<TEvento> : IManejadorEvento
    where TEvento : EventoSaga
{
    private readonly ITransicionVentaSagaUseCase<TEvento> _casoDeUso;

    protected ManejadorRespuestaStock(ITransicionVentaSagaUseCase<TEvento> casoDeUso)
    {
        _casoDeUso = casoDeUso;
    }

    public abstract string RoutingKey { get; }

    public async Task<Result> ManejarAsync(
        MensajeSaga mensaje,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensaje);
        if (!string.Equals(mensaje.RoutingKey, RoutingKey, StringComparison.Ordinal))
            return Result.Error($"El manejador {RoutingKey} no atiende {mensaje.RoutingKey}.");

        try
        {
            var evento = mensaje.Leer<TEvento>();
            if (evento is null)
                return Result.Error($"El evento {RoutingKey} no tiene un cuerpo válido.");

            return await _casoDeUso.EjecutarAsync(evento, cancellationToken);
        }
        catch (JsonException)
        {
            return Result.Error($"El evento {RoutingKey} no tiene la forma esperada.");
        }
    }
}

public sealed class StockDescontadoManejador(
    ITransicionVentaSagaUseCase<StockDescontado> casoDeUso)
    : ManejadorRespuestaStock<StockDescontado>(casoDeUso)
{
    public override string RoutingKey => RoutingKeysSaga.StockDescontado;
}

public sealed class StockRechazadoManejador(
    ITransicionVentaSagaUseCase<StockRechazado> casoDeUso)
    : ManejadorRespuestaStock<StockRechazado>(casoDeUso)
{
    public override string RoutingKey => RoutingKeysSaga.StockRechazado;
}

public sealed class StockRestauradoManejador(
    ITransicionVentaSagaUseCase<StockRestaurado> casoDeUso)
    : ManejadorRespuestaStock<StockRestaurado>(casoDeUso)
{
    public override string RoutingKey => RoutingKeysSaga.StockRestaurado;
}

public sealed class StockRestauracionFallidaManejador(
    ITransicionVentaSagaUseCase<StockRestauracionFallida> casoDeUso)
    : ManejadorRespuestaStock<StockRestauracionFallida>(casoDeUso)
{
    public override string RoutingKey => RoutingKeysSaga.StockRestauracionFallida;
}
