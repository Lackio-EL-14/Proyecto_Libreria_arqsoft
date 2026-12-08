using Libreria.Servicio.Clientes.Application.Factories;
using Libreria.Servicio.Clientes.Application.Models;
using Libreria.Servicio.Clientes.Application.Ports.Secondary;
using Libreria.Servicio.Clientes.Domain;

namespace Libreria.Servicio.Clientes.Tests.Fakes;

public sealed class ClienteRepositoryFalso : IClienteRepository
{
    public const int UsuarioPrueba = 1;

    private readonly List<Cliente> _clientes = new();
    private int _nextId = 1;

    public bool SimularDuplicadoEnEscritura { get; set; }

    public IReadOnlyList<Cliente> Clientes => _clientes;

    public Cliente Agregar(string ciNit, string razonSocial, bool estado = true, string? correo = null)
    {
        var cliente = new Cliente
        {
            ClienteId = _nextId++,
            CiNit = ciNit,
            RazonSocial = razonSocial,
            Correo = correo,
            Estado = estado,
            FechaCreacion = DateTime.UtcNow,
            UsuarioCreacionId = UsuarioPrueba
        };
        _clientes.Add(cliente);
        return cliente;
    }

    public Task<IReadOnlyList<Cliente>> ListarAsync(FiltroClientes filtro)
    {
        var query = _clientes.Where(c => MatchesState(c, filtro.Estado));
        query = ApplySearch(query, filtro.Busqueda);
        return Task.FromResult<IReadOnlyList<Cliente>>(query.OrderBy(c => c.RazonSocial).ToList());
    }

    public Task<Cliente?> ObtenerPorIdAsync(int id) =>
        Task.FromResult(Clone(_clientes.SingleOrDefault(c => c.ClienteId == id)));

    public Task CrearAsync(Cliente entidad)
    {
        ThrowIfDuplicate(entidad.CiNit, excludeId: null);
        entidad.ClienteId = _nextId++;
        entidad.FechaCreacion = DateTime.UtcNow;
        entidad.UsuarioCreacionId = UsuarioPrueba;
        _clientes.Add(entidad);
        return Task.CompletedTask;
    }

    public Task<bool> ActualizarAsync(Cliente entidad)
    {
        var existing = _clientes.SingleOrDefault(c => c.ClienteId == entidad.ClienteId && c.Estado);
        if (existing is null)
        {
            return Task.FromResult(false);
        }

        ThrowIfDuplicate(entidad.CiNit, excludeId: entidad.ClienteId);
        existing.CiNit = entidad.CiNit;
        existing.RazonSocial = entidad.RazonSocial;
        existing.Correo = entidad.Correo;
        existing.FechaModificacion = DateTime.UtcNow;
        existing.UsuarioModificacionId = UsuarioPrueba;
        return Task.FromResult(true);
    }

    public Task<bool> CambiarEstadoAsync(int id, bool nuevoEstado)
    {
        var existing = _clientes.SingleOrDefault(c => c.ClienteId == id);
        if (existing is null)
        {
            return Task.FromResult(false);
        }

        existing.Estado = nuevoEstado;
        existing.UsuarioModificacionId = UsuarioPrueba;
        return Task.FromResult(true);
    }

    public Task<bool> ExisteValorAsync(string columna, string valor, int? excluirId = null) =>
        Task.FromResult(_clientes.Any(c => MatchesDuplicate(c, valor, excluirId)));

    private static bool MatchesState(Cliente cliente, bool? estado) =>
        estado is null || cliente.Estado == estado;

    private static IEnumerable<Cliente> ApplySearch(IEnumerable<Cliente> query, string? search) =>
        string.IsNullOrWhiteSpace(search)
            ? query
            : query.Where(c => MatchesSearch(c, search));

    private static bool MatchesSearch(Cliente cliente, string search) =>
        cliente.CiNit.Contains(search) || cliente.RazonSocial.Contains(search);

    private static bool MatchesDuplicate(Cliente cliente, string ciNit, int? excludeId) =>
        string.Equals(cliente.CiNit, ciNit, StringComparison.OrdinalIgnoreCase) && cliente.ClienteId != excludeId;

    private void ThrowIfDuplicate(string ciNit, int? excludeId)
    {
        if (SimularDuplicadoEnEscritura || _clientes.Any(c => MatchesDuplicate(c, ciNit, excludeId)))
        {
            throw new ValorDuplicadoException(IClienteRepository.ColumnaCiNit);
        }
    }

    private static Cliente? Clone(Cliente? c) => c is null ? null : new Cliente
    {
        ClienteId = c.ClienteId,
        CiNit = c.CiNit,
        RazonSocial = c.RazonSocial,
        Correo = c.Correo,
        Estado = c.Estado,
        FechaCreacion = c.FechaCreacion,
        UsuarioCreacionId = c.UsuarioCreacionId,
        FechaModificacion = c.FechaModificacion,
        UsuarioModificacionId = c.UsuarioModificacionId
    };
}

public sealed class ClienteRepositoryFactoryFalsa : ClienteRepositoryFactory
{
    public ClienteRepositoryFactoryFalsa(ClienteRepositoryFalso repositorio)
    {
        Repositorio = repositorio;
    }

    public ClienteRepositoryFalso Repositorio { get; }

    public int VecesUsada { get; private set; }

    public override IClienteRepository CrearRepositorio()
    {
        VecesUsada++;
        return Repositorio;
    }
}

public sealed class FakeCurrentUser(int? usuarioId = ClienteRepositoryFalso.UsuarioPrueba) : IUsuarioActual
{
    public int? UsuarioId { get; set; } = usuarioId;
    public string? NombreUsuario => "admin";
    public string? Iniciales => "A";
}
