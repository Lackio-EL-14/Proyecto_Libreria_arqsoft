using Libreria.Servicio.Reportes.Presentation.Comun;
using Libreria.Servicio.Reportes.Domain;
using Microsoft.AspNetCore.Mvc;

namespace Libreria.Servicio.Reportes.Tests.Domain;

/// <summary>Patrón Result del dominio y su traducción a HTTP (incluido el 503 cuando falla otro microservicio).</summary>
public class ResultTests
{
    [Fact]
    public void Success_EsExitoSinErrores()
    {
        var resultado = Result.Success();

        Assert.True(resultado.IsSuccess);
        Assert.False(resultado.IsError);
        Assert.Empty(resultado.Errors());
    }

    [Fact]
    public void Error_GuardaElMensaje()
    {
        var resultado = Result.Error("La fecha final no puede ser anterior a la inicial.");

        Assert.True(resultado.IsError);
        Assert.Equal(TipoError.Validacion, resultado.Tipo);
        Assert.Equal(["La fecha final no puede ser anterior a la inicial."], resultado.Errors());
    }

    [Fact]
    public void ResultConValor_SoloTieneValorSiFueExitoso()
    {
        Result<int> exito = 7;
        var fallo = Result<int>.Error("No válido.");

        Assert.Equal(7, exito.Valor);
        Assert.Throws<InvalidOperationException>(() => fallo.Valor);
    }

    [Theory]
    [InlineData(TipoError.Validacion, 400)]
    [InlineData(TipoError.NoEncontrado, 404)]
    [InlineData(TipoError.Conflicto, 409)]
    [InlineData(TipoError.NoDisponible, 503)]
    public void CadaTipoDeError_SeTraduceASuCodigoHttp(TipoError tipo, int esperado)
    {
        var resultado = tipo switch
        {
            TipoError.Validacion => Result.Error("Dato no válido."),
            TipoError.NoEncontrado => Result.NoEncontrado("No existe la venta del comprobante."),
            TipoError.Conflicto => Result.Conflicto("Estado", "La venta todavía está pendiente."),
            _ => Result.NoDisponible("El servicio de Ventas no está disponible.")
        };

        var respuesta = resultado.AProblemDetails();

        Assert.Equal(esperado, respuesta.StatusCode);
        Assert.IsAssignableFrom<ProblemDetails>(respuesta.Value);
    }

    [Fact]
    public void NoDisponible_LlevaElMensajeEnElDetalle()
    {
        var problema = (ProblemDetails)Result.NoDisponible("El servicio de Clientes no está disponible.").AProblemDetails().Value!;

        Assert.Equal("El servicio de Clientes no está disponible.", problema.Detail);
    }
}
