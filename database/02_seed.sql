SET NAMES utf8mb4;
USE facturpro_db;

INSERT INTO roles (nombre, descripcion) VALUES
('Administrador', 'Control total del sistema, usuarios, catálogos y bitácora'),
('Facturista', 'Emisión, timbrado, cancelación, catálogos y registro de pagos'),
('Consulta', 'Solo lectura del tablero, comprobantes y reportes');

-- Nota para Backend: reemplazar los valores de password_hash por hashes bcrypt reales al activar login
INSERT INTO usuarios (id_rol, nombre_completo, email, password_hash, activo) VALUES
(1, 'Carlos Mendoza', 'admin@facturpro.mx', 'Admin123*', 1),
(2, 'Laura Sánchez', 'facturista@facturpro.mx', 'Fact123*', 1),
(3, 'Roberto Díaz', 'consulta@facturpro.mx', 'Cons123*', 1);

INSERT INTO empresa_emisora (rfc, razon_social, regimen_fiscal, codigo_postal, domicilio_fiscal, email_contacto) VALUES
('FPR260101AB0', 'FacturPro Enterprise S.A. de C.V.', '601', '08400', 'Ciudad de México, México', 'facturacion@facturpro.mx');

INSERT INTO impuestos (nombre, tipo, clave_sat, tasa) VALUES
('IVA 16%', 'TRASLADO', '002', 0.1600),
('IVA 0%', 'TRASLADO', '002', 0.0000),
('ISR Retenido 1.25%', 'RETENCION', '001', 0.0125);

INSERT INTO clientes (rfc, razon_social, regimen_fiscal, codigo_postal, email) VALUES
('GRU980412AB1', 'Grupo Industrial del Centro S.A. de C.V.', '601', '06600', 'cxp@grupoindustrial.mx'),
('LOG020915XY9', 'Logística y Distribución Metropolitana S.A.', '601', '54000', 'facturas@logistica-metro.com');

INSERT INTO productos_servicios (clave_sat, clave_unidad, descripcion, precio_unitario, tasa_iva, id_impuesto) VALUES
('81111500', 'E48', 'Licenciamiento y soporte de software empresarial', 25000.00, 16.00, 1),
('78101800', 'E48', 'Servicio de distribución y logística regional', 14500.00, 16.00, 1);

INSERT INTO series_folios (id_empresa, serie, descripcion, tipo_comprobante, folio_actual) VALUES
(1, 'INV', 'Serie principal corporativa', 'I', 1041),
(1, 'A', 'Serie A — Ingreso', 'I', 1041),
(1, 'B', 'Serie B — Sucursal Norte', 'I', 218),
(1, 'NC', 'Notas de crédito', 'E', 0),
(1, 'PAG', 'Complementos de pago', 'P', 0);

INSERT INTO facturas (
    id_empresa, id_cliente, id_usuario, id_serie, folio, folio_completo,
    tipo_comprobante, fecha_emision, forma_pago, metodo_pago, uso_cfdi,
    correo_envio, subtotal, descuento, total_iva, total_retenciones, total,
    saldo_pendiente, estado, uuid_fiscal
) VALUES
(1, 1, 1, 1, 1040, 'INV-1040', 'I', '2026-11-18 10:00:00', '99', 'PPD', 'G03', 'cxp@grupoindustrial.mx', 50000.00, 1000.00, 7840.00, 40.00, 56800.00, 16800.00, 'TIMBRADA', '8F4E2A10-9C3B-4D1E-A771-112233445566'),
(1, 2, 1, 1, 1041, 'INV-1041', 'I', '2026-11-21 12:30:00', '03', 'PUE', 'G03', 'facturas@logistica-metro.com', 14500.00, 0.00, 2320.00, 0.00, 16820.00, 0.00, 'PAGADA', '3A1B9C7D-4E2F-48A1-9B0C-77889900AABB');

INSERT INTO detalle_factura (
    id_factura, id_producto, descripcion, cantidad, precio_unitario,
    descuento, tasa_iva, monto_iva, tasa_retencion, monto_retencion, importe
) VALUES
(1, 1, 'Licenciamiento y soporte de software empresarial', 2.00, 25000.00, 1000.00, 16.00, 7840.00, 0.08, 40.00, 50000.00),
(2, 2, 'Servicio de distribución y logística regional', 1.00, 14500.00, 0.00, 16.00, 2320.00, 0.00, 0.00, 14500.00);

INSERT INTO pagos (id_factura, id_usuario, fecha_pago, monto, forma_pago, num_parcialidad, notas) VALUES
(1, 2, '2026-11-23 11:02:00', 40000.00, '03', 1, 'Abono inicial aplicado a INV-1040');

INSERT INTO bitacora_auditoria (id_usuario, actor_resumen, accion, entidad, id_registro, detalle, fecha_evento) VALUES
(1, 'Carlos Mendoza (Administrador)', 'EMISION_CFDI', 'facturas', 'INV-1041', 'Factura INV-1041 timbrada por $16,820.00 MXN.', '2026-11-23 10:15:00'),
(2, 'Laura Sánchez (Facturista)', 'PAGO_REGISTRADO', 'pagos', 'INV-1040', 'Abono de $40,000.00 MXN aplicado a INV-1040. Saldo restante: $16,800.00 MXN.', '2026-11-23 11:02:00');