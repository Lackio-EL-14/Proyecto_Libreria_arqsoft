using Libreria.Servicio.Productos.Domain.Entities;
using Libreria.Servicio.Productos.Infrastructure.Mongo;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;

namespace Libreria.Servicio.Productos.Tests.Domain;

[CollectionDefinition("SerializacionMongo",
    DisableParallelization = true)]
public sealed class ColeccionSerializacionMongo
{
}

[Collection("SerializacionMongo")]
public sealed class SerializacionMongoTests
{
    [Fact]
    public void Catalogos_utilizan_objectid_puro()
    {
        MongoSerialization.Configurar();

        var categoria = new Categoria
        {
            Id = "6750ca000000000000000001",
            UsuarioCreacionId = 1
        };

        var marca = new Marca
        {
            Id = "6750b0000000000000000001",
            UsuarioCreacionId = 1
        };

        foreach (var bson in new[]
        {
            categoria.ToBsonDocument(),
            marca.ToBsonDocument()
        })
        {
            Assert.Equal(BsonType.ObjectId, bson["_id"].BsonType);
            Assert.Equal(BsonType.Int32, bson["usuarioCreacionId"].BsonType);
            Assert.False(bson.Contains("publicId"));
        }
    }

    [Fact]
    public void Producto_serializa_y_recupera_sus_identificadores()
    {
        MongoSerialization.Configurar();

        var producto = new Producto
        {
            Id = "6750d0000000000000000001",
            Nombre = "Cuaderno",
            UsuarioCreacionId = 1,
            Categoria = new ReferenciaCatalogo
            {
                Id = "6750ca000000000000000001",
                Nombre = "Material escolar"
            },
            Marca = new ReferenciaCatalogo
            {
                Id = "6750b0000000000000000001",
                Nombre = "Faber-Castell"
            }
        };

        var bson = producto.ToBsonDocument();

        Assert.Equal(BsonType.ObjectId, bson["_id"].BsonType);
        Assert.Equal(BsonType.Int32, bson["usuarioCreacionId"].BsonType);
        Assert.False(bson.Contains("publicId"));

        foreach (var campo in new[] { "categoria", "marca" })
        {
            var referencia = bson[campo].AsBsonDocument;

            Assert.Equal(BsonType.String, referencia["id"].BsonType);
            Assert.False(referencia.Contains("_id"));
            Assert.False(referencia.Contains("publicId"));
        }

        var recuperado = BsonSerializer.Deserialize<Producto>(bson);

        Assert.Equal(producto.Id, recuperado.Id);
        Assert.Equal(producto.Categoria.Id, recuperado.Categoria.Id);
        Assert.Equal(producto.Marca.Id, recuperado.Marca.Id);
        Assert.Equal(1, recuperado.UsuarioCreacionId);
    }
}
