namespace Libreria.Servicio.Ventas.Application.Models.Ventas;

/// <summary>Cuerpo de POST api/ventas/{id}/anular.</summary>
public sealed record AnularVentaInput(string? Motivo);

/// <summary>Respuesta 202: la solicitud quedó en el Outbox y la saga restaurará el stock.</summary>
public sealed record VentaAnulacionIniciada(int Id, string Estado);
