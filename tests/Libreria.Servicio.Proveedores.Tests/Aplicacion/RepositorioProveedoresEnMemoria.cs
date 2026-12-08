using Libreria.Servicio.Proveedores.Application.Factories;
using Libreria.Servicio.Proveedores.Application.Models;
using Libreria.Servicio.Proveedores.Application.Ports.Secondary;
using Libreria.Servicio.Proveedores.Domain;

namespace Libreria.Servicio.Proveedores.Tests.Aplicacion;

internal sealed class RepositorioProveedoresEnMemoria : IProveedorRepository
{
    public const int UsuarioPrueba = 1;

    private int _nextId = 1;

    public List<Proveedor> Proveedores { get; } = [];

    public bool LanzarDuplicadoAlGuardar { get; set; }

    public Task<Proveedor?> ObtenerPorIdAsync(int id) =>
        Task.FromResult(Proveedores.FirstOrDefault(p => p.ProveedorId == id));

    public Task<IReadOnlyList<Proveedor>> ListarAsync(FiltroProveedores filtro) =>
        Task.FromResult<IReadOnlyList<Proveedor>>(Proveedores
            .Where(p => MatchesState(p, filtro.Estado))
            .Where(p => MatchesSearch(p, filtro.Busqueda))
            .OrderBy(p => p.RazonSocial)
            .ToList());

    public Task CrearAsync(Proveedor entidad)
    {
        ThrowIfDuplicateRequested();
        entidad.ProveedorId = entidad.ProveedorId > 0 ? entidad.ProveedorId : _nextId++;
        entidad.UsuarioCreacionId = UsuarioPrueba;
        AssignContactAuditOnCreate(entidad);
        Proveedores.Add(entidad);
        return Task.CompletedTask;
    }

    public Task<bool> ActualizarAsync(Proveedor entidad)
    {
        ThrowIfDuplicateRequested();
        var exists = Proveedores.Any(p => p.ProveedorId == entidad.ProveedorId);
        if (exists)
        {
            entidad.UsuarioModificacionId = UsuarioPrueba;
            AssignContactAuditOnUpdate(entidad);
        }

        return Task.FromResult(exists);
    }

    public Task<bool> CambiarEstadoAsync(int id, bool nuevoEstado)
    {
        var proveedor = Proveedores.FirstOrDefault(p => p.ProveedorId == id && p.Estado != nuevoEstado);
        if (proveedor is null)
        {
            return Task.FromResult(false);
        }

        proveedor.Estado = nuevoEstado;
        proveedor.UsuarioModificacionId = UsuarioPrueba;
        return Task.FromResult(true);
    }

    public Task<bool> ExisteValorAsync(string columna, string valor, int? excluirId = null) =>
        Task.FromResult(Proveedores.Any(p => p.Nit == valor && p.ProveedorId != excluirId));

    private static bool MatchesState(Proveedor proveedor, bool? estado) =>
        estado is null || proveedor.Estado == estado;

    private static bool MatchesSearch(Proveedor proveedor, string? search) =>
        search is null || proveedor.RazonSocial.Contains(search, StringComparison.OrdinalIgnoreCase);

    private void ThrowIfDuplicateRequested()
    {
        if (LanzarDuplicadoAlGuardar)
        {
            throw new ValorDuplicadoException("Nit", new Exception());
        }
    }

    private static void AssignContactAuditOnCreate(Proveedor entidad)
    {
        if (entidad.ContactoPrincipal is null)
        {
            return;
        }

        entidad.ContactoPrincipal.ProveedorId = entidad.ProveedorId;
        entidad.ContactoPrincipal.UsuarioCreacionId = UsuarioPrueba;
    }

    private static void AssignContactAuditOnUpdate(Proveedor entidad)
    {
        if (entidad.ContactoPrincipal is null)
        {
            return;
        }

        entidad.ContactoPrincipal.ProveedorId = entidad.ProveedorId;
        entidad.ContactoPrincipal.UsuarioModificacionId = UsuarioPrueba;
    }
}

internal sealed class FabricaEnMemoria(RepositorioProveedoresEnMemoria repositorio) : ProveedorRepositoryFactory
{
    public override IProveedorRepository CrearRepositorio() => repositorio;
}

internal sealed class FakeCurrentUser(int? usuarioId = RepositorioProveedoresEnMemoria.UsuarioPrueba) : IUsuarioActual
{
    public int? UsuarioId { get; set; } = usuarioId;
    public string? NombreUsuario => "admin";
    public string? Iniciales => "A";
}
