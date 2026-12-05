using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Domain.Entities;

namespace Libreria.Servicio.Productos.Tests.Domain;

public sealed class IdentificadorYTextoTests
{
    [Theory]
    [InlineData("6750d0000000000000000001", true)]
    [InlineData("abcdef1234567890abcdef12", true)]
    [InlineData("6750D0000000000000000001", false)]
    [InlineData("6750z0000000000000000001", false)]
    [InlineData("123", false)]
    [InlineData("", false)]
    [InlineData(" ", false)]
    [InlineData(null, false)]
    public void Valida_identificador_puro(
        string? id, bool esperado)
    {
        Assert.Equal(
            esperado, IdentificadorMongo.EsValido(id));
    }

    [Theory]
    [InlineData("  Material   escolar  ", "Material escolar")]
    [InlineData("Libro\t\n de   texto", "Libro de texto")]
    [InlineData(" Faber-Castell ", "Faber-Castell")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    [InlineData(null, "")]
    public void Normaliza_textos(
        string? entrada, string esperado)
    {
        Assert.Equal(esperado, Texto.Normalizar(entrada));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\n ")]
    public void Texto_opcional_vacio_se_convierte_en_null(
        string? entrada)
    {
        Assert.Null(Texto.NormalizarOpcional(entrada));
    }

    [Fact]
    public void Entidades_normalizan_al_crear_y_editar()
    {
        var categoria = new Categoria
        {
            Nombre = "  Material   escolar ",
            Ubicacion = " Estante   principal ",
            Descripcion = "   "
        };

        var marca = new Marca
        {
            Nombre = "  Marca   prueba ",
            Descripcion = " Útiles   escolares "
        };

        var producto = new Producto
        {
            Nombre = "  Cuaderno   Espiral ",
            DescripcionEspecifica = " 100   hojas "
        };

        Assert.Equal("Material escolar", categoria.Nombre);
        Assert.Equal("Estante principal", categoria.Ubicacion);
        Assert.Null(categoria.Descripcion);

        Assert.Equal("Marca prueba", marca.Nombre);
        Assert.Equal("Útiles escolares", marca.Descripcion);

        Assert.Equal("Cuaderno Espiral", producto.Nombre);
        Assert.Equal("100 hojas", producto.DescripcionEspecifica);

        producto.Nombre = " Cuaderno   nuevo ";
        producto.DescripcionEspecifica = "   ";

        Assert.Equal("Cuaderno nuevo", producto.Nombre);
        Assert.Null(producto.DescripcionEspecifica);
    }
}
