# Sistema de gestión de librería

Microservicios con un Front Razor Pages, un API Gateway YARP, una base de datos independiente por servicio y una saga coreografiada sobre RabbitMQ para el proceso de venta (sprint final). Plan del sprint: [`docs/planning_sagas.md`](docs/planning_sagas.md).

## Alcance vigente

| Servicio | Proyecto | Puerto | Persistencia | Arquitectura |
|---|---|---:|---|---|
| Proveedores | `src/Libreria.Servicio.Proveedores` | 5101 | SQL Server · `LibreriaProveedores` | Hexagonal |
| Usuarios | `src/Libreria.Servicio.Usuarios` | 5102 | SQL Server · `LibreriaUsuarios` | Hexagonal |
| Clientes | `src/Libreria.Servicio.Clientes` | 5103 | MySQL · `libreria_clientes` | Hexagonal |
| Productos | `src/Libreria.Servicio.Productos` | 5104 | MongoDB · `libreria_productos` (replica set `rs0`) | Clean Architecture |
| Ventas | `src/Libreria.Servicio.Ventas` | 5105 | SQL Server · `LibreriaVentas` (contenedor `ventas-db`, puerto 1435) | Hexagonal |
| Reportes | `src/Libreria.Servicio.Reportes` | 5106 | — (consulta a Ventas, Clientes y Productos) | Clean Architecture |
| Gateway | `src/Libreria.Gateway` | 5080 | — | YARP |
| Front | `src/Libreria.Client` | 5000 | — | Razor Pages |
| Keycloak | contenedor `keycloak` | 8080 | Volumen `keycloak_data` · realm `libreria` | Proveedor de identidad (OIDC, JWT RS256) |
| RabbitMQ | contenedor `rabbitmq` | 5672 · 15672 | Volumen `rabbitmq_data` | *Broker* de la saga (exchange `saga.exchange`) |

Ventas y Reportes vuelven en el sprint final (esqueletos de US-142; su lógica la completan US-148 a US-165). El código del entregable anterior quedó como referencia en la rama remota `respaldo/ventas-entrega-final` (Ventas) y en el tag `v3-sba` (Reportes).

## Configuración inicial

1. Copiar `.env.example` como `.env` y reemplazar todos los valores `<contraseña>`, `<usuario-…>` y `<secreto>`.
2. Usar la misma contraseña de `PROVEEDORES_DB_SA_PASSWORD` en la cadena `ConnectionStrings__ProveedoresDb`, y lo mismo para cada servicio (o borrar las cadenas: `run-all.ps1` las arma solo).
3. No subir `.env` al repositorio.

Si ya tenía un `.env` del entregable anterior, agregue las variables nuevas del sprint final: `VENTAS_DB_SA_PASSWORD`, `RABBITMQ_USUARIO` y `RABBITMQ_PASSWORD`, y, si define `ConnectionStrings__ProductosDb`, agréguele `?replicaSet=rs0`.

```powershell
Copy-Item .env.example .env
notepad .env
docker compose up -d
docker compose ps
```

MySQL (`db/clientes`) ejecuta sus scripts cuando el volumen se crea por primera vez. SQL Server y MongoDB no: las tareas de una sola vez `proveedores-db-init`, `usuarios-db-init`, `ventas-db-init` y `productos-db-init` corren los scripts idempotentes de `db/proveedores`, `db/usuarios`, `db/ventas` y `db/productos` en cuanto cada base está sana (MongoDB, después de iniciar el *replica set*; ver abajo). En `docker compose ps -a` deben quedar «Exited (0)». Para volver a aplicarlos sobre una base existente:

```powershell
docker compose run --rm proveedores-db-init
docker compose run --rm usuarios-db-init
docker compose run --rm ventas-db-init
docker compose run --rm productos-db-init
```

### MongoDB como replica set (transacciones de la saga)

`productos-db` corre como *replica set* de un nodo (`rs0`), porque la saga descuenta el stock de todas las líneas, guarda el outbox y los mensajes procesados en **una sola transacción**. La tarea `productos-db-init` ejecuta `db/productos-init/iniciar-replica-set.js` (inicia `rs0` si hace falta y espera a que haya primario) y luego los scripts de `db/productos`. Todo es idempotente. La imagen de Mongo no puede correr `docker-entrypoint-initdb.d` con `--replSet`, porque todavía no hay primario: por eso la siembra pasó a esta tarea. El miembro se anuncia como `localhost:27017`, así que los microservicios que corren en el host usan:

```
mongodb://localhost:27017/libreria_productos?replicaSet=rs0
```

Desde otro contenedor hay que agregar `directConnection=true`. Comprobación:

```powershell
docker exec productos-db mongosh --quiet --eval 'rs.status().members.map(m => m.name + " " + m.stateStr)'
```

### RabbitMQ (*broker* de la saga)

`rabbitmq` usa la imagen `rabbitmq:3.13.7-management` con el usuario y la contraseña de `RABBITMQ_USUARIO` y `RABBITMQ_PASSWORD`.

- AMQP: `localhost:5672` (lo usan Ventas y Productos, sección `RabbitMQ` de su configuración; `run-all.ps1` les pasa las credenciales).
- Consola web: `http://localhost:15672`, con las mismas credenciales. Ahí se ven el exchange `saga.exchange`, las colas `ventas.queue`, `productos.queue` y `saga.dlq`, y los mensajes en tránsito. Los declaran los propios microservicios al arrancar (US-144).

```powershell
docker exec rabbitmq rabbitmq-diagnostics -q check_port_connectivity
```

## Keycloak (proveedor de identidad)

Keycloak corre en `http://localhost:8080`, realm `libreria`. Contrato completo: [`docs/contratos/keycloak.md`](docs/contratos/keycloak.md).

**Desde cero** (borra los datos de Keycloak, de las cinco bases y de RabbitMQ):

```powershell
docker compose down -v
docker compose up -d                 # BD + *-db-init + rabbitmq + keycloak + keycloak-configurar
docker compose ps -a                 # BD, rabbitmq y keycloak «healthy»; *-db-init y keycloak-configurar «Exited (0)»
docker compose logs keycloak-configurar
```

1. `keycloak` arranca en modo desarrollo e importa `keycloak/realm-libreria.json` (roles, los 4 clientes, audiencia `libreria-api`, claim `roles`, política de contraseñas, español, token de 60 minutos). La importación ocurre **solo si el realm no existe**; si cambia el JSON, hay que borrar el volumen (`docker compose down -v`).
2. `keycloak-configurar` corre una vez `keycloak/configurar.sh`: asigna los secretos de los clientes y crea `admin` y `vendedor` (con su `usuario_id` 1 y 2 de `docs/contratos/datos-semilla.md` desde US-172), con sus contraseñas de `.env`. Es idempotente. Para repetirlo, por ejemplo después de cambiar una contraseña en `.env`:

```powershell
docker compose run --rm keycloak-configurar
```

Variables necesarias en `.env`: `KC_BOOTSTRAP_ADMIN_*`, `KEYCLOAK_*_CLIENT_SECRET`, `KEYCLOAK_*_SEMILLA_PASSWORD` y `KEYCLOAK_HABILITAR_CLIENTE_PRUEBAS` (ver `.env.example`). La consola de administración (`http://localhost:8080/admin`) usa `KC_BOOTSTRAP_ADMIN_*`.

Secretos para los procesos .NET (los mismos valores de `.env`):

```powershell
dotnet user-secrets set "Keycloak:ClientSecret" "<KEYCLOAK_USUARIOS_ADMIN_CLIENT_SECRET>" --project src/Libreria.Servicio.Usuarios
dotnet user-secrets set "Keycloak:VerificacionClientSecret" "<KEYCLOAK_USUARIOS_VERIFICACION_CLIENT_SECRET>" --project src/Libreria.Servicio.Usuarios
```

Prueba de integración del adaptador de Keycloak (crea y borra un usuario temporal):

```powershell
$env:KEYCLOAK_PRUEBAS_INTEGRACION = "1"   # y $env:Keycloak__ClientSecret / $env:Keycloak__VerificacionClientSecret
dotnet test tests/Libreria.Servicio.Usuarios.Tests --filter "FullyQualifiedName~KeycloakIntegracion"
```

El Front inicia sesión con OpenID Connect contra Keycloak (US-125). Necesita el secreto de `libreria-front`:

```powershell
dotnet user-secrets set "Keycloak:ClientSecret" "<KEYCLOAK_FRONT_CLIENT_SECRET>" --project src/Libreria.Client
```

Usuarios de desarrollo: `admin` y `vendedor`, con las contraseñas de `KEYCLOAK_*_SEMILLA_PASSWORD` de su `.env`.

**Todas las API exigen token (US-126):** el gateway y los 6 MS validan el JWT de Keycloak (firma RS256, emisor, audiencia `libreria-api`, vencimiento) y aplican los roles. Sin token responden 401, y con un rol insuficiente, 403. Para probar en Swagger (`http://localhost:510x/swagger`), use el botón «Authorize» con un token de `libreria-pruebas` (`keycloak.md` §5). Ese cliente está apagado por defecto: ponga `KEYCLOAK_HABILITAR_CLIENTE_PRUEBAS=true` en `.env`, ejecute `docker compose run --rm keycloak-configurar` y vuelva a apagarlo al terminar. Evidencias: `docs/evidencias/US-126-seguridad-jwt.md`.

## Variables para ejecutar .NET localmente

`./run-all.ps1` lee el mismo `.env` y entrega a cada proceso solo lo suyo, sin imprimirlo:

| Proceso | Variables |
|---|---|
| Proveedores · Usuarios · Clientes · Productos · Ventas | `ConnectionStrings__<Servicio>Db`: se toma del `.env` si existe; si no, se arma con `*_DB_SA_PASSWORD` / `CLIENTES_DB_*` y los puertos de `docker-compose.yml` |
| Productos · Ventas | `RabbitMQ__Host` = `localhost`, `RabbitMQ__User` = `RABBITMQ_USUARIO`, `RabbitMQ__Password` = `RABBITMQ_PASSWORD` |
| Usuarios | `Keycloak__ClientSecret` = `KEYCLOAK_USUARIOS_ADMIN_CLIENT_SECRET`, `Keycloak__VerificacionClientSecret` = `KEYCLOAK_USUARIOS_VERIFICACION_CLIENT_SECRET`, y `BASE_URL`/`SMTP_*` si están definidos |
| Front | `Keycloak__ClientSecret` = `KEYCLOAK_FRONT_CLIENT_SECRET` |

Si se usa `dotnet run` a mano, esas mismas claves van en el entorno o en User Secrets. Ejemplo para Proveedores:

```powershell
dotnet user-secrets set "ConnectionStrings:ProveedoresDb" "Server=localhost,1433;Database=LibreriaProveedores;User Id=sa;Password=TU_CLAVE;TrustServerCertificate=True;" --project src/Libreria.Servicio.Proveedores
```

## Levantar la solución

Con las bases y RabbitMQ sanos y el `.env` completo:

```powershell
./run-all.ps1
```

El script compila y levanta Proveedores, Usuarios, Clientes, Productos, Ventas, Reportes, Gateway y Front. Para iniciar cada proceso manualmente, use una consola por comando:

```powershell
dotnet run --project src/Libreria.Servicio.Proveedores
dotnet run --project src/Libreria.Servicio.Usuarios
dotnet run --project src/Libreria.Servicio.Clientes
dotnet run --project src/Libreria.Servicio.Productos
dotnet run --project src/Libreria.Servicio.Ventas
dotnet run --project src/Libreria.Servicio.Reportes
dotnet run --project src/Libreria.Gateway
dotnet run --project src/Libreria.Client
```

## Restablecer los datos antes de la defensa

Las pruebas manuales cambian los datos (altas, bajas, contraseñas). Para empezar la defensa con las bases, RabbitMQ y Keycloak en su **estado semilla**:

```powershell
# 1. Detener los procesos .NET (Ctrl+C en ./run-all.ps1).
# 2. Borrar los volúmenes de las bases, RabbitMQ y Keycloak, y crearlos de nuevo.
docker compose down -v
docker compose up -d
# 3. Esperar (1 a 2 minutos) hasta ver las bases, rabbitmq y keycloak «healthy», y
#    proveedores-db-init, usuarios-db-init, ventas-db-init, productos-db-init y keycloak-configurar «Exited (0)».
docker compose ps -a
docker compose logs keycloak-configurar     # termina con «Listo: realm libreria configurado.»
# 4. Volver a levantar la solución.
./run-all.ps1
```

`down -v` **borra todo lo registrado**, incluidos los usuarios creados en Keycloak durante las pruebas. Las contraseñas de `admin` y `vendedor` vuelven a ser las de `.env`, y los secretos de los clientes de Keycloak también, así que los User Secrets de los procesos .NET siguen sirviendo. Las consultas siguientes leen las contraseñas dentro de cada contenedor y no las muestran:

```powershell
# Clientes: Universidad Mayor y María Fernanda Quispe Choque activos (1); Juan Carlos Pérez Rojas inactivo (0)
# desde la semilla, por eso FechaModificacion y UsuarioModificacionId quedan en NULL.
docker exec clientes-db sh -c 'mysql -uroot -p"$MYSQL_ROOT_PASSWORD" --default-character-set=utf8mb4 -t libreria_clientes -e "SELECT RazonSocial, Estado, FechaModificacion, UsuarioModificacionId FROM Cliente ORDER BY ClienteId;" 2>/dev/null'

# Proveedores: los 3 de docs/contratos/datos-semilla.md, activos y con su contacto principal.
docker exec proveedores-db sh -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -d LibreriaProveedores -W -Q "SET NOCOUNT ON; SELECT p.Nit, p.RazonSocial, p.Estado, c.Nombre AS Contacto FROM dbo.Proveedor p JOIN dbo.ContactoProveedor c ON c.ProveedorId = p.ProveedorId AND c.EsPrincipal = 1 ORDER BY p.ProveedorId;"'

# Usuarios: admin (Id 1) y vendedor (Id 2) «Activo»: es el Id que guarda toda la bitácora.
docker exec usuarios-db sh -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -d LibreriaUsuarios -W -Q "SET NOCOUNT ON; SELECT UsuarioId, NombreUsuario, Estado FROM dbo.Usuario ORDER BY UsuarioId;"'

# Ventas: 1 y 2 Completadas, 3 Anulada; creadas por el usuario 2 (vendedor) o 1 (admin).
docker exec ventas-db sh -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -d LibreriaVentas -W -Q "SET NOCOUNT ON; SELECT VentaId, ClienteId, Estado, Total, UsuarioCreacionId, UsuarioAnulacionId FROM dbo.Venta ORDER BY VentaId;"'

# Productos: 5 productos activos, 3 categorías y 3 marcas.
docker exec productos-db mongosh --quiet libreria_productos --eval 'printjson({productos: db.productos.countDocuments(), activos: db.productos.countDocuments({estado: true}), categorias: db.categorias.countDocuments(), marcas: db.marcas.countDocuments()})'

# Keycloak: solo admin y vendedor, habilitados y sin acciones pendientes.
docker exec keycloak sh -c '/opt/keycloak/bin/kcadm.sh config credentials --config /tmp/kcadm.config --server http://localhost:8080 --realm master --user "$KC_BOOTSTRAP_ADMIN_USERNAME" --password "$KC_BOOTSTRAP_ADMIN_PASSWORD" >/dev/null 2>&1 && /opt/keycloak/bin/kcadm.sh get users --config /tmp/kcadm.config -r libreria --fields username,enabled,id,requiredActions; rm -f /tmp/kcadm.config'
```

Por último, iniciar sesión en `http://localhost:5000` con `admin` y con `vendedor`. Si el navegador guardó la sesión anterior, cerrarla o usar una ventana de incógnito.

## Demostración de la saga

Guion de escenarios (venta correcta, rechazo, anulación, duplicado, RabbitMQ caído, Productos caído, doble clic): [`docs/pruebas/saga_escenarios.md`](docs/pruebas/saga_escenarios.md). Para ver la saga de una venta en una pantalla (venta, historial, outbox, stock, movimientos y colas):

```powershell
./scripts/saga/estado-saga.ps1 -VentaId 1
```

## Pruebas

```powershell
dotnet build LibreriaSystem.slnx
dotnet test LibreriaSystem.slnx --no-build
```

## Diseño de Proveedores

- `Proveedor` es la raíz del agregado y ofrece el CRUD requerido.
- `ContactoProveedor` es una tabla dependiente en tercera forma normal; evita repetir datos de contacto en `Proveedor`.
- `IProveedorService` es el puerto primario y `IProveedorRepository` el puerto secundario.
- `ProveedorService` coordina las reglas y actúa como fachada de aplicación.
- `CrudRepositoryFactory<T>` y `ProveedorRepositoryFactory` son creadores abstractos; `SqlProveedorRepositoryFactory` es el creador concreto del Factory Method.
- `ProveedorRepository` ejecuta las escrituras de proveedor y contacto dentro de una transacción local.
- Las validaciones esperadas usan `Result`; las excepciones se reservan para fallas inesperadas.

Contratos detallados: [`docs/contratos/README.md`](docs/contratos/README.md).
