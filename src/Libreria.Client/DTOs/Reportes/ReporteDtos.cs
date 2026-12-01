namespace Libreria.Client.DTOs.Reportes;

// Contrato del MS Reportes (docs/planning_sagas.md, sección 3.5 y sección 10).

/// <summary>Rango de fechas de los reportes 2 y 3 (ambas incluidas).</summary>
public sealed record RangoFechas(DateOnly Desde, DateOnly Hasta);

public enum OrdenVentasPorCliente
{
    Monto,
    Nombre
}

/// <summary>Reporte 2: ventas por cliente en un rango de fechas (Ventas + Clientes), lista ordenada.</summary>
public sealed record FiltroVentasPorCliente(
    DateOnly Desde,
    DateOnly Hasta,
    OrdenVentasPorCliente Orden = OrdenVentasPorCliente.Monto,
    bool Descendente = true);
