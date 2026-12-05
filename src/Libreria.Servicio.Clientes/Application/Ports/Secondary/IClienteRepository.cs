using Libreria.Servicio.Clientes.Application.Models;
using Libreria.Servicio.Clientes.Domain;

namespace Libreria.Servicio.Clientes.Application.Ports.Secondary;

public interface IClienteRepository : ICrudRepository<Cliente>
{
    const string ColumnaCiNit = "CiNit";

    Task<Cliente?> ObtenerPorIdAsync(int id);
    Task<IReadOnlyList<Cliente>> ListarAsync(FiltroClientes filtro);
}
