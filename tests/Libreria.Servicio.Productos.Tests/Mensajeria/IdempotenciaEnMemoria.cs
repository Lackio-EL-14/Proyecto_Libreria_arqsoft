using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace Libreria.Servicio.Productos.Tests.Mensajeria;

/// <summary>
/// Unidad de trabajo y <c>MensajesProcesados</c> en memoria, con la semántica real: lo registrado dentro de
/// la transacción solo queda si se confirma (Result exitoso); con error o excepción se descarta.
/// </summary>
internal static class IdempotenciaEnMemoria
{
    public static IServiceCollection AgregarIdempotenciaEnMemoria(this IServiceCollection servicios)
    {
        servicios.AddSingleton<AlmacenIdempotenciaEnMemoria>();
        servicios.AddScoped<UnidadDeTrabajoEnMemoria>();
        servicios.AddScoped<IUnidadDeTrabajo>(sp => sp.GetRequiredService<UnidadDeTrabajoEnMemoria>());
        servicios.AddScoped<IMensajesProcesados, MensajesProcesadosEnMemoria>();
        return servicios;
    }
}

/// <summary>Los MessageId confirmados (compartido entre scopes, como la tabla).</summary>
internal sealed class AlmacenIdempotenciaEnMemoria
{
    private readonly HashSet<Guid> _confirmados = [];

    public IReadOnlyCollection<Guid> Confirmados
    {
        get
        {
            lock (_confirmados)
            {
                return _confirmados.ToArray();
            }
        }
    }

    public bool Contiene(Guid messageId)
    {
        lock (_confirmados)
        {
            return _confirmados.Contains(messageId);
        }
    }

    public void Confirmar(IEnumerable<Guid> messageIds)
    {
        lock (_confirmados)
        {
            _confirmados.UnionWith(messageIds);
        }
    }
}

internal sealed class UnidadDeTrabajoEnMemoria(AlmacenIdempotenciaEnMemoria almacen) : IUnidadDeTrabajo
{
    public List<Guid> Pendientes { get; } = [];

    public bool EnTransaccion { get; private set; }

    public async Task<TResultado> EjecutarAsync<TResultado>(
        Func<CancellationToken, Task<TResultado>> operacion,
        CancellationToken cancellationToken = default)
        where TResultado : Result
    {
        if (EnTransaccion)
        {
            return await operacion(cancellationToken);
        }

        EnTransaccion = true;
        try
        {
            var resultado = await operacion(cancellationToken);
            if (resultado.IsSuccess)
            {
                almacen.Confirmar(Pendientes);
            }

            return resultado;
        }
        finally
        {
            Pendientes.Clear();
            EnTransaccion = false;
        }
    }
}

internal sealed class MensajesProcesadosEnMemoria(UnidadDeTrabajoEnMemoria unidad, AlmacenIdempotenciaEnMemoria almacen) : IMensajesProcesados
{
    public Task<bool> RegistrarAsync(Guid messageId, string routingKey, CancellationToken cancellationToken = default)
    {
        if (!unidad.EnTransaccion)
        {
            throw new InvalidOperationException("Fuera de una transacción.");
        }

        if (almacen.Contiene(messageId) || unidad.Pendientes.Contains(messageId))
        {
            return Task.FromResult(false);
        }

        unidad.Pendientes.Add(messageId);
        return Task.FromResult(true);
    }
}
