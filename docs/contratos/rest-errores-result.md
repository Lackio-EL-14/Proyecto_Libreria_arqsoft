# REST, errores y `Result`

## Convenciones

- JSON en camelCase; rutas `api/<recurso>`; fechas ISO 8601 (UTC en las BD; filtros por día como `yyyy-MM-dd`); dinero `decimal`.
- Textos normalizados en el dominio (`Trim` y espacios internos reducidos) antes de validar (bug del docente, US-167).
- **Solo el Id puro de cada microservicio hacia afuera** (bug del docente): `int` en Clientes, Proveedores, Usuarios y Ventas; `_id` de Mongo como `string` de 24 caracteres hexadecimales en Productos. Las referencias entre MS son ese Id, sin FK. Solo son GUID `messageId` (eventos) y `solicitudId` (registro de venta).
- Un Id con formato inválido (por ejemplo, un `ObjectId` mal formado) responde **400** con `Result`, nunca una excepción.
- **Contrato estable:** los endpoints que hoy existen **conservan ruta y DTO**; solo cambia el servicio que los atiende (el gateway enruta). Ver [rest-por-servicio.md](rest-por-servicio.md).

## `Result` / `Result<T>`

Cada MS tiene su copia en `Domain/Result.cs`, con la forma del contrato 6.5 (`IsSuccess`, `IsError`, `Success`, `Error(mensaje)`, `Errors()`), más `Validacion`, `NoEncontrado` y `Conflicto` para distinguir 400, 404 y 409. Ventas y Reportes agregan `NoDisponible` (503) para cuando no responde un microservicio del que dependen. La guía de uso, con un ejemplo antes y después, está en [result.md](result.md).

Las validaciones de negocio devuelven `Result`; las excepciones quedan solo para errores inesperados.

## Traducción en el controlador

| Situación | HTTP | Cuerpo |
|---|---|---|
| `Validacion` / `Error(mensaje)` | **400** | `ValidationProblemDetails` |
| `NoEncontrado` | **404** | `ProblemDetails` |
| `Conflicto` | **409** | `ProblemDetails` |
| `NoDisponible` (Ventas, Reportes) o servicio dependiente caído | **503** | `ProblemDetails` |
| Inesperado | **500** | `ProblemDetails` |

## Lo que espera el Front

`ApiClientBase` (Front) lee las respuestas así:

- **Lecturas tipadas**: 404 → `null` · 502/503/504 o error de red → `ServicioNoDisponibleException` (página `ServicioNoDisponible`) · otro error → `HttpRequestException`.
- **Escrituras tipadas** (`ResultadoApi`): 2xx → correcto · 404 → `NoEncontrado` (o el `detail`/`mensaje` si viene) · 409 → mensaje (`detail` o `mensaje`) · 400 → errores por campo, sea `ValidationProblemDetails` (`errors`, la clave `Nombre` llega a la vista como `Input.Nombre`) o un diccionario plano `campo → mensaje`; si no, el mensaje. Sin conexión → mensaje «No se pudo conectar con el servicio de …». Nunca lanzan.
- **Llamadas genéricas** (`GetAsync`, `PostAsync`, …): 502/503/504 o error de red → `ServicioNoDisponibleException` (página `ServicioNoDisponible`); otro error → `ApiClientException` con `detail`/`title` y `errors` de `ProblemDetails`.
