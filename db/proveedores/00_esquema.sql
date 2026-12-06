SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF DB_ID('LibreriaProveedores') IS NULL CREATE DATABASE LibreriaProveedores;
GO
USE LibreriaProveedores;
GO

IF OBJECT_ID('dbo.Proveedor','U') IS NULL
BEGIN
    CREATE TABLE dbo.Proveedor(
        ProveedorId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Proveedor PRIMARY KEY,
        Nit NVARCHAR(30) NOT NULL,
        RazonSocial NVARCHAR(200) NOT NULL,
        Telefono NVARCHAR(30) NULL,
        Correo NVARCHAR(254) NULL,
        Estado BIT NOT NULL CONSTRAINT DF_Proveedor_Estado DEFAULT 1,
        FechaCreacion DATETIME2 NOT NULL CONSTRAINT DF_Proveedor_FechaCreacion DEFAULT SYSUTCDATETIME(),
        UsuarioCreacionId INT NOT NULL,
        FechaModificacion DATETIME2 NULL,
        UsuarioModificacionId INT NULL,
        CONSTRAINT UQ_Proveedor_Nit UNIQUE(Nit)
    );
END
GO

IF OBJECT_ID('dbo.ContactoProveedor','U') IS NULL
BEGIN
    CREATE TABLE dbo.ContactoProveedor(
        ContactoProveedorId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ContactoProveedor PRIMARY KEY,
        ProveedorId INT NOT NULL,
        Nombre NVARCHAR(150) NOT NULL,
        Cargo NVARCHAR(100) NULL,
        Telefono NVARCHAR(30) NULL,
        Correo NVARCHAR(254) NULL,
        EsPrincipal BIT NOT NULL CONSTRAINT DF_ContactoProveedor_Principal DEFAULT 0,
        FechaCreacion DATETIME2 NOT NULL CONSTRAINT DF_ContactoProveedor_FechaCreacion DEFAULT SYSUTCDATETIME(),
        UsuarioCreacionId INT NOT NULL,
        FechaModificacion DATETIME2 NULL,
        UsuarioModificacionId INT NULL,
        CONSTRAINT FK_ContactoProveedor_Proveedor FOREIGN KEY(ProveedorId)
            REFERENCES dbo.Proveedor(ProveedorId),
        CONSTRAINT CK_ContactoProveedor_Medio CHECK(Telefono IS NOT NULL OR Correo IS NOT NULL)
    );
END
GO

IF EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id IN (OBJECT_ID('dbo.Proveedor'), OBJECT_ID('dbo.ContactoProveedor'))
      AND name = 'UsuarioCreacionId'
      AND TYPE_NAME(user_type_id) = 'uniqueidentifier'
)
BEGIN
    THROW 50174, 'LibreriaProveedores es anterior a US-174 (auditoría con GUID). Recree los contenedores: docker compose down -v && docker compose up -d', 1;
END
GO

IF COL_LENGTH('dbo.ContactoProveedor','FechaCreacion') IS NULL
    ALTER TABLE dbo.ContactoProveedor ADD
        FechaCreacion DATETIME2 NOT NULL CONSTRAINT DF_ContactoProveedor_FechaCreacion DEFAULT SYSUTCDATETIME(),
        UsuarioCreacionId INT NOT NULL CONSTRAINT DF_ContactoProveedor_UsuarioCreacion DEFAULT 1,
        FechaModificacion DATETIME2 NULL,
        UsuarioModificacionId INT NULL;
GO

IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE name='UQ_ContactoProveedor_Principal' AND object_id=OBJECT_ID('dbo.ContactoProveedor'))
    CREATE UNIQUE INDEX UQ_ContactoProveedor_Principal ON dbo.ContactoProveedor(ProveedorId) WHERE EsPrincipal=1;
GO
