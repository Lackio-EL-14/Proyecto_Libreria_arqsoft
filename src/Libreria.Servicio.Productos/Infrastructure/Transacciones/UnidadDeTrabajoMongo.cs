using Libreria.Servicio.Productos.Application.Abstractions;
using Libreria.Servicio.Productos.Domain;

namespace Libreria.Servicio.Productos.Infrastructure.Transacciones;

/// <summary>
/// Adaptador MongoDB de <see cref="IUnidadDeTrabajo"/> (US-145): abre la transacción en
/// <see cref="SesionMongo"/>, ejecuta la operación y confirma solo si el <see cref="Result"/> es exitoso.
/// </summary>
public sealed class UnidadDeTrabajoMongo : IUnidadDeTrabajo
{
    private readonly SesionMongo _sesion;

    public UnidadDeTrabajoMongo(SesionMongo sesion)
    {
        _sesion = sesion;
    }

    public async Task<TResultado> EjecutarAsync<TResultado>(
        Func<CancellationToken, Task<TResultado>> operacion,
        CancellationToken cancellationToken = default)
        where TResultado : Result
    {
        ArgumentNullException.ThrowIfNull(operacion);

        // Anidada: participa de la transacción que ya está abierta; la confirma quien la abrió.
        if (_sesion.EnTransaccion)
        {
            return await operacion(cancellationToken);
        }

        await _sesion.IniciarAsync(cancellationToken);
        try
        {
            var resultado = await operacion(cancellationToken);
            if (resultado.IsSuccess)
            {
                await _sesion.ConfirmarAsync(cancellationToken);
            }
            else
            {
                await _sesion.RevertirAsync();
            }

            return resultado;
        }
        catch
        {
            await _sesion.RevertirAsync();
            throw;
        }
    }
}

/// <summary>Registro de la unidad de trabajo de MongoDB con una línea en <c>Program.cs</c>.</summary>
public static class TransaccionesExtensions
{
    public static IServiceCollection AddUnidadDeTrabajoMongo(this IServiceCollection services)
    {
        services.AddScoped<SesionMongo>();
        services.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajoMongo>();
        return services;
    }
}
