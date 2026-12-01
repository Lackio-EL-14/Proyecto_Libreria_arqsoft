# URLs, puertos y rutas

| Proyecto | Puerto | Base propia |
|---|---:|---|
| Front | 5000 | — |
| Gateway YARP | 5080 | — |
| Proveedores | 5101 | SQL Server `LibreriaProveedores`, contenedor `proveedores-db`, host 1433 |
| Usuarios | 5102 | SQL Server `LibreriaUsuarios`, contenedor `usuarios-db`, host 1434 |
| Clientes | 5103 | MySQL `libreria_clientes`, contenedor `clientes-db`, host 3308 → contenedor 3306 |
| Productos | 5104 | MongoDB `libreria_productos` (*replica set* `rs0`), contenedor `productos-db`, host 27017 |
| Ventas | 5105 | SQL Server `LibreriaVentas`, contenedor `ventas-db`, host 1435 |
| Reportes | 5106 | — (consulta a Ventas, Clientes y Productos) |
| Keycloak | 8080 | Realm `libreria`, contenedor `keycloak` (ver `keycloak.md`) |
| RabbitMQ | 5672 (AMQP) · 15672 (consola web) | Contenedor `rabbitmq`, exchange `saga.exchange` (ver `eventos.md`) |

El Front envía todo a `http://localhost:5080`. YARP enruta (`yarp.g1.json` y `yarp.g2.json`):

| Ruta | Clúster | Destino |
|---|---|---|
| `/api/clientes/{**resto}` | `clientes` | 5103 |
| `/api/proveedores/{**resto}` | `proveedores` | 5101 |
| `/api/productos/{**resto}` | `productos` | 5104 |
| `/api/categorias/{**resto}` | `productos` | 5104 |
| `/api/marcas/{**resto}` | `productos` | 5104 |
| `/api/historico/{**resto}` | `productos` | 5104 |
| `/api/ventas/{**resto}` | `ventas` | 5105 |
| `/api/reportes/{**resto}` | `reportes` | 5106 |
| `/api/usuarios/{**resto}` | `usuarios` | 5102 |

Todas las rutas `/api/*` exigen un JWT de Keycloak válido, tanto en el gateway como en cada MS (US-126); `/salud` es anónima. Un MS caído responde **503** con `ProblemDetails` desde el gateway.

No hay ruta de login: el Front inicia sesión directamente con Keycloak (`keycloak.md`); `/api/auth` responde 404.

Llamadas entre microservicios (REST, con la resiliencia de US-160 y reenviando el `Authorization`): Ventas → Clientes y Productos; Reportes → Ventas, Clientes y Productos. Van directo a cada MS (`Servicios:<Nombre>` en su `appsettings.json`), no por el gateway. La comunicación de la saga entre Ventas y Productos es **solo por RabbitMQ**.

Cada servicio usa exclusivamente su cadena `ConnectionStrings__<Servicio>Db`. No existen conexiones directas entre sus bases ni FK entre bases.
