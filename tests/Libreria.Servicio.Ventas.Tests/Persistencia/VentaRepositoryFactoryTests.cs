using System.Data.Common;
using Libreria.Servicio.Ventas.Application.Factories;
using Libreria.Servicio.Ventas.Infrastructure.Connection;
using Libreria.Servicio.Ventas.Infrastructure.Factories;
using Libreria.Servicio.Ventas.Infrastructure.Repositories;

namespace Libreria.Servicio.Ventas.Tests.Persistencia;

public sealed class VentaRepositoryFactoryTests
{
    [Fact]
    public void Creador_concreto_devuelve_el_adaptador_sql()
    {
        VentaRepositoryFactory fabrica = CrearFabrica();

        var repositorio = fabrica.CrearRepositorio();

        Assert.IsType<VentaRepository>(repositorio);
    }

    [Fact]
    public void Cada_invocacion_crea_una_instancia_independiente()
    {
        var fabrica = CrearFabrica();

        var primero = fabrica.CrearRepositorio();
        var segundo = fabrica.CrearRepositorio();

        Assert.NotSame(primero, segundo);
    }

    private static SqlVentaRepositoryFactory CrearFabrica()
    {
        var conexiones = new ConexionNoUtilizada();
        return new SqlVentaRepositoryFactory(conexiones, new SesionSql(conexiones));
    }

    private sealed class ConexionNoUtilizada : IDbConnectionFactory
    {
        public DbConnection CreateConnection() =>
            throw new InvalidOperationException("La prueba del Factory Method no abre la base de datos.");
    }
}
