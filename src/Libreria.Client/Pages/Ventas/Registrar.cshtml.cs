using System.Text.RegularExpressions;
using Libreria.Client.Adapters.Clientes;
using Libreria.Client.Adapters.Productos;
using Libreria.Client.Adapters.Ventas;
using Libreria.Client.Clients.Common;
using Libreria.Client.DTOs.Clientes;
using Libreria.Client.DTOs.Ventas;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Libreria.Client.Pages.Ventas;

public sealed class RegistrarModel(IVentasApi ventas, IClientesApi clientes, IProductosApi productos) : PageModel
{
    public ClienteInput Input { get; set; } = new();

    public void OnGet() { }

    public async Task<IActionResult> OnGetBuscarProductosAsync(string? nombre, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(nombre)) return new JsonResult(Array.Empty<object>());
        return new JsonResult(await productos.BuscarParaVentaAsync(nombre.Trim(), ct));
    }

    public async Task<IActionResult> OnGetBuscarClientesAsync(string? ciNit, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(ciNit)) return new JsonResult(Array.Empty<object>());
        var encontrados = await clientes.ObtenerClientesAsync(new FiltroClientes(ciNit.Trim()), ct);
        return new JsonResult(encontrados.Where(c => c.Estado));
    }

    public async Task<IActionResult> OnPostCrearClienteAsync([Bind(Prefix = "Input")] ClienteInput input, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            var errores = ModelState.Where(c => c.Value?.Errors.Count > 0)
                .ToDictionary(c => c.Key, c => c.Value!.Errors[0].ErrorMessage);
            return ErrorCliente(errores);
        }

        var resultado = await clientes.RegistrarClienteAsync(input, ct);
        if (!resultado.Exitoso) return ErrorCliente(resultado.Errores);

        // El adaptador existente no devuelve el cuerpo del alta. Buscar por CI/NIT exacto
        // permite seleccionar el cliente con su Id puro sin modificar el módulo de Clientes.
        try
        {
            var ciNit = Regex.Replace(input.CiNit.Trim(), @"\s+", " ");
            var encontrados = await clientes.ObtenerClientesAsync(new FiltroClientes(ciNit), ct);
            var cliente = encontrados.FirstOrDefault(c => c.Estado &&
                string.Equals(c.CiNit, ciNit, StringComparison.OrdinalIgnoreCase));
            if (cliente is not null) return new JsonResult(new { exitoso = true, cliente });
        }
        catch (Exception e) when (e is ApiClientException or ServicioNoDisponibleException)
        {
            // El alta fue confirmada; no volver a enviar el POST por una lectura fallida.
        }
        return new JsonResult(new { exitoso = false, clienteRegistrado = true,
            mensaje = "El cliente se registró, pero no fue posible seleccionarlo. Busque su CI/NIT." });
    }

    public async Task<IActionResult> OnGetEstadoAsync(int id, CancellationToken ct)
    {
        if (id <= 0) return BadRequest();
        var estado = await ventas.ObtenerEstadoAsync(id, ct);
        return estado is null ? NotFound() : new JsonResult(estado);
    }

    public async Task<IActionResult> OnPostGuardarVentaAsync([FromBody] RegistrarVentaInput? venta, CancellationToken ct)
    {
        if (!ModelState.IsValid || venta is null || venta.SolicitudId == Guid.Empty ||
            venta.ClienteId <= 0 || venta.Lineas is null || venta.Lineas.Count == 0 ||
            venta.Lineas.Any(l => l is null || l.Cantidad <= 0 || l.ProductoId is null ||
                !Regex.IsMatch(l.ProductoId, "^[0-9a-fA-F]{24}$")) ||
            venta.Lineas.Select(l => l.ProductoId).Distinct(StringComparer.OrdinalIgnoreCase).Count() != venta.Lineas.Count)
        {
            return ErrorVenta("Revise el cliente y los productos de la venta.", false);
        }

        var (resultado, registrada) = await ventas.RegistrarVentaAsync(venta, ct);
        if (resultado.Exitoso && registrada is { Id: > 0 })
            return new JsonResult(new { exitoso = true, venta = registrada,
                urlComprobante = Url.Page("/Ventas/Comprobante", new { id = registrada.Id }) }) { StatusCode = 202 };

        var mensaje = string.Join(" ", resultado.Errores.Values);
        if (string.IsNullOrWhiteSpace(mensaje)) mensaje = "No se pudo confirmar el resultado de la venta.";
        // ResultadoApi no expone el status original. Conservar la solicitud ante errores ambiguos.
        var incierto = resultado.Exitoso || resultado.Errores.Count == 0 && !resultado.NoEncontrado ||
            mensaje.Contains("no está disponible", StringComparison.OrdinalIgnoreCase) ||
            mensaje.Contains("no devolvió", StringComparison.OrdinalIgnoreCase) ||
            mensaje.Contains("no pudo completar", StringComparison.OrdinalIgnoreCase);
        return ErrorVenta(mensaje, incierto);
    }

    private static JsonResult ErrorCliente(IReadOnlyDictionary<string, string> errores) =>
        new(new { exitoso = false, errores }) { StatusCode = 400 };

    private static JsonResult ErrorVenta(string mensaje, bool reintentarMismaSolicitud) =>
        new(new { exitoso = false, mensaje, reintentarMismaSolicitud })
        { StatusCode = reintentarMismaSolicitud ? 503 : 400 };
}
