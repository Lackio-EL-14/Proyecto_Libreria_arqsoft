SET NAMES utf8mb4;
USE libreria_clientes;

INSERT INTO Cliente (ClienteId, CiNit, RazonSocial, Correo, Estado, FechaCreacion, UsuarioCreacionId)
VALUES
    (1, '9999999', 'Universidad Mayor',
     'compras@um.edu.bo', 1, '2026-11-01 09:00:00', 1),
    (2, '4567890', 'María Fernanda Quispe Choque',
     'maria.quispe@correo.bo', 1, '2026-11-01 09:10:00', 2),
    (3, '1234567', 'Juan Carlos Pérez Rojas',
     NULL, 0, '2026-11-01 09:20:00', 1)
ON DUPLICATE KEY UPDATE ClienteId = Cliente.ClienteId;

ALTER TABLE Cliente AUTO_INCREMENT = 4;
