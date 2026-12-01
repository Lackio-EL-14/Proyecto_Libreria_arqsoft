# Eventos de la saga (US-143)

Saga **coreografiada**, confirmada con el docente: no hay orquestador. Ventas y Productos reaccionan a eventos; RabbitMQ solo es el *broker*. Estilo: **Event-Driven Architecture**. Planning: `docs/planning_sagas.md`, sección 3.

Cambiar este contrato (nombres, *routing keys*, campos) se avisa al equipo **antes** del PR.

## 1. Infraestructura en RabbitMQ

| Elemento | Nombre | Tipo / propiedades | Lo declara |
|---|---|---|---|
| Exchange principal | `saga.exchange` | *topic*, durable | Ventas y Productos al arrancar (idempotente) |
| Exchange de mensajes muertos | `saga.dlx` | *fanout*, durable | Ventas y Productos al arrancar |
| Cola de Ventas | `ventas.queue` | durable · `x-dead-letter-exchange = saga.dlx` | Ventas |
| Cola de Productos | `productos.queue` | durable · `x-dead-letter-exchange = saga.dlx` | Productos |
| Cola de Reportes *(opcional)* | `reportes.queue` | durable · `x-dead-letter-exchange = saga.dlx` | Reportes |
| Mensajes muertos | `saga.dlq` | durable, enlazada a `saga.dlx` | Ventas y Productos |

**Bindings:**

| Cola | *Routing keys* |
|---|---|
| `productos.queue` | `venta.registrada`, `venta.anulacion_solicitada` |
| `ventas.queue` | `stock.descontado`, `stock.rechazado`, `stock.restaurado`, `stock.restauracion_fallida` |
| `reportes.queue` *(opcional)* | `venta.completada` |

**Configuración** (sección `RabbitMQ` de cada MS): `RabbitMQ:Host` (`localhost`), `RabbitMQ:User` y `RabbitMQ:Password` (por entorno, desde `.env`: `RABBITMQ_USUARIO`, `RABBITMQ_PASSWORD`) y `RabbitMQ:Exchange` (`saga.exchange`). Cliente: `RabbitMQ.Client` **6.x** (API `IModel`).

## 2. Propiedades de cada mensaje

| Propiedad AMQP | Valor |
|---|---|
| `MessageId` | El mismo GUID del campo `messageId` del cuerpo (idempotencia) |
| `Type` | La *routing key* (por ejemplo, `venta.registrada`) |
| `ContentType` / `ContentEncoding` | `application/json` / `utf-8` |
| `DeliveryMode` | `2` (persistente) |
| `Timestamp` | Momento de publicación (UTC) |
| Cabecera `x-intentos` | Cuántas veces se reintentó (ausente en el primer envío) |

El cuerpo es JSON con nombres en **camelCase** (`JsonSerializerDefaults.Web`), como el REST. Fechas ISO 8601 en UTC. Dinero `decimal`.

## 3. Campos comunes (todos los eventos)

| Campo | Tipo | Para qué |
|---|---|---|
| `messageId` | GUID | Idempotencia: cada mensaje es único; un reenvío conserva el mismo |
| `ventaId` | int | **Id puro** de la venta en el MS Ventas (correlación de la saga) |
| `usuarioId` | int | **Id puro** del usuario en el MS Usuarios que inició la operación (claim `usuario_id`) → bitácora del consumidor |
| `nombreUsuario` | string | Logs y auditoría legible |
| `fechaUtc` | ISO 8601 | Cuándo ocurrió |

## 4. Eventos

| *Routing key* | Publica | Escucha | Campos propios | Efecto en quien lo recibe |
|---|---|---|---|---|
| `venta.registrada` | Ventas | Productos | `lineas: [{ productoId, cantidad }]` | Descuenta el stock de **todas** las líneas o de ninguna |
| `stock.descontado` | Productos | Ventas | — | La venta pasa a **Completada** (+ `venta.completada` al outbox) |
| `stock.rechazado` | Productos | Ventas | `motivo`, `productosConProblema: [productoId]` | La venta pasa a **Rechazada** con el motivo |
| `venta.anulacion_solicitada` | Ventas | Productos | `lineas: [{ productoId, cantidad }]` | Restaura el stock de todas las líneas |
| `stock.restaurado` | Productos | Ventas | — | La venta pasa a **Anulada** |
| `stock.restauracion_fallida` | Productos | Ventas | `motivo`, `productosConProblema: [productoId]` | La venta **vuelve a Completada** y guarda el motivo |
| `venta.completada` | Ventas | Reportes *(opcional)* | `total`, `clienteId` | Reportes puede preparar el comprobante |

`productoId` es el `_id` de Mongo del MS Productos: `string` de 24 caracteres hexadecimales en minúscula.

### Ejemplos

`venta.registrada`:

```json
{
  "messageId": "3f2c9a1e-7b4d-4c1a-9e8f-1a2b3c4d5e6f",
  "ventaId": 4,
  "usuarioId": 2,
  "nombreUsuario": "vendedor",
  "fechaUtc": "2026-12-04T14:00:00Z",
  "lineas": [
    { "productoId": "6750d0000000000000000001", "cantidad": 10 },
    { "productoId": "6750d0000000000000000003", "cantidad": 2 }
  ]
}
```

`stock.descontado` y `stock.restaurado` (solo los campos comunes; `messageId` es **nuevo**, no el del evento que respondieron):

```json
{
  "messageId": "8a7b6c5d-4e3f-4a1b-8c9d-0e1f2a3b4c5d",
  "ventaId": 4,
  "usuarioId": 2,
  "nombreUsuario": "vendedor",
  "fechaUtc": "2026-12-04T14:00:01Z"
}
```

`stock.rechazado` y `stock.restauracion_fallida`:

```json
{
  "messageId": "c1d2e3f4-a5b6-4c7d-8e9f-0a1b2c3d4e5f",
  "ventaId": 5,
  "usuarioId": 2,
  "nombreUsuario": "vendedor",
  "fechaUtc": "2026-12-04T14:05:01Z",
  "motivo": "Stock insuficiente para «Historia Universal 2026»: hay 1 y se pidieron 3.",
  "productosConProblema": ["6750d0000000000000000004"]
}
```

`venta.anulacion_solicitada` (lleva las líneas para no consultar a Ventas):

```json
{
  "messageId": "0f1e2d3c-4b5a-4968-8776-655443322110",
  "ventaId": 4,
  "usuarioId": 1,
  "nombreUsuario": "admin",
  "fechaUtc": "2026-12-04T15:00:00Z",
  "lineas": [
    { "productoId": "6750d0000000000000000001", "cantidad": 10 },
    { "productoId": "6750d0000000000000000003", "cantidad": 2 }
  ]
}
```

`venta.completada`:

```json
{
  "messageId": "5e4d3c2b-1a09-4f8e-9d7c-6b5a49382716",
  "ventaId": 4,
  "usuarioId": 2,
  "nombreUsuario": "vendedor",
  "fechaUtc": "2026-12-04T14:00:01Z",
  "total": 390.00,
  "clienteId": 1
}
```

## 5. Estados de la venta

```
Pendiente ──stock.descontado──► Completada ──(anular)──► Anulando ──stock.restaurado──► Anulada
    │                                                        │
    └──stock.rechazado──► Rechazada                          └──stock.restauracion_fallida──► Completada (con motivo)
```

| Desde | Evento o acción | Hacia | Quién la registra en `HistorialEstadoVenta` |
|---|---|---|---|
| — | `POST api/ventas` | Pendiente | Usuario del token (`usuario_id`) |
| Pendiente | `stock.descontado` | Completada | `usuarioId` del evento |
| Pendiente | `stock.rechazado` | Rechazada (`MotivoRechazo`) | `usuarioId` del evento |
| Completada | `POST api/ventas/{id}/anular` | Anulando | Usuario del token (Administrador) |
| Anulando | `stock.restaurado` | Anulada | `usuarioId` del evento |
| Anulando | `stock.restauracion_fallida` | Completada (con motivo) | `usuarioId` del evento |

Cualquier otra combinación es una **transición inválida**: el manejador la registra en el log, no cambia nada y devuelve un `Result` de error (por ejemplo, un `stock.descontado` de una venta ya Rechazada).

## 6. Reglas

**Outbox (US-145).** Quien cambia su estado y debe avisar guarda el evento en `Outbox` (Ventas: tabla; Productos: colección `outbox`) **en la misma transacción** que el cambio. Ningún caso de uso publica directo en RabbitMQ. `PublicadorOutbox` (`BackgroundService`) publica los pendientes cada 2 s, en orden, con *publisher confirms*, y marca `FechaPublicacion`; si RabbitMQ no está, cuenta el intento y los eventos esperan en la tabla.

Cómo se usa: el caso de uso envuelve el cambio en `IUnidadDeTrabajo.EjecutarAsync(...)` (commit solo si el `Result` es exitoso) y llama a `IOutbox.GuardarAsync(MensajeSalida.Crear(RoutingKeysSaga.X, new X(...)))`. Los repositorios escriben con la conexión y transacción compartidas (`SesionSql` en Ventas, `SesionMongo` en Productos). `IOutbox` fuera de una unidad de trabajo lanza. Los eventos de esta sección existen como *records* (`EventosSaga.cs`) en cada servicio.

**Consumo (US-144).**
- Un *scope* de DI por mensaje; `prefetch` 10; confirmación **manual** (`BasicAck`) **después** del commit.
- **Strategy:** el `DespachadorEventos` elige el `IManejadorEvento` cuya `RoutingKey` coincide con la del mensaje. Prohibido `switch` o `if/else` por tipo de evento.
- El mensaje viene de afuera: se valida (JSON bien formado, campos obligatorios, `productoId` con formato de `ObjectId`). Un mensaje inválido o con *routing key* desconocida se registra en el log y va a `saga.dlq` sin tumbar el consumidor.
- Un error **de negocio** (`Result` con error: transición inválida, venta inexistente) se registra y el mensaje se **confirma**: reintentarlo daría lo mismo.
- Un error **inesperado** (excepción: BD caída) se reintenta: el consumidor vuelve a publicar una copia con `x-intentos` + 1 y confirma el original. Al **tercer** fallo hace `BasicNack(requeue: false)` y RabbitMQ lo manda a `saga.dlq` por `saga.dlx`.

**Idempotencia (US-146).** El consumidor inserta el `messageId` en `MensajesProcesados` (Ventas: tabla con clave primaria; Productos: colección con índice único) **en la misma transacción** que su cambio. Si ya existía, es un duplicado: no hace nada y confirma el mensaje. En la API, `POST api/ventas` es idempotente por `SolicitudId` (índice único en `Venta`).

**Transacciones en Productos.** MongoDB corre como *replica set* `rs0` (US-141): descontar o restaurar todas las líneas, `movimientosStock`, `outbox` y `mensajesProcesados` van en **una sola transacción** de sesión. Todo o nada.

**Bitácora (US-144, US-148, US-153).**
- El consumidor arma el usuario actual del *scope* desde el mensaje (`UsuarioActualDesdeMensaje`, con `usuarioId` y `nombreUsuario`): lo que hace la saga queda auditado a nombre de quien inició la operación, con el **Id puro del MS Usuarios** (nunca el `sub` de Keycloak).
- Ventas registra cada cambio de estado en `HistorialEstadoVenta` (`EstadoAnterior`, `EstadoNuevo`, `Motivo`, `UsuarioId`, `Fecha`, `MessageId`).
- Productos registra cada movimiento en `movimientosStock` (`ventaId`, `productoId`, `cantidad`, `tipo` = `Venta` | `Anulacion`, `usuarioId`, `fecha`, `messageId`) y actualiza `usuarioModificacionId` del producto.

## 7. Diagramas de secuencia

### Flujo feliz: venta completada

```mermaid
sequenceDiagram
    autonumber
    actor V as Vendedor
    participant F as Front
    participant G as Gateway
    participant VS as MS Ventas
    participant R as RabbitMQ (saga.exchange)
    participant P as MS Productos
    V->>F: Confirma la venta
    F->>G: POST api/ventas (SolicitudId, Bearer)
    G->>VS: POST api/ventas
    VS->>VS: Valida, guarda Venta «Pendiente» + historial + Outbox(venta.registrada) en 1 transacción
    VS-->>F: 202 { id, estado: "Pendiente" }
    VS->>R: PublicadorOutbox publica venta.registrada
    R->>P: productos.queue
    P->>P: Descuenta todas las líneas + movimientosStock + MensajesProcesados + Outbox(stock.descontado) en 1 transacción
    P->>R: PublicadorOutbox publica stock.descontado
    R->>VS: ventas.queue
    VS->>VS: Completada + historial + MensajesProcesados + Outbox(venta.completada)
    loop Cada segundo (máximo ~20 s)
        F->>G: GET api/ventas/{id}/estado
        G->>VS: GET api/ventas/{id}/estado
        VS-->>F: { estado }
    end
    F->>F: Abre /Ventas/Comprobante/{id} en otra pestaña (PDF de Reportes)
```

### Rechazo por stock insuficiente

```mermaid
sequenceDiagram
    autonumber
    participant VS as MS Ventas
    participant R as RabbitMQ
    participant P as MS Productos
    participant F as Front
    VS->>R: venta.registrada (desde el outbox)
    R->>P: productos.queue
    P->>P: Una línea sin stock → no descuenta ninguna (todo o nada)
    P->>P: MensajesProcesados + Outbox(stock.rechazado) en 1 transacción
    P->>R: stock.rechazado { motivo, productosConProblema }
    R->>VS: ventas.queue
    VS->>VS: Rechazada con MotivoRechazo + historial
    F->>VS: GET api/ventas/{id}/estado
    VS-->>F: { estado: "Rechazada", motivo }
    F->>F: Muestra el motivo; el formulario conserva las líneas
```

### Anulación con restauración del stock

```mermaid
sequenceDiagram
    autonumber
    actor A as Administrador
    participant VS as MS Ventas
    participant R as RabbitMQ
    participant P as MS Productos
    A->>VS: POST api/ventas/{id}/anular { motivo } (vía gateway)
    VS->>VS: Solo si está Completada → Anulando + motivo + UsuarioAnulacionId + Outbox(venta.anulacion_solicitada)
    VS-->>A: 202
    VS->>R: venta.anulacion_solicitada { lineas }
    R->>P: productos.queue
    alt Se restauran todas las líneas
        P->>P: Suma el stock + movimientosStock(Anulacion) + Outbox(stock.restaurado)
        P->>R: stock.restaurado
        R->>VS: ventas.queue
        VS->>VS: Anulada + historial
    else Falla la restauración
        P->>R: stock.restauracion_fallida { motivo }
        R->>VS: ventas.queue
        VS->>VS: Vuelve a Completada con el motivo + historial
    end
```
