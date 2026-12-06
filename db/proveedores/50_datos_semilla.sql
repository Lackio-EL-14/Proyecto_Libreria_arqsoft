SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

USE LibreriaProveedores;
GO

BEGIN TRANSACTION;

IF NOT EXISTS (
    SELECT 1 FROM dbo.Proveedor
    WHERE ProveedorId IN (1, 2, 3)
       OR Nit IN (N'1020304050', N'2040608011', N'3050709012')
)
BEGIN
    SET IDENTITY_INSERT dbo.Proveedor ON;

    INSERT INTO dbo.Proveedor (ProveedorId, Nit, RazonSocial, Telefono, Correo, Estado, UsuarioCreacionId)
    VALUES
        (1, N'1020304050', N'Distribuidora Escolar Andina', N'33600001', N'contacto@andina.bo', 1, 1),
        (2, N'2040608011', N'Editorial del Sur S.R.L.', N'33400002', N'pedidos@editorialsur.bo', 1, 1),
        (3, N'3050709012', N'Importadora Técnica Nacional', N'33500003', N'contacto@itn.bo', 1, 1);

    SET IDENTITY_INSERT dbo.Proveedor OFF;

    DBCC CHECKIDENT ('dbo.Proveedor', RESEED, 3) WITH NO_INFOMSGS;
END

IF NOT EXISTS (
    SELECT 1 FROM dbo.ContactoProveedor
    WHERE ContactoProveedorId IN (1, 2, 3)
       OR ProveedorId IN (1, 2, 3)
)
BEGIN
    SET IDENTITY_INSERT dbo.ContactoProveedor ON;

    INSERT INTO dbo.ContactoProveedor (ContactoProveedorId, ProveedorId, Nombre, Cargo, Telefono, Correo, EsPrincipal, UsuarioCreacionId)
    VALUES
        (1, 1, N'Ana Pérez', N'Ejecutiva comercial', N'70010001', N'ana.perez@andina.bo', 1, 1),
        (2, 2, N'Carlos Suárez', N'Encargado de pedidos', N'70020002', N'carlos@editorialsur.bo', 1, 1),
        (3, 3, N'Lucía Rojas', N'Asesora comercial', N'70030003', N'lucia@itn.bo', 1, 1);

    SET IDENTITY_INSERT dbo.ContactoProveedor OFF;

    DBCC CHECKIDENT ('dbo.ContactoProveedor', RESEED, 3) WITH NO_INFOMSGS;
END

COMMIT TRANSACTION;
GO
