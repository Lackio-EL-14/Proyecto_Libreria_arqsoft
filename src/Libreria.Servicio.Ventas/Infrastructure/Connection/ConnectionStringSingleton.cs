namespace Libreria.Servicio.Ventas.Infrastructure.Connection;

/// <summary>
/// Singleton: la cadena de conexión de LibreriaVentas se configura una sola vez al arrancar
/// (sale de <c>ConnectionStrings__VentasDb</c>) y la comparten todas las conexiones.
/// </summary>
public sealed class ConnectionStringSingleton
{
    private static readonly Lazy<ConnectionStringSingleton> LazyInstance =
        new(() => new ConnectionStringSingleton(), LazyThreadSafetyMode.ExecutionAndPublication);
    private readonly object _bloqueo = new();
    private string? _ventasDb;

    private ConnectionStringSingleton()
    {
    }

    public static ConnectionStringSingleton Instancia => LazyInstance.Value;

    public string VentasDb => _ventasDb
        ?? throw new InvalidOperationException("La cadena VentasDb no fue configurada.");

    public void Configurar(string cadena)
    {
        if (string.IsNullOrWhiteSpace(cadena))
        {
            throw new ArgumentException("La cadena no puede estar vacía.", nameof(cadena));
        }

        lock (_bloqueo)
        {
            if (_ventasDb is not null && !string.Equals(_ventasDb, cadena, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("La cadena de conexión ya fue configurada.");
            }

            _ventasDb ??= cadena;
        }
    }
}
