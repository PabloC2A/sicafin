-- SQLite v11 -> v12: Sistema de Capacidades Institucionales, Permisos Ubicuos y Rol Operador Integral
CREATE TABLE IF NOT EXISTS cfg_capacidad (
    capacidad_id TEXT PRIMARY KEY CHECK (length(capacidad_id) = 36),
    codigo TEXT NOT NULL UNIQUE CHECK (length(trim(codigo)) > 0 AND length(codigo) <= 60),
    nombre TEXT NOT NULL CHECK (length(trim(nombre)) > 0 AND length(nombre) <= 150),
    categoria TEXT NOT NULL CHECK (categoria IN ('NUCLEO', 'CONFIGURABLE', 'TRANSVERSAL', 'COMPLEMENTARIA', 'EXTERNA')),
    puede_deshabilitarse INTEGER NOT NULL CHECK (puede_deshabilitarse IN (0, 1)),
    permite_modalidad_externa INTEGER NOT NULL CHECK (permite_modalidad_externa IN (0, 1)),
    descripcion TEXT NOT NULL CHECK (length(trim(descripcion)) > 0 AND length(descripcion) <= 500)
) STRICT;

CREATE TABLE IF NOT EXISTS cfg_capacidad_institucion (
    capacidad_institucion_id TEXT PRIMARY KEY CHECK (length(capacidad_institucion_id) = 36),
    capacidad_id TEXT NOT NULL UNIQUE CHECK (length(capacidad_id) = 36),
    estado TEXT NOT NULL CHECK (estado IN ('NO_CONFIGURADA', 'CONFIGURACION', 'ACTIVA', 'EN_LIQUIDACION', 'SOLO_CONSULTA', 'DESHABILITADA')),
    modalidad TEXT NOT NULL DEFAULT 'INTERNA' CHECK (modalidad IN ('INTERNA', 'EXTERNA')),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    vigente_hasta TEXT CHECK (vigente_hasta IS NULL OR (date(vigente_hasta) IS vigente_hasta AND vigente_hasta >= vigente_desde)),
    motivo_cambio TEXT CHECK (motivo_cambio IS NULL OR length(motivo_cambio) <= 500),
    actualizado_por TEXT CHECK (actualizado_por IS NULL OR length(actualizado_por) = 36),
    actualizado_en TEXT NOT NULL CHECK (length(trim(actualizado_en)) > 0),
    FOREIGN KEY (capacidad_id) REFERENCES cfg_capacidad (capacidad_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (actualizado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;

CREATE INDEX IF NOT EXISTS idx_cfg_capacidad_categoria ON cfg_capacidad (categoria);
CREATE INDEX IF NOT EXISTS idx_cfg_capacidad_institucion_estado ON cfg_capacidad_institucion (estado);

INSERT OR IGNORE INTO cfg_capacidad (capacidad_id, codigo, nombre, categoria, puede_deshabilitarse, permite_modalidad_externa, descripcion) VALUES ('01920000-0000-7000-8000-00000000c001', 'SOCIOS', 'Socios y membresía', 'NUCLEO', 0, 0, 'Registro de personas, admisión, cargos y liquidación de haberes.');
INSERT OR IGNORE INTO cfg_capacidad (capacidad_id, codigo, nombre, categoria, puede_deshabilitarse, permite_modalidad_externa, descripcion) VALUES ('01920000-0000-7000-8000-00000000c002', 'AHORRO', 'Ahorro y captaciones', 'NUCLEO', 0, 0, 'Productos de ahorro, contratos, depósitos, retiros e intereses.');
INSERT OR IGNORE INTO cfg_capacidad (capacidad_id, codigo, nombre, categoria, puede_deshabilitarse, permite_modalidad_externa, descripcion) VALUES ('01920000-0000-7000-8000-00000000c003', 'CREDITO', 'Crédito y cartera', 'NUCLEO', 0, 0, 'Productos de crédito, solicitudes, desembolsos, tablas y cobros.');
INSERT OR IGNORE INTO cfg_capacidad (capacidad_id, codigo, nombre, categoria, puede_deshabilitarse, permite_modalidad_externa, descripcion) VALUES ('01920000-0000-7000-8000-00000000c004', 'RECAUDACION', 'Recaudación compuesta', 'NUCLEO', 0, 0, 'Distribución y aplicación de pagos multifuente.');
INSERT OR IGNORE INTO cfg_capacidad (capacidad_id, codigo, nombre, categoria, puede_deshabilitarse, permite_modalidad_externa, descripcion) VALUES ('01920000-0000-7000-8000-00000000c005', 'CAJA_OPERATIVA', 'Caja y ventanilla', 'NUCLEO', 0, 0, 'Turnos de caja, bóveda, arqueos y efectivo operativo.');
INSERT OR IGNORE INTO cfg_capacidad (capacidad_id, codigo, nombre, categoria, puede_deshabilitarse, permite_modalidad_externa, descripcion) VALUES ('01920000-0000-7000-8000-00000000c006', 'TESORERIA', 'Tesorería y bancos', 'NUCLEO', 0, 0, 'Cuentas institucionales, órdenes de pago/ingreso y conciliación bancaria.');
INSERT OR IGNORE INTO cfg_capacidad (capacidad_id, codigo, nombre, categoria, puede_deshabilitarse, permite_modalidad_externa, descripcion) VALUES ('01920000-0000-7000-8000-00000000c007', 'CONTABILIDAD', 'Contabilidad integrada', 'NUCLEO', 0, 0, 'Plan de cuentas, matrices contables, asientos, cuadre y cierres.');
INSERT OR IGNORE INTO cfg_capacidad (capacidad_id, codigo, nombre, categoria, puede_deshabilitarse, permite_modalidad_externa, descripcion) VALUES ('01920000-0000-7000-8000-00000000c008', 'DOCUMENTOS', 'Gestión documental financiera', 'NUCLEO', 0, 0, 'Expedientes, documentos fuente generados, firmados y recibidos.');
INSERT OR IGNORE INTO cfg_capacidad (capacidad_id, codigo, nombre, categoria, puede_deshabilitarse, permite_modalidad_externa, descripcion) VALUES ('01920000-0000-7000-8000-00000000c009', 'REPORTES', 'Reportería financiera y regulatoria', 'NUCLEO', 0, 0, 'Estados financieros, reportes contables y estructuras SEPS/UAFE.');
INSERT OR IGNORE INTO cfg_capacidad (capacidad_id, codigo, nombre, categoria, puede_deshabilitarse, permite_modalidad_externa, descripcion) VALUES ('01920000-0000-7000-8000-00000000c010', 'SEGURIDAD', 'Seguridad y control de acceso', 'TRANSVERSAL', 0, 0, 'Autenticación, permisos efectivos, doble aprobación y cifrado.');
INSERT OR IGNORE INTO cfg_capacidad (capacidad_id, codigo, nombre, categoria, puede_deshabilitarse, permite_modalidad_externa, descripcion) VALUES ('01920000-0000-7000-8000-00000000c011', 'PROTECCION_DATOS', 'Protección de datos (LOPDP)', 'TRANSVERSAL', 0, 0, 'Consentimientos, derechos del titular y trazabilidad de privacidad.');
INSERT OR IGNORE INTO cfg_capacidad (capacidad_id, codigo, nombre, categoria, puede_deshabilitarse, permite_modalidad_externa, descripcion) VALUES ('01920000-0000-7000-8000-00000000c012', 'HISTORIAL_AUDITORIA', 'Historial de auditoría operativa', 'TRANSVERSAL', 0, 0, 'Bitácora encadenada por hash y registro funcional de operaciones.');
INSERT OR IGNORE INTO cfg_capacidad (capacidad_id, codigo, nombre, categoria, puede_deshabilitarse, permite_modalidad_externa, descripcion) VALUES ('01920000-0000-7000-8000-00000000c013', 'APORTACIONES', 'Certificados de aportación', 'CONFIGURABLE', 1, 0, 'Productos patrimoniales, certificados y remanentes de aportación.');
INSERT OR IGNORE INTO cfg_capacidad (capacidad_id, codigo, nombre, categoria, puede_deshabilitarse, permite_modalidad_externa, descripcion) VALUES ('01920000-0000-7000-8000-00000000c014', 'FONDOS_INSTITUCIONALES', 'Fondos institucionales', 'CONFIGURABLE', 1, 0, 'Fondos de mortuoria, solidaridad, reserva y beneficios.');
INSERT OR IGNORE INTO cfg_capacidad (capacidad_id, codigo, nombre, categoria, puede_deshabilitarse, permite_modalidad_externa, descripcion) VALUES ('01920000-0000-7000-8000-00000000c015', 'GARANTIAS', 'Garantías crediticias', 'CONFIGURABLE', 1, 0, 'Garantías personales, reales y liberación de respaldos.');
INSERT OR IGNORE INTO cfg_capacidad (capacidad_id, codigo, nombre, categoria, puede_deshabilitarse, permite_modalidad_externa, descripcion) VALUES ('01920000-0000-7000-8000-00000000c016', 'INVERSIONES', 'Inversiones financieras', 'CONFIGURABLE', 1, 0, 'Colocaciones en entidades financieras y liquidación de rendimientos.');
INSERT OR IGNORE INTO cfg_capacidad (capacidad_id, codigo, nombre, categoria, puede_deshabilitarse, permite_modalidad_externa, descripcion) VALUES ('01920000-0000-7000-8000-00000000c017', 'COBRANZA', 'Gestión de cobranza y recuperación', 'CONFIGURABLE', 1, 0, 'Seguimiento de cartera vencida, acuerdos y medidas de alivio.');
INSERT OR IGNORE INTO cfg_capacidad (capacidad_id, codigo, nombre, categoria, puede_deshabilitarse, permite_modalidad_externa, descripcion) VALUES ('01920000-0000-7000-8000-00000000c018', 'PREVENCION_LAVADO', 'Prevención de lavado (PLA/FT)', 'CONFIGURABLE', 1, 1, 'Umbrales de licitud, alertas, ROS y RESU.');
INSERT OR IGNORE INTO cfg_capacidad (capacidad_id, codigo, nombre, categoria, puede_deshabilitarse, permite_modalidad_externa, descripcion) VALUES ('01920000-0000-7000-8000-00000000c019', 'PRESUPUESTO', 'Presupuesto institucional', 'COMPLEMENTARIA', 1, 1, 'Formulación, reformas y ejecución presupuestaria.');
INSERT OR IGNORE INTO cfg_capacidad (capacidad_id, codigo, nombre, categoria, puede_deshabilitarse, permite_modalidad_externa, descripcion) VALUES ('01920000-0000-7000-8000-00000000c020', 'NOMINA', 'Nómina y rol de pagos', 'COMPLEMENTARIA', 1, 1, 'Liquidación de remuneraciones de empleados internos.');
INSERT OR IGNORE INTO cfg_capacidad (capacidad_id, codigo, nombre, categoria, puede_deshabilitarse, permite_modalidad_externa, descripcion) VALUES ('01920000-0000-7000-8000-00000000c021', 'GOBIERNO', 'Gestión administrativa de gobierno', 'EXTERNA', 1, 1, 'Órganos, sesiones, quórum y dignatarios gestionados internamente.');
INSERT OR IGNORE INTO cfg_capacidad (capacidad_id, codigo, nombre, categoria, puede_deshabilitarse, permite_modalidad_externa, descripcion) VALUES ('01920000-0000-7000-8000-00000000c022', 'AUDITORIA_INTERNA', 'Gestión administrativa de auditoría interna', 'EXTERNA', 1, 1, 'Planes de auditoría, hallazgos y planes de acción administrativos.');
INSERT OR IGNORE INTO cfg_capacidad (capacidad_id, codigo, nombre, categoria, puede_deshabilitarse, permite_modalidad_externa, descripcion) VALUES ('01920000-0000-7000-8000-00000000c023', 'GESTION_NORMATIVA', 'Biblioteca normativa interna', 'EXTERNA', 1, 1, 'Jerarquía legal, artículos y resolución de conflictos normativos.');

INSERT OR IGNORE INTO cfg_capacidad_institucion (capacidad_institucion_id, capacidad_id, estado, modalidad, vigente_desde, actualizado_en) VALUES ('01920000-0000-7000-8000-00000000d001', '01920000-0000-7000-8000-00000000c001', 'ACTIVA', 'INTERNA', '2026-01-01', '2026-12-14T00:00:00.000Z');
INSERT OR IGNORE INTO cfg_capacidad_institucion (capacidad_institucion_id, capacidad_id, estado, modalidad, vigente_desde, actualizado_en) VALUES ('01920000-0000-7000-8000-00000000d002', '01920000-0000-7000-8000-00000000c002', 'ACTIVA', 'INTERNA', '2026-01-01', '2026-12-14T00:00:00.000Z');
INSERT OR IGNORE INTO cfg_capacidad_institucion (capacidad_institucion_id, capacidad_id, estado, modalidad, vigente_desde, actualizado_en) VALUES ('01920000-0000-7000-8000-00000000d003', '01920000-0000-7000-8000-00000000c003', 'ACTIVA', 'INTERNA', '2026-01-01', '2026-12-14T00:00:00.000Z');
INSERT OR IGNORE INTO cfg_capacidad_institucion (capacidad_institucion_id, capacidad_id, estado, modalidad, vigente_desde, actualizado_en) VALUES ('01920000-0000-7000-8000-00000000d004', '01920000-0000-7000-8000-00000000c004', 'ACTIVA', 'INTERNA', '2026-01-01', '2026-12-14T00:00:00.000Z');
INSERT OR IGNORE INTO cfg_capacidad_institucion (capacidad_institucion_id, capacidad_id, estado, modalidad, vigente_desde, actualizado_en) VALUES ('01920000-0000-7000-8000-00000000d005', '01920000-0000-7000-8000-00000000c005', 'ACTIVA', 'INTERNA', '2026-01-01', '2026-12-14T00:00:00.000Z');
INSERT OR IGNORE INTO cfg_capacidad_institucion (capacidad_institucion_id, capacidad_id, estado, modalidad, vigente_desde, actualizado_en) VALUES ('01920000-0000-7000-8000-00000000d006', '01920000-0000-7000-8000-00000000c006', 'ACTIVA', 'INTERNA', '2026-01-01', '2026-12-14T00:00:00.000Z');
INSERT OR IGNORE INTO cfg_capacidad_institucion (capacidad_institucion_id, capacidad_id, estado, modalidad, vigente_desde, actualizado_en) VALUES ('01920000-0000-7000-8000-00000000d007', '01920000-0000-7000-8000-00000000c007', 'ACTIVA', 'INTERNA', '2026-01-01', '2026-12-14T00:00:00.000Z');
INSERT OR IGNORE INTO cfg_capacidad_institucion (capacidad_institucion_id, capacidad_id, estado, modalidad, vigente_desde, actualizado_en) VALUES ('01920000-0000-7000-8000-00000000d008', '01920000-0000-7000-8000-00000000c008', 'ACTIVA', 'INTERNA', '2026-01-01', '2026-12-14T00:00:00.000Z');
INSERT OR IGNORE INTO cfg_capacidad_institucion (capacidad_institucion_id, capacidad_id, estado, modalidad, vigente_desde, actualizado_en) VALUES ('01920000-0000-7000-8000-00000000d009', '01920000-0000-7000-8000-00000000c009', 'ACTIVA', 'INTERNA', '2026-01-01', '2026-12-14T00:00:00.000Z');
INSERT OR IGNORE INTO cfg_capacidad_institucion (capacidad_institucion_id, capacidad_id, estado, modalidad, vigente_desde, actualizado_en) VALUES ('01920000-0000-7000-8000-00000000d010', '01920000-0000-7000-8000-00000000c010', 'ACTIVA', 'INTERNA', '2026-01-01', '2026-12-14T00:00:00.000Z');
INSERT OR IGNORE INTO cfg_capacidad_institucion (capacidad_institucion_id, capacidad_id, estado, modalidad, vigente_desde, actualizado_en) VALUES ('01920000-0000-7000-8000-00000000d011', '01920000-0000-7000-8000-00000000c011', 'ACTIVA', 'INTERNA', '2026-01-01', '2026-12-14T00:00:00.000Z');
INSERT OR IGNORE INTO cfg_capacidad_institucion (capacidad_institucion_id, capacidad_id, estado, modalidad, vigente_desde, actualizado_en) VALUES ('01920000-0000-7000-8000-00000000d012', '01920000-0000-7000-8000-00000000c012', 'ACTIVA', 'INTERNA', '2026-01-01', '2026-12-14T00:00:00.000Z');
INSERT OR IGNORE INTO cfg_capacidad_institucion (capacidad_institucion_id, capacidad_id, estado, modalidad, vigente_desde, actualizado_en) VALUES ('01920000-0000-7000-8000-00000000d013', '01920000-0000-7000-8000-00000000c013', 'ACTIVA', 'INTERNA', '2026-01-01', '2026-12-14T00:00:00.000Z');
INSERT OR IGNORE INTO cfg_capacidad_institucion (capacidad_institucion_id, capacidad_id, estado, modalidad, vigente_desde, actualizado_en) VALUES ('01920000-0000-7000-8000-00000000d014', '01920000-0000-7000-8000-00000000c014', 'ACTIVA', 'INTERNA', '2026-01-01', '2026-12-14T00:00:00.000Z');
INSERT OR IGNORE INTO cfg_capacidad_institucion (capacidad_institucion_id, capacidad_id, estado, modalidad, vigente_desde, actualizado_en) VALUES ('01920000-0000-7000-8000-00000000d015', '01920000-0000-7000-8000-00000000c015', 'ACTIVA', 'INTERNA', '2026-01-01', '2026-12-14T00:00:00.000Z');
INSERT OR IGNORE INTO cfg_capacidad_institucion (capacidad_institucion_id, capacidad_id, estado, modalidad, vigente_desde, actualizado_en) VALUES ('01920000-0000-7000-8000-00000000d016', '01920000-0000-7000-8000-00000000c016', 'ACTIVA', 'INTERNA', '2026-01-01', '2026-12-14T00:00:00.000Z');
INSERT OR IGNORE INTO cfg_capacidad_institucion (capacidad_institucion_id, capacidad_id, estado, modalidad, vigente_desde, actualizado_en) VALUES ('01920000-0000-7000-8000-00000000d017', '01920000-0000-7000-8000-00000000c017', 'ACTIVA', 'INTERNA', '2026-01-01', '2026-12-14T00:00:00.000Z');
INSERT OR IGNORE INTO cfg_capacidad_institucion (capacidad_institucion_id, capacidad_id, estado, modalidad, vigente_desde, actualizado_en) VALUES ('01920000-0000-7000-8000-00000000d018', '01920000-0000-7000-8000-00000000c018', 'ACTIVA', 'INTERNA', '2026-01-01', '2026-12-14T00:00:00.000Z');
INSERT OR IGNORE INTO cfg_capacidad_institucion (capacidad_institucion_id, capacidad_id, estado, modalidad, vigente_desde, actualizado_en) VALUES ('01920000-0000-7000-8000-00000000d019', '01920000-0000-7000-8000-00000000c019', 'DESHABILITADA', 'EXTERNA', '2026-01-01', '2026-12-14T00:00:00.000Z');
INSERT OR IGNORE INTO cfg_capacidad_institucion (capacidad_institucion_id, capacidad_id, estado, modalidad, vigente_desde, actualizado_en) VALUES ('01920000-0000-7000-8000-00000000d020', '01920000-0000-7000-8000-00000000c020', 'DESHABILITADA', 'EXTERNA', '2026-01-01', '2026-12-14T00:00:00.000Z');
INSERT OR IGNORE INTO cfg_capacidad_institucion (capacidad_institucion_id, capacidad_id, estado, modalidad, vigente_desde, actualizado_en) VALUES ('01920000-0000-7000-8000-00000000d021', '01920000-0000-7000-8000-00000000c021', 'DESHABILITADA', 'EXTERNA', '2026-01-01', '2026-12-14T00:00:00.000Z');
INSERT OR IGNORE INTO cfg_capacidad_institucion (capacidad_institucion_id, capacidad_id, estado, modalidad, vigente_desde, actualizado_en) VALUES ('01920000-0000-7000-8000-00000000d022', '01920000-0000-7000-8000-00000000c022', 'DESHABILITADA', 'EXTERNA', '2026-01-01', '2026-12-14T00:00:00.000Z');
INSERT OR IGNORE INTO cfg_capacidad_institucion (capacidad_institucion_id, capacidad_id, estado, modalidad, vigente_desde, actualizado_en) VALUES ('01920000-0000-7000-8000-00000000d023', '01920000-0000-7000-8000-00000000c023', 'DESHABILITADA', 'EXTERNA', '2026-01-01', '2026-12-14T00:00:00.000Z');

INSERT OR IGNORE INTO aud_rol (rol_id, nombre) VALUES ('01920000-0000-7000-8000-00000000a100', 'OPERADOR_INTEGRAL');
INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES ('a07564e0-6d4c-5561-9aa2-8530b9132c29', 'institucion.configurar_capacidades', 0);
INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES ('a07564e0-6d4c-5561-9aa2-8530b9132c29', 'auditoria.consultar', 0);
INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES ('a07564e0-6d4c-5561-9aa2-8530b9132c29', 'auditoria.ver_detalle', 0);
INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES ('a07564e0-6d4c-5561-9aa2-8530b9132c29', 'auditoria.exportar', 0);
INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES ('a07564e0-6d4c-5561-9aa2-8530b9132c29', 'auditoria.verificar_integridad', 0);
INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES ('52eb93ee-18da-5c06-bc11-6359f09e6550', 'auditoria.consultar', 0);
INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES ('52eb93ee-18da-5c06-bc11-6359f09e6550', 'auditoria.ver_detalle', 0);
INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES ('52eb93ee-18da-5c06-bc11-6359f09e6550', 'auditoria.exportar', 0);
INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES ('52eb93ee-18da-5c06-bc11-6359f09e6550', 'auditoria.verificar_integridad', 0);

INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
SELECT '01920000-0000-7000-8000-00000000a100', permiso, 0
FROM aud_rol_permiso
WHERE rol_id <> '52eb93ee-18da-5c06-bc11-6359f09e6550';

CREATE TRIGGER IF NOT EXISTS trg_cfg_capacidad__no_delete BEFORE DELETE ON cfg_capacidad
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-002: no se puede eliminar registros del catálogo de capacidades');
END;

CREATE TRIGGER IF NOT EXISTS trg_cfg_capacidad_institucion__no_delete BEFORE DELETE ON cfg_capacidad_institucion
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-002: no se puede eliminar registros de configuración de capacidades institucionales');
END;

CREATE TRIGGER IF NOT EXISTS trg_cfg_capacidad__aud_insert AFTER INSERT ON cfg_capacidad
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cfg_capacidad', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cfg_capacidad|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.capacidad_id AS TEXT) AS rid,
               NULL AS ant, json_object('capacidad_id', NEW.capacidad_id, 'codigo', NEW.codigo, 'nombre', NEW.nombre, 'categoria', NEW.categoria, 'puede_deshabilitarse', NEW.puede_deshabilitarse, 'permite_modalidad_externa', NEW.permite_modalidad_externa) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_cfg_capacidad__aud_update AFTER UPDATE ON cfg_capacidad
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cfg_capacidad', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cfg_capacidad|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.capacidad_id AS TEXT) AS rid,
               json_object('capacidad_id', OLD.capacidad_id, 'codigo', OLD.codigo, 'nombre', OLD.nombre, 'categoria', OLD.categoria, 'puede_deshabilitarse', OLD.puede_deshabilitarse, 'permite_modalidad_externa', OLD.permite_modalidad_externa) AS ant,
               json_object('capacidad_id', NEW.capacidad_id, 'codigo', NEW.codigo, 'nombre', NEW.nombre, 'categoria', NEW.categoria, 'puede_deshabilitarse', NEW.puede_deshabilitarse, 'permite_modalidad_externa', NEW.permite_modalidad_externa) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_cfg_capacidad_institucion__aud_insert AFTER INSERT ON cfg_capacidad_institucion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cfg_capacidad_institucion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cfg_capacidad_institucion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.capacidad_institucion_id AS TEXT) AS rid,
               NULL AS ant, json_object('capacidad_institucion_id', NEW.capacidad_institucion_id, 'capacidad_id', NEW.capacidad_id, 'estado', NEW.estado, 'modalidad', NEW.modalidad, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'motivo_cambio', NEW.motivo_cambio, 'actualizado_por', NEW.actualizado_por, 'actualizado_en', NEW.actualizado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_cfg_capacidad_institucion__aud_update AFTER UPDATE ON cfg_capacidad_institucion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cfg_capacidad_institucion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cfg_capacidad_institucion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.capacidad_institucion_id AS TEXT) AS rid,
               json_object('capacidad_institucion_id', OLD.capacidad_institucion_id, 'capacidad_id', OLD.capacidad_id, 'estado', OLD.estado, 'modalidad', OLD.modalidad, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'motivo_cambio', OLD.motivo_cambio, 'actualizado_por', OLD.actualizado_por, 'actualizado_en', OLD.actualizado_en) AS ant,
               json_object('capacidad_institucion_id', NEW.capacidad_institucion_id, 'capacidad_id', NEW.capacidad_id, 'estado', NEW.estado, 'modalidad', NEW.modalidad, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'motivo_cambio', NEW.motivo_cambio, 'actualizado_por', NEW.actualizado_por, 'actualizado_en', NEW.actualizado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;
