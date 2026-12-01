# Usuario actual y auditoría (bitácora)

**Rúbricas:** la del entregable anterior pedía registrar la bitácora «en los atributos de auditoría de las tablas en la BDD»; la del sprint final, que «todas las operaciones en los microservicios deben registrar el usuario que realizó dicha operación (atributos básicos de auditoría)», incluidas las de las sagas. El docente corrigió que debe guardarse el **Id puro** de cada microservicio, no un GUID ni el `sub` de Keycloak.

## Regla

`UsuarioCreacionId`, `UsuarioModificacionId` y `UsuarioAnulacionId` son `int` y guardan el **`Id` del usuario en el MS Usuarios**, en **todos** los microservicios (también en Usuarios: quién creó o modificó a otro usuario), junto con `FechaCreacion`, `FechaModificacion` y `FechaAnulacion` (UTC).

Vigencia: Ventas desde US-142/US-148; Usuarios desde US-172; Clientes desde US-173; Proveedores desde US-174; Productos desde US-175. Hasta entonces esos MS todavía guardan el `sub`.

## Puerto

Cada microservicio define su propio puerto (sin bibliotecas compartidas): `IUsuarioActual` en `Application/Ports/Secondary` (Hexagonal) o `Application/Abstractions` (Clean).

```csharp
public interface IUsuarioActual
{
    int? UsuarioId { get; }        // Id del usuario en el MS Usuarios
    string? NombreUsuario { get; } // preferred_username, para logs y textos
    string? Iniciales { get; }     // comprobante: el vendedor nunca con su nombre completo
}
```

Las capas de Dominio y Aplicación no dependen de `HttpContext` ni de RabbitMQ: los casos de uso conocen la abstracción y la infraestructura decide de dónde sale la identidad (inversión de dependencias).

## Adaptadores

| Adaptador | Dónde | De dónde sale el usuario |
|---|---|---|
| `UsuarioActualDesdeToken` | `Infrastructure/Seguridad/` de cada MS | Claim **`usuario_id`** del JWT validado (entero positivo) y `preferred_username`. Nunca de cabeceras ni del `sub` |
| `UsuarioActualDesdeMensaje` *(US-144)* | `Infrastructure/Mensajeria/` de Ventas y Productos | Campos `usuarioId` y `nombreUsuario` del evento (`eventos.md`). Se arma uno por *scope* de mensaje: lo que hace la saga queda a nombre de **quien inició la operación** |

## Si falta el usuario

- En HTTP, un token sin `usuario_id` válido se rechaza con **401** antes de llegar al caso de uso (`keycloak.md`, §4).
- En la saga, un evento sin `usuarioId` válido es un mensaje inválido: se registra y va a `saga.dlq` (`eventos.md`, §6).
- El repositorio **no** guarda una auditoría vacía: si el puerto no tiene usuario, el caso de uso devuelve un error de `Result`. Ningún MS acepta `null` en `UsuarioCreacionId` (antes Clientes, Categoría y Marca lo aceptaban; Proveedores y Producto lanzaban una excepción: se unifica en US-172 a US-175).

## Bitácora de la saga

Además de las columnas de auditoría:
- **Ventas:** `HistorialEstadoVenta` registra cada cambio de estado (`EstadoAnterior`, `EstadoNuevo`, `Motivo`, `UsuarioId`, `Fecha`, `MessageId`), en la misma transacción que el cambio.
- **Productos:** `movimientosStock` registra cada descuento y restauración (`ventaId`, `productoId`, `cantidad`, `tipo`, `usuarioId`, `fecha`, `messageId`), en la misma transacción de Mongo.

## En el Front

`_AuditoriaInfo` muestra «Creado por» y «Modificado por» con el **nombre** del usuario: `IAuditoriaService` pide `GET api/usuarios/nombres?ids=1,2` y traduce los Ids (desde US-172). Las fechas se muestran en hora de Bolivia.
