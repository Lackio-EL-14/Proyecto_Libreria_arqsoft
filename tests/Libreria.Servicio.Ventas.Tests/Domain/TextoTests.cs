using Libreria.Servicio.Ventas.Domain;

namespace Libreria.Servicio.Ventas.Tests.Domain;

/// <summary>Bug del docente (US-167): textos con Trim y espacios internos reducidos, antes de validar.</summary>
public class TextoTests
{
    [Theory]
    [InlineData("  Juan   Pérez  ", "Juan Pérez")]
    [InlineData("Juan\tPérez", "Juan Pérez")]
    [InlineData(" Juan  Pérez ", "Juan Pérez")]
    [InlineData("Juan\r\n  Pérez", "Juan Pérez")]
    [InlineData("Sin cambios", "Sin cambios")]
    public void Normalizar_QuitaEspaciosDeMas(string entrada, string esperado)
    {
        Assert.Equal(esperado, Texto.Normalizar(entrada));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t  ")]
    public void Normalizar_SoloEspacios_EsVacio(string? entrada)
    {
        Assert.Equal(string.Empty, Texto.Normalizar(entrada));
        Assert.Null(Texto.NormalizarOpcional(entrada));
    }

    [Fact]
    public void NormalizarOpcional_ConTexto_LoNormaliza()
    {
        Assert.Equal("Cliente frecuente", Texto.NormalizarOpcional("  Cliente   frecuente "));
    }
}
