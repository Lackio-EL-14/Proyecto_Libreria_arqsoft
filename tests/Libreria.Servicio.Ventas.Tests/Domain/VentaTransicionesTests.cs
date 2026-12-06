using Libreria.Servicio.Ventas.Domain;
using Libreria.Servicio.Ventas.Domain.Entities;

namespace Libreria.Servicio.Ventas.Tests.Domain;

public sealed class VentaTransicionesTests
{
    [Fact]
    public void Completar_pendiente_actualiza_estado_auditoria_e_historial()
    {
        var venta = Pendiente();
        var mensaje = Guid.NewGuid();
        var fecha = new DateTime(2026, 12, 3, 15, 0, 0, DateTimeKind.Utc);

        var resultado = venta.Completar(2, mensaje, fecha);

        Assert.True(resultado.IsSuccess);
        Assert.Equal(EstadoVenta.Completada, venta.Estado);
        Assert.Equal(2, venta.UsuarioModificacionId);
        Assert.Equal(fecha, venta.FechaModificacion);
        Assert.Equal(mensaje, venta.Historial[^1].MessageId);
    }

    [Fact]
    public void Completar_no_permite_procesar_dos_veces()
    {
        var venta = Completada();

        var resultado = venta.Completar(2, Guid.NewGuid());

        Assert.True(resultado.IsError);
        Assert.Equal(TipoError.Conflicto, resultado.Tipo);
        Assert.Equal(2, venta.Historial.Count);
    }

    [Fact]
    public void Completar_rechaza_message_id_vacio()
    {
        var resultado = Pendiente().Completar(2, Guid.Empty);

        Assert.True(resultado.IsError);
        Assert.Equal(TipoError.Validacion, resultado.Tipo);
    }

    [Fact]
    public void Rechazar_normaliza_motivo_y_registra_evento()
    {
        var venta = Pendiente();
        var resultado = venta.Rechazar("  Sin\t stock  ", 2, Guid.NewGuid());

        Assert.True(resultado.IsSuccess);
        Assert.Equal(EstadoVenta.Rechazada, venta.Estado);
        Assert.Equal("Sin stock", venta.MotivoRechazo);
        Assert.Equal("Sin stock", venta.Historial[^1].Motivo);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Rechazar_exige_motivo(string? motivo)
    {
        var resultado = Pendiente().Rechazar(motivo, 2, Guid.NewGuid());

        Assert.True(resultado.IsError);
        Assert.Equal(TipoError.Validacion, resultado.Tipo);
    }

    [Theory]
    [InlineData("corto")]
    [InlineData("123456789")]
    public void Solicitar_anulacion_exige_diez_caracteres(string motivo)
    {
        var resultado = Completada().SolicitarAnulacion(motivo, 1);

        Assert.True(resultado.IsError);
        Assert.Equal(TipoError.Validacion, resultado.Tipo);
    }

    [Fact]
    public void Solicitar_anulacion_normaliza_y_pasa_a_anulando()
    {
        var venta = Completada();
        var resultado = venta.SolicitarAnulacion("  Pedido\t duplicado  ", 1);

        Assert.True(resultado.IsSuccess);
        Assert.Equal(EstadoVenta.Anulando, venta.Estado);
        Assert.Equal("Pedido duplicado", venta.MotivoAnulacion);
        Assert.Equal(1, venta.UsuarioAnulacionId);
        Assert.Null(venta.FechaAnulacion);
    }

    [Fact]
    public void Solicitar_anulacion_solo_admite_venta_completada()
    {
        var resultado = Pendiente().SolicitarAnulacion("Pedido duplicado", 1);

        Assert.True(resultado.IsError);
        Assert.Equal(TipoError.Conflicto, resultado.Tipo);
    }

    [Fact]
    public void Confirmar_anulacion_finaliza_y_guarda_fecha()
    {
        var venta = Anulando();
        var fecha = new DateTime(2026, 12, 3, 16, 0, 0, DateTimeKind.Utc);
        var resultado = venta.ConfirmarAnulacion(1, Guid.NewGuid(), fecha);

        Assert.True(resultado.IsSuccess);
        Assert.Equal(EstadoVenta.Anulada, venta.Estado);
        Assert.Equal(fecha, venta.FechaAnulacion);
        Assert.Equal(4, venta.Historial.Count);
    }

    [Fact]
    public void Confirmar_anulacion_no_admite_doble_anulacion()
    {
        var venta = Anulando();
        Assert.True(venta.ConfirmarAnulacion(1, Guid.NewGuid()).IsSuccess);

        var segundo = venta.ConfirmarAnulacion(1, Guid.NewGuid());

        Assert.True(segundo.IsError);
        Assert.Equal(TipoError.Conflicto, segundo.Tipo);
    }

    [Fact]
    public void Restauracion_fallida_vuelve_a_completada_con_motivo()
    {
        var venta = Anulando();
        var resultado = venta.RegistrarRestauracionFallida(
            "  Productos no disponibles  ", 1, Guid.NewGuid());

        Assert.True(resultado.IsSuccess);
        Assert.Equal(EstadoVenta.Completada, venta.Estado);
        Assert.Equal("Productos no disponibles", venta.MotivoRechazo);
        Assert.Equal("Productos no disponibles", venta.Historial[^1].Motivo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Transicion_rechaza_usuario_invalido(int usuarioId)
    {
        var venta = Pendiente();
        var resultado = venta.Completar(usuarioId, Guid.NewGuid());

        Assert.True(resultado.IsError);
        Assert.Equal(EstadoVenta.Pendiente, venta.Estado);
        Assert.Single(venta.Historial);
    }

    private static Venta Pendiente() => Venta.Crear(Guid.NewGuid(), 1, "123", "Cliente",
        [DetalleVenta.Crear("6750d0000000000000000001", "Producto", 1, 10m, 5m).Valor],
        "A", 1).Valor;

    private static Venta Completada()
    {
        var venta = Pendiente();
        Assert.True(venta.Completar(2, Guid.NewGuid()).IsSuccess);
        return venta;
    }

    private static Venta Anulando()
    {
        var venta = Completada();
        Assert.True(venta.SolicitarAnulacion("Pedido duplicado", 1).IsSuccess);
        return venta;
    }
}
