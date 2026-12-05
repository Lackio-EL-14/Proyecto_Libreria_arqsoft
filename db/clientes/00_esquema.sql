SET NAMES utf8mb4;

CREATE DATABASE IF NOT EXISTS libreria_clientes
    CHARACTER SET utf8mb4
    COLLATE utf8mb4_0900_ai_ci;

USE libreria_clientes;

CREATE TABLE IF NOT EXISTS Cliente (
    ClienteId              INT AUTO_INCREMENT PRIMARY KEY,
    CiNit                  VARCHAR(30)  NOT NULL,
    RazonSocial            VARCHAR(200) NOT NULL,
    Correo                 VARCHAR(254) NULL,
    Estado                 TINYINT(1)   NOT NULL DEFAULT 1,
    FechaCreacion          DATETIME(6)  NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
    UsuarioCreacionId      INT          NOT NULL,
    FechaModificacion      DATETIME(6)  NULL,
    UsuarioModificacionId  INT          NULL,
    CONSTRAINT UQ_Cliente_CiNit UNIQUE (CiNit),
    CONSTRAINT CK_Cliente_CiNit_NoVacio CHECK (TRIM(CiNit) <> ''),
    CONSTRAINT CK_Cliente_RazonSocial_NoVacia CHECK (TRIM(RazonSocial) <> '')
) ENGINE = InnoDB
  DEFAULT CHARSET = utf8mb4
  COLLATE = utf8mb4_0900_ai_ci;
