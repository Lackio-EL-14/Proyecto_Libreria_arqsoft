using Libreria.Servicio.Ventas.Application.Ports.Secondary;
using Libreria.Servicio.Ventas.Domain;

namespace Libreria.Servicio.Ventas.Tests.Fakes;

internal sealed class ClientesPortFalso : IClientesPort
{
    public int Consultas { get; private set; }
    public Result<ClienteParaVenta> Resultado { get; set; } =
        Result<ClienteParaVenta>.Exito(new ClienteParaVenta(
            1,
            "9999999",
            "Universidad Mayor",
            true));

    public Task<Result<ClienteParaVenta>> ObtenerAsync(
        int clienteId,
        CancellationToken cancellationToken = default)
    {
        Consultas++;
        return Task.FromResult(Resultado);
    }
}

internal sealed class ProductosPortFalso : IProductosPort
{
    public const string ProductoId = "6750d0000000000000000001";

    public int Consultas { get; private set; }
    public Result<IReadOnlyList<ProductoParaVenta>> Resultado { get; set; } =
        Result<IReadOnlyList<ProductoParaVenta>>.Exito([
            new ProductoParaVenta(
                ProductoId,
                "Cuaderno Espiral 100 hojas",
                15m,
                10m,
                150,
                true)
        ]);

    public Task<Result<IReadOnlyList<ProductoParaVenta>>> ObtenerParaVentaAsync(
        IReadOnlyCollection<string> productoIds,
        CancellationToken cancellationToken = default)
    {
        Consultas++;
        return Task.FromResult(Resultado);
    }
}

internal sealed class UsuarioActualFalso(
    int usuarioId = 1,
    string nombreUsuario = "admin",
    string iniciales = "AD") : IUsuarioActual
{
    public int? UsuarioId => usuarioId;
    public string? NombreUsuario => nombreUsuario;
    public string? Iniciales => iniciales;
}
