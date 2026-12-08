using Libreria.Servicio.Proveedores.Domain;

namespace Libreria.Servicio.Proveedores.Tests.Domain;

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
    [InlineData("  Ejecutiva\t  comercial  ", "Ejecutiva comercial")]
    [InlineData("   \t\u00A0  ", null)]
    [InlineData(null, null)]
    public void NormalizarOpcional_collapses_whitespace_and_returns_null_when_empty(string? input, string? expected)
    {
        Assert.Equal(expected, Texto.NormalizarOpcional(input));
    }

    [Fact]
    public void Proveedor_and_contacto_setters_normalize_all_text_fields_in_domain()
    {
        var proveedor = new Proveedor
        {
            Nit = "  1020\t3040  ",
            RazonSocial = "  Editorial\t\u00A0  Andina  ",
            Telefono = "  336\t0001  ",
            Correo = "   \t  ",
            ContactoPrincipal = new ContactoProveedor
            {
                Nombre = "  Juan   Pérez  ",
                Cargo = "  Jefe\t\u00A0  de   Ventas  ",
                Telefono = "  700\t10001  ",
                Correo = "  ana@andina.bo  "
            }
        };

        Assert.Equal("1020 3040", proveedor.Nit);
        Assert.Equal("Editorial Andina", proveedor.RazonSocial);
        Assert.Equal("336 0001", proveedor.Telefono);
        Assert.Null(proveedor.Correo);
        Assert.Equal("Juan Pérez", proveedor.ContactoPrincipal.Nombre);
        Assert.Equal("Jefe de Ventas", proveedor.ContactoPrincipal.Cargo);
        Assert.Equal("700 10001", proveedor.ContactoPrincipal.Telefono);
        Assert.Equal("ana@andina.bo", proveedor.ContactoPrincipal.Correo);
    }
}
