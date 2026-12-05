using System.Threading;
using Libreria.Servicio.Productos.Domain;
using Libreria.Servicio.Productos.Domain.Entities;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Bson.Serialization.IdGenerators;

namespace Libreria.Servicio.Productos.Infrastructure.Mongo;

public static class MongoSerialization
{
    private static int _configurada;

    public static void Configurar()
    {
        if (Interlocked.Exchange(ref _configurada, 1) == 1)
            return;

        // Los identificadores GUID de mensajería conservan
        // su representación como texto.
        BsonSerializer.RegisterSerializer(
            new GuidSerializer(BsonType.String));

        var convenciones = new ConventionPack
        {
            new CamelCaseElementNameConvention(),
            new IgnoreExtraElementsConvention(true)
        };

        ConventionRegistry.Register(
            "LibreriaProductos",
            convenciones,
            tipo => tipo.Namespace?.StartsWith(
                "Libreria.Servicio.Productos",
                StringComparison.Ordinal) == true);

        // Las referencias embebidas utilizan id como string,
        // no _id como los documentos principales.
        BsonClassMap.RegisterClassMap<ReferenciaCatalogo>(mapa =>
        {
            mapa.MapMember(x => x.Id)
                .SetElementName("id");

            mapa.MapMember(x => x.Nombre)
                .SetElementName("nombre");

            mapa.SetIgnoreExtraElements(true);
        });

        BsonClassMap.RegisterClassMap<MovimientoStock>(mapa =>
        {
            mapa.AutoMap();

            mapa.MapIdMember(x => x.Id)
                .SetSerializer(new StringSerializer(BsonType.ObjectId))
                .SetIdGenerator(StringObjectIdGenerator.Instance);

            mapa.MapMember(x => x.Tipo)
                .SetSerializer(
                    new EnumSerializer<TipoMovimientoStock>(
                        BsonType.String));
        });

        BsonClassMap.RegisterClassMap<Producto>(mapa =>
        {
            mapa.AutoMap();
            mapa.MapIdMember(x => x.Id)
                .SetSerializer(new StringSerializer(BsonType.ObjectId));
        });

        BsonClassMap.RegisterClassMap<Categoria>(mapa =>
        {
            mapa.AutoMap();
            mapa.MapIdMember(x => x.Id)
                .SetSerializer(new StringSerializer(BsonType.ObjectId));
        });

        BsonClassMap.RegisterClassMap<Marca>(mapa =>
        {
            mapa.AutoMap();
            mapa.MapIdMember(x => x.Id)
                .SetSerializer(new StringSerializer(BsonType.ObjectId));
        });
    }
}
