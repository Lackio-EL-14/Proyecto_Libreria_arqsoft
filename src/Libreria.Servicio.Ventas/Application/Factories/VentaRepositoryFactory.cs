using Libreria.Servicio.Ventas.Application.Ports.Secondary;

namespace Libreria.Servicio.Ventas.Application.Factories;

/// <summary>Creador abstracto del Factory Method del repositorio de ventas.</summary>
public abstract class VentaRepositoryFactory
{
    public abstract IVentaRepository CrearRepositorio();
}
