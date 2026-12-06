using Libreria.Servicio.Ventas.Application.Factories;
using Libreria.Servicio.Ventas.Application.Ports.Secondary;
using Libreria.Servicio.Ventas.Infrastructure.Connection;
using Libreria.Servicio.Ventas.Infrastructure.Repositories;

namespace Libreria.Servicio.Ventas.Infrastructure.Factories;

/// <summary>Creador concreto: construye el adaptador ADO.NET para SQL Server.</summary>
public sealed class SqlVentaRepositoryFactory : VentaRepositoryFactory
{
    private readonly IDbConnectionFactory _conexiones;
    private readonly SesionSql _sesion;

    public SqlVentaRepositoryFactory(IDbConnectionFactory conexiones, SesionSql sesion)
    {
        _conexiones = conexiones;
        _sesion = sesion;
    }

    public override IVentaRepository CrearRepositorio() =>
        new VentaRepository(_conexiones, _sesion);
}
