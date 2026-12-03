using Libreria.Servicio.Ventas.Domain.Entities;

namespace Libreria.Servicio.Ventas.Application.Models.Ventas;

public enum OrdenVentas
{
    Fecha,
    Total,
    Cliente
}

/// <summary>Entrada sin interpretar recibida por la fachada desde el adaptador HTTP.</summary>
public sealed record FiltroVentasInput(
    DateOnly? Desde,
    DateOnly? Hasta,
    string? Estado,
    string? Orden,
    bool Descendente = true);

/// <summary>Filtro validado que puede usar el repositorio sin interpretar texto externo.</summary>
public sealed record FiltroVentas(
    DateOnly? Desde,
    DateOnly? Hasta,
    EstadoVenta? Estado,
    OrdenVentas Orden,
    bool Descendente);
