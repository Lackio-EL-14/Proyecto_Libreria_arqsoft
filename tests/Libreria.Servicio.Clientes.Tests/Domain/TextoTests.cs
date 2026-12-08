using Libreria.Servicio.Clientes.Domain;

namespace Libreria.Servicio.Clientes.Tests.Domain;

public class TextoTests
{
    [Theory]
    [InlineData("  Juan   Pérez  ", "Juan Pérez")]
    [InlineData("  Juan\t\tPérez  ", "Juan Pérez")]
    [InlineData("Juan\u00A0\u00A0Pérez", "Juan Pérez")]
    [InlineData("Juan\r\n  Pérez", "Juan Pérez")]
    [InlineData("   \t\u00A0  ", "")]
    [InlineData(null, "")]
    public void Normalizar_collapses_all_whitespace_and_trims(string? input, string expected)
    {
        Assert.Equal(expected, Texto.Normalizar(input));
    }

    [Theory]
    [InlineData("  correo@ejemplo.bo  ", "correo@ejemplo.bo")]
    [InlineData("   \t\u00A0  ", null)]
    [InlineData(null, null)]
    public void NormalizarOpcional_returns_null_when_empty_or_whitespace(string? input, string? expected)
    {
        Assert.Equal(expected, Texto.NormalizarOpcional(input));
    }

    [Fact]
    public void Cliente_setters_normalize_all_text_fields_in_domain()
    {
        var cliente = new Cliente
        {
            CiNit = "  456\t7890  ",
            RazonSocial = "  Juan\t\u00A0  Pérez  ",
            Correo = "   \t  "
        };

        Assert.Equal("456 7890", cliente.CiNit);
        Assert.Equal("Juan Pérez", cliente.RazonSocial);
        Assert.Null(cliente.Correo);
    }
}
