-- =========================================================
-- MS Ventas · datos semilla (US-142). Idempotente.
-- Ids fijos de docs/planning_sagas.md, sección 3.7:
--   usuarios admin = 1 y vendedor = 2 (MS Usuarios), clientes 1 y 2 (MS Clientes),
--   productos 6750d000000000000000000N (MS Productos). Precios y costos de la semilla
--   de Productos. Fechas en UTC (10:00 en Bolivia = 14:00 UTC).
--
--   Venta 1 · Completada · Universidad Mayor · vendedor · 390,00
--   Venta 2 · Completada · María Fernanda Quispe Choque · admin · 160,00
--   Venta 3 · Anulada (admin) · Universidad Mayor · vendedor · 180,00
-- =========================================================
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO
USE LibreriaVentas;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Venta)
BEGIN
    BEGIN TRANSACTION;

    SET IDENTITY_INSERT dbo.Venta ON;
    INSERT INTO dbo.Venta (VentaId, SolicitudId, ClienteId, ClienteCiNit, ClienteRazonSocial, Total, Estado,
                           MotivoRechazo, VendedorIniciales, FechaAnulacion, MotivoAnulacion, UsuarioAnulacionId,
                           FechaCreacion, UsuarioCreacionId, FechaModificacion, UsuarioModificacionId)
    VALUES
        (1, '5a000000-0000-0000-0000-000000000001', 1, N'9999999', N'Universidad Mayor', 390.00, N'Completada',
         NULL, N'VM', NULL, NULL, NULL,
         '2026-11-25T14:00:00', 2, '2026-11-25T14:00:03', 2),
        (2, '5a000000-0000-0000-0000-000000000002', 2, N'4567890', N'María Fernanda Quispe Choque', 160.00, N'Completada',
         NULL, N'AS', NULL, NULL, NULL,
         '2026-11-26T15:30:00', 1, '2026-11-26T15:30:02', 1),
        (3, '5a000000-0000-0000-0000-000000000003', 1, N'9999999', N'Universidad Mayor', 180.00, N'Anulada',
         NULL, N'VM', '2026-11-28T13:00:04', N'Pedido duplicado por error del cliente.', 1,
         '2026-11-27T20:00:00', 2, '2026-11-28T13:00:04', 1);
    SET IDENTITY_INSERT dbo.Venta OFF;

    SET IDENTITY_INSERT dbo.DetalleVenta ON;
    INSERT INTO dbo.DetalleVenta (DetalleVentaId, VentaId, ProductoId, ProductoNombre, Cantidad, PrecioUnitario, CostoUnitario)
    VALUES
        (1, 1, '6750d0000000000000000001', N'Cuaderno Espiral 100 hojas', 10, 15.00, 10.00),
        (2, 1, '6750d0000000000000000003', N'Libro Matemáticas 5to Sec', 2, 120.00, 90.00),
        (3, 2, '6750d0000000000000000002', N'Caja Bolígrafos Azules x12', 3, 25.00, 18.00),
        (4, 2, '6750d0000000000000000005', N'Calculadora Científica', 1, 85.00, 60.00),
        (5, 3, '6750d0000000000000000004', N'Historia Universal 2026', 1, 180.00, 130.00);
    SET IDENTITY_INSERT dbo.DetalleVenta OFF;

    -- Bitácora de la saga: registro (HTTP), respuesta de Productos (evento) y anulación.
    INSERT INTO dbo.HistorialEstadoVenta (VentaId, EstadoAnterior, EstadoNuevo, Motivo, UsuarioId, Fecha, MessageId)
    VALUES
        (1, NULL,          N'Pendiente',  NULL, 2, '2026-11-25T14:00:00', NULL),
        (1, N'Pendiente',  N'Completada', NULL, 2, '2026-11-25T14:00:03', '6b000000-0000-0000-0000-000000000001'),
        (2, NULL,          N'Pendiente',  NULL, 1, '2026-11-26T15:30:00', NULL),
        (2, N'Pendiente',  N'Completada', NULL, 1, '2026-11-26T15:30:02', '6b000000-0000-0000-0000-000000000002'),
        (3, NULL,          N'Pendiente',  NULL, 2, '2026-11-27T20:00:00', NULL),
        (3, N'Pendiente',  N'Completada', NULL, 2, '2026-11-27T20:00:02', '6b000000-0000-0000-0000-000000000003'),
        (3, N'Completada', N'Anulando',   N'Pedido duplicado por error del cliente.', 1, '2026-11-28T13:00:00', NULL),
        (3, N'Anulando',   N'Anulada',    NULL, 1, '2026-11-28T13:00:04', '6b000000-0000-0000-0000-000000000004');

    COMMIT TRANSACTION;
END;
GO

PRINT 'LibreriaVentas: datos semilla listos.';
GO
