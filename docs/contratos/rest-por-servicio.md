# REST por microservicio

Todas las rutas del Front pasan por el gateway, `http://localhost:5080`. Todo `api/*` exige el JWT de Keycloak con el claim `usuario_id` (`keycloak.md`); `GET /salud` es anónimo en cada microservicio.

**Identificadores (bug del docente, sprint final):** cada microservicio expone y recibe su **Id puro**. En los relacionales es `int` (ruta `{id:int}`); en Productos es el `_id` de Mongo como `string` de 24 caracteres hexadecimales en minúscula (ruta `{id}`, validado: un formato inválido responde **400** con `Result`, nunca una excepción). Los DTO exponen `id` y la auditoría (`usuarioCreacionId`, `usuarioModificacionId`, `usuarioAnulacionId`) es el `int` del MS Usuarios. No hay ningún otro identificador público.

La columna «Vigente desde» indica la historia que deja el endpoint así; antes de esa historia, el código de `develop` todavía usa la forma anterior. Se programa **contra este contrato**.

## Clientes (MS Clientes, MySQL) · vigente desde US-173

| Método y ruta | Roles | Respuesta |
|---|---|---|
| `GET api/clientes?busqueda=&estado=&orden=&descendente=` | Administrador, Vendedor | 200 `[ClienteDetalle]`. `busqueda` busca en CI/NIT, razón social y correo: es el **buscador de clientes de la venta** |
| `GET api/clientes/{id:int}` | Administrador, Vendedor | 200 · 404 |
| `POST api/clientes` | Administrador, Vendedor | 201 con `Location` y el cliente · 400 · 409 (CI/NIT repetido). Es el **alta rápida** de la venta |
| `PUT api/clientes/{id:int}` | Administrador, Vendedor | 204 · 400 · 404 · 409 |
| `PATCH api/clientes/{id:int}/estado` | Administrador | 204 · 404 |

`ClienteDetalle`: `{ "id": 1, "ciNit": "9999999", "razonSocial": "Universidad Mayor", "correo": "compras@um.edu.bo", "estado": true, "fechaCreacion": "…", "usuarioCreacionId": 1, "fechaModificacion": null, "usuarioModificacionId": null }`.

## Proveedores (MS Proveedores, SQL Server) · vigente desde US-174

| Método y ruta | Roles |
|---|---|
| `GET api/proveedores?busqueda=&estado=&orden=&descendente=` | Administrador |
| `GET api/proveedores/{id:int}` | Administrador |
| `POST api/proveedores` | Administrador |
| `PUT api/proveedores/{id:int}` | Administrador |
| `PATCH api/proveedores/{id:int}/estado` | Administrador |

El cuerpo de alta y edición contiene `nit`, `razonSocial`, datos comerciales y el contacto principal (`ContactoProveedor`, tabla en 3FN con su propio `id` `int`). NIT duplicado → 409; errores de campo → 400; Id inexistente → 404. La baja es lógica.

## Productos (MS Productos, MongoDB) · vigente desde US-175 (Id puro) y US-155 (endpoints de venta)

| Método y ruta | Roles | Notas |
|---|---|---|
| `GET api/productos?busqueda=&categoriaId=&marcaId=&estado=&orden=&descendente=` | Administrador | `orden` = `nombre`, `categoria`, `marca`, `perecedero`, `estado`, `stock`, `precio` o `costo` |
| `GET api/productos/formulario` · `GET api/productos/{id}` · `GET api/productos/{id}/edicion` | Administrador | |
| `POST api/productos` · `PUT api/productos/{id}` · `PATCH api/productos/{id}/baja` · `PATCH api/productos/{id}/estado` | Administrador | CRUD de la entrega anterior |
| `GET api/categorias` · `GET api/categorias/ubicaciones` · `GET api/categorias/{id}` · `POST` · `PUT {id}` · `PATCH {id}/estado` | Administrador | Catálogo |
| `GET api/marcas` · `GET api/marcas/paises` · `GET api/marcas/{id}` · `POST` · `PUT {id}` · `PATCH {id}/estado` | Administrador | Catálogo |
| `GET api/historico/{productoId}` | Administrador | Histórico de costos |
| **`GET api/productos/buscar?termino=`** | **Administrador, Vendedor** | Buscador de productos de la venta: solo **activos con stock**, por nombre |
| **`GET api/productos/para-venta?ids=`** | **Administrador, Vendedor** | Datos vigentes de varios productos (Ventas los copia al registrar) |

Las referencias embebidas del producto pasan a `categoria.id` y `marca.id` (`string` de 24).

`GET api/productos/buscar?termino=cuaderno` → 200:

```json
[
  { "id": "6750d0000000000000000001", "nombre": "Cuaderno Espiral 100 hojas", "descripcionEspecifica": "Cuadriculado",
    "precioVenta": 15.00, "stock": 150 }
]
```

`GET api/productos/para-venta?ids=6750d0000000000000000001,6750d0000000000000000003` → 200 (un elemento por Id encontrado; los que no existen no vienen, y Ventas lo trata como error de validación):

```json
[
  { "id": "6750d0000000000000000001", "nombre": "Cuaderno Espiral 100 hojas", "precioVenta": 15.00,
    "costoAdquisicion": 10.00, "stock": 150, "estado": true },
  { "id": "6750d0000000000000000003", "nombre": "Libro Matemáticas 5to Sec", "precioVenta": 120.00,
    "costoAdquisicion": 90.00, "stock": 40, "estado": true }
]
```

El stock **no** se descuenta por REST: lo hace la saga (`eventos.md`).

## Usuarios (MS Usuarios, SQL Server + Keycloak) · vigente desde US-172

| Método y ruta | Roles | Notas |
|---|---|---|
| `GET api/usuarios` | Administrador | Sin contraseñas; cada fila con su `id` |
| `POST api/usuarios` | Administrador | Alta con nombre de usuario generado y contraseña temporal por correo |
| `GET api/usuarios/roles` | Administrador | |
| `DELETE api/usuarios/{id:int}` | Administrador | Baja lógica (también deshabilita en Keycloak) |
| `GET api/usuarios/{id:int}/sesion-activa` | Autenticado | El Front la consulta con el `usuario_id` del token |
| `GET api/usuarios/nombres?ids=1,2` | Autenticado | `{ "1": "Administrador Sistema", "2": "Vendedor Mostrador" }`: lo usa la bitácora del Front para mostrar nombres en lugar de Ids |
| `PUT api/usuarios/contrasena` | Autenticado | Verifica la actual y fija la nueva en Keycloak (204 · 400 con el mensaje · 403) |

El login lo hace Keycloak; no hay `api/auth`. `nombres-publicos` desaparece en US-172 (quedaba solo por los GUID).

## Ventas (MS Ventas, SQL Server) · vigente desde US-149 a US-152

| Método y ruta | Roles | Respuesta |
|---|---|---|
| `POST api/ventas` | Administrador, Vendedor | **202** `{ "id": 4, "estado": "Pendiente" }` · 400 · 503 (Clientes o Productos caídos). Idempotente por `solicitudId`: repetir el mismo devuelve la misma venta |
| `GET api/ventas/{id:int}/estado` | Administrador, Vendedor | 200 `{ "id": 4, "estado": "Completada", "motivo": null }` · 404 |
| `GET api/ventas?desde=&hasta=&estado=&orden=&descendente=` | Administrador, Vendedor | 200 `[VentaResumen]`. Fechas `yyyy-MM-dd`; `orden` = `Fecha` (por defecto), `Total` o `Cliente`; `descendente` por defecto `true` |
| `GET api/ventas/{id:int}` | Administrador, Vendedor | 200 `VentaDetalle` · 404. `ganancia` solo para Administrador (`null` para el Vendedor) |
| `POST api/ventas/{id:int}/anular` | **Administrador** | **202** `{ "id": 1, "estado": "Anulando" }` · 400 (motivo de 10 a 250) · 404 · 409 (no está Completada) |
| `GET api/ventas/{id:int}/comprobante-datos` | Administrador, Vendedor | 200 datos del comprobante para Reportes · 404 · 409 (no está Completada ni Anulada) |

`POST api/ventas` (cuerpo):

```json
{
  "solicitudId": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "clienteId": 1,
  "lineas": [
    { "productoId": "6750d0000000000000000001", "cantidad": 10 },
    { "productoId": "6750d0000000000000000003", "cantidad": 2 }
  ]
}
```

El total, los precios, los costos y las iniciales del vendedor los calcula y copia el backend; el Front no los envía.

`VentaResumen` (una fila por venta, solo datos generales):

```json
{ "id": 1, "fechaCreacion": "2026-11-25T14:00:00Z", "clienteId": 1, "clienteCiNit": "9999999",
  "clienteRazonSocial": "Universidad Mayor", "total": 390.00, "estado": "Completada", "vendedorIniciales": "VM" }
```

`VentaDetalle` (modal de solo lectura):

```json
{
  "id": 3, "fechaCreacion": "2026-11-27T20:00:00Z", "clienteId": 1, "clienteCiNit": "9999999",
  "clienteRazonSocial": "Universidad Mayor", "total": 180.00, "estado": "Anulada", "vendedorIniciales": "VM",
  "motivoRechazo": null, "fechaAnulacion": "2026-11-28T13:00:04Z",
  "motivoAnulacion": "Pedido duplicado por error del cliente.", "usuarioAnulacionId": 1,
  "usuarioCreacionId": 2, "fechaModificacion": "2026-11-28T13:00:04Z", "usuarioModificacionId": 1,
  "ganancia": 50.00,
  "lineas": [
    { "id": 5, "productoId": "6750d0000000000000000004", "productoNombre": "Historia Universal 2026",
      "cantidad": 1, "precioUnitario": 180.00, "importe": 180.00, "ganancia": 50.00 }
  ],
  "historial": [
    { "estadoAnterior": null, "estadoNuevo": "Pendiente", "motivo": null, "usuarioId": 2, "fecha": "2026-11-27T20:00:00Z" },
    { "estadoAnterior": "Pendiente", "estadoNuevo": "Completada", "motivo": null, "usuarioId": 2, "fecha": "2026-11-27T20:00:02Z" },
    { "estadoAnterior": "Completada", "estadoNuevo": "Anulando", "motivo": "Pedido duplicado por error del cliente.", "usuarioId": 1, "fecha": "2026-11-28T13:00:00Z" },
    { "estadoAnterior": "Anulando", "estadoNuevo": "Anulada", "motivo": null, "usuarioId": 1, "fecha": "2026-11-28T13:00:04Z" }
  ]
}
```

`POST api/ventas/{id}/anular` (cuerpo): `{ "motivo": "Pedido duplicado por error del cliente." }`.

`GET api/ventas/{id}/comprobante-datos`:

```json
{
  "id": 1, "fecha": "2026-11-25T14:00:00Z", "clienteCiNit": "9999999", "clienteRazonSocial": "Universidad Mayor",
  "vendedorIniciales": "VM", "estado": "Completada", "total": 390.00,
  "lineas": [
    { "cantidad": 10, "descripcion": "Cuaderno Espiral 100 hojas", "precioUnitario": 15.00, "importe": 150.00 },
    { "cantidad": 2, "descripcion": "Libro Matemáticas 5to Sec", "precioUnitario": 120.00, "importe": 240.00 }
  ]
}
```

Nunca trae el nombre completo del vendedor (bug del docente): solo `vendedorIniciales`.

## Reportes (MS Reportes, sin BD propia) · vigente desde US-161 a US-164

Cada reporte responde **200 con el PDF** (`Content-Type: application/pdf`, `Content-Disposition` con el nombre del archivo). Plantilla común con logo y colores del proyecto, y pie «Reporte generado: usuario – fecha y hora».

| Método y ruta | Roles | Datos de |
|---|---|---|
| `GET api/reportes/comprobante/{ventaId:int}` | Administrador, Vendedor | Ventas (`comprobante-datos`). 404 si no existe · 409 si está Pendiente o Rechazada |
| `GET api/reportes/ventas-por-cliente?desde=&hasta=&orden=Monto\|Nombre&descendente=` | Administrador | Ventas + Clientes. Lista ordenada; no cuenta las anuladas ni las rechazadas |
| `GET api/reportes/ventas-por-categoria?desde=&hasta=` | Administrador | Ventas + Productos. Totales por categoría con gráfico (torta o barras) |

Fechas `yyyy-MM-dd` (ambas incluidas); `hasta` anterior a `desde` → 400. Un microservicio del que depende el reporte caído → 503.

## Front (páginas que reemplazan llamadas directas del navegador)

El navegador tiene la cookie de sesión, no el *bearer*: nunca llama al gateway. Estas rutas del Front llaman a `IVentasApi` e `IReportesApi`:

| Ruta del Front | Roles | Qué hace | Historia |
|---|---|---|---|
| `GET /Ventas/Registrar?handler=Estado&id=4` | Administrador, Vendedor | Devuelve `{ id, estado, motivo }` en JSON para el seguimiento de la saga (cada segundo, máximo ~20 s) | US-157 |
| `GET /Ventas/Comprobante/{id}` | Administrador, Vendedor | Pide el PDF a Reportes y lo devuelve con `File(...)`; se abre en otra pestaña al completarse la venta | US-157, US-162 |

## Permisos (resumen)

| Acción | Administrador | Vendedor |
|---|---|---|
| Registrar venta, listar ventas, ver detalle, comprobante | ✓ | ✓ |
| Ver ganancia en el detalle | ✓ | — |
| Anular venta | ✓ | — |
| Buscar productos para vender (`buscar`, `para-venta`) | ✓ | ✓ |
| Buscar y dar de alta clientes | ✓ | ✓ |
| CRUD de Productos, Proveedores y Usuarios | ✓ | — |
| Reportes 2 y 3 | ✓ | — |

Todos los microservicios exponen `GET /salud` directamente, sin token.
