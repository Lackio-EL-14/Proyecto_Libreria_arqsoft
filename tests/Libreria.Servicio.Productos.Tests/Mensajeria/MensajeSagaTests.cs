using Libreria.Servicio.Productos.Application.Mensajeria;

namespace Libreria.Servicio.Productos.Tests.Mensajeria;

/// <summary>El mensaje viene de afuera: se valida y se trata como dato (docs/contratos/eventos.md, §3).</summary>
public sealed class MensajeSagaTests
{
    [Fact]
    public void Un_mensaje_valido_expone_los_campos_comunes_y_los_propios()
    {
        var messageId = Guid.NewGuid();
        var json = MensajesDePrueba.Json(messageId.ToString(), ventaId: 5, usuarioId: 2, nombreUsuario: "  vendedor ", motivo: "Stock insuficiente.");

        var resultado = MensajeSaga.Crear("venta.anulacion_solicitada", json);

        Assert.True(resultado.IsSuccess);
        var mensaje = resultado.Valor;
        Assert.Equal(messageId, mensaje.MessageId);
        Assert.Equal("venta.anulacion_solicitada", mensaje.RoutingKey);
        Assert.Equal(5, mensaje.VentaId);
        Assert.Equal(2, mensaje.UsuarioId);
        Assert.Equal("vendedor", mensaje.NombreUsuario);
        Assert.Equal(new DateTime(2026, 12, 4, 14, 0, 1, DateTimeKind.Utc), mensaje.FechaUtc);
        Assert.Equal("Stock insuficiente.", mensaje.Leer<CamposDeRechazo>()!.Motivo);
    }

    public static TheoryData<string, string?> MensajesInvalidos() => new()
    {
        { "vacío", "" },
        { "no es JSON", "{ esto no es json" },
        { "no es un objeto", "[1, 2]" },
        { "sin messageId", """{"ventaId":4,"usuarioId":2,"nombreUsuario":"vendedor","fechaUtc":"2026-12-04T14:00:01Z"}""" },
        { "messageId no GUID", """{"messageId":"abc","ventaId":4,"usuarioId":2,"fechaUtc":"2026-12-04T14:00:01Z"}""" },
        { "ventaId cero", MensajesDePrueba.Json(ventaId: 0) },
        { "usuarioId cero", MensajesDePrueba.Json(usuarioId: 0) },
        { "usuarioId negativo", MensajesDePrueba.Json(usuarioId: -1) },
        { "ventaId como texto", """{"messageId":"8a7b6c5d-4e3f-4a1b-8c9d-0e1f2a3b4c5d","ventaId":"4","usuarioId":2,"fechaUtc":"2026-12-04T14:00:01Z"}""" },
        { "fecha inválida", MensajesDePrueba.Json(fechaUtc: "ayer") }
    };

    [Theory]
    [MemberData(nameof(MensajesInvalidos))]
    public void Un_mensaje_invalido_devuelve_error_sin_lanzar(string caso, string? json)
    {
        var resultado = MensajeSaga.Crear("venta.registrada", json);

        Assert.True(resultado.IsError, caso);
        Assert.NotEmpty(resultado.Errors());
    }

    [Fact]
    public void Sin_routing_key_es_invalido()
    {
        Assert.True(MensajeSaga.Crear(" ", MensajesDePrueba.Json()).IsError);
    }

    private sealed record CamposDeRechazo(string? Motivo);
}
