# Pruebas manuales en el navegador — 1.ª Instancia (Microservicios + Sagas)

Guion para comprobar **en vivo**, como lo verá el docente, que se cumple cada punto de la rúbrica (`docs/rubricas/ARQ 1ra Instancia.pdf`). **Todos** lo recorren completo en su propia máquina: la idea es que cada uno encuentre fallos distintos.

- Cada prueba tiene un código (`P-xx`), los pasos y el **resultado esperado**. Si lo que ves no coincide **exactamente** (texto, número, tilde, color, orden), es un fallo: anótalo en la tabla del final.
- Sigue el orden: los números esperados (stock, totales de los reportes) suponen que empezaste **desde cero** y que hiciste las pruebas anteriores tal cual.
- Ante la duda, anota. Es mejor un fallo repetido que uno perdido.
- Complementa (no reemplaza) `docs/pruebas/saga_escenarios.md` y `docs/pruebas/resiliencia.md`.

**Puntaje en juego:** UI 14 · Saga 10 · Select y detalle 7 · Anulación 7 · Reportes 17 · Bitácora 10 · Strategy 5 · SOLID y Clean Code 10 · Defensa 10 · Documento 10 · **Plus** (Outbox + Idempotencia; Circuit Breaker + Timeout + Retry). **Cada error ortográfico en la UI resta 1 punto.**

---

## 0. Preparación (obligatoria, desde cero)

1. `git checkout develop && git pull`.
2. Revisa tu `.env` contra `.env.example`: deben estar **todas** las variables (también `KEYCLOAK_ADMIN_SEMILLA_PASSWORD`, `KEYCLOAK_VENDEDOR_SEMILLA_PASSWORD` y `KEYCLOAK_HABILITAR_CLIENTE_PRUEBAS`). Las contraseñas de `admin` y `vendedor` son las de **tu** `.env`.
3. Desde la raíz:
   ```powershell
   docker compose down -v
   docker compose up -d
   docker compose ps -a      # BD, rabbitmq y keycloak «healthy»; *-init y keycloak-configurar «Exited (0)»
   ./run-all.ps1             # los 8 procesos en OK
   ```
4. Abre, en este orden:
   - **Ventana normal:** `http://localhost:5000`, inicia sesión con **vendedor**.
   - **Ventana de incógnito (o con otro navegador):** `http://localhost:5000`, inicia sesión con **admin**.
   - **Consola de RabbitMQ:** `http://localhost:15672` (`RABBITMQ_USUARIO` / `RABBITMQ_PASSWORD` de tu `.env`), pestaña **Queues**.
5. **Permite las ventanas emergentes** para `localhost:5000`: el comprobante se abre solo en otra pestaña.
6. Ten a mano la tabla de stock inicial:

| Producto | Id | Categoría | Stock | Precio | Costo |
|---|---|---|---:|---:|---:|
| Cuaderno Espiral 100 hojas | `…0001` | Material escolar | 150 | 15,00 | 10,00 |
| Caja Bolígrafos Azules x12 | `…0002` | Material escolar | 80 | 25,00 | 18,00 |
| Libro Matemáticas 5to Sec | `…0003` | Libros de texto | 40 | 120,00 | 90,00 |
| Historia Universal 2026 | `…0004` | Libros de texto | 25 | 180,00 | 130,00 |
| Calculadora Científica | `…0005` | Material escolar | 30 | 85,00 | 60,00 |

Clientes semilla: `9999999` Universidad Mayor (activo) · `4567890` María Fernanda Quispe Choque (activo) · `1234567` Juan Carlos Pérez Rojas (**inactivo**). Ventas semilla: N.º 1 (Completada, 390,00), N.º 2 (Completada, 160,00), N.º 3 (Anulada, 180,00).

- [ ] **P-00** Los 8 procesos arrancan sin errores y `run-all` los muestra en OK. En RabbitMQ, **Queues**: `productos.queue` y `ventas.queue` con **1 consumidor** cada una, y `saga.dlq` con 0 mensajes.

---

## 1. Sesión, menú y roles

- [ ] **P-01** Abrir `http://localhost:5000` sin sesión → redirige al inicio de sesión de Keycloak. Contraseña incorrecta → mensaje de error en español, sin pantalla técnica.
- [ ] **P-02** Con **vendedor**, el menú lateral muestra solo: Inicio · **Ventas** (Registrar venta, Ventas registradas) · **Comercial** (Clientes). **No** muestra Abastecimiento, Inventario, Reportes ni Administración.
- [ ] **P-03** Con **admin**, el menú muestra todo: Ventas · Comercial · Abastecimiento (Proveedores) · Inventario (Productos, Categorías, Marcas) · Reportes · Administración (Usuarios).
- [ ] **P-04** Con **vendedor**, escribir a mano en la barra de direcciones `/Reportes`, `/Usuarios`, `/Productos`, `/Proveedores`, `/Categorias` y `/Marcas` → página de **acceso denegado** en español, nunca un error 500 ni la página en blanco.
- [ ] **P-05** El encabezado muestra el usuario conectado, el botón de cambiar contraseña y el de cerrar sesión. Cerrar sesión → vuelve al inicio de sesión; el botón **Atrás** del navegador **no** muestra páginas privadas.

---

## 2. UI del proceso principal: Registrar venta (14 pts)

Con **vendedor**, menú **Ventas → Registrar venta**.

### 2.1 Buscador de clientes (parte de los 4 pts)
- [ ] **P-06** Sin escribir nada: el texto de ayuda dice «Escriba el CI/NIT para buscar un cliente.».
- [ ] **P-07** Buscar `9999999` → aparece **Universidad Mayor** con «CI/NIT: 9999999». Seleccionarlo → «Cliente seleccionado» lo muestra y aparece **Quitar selección**.
- [ ] **P-08** **Quitar selección** → vuelve a «Ningún cliente seleccionado.». Vuelve a seleccionar Universidad Mayor.
- [ ] **P-09** Buscar `1234567` (cliente **inactivo**) → **no** aparece (el buscador solo devuelve clientes activos). Si se intenta registrarlo con **+ Registrar cliente**, debe rechazarse por CI/NIT repetido, con un mensaje en español.

### 2.2 Llamar a otra UI si falta el registro (3 pts)
- [ ] **P-10** Buscar `5556667` → «No se encontraron clientes con ese CI/NIT.» y aparece el botón **+ Registrar cliente**.
- [ ] **P-11** Pulsar **+ Registrar cliente** → modal «Ingrese los datos del nuevo cliente» con CI/NIT, Razón social y Correo (opcional). Pulsar **Guardar cliente** con todo vacío → errores por campo en español y el modal **no** se cierra.
- [ ] **P-12** CI/NIT `9999999` (ya existe) → error de CI/NIT repetido, en español.
- [ ] **P-13** CI/NIT `5556667`, Razón social `  Papelería   La    Estrella  ` (con espacios de más **y un tabulador** en medio), sin correo → **Guardar cliente** → «Cliente registrado y seleccionado.»; el cliente queda seleccionado como **Papelería La Estrella** (espacios normalizados).
- [ ] **P-14** Desde la propia pantalla (sin recargar) **Quitar selección** y volver a seleccionar **Universidad Mayor** para la venta siguiente.

### 2.3 Buscador de productos (parte de los 4 pts)
- [ ] **P-15** Buscar `cua` → aparece **Cuaderno Espiral 100 hojas** con precio y «Stock: 150». Buscar `xyz` → «No se encontraron productos con ese nombre.».
- [ ] **P-16** Los productos inactivos o con stock 0 **no** se pueden agregar (no aparecen o el botón dice «Sin stock»).

### 2.4 Registros temporales: agregar, modificar, quitar (5 pts) y sumariado (1 pt)
- [ ] **P-17** Agregar **Cuaderno Espiral** y **Calculadora Científica** → el carrito muestra Producto, Precio unitario, Stock disponible, Cantidad, Subtotal y Acciones. Total **Bs. 100,00** (15 + 85).
- [ ] **P-18** Cambiar la cantidad del Cuaderno a `3` → subtotal **45,00**, total **Bs. 130,00**, al instante.
- [ ] **P-19** **Bug del docente (no debe volver):** en el Cuaderno escribe `151` (stock 150) → aparece el error «La cantidad de Cuaderno Espiral 100 hojas debe ser un entero entre 1 y 150.» (o equivalente), **Guardar venta se deshabilita** y el número **no** se recorta a `15`. Prueba también `0`, `-1`, vacío y `2.5`: siempre error, nunca un valor inventado.
- [ ] **P-20** Vuelve a poner `3` → el error desaparece y Guardar se habilita.
- [ ] **P-21** Pulsar **Agregar** otra vez sobre un producto que ya está → no duplica la fila (suma la cantidad o lo impide con mensaje).
- [ ] **P-22** Agregar **Caja Bolígrafos** y luego **Quitar** esa fila → desaparece y el total vuelve a **Bs. 130,00**.
- [ ] **P-23** Sin cliente seleccionado o con el carrito vacío, **Guardar venta** está deshabilitado o muestra «Seleccione un cliente y agregue productos antes de guardar la venta.».

### 2.5 Confirmación (1 pt) y seguimiento de la saga
- [ ] **P-24** **Guardar venta** → modal **Confirmar venta** (el modal propio, **no** un `alert`/`confirm` del navegador) con: Cliente (Universidad Mayor), Ítems (productos distintos) **2**, Unidades **4**, Total **Bs. 130,00**.
- [ ] **P-25** Cerrar o cancelar el modal → no se guarda nada (en Ventas registradas no aparece una venta nueva).
- [ ] **P-26** **Confirmar y guardar** → «Procesando venta…», y en 1 a 3 s: «Venta 4 completada correctamente.», el formulario se limpia y **se abre solo el comprobante PDF en otra pestaña** (Reporte 1, 1 pt). Hay además un enlace «Ver comprobante PDF».
- [ ] **P-27** Volver a buscar `cua` → stock del Cuaderno **147**; `calc` → Calculadora **29**.
- [ ] **P-28** Segunda venta: cliente **Papelería La Estrella** (buscar `5556667`), **1 × Libro Matemáticas** → total **Bs. 120,00** → confirmar → **Venta 5 completada** y se abre su comprobante. Stock del Libro: **39**.

### 2.6 Rechazo de la saga (todo o nada)
- [ ] **P-29** Con **vendedor**: cliente Universidad Mayor, **1 × Cuaderno** y **1 × Historia Universal**. **No confirmes todavía.**
- [ ] **P-30** Con **admin** (otra ventana): **Inventario → Productos** → Historia Universal 2026 → **dar de baja** (modal «Confirmar baja de producto»).
- [ ] **P-31** Con **vendedor**: confirmar la venta → la venta **6** termina **Rechazada** y la pantalla muestra el **motivo** en español, nombrando el producto. Las líneas se conservan para corregir. **No** se abre comprobante.
- [ ] **P-32** Buscar `cua` → el Cuaderno sigue en **147** (no se descontó nada: todo o nada).
- [ ] **P-33** Con **admin**: reactivar Historia Universal 2026 (modal «Confirmar reactivación de producto»).

---

## 3. Select con refresco y detalle en modal (7 pts)

Menú **Ventas → Ventas registradas**.

- [ ] **P-34** Una fila por venta (N.º 1 a 6) con N.º, fecha, cliente, total, **Vendedor (solo iniciales: VM o AS)** y **Estado** con etiqueta de color: 1, 2, 4 y 5 Completada · 3 Anulada · 6 Rechazada.
- [ ] **P-35** Las fechas están en **hora de Bolivia**: la venta 4 muestra la hora en que la hiciste, no 4 horas más.
- [ ] **P-36** Filtros: **Estado = Completada** → solo 1, 2, 4 y 5. **Fecha desde = Fecha hasta = hoy** → solo 4, 5 y 6. «Se muestran N ventas.» coincide con las filas. **Limpiar** → vuelven todas. Fecha hasta anterior a desde → mensaje de error en español.
- [ ] **P-37** Ordenar por las columnas (N.º, fecha, total, estado…), en los dos sentidos.
- [ ] **P-38** **Refresco:** deja la lista abierta con **admin**; en la otra ventana, con **vendedor**, registra una venta rápida (1 × Cuaderno a Universidad Mayor, venta **7**). La lista de admin la muestra **sin recargar a mano** (o al pulsar Actualizar) y pasa de **Pendiente** a **Completada** sola.
- [ ] **P-39** **Ver detalle** de la venta 4 (con admin) → modal **solo lectura** «Detalle de venta» con: Número, Estado, Fecha de registro, Vendedor, Cliente, CI / NIT, Total, **Ganancia total**; tabla «Productos incluidos» (Producto, Cantidad, Precio unitario, Importe, Ganancia); **Auditoría** (Registrado por **Vendedor Mostrador** con fecha); **Historial de estados** (`– → Pendiente` y `Pendiente → Completada`, con usuario).
- [ ] **P-40** Ganancia de la venta 4: Cuaderno 3 × (15 − 10) = 15,00 y Calculadora 1 × (85 − 60) = 25,00 → **Ganancia total 40,00**.
- [ ] **P-41** El mismo detalle con **vendedor** → **no** muestra la ganancia (ni total ni por línea).
- [ ] **P-42** Detalle de la venta 6 (Rechazada) → muestra el **motivo del rechazo** y el historial `Pendiente → Rechazada`.
- [ ] **P-43** Ningún campo del modal se puede editar; **Cerrar**, la **×** y la tecla Esc lo cierran.

---

## 4. Reporte 1: comprobante (7 pts)

Abre el comprobante de la venta 4: el que se abrió en P-26 o el botón **Comprobante** de su fila en Ventas registradas (con **vendedor** y con **admin**: los dos deben poder verlo).

- [ ] **P-44** **Línea gráfica (1 pt):** logo, «LIBRERÍA» en verde, título «Comprobante de venta» en azul, línea verde bajo el encabezado, cabecera de la tabla en azul.
- [ ] **P-45** **Datos generales (arriba):** «Venta N.º 4 · Fecha: dd/mm/2026 hh:mm» en **hora de Bolivia**, «Cliente: Universidad Mayor · CI/NIT: 9999999», «Vendedor: **VM** · Estado: Completada». **Nunca** el nombre completo del vendedor (bug del docente).
- [ ] **P-46** **Detalle:** Cant., Producto, Precio (Bs), Subtotal (Bs): `3 · Cuaderno Espiral 100 hojas · 15,00 · 45,00` y `1 · Calculadora Científica · 85,00 · 85,00`.
- [ ] **P-47** **Sumariado:** «Productos: 2 · Unidades: 4», «TOTAL: Bs **130,00**» (con coma decimal, igual que la tabla) y «Total en literal: ciento treinta 00/100 bolivianos».
- [ ] **P-48** **Pie:** «Reporte generado: vendedor – dd/mm/2026 hh:mm (UTC-04:00) · Página 1 de 1»: usuario que lo generó y fecha y hora de generación.
- [ ] **P-49** **Automático (1 pt):** ya comprobado en P-26 y P-28: se abrió solo al completarse la venta.
- [ ] **P-50** En Ventas registradas, el botón **Comprobante** aparece solo en ventas Completadas o Anuladas, **no** en la 6 (Rechazada). Escribir a mano `http://localhost:5000/Ventas/Comprobante/6` → mensaje amigable en español, no un PDF roto ni un error 500.
- [ ] **P-51** Revisa la **ortografía** de todo el PDF (tildes, «N.º», «Página», mayúsculas).

---

## 5. Anulación con saga (7 pts)

- [ ] **P-52** Con **vendedor**, en Ventas registradas, **no** aparece el botón **Anular** en ninguna venta.
- [ ] **P-53** Con **admin**: el botón **Anular** aparece **solo** en ventas **Completadas** (no en la 3 Anulada ni en la 6 Rechazada).
- [ ] **P-54** **Anular** la venta 4 → modal «Confirmar anulación de venta» con el campo «Motivo de anulación» y la advertencia de que queda registrado.
  - Motivo vacío o `corto` (menos de 10 caracteres) → error en español y no se anula.
  - Motivo de más de 250 caracteres → error o no deja escribir más.
- [ ] **P-55** Motivo `Cliente devolvió la mercadería.` → **Confirmar anulación** → la fila pasa a **Anulando** y luego a **Anulada** sola (refresco).
- [ ] **P-56** **Restauración:** con admin, en Productos: Cuaderno vuelve de **146** a **149** y la Calculadora de **29** a **30**. (Después de la venta 7 el Cuaderno estaba en 146; la venta 4 tenía 3 cuadernos.)
- [ ] **P-57** Detalle de la venta 4 → Estado Anulada, **motivo**, **anulado por Administrador Sistema** con fecha, e historial `Completada → Anulando` y `Anulando → Anulada` con el usuario **admin**.
- [ ] **P-58** La venta 4 ya **no** muestra el botón Anular (no se anula dos veces).
- [ ] **P-59** El botón **Comprobante** de la venta 4 (ya anulada) abre el PDF con «Estado: Anulada».

---

## 6. Reportes 2 y 3 (10 pts)

Con **admin**, menú **Reportes**. En ambos: **Desde = 01/11/2026**, **Hasta = hoy**.

Ventas que deben contar (solo Completadas): N.º 1 (390,00), N.º 2 (160,00), N.º 5 (120,00) y N.º 7 (15,00). **No** cuentan la 3 y la 4 (Anuladas) ni la 6 (Rechazada).

### Reporte 2: lista ordenada (Ventas + Clientes)
- [ ] **P-60** **Ordenar por monto, descendente** → **Descargar PDF**:

| Cliente | Monto total (Bs) |
|---|---:|
| Universidad Mayor | 405,00 |
| María Fernanda Quispe Choque | 160,00 |
| Papelería La Estrella | 120,00 |

  Al pie: «Clientes con ventas: 3» y «Total vendido: Bs 685,00».
- [ ] **P-61** Ordenar por **nombre** ascendente y descendente → el orden alfabético es correcto.
- [ ] **P-62** Mismo encabezado, colores, logo y pie «Reporte generado: admin – …» que el comprobante.
- [ ] **P-63** Validaciones: sin fechas → «Seleccione ambas fechas.»; Hasta anterior a Desde → «La fecha hasta debe ser igual o posterior a desde.». Un rango sin ventas (por ejemplo, 01/01/2026 – 31/01/2026) → PDF sin filas o mensaje claro, nunca un error 500.

### Reporte 3: sumariado con gráfico (Ventas + Productos)
- [ ] **P-64** **Descargar PDF**:

| Categoría | Total vendido (Bs) |
|---|---:|
| Libros de texto | 360,00 |
| Material escolar | 325,00 |

  Cálculo: venta 1 (10 cuadernos 150 + 2 libros 240), venta 2 (bolígrafos 75 + calculadora 85), venta 5 (libro 120), venta 7 (cuaderno 15). Material escolar = 150 + 75 + 85 + 15 = 325; Libros de texto = 240 + 120 = 360.
- [ ] **P-65** «Total vendido: Bs **685,00**», **igual** al total del reporte 2.
- [ ] **P-66** El **gráfico de barras** («Total vendido por categoría») está en los colores del proyecto (barras verdes) y sus alturas corresponden a la tabla.
- [ ] **P-67** Con **vendedor**, el reporte 3 (y el 2) no es accesible (ya visto en P-04).

---

## 7. Bitácora de las sagas y operaciones (10 pts)

La auditoría guarda siempre el **Id puro del usuario en el MS Usuarios** (admin = 1, vendedor = 2) y la UI muestra su **nombre**.

- [ ] **P-68** Ventas: en el detalle, «Registrado por» es quien registró, y en el **Historial de estados** cada transición tiene su usuario. Lo que hizo la **saga** (`Pendiente → Completada`, `Anulando → Anulada`) queda a nombre de **quien inició la operación**, no de un «sistema».
- [ ] **P-69** Productos (admin): **Detalle** del Cuaderno → la auditoría muestra la última modificación a nombre de **Administrador Sistema** (la restauración de la anulación). Detalle del **Libro Matemáticas** → última modificación por **Vendedor Mostrador** (el descuento de la venta 5, hecho por la saga).
- [ ] **P-70** Clientes: abrir **Editar** de Papelería La Estrella → «Creado por **Vendedor Mostrador**». Con admin, cambia el correo, guarda y vuelve a abrir → «Modificado por **Administrador Sistema**».
- [ ] **P-71** Proveedores (admin): edita un proveedor y su contacto, guarda → la auditoría muestra a Administrador Sistema y la fecha en hora de Bolivia.
- [ ] **P-72** Productos (admin): edita el **costo** de un producto → aparece en **Histórico de costos** con «Registrado por» = **nombre** del usuario (nunca un número ni un GUID).
- [ ] **P-73** Usuarios (admin): crea un usuario de prueba → el listado y la auditoría muestran que lo creó Administrador Sistema.
- [ ] **P-74** En ninguna pantalla aparece un **GUID** (`xxxxxxxx-xxxx-…`) como usuario ni como Id de una entidad; tampoco la palabra «PublicId».
- [ ] **P-75** *(Opcional, técnico)* `./scripts/saga/estado-saga.ps1 -VentaId 4` → historial con `UsuarioId` 2 y 1, outbox publicado y `movimientosStock` con tipo `Venta` (usuario 2) y `Anulacion` (usuario 1).

---

## 8. Saga técnica y PLUS de Outbox + Idempotencia

Ten la consola de RabbitMQ abierta en **Queues**.

- [ ] **P-76** Mientras registras una venta, el gráfico de mensajes de RabbitMQ muestra actividad y las colas vuelven a **0** mensajes listos (todo se confirmó).
- [ ] **P-77** **RabbitMQ caído (Outbox):** `docker compose stop rabbitmq`. Con **vendedor**, registra 1 × Bolígrafos a Universidad Mayor.
  - La UI responde enseguida y, a los ~20 s, dice que la solicitud se recibió y puede seguir pendiente (no se cae, no da error 500).
  - En Ventas registradas, la venta está **Pendiente**.
  - El resto de la aplicación (listados, clientes) sigue funcionando.
- [ ] **P-78** `docker compose start rabbitmq` → sin tocar nada, en unos segundos la venta pasa a **Completada** y el stock de Bolígrafos baja en 1. En la consola, `productos.queue` y `ventas.queue` vuelven a tener **1 consumidor** cada una. **Esta es la demo del plus de Outbox: debe funcionar siempre.**
- [ ] **P-79** **Productos caído (el mensaje espera):** detén **solo** el MS Productos (en Windows, cierra su ventana o usa Ctrl+C; en Linux/macOS, `pkill -f Libreria.Servicio.Productos`). Con **admin**, anula una venta Completada.
  - La venta queda en **Anulando**.
  - En la consola, `productos.queue` tiene **Ready = 1** y **0 consumidores**.
- [ ] **P-80** Vuelve a levantar Productos (o reinicia `./run-all.ps1`) → consume el mensaje, la venta pasa a **Anulada** y el stock se restaura. No se perdió nada.
- [ ] **P-81** **Doble clic (idempotencia del POST):** arma una venta y haz **doble clic rápido** en «Confirmar y guardar» → se crea **una sola** venta (revisa el listado y el stock: se descuenta una vez).
- [ ] **P-82** **Mensaje inválido a la DLQ:** en la consola, Exchanges → `saga.exchange` → **Publish message** con routing key `venta.registrada` y payload `hola` → `saga.dlq` pasa a **Ready = 1**. Productos sigue funcionando (registra otra venta y se completa). Para limpiar: Queues → `saga.dlq` → **Purge**.
- [ ] **P-83** *(Opcional, técnico)* Mensaje duplicado: escenario E4 de `docs/pruebas/saga_escenarios.md` → el stock **no** se descuenta dos veces.

---

## 9. PLUS de resiliencia: Circuit Breaker, Timeout y Retry

Detalle técnico en `docs/pruebas/resiliencia.md`.

- [ ] **P-84** Con **admin** en **Productos**, detén el MS Productos y recarga la página → tras unos segundos, la página **Servicio no disponible** con un mensaje amigable en español y **Volver al inicio**. Nunca un error 500, una excepción ni una página en blanco.
- [ ] **P-85** Recarga de nuevo enseguida → la respuesta es **inmediata** (circuito abierto, no espera).
- [ ] **P-86** Con Productos caído, **Clientes**, **Proveedores** y **Ventas registradas** siguen funcionando y la sesión **no** se cierra.
- [ ] **P-87** Con **vendedor** y Productos caído: en Registrar venta, buscar productos → mensaje amigable («No se pudo realizar la búsqueda…»), sin romper la pantalla. Intentar guardar una venta → mensaje claro de servicio no disponible, sin crear una venta a medias.
- [ ] **P-88** Levanta Productos, espera ~15 s y recarga → todo vuelve a la normalidad **sin reiniciar** el Front ni el gateway.
- [ ] **P-89** Detén **Clientes** e intenta **registrar un cliente** → un **solo** intento (las escrituras no se reintentan) y el formulario muestra un mensaje amigable sin perder lo escrito. Vuelve a levantarlo.
- [ ] **P-90** Detén **Reportes** e intenta descargar un reporte y abrir un comprobante → mensaje amigable en la página, nunca un PDF roto ni un error 500.

---

## 10. Regresión de los CRUD (no deben haberse roto)

### Clientes
- [ ] **P-91** Listado con búsqueda (por CI/NIT o nombre), filtro de estado, **Limpiar**, **Actualizar** y el contador «Se muestran N clientes.».
- [ ] **P-92** **Registrar cliente**: validaciones por campo (obligatorios, CI/NIT repetido, correo inválido) en español. Texto con espacios de más → se guarda normalizado.
- [ ] **P-93** **Editar** con espacios al inicio, al final y en medio → al reabrir **no** aparecen espacios de más (bug del docente).
- [ ] **P-94** **Dar de baja** y **Reactivar** (modales propios) → solo **admin** ve esos botones; **vendedor** puede registrar y editar, pero no dar de baja.

### Proveedores (admin)
- [ ] **P-95** Listado, búsqueda, filtro y orden.
- [ ] **P-96** Registrar y editar un proveedor con su **contacto principal** (nombre, cargo, teléfono o correo): validaciones en español, NIT repetido rechazado, textos normalizados (incluido el **cargo** del contacto).
- [ ] **P-97** Baja y reactivación con su modal.

### Productos, Categorías, Marcas e Histórico (admin)
- [ ] **P-98** Listado de productos con búsqueda, filtros (categoría, marca, estado) y orden por cada columna.
- [ ] **P-99** Registrar un producto: validaciones; nombre con espacios de más → normalizado; nombre repetido (aunque difiera solo en espacios) → rechazado.
- [ ] **P-100** **Detalle** y **Editar**: la URL usa el Id de 24 caracteres (`/Productos/Details/6750d…`), nunca un GUID. Un Id inválido escrito a mano (`/Productos/Details/abc`) → mensaje amigable, no error 500.
- [ ] **P-101** Cambiar el costo → aparece en **Histórico de costos** (desde el detalle y desde la página Histórico) con fecha y usuario.
- [ ] **P-102** Dar de baja y reactivar un producto con su modal.
- [ ] **P-103** **Categorías** y **Marcas**: listado y búsqueda; en Marcas funciona «Abrir sitio web».

### Usuarios y cuenta
- [ ] **P-104** **Usuarios** (admin): listado, búsqueda, filtro y orden. **Registrar usuario** → se genera el nombre de usuario y la contraseña temporal llega por correo (sin SMTP en `.env`, queda en `src/Libreria.Servicio.Usuarios/bin/Development/mail`).
- [ ] **P-105** Iniciar sesión con ese usuario nuevo → obliga o permite cambiar la contraseña; queda con el rol asignado.
- [ ] **P-106** **Dar de baja** a ese usuario (modal «Dar de baja usuario») → si tenía una sesión abierta, al navegar se cierra con un mensaje claro. Admin no puede darse de baja a sí mismo.
- [ ] **P-107** **Cambiar contraseña** (botón del encabezado): contraseña actual incorrecta, nueva débil o no coincidente → mensajes en español; correcta → éxito y se puede iniciar sesión con la nueva. *(Si la cambias para `admin` o `vendedor`, recuerda la nueva o vuelve a `down -v`.)*

---

## 11. Ortografía, textos y calidad visual (−1 punto por error)

Revisa **cada pantalla, modal, mensaje de error, mensaje de éxito, PDF y título de pestaña** que viste.

- [ ] **P-108** Tildes: «Razón», «Categoría», «Página», «Número», «Teléfono», «Descripción», «Anulación», «Contraseña», «Más», «Ítems», «Últim…», etc.
- [ ] **P-109** «ñ» y signos de apertura (`¿…?`, `¡…!`) donde corresponden; comillas «» coherentes.
- [ ] **P-110** Mayúsculas coherentes en títulos y botones; sin palabras en inglés sueltas («Save», «Cancel», «Error», «Details», «Loading»…).
- [ ] **P-111** Montos siempre con **coma decimal** y dos decimales («130,00»); fechas «dd/mm/aaaa hh:mm» en hora de Bolivia.
- [ ] **P-112** **Ningún** `alert()` ni `confirm()` nativo del navegador: todas las confirmaciones usan el modal propio.
- [ ] **P-113** Nada se desborda ni se superpone a 1366 × 768 ni con el navegador al 125 %; los modales caben en pantalla y se cierran con Esc.
- [ ] **P-114** La consola del navegador (F12 → Console) **no** muestra errores en rojo en las pantallas de venta, listado y reportes.

---

## 12. Arranque desde cero con el README (US-171)

- [ ] **P-115** Siguiendo **solo** el `README` (sin ayuda), alguien que no armó el entorno lo levanta: `.env` desde `.env.example`, `docker compose up -d`, `./run-all.ps1`, inicio de sesión con `admin` y `vendedor`. Anota cualquier paso que falte o confunda.
- [ ] **P-116** Repite **P-26** (una venta completa con comprobante) justo después de levantar desde cero: debe funcionar a la primera.

---

## 13. Para la defensa (cada uno, en voz alta, 3 minutos)

Sin leer, cada integrante explica:

- [ ] **P-117** Qué es una saga **coreografiada**, por qué no orquestada en este proyecto, y el flujo de eventos de una venta y de una anulación (con las *routing keys*).
- [ ] **P-118** **Outbox** e **Idempotencia**: qué problema resuelven y dónde están en el código (`Infrastructure/Mensajeria/`).
- [ ] **P-119** **Strategy**: `IManejadorEvento` + `DespachadorEventos`, y por qué agregar un evento es agregar una clase (abierto/cerrado).
- [ ] **P-120** **Circuit Breaker, Timeout y Retry**: por qué los reintentos son solo en GET.
- [ ] **P-121** Cómo viaja `usuario_id` del token de Keycloak a la auditoría, a los eventos, a `HistorialEstadoVenta` y a `movimientosStock`.
- [ ] **P-122** Hexagonal frente a Clean en su microservicio, y al menos dos principios SOLID con un ejemplo real del código.

---

## Registro de resultados

Copia esta tabla con tu nombre y complétala. **Cada fallo va con el código de la prueba**, para que lo corrija su dueño.

**Probado por:** ____________ · **Fecha:** ____ · **Commit de `develop`:** `git rev-parse --short HEAD` → ________ · **Navegador y SO:** ________

| Prueba | Resultado (✓ / ✗) | Qué pasó (si ✗) | Captura |
|---|---|---|---|
| P-00 | | | |
| … | | | |

### Plantilla para reportar un fallo

```
Prueba: P-xx
Usuario: admin / vendedor
Pasos exactos: 1) … 2) … 3) …
Esperado: …
Obtenido: … (texto literal del mensaje, si hay)
Captura: (pantalla y, si aplica, consola F12 o log de run-all)
¿Se repite?: siempre / a veces / una vez
```

Los fallos de **ortografía** van con el texto literal y la pantalla donde aparece (cada uno resta 1 punto).
