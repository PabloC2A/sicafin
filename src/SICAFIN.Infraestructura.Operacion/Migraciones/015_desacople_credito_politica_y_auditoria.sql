-- Migración v14 -> v15:
-- 1) Desacopla cre_solicitud_credito de pla_version_manual (y gob_resolucion_organo) permitiendo
--    respaldar nuevas solicitudes directamente en doc_version_politica (ámbito CREDITO), preservando
--    version_manual_id como referencia histórica nullable.
-- 2) Completa cobertura de triggers aud_bitacora_auditoria en doc_politica_institucional.

CREATE TABLE cre_solicitud_credito_v15 (
    solicitud_id TEXT PRIMARY KEY CHECK (length(solicitud_id) = 36),
    socio_id TEXT NOT NULL CHECK (length(socio_id) = 36),
    producto_id TEXT NOT NULL CHECK (length(producto_id) = 36),
    version_manual_id TEXT CHECK (version_manual_id IS NULL OR length(version_manual_id) = 36),
    version_politica_id TEXT CHECK (version_politica_id IS NULL OR length(version_politica_id) = 36),
    monto INTEGER NOT NULL CHECK (monto >= 0 AND abs(monto) <= 999999999999999),
    plazo_meses INTEGER NOT NULL CHECK (plazo_meses >= 0),
    destino TEXT NOT NULL CHECK (length(trim(destino)) > 0 AND length(destino) <= 200),
    capacidad_pago INTEGER NOT NULL CHECK (capacidad_pago >= 0 AND abs(capacidad_pago) <= 999999999999999),
    pct_sobre_activos INTEGER NOT NULL CHECK (abs(pct_sobre_activos) <= 999999999),
    socio_es_dignatario INTEGER NOT NULL CHECK (socio_es_dignatario IN (0, 1)),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    estado TEXT NOT NULL DEFAULT 'INGRESADA' CHECK (estado IN ('INGRESADA', 'EN_ANALISIS', 'APROBADA', 'NEGADA', 'DESISTIDA')),
    autorizacion_id TEXT CHECK (autorizacion_id IS NULL OR length(autorizacion_id) = 36),
    CHECK ((version_manual_id IS NOT NULL AND version_politica_id IS NULL) OR (version_manual_id IS NULL AND version_politica_id IS NOT NULL)),
    FOREIGN KEY (socio_id) REFERENCES per_socio (socio_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (producto_id) REFERENCES cre_producto_credito (producto_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (version_manual_id) REFERENCES pla_version_manual (version_manual_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (version_politica_id) REFERENCES doc_version_politica (version_politica_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (autorizacion_id) REFERENCES aut_referencia_autorizacion (autorizacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;

INSERT INTO cre_solicitud_credito_v15 (
    solicitud_id, socio_id, producto_id, version_manual_id, version_politica_id,
    monto, plazo_meses, destino, capacidad_pago, pct_sobre_activos,
    socio_es_dignatario, resolucion_id, estado, autorizacion_id
)
SELECT
    solicitud_id, socio_id, producto_id, version_manual_id, NULL,
    monto, plazo_meses, destino, capacidad_pago, pct_sobre_activos,
    socio_es_dignatario, resolucion_id, estado, autorizacion_id
FROM cre_solicitud_credito;

DROP TABLE cre_solicitud_credito;
ALTER TABLE cre_solicitud_credito_v15 RENAME TO cre_solicitud_credito;

CREATE INDEX ix_cre_solicitud_credito__socio_id ON cre_solicitud_credito (socio_id);
CREATE INDEX ix_cre_solicitud_credito__producto_id ON cre_solicitud_credito (producto_id);
CREATE INDEX ix_cre_solicitud_credito__version_manual_id ON cre_solicitud_credito (version_manual_id);
CREATE INDEX ix_cre_solicitud_credito__version_politica_id ON cre_solicitud_credito (version_politica_id);
CREATE INDEX ix_cre_solicitud_credito__resolucion_id ON cre_solicitud_credito (resolucion_id);

CREATE TRIGGER trg_cre_solicitud_credito__no_delete BEFORE DELETE ON cre_solicitud_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_solicitud_credito: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cre_solicitud_credito__solo_insercion BEFORE UPDATE OF solicitud_id, socio_id, producto_id, version_manual_id, version_politica_id, monto, plazo_meses, destino, capacidad_pago, pct_sobre_activos, socio_es_dignatario ON cre_solicitud_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_solicitud_credito: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_solicitud_credito__aud_insert AFTER INSERT ON cre_solicitud_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_solicitud_credito', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_solicitud_credito|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.solicitud_id AS TEXT) AS rid,
               NULL AS ant, json_object('solicitud_id', NEW.solicitud_id, 'socio_id', NEW.socio_id, 'producto_id', NEW.producto_id, 'version_manual_id', NEW.version_manual_id, 'version_politica_id', NEW.version_politica_id, 'monto', NEW.monto, 'plazo_meses', NEW.plazo_meses, 'destino', NEW.destino, 'capacidad_pago', NEW.capacidad_pago, 'pct_sobre_activos', NEW.pct_sobre_activos, 'socio_es_dignatario', NEW.socio_es_dignatario, 'resolucion_id', NEW.resolucion_id, 'autorizacion_id', NEW.autorizacion_id, 'estado', NEW.estado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_solicitud_credito__aud_update AFTER UPDATE ON cre_solicitud_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_solicitud_credito', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_solicitud_credito|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.solicitud_id AS TEXT) AS rid,
               json_object('solicitud_id', OLD.solicitud_id, 'socio_id', OLD.socio_id, 'producto_id', OLD.producto_id, 'version_manual_id', OLD.version_manual_id, 'version_politica_id', OLD.version_politica_id, 'monto', OLD.monto, 'plazo_meses', OLD.plazo_meses, 'destino', OLD.destino, 'capacidad_pago', OLD.capacidad_pago, 'pct_sobre_activos', OLD.pct_sobre_activos, 'socio_es_dignatario', OLD.socio_es_dignatario, 'resolucion_id', OLD.resolucion_id, 'autorizacion_id', OLD.autorizacion_id, 'estado', OLD.estado) AS ant,
               json_object('solicitud_id', NEW.solicitud_id, 'socio_id', NEW.socio_id, 'producto_id', NEW.producto_id, 'version_manual_id', NEW.version_manual_id, 'version_politica_id', NEW.version_politica_id, 'monto', NEW.monto, 'plazo_meses', NEW.plazo_meses, 'destino', NEW.destino, 'capacidad_pago', NEW.capacidad_pago, 'pct_sobre_activos', NEW.pct_sobre_activos, 'socio_es_dignatario', NEW.socio_es_dignatario, 'resolucion_id', NEW.resolucion_id, 'autorizacion_id', NEW.autorizacion_id, 'estado', NEW.estado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_solicitud_credito__aud_delete AFTER DELETE ON cre_solicitud_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_solicitud_credito', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_solicitud_credito|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.solicitud_id AS TEXT) AS rid,
               json_object('solicitud_id', OLD.solicitud_id, 'socio_id', OLD.socio_id, 'producto_id', OLD.producto_id, 'version_manual_id', OLD.version_manual_id, 'version_politica_id', OLD.version_politica_id, 'monto', OLD.monto, 'plazo_meses', OLD.plazo_meses, 'destino', OLD.destino, 'capacidad_pago', OLD.capacidad_pago, 'pct_sobre_activos', OLD.pct_sobre_activos, 'socio_es_dignatario', OLD.socio_es_dignatario, 'resolucion_id', OLD.resolucion_id, 'autorizacion_id', OLD.autorizacion_id, 'estado', OLD.estado) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_doc_politica_institucional__aud_insert AFTER INSERT ON doc_politica_institucional
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'doc_politica_institucional', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|doc_politica_institucional|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.politica_id AS TEXT) AS rid,
               NULL AS ant, json_object('politica_id', NEW.politica_id, 'codigo', NEW.codigo, 'ambito', NEW.ambito, 'nombre', NEW.nombre, 'estado', NEW.estado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_doc_politica_institucional__aud_update AFTER UPDATE ON doc_politica_institucional
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'doc_politica_institucional', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|doc_politica_institucional|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.politica_id AS TEXT) AS rid,
               json_object('politica_id', OLD.politica_id, 'codigo', OLD.codigo, 'ambito', OLD.ambito, 'nombre', OLD.nombre, 'estado', OLD.estado) AS ant,
               json_object('politica_id', NEW.politica_id, 'codigo', NEW.codigo, 'ambito', NEW.ambito, 'nombre', NEW.nombre, 'estado', NEW.estado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;
