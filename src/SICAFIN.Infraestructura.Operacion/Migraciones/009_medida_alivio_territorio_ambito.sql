-- Migración v9: permitir múltiples cantones o parroquias de la misma provincia en una
-- medida de alivio financiero (cre_medida_alivio_territorio), manteniendo unicidad exacta
-- de ámbito territorial e integridad parroquia -> cantón en SQLite.

CREATE TABLE cre_medida_alivio_territorio_v9 (
    territorio_alivio_id INTEGER PRIMARY KEY AUTOINCREMENT,
    medida_id TEXT NOT NULL CHECK (length(medida_id) = 36),
    provincia_id TEXT NOT NULL CHECK (length(provincia_id) <= 30),
    canton_id TEXT CHECK (length(canton_id) <= 30),
    parroquia_id TEXT CHECK (length(parroquia_id) <= 30),
    CHECK (parroquia_id IS NULL OR canton_id IS NOT NULL),
    FOREIGN KEY (medida_id) REFERENCES cre_medida_alivio (medida_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (provincia_id) REFERENCES reg_provincia (provincia_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (canton_id) REFERENCES reg_canton (canton_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (parroquia_id) REFERENCES reg_parroquia (parroquia_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;

INSERT INTO cre_medida_alivio_territorio_v9 (medida_id, provincia_id, canton_id, parroquia_id)
SELECT medida_id, provincia_id, canton_id, parroquia_id
FROM cre_medida_alivio_territorio;

DROP TABLE cre_medida_alivio_territorio;
ALTER TABLE cre_medida_alivio_territorio_v9 RENAME TO cre_medida_alivio_territorio;

CREATE UNIQUE INDEX uq_cre_medida_alivio_territorio__ambito
    ON cre_medida_alivio_territorio (medida_id, provincia_id, COALESCE(canton_id, ''), COALESCE(parroquia_id, ''));
CREATE INDEX ix_cre_medida_alivio_territorio__provincia_id
    ON cre_medida_alivio_territorio (provincia_id);
CREATE INDEX ix_cre_medida_alivio_territorio__canton_id
    ON cre_medida_alivio_territorio (canton_id);
CREATE INDEX ix_cre_medida_alivio_territorio__parroquia_id
    ON cre_medida_alivio_territorio (parroquia_id);

CREATE TRIGGER trg_cre_medida_alivio_territorio__no_delete BEFORE DELETE ON cre_medida_alivio_territorio
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_medida_alivio_territorio: registro no eliminable (V)'); END;

CREATE TRIGGER trg_cre_medida_alivio_territorio__aud_insert AFTER INSERT ON cre_medida_alivio_territorio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_medida_alivio_territorio', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_medida_alivio_territorio|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.territorio_alivio_id AS TEXT) AS rid,
               NULL AS ant, json_object('territorio_alivio_id', NEW.territorio_alivio_id, 'medida_id', NEW.medida_id, 'provincia_id', NEW.provincia_id, 'canton_id', NEW.canton_id, 'parroquia_id', NEW.parroquia_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_medida_alivio_territorio__aud_update AFTER UPDATE ON cre_medida_alivio_territorio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_medida_alivio_territorio', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_medida_alivio_territorio|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.territorio_alivio_id AS TEXT) AS rid,
               json_object('territorio_alivio_id', OLD.territorio_alivio_id, 'medida_id', OLD.medida_id, 'provincia_id', OLD.provincia_id, 'canton_id', OLD.canton_id, 'parroquia_id', OLD.parroquia_id) AS ant, json_object('territorio_alivio_id', NEW.territorio_alivio_id, 'medida_id', NEW.medida_id, 'provincia_id', NEW.provincia_id, 'canton_id', NEW.canton_id, 'parroquia_id', NEW.parroquia_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_medida_alivio_territorio__aud_delete AFTER DELETE ON cre_medida_alivio_territorio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_medida_alivio_territorio', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_medida_alivio_territorio|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.territorio_alivio_id AS TEXT) AS rid,
               json_object('territorio_alivio_id', OLD.territorio_alivio_id, 'medida_id', OLD.medida_id, 'provincia_id', OLD.provincia_id, 'canton_id', OLD.canton_id, 'parroquia_id', OLD.parroquia_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;
