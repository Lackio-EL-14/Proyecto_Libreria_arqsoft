using System.Data.Common;
using Microsoft.Data.SqlClient;

namespace Libreria.Servicio.Ventas.Infrastructure.Connection;

/// <summary>Conexión ADO.NET abierta a LibreriaVentas (SQL Server, contenedor <c>ventas-db</c>).</summary>
public sealed class SqlConnectionFactory : IDbConnectionFactory
{
    private readonly ConnectionStringSingleton _cadenas;

    public SqlConnectionFactory(ConnectionStringSingleton cadenas)
    {
        _cadenas = cadenas;
    }

    public DbConnection CreateConnection()
    {
        var connection = new SqlConnection(_cadenas.VentasDb);
        connection.Open();
        return connection;
    }
}
