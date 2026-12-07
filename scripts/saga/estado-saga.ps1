#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Muestra en una sola pantalla el estado de la saga de una venta (US-147).

.DESCRIPTION
    Para la demostración y para depurar los manejadores. Consulta, sin modificar nada:
      1. MS Ventas (ventas-db): la venta, sus líneas, el historial de estados (bitácora de la saga),
         sus eventos en el outbox y los últimos mensajes procesados.
      2. MS Productos (productos-db): stock de los productos de la venta, sus movimientos de stock,
         sus eventos en el outbox y los últimos mensajes procesados.
      3. RabbitMQ: mensajes listos y sin confirmar en cada cola de la saga (incluida saga.dlq).

    Usa `docker exec` en cada contenedor: las credenciales ya están en el entorno del contenedor,
    así que el script no lee .env ni muestra contraseñas. Requiere los contenedores levantados
    (`docker compose up -d`). Funciona en Windows, Linux y macOS (PowerShell 7 o Windows PowerShell 5.1).

.PARAMETER VentaId
    Id puro de la venta en el MS Ventas.

.EXAMPLE
    ./scripts/saga/estado-saga.ps1 -VentaId 4
#>
param(
    [Parameter(Mandatory = $true)]
    [ValidateRange(1, [int]::MaxValue)]
    [int] $VentaId
)

$ErrorActionPreference = 'Stop'
# Lo que se envía a docker por la entrada estándar va en UTF-8 (tildes de los textos del script).
$OutputEncoding = New-Object System.Text.UTF8Encoding $false
# Y lo que devuelven sqlcmd y mongosh tambien se lee como UTF-8 (para que las tildes se vean bien).
try { [Console]::OutputEncoding = $OutputEncoding } catch { }

function Write-Titulo([string] $texto) {
    Write-Host ''
    Write-Host "== $texto ==" -ForegroundColor Cyan
}

function Test-Contenedor([string] $nombre) {
    $estado = docker inspect --format '{{.State.Running}}' $nombre 2>$null
    if ($estado -ne 'true') {
        Write-Host "  El contenedor $nombre no está corriendo (docker compose up -d)." -ForegroundColor Yellow
        return $false
    }
    return $true
}

# Consulta SQL en ventas-db. La contraseña se lee dentro del contenedor ($MSSQL_SA_PASSWORD), nunca aquí.
# -I activa QUOTED_IDENTIFIER (lo exigen las columnas calculadas e índices filtrados de LibreriaVentas).
# La consulta viaja por la entrada estándar: Windows PowerShell 5.1 quita las comillas dobles de los
# argumentos de los programas externos, y con eso el comando llegaba roto («NOCOUNT: not found»).
function Invoke-SqlVentas([string] $consulta, [switch] $SinEncabezado) {
    $encabezado = if ($SinEncabezado) { '-h -1' } else { '' }
    ("SET NOCOUNT ON; " + $consulta + "`nGO`n") |
        docker exec -i ventas-db bash -c "SQLCMDPASSWORD=`$MSSQL_SA_PASSWORD /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -I -d LibreriaVentas -W -s '|' $encabezado -i /dev/stdin"
}

# Script JavaScript en productos-db (mongosh). Recibe el VentaId por una variable de entorno del proceso.
# El script se copia al contenedor por la entrada estándar por el mismo motivo que la consulta SQL.
function Invoke-MongoProductos([string] $script) {
    $script | docker exec -i productos-db sh -c 'cat > /tmp/estado-saga.js'
    docker exec -e VENTA_ID=$VentaId productos-db mongosh --quiet libreria_productos --file /tmp/estado-saga.js
}

Write-Host "Estado de la saga de la venta $VentaId" -ForegroundColor Green

# ---------------------------------------------------------------------------------------------
Write-Titulo 'MS Ventas · venta'
if (Test-Contenedor 'ventas-db') {
    Invoke-SqlVentas "SELECT VentaId, Estado, Total, ClienteId, ClienteRazonSocial, VendedorIniciales, MotivoRechazo, MotivoAnulacion, UsuarioCreacionId, UsuarioModificacionId, UsuarioAnulacionId FROM dbo.Venta WHERE VentaId = $VentaId;"

    Write-Titulo 'MS Ventas · líneas (DetalleVenta)'
    Invoke-SqlVentas "SELECT ProductoId, ProductoNombre, Cantidad, PrecioUnitario, Importe FROM dbo.DetalleVenta WHERE VentaId = $VentaId ORDER BY DetalleVentaId;"

    Write-Titulo 'MS Ventas · historial de estados (bitácora de la saga)'
    Invoke-SqlVentas "SELECT CONVERT(varchar(19), Fecha, 120) AS FechaUtc, ISNULL(EstadoAnterior, N'-') AS Desde, EstadoNuevo AS Hacia, UsuarioId, ISNULL(Motivo, N'') AS Motivo, ISNULL(CONVERT(varchar(36), MessageId), N'(HTTP)') AS MessageId FROM dbo.HistorialEstadoVenta WHERE VentaId = $VentaId ORDER BY Fecha, HistorialEstadoVentaId;"

    Write-Titulo 'MS Ventas · outbox de esta venta'
    Invoke-SqlVentas "SELECT RoutingKey, CASE WHEN FechaPublicacion IS NULL THEN N'PENDIENTE' ELSE N'publicado' END AS Estado, Intentos, LEFT(ISNULL(UltimoError, N''), 70) AS UltimoError, MessageId FROM dbo.Outbox WHERE Contenido LIKE N'%`"ventaId`":$VentaId,%' ORDER BY OutboxId;"

    Write-Titulo 'MS Ventas · últimos mensajes procesados (idempotencia)'
    Invoke-SqlVentas "SELECT TOP (5) CONVERT(varchar(19), FechaProcesado, 120) AS FechaUtc, RoutingKey, MessageId FROM dbo.MensajesProcesados ORDER BY FechaProcesado DESC;"
}

# ---------------------------------------------------------------------------------------------
Write-Titulo 'MS Productos · stock, movimientos, outbox y mensajes procesados'
if (Test-Contenedor 'productos-db') {
    # Los ProductoId de la venta salen de ventas-db (texto plano, uno por línea).
    $productos = @()
    if (Test-Contenedor 'ventas-db') {
        $productos = @(Invoke-SqlVentas "SELECT ProductoId FROM dbo.DetalleVenta WHERE VentaId = $VentaId;" -SinEncabezado |
            ForEach-Object { "$_".Trim() } | Where-Object { $_ -match '^[0-9a-f]{24}$' })
    }

    $listaIds = ($productos | ForEach-Object { "'$_'" }) -join ','
    $script = @"
const ventaId = Number(process.env.VENTA_ID);
const ids = [$listaIds];
print('-- stock');
if (ids.length === 0) { print('   (la venta no tiene líneas o no existe)'); }
for (const id of ids) {
  const p = db.productos.findOne({ _id: ObjectId(id) }, { nombre: 1, stock: 1, estado: 1 });
  print(p ? '   ' + id + ' | ' + p.nombre + ' | stock ' + p.stock + ' | ' + (p.estado ? 'activo' : 'INACTIVO')
          : '   ' + id + ' | no encontrado (¿US-175 todavía no está?)');
}
print('-- movimientosStock de la venta');
const movs = db.getCollectionNames().includes('movimientosStock')
  ? db.movimientosStock.find({ ventaId: ventaId }).sort({ fecha: 1 }).toArray() : [];
if (movs.length === 0) { print('   (ninguno)'); }
movs.forEach(m => print('   ' + m.tipo + ' | ' + m.productoId + ' | ' + m.cantidad + ' | usuario ' + m.usuarioId + ' | ' + (m.fecha ? m.fecha.toISOString() : '')));
print('-- outbox de la venta');
const eventos = db.getCollectionNames().includes('outbox')
  ? db.outbox.find({ contenido: { `$regex: '"ventaId":' + ventaId + ',' } }).sort({ _id: 1 }).toArray() : [];
if (eventos.length === 0) { print('   (ninguno)'); }
eventos.forEach(e => print('   ' + e.routingKey + ' | ' + (e.fechaPublicacion ? 'publicado' : 'PENDIENTE') + ' | intentos ' + e.intentos + (e.ultimoError ? ' | ' + e.ultimoError.substring(0, 60) : '')));
print('-- últimos mensajes procesados (idempotencia)');
const procesados = db.getCollectionNames().includes('mensajesProcesados')
  ? db.mensajesProcesados.find().sort({ fechaProcesado: -1 }).limit(5).toArray() : [];
if (procesados.length === 0) { print('   (ninguno)'); }
procesados.forEach(m => print('   ' + m.fechaProcesado.toISOString() + ' | ' + m.routingKey + ' | ' + m.messageId));
"@
    Invoke-MongoProductos $script
}

# ---------------------------------------------------------------------------------------------
Write-Titulo 'RabbitMQ · colas de la saga (listos / sin confirmar / consumidores)'
if (Test-Contenedor 'rabbitmq') {
    docker exec rabbitmq rabbitmqctl -q list_queues name messages_ready messages_unacknowledged consumers
    Write-Host '  Consola: http://localhost:15672 (RABBITMQ_USUARIO / RABBITMQ_PASSWORD de .env)'
}
