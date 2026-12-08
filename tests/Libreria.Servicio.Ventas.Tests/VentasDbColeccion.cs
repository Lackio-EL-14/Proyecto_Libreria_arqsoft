namespace Libreria.Servicio.Ventas.Tests;

/// <summary>
/// Las pruebas contra la <c>ventas-db</c> real comparten la tabla <c>Outbox</c>: si corren en paralelo, el
/// lote del publicador toma primero los eventos que dejó otra clase y la prueba del outbox falla según el orden.
/// Todas las clases de esta colección corren en serie.
/// </summary>
[CollectionDefinition(Nombre, DisableParallelization = true)]
public sealed class VentasDbColeccion
{
    public const string Nombre = "ventas-db";
}
