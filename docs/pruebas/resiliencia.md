# Guion de pruebas — Resiliencia HTTP (US-160: Circuit Breaker, Timeout y Retry)

> Guía práctica para verificar en vivo la resiliencia HTTP implementada con `Microsoft.Extensions.Http.Resilience` en `Libreria.Client` (Front → Gateway), `Libreria.Servicio.Ventas` (→ Clientes/Productos) y `Libreria.Servicio.Reportes` (→ Ventas/Clientes/Productos).
> Referencia: `docs/planning_sagas.md` §9 (US-160) y `docs/contratos/rest-errores-result.md`.

---

## 0. Configuración activa (`ResilienciaHttp` en `appsettings.json`)

| Parámetro | Valor por defecto | Comportamiento |
|---|---|---|
| `TimeoutPorIntentoSegundos` | `5` | Cada intento HTTP se cancela si excede 5 s (`TimeoutRejectedException`). |
| `TimeoutTotalSegundos` | `15` | Límite total sumando intento inicial y reintentos. |
| `MaxReintentos` | `2` | Hasta 2 reintentos con espera exponencial (`400 ms` base) y *jitter*, **solo en `GET`, `HEAD` y `OPTIONS`**. Nunca reintenta `POST`, `PUT`, `PATCH` ni `DELETE`. |
| `ProporcionFallas` | `0.5` | Abre el circuito si ≥ 50 % de las peticiones fallan por error transitorio (`5xx`, `408`, `429`, red o timeout). |
| `MinimoPeticiones` | `3` | Mínimo de intentos evaluados en la ventana antes de abrir el circuito. |
| `VentanaMuestreoSegundos` | `30` | Ventana deslizante de muestreo de fallas. |
| `DuracionCircuitoAbiertoSegundos` | `15` | Tiempo en estado **Abierto** antes de pasar a **Semiabierto** para probar recuperación. |

> En `Libreria.Client`, el pipeline se particiona por microservicio destino (`productos`, `clientes`, `proveedores`, `usuarios`, `ventas`, `reportes`) para que la caída de un servicio **no** abra el circuito de los demás ni cierre la sesión del usuario (`/api/usuarios/{id}/sesion-activa`).

---

## 1. Preparación

1. Levantar contenedores:
   ```bash
   docker compose up -d
   docker compose ps -a
   ```
2. Iniciar los 8 procesos con `./run-all.ps1` (o iniciar por separado Front `:5000`, Gateway `:5080`, Usuarios `:5102`, Clientes `:5103` y Productos `:5104` para poder detener y levantar Productos desde su consola).
3. Abrir `http://localhost:5000` e iniciar sesión con `admin`.
4. Mantener visible la consola de logs de `Libreria.Client` (`:5000`).

---

## E1. Reintentos y apertura del Circuit Breaker al detener Productos

1. Navegar a **Productos** (`http://localhost:5000/Productos`) y comprobar que el listado carga normalmente.
2. Detener únicamente el proceso `Libreria.Servicio.Productos` (`Ctrl+C` en su terminal).
3. Recargar `http://localhost:5000/Productos` (1.ª petición).
4. Volver a abrir `http://localhost:5000/Productos` inmediatamente (2.ª petición mientras el circuito sigue abierto).

**Resultado esperado:**
- En la 1.ª recarga, el log de `Libreria.Client` muestra los 2 reintentos exponenciales (`Reintento 1 para el servicio productos...`, `Reintento 2 para el servicio productos...`) y al completarse el umbral de 3 fallos aparece:
  `Circuito HTTP ABIERTO para el servicio productos durante 15 s.`
- El navegador redirige a `/ServicioNoDisponible?servicio=Productos` mostrando un mensaje amigable en español, **sin excepciones ni páginas 500**.
- En la 2.ª recarga (dentro de los 15 s), la respuesta es inmediata (fail-fast por `BrokenCircuitException`, sin esperar al gateway ni generar reintentos adicionales) y vuelve a mostrar `/ServicioNoDisponible?servicio=Productos`.

**Qué mostrar en la defensa:** consola de logs de `Libreria.Client` con `Reintento 1`, `Reintento 2`, `Circuito HTTP ABIERTO` y la pantalla amigable `/ServicioNoDisponible`.

---

## E2. Aislamiento del circuito (otros módulos y sesión siguen funcionando)

1. Inmediatamente después de E1 (con el circuito de `productos` aún **Abierto**), navegar a **Clientes** (`http://localhost:5000/Clientes`) y a **Proveedores** (`http://localhost:5000/Proveedores`).

**Resultado esperado:**
- La sesión del usuario **no** se cierra (`/api/usuarios/{id}/sesion-activa` usa su propio circuito `"usuarios"`).
- **Clientes** y **Proveedores** cargan normalmente con `200 OK`, demostrando aislamiento por microservicio.

---

## E3. Recuperación automática (Semiabierto → Cerrado)

1. Volver a iniciar `Libreria.Servicio.Productos`:
   ```bash
   dotnet run --project src/Libreria.Servicio.Productos
   ```
2. Esperar que pasen los **15 segundos** de `DuracionCircuitoAbiertoSegundos`.
3. Navegar nuevamente a `http://localhost:5000/Productos`.

**Resultado esperado:**
- El log de `Libreria.Client` registra:
  - `Circuito HTTP SEMIABIERTO para el servicio productos; verificando recuperación.`
  - `Circuito HTTP CERRADO para el servicio productos; operación normal restaurada.`
- El listado de **Productos** vuelve a mostrarse normalmente sin reiniciar el Front ni el Gateway.

---

## E4. Las escrituras (`POST`/`PUT`/`PATCH`/`DELETE`) nunca se reintentan

1. Con `Libreria.Servicio.Clientes` detenido (o simulando 503), intentar registrar un nuevo cliente desde `http://localhost:5000/Clientes/Create`.

**Resultado esperado:**
- En el log de `Libreria.Client` **no** aparece ningún `Reintento` para el `POST /api/clientes` (se ejecuta exactamente 1 intento para evitar duplicar registros).
- El formulario permanece abierto mostrando el mensaje amigable en español:
  `El servicio de Clientes no está disponible en este momento. Intente nuevamente en unos minutos.`

---

## E5. Verificación automatizada en los tres proyectos

```bash
dotnet test tests/Libreria.Client.Tests/Libreria.Client.Tests.csproj --filter "FullyQualifiedName~Resiliencia|FullyQualifiedName~ApiClientBaseTests"
dotnet test tests/Libreria.Servicio.Ventas.Tests/Libreria.Servicio.Ventas.Tests.csproj --filter "FullyQualifiedName~Resiliencia"
dotnet test tests/Libreria.Servicio.Reportes.Tests/Libreria.Servicio.Reportes.Tests.csproj --filter "FullyQualifiedName~Resiliencia"
```

**Resultado esperado:** 100 % en verde, verificando retry solo en `GET`, no-retry en `POST`/`PUT`/`PATCH`/`DELETE`, no-apertura en `400/401/403/404/409`, timeout por intento, apertura/semiapertura/cierre del circuito con logs y traducción a `503 ProblemDetails` / `ServicioNoDisponibleException`.

---

## Registro de ejecuciones

| Fecha | Responsable | E1 | E2 | E3 | E4 | E5 | Observaciones |
|---|---|---|---|---|---|---|---|
| _Pendiente_ | Mateo | — | — | — | — | — | Ejecutar con contenedores y los 8 procesos levantados |
