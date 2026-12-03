using System.Text.RegularExpressions;

namespace Libreria.Servicio.Ventas.Domain.Entities;

/// <summary>Copia inmutable de un producto y sus valores al registrar la venta.</summary>
public sealed partial class DetalleVenta
{
    private const decimal MaximoDecimalSql = 9_999_999_999.99m;
    private DetalleVenta() { }

    public int DetalleVentaId { get; internal set; }
    public int VentaId { get; internal set; }
    public string ProductoId { get; private set; } = string.Empty;
    public string ProductoNombre { get; private set; } = string.Empty;
    public int Cantidad { get; private set; }
    public decimal PrecioUnitario { get; private set; }
    public decimal CostoUnitario { get; private set; }
    public decimal Importe => Cantidad * PrecioUnitario;
    public decimal Ganancia => Cantidad * (PrecioUnitario - CostoUnitario);

    public static Result<DetalleVenta> Crear(
        string? productoId,
        string? productoNombre,
        int cantidad,
        decimal precioUnitario,
        decimal costoUnitario)
    {
        var id = Texto.Normalizar(productoId).ToLowerInvariant();
        var nombre = Texto.Normalizar(productoNombre);
        var errores = new Dictionary<string, string>();

        if (!ObjectIdMongo().IsMatch(id))
            errores[nameof(ProductoId)] = "El identificador del producto debe tener 24 caracteres hexadecimales.";
        if (nombre.Length is 0 or > 200)
            errores[nameof(ProductoNombre)] = "El nombre del producto es obligatorio y admite hasta 200 caracteres.";
        if (cantidad <= 0)
            errores[nameof(Cantidad)] = "La cantidad debe ser mayor que cero.";
        if (precioUnitario < 0 || precioUnitario > MaximoDecimalSql)
            errores[nameof(PrecioUnitario)] = "El precio unitario no es válido.";
        if (costoUnitario < 0 || costoUnitario > MaximoDecimalSql)
            errores[nameof(CostoUnitario)] = "El costo unitario no es válido.";

        if (errores.Count > 0)
            return Result<DetalleVenta>.Fallo(Result.Validacion(errores));

        var precioNormalizado = decimal.Round(precioUnitario, 2, MidpointRounding.AwayFromZero);
        var costoNormalizado = decimal.Round(costoUnitario, 2, MidpointRounding.AwayFromZero);
        return Result<DetalleVenta>.Exito(new DetalleVenta
        {
            ProductoId = id,
            ProductoNombre = nombre,
            Cantidad = cantidad,
            PrecioUnitario = precioNormalizado,
            CostoUnitario = costoNormalizado
        });
    }

    internal static DetalleVenta Rehidratar(
        int detalleVentaId,
        int ventaId,
        string productoId,
        string productoNombre,
        int cantidad,
        decimal precioUnitario,
        decimal costoUnitario) => new()
        {
            DetalleVentaId = detalleVentaId,
            VentaId = ventaId,
            ProductoId = productoId,
            ProductoNombre = productoNombre,
            Cantidad = cantidad,
            PrecioUnitario = precioUnitario,
            CostoUnitario = costoUnitario
        };

    [GeneratedRegex("^[0-9a-f]{24}$", RegexOptions.CultureInvariant)]
    private static partial Regex ObjectIdMongo();
}
