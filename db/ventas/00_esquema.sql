-- =========================================================
-- MS Ventas · SQL Server · LibreriaVentas (US-141, US-142).
-- Idempotente. Lo ejecuta la tarea ventas-db-init de docker-compose.yml.
-- Contrato: docs/planning_sagas.md, sección 3.
--
-- Ids puros: VentaId y DetalleVentaId son INT IDENTITY y son el único identificador. Las referencias a
-- otros microservicios no tienen FK: ClienteId es el Id del MS Clientes (INT) y ProductoId
-- el _id de Mongo del MS Productos (24 caracteres hexadecimales). Los datos del cliente y
-- del producto se copian al registrar la venta.
-- Bitácora: UsuarioCreacionId, UsuarioModificacionId y UsuarioAnulacionId guardan el Id del
-- usuario en el MS Usuarios (claim usuario_id o UsuarioId del evento). Fechas en UTC.
-- =========================================================
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF DB_ID('LibreriaVentas') IS NULL CREATE DATABASE LibreriaVentas;
GO
USE LibreriaVentas;
GO

-- ---------------------------------------------------------
-- Venta: dominio principal de la saga.
-- Estados: Pendiente → Completada | Rechazada; Completada → Anulando → Anulada
-- (si falla la restauración del stock, vuelve a Completada con motivo).
-- ---------------------------------------------------------
IF OBJECT_ID('dbo.Venta','U') IS NULL
BEGIN
    CREATE TABLE dbo.Venta(
        VentaId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Venta PRIMARY KEY,
        -- Idempotencia del POST api/ventas: el Front genera un GUID por intento de registro.
        SolicitudId UNIQUEIDENTIFIER NOT NULL,
        ClienteId INT NOT NULL,
        ClienteCiNit NVARCHAR(20) NOT NULL,
        ClienteRazonSocial NVARCHAR(200) NOT NULL,
        Total DECIMAL(12,2) NOT NULL,
        Estado NVARCHAR(20) NOT NULL CONSTRAINT DF_Venta_Estado DEFAULT N'Pendiente',
        MotivoRechazo NVARCHAR(250) NULL,
        -- Iniciales del vendedor para el comprobante (nunca el nombre completo).
        VendedorIniciales NVARCHAR(10) NOT NULL,
        FechaAnulacion DATETIME2 NULL,
        MotivoAnulacion NVARCHAR(250) NULL,
        UsuarioAnulacionId INT NULL,
        FechaCreacion DATETIME2 NOT NULL CONSTRAINT DF_Venta_FechaCreacion DEFAULT SYSUTCDATETIME(),
        UsuarioCreacionId INT NOT NULL,
        FechaModificacion DATETIME2 NULL,
        UsuarioModificacionId INT NULL,
        CONSTRAINT UQ_Venta_SolicitudId UNIQUE (SolicitudId),
        CONSTRAINT CK_Venta_Estado CHECK (Estado IN (N'Pendiente', N'Completada', N'Rechazada', N'Anulando', N'Anulada')),
        CONSTRAINT CK_Venta_Total CHECK (Total >= 0),
        CONSTRAINT CK_Venta_ClienteId CHECK (ClienteId > 0),
        CONSTRAINT CK_Venta_MotivoAnulacion CHECK (MotivoAnulacion IS NULL OR LEN(MotivoAnulacion) BETWEEN 10 AND 250),
        CONSTRAINT CK_Venta_Usuarios CHECK (UsuarioCreacionId > 0
            AND (UsuarioModificacionId IS NULL OR UsuarioModificacionId > 0)
            AND (UsuarioAnulacionId IS NULL OR UsuarioAnulacionId > 0))
    );
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Venta_FechaCreacion' AND object_id = OBJECT_ID('dbo.Venta'))
    CREATE INDEX IX_Venta_FechaCreacion ON dbo.Venta(FechaCreacion DESC);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Venta_Estado' AND object_id = OBJECT_ID('dbo.Venta'))
    CREATE INDEX IX_Venta_Estado ON dbo.Venta(Estado, FechaCreacion DESC);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Venta_ClienteId' AND object_id = OBJECT_ID('dbo.Venta'))
    CREATE INDEX IX_Venta_ClienteId ON dbo.Venta(ClienteId);
GO

-- ---------------------------------------------------------
-- DetalleVenta: tabla muchos a muchos Venta–Producto (rúbrica, Anexo 1).
-- Importe y ganancia se calculan en la BD a partir de la copia del precio y del costo.
-- ---------------------------------------------------------
IF OBJECT_ID('dbo.DetalleVenta','U') IS NULL
BEGIN
    CREATE TABLE dbo.DetalleVenta(
        DetalleVentaId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DetalleVenta PRIMARY KEY,
        VentaId INT NOT NULL,
        ProductoId CHAR(24) NOT NULL,
        ProductoNombre NVARCHAR(200) NOT NULL,
        Cantidad INT NOT NULL,
        PrecioUnitario DECIMAL(12,2) NOT NULL,
        CostoUnitario DECIMAL(12,2) NOT NULL,
        Importe AS (CONVERT(DECIMAL(12,2), Cantidad * PrecioUnitario)) PERSISTED,
        Ganancia AS (CONVERT(DECIMAL(12,2), Cantidad * (PrecioUnitario - CostoUnitario))) PERSISTED,
        CONSTRAINT FK_DetalleVenta_Venta FOREIGN KEY (VentaId) REFERENCES dbo.Venta(VentaId),
        CONSTRAINT UQ_DetalleVenta_Venta_Producto UNIQUE (VentaId, ProductoId),
        CONSTRAINT CK_DetalleVenta_Cantidad CHECK (Cantidad > 0),
        CONSTRAINT CK_DetalleVenta_Precios CHECK (PrecioUnitario >= 0 AND CostoUnitario >= 0),
        -- ObjectId de Mongo: 24 caracteres hexadecimales en minúscula.
        CONSTRAINT CK_DetalleVenta_ProductoId CHECK (ProductoId NOT LIKE '%[^0-9a-f]%' COLLATE Latin1_General_BIN)
    );
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_DetalleVenta_ProductoId' AND object_id = OBJECT_ID('dbo.DetalleVenta'))
    CREATE INDEX IX_DetalleVenta_ProductoId ON dbo.DetalleVenta(ProductoId);
GO

-- ---------------------------------------------------------
-- HistorialEstadoVenta: bitácora de la saga. Cada cambio de estado, en la misma
-- transacción que el cambio, con el usuario que inició la operación y, si vino de un
-- evento, su MessageId.
-- ---------------------------------------------------------
IF OBJECT_ID('dbo.HistorialEstadoVenta','U') IS NULL
BEGIN
    CREATE TABLE dbo.HistorialEstadoVenta(
        HistorialEstadoVentaId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_HistorialEstadoVenta PRIMARY KEY,
        VentaId INT NOT NULL,
        EstadoAnterior NVARCHAR(20) NULL,
        EstadoNuevo NVARCHAR(20) NOT NULL,
        Motivo NVARCHAR(250) NULL,
        UsuarioId INT NOT NULL,
        Fecha DATETIME2 NOT NULL CONSTRAINT DF_HistorialEstadoVenta_Fecha DEFAULT SYSUTCDATETIME(),
        MessageId UNIQUEIDENTIFIER NULL,
        CONSTRAINT FK_HistorialEstadoVenta_Venta FOREIGN KEY (VentaId) REFERENCES dbo.Venta(VentaId),
        CONSTRAINT CK_HistorialEstadoVenta_Estados CHECK (
            (EstadoAnterior IS NULL OR EstadoAnterior IN (N'Pendiente', N'Completada', N'Rechazada', N'Anulando', N'Anulada'))
            AND EstadoNuevo IN (N'Pendiente', N'Completada', N'Rechazada', N'Anulando', N'Anulada')),
        CONSTRAINT CK_HistorialEstadoVenta_UsuarioId CHECK (UsuarioId > 0)
    );
END;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_HistorialEstadoVenta_VentaId' AND object_id = OBJECT_ID('dbo.HistorialEstadoVenta'))
    CREATE INDEX IX_HistorialEstadoVenta_VentaId ON dbo.HistorialEstadoVenta(VentaId, Fecha);
GO

-- ---------------------------------------------------------
-- Outbox (US-145): el evento se guarda en la misma transacción que el cambio de la venta;
-- PublicadorOutbox lo publica en RabbitMQ y marca FechaPublicacion.
-- ---------------------------------------------------------
IF OBJECT_ID('dbo.Outbox','U') IS NULL
BEGIN
    CREATE TABLE dbo.Outbox(
        OutboxId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Outbox PRIMARY KEY,
        MessageId UNIQUEIDENTIFIER NOT NULL,
        RoutingKey NVARCHAR(100) NOT NULL,
        Contenido NVARCHAR(MAX) NOT NULL,
        FechaCreacion DATETIME2 NOT NULL CONSTRAINT DF_Outbox_FechaCreacion DEFAULT SYSUTCDATETIME(),
        FechaPublicacion DATETIME2 NULL,
        Intentos INT NOT NULL CONSTRAINT DF_Outbox_Intentos DEFAULT 0,
        UltimoError NVARCHAR(500) NULL,
        CONSTRAINT UQ_Outbox_MessageId UNIQUE (MessageId),
        CONSTRAINT CK_Outbox_Intentos CHECK (Intentos >= 0)
    );
END;
GO

-- Pendientes en orden de llegada (lo que consulta PublicadorOutbox cada 2 s).
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Outbox_Pendientes' AND object_id = OBJECT_ID('dbo.Outbox'))
    CREATE INDEX IX_Outbox_Pendientes ON dbo.Outbox(OutboxId) WHERE FechaPublicacion IS NULL;
GO

-- ---------------------------------------------------------
-- MensajesProcesados (US-146): idempotencia del consumidor. Se inserta el MessageId en la
-- misma transacción que el cambio; si ya existía, el mensaje es un duplicado.
-- ---------------------------------------------------------
IF OBJECT_ID('dbo.MensajesProcesados','U') IS NULL
BEGIN
    CREATE TABLE dbo.MensajesProcesados(
        MessageId UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_MensajesProcesados PRIMARY KEY,
        RoutingKey NVARCHAR(100) NOT NULL,
        FechaProcesado DATETIME2 NOT NULL CONSTRAINT DF_MensajesProcesados_Fecha DEFAULT SYSUTCDATETIME()
    );
END;
GO

PRINT 'LibreriaVentas: tablas e índices listos.';
GO
