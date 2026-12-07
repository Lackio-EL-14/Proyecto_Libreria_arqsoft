# Datos semilla con identificadores fijos

Los scripts `db/<servicio>/*` son **idempotentes** (se pueden correr de nuevo sin duplicar nada) y cada microservicio usa su **Id puro** con valores fijos, los mismos que figuran aquí (bug del docente: ningún identificador público adicional, solo el Id de cada MS). Así las referencias entre microservicios (sin FK) apuntan a registros reales desde el primer `docker compose up -d`.

Vigencia: Ventas desde US-142; Usuarios y Keycloak desde US-172; Clientes desde US-173; Proveedores desde US-174; Productos desde US-175. Hasta entonces, la semilla de cada MS todavía tiene la forma anterior: se programa contra **esta** tabla.

Cómo se fijan:
- **Relacionales** (SQL Server y MySQL): `SET IDENTITY_INSERT … ON` o valores explícitos en la columna autoincremental.
- **MongoDB:** `_id: ObjectId('…')` explícito.

## Usuarios (`LibreriaUsuarios`) y Keycloak

| `Id` (= `usuario_id` en el token) | Usuario | Nombre | Rol |
|---|---|---|---|
| `1` | `admin` | Administrador Sistema | Administrador |
| `2` | `vendedor` | Vendedor Mostrador | Vendedor |

En Keycloak los crea `keycloak/configurar.sh` desde `keycloak/usuarios-semilla.json`, con el atributo **`usuario_id`** igual a su `Id` en el MS Usuarios: ese valor llega en el claim `usuario_id` del token y es el que se guarda en toda la bitácora. Su `sub` de Keycloak (`KeycloakId` en la BD) es un detalle interno de Keycloak y no se usa para auditar. Las contraseñas de desarrollo vienen de `.env` y no se documentan.

## Clientes (`libreria_clientes`)

| `Id` | CI/NIT | Razón social | Estado |
|---|---|---|---|
| `1` | `9999999` | Universidad Mayor | Activo |
| `2` | `4567890` | María Fernanda Quispe Choque | Activo |
| `3` | `1234567` | Juan Carlos Pérez Rojas | Inactivo |

## Proveedores (`LibreriaProveedores`)

| `Id` | NIT | Razón social | Contacto principal (`ContactoProveedor.Id`) |
|---|---|---|---|
| `1` | `1020304050` | Distribuidora Escolar Andina | Ana Pérez (`1`) |
| `2` | `2040608011` | Editorial del Sur S.R.L. | Carlos Suárez (`2`) |
| `3` | `3050709012` | Importadora Técnica Nacional | Lucía Rojas (`3`) |

Cada contacto se guarda en `ContactoProveedor`, ligado por `ProveedorId`; no se duplica dentro de la tabla principal.

## Productos (`libreria_productos`)

El `_id` es un `ObjectId` que viaja como `string` de 24 caracteres hexadecimales en minúscula.

**Categorías**

| `_id` | Código | Nombre |
|---|---|---|
| `6750ca000000000000000001` | CAT-001 | Material escolar |
| `6750ca000000000000000002` | CAT-002 | Libros de texto |
| `6750ca000000000000000003` | CAT-003 | Arte y manualidades |

**Marcas**

| `_id` | Nombre |
|---|---|
| `6750b0000000000000000001` | Faber-Castell |
| `6750b0000000000000000002` | Editorial Santillana |
| `6750b0000000000000000003` | Acrilex |

**Productos**

| `_id` | Nombre | Categoría | Marca | Stock | Precio | Costo |
|---|---|---|---|---:|---:|---:|
| `6750d0000000000000000001` | Cuaderno Espiral 100 hojas | Material escolar | Faber-Castell | 150 | 15,00 | 10,00 |
| `6750d0000000000000000002` | Caja Bolígrafos Azules x12 | Material escolar | Faber-Castell | 80 | 25,00 | 18,00 |
| `6750d0000000000000000003` | Libro Matemáticas 5to Sec | Libros de texto | Editorial Santillana | 40 | 120,00 | 90,00 |
| `6750d0000000000000000004` | Historia Universal 2026 | Libros de texto | Editorial Santillana | 25 | 180,00 | 130,00 |
| `6750d0000000000000000005` | Calculadora Científica | Material escolar | Faber-Castell | 30 | 85,00 | 60,00 |

## Ventas (`LibreriaVentas`, `db/ventas/50_datos_semilla.sql`)

| `Id` | Cliente | Vendedor (`UsuarioCreacionId`) | Líneas (`ProductoId` × cantidad) | Total | Estado |
|---|---|---|---|---:|---|
| `1` | `1` Universidad Mayor | `2` vendedor (VM) | `…0001` × 10 · `…0003` × 2 | 390,00 | Completada |
| `2` | `2` María Fernanda Quispe Choque | `1` admin (AS) | `…0002` × 3 · `…0005` × 1 | 160,00 | Completada |
| `3` | `1` Universidad Mayor | `2` vendedor (VM) | `…0004` × 1 | 180,00 | Anulada por `1` admin: «Pedido duplicado por error del cliente.» |

Cada venta tiene su historial completo en `HistorialEstadoVenta`. El stock semilla de Productos **no** descuenta estas ventas: son datos de ejemplo para el listado y los reportes. Las ventas nuevas sí descuentan stock por la saga.

## Identificadores que sí son GUID

Solo los que no identifican entidades: `messageId` de cada evento (idempotencia del consumidor) y `solicitudId` de `POST api/ventas` (idempotencia del registro). Las ventas semilla usan `5a000000-…-00000000000N` como `SolicitudId` y `6b000000-…` como `MessageId` en su historial.
