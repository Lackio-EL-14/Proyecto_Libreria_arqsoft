using System.Globalization;
using Libreria.Servicio.Reportes.Application.UseCases.Reportes;
using Libreria.Servicio.Reportes.Domain;
using Libreria.Servicio.Reportes.Domain.Reportes;
using Libreria.Servicio.Reportes.Application.Abstractions;

namespace Libreria.Servicio.Reportes.Application.Facades;

/// <summary>Fachada de entrada a los casos de uso de Reportes.</summary>
public sealed class ReporteFacade(
    ObtenerComprobanteReporteUseCase comprobante,
    ObtenerVentasPorClienteUseCase ventasPorCliente,
    ObtenerVentasPorCategoriaUseCase ventasPorCategoria,
    IUsuarioActual usuarioActual,
    IReportePdfGenerator generadorPdf,
    IReportChartRenderer chartRenderer)
{
    /// <summary>Mismo formato que las tablas del PDF: «1.234,50».</summary>
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-BO");

    public Task<Result<ComprobanteReporte>> ObtenerComprobanteAsync(int ventaId, CancellationToken ct) =>
        comprobante.EjecutarAsync(ventaId, ct);

    public Result<byte[]> GenerarComprobante(ComprobanteReporte comprobante)
    {
        var filas = comprobante.Lineas.Select(linea => (IReadOnlyList<object?>)[
            linea.Cantidad, linea.Descripcion, linea.PrecioUnitario, linea.Importe]).ToArray();
        var datosGenerales = new[]
        {
            $"Venta N.º {comprobante.Id} · Fecha: {HoraBolivia.DesdeUtc(comprobante.Fecha):dd/MM/yyyy HH:mm}",
            $"Cliente: {comprobante.ClienteRazonSocial} · CI/NIT: {comprobante.ClienteCiNit}",
            $"Vendedor: {comprobante.VendedorIniciales} · Estado: {comprobante.Estado}"
        };
        var resumen = new[]
        {
            $"Productos: {comprobante.Lineas.Count} · Unidades: {comprobante.Lineas.Sum(linea => linea.Cantidad)}",
            string.Create(Cultura, $"TOTAL: Bs {comprobante.Total:N2}"),
            $"Total en literal: {ImporteEnLiteral.Convertir(comprobante.Total)}"
        };
        return GenerarPdf("Comprobante de venta", ["Cant.", "Producto", "Precio (Bs)", "Subtotal (Bs)"], filas, resumen,
            encabezado: datosGenerales);
    }

    public Task<Result<IReadOnlyList<VentasPorClienteReporte>>> ObtenerVentasPorClienteAsync(
        DateOnly desde, DateOnly hasta, string orden, bool descendente, CancellationToken ct) =>
        ventasPorCliente.EjecutarAsync(desde, hasta, orden, descendente, ct);

    public Result<byte[]> GenerarVentasPorCliente(
        IReadOnlyList<VentasPorClienteReporte> filas, DateOnly desde, DateOnly hasta, string orden, bool descendente)
    {
        // Lista ordenada: el N.º muestra la posición de cada cliente en el orden pedido.
        var tabla = filas.Select((f, i) => (IReadOnlyList<object?>)[i + 1, f.Cliente, f.Monto]).ToArray();
        var criterio = string.Equals(orden, "Nombre", StringComparison.OrdinalIgnoreCase)
            ? (descendente ? "nombre del cliente, de la Z a la A" : "nombre del cliente, de la A a la Z")
            : (descendente ? "monto total, de mayor a menor" : "monto total, de menor a mayor");
        var resumen = filas.Count == 0
            ? new[] { "No hay ventas completadas en el período seleccionado." }
            : new[]
            {
                $"Clientes con ventas: {filas.Count}",
                string.Create(Cultura, $"Total vendido: Bs {filas.Sum(f => f.Monto):N2}")
            };
        return GenerarPdf("Ventas por cliente", ["N.º", "Cliente", "Monto total (Bs)"], tabla, resumen,
            encabezado: [Periodo(desde, hasta), $"Ordenado por: {criterio}", "Solo ventas completadas (sin pendientes, rechazadas ni anuladas)."]);
    }

    public Task<Result<IReadOnlyList<VentasPorCategoriaReporte>>> ObtenerVentasPorCategoriaAsync(
        DateOnly desde, DateOnly hasta, CancellationToken ct) => ventasPorCategoria.EjecutarAsync(desde, hasta, ct);

    public Result<byte[]> GenerarVentasPorCategoria(
        IReadOnlyList<VentasPorCategoriaReporte> filas, DateOnly desde, DateOnly hasta)
    {
        // Sin ventas no se dibuja un gráfico vacío: el resumen lo dice en palabras.
        var grafico = filas.Count == 0
            ? null
            : chartRenderer.Render(filas.Select(f => f.Categoria).ToArray(), filas.Select(f => f.Monto).ToArray());
        var resumen = filas.Count == 0
            ? new[] { "No hay ventas completadas en el período seleccionado." }
            : new[] { string.Create(Cultura, $"Total vendido: Bs {filas.Sum(f => f.Monto):N2}") };
        return GenerarPdf("Ventas por categoría", ["Categoría", "Total vendido (Bs)"],
            filas.Select(f => (IReadOnlyList<object?>)[f.Categoria, f.Monto]).ToArray(),
            resumen, grafico,
            encabezado: [Periodo(desde, hasta), "Solo ventas completadas (sin pendientes, rechazadas ni anuladas)."]);
    }

    private static string Periodo(DateOnly desde, DateOnly hasta) =>
        $"Período: del {desde.ToString("dd/MM/yyyy", Cultura)} al {hasta.ToString("dd/MM/yyyy", Cultura)}";

    public Result<byte[]> GenerarPdf(
        string titulo,
        IReadOnlyList<string> columnas,
        IReadOnlyList<IReadOnlyList<object?>> filas,
        IReadOnlyList<string>? resumen = null,
        byte[]? grafico = null,
        IReadOnlyList<string>? encabezado = null)
    {
        if (usuarioActual.UsuarioId is not > 0 || string.IsNullOrWhiteSpace(usuarioActual.NombreUsuario))
            return Result<byte[]>.Error("No se pudo identificar al usuario que genera el reporte.");

        var documento = new DocumentoReporte(
            titulo,
            usuarioActual.NombreUsuario,
            DateTimeOffset.UtcNow,
            columnas,
            filas,
            resumen,
            encabezado);
        return generadorPdf.Generar(documento, grafico);
    }
}
