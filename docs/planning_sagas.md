# Planning — Sprint final: Microservicios + Sagas (Ventas, Reportes, RabbitMQ)

*Arquitectura de Software · 1.ª Instancia (Microservicios + Sagas) · Defensa: martes 08/12/2026 · Historias US-141 a US-176 · **Versión 3 (01/12, noche)***

| Equipo único (ya no hay subgrupos) |
|---|
| Edson · Cesar · Josue · Gabriel · Mauricio · Mateo |

Hoy es martes 01/12: quedan **6 días de trabajo** (miércoles 2 a lunes 7) y el **congelamiento es el lunes 7**. El orden de defensa se sortea y el equipo que no esté listo pierde **30 %**: todo debe estar ensayado el lunes.

> **Cambios de la versión 3 (diagnóstico de Claude Code sobre el código real, aprobado por Edson):**
> 1. **Ubicación de los documentos:** este planning pasa a `docs/planning_sagas.md` (versionado). Las reglas para los agentes de todos están en `docs/CONTEXTO_AGENTES_SPRINT_FINAL.md` (versionado); `CLAUDE.md` sigue siendo local (está en `.gitignore`) y dice lo mismo. El material del docente está en `docs/entrega_final/` (minúsculas, no se versiona) y **no incluye el ejemplo `SagasMicroServicios`**: solo la teoría `ARQSW T2-8.pdf` y un demo CRUD. Si alguien tiene el zip del ejemplo de sagas, que lo pase.
> 2. **Bitácora confirmada:** columnas `int` con el Id del usuario en el MS Usuarios en los 6 MS, **más** el historial de la saga: `HistorialEstadoVenta` (Ventas) y `movimientosStock` (Productos), ambos con `UsuarioId` (sección 0 y 3.4).
> 3. **Rama de conservación de Ventas:** `origin/respaldo/ventas-entrega-final` (commit `d6df640`). Es un ancestro de `develop`: no se mergea, se copia lo útil. Reportes base: tag `v3-sba` (commit `e36a561`).
> 4. **US-142 más liviana:** Edson crea **esqueletos nuevos** de Ventas y Reportes; el código viejo lo traen sus dueños (Cesar en US-148, Mauricio en US-161, Gabriel en US-156, Mateo en US-158), así `develop` no recibe `PublicId` ni `StockFacade`.
> 5. **Front común** (`UrlProtector`, `ConfirmModalModel`, `ClaimsKeycloak`, `AuditoriaService`, validación de sesión): dueño **Edson** (US-142 y US-172), para que los dueños de cada MS no choquen.
> 6. **Nueva US-176:** el Front de Productos sin `PublicId` pasa a **Gabriel**; Josue se queda con el backend y la BD de Productos (US-175 era el triple que las demás).
> 7. **Ids semilla fijos publicados ya** (sección 3.7) para trabajar *contract-first* desde el miércoles.
> 8. **Trim (US-167) repartido por dueño**, en el dominio, con `\s+` (también tabuladores y NBSP). Hallazgo: `CargoContacto` (Proveedores) no reducía espacios internos; Productos tampoco en ningún campo. Sin script de limpieza (la semilla se recrea).
> 9. **Comprobante y seguimiento por el Front:** el navegador no tiene el *bearer*; el PDF y el estado se piden a páginas o *handlers* del Front, que llaman al gateway (sección 3.5).
> 10. **Keycloak `usuario_id`:** se declara en el *user profile* desde `keycloak/configurar.sh` (idempotente); el alta de usuario conserva su orden (Keycloak → SQL) y fija el atributo dentro de la transacción.
> 11. **Ventas:** se quitan `StockFacade`, `HistoricoMovimientoStock` y `PUT api/ventas/{id}` (corrección); `SolicitudId` pasa a columna propia; puerto 5105.
> 12. Documentos históricos del entregable anterior **excluidos** del `git grep -i publicid` (no se reescriben). Nombres antes *(propuesto)* quedan confirmados.

---

## 0. Decisiones (leer primero)

| Tema | Decisión |
|---|---|
| Tipo de saga | **Coreografiada**: sin orquestador; los servicios reaccionan a eventos. **Confirmado con el docente.** En la defensa: dos participantes, flujo corto, sin punto único de falla. |
| Identificadores | **Sin `PublicId`** (bug del docente). Cada MS expone, referencia y audita con su **Id puro**: `int` en Clientes, Proveedores, Usuarios y Ventas; `_id` de Mongo como `string` de 24 hexadecimales en Productos. Referencias entre MS sin FK. Solo son GUID `MessageId` y `SolicitudId`. En Usuarios se conserva `KeycloakId` (vínculo con Keycloak, nunca se expone como Id de la entidad). |
| Bitácora | `UsuarioCreacionId`, `UsuarioModificacionId` y `UsuarioAnulacionId` (`int`) guardan el **Id del usuario en el MS Usuarios** en **todos** los MS, incluido Usuarios (quién creó o modificó a otro usuario). Viene del claim `usuario_id` del JWT y, en la saga, del `UsuarioId` del evento. Ya no se guarda el `sub` de Keycloak. Si falta el usuario, la operación se rechaza con `Result` (hoy algunos MS aceptan `null`). **Además**, historial de la saga: `HistorialEstadoVenta` (Ventas) y `movimientosStock` (Productos). Base: las dos rúbricas piden los «atributos de auditoría» de las tablas. |
| Textos | Todo campo de texto se normaliza **en el dominio** (`Texto.Normalizar`: `Trim` y cualquier secuencia de espacios en blanco reducida a un espacio), al crear y al editar, **antes** de validar, en todos los MS. |
| Broker | **RabbitMQ** (*broker*, no orquestador). Exchange *topic* durable `saga.exchange`, una cola por servicio participante. |
| Participantes | **Ventas** (inicia y cierra) y **Productos** (descuenta y restaura). **Reportes** escucha `venta.completada` *(opcional)*. Clientes, Proveedores y Usuarios no participan. |
| Microservicios | 6: Clientes, Proveedores, Productos, Usuarios + **Ventas** (esqueleto nuevo; el código útil se copia de `origin/respaldo/ventas-entrega-final`) + **Reportes** (esqueleto nuevo; PDF y gráficos se copian de `v3-sba`). |
| Patrón nuevo obligatorio | **Strategy en el manejo de eventos**: un `IManejadorEvento` por *routing key* y `DespachadorEventos`. |
| Plus | **Idempotencia + Outbox** en las sagas y **Circuit Breaker + Timeout + Retry** en HTTP. **gRPC queda fuera.** |
| Patrones del proyecto | Adapter, Result, Factory Method, Facade, Singleton (ya existen) + **Strategy** (nuevo). |
| Estilos | Microservicios + **Event-Driven Architecture** + Hexagonal (Clientes, Proveedores, Usuarios, **Ventas**) + Clean (Productos, **Reportes**). |
| UI asíncrona | Registrar una venta responde **202** con la venta «Pendiente»; el Front consulta el estado hasta «Completada» (abre el comprobante) o «Rechazada» (muestra el motivo). |
| Permisos | Los aplica **cada MS** (el gateway solo valida el JWT). |
| Independencia | **Un dueño por pieza.** Edson hace la base, el Front común, la mensajería y los plus de sagas. |

### Lo que se toma del docente (para que lo reconozca)

De la teoría (`ARQSW T2-8.pdf`, saga coreografiada con RabbitMQ):
- Exchange `saga.exchange` (*topic*, durable); colas `<servicio>.queue`; *routing keys* `entidad.accion` en minúsculas.
- Paquete `RabbitMQ.Client` (usamos la **6.x**, API `IModel`); configuración `RabbitMQ:Host`, `RabbitMQ:User`, `RabbitMQ:Password`, `RabbitMQ:Exchange`.
- Registro con estado «Pendiente», publicación del evento y cambio de estado (o compensación) al recibir la respuesta.
- «Lo que nos falta: Outbox + Idempotencia» → es exactamente nuestro plus.

### Lo que mejoramos respecto de un ejemplo básico (insumo para la defensa)

| Básico | En nuestro proyecto | Por qué |
|---|---|---|
| `autoAck: true` | Confirmación manual (`BasicAck`) **después** del commit | Si el servicio cae a mitad, el mensaje no se pierde. |
| Se guarda y luego se publica | **Outbox** en la misma transacción + `PublicadorOutbox` | Nunca queda una venta sin su evento ni un evento sin su venta. |
| Idempotencia en pasos separados | `MensajesProcesados` con clave única **en la misma transacción** | Un duplicado no descuenta stock dos veces. |
| `if (routingKey == …) else if …` | **Strategy**: `IManejadorEvento` + `DespachadorEventos` | Agregar un evento es agregar una clase (abierto/cerrado). |
| Excepciones para el flujo | `Result` del dominio | Coherente con el resto del proyecto. |

---

## 1. Arquitectura objetivo

```
Front (Razor Pages) ─► API Gateway (YARP) ─┬─► Clientes    (Hexagonal) ─► MySQL
  6 adaptadores           valida el JWT    ├─► Proveedores (Hexagonal) ─► SQL Server
  (uno por API)                            ├─► Productos   (Clean)     ─► MongoDB (replica set rs0)
                                           ├─► Usuarios    (Hexagonal) ─► SQL Server + Keycloak
                                           ├─► Ventas      (Hexagonal) ─► SQL Server (LibreriaVentas)
                                           └─► Reportes    (Clean)     ─► sin BD propia (consulta a otros MS)

             Ventas ──REST (con Circuit Breaker/Timeout/Retry)──► Clientes, Productos
             Reportes ─REST (con Circuit Breaker/Timeout/Retry)─► Ventas, Clientes, Productos

             Ventas ◄──────── RabbitMQ · saga.exchange (topic) ────────► Productos
               │ outbox + idempotencia                outbox + idempotencia │
               └──────────────► venta.completada ──► Reportes (opcional)
```

**Puertos y contenedores** (confirmados libres el 01/12):

| Proyecto o contenedor | Puerto |
|---|---|
| Front · Gateway | 5000 · 5080 |
| Proveedores · Usuarios · Clientes · Productos | 5101 · 5102 · 5103 · 5104 |
| `Libreria.Servicio.Ventas` | **5105** (la rama de conservación usaba 5101: se cambia) |
| `Libreria.Servicio.Reportes` | **5106** (`v3-sba` usaba 5103: se cambia) |
| `rabbitmq` (`rabbitmq:3-management`, versión fija) | 5672 (AMQP) · 15672 (consola web) |
| `ventas-db` (SQL Server 2022, BD `LibreriaVentas`) | 1435 |
| `proveedores-db` · `usuarios-db` · `clientes-db` | 1433 · 1434 · 3308 |
| `productos-db` (MongoDB 8.0 con `--replSet rs0`) | 27017 |
| Keycloak | 8080 |

---

## 2. Rúbrica → historias

| Ítem | Pts | Historias | Dueño |
|---|---|---|---|
| UI del proceso principal: 2 buscadores (4), llamar a otra UI si falta un registro (3), agregar/modificar/eliminar temporales (5), sumariado (1), confirmación (1) | 14 | US-156, US-157 | Gabriel |
| Transacción con sagas del proceso principal | 10 | US-144 a US-147, US-149, US-150, US-153, US-154 | Edson, Cesar, Josue |
| Select con refresco (2) + detalle en modal (5) | 7 | US-152, US-158 | Cesar, Mateo |
| Anulación con sagas, restaurando lo consumido | 7 | US-151, US-154, US-159 | Cesar, Josue, Mateo |
| Reportes: comprobante (7), lista ordenada de 2 MS (5), sumariado con gráfico de 2 MS (5) | 17 | US-161 a US-165 | Mauricio |
| Bitácora de las sagas y operaciones (con Ids puros) | 10 | US-172 (claim `usuario_id`), US-173 a US-175 (columnas `int`), US-144 (`UsuarioActualDesdeMensaje`), US-148 (`HistorialEstadoVenta`), US-153 (`movimientosStock`), US-166 (verificación) | Edson, Mateo, Josue, Cesar |
| Patrón Strategy | 5 | US-144 | Edson |
| Clean Code y SOLID (enlace al repositorio en el documento) | 10 | Transversal + US-170 | Todos |
| Defensa | 10 | US-171 | Todos |
| Documento (Anexo 3) | 10 | US-170 | Todos (Edson: sección 3) |
| **PLUS:** Idempotencia + Outbox | +10 | US-145, US-146 | Edson |
| **PLUS:** Circuit Breaker + Timeout + Retry | (misma bolsa) | US-160 | Mateo |
| Ortografía (−1 por error) | — | US-168 | Todos (coordina Josue) |
| Bugs del docente (PublicId, Trim, dígito del stock, iniciales del vendedor) | — | US-167, US-172 a US-176, US-156, US-162 | Ver sección 11 |

---

## 3. Contratos de la saga

Edson los publica el **miércoles 2** en `docs/contratos/eventos.md` (US-143). Cambiar un contrato se avisa al equipo antes del PR.

### 3.1 Estados de la venta

```
Pendiente ──stock.descontado──► Completada ──(anular)──► Anulando ──stock.restaurado──► Anulada
    │                                                        │
    └──stock.rechazado──► Rechazada                          └──stock.restauracion_fallida──► Completada (con motivo)
```

Cada transición se registra en `HistorialEstadoVenta` (sección 3.4).

### 3.2 Exchange, colas y routing keys

| Routing key | Publica | Escucha (cola) | Para qué |
|---|---|---|---|
| `venta.registrada` | Ventas | `productos.queue` | Descontar el stock de todas las líneas (todo o nada). |
| `stock.descontado` | Productos | `ventas.queue` | Ventas pasa a **Completada**. |
| `stock.rechazado` | Productos | `ventas.queue` | Ventas pasa a **Rechazada** con el motivo. |
| `venta.anulacion_solicitada` | Ventas | `productos.queue` | Restaurar el stock de todas las líneas. |
| `stock.restaurado` | Productos | `ventas.queue` | Ventas pasa a **Anulada**. |
| `stock.restauracion_fallida` | Productos | `ventas.queue` | Ventas vuelve a **Completada** y registra el motivo. |
| `venta.completada` | Ventas | `reportes.queue` *(opcional)* | Reportes puede preparar el comprobante. |

Colas durables; mensajes persistentes; confirmación manual; *prefetch* 10; tras 3 fallos el mensaje va a `saga.dlq`.

### 3.3 Forma de los mensajes (JSON)

Contrato completo, con ejemplos JSON (nombres en **camelCase**, como el REST) y diagramas: `docs/contratos/eventos.md`. Campos comunes en **todos** los eventos:

| Campo | Tipo | Para qué |
|---|---|---|
| `MessageId` | GUID | Idempotencia. |
| `VentaId` | int | **Id puro** de la venta (correlación de la saga). |
| `UsuarioId` | int | **Id puro** del usuario en el MS Usuarios (claim `usuario_id`) que inició la operación → bitácora en el consumidor. |
| `NombreUsuario` | string | Logs y auditoría legible. |
| `FechaUtc` | ISO 8601 | Cuándo ocurrió. |

Campos propios: `venta.registrada` y `venta.anulacion_solicitada` llevan `Lineas: [{ ProductoId, Cantidad }]` (`ProductoId` = `string` de 24 hexadecimales); `stock.rechazado` y `stock.restauracion_fallida` llevan `Motivo` y `ProductosConProblema` (lista de `ProductoId`).

**Ids puros por microservicio** (confirmados en el código el 01/12):

| MS | Id | Tipo real |
|---|---|---|
| Clientes (MySQL) | `Id` de `Cliente` | `INT AUTO_INCREMENT` |
| Proveedores (SQL Server) | `Id` de `Proveedor` y de `ContactoProveedor` | `INT IDENTITY` (el contacto ya no tenía `PublicId`) |
| Productos (MongoDB) | `_id` de productos, categorías y marcas | `ObjectId`; **hoy las entidades no lo mapean** (usan `publicId`): US-175 agrega `Id` como `string` y cambia las referencias embebidas `categoria.publicId`/`marca.publicId` por `categoria.id`/`marca.id` |
| Usuarios (SQL Server) | `Id` de `Usuario` | `INT IDENTITY` (`KeycloakId` se conserva como vínculo interno) |
| Ventas (SQL Server) | `Id` de `Venta` y de `DetalleVenta` | `INT IDENTITY` |

Un Id con formato inválido devuelve un error de `Result` (400), nunca una excepción.

### 3.4 Outbox, idempotencia y bitácora (reglas)

- **Outbox:** quien cambia su estado y debe avisar guarda el evento en `Outbox` **en la misma transacción**. `PublicadorOutbox` (`BackgroundService`) publica los pendientes cada 2 s con *publisher confirms* y los marca como publicados.
- **Idempotencia:** el consumidor inserta el `MessageId` en `MensajesProcesados` (clave única) **en la misma transacción** que su cambio. Si ya existía, no hace nada y confirma. El `POST api/ventas` es idempotente por `SolicitudId` (columna propia con índice único).
- **Bitácora de operaciones:** columnas `int` de auditoría (sección 0). En HTTP el Id sale del claim `usuario_id` (adaptador de usuario actual en `Infrastructure/Seguridad/`); en la saga, de `UsuarioActualDesdeMensaje`, que arma el usuario actual del *scope* con `UsuarioId` y `NombreUsuario` del evento.
- **Bitácora de la saga:**
  - Ventas, tabla `HistorialEstadoVenta`: `Id`, `VentaId`, `EstadoAnterior`, `EstadoNuevo`, `Motivo`, `UsuarioId`, `Fecha`, `MessageId` (nulo si la transición viene de HTTP). Se escribe en la misma transacción que el cambio de estado.
  - Productos, colección `movimientosStock`: `VentaId`, `ProductoId`, `Cantidad`, `Tipo` (`Venta`/`Anulacion`), `UsuarioId`, `Fecha`, `MessageId`. Se escribe en la misma transacción de Mongo que el descuento o la restauración.
- **MongoDB** corre como *replica set* de un nodo (`rs0`, miembro `localhost:27017`) para tener transacciones de varios documentos.

### 3.5 REST nuevo

| MS / pieza | Endpoint | Historia |
|---|---|---|
| Ventas | `POST api/ventas` (con `SolicitudId`) → **202** + `Id` · `GET api/ventas/{id:int}/estado` · `GET api/ventas` (filtros, orden) · `GET api/ventas/{id:int}` (detalle) · `POST api/ventas/{id:int}/anular` → 202 · `GET api/ventas/{id:int}/comprobante-datos` | US-149 a US-152 |
| Productos | `GET api/productos/buscar?termino=` (activos, con stock) · `GET api/productos/para-venta?ids=` (nombre, precio, costo, stock) — **abiertos al rol Vendedor** endpoint por endpoint | US-155 |
| Clientes | Buscador de la venta: `GET api/clientes?busqueda=` (**ya existe** y está abierto al Vendedor); alta rápida: `POST api/clientes` (ya abierto al Vendedor) | — |
| Reportes | `GET api/reportes/comprobante/{ventaId:int}` (PDF) · `GET api/reportes/ventas-por-cliente` · `GET api/reportes/ventas-por-categoria` | US-161 a US-164 |
| Front | `GET /Ventas/Comprobante/{id}`: pide el PDF a `IReportesApi` y lo devuelve (la pestaña nueva del navegador tiene cookie, no *bearer*) · *handler* `Registrar?handler=Estado&id=` para el seguimiento | US-157, US-162 |

Rutas nuevas en el gateway: `/api/ventas/{**resto}` y `/api/reportes/{**resto}`.

### 3.6 Permisos (los aplica cada MS)

| Acción | Administrador | Vendedor |
|---|---|---|
| Registrar venta, listar ventas, ver detalle, comprobante | ✓ | ✓ |
| Ver ganancia en el detalle | ✓ | — |
| Anular venta | ✓ | — |
| Buscar productos para vender | ✓ | ✓ (solo lectura) |
| Buscar y dar de alta clientes | ✓ | ✓ (ya existe) |
| Reportes 2 y 3 | ✓ | — |

### 3.7 Ids fijos de la semilla (contract-first)

US-143 los formaliza en `docs/contratos/datos-semilla.md`; cada dueño los usa en su script de `db/`.

| MS | Entidad | Ids |
|---|---|---|
| Usuarios | `admin` · `vendedor` | `1` · `2` (también el atributo `usuario_id` en Keycloak) |
| Clientes | Clientes | `1`, `2`, `3` (el `3` inactivo, como hoy) |
| Proveedores | Proveedores · Contactos | `1`–`3` · `1`–`3` |
| Productos | Categorías | `6750ca00000000000000000N` (`N` = 1, 2, …) |
| Productos | Marcas | `6750b000000000000000000N` |
| Productos | Productos | `6750d000000000000000000N` (`N` = 1…5, mismo orden que la semilla actual; 3 categorías y 3 marcas) |
| Ventas | Ventas de ejemplo | `1`…`n` (US-142 / US-148), apuntando a los clientes y productos de arriba |

---

## 4. Dueños de carpeta y forma de trabajo

- Todo se integra en **`develop`** por PR, revisado por alguien distinto al autor. `main` solo el **lunes 7** (US-171).
- Ramas `feature/US-xxx-nombre` desde `develop`; `git pull --rebase origin develop` cada mañana.
- **Contract-first:** desde el miércoles 2, cada uno trabaja contra la sección 3 y los Ids de 3.7; nadie espera a nadie para avanzar su lógica.

| Carpeta | Dueño |
|---|---|
| `docker-compose.yml`, `db/ventas/` (esquema base y semilla), `.env.example`, `run-all.ps1`, `README`, gateway (`yarp.*.json` y sus pruebas), `LibreriaSystem.slnx`, `keycloak/`, `docs/contratos/` | Edson |
| `Infrastructure/Mensajeria/` de Ventas y Productos (publicador, consumidor, despachador Strategy, outbox, idempotencia) | Edson |
| **Front común:** `Adapters/` de Ventas y Reportes (`IVentasApi`, `IReportesApi`), `Adapters/DependencyInjection/`, `Seguridad/`, `Services/Auditoria/`, `Pages/Shared/` (layout, menú, modal, `_AuditoriaInfo`) | Edson |
| `Libreria.Servicio.Ventas/` (todo salvo `Infrastructure/Mensajeria/`), ajustes de columnas en `db/ventas/`, manejadores de eventos de Ventas | Cesar |
| `Libreria.Servicio.Productos/` y `db/productos/` (Id puro, casos de uso de stock, manejadores, endpoints para la venta) | Josue |
| Front: `Pages/Ventas/Registrar*`, `wwwroot/js/venta-registrar.js`, alta rápida de cliente, `Pages/Ventas/Comprobante` | Gabriel |
| Front de Productos: `Adapters/Productos/`, `DTOs/Productos/`, `Pages/Productos`, `Pages/Categorias`, `Pages/Marcas`, `Pages/Historico` (US-176) | Gabriel |
| Front: `Pages/Ventas/Index`, modal de detalle y de anulación | Mateo |
| Clientes y Proveedores completos (MS, `db/`, adaptador y páginas del Front) | Mateo |
| Método de extensión de resiliencia en cada proyecto que use `HttpClient` | Mateo (PR revisado por el dueño del proyecto) |
| `Libreria.Servicio.Reportes/`, Front: `Pages/Reportes` | Mauricio |
| Usuarios completo (MS, `db/usuarios/`, `IUsuariosApi`, `Pages/Usuarios`, `Pages/Cuenta`) | Edson |

**Definition of Done (cada tarjeta):** funciona de punta a punta por el gateway con un usuario real de Keycloak · validaciones con `Result` · pruebas xUnit de las reglas nuevas en verde · auditoría llena con el **Id puro** del usuario (sesión o evento) · **sin `PublicId`** · textos normalizados en el dominio · sin errores ortográficos · el autor puede explicar su parte en 3 minutos (patrón, estilo, saga).

**Comprobación de `PublicId`** (los documentos del entregable anterior son evidencia y no se reescriben):

```
git grep -i publicid -- ':!docs/entrega_final' ':!docs/auditoria' ':!docs/pruebas/informe_pruebas_2026-11-22.md' ':!docs/pruebas/reprueba_2026-11-23.md' ':!docs/evidencias' ':!docs/Planning_Sprint_Microservicios.md' ':!docs/planning_sagas.md' ':!docs/CONTEXTO_AGENTES_SPRINT_FINAL.md'
```

---

## 5. Edson — base, Front común, mensajería y plus de sagas 🔴

> Orden: US-141 → US-142 → US-143 → US-172 (todas en `develop` el miércoles 2) → US-144 → US-145 → US-146.

### US-141 – Infraestructura: RabbitMQ, Mongo replica set y BD de Ventas 🔴 · miércoles 2 (mañana)
- [x] `docker-compose.yml`: `rabbitmq` (`rabbitmq:3-management` con versión fija, usuario y contraseña por `.env`, volumen, *healthcheck*) y `ventas-db` (SQL Server 2022, puerto 1435, tarea `ventas-db-init` como las otras BD SQL Server).
- [x] `productos-db` con `--replSet rs0` y una tarea idempotente que ejecute `rs.initiate()` con el miembro `localhost:27017` (para que los MS del host lo resuelvan). Verificar que la siembra por `docker-entrypoint-initdb.d` siga funcionando; si no, la siembra pasa a esa tarea. Cadena con `replicaSet=rs0` (o `directConnection=true`). Productos sigue funcionando igual.
- [x] `.env.example` con las variables nuevas (sin valores); `README`: levantar todo desde cero y abrir la consola de RabbitMQ.
- [x] `run-all.ps1` preparado para 8 procesos (Ventas y Reportes se suman cuando existan sus proyectos, en US-142).

### US-142 – Esqueletos de Ventas y Reportes, gateway y Front común 🔴 · miércoles 2
- [x] `Libreria.Servicio.Ventas` (5105) **nuevo**, Hexagonal y compilando: `Domain/Result.cs` (copia del de `develop` + `TipoError.NoDisponible` → 503), `Infrastructure/Seguridad/` (JWT de Keycloak, usuario actual desde `usuario_id`), `ConnectionStringSingleton`, `ManejadorExcepciones`, `GET /salud`, proyecto de pruebas. **Sin código de la rama de conservación** (lo trae Cesar en US-148).
- [x] `Libreria.Servicio.Reportes` (5106) **nuevo**, Clean: `Domain/Result.cs`, JWT, `ManejadorExcepciones`, `GET /salud`, proyecto de pruebas. **Sin código de `v3-sba`** (lo trae Mauricio en US-161).
- [x] `db/ventas/`: esquema base según la sección 3 (`Venta` con `SolicitudId` único y estados de 3.1, `DetalleVenta` como tabla muchos a muchos Venta–Producto, `HistorialEstadoVenta`, `Outbox`, `MensajesProcesados`), sin `PublicId`, auditoría `int`, y semilla con Ids fijos (3.7). Cesar ajusta columnas en US-148.
- [x] Gateway: rutas `/api/ventas` y `/api/reportes`; actualizar las pruebas que hoy fijan 7 rutas y 4 clusters y esperan 404 en `/api/reportes`.
- [x] Front común: `IVentasApi` e `IReportesApi` con sus adaptadores (estilo de los 4 existentes, contra los contratos de 3.5), menú de Ventas y Reportes; `ConfirmModalModel` con `CampoIdentificador = "id"` por defecto (Clientes y Proveedores declaran `"publicId"` hasta US-173 y US-174); `ClaimsKeycloak.ObtenerUsuarioId()` (claim `usuario_id`); `ApiClientBase` con POST que devuelve el cuerpo (202) y GET de archivos (PDF). `UrlProtector` pasa a US-172: hoy solo lo usa `Pages/Usuarios`.
- [x] `LibreriaSystem.slnx` y `run-all.ps1` con los 2 proyectos nuevos y sus pruebas. Todo compila y arranca; PR a `develop` el miércoles 2. **Desbloquea a todos.**

### US-143 – Contratos y documentación del sprint 🔴 · miércoles 2
- [x] `docs/contratos/eventos.md` (sección 3 completa, con diagramas de secuencia del flujo feliz, del rechazo y de la anulación).
- [x] Contratos REST de Ventas, Productos (nuevos endpoints) y Reportes con ejemplos JSON; endpoints del Front para comprobante y estado (3.5).
- [x] `docs/contratos/datos-semilla.md` con la tabla de Ids fijos (3.7), sin GUID, incluyendo el `usuario_id` de `admin` y `vendedor`; actualizar `keycloak.md`, `usuario-actual.md`, `urls-y-rutas.md`, `front.md` (nombres reales `I*Api`), `rest-por-servicio.md` y `README` (sin `PublicId`).
- [x] Versionar `docs/planning_sagas.md` y `docs/CONTEXTO_AGENTES_SPRINT_FINAL.md` (si no se versionaron antes en un PR de documentación).

### US-144 – Mensajería con RabbitMQ y patrón Strategy · jueves 3 (mañana) · Strategy 5 pts
- [x] Puerto `IEventPublisher` en `Application` y adaptador `RabbitMqEventPublisher` en `Infrastructure/Mensajeria` (exchange `saga.exchange`, mensajes persistentes, *publisher confirms*).
- [x] `ConsumidorRabbitMq` (`BackgroundService`): declara su cola, *bindings* y `saga.dlq`; confirmación **manual** tras el commit; *prefetch* 10; reintento limitado (3) y envío a `saga.dlq`; un *scope* por mensaje; reconexión si RabbitMQ no está al arrancar.
- [x] **Strategy:** `IManejadorEvento` con `RoutingKey` y `ManejarAsync(...) → Task<Result>`; `DespachadorEventos` recibe todas las estrategias por DI y elige por *routing key*. Sin `switch` ni `if/else` por tipo de evento.
- [x] `UsuarioActualDesdeMensaje`: el usuario actual de cada *scope* sale de `UsuarioId`/`NombreUsuario` del evento.
- [x] Copiado en Ventas y Productos (sin biblioteca compartida). Cesar y Josue solo escriben **sus manejadores**.
- [x] Pruebas: el despachador elige la estrategia correcta; *routing key* desconocida → se registra y se descarta sin romper el consumidor.

### US-145 – PLUS: patrón Outbox · jueves 3
- [x] Ventas (SQL Server): `IOutbox` guarda el evento con la misma conexión y transacción del cambio de la venta.
- [x] Productos (MongoDB): colección `outbox` dentro de la misma sesión y transacción.
- [x] `PublicadorOutbox` (`BackgroundService`): publica en orden, marca `FechaPublicacion`, cuenta intentos, sobrevive a RabbitMQ caído.
- [x] Prueba: con RabbitMQ detenido, registrar una venta → queda «Pendiente» con su evento en el outbox; al levantar RabbitMQ, la saga termina sola.

### US-146 – PLUS: idempotencia · jueves 3 (puede pasar al viernes 4 por la mañana)
- [x] `MensajesProcesados` en Ventas (tabla) y Productos (colección con índice único), en la misma transacción que el cambio.
- [x] Prueba: publicar dos veces el mismo `venta.registrada` → el stock se descuenta una vez y sale un solo `stock.descontado`.
- [x] Verificar el `SolicitudId` del `POST api/ventas`: la BD lo garantiza (`UQ_Venta_SolicitudId`, probado); el caso de uso lo implementa Cesar en US-149 (ver `docs/avisos/US-146.md`) y el doble clic de punta a punta se prueba en US-147.

### US-147 – Saga de punta a punta y guion de demostración · viernes 4 (con Cesar y Josue)
- [x] Escenarios: venta correcta · stock insuficiente (rechazo) · anulación con restauración · mensaje duplicado · RabbitMQ caído (outbox) · Productos caído (el mensaje espera en la cola) · doble clic en «Guardar» (mismo `SolicitudId` → una sola venta).
- [x] `docs/pruebas/saga_escenarios.md`: pasos, resultado esperado y qué mostrar en la consola de RabbitMQ, en cada BD, en `HistorialEstadoVenta` y en `movimientosStock` (8 escenarios, con la historia que habilita cada uno y un registro de ejecuciones).
- [x] `scripts/saga/estado-saga.ps1 -VentaId <id>`: venta, historial, outbox, mensajes procesados, stock, movimientos y colas en una pantalla (sin leer `.env`).
- [ ] **Ejecutar el guion dos veces** con Cesar y Josue cuando US-148 a US-155 y US-175 estén en `develop`, y anotar el resultado en su tabla.

### US-166 – Bitácora de sagas y operaciones (verificación transversal) · sábado 5 · 10 pts
- [x] Recorrer con `admin` y `vendedor`: venta, rechazo, anulación y los CRUD existentes; consultar cada BD y comprobar que `UsuarioCreacionId`, `UsuarioModificacionId` y `UsuarioAnulacionId` tienen el **Id puro del usuario en el MS Usuarios** (no el `sub` ni un GUID), también en lo que hace la saga; `HistorialEstadoVenta` y `movimientosStock` completos.
- [x] Comprobación de `PublicId` de la sección 4 sin resultados en el código (07/12: solo quedan pruebas que verifican su **ausencia** y un aviso al equipo).
- [x] Cuando US-173, US-174 y US-175 estén en `develop`, **quitar lo transitorio de US-172**: la rama GUID de `GET api/usuarios/nombres` (y `GetFullNamesByKeycloakIdsAsync`), `IUsuariosApi.ObtenerNombresPorSubAsync`, la sobrecarga `Guid?` de `IAuditoriaService.ObtenerAsync` y la lectura GUID de `ResolverUsuariosHistoricoAsync`.
- [ ] Corregir o abrir tarjeta al dueño de lo que falte.

---

## 6. Cesar — MS Ventas (Hexagonal, SQL Server): inicia y cierra la saga

> Base del código viejo: `origin/respaldo/ventas-entrega-final` (`d6df640`). Copiar con `git show d6df640:<ruta>` o `git checkout d6df640 -- <ruta>` sobre el esqueleto de US-142, adaptando; no mergear la rama.

### US-148 – Dominio y persistencia de la venta · miércoles 2 y jueves 3
- [ ] Entidades `Venta` y `DetalleVenta` (desde `d6df640`) con los estados de 3.1 (antes eran `Activa`/`Anulada`) y reglas en el dominio; validaciones con `Result` (venta sin líneas, cantidades, motivo de anulación 10–250, transiciones válidas); textos con `Texto.Normalizar`.
- [ ] Copia del cliente (`ClienteId int`, CI/NIT, razón social) y de cada producto (`ProductoId` `string` de 24, nombre, precio, costo) al registrar; **sin `PublicId`** (antes `ClientePublicId`/`ProductoPublicId` GUID); `SolicitudId` como columna propia (antes se usaba como `PublicId`); total calculado en el backend; `VendedorIniciales`; auditoría `int`.
- [ ] `HistorialEstadoVenta`: cada cambio de estado se registra en la misma transacción.
- [ ] Repositorio ADO.NET con transacción (venta + detalle + historial + outbox); **Factory Method** para el repositorio.
- [ ] **Se descartan** de la rama: `StockFacade` (lo reemplaza la saga), `HistoricoMovimientoStock` (es de Productos), `PUT api/ventas/{id}` (corrección), los headers `X-Usuario-*` y `Application/Comun/Result` (se usa `Domain/Result`).
- [ ] Portar y adaptar las 44 pruebas de la rama; pruebas de las transiciones.

### US-149 – Registrar venta: inicio de la saga · jueves 3
- [ ] `POST api/ventas`: valida, consulta el cliente a Clientes y precios/stock a Productos (`para-venta`, adaptadores HTTP con la resiliencia de US-160, reenviando el `Authorization`), guarda la venta «Pendiente» y `venta.registrada` en el outbox en **una transacción**; idempotente por `SolicitudId`; responde 202.
- [ ] `GET api/ventas/{id:int}/estado`.

### US-150 – Manejadores de respuesta de la saga (Strategy) · viernes 4
- [ ] Un `IManejadorEvento` por *routing key*: `stock.descontado` → Completada (+ `venta.completada` al outbox) · `stock.rechazado` → Rechazada con motivo · `stock.restaurado` → Anulada · `stock.restauracion_fallida` → vuelve a Completada con motivo.
- [ ] Cada manejador ignora transiciones inválidas y devuelve `Result`; todo queda en `HistorialEstadoVenta` con el `UsuarioId` del evento.

### US-151 – Anulación con saga · viernes 4 · 7 pts (con Josue y Mateo)
- [ ] `POST api/ventas/{id:int}/anular` (solo Administrador): solo ventas Completadas, motivo obligatorio, no se anula dos veces; pasa a «Anulando» y guarda `venta.anulacion_solicitada` en el outbox en una transacción; registra usuario, fecha y motivo.

### US-152 – Consultas de ventas · jueves 3 · Select 2 + datos del detalle
- [ ] `GET api/ventas`: una fila por venta (datos generales y estado), filtros por fecha y estado, ordenación.
- [ ] `GET api/ventas/{id:int}`: todos los datos para el modal (cliente, líneas, totales, auditoría, historial, motivo si está Rechazada o Anulada); la ganancia solo para Administrador.
- [ ] `GET api/ventas/{id:int}/comprobante-datos` para Reportes, **con `VendedorIniciales`** (en la rama no se seleccionaba).

---

## 7. Josue — MS Productos (Clean, MongoDB): participante de la saga

> Orden: **US-175 primero** (miércoles 2), luego US-155 ya con el Id puro, luego US-153. Además coordina la ortografía (US-168).

### US-153 – Descontar y restaurar stock de una venta · jueves 3
- [ ] `DescontarStockVentaUseCase`: todas las líneas o ninguna, en **una transacción de Mongo** (producto activo, stock suficiente); devuelve `Result` con los productos con problema.
- [ ] `RestaurarStockVentaUseCase`: suma de vuelta las cantidades.
- [ ] Colección `movimientosStock` (sección 3.4) escrita en la misma transacción; `UsuarioModificacionId` del producto con el `UsuarioId` del evento.
- [ ] Pruebas con repositorios falsos.

### US-154 – Manejadores de la saga en Productos (Strategy) · viernes 4
- [ ] `venta.registrada` → descontar → `stock.descontado` o `stock.rechazado` al outbox, en la misma transacción que el cambio y que `MensajesProcesados`.
- [ ] `venta.anulacion_solicitada` → restaurar → `stock.restaurado` o `stock.restauracion_fallida`.

### US-155 – Endpoints de Productos para la venta · miércoles 2 (tarde) · desbloquea a Gabriel y Cesar
- [ ] `GET api/productos/buscar?termino=` y `GET api/productos/para-venta?ids=`, con el `Id` puro, abiertos al rol Vendedor **por endpoint** (hoy toda la clase es `SoloAdministrador`). El CRUD sigue siendo solo de Administrador.

---

## 8. Gabriel — UI del proceso principal (Registrar venta) · 14 pts + Front de Productos

> Además: **US-176** (Front de Productos sin `PublicId`, sección 12) el miércoles 2 y jueves 3 por la mañana.

### US-156 – Pantalla «Registrar venta» · miércoles 2 a jueves 3
- [ ] Traer `Pages/Ventas/Registrar*`, `_VentaConfirmacionResumen`, `wwwroot/js/venta-registrar.js` y `venta-registrar.css` desde `d6df640` y conectarlos a `IVentasApi`, `IClientesApi` e `IProductosApi` (no al viejo `IServicioVentasClient`).
- [ ] **2 buscadores** (4): cliente (`GET api/clientes?busqueda=`) y producto (`buscar`).
- [ ] **Llamar a otra UI si falta el registro** (3): botón «+» abre el alta rápida de cliente y, al guardar, queda seleccionado.
- [ ] **Registros temporales** (5): agregar, modificar cantidad, quitar y editar antes de guardar; columnas cantidad, descripción, precio unitario e importe.
- [ ] **Bug del docente:** en `actualizarCantidad` el evento `input` guarda el último prefijo válido y `change` lo restaura (stock 20, escribir «25» deja «2»). Mostrar el error, no recortar, y deshabilitar «Guardar».
- [ ] **Sumariado** (1) y **confirmación** (1) con el modal compartido.

### US-157 – Seguimiento de la saga en la UI · viernes 4
- [ ] Al confirmar: envía con `SolicitudId`, muestra «Procesando venta…» y consulta el estado cada segundo (máximo ~20 s) por el *handler* del Front (3.5).
- [ ] Completada → limpia el formulario y **abre `/Ventas/Comprobante/{id}` en otra pestaña** (1 pt del Reporte 1). Rechazada → muestra el motivo. Sin respuesta → mensaje de que la venta quedó pendiente y se puede revisar en el listado.

---

## 9. Mateo — Clientes, Proveedores, listado/detalle/anulación en la UI + PLUS de resiliencia

> Antes, el miércoles 2: **US-173**, **US-174** (sección 12) y el Trim de Clientes y Proveedores (US-167).

### US-158 – Listado de ventas con refresco y detalle en modal · jueves 3 · 7 pts
- [ ] Traer `Pages/Ventas/Index` y `_MenuVentas` desde `d6df640` (si sirven) y conectarlos a `IVentasApi`: una fila por venta, estado con etiqueta de color, filtros y refresco al registrar o anular.
- [ ] Modal de solo lectura con todos los datos (cliente, líneas, totales, auditoría, historial de estados, motivo).

### US-159 – Anulación desde la UI · viernes 4
- [ ] Modal que pide el motivo y advierte que queda registrado; la fila pasa a «Anulando» y luego a «Anulada»; botón solo para Administrador y solo en ventas Completadas.

### US-160 – PLUS: Circuit Breaker, Timeout y Retry · jueves 3 y viernes 4
- [ ] `Microsoft.Extensions.Http.Resilience` en `AddResilienciaHttp()` por proyecto: Front → gateway, Ventas → Clientes/Productos, Reportes → Ventas/Clientes/Productos.
- [ ] Configuración explícita: *timeout* por intento y total, reintentos con espera exponencial y *jitter* **solo en GET o idempotentes**, *circuit breaker* (umbral, ventana, tiempo abierto); log al abrir y cerrar.
- [ ] Circuito abierto o servicio caído → mensaje amigable (`ServicioNoDisponible`, ya existe en el Front), nunca una excepción.
- [ ] `docs/pruebas/resiliencia.md`: detener Productos, ver reintentos y circuito abierto en el log y el mensaje en la UI; levantarlo y ver que se recupera.

---

## 10. Mauricio — MS Reportes (Clean) · 17 pts

> Base del código viejo: tag `v3-sba` (`e36a561`), carpeta `src/Libreria.Servicio.Reportes`. Ahí leía SQL de la BD compartida, tomaba el usuario de headers y el comprobante era HTML: solo se reutiliza la generación de PDF y gráficos.

### US-161 – MS Reportes: estructura, adaptadores y plantilla · miércoles 2 y jueves 3
- [ ] Sobre el esqueleto de US-142: casos de uso por reporte; adaptadores HTTP hacia Ventas, Clientes y Productos (resiliencia de US-160, reenviando el `Authorization`) **en lugar de los repositorios SQL** de `v3-sba`; `ReporteFacade`, QuestPDF 2026.9.1, `ScottPlotChartRenderer` (ScottPlot 5.1.59) y logo traídos de `v3-sba`. Sin ClosedXML.
- [ ] Plantilla común con logo, colores del proyecto, título y pie «Reporte generado: usuario – fecha y hora».

### US-162 – Reporte 1: comprobante de la venta · viernes 4 · 7 pts
- [ ] PDF generado por Reportes (ya no la página HTML): datos generales, detalle, total y total en literal, fecha y hora de generación y usuario que generó.
- [ ] **Bug del docente:** el vendedor aparece con **iniciales o acrónimo** (`VendedorIniciales` de `comprobante-datos`).
- [ ] Se abre automáticamente al completarse la venta: el PDF lo genera Reportes (Mauricio); la página `/Ventas/Comprobante/{id}` del Front, que lo pide con `IReportesApi` y lo devuelve con `File(...)`, es de Gabriel (US-157).

### US-163 – Reporte 2: lista ordenada (2 microservicios) · viernes 4 · 5 pts
- [ ] Ventas por cliente en un rango de fechas (Ventas + Clientes), ordenadas por monto o por nombre, sin contar las anuladas ni rechazadas.

### US-164 – Reporte 3: sumariado con gráfico (2 microservicios) · sábado 5 · 5 pts
- [ ] Total vendido por categoría en un rango de fechas (Ventas + Productos), con gráfico de torta o barras y totales.

### US-165 – UI de Reportes en el Front · sábado 5
- [ ] `Pages/Reportes` con los filtros de los reportes 2 y 3 y la descarga; consume `IReportesApi`.

---

## 11. Cierre (todos)

### US-167 – Bugs del docente del entregable anterior
| Bug | Dónde se corrige | Dueño |
|---|---|---|
| Se usaba `PublicId` y la bitácora guardaba el `sub` de Keycloak; el docente quiere el **Id puro** de cada MS | US-172 a US-176 (+ US-142, US-143, US-148) | Edson, Mateo, Josue, Gabriel, Cesar |
| Falta normalizar texto en un MS relacional (al editar aparecen espacios de más) | Esta historia, **cada dueño en su MS** | Mateo (Clientes, Proveedores) · Josue (Productos, en US-175) · Edson (Usuarios, en US-172) · Cesar (Ventas, en US-148) |
| Venta: superar el stock recorta un dígito | US-156 | Gabriel |
| Comprobante: vendedor solo con iniciales | US-162 | Mauricio |

**Normalización de texto (lo encontrado el 01/12):**
- Hoy está en los validadores de `Application`, no en el dominio, y usa `Split(' ')`: no trata tabuladores, NBSP ni saltos de línea.
- **Proveedores:** `CargoContacto` (de `ContactoProveedor`) solo tenía `Trim`, sin reducir espacios internos (candidato más claro al bug); `Nit`, teléfonos y correos solo `Trim`.
- **Clientes:** `RazonSocial` bien; `CiNit` y `Correo` solo `Trim`.
- **Productos:** ningún campo reduce espacios internos (`Nombre`, `Descripcion`, `Ubicacion`, `SitioWeb`, `DescripcionEspecifica`); afecta también la unicidad del nombre.
- **Usuarios:** no tiene edición; el alta ya reduce espacios en los nombres.
- [ ] `Domain/Texto.cs` en cada MS: `Normalizar(string?)` → `Trim` + `Regex \s+ → " "`; vacío o solo espacios → vacío. Se llama desde las entidades o fábricas del dominio, al crear y al editar, **antes** de validar.
- [ ] Prueba xUnit por MS: crear y editar con `"  Juan   Pérez  "` (y con un tabulador) guarda `"Juan Pérez"`; al editar, el formulario no muestra espacios de más.
- [ ] Sin script de limpieza: la semilla se recrea con `down -v` y no trae espacios.

### US-168 – Revisión ortográfica (todos; coordina Josue) · domingo 6
- [ ] Pantallas nuevas (venta, listado, modales, reportes, PDF) y mensajes de `Result`.

### US-169 – Regresión integral (Gabriel y Mauricio) · viernes 4 por la noche y domingo 6
- [ ] Todo lo de la rúbrica en el navegador + `docs/pruebas/saga_escenarios.md`; cada falla es una tarjeta para su dueño.

### US-170 – Documento (Anexo 3) · sábado 5 y domingo 6
- [ ] Sección 3 (C4 con RabbitMQ, Ventas y Reportes; diagramas de clases de Strategy, Outbox e idempotencia; secuencia de la saga; BD de Ventas): **Edson**.
- [ ] Marco teórico (sagas orquestadas vs coreografiadas, EDA, RabbitMQ, Outbox, idempotencia, resiliencia, Strategy): **Cesar y Josue**.
- [ ] Introducción, descripción, repositorio, conclusiones y bibliografía: **Gabriel, Mateo y Mauricio**. Enlace al repositorio obligatorio.
- [ ] Cada integrante sube el documento al LMS.

### US-171 – Congelamiento y ensayo (Edson y Cesar) · lunes 7
- [ ] Todo arranca desde cero con el `README`; `develop` → `main` con el tag `v5-sagas`.
  - **Ojo (01/12):** el PR #104 (US-172) se mergeó por error en `main`. `develop` ya contiene todo lo de `main` (también el arreglo de #99), así que en el merge `develop` → `main` los conflictos que aparezcan se resuelven **tomando la versión de `develop`**. No reescribir la historia de `main`.
- [ ] Ensayo: cada uno explica su parte en 3 minutos. Demo: venta, rechazo, anulación, outbox con RabbitMQ caído, circuito abierto.
- [ ] Explicación de los Ids puros y la bitácora: cómo viaja `usuario_id` del token a la auditoría, a los eventos, a `HistorialEstadoVenta` y a `movimientosStock`.

---

## 12. Bug del docente: Ids puros en lugar de `PublicId` (US-172 a US-176)

Reglas comunes (cada dueño en **su** MS):
- Quitar la columna o campo `PublicId`, su índice único y todo su uso: dominio, DTO, controladores, repositorios, Factory, pruebas, scripts de `db/`, adaptador e interfaz del Front, páginas, `docs/contratos`.
- Rutas `{id:int}` (o `{id}` validado como `ObjectId` en Productos, con `Result` 400 si es inválido). Los DTO exponen `Id`.
- Auditoría: `UsuarioCreacionId`, `UsuarioModificacionId` (y anulación o baja, si existen) pasan a `int` con el **Id puro del usuario**, del claim `usuario_id` (adaptador de usuario actual en `Infrastructure/Seguridad/`). Si falta el claim, la operación se rechaza con un error claro (no se audita con `sub` ni se acepta `null`).
- Semilla con los **Ids fijos** de 3.7 (`IDENTITY_INSERT` o valores explícitos en relacionales; `ObjectId` fijos en Mongo).
- Mientras US-172 no esté en `develop`, se programa contra el claim publicado en `docs/contratos/` (US-143).
- Verificación: `docker compose down -v` / `up -d`, CRUD completo desde el Front, la bitácora muestra el Id del usuario, comprobación de `PublicId` (sección 4) vacía en sus carpetas.

### US-172 – Usuarios: Id puro, claim `usuario_id`, bitácora y Front común · Edson · miércoles 2 (tarde) 🔴
- [x] MS Usuarios sin `PublicId`: `DELETE` y `sesion-activa` por `{id:int}` (ya existe `{id:int}/sesion-activa`); `nombres` y `nombres-publicos` reciben Ids `int`; `CreatedByUserId`/`ModifiedByUserId` pasan a `int` (autorreferencia: quién creó o modificó a otro usuario); se conserva `KeycloakId` como vínculo interno. Trim en el dominio (US-167).
- [x] Keycloak: atributo `usuario_id` declarado en el *user profile* del realm **desde `keycloak/configurar.sh`** (Admin API, idempotente; editable solo por administradores) y *mapper* `oidc-usermodel-attribute-mapper` (`jsonType int`, *access token*) en `libreria-front` y `libreria-pruebas`, con audiencia `libreria-api`. `admin` = 1 y `vendedor` = 2 en `keycloak/usuarios-semilla.json` y `db/usuarios/`.
- [x] Alta de usuario: se conserva el orden actual de `UsuarioFacade` (Keycloak → SQL); dentro de la transacción SQL, después del INSERT, se fija `usuario_id` en Keycloak; si falla, *rollback* y la compensación que ya existe (borra el usuario en Keycloak).
- [x] Front común: `UrlProtector` pasa a `Cifrar(string id)`/`Descifrar → string?`; `AuditoriaService` e `IUsuariosApi.ObtenerNombresAsync` por Ids `int`; `ValidarEstadoUsuarioCookieEvents` valida la sesión por `usuario_id`; `IUsuariosApi`, `Pages/Usuarios` y `Pages/Cuenta` sin `PublicId`.
- [x] Al llegar a `develop`: **aviso a todos para `docker compose down -v`** (el realm solo se importa si no existe y los tokens sin `usuario_id` se rechazan).

### US-173 – Clientes: Id puro · Mateo · miércoles 2
- [ ] MS Clientes sin `PublicId` (reglas comunes), `IClientesApi` y páginas de Clientes ajustados; Trim (US-167).
- [ ] Avisar a Gabriel (alta rápida y buscador) y a Cesar (`ClienteId`) en cuanto esté en `develop`.

### US-174 – Proveedores: Id puro · Mateo · miércoles 2 y jueves 3 (mañana)
- [ ] MS Proveedores sin `PublicId` (reglas comunes), auditoría `int` también en `ContactoProveedor`; `IProveedoresApi` y páginas de Proveedores ajustados; Trim con `CargoContacto` (US-167).

### US-175 – Productos: Id puro (`ObjectId`), backend y BD · Josue · miércoles 2
- [ ] Entidades `Producto`, `Categoria` y `Marca` con `Id` (`string`, mapeado a `_id` `ObjectId`); fuera `publicId` y sus índices `UQ_*_publicId`; referencias embebidas `categoria.id`/`marca.id` (con sus índices); `HistoricoController` por `{productoId}`; parámetros `categoriaId`/`marcaId`; validación del formato con `Result` (400).
- [ ] Auditoría `int`; Trim en el dominio para todos los textos (US-167).
- [ ] `db/productos/` con los `ObjectId` fijos de 3.7 y Decimal128 como hoy; 124 líneas de pruebas ajustadas.
- [ ] Avisar a Gabriel, Cesar y Mauricio en cuanto esté en `develop`.

### US-176 – Front de Productos sin `PublicId` · Gabriel · miércoles 2 y jueves 3 (mañana) *(nueva)*
- [ ] `IProductosApi`, `ProductosApiAdapter`, `DTOs/Productos` y `Pages/Productos`, `Pages/Categorias`, `Pages/Marcas`, `Pages/Historico` con el `Id` `string`; se coordina con Josue el mismo día (contrato de 3.3 y 3.7). Puede ir en el mismo PR que US-175 si Josue y Gabriel lo prefieren, con dos revisores.

---

## 13. Quién desbloquea a quién

```
Edson   US-141 + US-142 + US-143 (miércoles 2)  →  TODOS (compose, esqueletos, Front común, contratos)
Edson   US-172 claim usuario_id (miércoles 2)   →  bitácora de todos los MS
Mateo   US-173 Clientes con Id puro (miércoles) →  Gabriel (alta rápida) y Cesar (ClienteId)
Josue   US-175 Productos con Id puro (miércoles)→  Gabriel (US-176), Cesar y Mauricio
Josue   US-155 buscar/para-venta (miércoles 2)  →  Gabriel (buscadores) y Cesar (precios)
Edson   US-144 mensajería + Strategy (jueves 3) →  Cesar US-150 y Josue US-154 (solo escriben manejadores)
Edson   US-145 + US-146 outbox/idempotencia     →  saga completa de punta a punta (viernes 4)
Mateo   US-160 resiliencia (jueves 3)           →  Cesar US-149 y Mauricio US-161 (clientes HTTP)
Cesar   US-152 consultas (jueves 3)             →  Mateo US-158 y Mauricio US-162 a US-164
```

| Quién | Empieza ya (sin esperar) | Espera a |
|---|---|---|
| **Edson** | US-141 → US-142 → US-143 → US-172 → US-144 → US-145 → US-146 | Nadie |
| **Cesar** | US-148 desde `d6df640` (dominio y repositorio, local) | Edson US-142 para compilar en `develop`; US-144 para los manejadores |
| **Josue** | US-175 → US-155 → US-153 | Edson US-141 (replica set) para probar la transacción; US-144 para los manejadores |
| **Gabriel** | US-176 (contra 3.7) y US-156 contra `IVentasApi` con datos semilla | Josue US-175/US-155 para datos reales; Edson US-142 para `IVentasApi` |
| **Mateo** | US-173, US-174 y Trim (US-167); luego US-160 y US-158 contra la interfaz | Edson US-142 (Front común); Cesar US-152 para datos reales |
| **Mauricio** | US-161 desde `v3-sba` (plantilla PDF y gráfico, local) | Edson US-142 para compilar en `develop`; Cesar US-152 para los datos |

| Día | Meta |
|---|---|
| Mié 2 | US-141, US-142, US-143, US-172, US-155, US-173, US-175 y el Trim de Clientes y Proveedores en `develop`; todos arrancan |
| Jue 3 | US-144, US-145, US-146; US-174, US-176; US-148, US-149, US-152, US-153; US-156; US-158, US-160; US-161 |
| Vie 4 | Saga completa (US-147, US-150, US-151, US-154); US-157, US-159; US-162, US-163; primera regresión |
| Sáb 5 | US-164, US-165, US-166; documento |
| Dom 6 | Segunda regresión, ortografía, documento terminado |
| Lun 7 | Congelamiento y ensayo |
| **Mar 8** | **Defensa** |

---

## 14. Riesgos

| Riesgo | Cómo se cubre |
|---|---|
| La saga falla en vivo | Guion probado dos veces (US-147); consola de RabbitMQ abierta en la demo |
| Mongo sin transacciones | Replica set `rs0` desde el día 1 (US-141), miembro `localhost:27017` para que lo resuelvan los MS del host |
| La siembra de Mongo no corre con `--replSet` | US-141 lo verifica desde cero; si falla, la siembra pasa a la tarea de inicialización |
| Mensajes duplicados o perdidos | Confirmación manual + outbox + idempotencia (US-144 a US-146) |
| Retry de un POST duplica la venta | Reintentos solo en GET o idempotentes; `SolicitudId` único en el POST |
| La bitácora se pierde en los eventos | `UsuarioId` en cada evento + `UsuarioActualDesdeMensaje` + `HistorialEstadoVenta` y `movimientosStock` (US-166 verifica) |
| Volver a perder puntos por `PublicId` | US-172 a US-176 + comprobación de la sección 4 en US-166 y en la regresión |
| Atributo `usuario_id` rechazado por Keycloak 26 | Declararlo en el *user profile* desde `configurar.sh` (US-172) y probar desde cero con `down -v` |
| Tokens viejos sin `usuario_id` tras US-172 | Aviso a todos: `down -v` y volver a iniciar sesión |
| Choques en el Front común | Dueño único: Edson (US-142 y US-172); los demás solo tocan sus páginas y su adaptador |
| Traer código viejo con `PublicId` o acceso a BD compartida | Esqueletos nuevos en US-142; cada dueño copia solo lo útil de `d6df640` o `v3-sba` |
| El navegador no tiene el *bearer* para el PDF y el estado | Página y *handler* del Front (sección 3.5) |
| No tenemos el ejemplo de sagas del docente | Nos basamos en la teoría `ARQSW T2-8.pdf`; si alguien consigue el zip, se compara antes del jueves |
| Edson se atrasa el miércoles | US-142 ya no trae código viejo; US-146 puede pasar al viernes en la mañana |
| Equipo que hereda código de otro | Cada uno defiende lo que implementó; ensayo del lunes |
