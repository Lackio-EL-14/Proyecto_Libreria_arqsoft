-- MS Ventas · SQL Server · LibreriaVentas (US-141).
-- Idempotente. Lo ejecuta la tarea ventas-db-init de docker-compose.yml.
-- Por ahora solo crea la base; las tablas (Venta, DetalleVenta, HistorialEstadoVenta,
-- Outbox, MensajesProcesados) las agrega US-142 según docs/planning_sagas.md (sección 3).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF DB_ID('LibreriaVentas') IS NULL CREATE DATABASE LibreriaVentas;
GO
