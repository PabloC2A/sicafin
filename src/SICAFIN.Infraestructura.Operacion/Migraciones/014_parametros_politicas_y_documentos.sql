-- SQLite v13 -> v14: Parámetros Institucionales Versionados, Políticas Documentales fuera de PLA y Gestión Documental Financiera
CREATE TABLE IF NOT EXISTS cfg_parametro_institucional (
    parametro_institucional_id TEXT PRIMARY KEY CHECK (length(parametro_institucional_id) = 36),
    codigo TEXT NOT NULL CHECK (length(trim(codigo)) > 0 AND length(codigo) <= 200),
    valor INTEGER NOT NULL CHECK (valor >= 0),
    unidad TEXT NOT NULL CHECK (length(trim(unidad)) > 0 AND length(unidad) <= 200),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    vigente_hasta TEXT CHECK (vigente_hasta IS NULL OR (date(vigente_hasta) IS vigente_hasta AND vigente_hasta >= vigente_desde)),
    referencia_origen TEXT CHECK (referencia_origen IS NULL OR length(referencia_origen) <= 300),
    autorizacion_id TEXT CHECK (autorizacion_id IS NULL OR length(autorizacion_id) = 36),
    registrado_por TEXT NOT NULL CHECK (length(registrado_por) = 36),
    registrado_en TEXT NOT NULL CHECK (length(trim(registrado_en)) > 0),
    UNIQUE (codigo, vigente_desde),
    FOREIGN KEY (autorizacion_id) REFERENCES aut_referencia_autorizacion (autorizacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (registrado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;

CREATE INDEX IF NOT EXISTS idx_cfg_parametro_codigo_vigencia ON cfg_parametro_institucional (codigo, vigente_desde DESC);

CREATE TRIGGER IF NOT EXISTS trg_cfg_parametro_institucional__no_delete BEFORE DELETE ON cfg_parametro_institucional
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-002: no se puede eliminar parámetros institucionales versionados');
END;

CREATE TRIGGER IF NOT EXISTS trg_cfg_parametro_institucional__aud_insert AFTER INSERT ON cfg_parametro_institucional
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cfg_parametro_institucional', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cfg_parametro_institucional|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.parametro_institucional_id AS TEXT) AS rid,
               NULL AS ant, json_object('parametro_institucional_id', NEW.parametro_institucional_id, 'codigo', NEW.codigo, 'valor', NEW.valor, 'unidad', NEW.unidad, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'autorizacion_id', NEW.autorizacion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_cfg_parametro_institucional__aud_update AFTER UPDATE ON cfg_parametro_institucional
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cfg_parametro_institucional', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cfg_parametro_institucional|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.parametro_institucional_id AS TEXT) AS rid,
               json_object('parametro_institucional_id', OLD.parametro_institucional_id, 'codigo', OLD.codigo, 'valor', OLD.valor, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta) AS ant,
               json_object('parametro_institucional_id', NEW.parametro_institucional_id, 'codigo', NEW.codigo, 'valor', NEW.valor, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TABLE IF NOT EXISTS doc_politica_institucional (
    politica_id TEXT PRIMARY KEY CHECK (length(politica_id) = 36),
    codigo TEXT NOT NULL UNIQUE CHECK (length(trim(codigo)) > 0 AND length(codigo) <= 80),
    ambito TEXT NOT NULL CHECK (ambito IN ('CREDITO', 'CAPTACIONES', 'TESORERIA', 'CONTABILIDAD', 'PLA', 'OPERACION', 'GENERAL')),
    nombre TEXT NOT NULL CHECK (length(trim(nombre)) > 0 AND length(nombre) <= 200),
    estado TEXT NOT NULL DEFAULT 'ACTIVA' CHECK (estado IN ('ACTIVA', 'INACTIVA'))
) STRICT;

CREATE TABLE IF NOT EXISTS doc_version_politica (
    version_politica_id TEXT PRIMARY KEY CHECK (length(version_politica_id) = 36),
    politica_id TEXT NOT NULL CHECK (length(politica_id) = 36),
    numero_version INTEGER NOT NULL CHECK (numero_version >= 1),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    vigente_hasta TEXT CHECK (vigente_hasta IS NULL OR (date(vigente_hasta) IS vigente_hasta AND vigente_hasta >= vigente_desde)),
    autorizacion_id TEXT CHECK (autorizacion_id IS NULL OR length(autorizacion_id) = 36),
    archivo_id TEXT CHECK (archivo_id IS NULL OR length(archivo_id) = 36),
    resumen_cambios TEXT CHECK (resumen_cambios IS NULL OR length(resumen_cambios) <= 1000),
    registrado_por TEXT NOT NULL CHECK (length(registrado_por) = 36),
    registrado_en TEXT NOT NULL CHECK (length(trim(registrado_en)) > 0),
    UNIQUE (politica_id, numero_version),
    FOREIGN KEY (politica_id) REFERENCES doc_politica_institucional (politica_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (autorizacion_id) REFERENCES aut_referencia_autorizacion (autorizacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (registrado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;

CREATE INDEX IF NOT EXISTS idx_doc_version_politica_vigencia ON doc_version_politica (politica_id, vigente_desde DESC);

CREATE TRIGGER IF NOT EXISTS trg_doc_politica_institucional__no_delete BEFORE DELETE ON doc_politica_institucional
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-002: no se puede eliminar políticas institucionales');
END;

CREATE TRIGGER IF NOT EXISTS trg_doc_version_politica__no_delete BEFORE DELETE ON doc_version_politica
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-002: no se puede eliminar versiones de políticas institucionales');
END;

CREATE TRIGGER IF NOT EXISTS trg_doc_version_politica__aud_insert AFTER INSERT ON doc_version_politica
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'doc_version_politica', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|doc_version_politica|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.version_politica_id AS TEXT) AS rid,
               NULL AS ant, json_object('version_politica_id', NEW.version_politica_id, 'politica_id', NEW.politica_id, 'numero_version', NEW.numero_version, 'vigente_desde', NEW.vigente_desde, 'autorizacion_id', NEW.autorizacion_id, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TABLE IF NOT EXISTS doc_documento_financiero (
    documento_id TEXT PRIMARY KEY CHECK (length(documento_id) = 36),
    archivo_id TEXT NOT NULL CHECK (length(archivo_id) = 36),
    categoria_financiera TEXT NOT NULL CHECK (categoria_financiera IN (
        'CEDULA', 'CERTIFICADO_LABORAL', 'JUSTIFICACION_INGRESOS', 'COMPROBANTE_DOMICILIO',
        'FICHA_SOCIO', 'SOLICITUD_INGRESO', 'CONSENTIMIENTO_LOPDP', 'CONTRATO_AHORRO',
        'CONTRATO_CREDITO', 'PAGARE', 'TABLA_AMORTIZACION', 'CERTIFICADO_APORTACION',
        'COMPROBANTE_DEPOSITO', 'COMPROBANTE_RETIRO', 'COMPROBANTE_TRANSFERENCIA',
        'COMPROBANTE_PAGO', 'COMPROBANTE_DESEMBOLSO', 'COMPROBANTE_REVERSO',
        'COMPROBANTE_CONTABLE', 'ARQUEO_CIERRE', 'ESTADO_FINANCIERO',
        'AUTORIZACION_EXTERNA', 'GARANTIA', 'OTRO'
    )),
    origen TEXT NOT NULL CHECK (origen IN ('RECIBIDO', 'GENERADO')),
    estado_ciclo TEXT NOT NULL CHECK (estado_ciclo IN ('GENERADO', 'FIRMADO', 'VIGENTE', 'HISTORICO', 'ANULADO')),
    documento_origen_id TEXT CHECK (documento_origen_id IS NULL OR length(documento_origen_id) = 36),
    entidad_tipo TEXT NOT NULL CHECK (entidad_tipo IN (
        'PERSONA', 'SOCIO', 'CUENTA_AHORRO', 'CREDITO', 'APORTACION',
        'FONDO', 'TRANSACCION', 'ASIENTO', 'AUTORIZACION', 'INSTITUCION'
    )),
    entidad_id TEXT NOT NULL CHECK (length(entidad_id) = 36),
    numero_documento TEXT CHECK (numero_documento IS NULL OR length(numero_documento) <= 80),
    plantilla_version TEXT CHECK (plantilla_version IS NULL OR length(plantilla_version) <= 40),
    registrado_por TEXT NOT NULL CHECK (length(registrado_por) = 36),
    registrado_en TEXT NOT NULL CHECK (length(trim(registrado_en)) > 0),
    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (documento_origen_id) REFERENCES doc_documento_financiero (documento_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (registrado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;

CREATE INDEX IF NOT EXISTS idx_doc_documento_financiero_entidad ON doc_documento_financiero (entidad_tipo, entidad_id, registrado_en DESC);
CREATE INDEX IF NOT EXISTS idx_doc_documento_financiero_origen ON doc_documento_financiero (documento_origen_id);

CREATE TRIGGER IF NOT EXISTS trg_doc_documento_financiero__no_delete BEFORE DELETE ON doc_documento_financiero
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-002: no se puede eliminar documentos financieros archivados');
END;

CREATE TRIGGER IF NOT EXISTS trg_doc_documento_financiero__no_sobrescribir_archivo BEFORE UPDATE OF archivo_id, origen, categoria_financiera, entidad_tipo, entidad_id ON doc_documento_financiero
BEGIN
  SELECT RAISE(ABORT, 'E-DOC-INMUTABLE: no se puede sobrescribir el archivo original de un documento emitido; registre una versión firmada vinculada');
END;

CREATE TRIGGER IF NOT EXISTS trg_doc_documento_financiero__aud_insert AFTER INSERT ON doc_documento_financiero
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'doc_documento_financiero', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|doc_documento_financiero|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.documento_id AS TEXT) AS rid,
               NULL AS ant, json_object('documento_id', NEW.documento_id, 'archivo_id', NEW.archivo_id, 'categoria_financiera', NEW.categoria_financiera, 'origen', NEW.origen, 'estado_ciclo', NEW.estado_ciclo, 'documento_origen_id', NEW.documento_origen_id, 'entidad_tipo', NEW.entidad_tipo, 'entidad_id', NEW.entidad_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_doc_documento_financiero__aud_update AFTER UPDATE ON doc_documento_financiero
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'doc_documento_financiero', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|doc_documento_financiero|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.documento_id AS TEXT) AS rid,
               json_object('documento_id', OLD.documento_id, 'estado_ciclo', OLD.estado_ciclo) AS ant,
               json_object('documento_id', NEW.documento_id, 'estado_ciclo', NEW.estado_ciclo) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES ('a07564e0-6d4c-5561-9aa2-8530b9132c29', 'documentos.adjuntar', 0);
INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES ('a07564e0-6d4c-5561-9aa2-8530b9132c29', 'documentos.consultar', 0);
INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES ('01920000-0000-7000-8000-00000000a100', 'documentos.adjuntar', 0);
INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES ('01920000-0000-7000-8000-00000000a100', 'documentos.consultar', 0);
INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES ('52eb93ee-18da-5c06-bc11-6359f09e6550', 'documentos.consultar', 0);
