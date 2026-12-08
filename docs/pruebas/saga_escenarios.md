# Saga de punta a punta: guion de escenarios y demostración (US-147)

Guion para probar la saga dos veces antes de la defensa y para mostrarla en vivo. Contratos: `docs/contratos/eventos.md` y `docs/contratos/rest-por-servicio.md`. Ids de la semilla: `docs/contratos/datos-semilla.md`.

**Estado (01/12):** la infraestructura de la saga ya está en `develop`: RabbitMQ, Outbox, idempotencia, Strategy y bitácora (US-141 a US-146 y US-172), probada contra los servicios reales. Los escenarios necesitan además estas historias:

| Necesita | Historia | Dueño |
|---|---|---|
| Registrar, consultar, anular y comprobante en Ventas | US-148, US-149, US-151, US-152 | Cesar |
| Manejadores de Ventas (`stock.*`) | US-150 | Cesar |
| Descontar y restaurar stock, `movimientosStock` | US-153 | Josue |
| Manejadores de Productos (`venta.*`) | US-154 | Josue |
| `buscar` y `para-venta`; Ids puros en Productos | US-155, US-175 | Josue |
| Pantalla «Registrar venta» y seguimiento | US-156, US-157 | Gabriel |
| Listado, detalle y anulación en la UI | US-158, US-159 | Mateo |
| Comprobante PDF | US-162 | Mauricio |

Cada escenario indica qué historias usa. Si alguna falta, se puede ejecutar por la API con un token de `libreria-pruebas` (`docs/contratos/keycloak.md` §5); la UI es lo que se muestra en la defensa.

---

## 0. Preparación (antes de cada ejecución y antes de la defensa)

```powershell
docker compose down -v
docker compose up -d
docker compose ps -a          # BD, rabbitmq y keycloak «healthy»; *-init y keycloak-configurar «Exited (0)»
./run-all.ps1                 # los 8 procesos en OK
```

Abrir en el navegador, en este orden:
1. **Consola de RabbitMQ:** `http://localhost:15672` (`RABBITMQ_USUARIO` / `RABBITMQ_PASSWORD` de `.env`), pestaña **Queues**. Deben estar `productos.queue` y `ventas.queue` con **1 consumidor** cada una y los *bindings* de los manejadores (Queues → la cola → Bindings), más `saga.dlq`.
2. **Front:** `http://localhost:5000`, una ventana con `vendedor` y otra de incógnito con `admin`.

Para ver la saga de una venta desde la consola (BD de Ventas, Mongo y colas en una pantalla):

```powershell
./scripts/saga/estado-saga.ps1 -VentaId <id>
```

Muestra: la venta, sus líneas, el **historial de estados** (bitácora de la saga, con `UsuarioId` y `MessageId`), el outbox de los dos servicios, los mensajes procesados, el **stock** y los **movimientos de stock** de sus productos, y las colas. Usa `docker exec`: no lee `.env` ni muestra contraseñas.

Stock semilla de los productos (para comparar): Cuaderno Espiral `…0001` = **150** · Caja Bolígrafos `…0002` = **80** · Libro Matemáticas `…0003` = **40** · Historia Universal `…0004` = **25** · Calculadora Científica `…0005` = **30**. Las ventas semilla 1 a 3 **no** descontaron este stock.

---

## E1. Venta correcta (flujo feliz)
*Usa US-148, 149, 150, 153, 154, 155, 156, 157 y 162.*

1. Con **vendedor**: Ventas → Registrar venta. Cliente: buscar «9999999» → Universidad Mayor.
2. Agregar **2 × Cuaderno Espiral** (`…0001`) y **1 × Calculadora Científica** (`…0005`). Total: 2 × 15 + 85 = **115,00**.
3. «Guardar» → modal de confirmación → Confirmar.

**Resultado esperado**
- La UI muestra «Procesando venta…» y en 1 a 3 s abre el **comprobante PDF** en otra pestaña (vendedor con **iniciales**, no con el nombre completo).
- `estado-saga.ps1 -VentaId <id>`:
  - Venta **Completada**, `UsuarioCreacionId = 2`.
  - Historial: `- → Pendiente` (usuario 2, `(HTTP)`) y `Pendiente → Completada` (usuario 2, con `MessageId`).
  - Outbox de Ventas: `venta.registrada` y `venta.completada`, **publicados**.
  - Productos: stock Cuaderno **148** y Calculadora **29**; 2 movimientos `Venta` con usuario 2; outbox `stock.descontado` publicado.
  - Mensajes procesados: uno nuevo en cada servicio.
- Consola de RabbitMQ: las colas en 0 (todo confirmado), gráfico de mensajes con el pico.

**Qué mostrar en la defensa:** el diagrama de `eventos.md` mientras corre; la venta pasando de Pendiente a Completada; el historial con el usuario 2 en los dos pasos (también en el que hizo la saga, sin token); el outbox publicado.

## E2. Stock insuficiente o producto inactivo (rechazo, todo o nada)
*Usa lo mismo que E1.*

La UI no deja pedir más que el stock que muestra (bug corregido en US-156), así que el rechazo se provoca **entre** que se arma la venta y que la procesa Productos:

1. Con **vendedor**: armar una venta con **1 × Cuaderno Espiral** y **1 × Historia Universal**. **No** confirmar todavía.
2. Con **admin**, en otra ventana: Inventario → Productos → **Historia Universal → Desactivar** (o bajar su stock a 0 editándolo).
3. Con **vendedor**: confirmar la venta.

*Alternativa por API:* `POST api/ventas` con `"cantidad": 999` en una línea (la UI no lo permite; el backend sí debe rechazarlo).

**Resultado esperado**
- La UI muestra el **motivo** del rechazo (en español, nombrando el producto) y conserva las líneas.
- Venta **Rechazada** con `MotivoRechazo`; historial `Pendiente → Rechazada`.
- Productos: **ningún** stock cambió, tampoco el del Cuaderno (todo o nada, una transacción de Mongo); outbox `stock.rechazado` con `productosConProblema` y sin movimientos de stock.

Al terminar, reactivar el producto con admin.

## E3. Anulación con restauración del stock
*Usa US-151, 154, 158 y 159, más la venta de E1.*

1. Con **admin**: Ventas registradas → la venta de E1 → **Anular** → motivo «Cliente devolvió la mercadería.» (10 a 250 caracteres) → Confirmar.
2. Con **vendedor**, el botón Anular **no** aparece; por API responde **403**.

**Resultado esperado**
- La fila pasa a **Anulando** y luego a **Anulada** (refresco).
- Historial: `Completada → Anulando` (usuario **1**, con el motivo, `(HTTP)`) y `Anulando → Anulada` (usuario **1**, con `MessageId`). `UsuarioAnulacionId = 1`.
- Productos: stock de vuelta a **150** y **30**; 2 movimientos más, tipo `Anulacion` con usuario 1; outbox `stock.restaurado` publicado.
- Volver a anular la misma venta → **409** «ya fue anulada» (no se anula dos veces).

## E4. Mensaje duplicado (idempotencia)
*Usa lo mismo que E1, más una venta Completada.*

Se simula lo que pasaría si el outbox publicara dos veces el mismo evento: se marca como no publicado y el `PublicadorOutbox` lo vuelve a enviar con el **mismo** `MessageId`.

```powershell
docker exec ventas-db sh -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -I -d LibreriaVentas -Q "UPDATE dbo.Outbox SET FechaPublicacion = NULL WHERE RoutingKey = ''venta.registrada'' AND Contenido LIKE ''%\"ventaId\":<id>,%'';"'
```

**Resultado esperado** (a los 2 a 4 s)
- `estado-saga.ps1`: el `venta.registrada` vuelve a **publicado**.
- Productos: el stock **no** cambia otra vez, **no** hay movimientos nuevos ni un segundo `stock.descontado`, y los mensajes procesados de Productos **no** aumentan.
- Log de Productos: «Mensaje … duplicado: ya se había procesado, se confirma sin repetirlo.»

**Qué mostrar:** que el `MessageId` del evento reenviado es el que ya está en `mensajesProcesados`.

## E5. RabbitMQ caído (Outbox)
*Usa lo mismo que E1.*

1. `docker compose stop rabbitmq`
2. Con **vendedor**, registrar una venta como en E1.
3. La UI responde enseguida (202) y, a los ~20 s, avisa que la venta **quedó pendiente** y que se puede revisar en el listado.
4. `estado-saga.ps1`: venta **Pendiente**; outbox `venta.registrada` **PENDIENTE** con `Intentos` que suben y `UltimoError` «BrokerUnreachableException…». Ventas y Productos siguen respondiendo (`/salud` 200).
5. `docker compose start rabbitmq` y esperar «healthy».

**Resultado esperado:** sin tocar nada, en segundos el evento se publica, Productos descuenta y la venta pasa a **Completada**. En la consola se ve que los consumidores se reconectaron solos.

## E6. Productos caído (el mensaje espera en la cola)
*Usa US-151 y 154, más una venta Completada.*

Registrar una venta necesita a Productos (precios y stock por REST, US-149), así que este escenario se hace con la **anulación**, que solo usa la saga:

1. Detener **solo** el MS Productos (Ctrl+C en su ventana o cerrar su proceso de `run-all`).
2. Con **admin**, anular una venta Completada.
3. Consola de RabbitMQ: `productos.queue` con **Ready = 1** y **0 consumidores**. La venta queda en **Anulando**.
4. Volver a levantar Productos: `dotnet run --project src/Libreria.Servicio.Productos` (con las variables de `run-all`, o reiniciar `run-all`).

**Resultado esperado:** Productos se conecta, consume el mensaje, restaura el stock y la venta pasa a **Anulada**. No se perdió nada: el mensaje era persistente y la confirmación es manual.

## E7. Doble clic en «Guardar» (idempotencia del POST)
*Usa US-149, 156 y 157.*

1. Con **vendedor**: armar una venta y hacer **doble clic** rápido en Confirmar.
2. *Alternativa por API:* enviar dos veces `POST api/ventas` con el **mismo** `solicitudId`.

**Resultado esperado:** una **sola** venta: los dos POST devuelven el mismo `id`, hay un solo `venta.registrada` en el outbox y el stock se descuenta una vez. En la BD, `UQ_Venta_SolicitudId` lo garantiza.

## E8 (opcional). Mensaje inválido a `saga.dlq`
*Usa US-154 (que `productos.queue` tenga el binding de `venta.registrada`).*

En la consola de RabbitMQ: Exchanges → `saga.exchange` → **Publish message** con routing key `venta.registrada` y payload `hola`.

**Resultado esperado:** Productos lo registra como inválido y lo descarta a **`saga.dlq`** (Ready = 1), sin caerse ni reintentar. Sirve para explicar que el mensaje viene de afuera y se trata como dato. Para vaciar: Queues → `saga.dlq` → Purge.

---

## Qué consultar a mano (además del script)

```powershell
# Ventas: todas las ventas con su estado y bitácora
docker exec ventas-db sh -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -d LibreriaVentas -W -Q "SET NOCOUNT ON; SELECT VentaId, Estado, Total, UsuarioCreacionId, UsuarioAnulacionId FROM dbo.Venta ORDER BY VentaId;"'

# Productos: stock actual
docker exec productos-db mongosh --quiet libreria_productos --eval 'db.productos.find({}, {nombre: 1, stock: 1, estado: 1}).forEach(p => print(p._id + " | " + p.nombre + " | " + p.stock))'

# Colas
docker exec rabbitmq rabbitmqctl -q list_queues name messages_ready messages_unacknowledged consumers
```

## Registro de ejecuciones (el planning pide dos antes de la defensa)

| # | Fecha | Quiénes | E1 | E2 | E3 | E4 | E5 | E6 | E7 | E8 | Observaciones |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | 07/12 | Edson (con Claude Code, por la API del gateway con tokens de `libreria-pruebas`) | ✓ | ✓ | ✓ | ✓ | ✓ (tras corregir la reconexión) | ✓ | ✓ | ✓ | Desde cero (`down -v`). E5 falló la primera vez: con un evento pendiente en el outbox, `ConexionRabbitMq.Obtener()` descartaba la conexión que se estaba recuperando y `ventas.queue` quedaba con 0 consumidores; corregido en Ventas y Productos y repetido en verde (la venta se completó ~12 s después de levantar RabbitMQ). E7 con dos POST **simultáneos**: una sola venta. Reportes 1, 2 y 3 generados con estos datos (el 3 daba 500: corregido). Falta el recorrido por la UI (US-169). |
| 2 | | | | | | | | | | | |

Cada falla es una tarjeta para el dueño de la historia (US-169).
