# Front y adaptadores HTTP

El Front (Razor Pages, puerto 5000) conoce una única URL: `Servicios:Gateway:BaseUrl`. Cada API se consume con el **patrón Adapter**: una interfaz destino (la que usan las páginas) y su adaptador sobre `ApiClientBase` (US-140). Las páginas dependen **solo** de la interfaz.

| Módulo | Interfaz → Adaptador | Rutas del gateway | Carpeta |
|---|---|---|---|
| Clientes | `IClientesApi` → `ClientesApiAdapter` | `api/clientes` | `Adapters/Clientes/` |
| Proveedores | `IProveedoresApi` → `ProveedoresApiAdapter` | `api/proveedores` | `Adapters/Proveedores/` |
| Productos | `IProductosApi` → `ProductosApiAdapter` | `api/productos`, `api/categorias`, `api/marcas`, `api/historico` | `Adapters/Productos/` |
| Usuarios | `IUsuariosApi` → `UsuariosApiAdapter` | `api/usuarios` | `Adapters/Usuarios/` |
| Ventas | `IVentasApi` → `VentasApiAdapter` (US-142) | `api/ventas` | `Adapters/Ventas/` |
| Reportes | `IReportesApi` → `ReportesApiAdapter` (US-142) | `api/reportes` | `Adapters/Reportes/` |

Registro en `Program.cs` (`Adapters/DependencyInjection/ApiGateway.cs`):

```csharp
builder.Services
    .AddContextoUsuarioServicios()
    .AddApiGateway(builder.Configuration)   // HttpClient «ApiGateway»
    .AddModuloClientes()
    .AddModuloProveedores()
    .AddModuloProductos()
    .AddModuloUsuarios()
    .AddModuloVentas()
    .AddModuloReportes();
```

## Cómo responden los adaptadores (`ApiClientBase`)

- **Lecturas** (`LeerAsync`, `LeerOpcionalAsync`): 404 → `null`; 502/503/504, red o tiempo agotado → `ServicioNoDisponibleException` (página «Servicio no disponible», nunca una excepción en pantalla); otro error → `ApiClientException` con el mensaje en español.
- **Escrituras** (`EnviarPostAsync`, `EnviarPutAsync`, `EnviarPatchAsync`): devuelven `ResultadoApi` y **nunca lanzan**. 400 → errores por campo (la clave `Nombre` llega como `Input.Nombre`), 404 → no existe, 409 → mensaje, 403 → «No tiene permiso…», sin conexión → «El servicio de … no está disponible…».
- **`EnviarPostConRespuestaAsync`** (US-142): como una escritura, pero si sale bien (incluido **202**) devuelve también el cuerpo. Lo usa `IVentasApi.RegistrarVentaAsync` para leer el `id` de la venta «Pendiente».
- **`LeerArchivoAsync`** (US-142): GET de un archivo; devuelve `ArchivoApi` (bytes, nombre del `Content-Disposition` o uno por defecto, tipo). Lo usa `IReportesApi`.

Contratos de cada ruta y DTO: `rest-por-servicio.md`. DTO del Front: `DTOs/<Módulo>/`. Ids puros: `int` en Clientes, Proveedores, Usuarios y Ventas; `string` de 24 en Productos.

## El navegador nunca llama al gateway

La sesión del navegador es una cookie; el *bearer* lo agrega el servidor del Front (`BearerTokenDelegatingHandler`, US-125). Por eso el JavaScript y las pestañas nuevas llaman a **rutas del Front**, que a su vez usan los adaptadores:

| Ruta del Front | Usa | Para |
|---|---|---|
| `GET /Ventas/Registrar?handler=Estado&id=` | `IVentasApi.ObtenerEstadoAsync` | Seguimiento de la saga cada segundo (US-157) |
| `GET /Ventas/Comprobante/{id}` | `IReportesApi.ObtenerComprobanteAsync` | Abrir el PDF en otra pestaña al completarse la venta (US-157, US-162) |
| `GET /Reportes?handler=…` | `IReportesApi` | Descargar los reportes 2 y 3 (US-165) |

## Seguridad y menú

- Autorización por carpeta (`Program.cs`): `/Clientes` → `GestionClientes`; `/Ventas` → `GestionVentas` (Administrador o Vendedor); `/Reportes`, `/Productos`, `/Categorias`, `/Marcas`, `/Historico`, `/Proveedores` → `SoloAdministrador`. La anulación y la ganancia las restringe además el MS Ventas.
- `ClaimsKeycloak.ObtenerUsuarioId()` lee el claim `usuario_id` (Id del MS Usuarios).
- Menús como parciales independientes: `_MenuVentas`, `_MenuClientes`, `_MenuProveedores`, `_MenuInventario`, `_MenuReportes` y `_MenuUsuarios`. Cada enlace aparece solo si su página existe (`Url.Page(...)` no es `null`) y el rol lo permite.
- Confirmaciones con el modal compartido `_ConfirmModal` (`ConfirmModalModel`); su campo oculto se llama `id` por defecto. Nada de `alert()` ni `confirm()` nativos.
