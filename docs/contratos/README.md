# Contratos vigentes

Contratos del sprint final (Microservicios + Sagas). Plan: `docs/planning_sagas.md`. Cuando una parte todavía no está en `develop`, el archivo dice desde qué historia es vigente: se programa contra el contrato.

| Archivo | Contenido |
|---|---|
| `urls-y-rutas.md` | Puertos, bases y rutas YARP |
| `rest-por-servicio.md` | Endpoints por microservicio (con Ventas, Reportes y los de Productos para la venta), JSON de ejemplo y permisos |
| `eventos.md` | Saga coreografiada: exchange, colas, *routing keys*, forma de los eventos, estados, Outbox, idempotencia, bitácora y diagramas de secuencia |
| `front.md` | Adaptadores (`I*Api`) del Front, rutas propias del Front y menús |
| `datos-semilla.md` | Ids puros fijos de la semilla de cada microservicio |
| `rest-errores-result.md` | Convenciones de errores y `Result` |
| `result.md` | Patrón Result: forma, cuándo usarlo y migración (US-139) |
| `keycloak.md` | Keycloak y JWT: realm, clientes, claims (incluido `usuario_id`), configuración .NET, token de prueba y puerto `IProveedorIdentidad` |
| `usuario-actual.md` | Bitácora: usuario actual desde el token o desde el evento, y su Id puro |

Los cambios de contrato se comunican al equipo antes de integrar el PR.
