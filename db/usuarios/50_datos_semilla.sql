-- =========================================================
-- MS Usuarios · datos semilla (US-111, US-172). Idempotente.
-- Ids fijos de docs/contratos/datos-semilla.md: admin = 1 y vendedor = 2.
-- Son los mismos del atributo usuario_id en Keycloak (keycloak/configurar.sh),
-- así que el claim usuario_id del token apunta a estos registros.
-- KeycloakId es el id fijo de cada usuario en Keycloak (usuarios-semilla.json).
-- Las contraseñas no se documentan aquí. En Keycloak las fija
-- keycloak/configurar.sh desde .env (KEYCLOAK_*_SEMILLA_PASSWORD).
-- =========================================================

-- UX_Usuario_KeycloakId es un índice filtrado: crearlo y escribir en
-- dbo.Usuario exige QUOTED_IDENTIFIER ON. ADO.NET lo trae activo;
-- sqlcmd no, así que se fija aquí para toda la sesión.
SET QUOTED_IDENTIFIER ON;
GO

USE LibreriaUsuarios;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Rol WHERE Nombre = N'Administrador')
    INSERT INTO dbo.Rol (Nombre, Descripcion)
    VALUES (N'Administrador', N'Acceso total a catálogos, clientes, proveedores y usuarios');

IF NOT EXISTS (SELECT 1 FROM dbo.Rol WHERE Nombre = N'Vendedor')
    INSERT INTO dbo.Rol (Nombre, Descripcion)
    VALUES (N'Vendedor', N'Consulta de catálogo y gestión de clientes');
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Usuario WHERE UsuarioId IN (1, 2) OR NombreUsuario IN (N'admin', N'vendedor'))
BEGIN
    SET IDENTITY_INSERT dbo.Usuario ON;

    INSERT INTO dbo.Usuario (UsuarioId, NombreUsuario, Nombre, ApellidoPaterno, ApellidoMaterno,
                             NombreCompleto, Correo, KeycloakId, RolId, Estado,
                             FechaCreacion, UsuarioCreacionId)
    SELECT 1, N'admin', N'Administrador', N'Sistema', NULL,
           N'Administrador Sistema', N'admin@libreria.local',
           'a0000000-0000-0000-0000-000000000001',
           RolId, N'Activo', '2026-11-01T08:00:00', NULL
    FROM dbo.Rol WHERE Nombre = N'Administrador';

    INSERT INTO dbo.Usuario (UsuarioId, NombreUsuario, Nombre, ApellidoPaterno, ApellidoMaterno,
                             NombreCompleto, Correo, KeycloakId, RolId, Estado,
                             FechaCreacion, UsuarioCreacionId)
    SELECT 2, N'vendedor', N'Vendedor', N'Mostrador', NULL,
           N'Vendedor Mostrador', N'vendedor@libreria.local',
           'a0000000-0000-0000-0000-000000000002',
           RolId, N'Activo', '2026-11-01T08:05:00', 1
    FROM dbo.Rol WHERE Nombre = N'Vendedor';

    SET IDENTITY_INSERT dbo.Usuario OFF;

    -- Los usuarios que se creen después empiezan en 3.
    DBCC CHECKIDENT ('dbo.Usuario', RESEED, 2) WITH NO_INFOMSGS;
END
GO
