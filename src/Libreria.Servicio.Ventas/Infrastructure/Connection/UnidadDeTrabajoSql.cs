using Libreria.Servicio.Ventas.Application.Ports.Secondary;
using Libreria.Servicio.Ventas.Domain;

namespace Libreria.Servicio.Ventas.Infrastructure.Connection;

/// <summary>
/// Adaptador SQL Server de <see cref="IUnidadDeTrabajo"/> (US-145): abre la transacción en
/// <see cref="SesionSql"/>, ejecuta la operación y confirma solo si el <see cref="Result"/> es exitoso.
/// </summary>
public sealed class UnidadDeTrabajoSql : IUnidadDeTrabajo
{
    private readonly SesionSql _sesion;

    public UnidadDeTrabajoSql(SesionSql sesion)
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
