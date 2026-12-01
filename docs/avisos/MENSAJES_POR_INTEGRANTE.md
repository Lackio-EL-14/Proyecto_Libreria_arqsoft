# Mensajes para cada integrante (01/12, base del sprint lista)

Ya está en `develop` toda la base: US-141 a US-147 y US-172. El detalle por historia está en `docs/avisos/US-1xx.md`; aquí va lo que cada uno necesita para arrancar.

---

## Para TODOS (primero esto)

1. **Actualizar y recrear el entorno**
   ```
   git checkout develop && git pull --rebase origin develop
   ```
   - Agregar al `.env`: `VENTAS_DB_SA_PASSWORD` (contraseña fuerte), `RABBITMQ_USUARIO` y `RABBITMQ_PASSWORD` (ver `.env.example`). Si su `.env` define `ConnectionStrings__ProductosDb`, agregarle `?replicaSet=rs0`.
   - **Obligatorio:** `docker compose down -v && docker compose up -d`. Cambió el realm de Keycloak (claim `usuario_id`), la BD de Usuarios y Mongo, que ahora es *replica set*.
   - **Cerrar sesión en el navegador y volver a ingresar.** Las sesiones viejas no traen `usuario_id` y se cierran solas.
   - `./run-all.ps1` levanta ahora **8 procesos** (se suman Ventas en el 5105 y Reportes en el 5106).
2. **Leer y pasarle a su agente** (Claude, Copilot…): `docs/CONTEXTO_AGENTES_SPRINT_FINAL.md`. Es la versión 3 del planning (`docs/planning_sagas.md`); **cambió el reparto y varias tarjetas respecto de la v2**.
3. **Contratos** (se programa contra ellos aunque el código del otro no exista todavía): `docs/contratos/rest-por-servicio.md` (endpoints y JSON), `eventos.md` (saga), `datos-semilla.md` (Ids fijos), `usuario-actual.md` (bitácora) y `front.md`.
4. **Reglas que nos costaron puntos:**
   - Nada de `PublicId`: Id puro, `int` en los relacionales y `ObjectId` como `string` en Productos. Antes de cada PR, correr la comprobación de la sección 5 del CONTEXTO.
   - La bitácora guarda el **Id del usuario en el MS Usuarios** (`int`, claim `usuario_id`), nunca el `sub`.
   - Los textos se normalizan **en el dominio** con `Texto.Normalizar` antes de validar (copiar `Domain/Texto.cs` de Ventas).
5. **Los PR van a `develop`, nunca a `main`.** El PR #104 se mergeó por error en `main`; revisen la rama de destino.
6. Ramas `feature/US-xxx-nombre` desde `develop`; commits `US-xxx: …`; solo tocar sus carpetas (sección 4 del planning).

---

## Cesar — MS Ventas (US-148 a US-152)

- **Ya existe el esqueleto** `src/Libreria.Servicio.Ventas` (hexagonal, puerto 5105), que compila y tiene pruebas:
  - `Domain/Result.cs`, con `TipoError.NoDisponible` → 503 para cuando Clientes o Productos caen;
  - `Domain/Texto.cs`;
  - `IUsuarioActual` con `int? UsuarioId`;
  - seguridad con las políticas `GestionVentas` (Administrador o Vendedor) y `SoloAdministrador`;
  - `ConnectionStringSingleton`, `ManejadorExcepciones` y `/salud`;
  - `appsettings` con `Servicios:Clientes` y `Servicios:Productos`.
- **La BD ya existe** (`db/ventas/00_esquema.sql`), con semilla de 3 ventas. Si cambias columnas, hazlo con un script idempotente.
  - `Venta`: `SolicitudId` único, `Estado` con los 5 estados, `MotivoRechazo`, `VendedorIniciales` y auditoría `int`.
  - `DetalleVenta`: `ProductoId CHAR(24)`, con `Importe` y `Ganancia` calculadas por la BD.
  - `HistorialEstadoVenta`, `Outbox` y `MensajesProcesados`.
- **Código viejo de referencia:** `git show d6df640:src/Libreria.Servicio.Ventas/<ruta>` (rama `respaldo/ventas-entrega-final`). Se copia lo útil, no se mergea. **Se descartan** `StockFacade`, `HistoricoMovimientoStock`, `PUT api/ventas/{id}`, las cabeceras `X-Usuario-*`, `Application/Comun/Result` y todo `PublicId`.
- **No tocar** `Infrastructure/Mensajeria/`, `Application/Services/DespachadorEventos`, `IManejadorEvento`, `IOutbox`, `IUnidadDeTrabajo` ni `IMensajesProcesados`: son la base de la saga, y ya están probados.
- **Toda escritura que avisa a la saga** va dentro de `IUnidadDeTrabajo.EjecutarAsync(...)`:
  - el repositorio escribe con `SesionSql.CrearComando()`, sin abrir su propia conexión; para leer puede usar `IDbConnectionFactory`;
  - el evento se guarda con `IOutbox.GuardarAsync(MensajeSalida.Crear(RoutingKeysSaga.VentaRegistrada, new VentaRegistrada(...)))`. Los *records* de los eventos ya existen en `Application/Models/Mensajeria/Eventos`;
  - cada cambio de estado se registra en `HistorialEstadoVenta`, en la misma transacción.

  Ejemplo completo en `docs/avisos/US-145.md`.
- **Manejadores (US-150):** una clase por evento que implementa `IManejadorEvento` (`RoutingKey` + `ManejarAsync`), registrada con `builder.Services.AddScoped<IManejadorEvento, StockDescontadoManejador>();`.
  - La idempotencia es automática.
  - Una transición inválida devuelve `Result` de error.
  - Ejemplo en `docs/avisos/US-144.md`.
- **POST idempotente por `SolicitudId`:** si ya existe, devolver la misma venta (202 con el mismo `id`); tratar la violación de clave 2627 igual. Ver `docs/avisos/US-146.md`.
- **Las formas JSON** de la sección Ventas de `rest-por-servicio.md` ya las consume el Front (`IVentasApi` y `DTOs/Ventas`, hechos por mí). Si cambias un campo, avisa a Gabriel y a Mateo.
- **`comprobante-datos`** incluye `vendedorIniciales`, nunca el nombre completo.
- **Dependes de:**
  - Josue (US-155 `para-venta` y US-175 Ids de productos);
  - Mateo (US-173: `ClienteId` `int`; US-160: resiliencia en tus clientes HTTP).

  Mientras tanto, programa contra los contratos.
- **Para depurar:** `./scripts/saga/estado-saga.ps1 -VentaId <id>`. Con `sqlcmd`, escribir en `LibreriaVentas` requiere `-I`.

---

## Josue — MS Productos (US-175 → US-155 → US-153 → US-154) + coordinación de ortografía (US-168)

- **Cambió el reparto:** en US-175 haces **backend y BD**; el **Front de Productos** lo hace Gabriel (US-176, nueva). Coordínense el mismo día.
- **Orden:** US-175 primero, después US-155 (ya con el Id puro) y después US-153.
- **US-175 (Id puro):**
  - las entidades tienen `Id` (`string`, mapeado a `_id` `ObjectId`); fuera `publicId` y sus índices;
  - referencias embebidas `categoria.id` y `marca.id`; `HistoricoController` con `{productoId}`; filtros `categoriaId` y `marcaId`; un `ObjectId` inválido devuelve 400 con `Result`;
  - semilla con los `_id` fijos de `datos-semilla.md`: `6750ca…N` (categorías), `6750b0…N` (marcas) y `6750d0…N` (productos). **Ventas ya los usa en su semilla.**
- **Bitácora:**
  - `IUsuarioActual` pasa a `int?`, leído de `usuario_id`;
  - la seguridad exige `usuario_id`: reemplaza `ExigirSujeto` por `ExigirUsuarioId` y agrega `UsuarioNoIdentificadoException`, copiándolos de Usuarios o Ventas;
  - tus `TokensDePrueba` deben llevar `usuario_id`;
  - cuando `IUsuarioActual` sea `int?`, conecta `UsuarioActualDesdeMensaje` (3 líneas en `docs/avisos/US-144.md`).
- **Trim (US-167, tu parte):** `Texto.Normalizar` en el dominio para **todos** los textos. Hoy ningún campo de Productos reduce los espacios internos: `Nombre`, `Descripcion`, `Ubicacion`, `SitioWeb` y `DescripcionEspecifica`.
- **Mongo cambió (US-141):**
  - es *replica set* `rs0`, con la cadena `?replicaSet=rs0`;
  - los scripts de `db/productos` ya **no** los corre `initdb`: los corre `productos-db-init` en **cada** `docker compose up -d`, así que tienen que ser idempotentes (`createIndex`, `upsert`);
  - actualiza el comentario de cabecera de `00_esquema.js`.
- **En tu `Program.cs` agregué** `AddMensajeriaSaga(...)` y `AddUnidadDeTrabajoMongo()`. Consérvalos.
- **US-155:** `GET api/productos/buscar?termino=` y `GET api/productos/para-venta?ids=` abiertos al **Vendedor** por endpoint (hoy toda la clase es `SoloAdministrador`). Los JSON están en `rest-por-servicio.md`.
- **US-153:**
  - el descuento y la restauración van dentro de `IUnidadDeTrabajo.EjecutarAsync` y son todo o nada;
  - tus repositorios escriben pasando `SesionMongo.Sesion` (`UpdateOneAsync(_sesion.Sesion, …)`);
  - la colección `movimientosStock` se crea en `00_esquema.js`, con los campos de `eventos.md` §6;
  - el `motivo` de `stock.rechazado` va en español y nombra el producto.
- **US-154:** manejadores para `venta.registrada` y `venta.anulacion_solicitada` (clases `IManejadorEvento`); los eventos se arman con `MensajeSalida.Crear(RoutingKeysSaga.StockDescontado, new StockDescontado(...))`. La idempotencia es automática. Ver `docs/avisos/US-144.md`, `US-145.md` y `US-146.md`.
- **Avisa a Gabriel, Cesar y Mauricio** en cuanto US-175 y US-155 estén en `develop`.

---

## Gabriel — Registrar venta (US-156, US-157) + Front de Productos (US-176, nueva)

- **US-176 (nueva, con Josue):**
  - `IProductosApi`, `ProductosApiAdapter`, `DTOs/Productos` y las páginas `Productos`, `Categorias`, `Marcas` e `Historico` pasan al `Id` `string`, sin `PublicId`;
  - `IUrlProtector` ahora es `Cifrar(string)` / `string? Descifrar(...)`, y el `ObjectId` se cifra tal cual;
  - el modal `ConfirmModalModel` usa `CampoIdentificador = "id"` por defecto;
  - si Productos guarda «Registrado por» como `int`, el Front ya lo resuelve.
- **US-156:**
  - recupera `Pages/Ventas/Registrar*`, `_VentaConfirmacionResumen`, `venta-registrar.js` y `venta-registrar.css` con `git show d6df640:src/Libreria.Client/<ruta>`;
  - conéctalos a `IVentasApi`, `IClientesApi` e `IProductosApi`, **no** al viejo `IServicioVentasClient`.
  - Buscadores:
    - clientes: `GET api/clientes?busqueda=`, que ya existe y está abierto al Vendedor;
    - productos: `buscar` de Josue (US-155).
  - Alta rápida de cliente con `POST api/clientes`.
  - **Bug del docente:** en `actualizarCantidad`, el evento `input` guarda el último prefijo válido y `change` lo restaura. Hay que mostrar el error y deshabilitar «Guardar», no recortar el número.
- **US-157 (seguimiento):**
  - `RegistrarVentaAsync` devuelve `(ResultadoApi, VentaRegistradaDto?)` con el `id` del 202;
  - el `SolicitudId` se genera **una vez** por intento y se conserva si se reintenta o hay doble clic;
  - el estado se consulta con un *handler* del Front (`Registrar?handler=Estado&id=`), porque **el navegador no tiene el token**. Se usa `EstadosVenta.EsFinal(...)`.
- **Comprobante (tuyo):** la página `/Ventas/Comprobante/{id}` pide el PDF con `IReportesApi.ObtenerComprobanteAsync(id)` y lo devuelve con `File(archivo.Contenido, archivo.TipoContenido, archivo.NombreArchivo)`. El PDF lo genera Mauricio.
- **Ya está hecho:**
  - `/Ventas` autorizada para Administrador y Vendedor;
  - el menú «Registrar venta» aparece solo cuando exista tu página;
  - los DTO en `DTOs/Ventas/VentaDtos.cs` (son contrato con Cesar).

---

## Mateo — Clientes y Proveedores (US-173, US-174, US-167) + listado/anulación (US-158, US-159) + resiliencia (US-160)

- **US-173 y US-174 (Id puro):**
  - sin `PublicId` en el MS, `db/`, `IClientesApi`, `IProveedoresApi` y sus páginas;
  - rutas `{id:int}`; semilla con Ids fijos 1–3 (clientes, proveedores y contactos, ver `datos-semilla.md`).
- **Bitácora:**
  - auditoría `int` desde `usuario_id`, también en `ContactoProveedor`;
  - la seguridad exige `usuario_id` (copia `ExigirUsuarioId` y `UsuarioNoIdentificadoException` de Usuarios) y los `TokensDePrueba` llevan `usuario_id`;
  - cuando los DTO del Front traigan `int?`, `_auditoria.ObtenerAsync(...)` toma sola la sobrecarga nueva.
- **En tus páginas** Clientes y Proveedores agregué `CampoIdentificador` explícito con el nombre del identificador GUID actual en los **4 modales**. Al pasar al Id puro, **borra esa línea**; el handler recibe `id`.
- **US-167 (Trim, tu parte):**
  - copia `Domain/Texto.cs` (`Trim` + cualquier espacio en blanco, también tabuladores y NBSP);
  - normaliza **en el dominio** al crear y al editar, **antes** de validar;
  - el candidato más claro al bug del docente es `CargoContacto`, que no reducía espacios internos;
  - pruebas con `"  Juan   Pérez  "` y con un tabulador;
  - no hace falta script de limpieza.
- **Avisa a Gabriel y a Cesar** en cuanto US-173 esté en `develop`.
- **US-160 (resiliencia):** `AddResilienciaHttp()` en el Front (cliente «ApiGateway»), en Ventas (Clientes/Productos) y en Reportes. Reintentos **solo** en GET o en peticiones idempotentes; servicio caído → `ServicioNoDisponible`, que ya existe en el Front.
- **US-158 y US-159:**
  - recupera `Pages/Ventas/Index` con `git show d6df640:…`;
  - usa `IVentasApi.ObtenerVentasAsync(FiltroVentas)`, `ObtenerVentaAsync(id)` (el modal trae `historial` y `ganancia`, que solo ve el Administrador) y `AnularVentaAsync(id, new AnularVentaInput(motivo))`;
  - el botón Anular, solo para el Administrador y en ventas Completadas;
  - el menú «Ventas registradas» aparece solo cuando exista tu página.

---

## Mauricio — MS Reportes (US-161 a US-165)

- **Ya existe el esqueleto** `src/Libreria.Servicio.Reportes` (Clean, puerto 5106), que compila y tiene pruebas:
  - `Domain/Result.cs`, con `NoDisponible`;
  - `IUsuarioActual` con `int`, para el pie «Reporte generado: usuario – fecha y hora»;
  - seguridad con `GestionVentas` (comprobante) y `SoloAdministrador` (reportes 2 y 3);
  - `ManejadorExcepciones`, que devuelve 503 si cae un MS del que dependes;
  - `appsettings` con `Servicios:Ventas`, `Servicios:Clientes` y `Servicios:Productos`.
- **Desde el tag `v3-sba`** (`git show v3-sba:src/Libreria.Servicio.Reportes/<ruta>`) trae QuestPDF 2026.9.1, ScottPlot 5.1.59, `ReporteFacade`, `ScottPlotChartRenderer` y el logo.
  - **No** traigas los repositorios SQL (leían una BD compartida), el usuario por cabeceras ni ClosedXML.
  - En su lugar van adaptadores HTTP hacia Ventas (`comprobante-datos` y el listado), Clientes y Productos, reenviando el `Authorization`, con la resiliencia de Mateo.
- **Rutas, parámetros y respuestas:** sección Reportes de `rest-por-servicio.md`. Responde el PDF con `Content-Type: application/pdf` y `Content-Disposition`. Venta Pendiente o Rechazada → 409.
- **El Front ya tiene `IReportesApi`.** La página `/Ventas/Comprobante/{id}` es de Gabriel; tu parte es el PDF en Reportes y `Pages/Reportes` (US-165). El menú «Reportes» aparece solo cuando exista tu página.
- **Bug del docente:** el vendedor sale con **iniciales** (`vendedorIniciales`), nunca con el nombre completo.
- **Dependes de** Cesar (US-152: consultas y `comprobante-datos`). Mientras tanto, arma la plantilla y los gráficos con datos del contrato.
