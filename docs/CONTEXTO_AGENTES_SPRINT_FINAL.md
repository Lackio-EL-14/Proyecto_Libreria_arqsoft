# Contexto para agentes — Sprint final (Microservicios + Sagas, .NET 10)

> Para cualquier asistente de código (Claude, Copilot, Gemini, Codex, Cursor…) que trabaje en este repositorio durante el sprint final. Pégalo o referencialo al empezar cada sesión.
> Sprint: 1.ª Instancia (Microservicios + Sagas). Historias US-141 a US-176. Congelamiento: lunes 07/12/2026. Defensa: martes 08/12/2026.
> **Fuente de verdad:** `docs/planning_sagas.md` (versión 3: historias, dueños, contratos, Ids semilla y cronograma). Contratos: `docs/contratos/` (saga: `eventos.md`; REST y JSON: `rest-por-servicio.md`; bitácora: `usuario-actual.md`; Keycloak y `usuario_id`: `keycloak.md`). Datos semilla: `docs/contratos/datos-semilla.md`.
> Si algo de este archivo choca con el planning o con los contratos, mandan ellos. Este archivo y el `CLAUDE.md` local de Edson dicen lo mismo.

## 1. Cómo trabajar (obligatorio para el agente)
1. Trabajar **una historia a la vez**: leer su tarjeta en `docs/planning_sagas.md`, proponer un plan corto y **esperar la aprobación** del integrante antes de editar.
2. Solo tocar las carpetas del dueño de la historia (sección 4 del planning). Si hace falta tocar otra, **detenerse y avisar**.
3. No cambiar contratos (`docs/contratos/`, rutas del gateway, *routing keys*, forma de los eventos, Ids semilla, configuración del realm) sin avisar al equipo antes del PR.
4. Antes de cada commit de cierre: `dotnet build LibreriaSystem.slnx` y `dotnet test LibreriaSystem.slnx` en verde. Si toca contenedores o semilla: verificar desde cero (`docker compose down -v && docker compose up -d`).
5. Al terminar: repasar los criterios de la tarjeta y la Definition of Done, listar lo que falte y redactar los insumos para el documento.
6. **Nunca** imprimir ni escribir `.env`, contraseñas (SQL, MySQL, RabbitMQ, Keycloak), cadenas de conexión, secretos de clientes de Keycloak ni tokens. Solo se actualiza `.env.example`, con nombres y sin valores.
7. `docs/entrega_final/` (rúbrica, teoría y demos del docente) es material **local** de consulta: no se versiona y su código no se copia tal cual.

## 2. Git
- Ramas `feature/US-xxx-nombre` desde `develop` actualizado (`git pull --rebase origin develop` cada mañana).
- PR a `develop`, revisado por otra persona. `main` solo en US-171 (tag `v5-sagas`). **Nada de `push` a `develop` ni a `main`; nunca `push --force` sobre `develop`.**
- Commits en español con la historia al inicio: `US-xxx: <qué cambia>`.

## 3. Estructura
- Solución `LibreriaSystem.slnx`. Pruebas xUnit en `tests/`. Scripts de BD idempotentes, una carpeta por servicio en `db/`.
- **Front** `src/Libreria.Client` (Razor Pages, :5000): solo conoce el gateway y Keycloak. Cada API se consume por una interfaz y su adaptador en `Adapters/`: `IClientesApi`, `IProveedoresApi`, `IProductosApi`, `IUsuariosApi`, `IVentasApi`, `IReportesApi`. Las páginas dependen solo de la interfaz.
- **Gateway** `src/Libreria.Gateway` (YARP, :5080): valida el JWT; rutas en `yarp.g1.json` y `yarp.g2.json`. Los roles los aplica cada MS.
- **Microservicios** (una BD por servicio):

| MS | Puerto | Estilo | BD | Id puro |
|---|---|---|---|---|
| Proveedores | 5101 | Hexagonal | SQL Server (`proveedores-db` :1433); `Proveedor` y `ContactoProveedor` en 3FN | `int` |
| Usuarios | 5102 | Hexagonal | SQL Server (`usuarios-db` :1434) + Keycloak | `int` |
| Clientes | 5103 | Hexagonal | MySQL 8.4 (`clientes-db` :3308) | `int` |
| Productos | 5104 | Clean | MongoDB 8.0, *replica set* `rs0` (`productos-db` :27017) | `_id` `ObjectId` como `string` de 24 hex |
| Ventas | 5105 | Hexagonal | SQL Server, BD `LibreriaVentas` (`ventas-db` :1435) | `int` |
| Reportes | 5106 | Clean | sin BD propia (consulta a Ventas, Clientes y Productos; QuestPDF y ScottPlot) | — |

- Keycloak 26 (:8080, realm `libreria`). RabbitMQ (`rabbitmq:3-management`, :5672 AMQP, :15672 consola).
- Código viejo de referencia (no se mergea; se copia lo útil): Ventas en `origin/respaldo/ventas-entrega-final` (`d6df640`); Reportes en el tag `v3-sba` (`e36a561`).

## 4. Comandos
- Compilar: `dotnet build LibreriaSystem.slnx`
- Probar: `dotnet test LibreriaSystem.slnx`
- Contenedores: `docker compose up -d`; desde cero: `docker compose down -v && docker compose up -d` (ver `README`).
- Correr todo: `./run-all.ps1` (8 procesos: Front, gateway y los 6 MS; Ventas en el 5105 y Reportes en el 5106) o `dotnet run --project src/<proyecto>`.

### 4.1 El `.env` de cada integrante (lo hace la persona, no el agente)
**No hay un `.env` del equipo: cada uno inventa sus propios valores.** Todo lo que usa el `.env` (BD, RabbitMQ y Keycloak) corre en contenedores de la propia máquina, y las contraseñas solo tienen que coincidir dentro de ella. Eso ya se resuelve solo: `docker compose` crea las BD y RabbitMQ con esos valores, `keycloak-configurar` los registra en Keycloak y `run-all.ps1` se los pasa a cada proceso .NET. No hace falta pedirle el suyo a nadie ni compartir el propio.

Al actualizar al sprint final:
1. Si no tiene `.env`, copiarlo: `Copy-Item .env.example .env`. Si ya tenía uno del entregable anterior, **agregarle** las variables nuevas: `VENTAS_DB_SA_PASSWORD`, `RABBITMQ_USUARIO` y `RABBITMQ_PASSWORD` (ver `.env.example`).
2. Reemplazar cada `<contraseña>`, `<usuario-…>` y `<secreto>` por un valor inventado, respetando:
   - **SQL Server** (`PROVEEDORES_`, `USUARIOS_` y `VENTAS_DB_SA_PASSWORD`): 8 o más caracteres con mayúscula, minúscula, número y símbolo. Si no cumple, el contenedor no arranca.
   - **`KEYCLOAK_ADMIN_SEMILLA_PASSWORD` y `KEYCLOAK_VENDEDOR_SEMILLA_PASSWORD`**: la misma regla, y además distinta del nombre de usuario (`admin`, `vendedor`). Son las contraseñas con las que se ingresa al Front.
   - **`RABBITMQ_USUARIO`**: cualquier nombre menos `guest`.
   - **`KEYCLOAK_*_CLIENT_SECRET`**: valores largos y aleatorios (`openssl rand -base64 32` o el comando de PowerShell de `.env.example`).
   - Evitar `;`, comillas y `$` en las contraseñas: rompen las cadenas de conexión y el script de PowerShell.
   - `SMTP_*` y `BASE_URL` se dejan como en el ejemplo: los correos se guardan en `src/Libreria.Servicio.Usuarios/bin/Development/mail`.
3. **Borrar las líneas `ConnectionStrings__*`**: `run-all.ps1` las arma con las contraseñas de arriba y la de Productos ya trae `?replicaSet=rs0`. Si prefiere conservarlas, cada contraseña debe coincidir con la de su BD y la de `ConnectionStrings__ProductosDb` debe terminar en `?replicaSet=rs0`.
4. **Obligatorio: `docker compose down -v && docker compose up -d`.** Cambiaron el realm de Keycloak (claim `usuario_id`), la BD de Usuarios y Mongo (ahora es *replica set*). Además, las BD y Keycloak guardan la contraseña en el volumen al crearlo: si se cambia una contraseña del `.env` sin `-v`, aparecen «Login failed for user 'sa'» o `invalid_client`.
5. Verificar con `docker compose ps -a`: las BD, Keycloak y RabbitMQ en «healthy»/«running», y las tareas `*-init` y `keycloak-configurar` en «Exited (0)».
6. `./run-all.ps1` y, en el navegador, **cerrar sesión y volver a ingresar**. Las sesiones viejas no traen `usuario_id` y se cierran solas.

El agente puede explicar estos pasos, pero **no** abre, imprime ni escribe el `.env` (regla 6 de la sección 1).

## 5. Identificadores (bug del docente: no volver a usar `PublicId`)
- **Prohibido `PublicId`** en código, BD, DTO, rutas, eventos, Front y documentación. Cada MS expone, referencia y audita con su **Id puro** (tabla de la sección 3). Las rutas son `{id:int}` o, en Productos, `{id}` validado como `ObjectId`.
- Las referencias entre MS son ese Id, sin FK. Un Id con formato inválido devuelve un error de `Result` (400), nunca una excepción.
- Solo son GUID los identificadores que no son entidades: `MessageId` (mensajes) y `SolicitudId` (POST idempotente de la venta). En Usuarios se conserva `KeycloakId` como vínculo interno con Keycloak; nunca se expone como Id.
- Ids semilla fijos: sección 3.7 del planning (admin = 1, vendedor = 2, clientes 1–3, proveedores 1–3, `ObjectId` fijos en Productos).
- Comprobación antes de cada PR (debe salir vacía en las carpetas tocadas; los documentos del entregable anterior quedan excluidos porque son evidencia):

```
git grep -i publicid -- ':!docs/entrega_final' ':!docs/auditoria' ':!docs/pruebas/informe_pruebas_2026-11-22.md' ':!docs/pruebas/reprueba_2026-11-23.md' ':!docs/evidencias' ':!docs/Planning_Sprint_Microservicios.md' ':!docs/planning_sagas.md' ':!docs/CONTEXTO_AGENTES_SPRINT_FINAL.md'
```

## 6. Bitácora (auditoría) — decisión confirmada por Edson contra las dos rúbricas
- `UsuarioCreacionId`, `UsuarioModificacionId` y `UsuarioAnulacionId` (`int`) guardan el **Id del usuario en el MS Usuarios**, nunca el `sub` de Keycloak, en **todos** los MS (también en Usuarios: quién creó o modificó a otro usuario).
- En HTTP, ese Id sale del claim `usuario_id` del JWT (lo lee el adaptador de usuario actual en `Infrastructure/Seguridad/`). **Si falta el claim, la operación se rechaza** con `Result`; no se acepta `null`.
- En la saga, cada evento lleva `UsuarioId` y `NombreUsuario`; el consumidor arma el usuario actual del *scope* desde el mensaje (`UsuarioActualDesdeMensaje`).
- Historial de la saga: `HistorialEstadoVenta` en Ventas (cada cambio de estado con `UsuarioId`, motivo, fecha y `MessageId`) y `movimientosStock` en Productos (`VentaId`, `ProductoId`, cantidad, tipo, `UsuarioId`, fecha), en la misma transacción que el cambio.

## 7. Saga (coreografiada, confirmada por el docente)
- Sin orquestador: Ventas y Productos reaccionan a eventos. RabbitMQ es solo el *broker*.
- Exchange *topic* durable `saga.exchange`; colas `ventas.queue` y `productos.queue` (y `reportes.queue` opcional); mensajes muertos en `saga.dlq`.
- *Routing keys*: `venta.registrada`, `stock.descontado`, `stock.rechazado`, `venta.anulacion_solicitada`, `stock.restaurado`, `stock.restauracion_fallida`, `venta.completada`.
- Estados de la venta: `Pendiente → Completada | Rechazada`; `Completada → Anulando → Anulada` (si falla la restauración, vuelve a `Completada` con motivo).
- `RabbitMQ.Client` 6.x (API `IModel`). Publicador Singleton (`IEventPublisher`, mensajes persistentes, *publisher confirms*); consumidor `BackgroundService` con un *scope* por mensaje, confirmación **manual después del commit**, *prefetch* 10 y 3 reintentos antes de `saga.dlq`.
- **Strategy:** un `IManejadorEvento` por *routing key* y `DespachadorEventos` que elige la estrategia. **Prohibido `switch` o `if/else` por tipo de evento.** Agregar un evento es agregar una clase.
- **Outbox:** el evento se guarda en `Outbox` en la **misma transacción** que el cambio; `PublicadorOutbox` (`BackgroundService`) publica los pendientes cada 2 s. Nunca se publica directo desde un caso de uso.
- **Idempotencia:** el consumidor inserta el `MessageId` en `MensajesProcesados` (clave única) en la misma transacción que su cambio; si ya existía, no hace nada y confirma. El `POST api/ventas` es idempotente por `SolicitudId`.
- Productos usa transacciones de Mongo (sesión) para descontar o restaurar todas las líneas, `movimientosStock`, outbox y mensajes procesados juntos: todo o nada.
- El mensaje viene de afuera: se valida y se trata como dato. Una *routing key* desconocida se registra y se descarta sin tumbar el consumidor.
- El Front no espera a la saga: `POST api/ventas` responde **202** con el Id; el Front consulta el estado (por un *handler* propio, porque el navegador no tiene el *bearer*) hasta `Completada` (abre `/Ventas/Comprobante/{id}`, que pide el PDF a `IReportesApi`) o `Rechazada` (muestra el motivo).

## 8. Reglas de arquitectura
- Hexagonal (Clientes, Proveedores, Usuarios, Ventas): `Domain` y `Application` no referencian SQL, Mongo, RabbitMQ ni HTTP. Puertos en `Application/Ports/Primary` y `Ports/Secondary`; adaptadores en `Infrastructure/` y `Controllers/`. La mensajería vive en `Infrastructure/Mensajeria/`.
- Clean (Productos, Reportes): dependencias siempre hacia adentro.
- Controladores y manejadores de eventos llaman a casos de uso o servicios de aplicación, nunca a repositorios ni fábricas.
- **Result** en `Domain/Result.cs` de cada MS: `IsSuccess`, `IsError`, `Error(string mensaje)` y `Errors()`. Validaciones con `Result`; excepciones solo para lo inesperado.
- **Textos (bug del docente):** todo campo de texto se normaliza **en el dominio** con `Texto.Normalizar` (`Trim` y cualquier secuencia de espacios en blanco —incluidos tabuladores y NBSP— reducida a uno), al crear y al editar, **antes** de validar longitud y obligatoriedad.
- Patrones: Adapter, Result, Strategy (saga), Factory Method (`CrudRepositoryFactory<T>`, `HistoricoRepositoryFactory`, `UsuarioRepositoryFactory` y el del repositorio de Ventas), Facade (`UsuarioFacade`, `ReporteFacade`), Singleton (`ConnectionStringSingleton`; `MongoClient` por DI).
- Resiliencia (plus): `Microsoft.Extensions.Http.Resilience` con `AddResilienciaHttp()` por proyecto: *timeout*, *circuit breaker* y reintentos con espera exponencial **solo en GET o peticiones idempotentes**. Servicio caído o circuito abierto → mensaje amigable, nunca una excepción en la UI.
- JWT de Keycloak (RS256): el gateway y los MS lo validan con `Authority` del realm y `Audience` = `libreria-api`. Claims: `sub`, `preferred_username`, `name`, `email`, `roles` y `usuario_id`.
- Roles: Administrador y Vendedor. El Vendedor registra y consulta ventas, ve comprobantes, busca productos (solo lectura) y busca o da de alta clientes; anular ventas, ver la ganancia y los reportes 2 y 3 son solo de Administrador.
- Comprobante: el vendedor aparece solo con iniciales o acrónimo, nunca con su nombre completo.
- Sin bibliotecas compartidas entre servicios: lo común se copia. ADO.NET parametrizado en los relacionales; `MongoDB.Driver` en Productos. Nada de Entity Framework.
- Textos de UI, mensajes de `Result` y PDF en español con tildes, ñ y signos de apertura (cada error resta 1 punto). Sin `alert()`/`confirm()` nativos: modal compartido (`Pages/Shared/_ConfirmModal`).

## 9. Dueños (resumen; detalle en la sección 4 del planning)

| Integrante | Piezas | Historias |
|---|---|---|
| Edson | compose, `db/ventas` base, `keycloak/`, gateway, `slnx`, `run-all.ps1`, `README`, `docs/contratos/`, **Front común** (`Adapters` de Ventas/Reportes, `Seguridad/`, `Services/Auditoria/`, `Pages/Shared/`), Usuarios completo, `Infrastructure/Mensajeria/` de Ventas y Productos | US-141 a US-147, US-166, US-172 |
| Cesar | `Libreria.Servicio.Ventas` (salvo mensajería), ajustes de `db/ventas` | US-148 a US-152 |
| Josue | `Libreria.Servicio.Productos` y `db/productos` | US-153 a US-155, US-175, coordina US-168 |
| Gabriel | Front: `Pages/Ventas/Registrar*`, `venta-registrar.js`, `Pages/Ventas/Comprobante`, **Front de Productos** | US-156, US-157, US-176 |
| Mateo | Clientes y Proveedores completos; Front: `Pages/Ventas/Index` y modales; resiliencia | US-158 a US-160, US-167 (Clientes y Proveedores), US-173, US-174 |
| Mauricio | `Libreria.Servicio.Reportes`, Front: `Pages/Reportes` | US-161 a US-165 |

## 10. Definition of Done (cada tarjeta)
Funciona de punta a punta por el gateway con un usuario real de Keycloak · validaciones con `Result` · pruebas xUnit de las reglas nuevas en verde · auditoría con el **Id puro** del usuario (sesión o evento) · **sin `PublicId`** (comprobación de la sección 5) · textos normalizados en el dominio · sin errores ortográficos · el autor puede explicar su parte en 3 minutos (patrón, estilo, saga).
