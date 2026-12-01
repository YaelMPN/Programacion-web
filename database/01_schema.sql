SET NAMES utf8mb4;

CREATE DATABASE IF NOT EXISTS facturpro_db
  CHARACTER SET utf8mb4
  COLLATE utf8mb4_unicode_ci;

USE facturpro_db;

CREATE TABLE roles (
    id_rol INT AUTO_INCREMENT PRIMARY KEY,
    nombre VARCHAR(30) NOT NULL UNIQUE,
    descripcion VARCHAR(150) NULL
) ENGINE=InnoDB;

CREATE TABLE usuarios (
    id_usuario INT AUTO_INCREMENT PRIMARY KEY,
    id_rol INT NOT NULL,
    nombre_completo VARCHAR(120) NOT NULL,
    email VARCHAR(120) NOT NULL UNIQUE,
    password_hash VARCHAR(255) NOT NULL,
    activo TINYINT(1) NOT NULL DEFAULT 1,
    creado_en TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    actualizado_en TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    CONSTRAINT fk_usuarios_rol FOREIGN KEY (id_rol) REFERENCES roles(id_rol)
) ENGINE=InnoDB;

CREATE TABLE empresa_emisora (
    id_empresa INT AUTO_INCREMENT PRIMARY KEY,
    rfc VARCHAR(13) NOT NULL UNIQUE,
    razon_social VARCHAR(180) NOT NULL,
    regimen_fiscal VARCHAR(10) NOT NULL,
    codigo_postal VARCHAR(5) NOT NULL,
    domicilio_fiscal VARCHAR(255) NULL,
    email_contacto VARCHAR(120) NULL,
    telefono VARCHAR(20) NULL,
    actualizado_en TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP
) ENGINE=InnoDB;

CREATE TABLE clientes (
    id_cliente INT AUTO_INCREMENT PRIMARY KEY,
    rfc VARCHAR(13) NOT NULL UNIQUE,
    razon_social VARCHAR(180) NOT NULL,
    regimen_fiscal VARCHAR(10) NOT NULL,
    codigo_postal VARCHAR(5) NOT NULL,
    domicilio_fiscal VARCHAR(255) NULL,
    uso_cfdi_default VARCHAR(10) NOT NULL DEFAULT 'G03',
    email VARCHAR(120) NOT NULL UNIQUE,
    activo TINYINT(1) NOT NULL DEFAULT 1,
    creado_en TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
) ENGINE=InnoDB;

CREATE TABLE impuestos (
    id_impuesto INT AUTO_INCREMENT PRIMARY KEY,
    nombre VARCHAR(50) NOT NULL,
    tipo ENUM('TRASLADO', 'RETENCION') NOT NULL,
    clave_sat VARCHAR(10) NOT NULL,
    tasa DECIMAL(6,4) NOT NULL CHECK (tasa >= 0),
    activo TINYINT(1) NOT NULL DEFAULT 1
) ENGINE=InnoDB;

CREATE TABLE productos_servicios (
    id_producto INT AUTO_INCREMENT PRIMARY KEY,
    codigo_interno VARCHAR(40) NULL UNIQUE,
    clave_sat VARCHAR(15) NOT NULL,
    clave_unidad VARCHAR(10) NOT NULL,
    descripcion VARCHAR(200) NOT NULL,
    precio_unitario DECIMAL(12,2) NOT NULL CHECK (precio_unitario >= 0),
    tasa_iva DECIMAL(5,2) NOT NULL DEFAULT 16.00 CHECK (tasa_iva >= 0),
    id_impuesto INT NULL,
    activo TINYINT(1) NOT NULL DEFAULT 1,
    creado_en TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_productos_impuesto FOREIGN KEY (id_impuesto) REFERENCES impuestos(id_impuesto)
) ENGINE=InnoDB;

CREATE TABLE series_folios (
    id_serie INT AUTO_INCREMENT PRIMARY KEY,
    id_empresa INT NOT NULL,
    serie VARCHAR(10) NOT NULL,
    descripcion VARCHAR(100) NULL,
    tipo_comprobante ENUM('I', 'E', 'P') NOT NULL DEFAULT 'I',
    folio_actual INT NOT NULL DEFAULT 0,
    activa TINYINT(1) NOT NULL DEFAULT 1,
    UNIQUE KEY uq_empresa_serie (id_empresa, serie),
    CONSTRAINT fk_series_empresa FOREIGN KEY (id_empresa) REFERENCES empresa_emisora(id_empresa)
) ENGINE=InnoDB;

CREATE TABLE facturas (
    id_factura INT AUTO_INCREMENT PRIMARY KEY,
    id_empresa INT NOT NULL,
    id_cliente INT NOT NULL,
    id_usuario INT NOT NULL,
    id_serie INT NOT NULL,
    folio INT NOT NULL,
    folio_completo VARCHAR(25) NOT NULL UNIQUE,
    tipo_comprobante ENUM('I', 'E') NOT NULL DEFAULT 'I',
    fecha_emision DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    moneda CHAR(3) NOT NULL DEFAULT 'MXN',
    forma_pago VARCHAR(10) NOT NULL DEFAULT '03',
    metodo_pago ENUM('PUE', 'PPD') NOT NULL DEFAULT 'PUE',
    uso_cfdi VARCHAR(10) NOT NULL DEFAULT 'G03',
    correo_envio VARCHAR(120) NULL,
    subtotal DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    descuento DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    total_iva DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    total_retenciones DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    total DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    saldo_pendiente DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    estado ENUM('BORRADOR', 'TIMBRADA', 'PAGADA', 'CANCELADA') NOT NULL DEFAULT 'TIMBRADA',
    uuid_fiscal VARCHAR(36) NULL UNIQUE,
    xml_ruta VARCHAR(255) NULL,
    pdf_ruta VARCHAR(255) NULL,
    id_factura_relacionada INT NULL,
    motivo_cancelacion VARCHAR(255) NULL,
    creado_en TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE KEY uq_serie_folio (id_serie, folio),
    CONSTRAINT fk_facturas_empresa FOREIGN KEY (id_empresa) REFERENCES empresa_emisora(id_empresa),
    CONSTRAINT fk_facturas_cliente FOREIGN KEY (id_cliente) REFERENCES clientes(id_cliente),
    CONSTRAINT fk_facturas_usuario FOREIGN KEY (id_usuario) REFERENCES usuarios(id_usuario),
    CONSTRAINT fk_facturas_serie FOREIGN KEY (id_serie) REFERENCES series_folios(id_serie),
    CONSTRAINT fk_facturas_relacionada FOREIGN KEY (id_factura_relacionada) REFERENCES facturas(id_factura)
) ENGINE=InnoDB;

CREATE TABLE detalle_factura (
    id_detalle INT AUTO_INCREMENT PRIMARY KEY,
    id_factura INT NOT NULL,
    id_producto INT NULL,
    descripcion VARCHAR(200) NOT NULL,
    cantidad DECIMAL(10,2) NOT NULL CHECK (cantidad > 0),
    precio_unitario DECIMAL(12,2) NOT NULL CHECK (precio_unitario >= 0),
    descuento DECIMAL(12,2) NOT NULL DEFAULT 0.00 CHECK (descuento >= 0),
    tasa_iva DECIMAL(5,2) NOT NULL DEFAULT 16.00 CHECK (tasa_iva >= 0),
    monto_iva DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    tasa_retencion DECIMAL(5,2) NOT NULL DEFAULT 0.00 CHECK (tasa_retencion >= 0),
    monto_retencion DECIMAL(12,2) NOT NULL DEFAULT 0.00,
    importe DECIMAL(12,2) NOT NULL,
    CONSTRAINT fk_detalle_factura FOREIGN KEY (id_factura) REFERENCES facturas(id_factura) ON DELETE CASCADE,
    CONSTRAINT fk_detalle_producto FOREIGN KEY (id_producto) REFERENCES productos_servicios(id_producto)
) ENGINE=InnoDB;

CREATE TABLE pagos (
    id_pago INT AUTO_INCREMENT PRIMARY KEY,
    id_factura INT NOT NULL,
    id_usuario INT NOT NULL,
    fecha_pago DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    monto DECIMAL(12,2) NOT NULL CHECK (monto > 0),
    forma_pago VARCHAR(10) NOT NULL,
    referencia VARCHAR(100) NULL,
    num_parcialidad INT NOT NULL DEFAULT 1,
    uuid_complemento VARCHAR(36) NULL UNIQUE,
    notas VARCHAR(255) NULL,
    CONSTRAINT fk_pagos_factura FOREIGN KEY (id_factura) REFERENCES facturas(id_factura),
    CONSTRAINT fk_pagos_usuario FOREIGN KEY (id_usuario) REFERENCES usuarios(id_usuario)
) ENGINE=InnoDB;

CREATE TABLE bitacora_auditoria (
    id_evento BIGINT AUTO_INCREMENT PRIMARY KEY,
    id_usuario INT NULL,
    actor_resumen VARCHAR(150) NULL,
    accion VARCHAR(80) NOT NULL,
    entidad VARCHAR(50) NOT NULL,
    id_registro VARCHAR(50) NULL,
    detalle TEXT NULL,
    ip_origen VARCHAR(45) NULL,
    fecha_evento TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_bitacora_usuario FOREIGN KEY (id_usuario) REFERENCES usuarios(id_usuario)
) ENGINE=InnoDB;

CREATE INDEX idx_facturas_fecha ON facturas(fecha_emision);
CREATE INDEX idx_facturas_estado ON facturas(estado);
CREATE INDEX idx_bitacora_fecha ON bitacora_auditoria(fecha_evento);