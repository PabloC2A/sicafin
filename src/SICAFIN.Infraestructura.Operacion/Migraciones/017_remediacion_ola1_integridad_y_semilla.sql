-- SQLite v16 -> v17:
-- 1. Agrega FKs hacia cmp_archivo_digital en per_verificacion_vinculo (solicitud_archivo_id),
--    per_socio_estado_hist (archivo_id) y aho_bloqueo_ahorro (archivo_id).
-- 2. Agrega medidas_correctivas y cerrado en aud_incidente_seguridad con bloqueo post-cierre.
-- 3. Reemplaza UNIQUE incondicional en con_asiento_contable.revierte_asiento_id por indice unico parcial activo.
-- 4. Endurece triggers en rep_reporte_emitido (envio, acuse y unicidad v1) y aud_solicitud_derecho_datos (respuesta).
-- 5. Corrige escala de cre_tasa_maxima, siembra RBAC d13 y completa con_matriz_contable / tes_tipo_transaccion.

-- === 1. per_verificacion_vinculo (+solicitud_archivo_id) ===
ALTER TABLE per_verificacion_vinculo ADD COLUMN solicitud_archivo_id TEXT CHECK (solicitud_archivo_id IS NULL OR length(solicitud_archivo_id) = 36) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT;
CREATE INDEX IF NOT EXISTS ix_per_verificacion_vinculo__solicitud_archivo_id ON per_verificacion_vinculo (solicitud_archivo_id);

DROP TRIGGER IF EXISTS trg_per_verificacion_vinculo__solo_insercion;
CREATE TRIGGER trg_per_verificacion_vinculo__solo_insercion BEFORE UPDATE OF verificacion_vinculo_id, socio_id, vinculo_id, evidencia, archivo_id, solicitud_archivo_id, certificado_por, certificado_por_usuario_id, fecha, proxima_revision ON per_verificacion_vinculo
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: per_verificacion_vinculo: registro inmutable; corregir con reverso o ajuste'); END;

DROP TRIGGER IF EXISTS trg_per_verificacion_vinculo__aud_insert;
CREATE TRIGGER trg_per_verificacion_vinculo__aud_insert AFTER INSERT ON per_verificacion_vinculo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_verificacion_vinculo', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_verificacion_vinculo|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.verificacion_vinculo_id AS TEXT) AS rid,
               NULL AS ant, json_object('verificacion_vinculo_id', NEW.verificacion_vinculo_id, 'socio_id', NEW.socio_id, 'vinculo_id', NEW.vinculo_id, 'evidencia', NEW.evidencia, 'archivo_id', NEW.archivo_id, 'solicitud_archivo_id', NEW.solicitud_archivo_id, 'certificado_por', NEW.certificado_por, 'certificado_por_usuario_id', NEW.certificado_por_usuario_id, 'fecha', NEW.fecha, 'proxima_revision', NEW.proxima_revision) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

DROP TRIGGER IF EXISTS trg_per_verificacion_vinculo__aud_update;
CREATE TRIGGER trg_per_verificacion_vinculo__aud_update AFTER UPDATE ON per_verificacion_vinculo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_verificacion_vinculo', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_verificacion_vinculo|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.verificacion_vinculo_id AS TEXT) AS rid,
               json_object('verificacion_vinculo_id', OLD.verificacion_vinculo_id, 'socio_id', OLD.socio_id, 'vinculo_id', OLD.vinculo_id, 'evidencia', OLD.evidencia, 'archivo_id', OLD.archivo_id, 'solicitud_archivo_id', OLD.solicitud_archivo_id, 'certificado_por', OLD.certificado_por, 'certificado_por_usuario_id', OLD.certificado_por_usuario_id, 'fecha', OLD.fecha, 'proxima_revision', OLD.proxima_revision) AS ant, json_object('verificacion_vinculo_id', NEW.verificacion_vinculo_id, 'socio_id', NEW.socio_id, 'vinculo_id', NEW.vinculo_id, 'evidencia', NEW.evidencia, 'archivo_id', NEW.archivo_id, 'solicitud_archivo_id', NEW.solicitud_archivo_id, 'certificado_por', NEW.certificado_por, 'certificado_por_usuario_id', NEW.certificado_por_usuario_id, 'fecha', NEW.fecha, 'proxima_revision', NEW.proxima_revision) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

DROP TRIGGER IF EXISTS trg_per_verificacion_vinculo__aud_delete;
CREATE TRIGGER trg_per_verificacion_vinculo__aud_delete AFTER DELETE ON per_verificacion_vinculo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_verificacion_vinculo', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_verificacion_vinculo|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.verificacion_vinculo_id AS TEXT) AS rid,
               json_object('verificacion_vinculo_id', OLD.verificacion_vinculo_id, 'socio_id', OLD.socio_id, 'vinculo_id', OLD.vinculo_id, 'evidencia', OLD.evidencia, 'archivo_id', OLD.archivo_id, 'solicitud_archivo_id', OLD.solicitud_archivo_id, 'certificado_por', OLD.certificado_por, 'certificado_por_usuario_id', OLD.certificado_por_usuario_id, 'fecha', OLD.fecha, 'proxima_revision', OLD.proxima_revision) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

-- === 2. per_socio_estado_hist (+archivo_id) ===
ALTER TABLE per_socio_estado_hist ADD COLUMN archivo_id TEXT CHECK (archivo_id IS NULL OR length(archivo_id) = 36) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT;
CREATE INDEX IF NOT EXISTS ix_per_socio_estado_hist__archivo_id ON per_socio_estado_hist (archivo_id);

DROP TRIGGER IF EXISTS trg_per_socio_estado_hist__solo_insercion;
CREATE TRIGGER trg_per_socio_estado_hist__solo_insercion BEFORE UPDATE OF hist_id, socio_id, estado_anterior, estado_nuevo, causa, fecha_solicitud, fecha_efecto, resolucion_id, autorizacion_id, archivo_id ON per_socio_estado_hist
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: per_socio_estado_hist: registro inmutable; corregir con reverso o ajuste'); END;

DROP TRIGGER IF EXISTS trg_per_socio_estado_hist__aud_insert;
CREATE TRIGGER trg_per_socio_estado_hist__aud_insert AFTER INSERT ON per_socio_estado_hist
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_socio_estado_hist', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_socio_estado_hist|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.hist_id AS TEXT) AS rid,
               NULL AS ant, json_object('hist_id', NEW.hist_id, 'socio_id', NEW.socio_id, 'estado_anterior', NEW.estado_anterior, 'estado_nuevo', NEW.estado_nuevo, 'causa', NEW.causa, 'fecha_solicitud', NEW.fecha_solicitud, 'fecha_efecto', NEW.fecha_efecto, 'resolucion_id', NEW.resolucion_id, 'autorizacion_id', NEW.autorizacion_id, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

DROP TRIGGER IF EXISTS trg_per_socio_estado_hist__aud_update;
CREATE TRIGGER trg_per_socio_estado_hist__aud_update AFTER UPDATE ON per_socio_estado_hist
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_socio_estado_hist', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_socio_estado_hist|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.hist_id AS TEXT) AS rid,
               json_object('hist_id', OLD.hist_id, 'socio_id', OLD.socio_id, 'estado_anterior', OLD.estado_anterior, 'estado_nuevo', OLD.estado_nuevo, 'causa', OLD.causa, 'fecha_solicitud', OLD.fecha_solicitud, 'fecha_efecto', OLD.fecha_efecto, 'resolucion_id', OLD.resolucion_id, 'autorizacion_id', OLD.autorizacion_id, 'archivo_id', OLD.archivo_id) AS ant, json_object('hist_id', NEW.hist_id, 'socio_id', NEW.socio_id, 'estado_anterior', NEW.estado_anterior, 'estado_nuevo', NEW.estado_nuevo, 'causa', NEW.causa, 'fecha_solicitud', NEW.fecha_solicitud, 'fecha_efecto', NEW.fecha_efecto, 'resolucion_id', NEW.resolucion_id, 'autorizacion_id', NEW.autorizacion_id, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

DROP TRIGGER IF EXISTS trg_per_socio_estado_hist__aud_delete;
CREATE TRIGGER trg_per_socio_estado_hist__aud_delete AFTER DELETE ON per_socio_estado_hist
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_socio_estado_hist', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_socio_estado_hist|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.hist_id AS TEXT) AS rid,
               json_object('hist_id', OLD.hist_id, 'socio_id', OLD.socio_id, 'estado_anterior', OLD.estado_anterior, 'estado_nuevo', OLD.estado_nuevo, 'causa', OLD.causa, 'fecha_solicitud', OLD.fecha_solicitud, 'fecha_efecto', OLD.fecha_efecto, 'resolucion_id', OLD.resolucion_id, 'autorizacion_id', OLD.autorizacion_id, 'archivo_id', OLD.archivo_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

-- === 3. aho_bloqueo_ahorro (+archivo_id) ===
ALTER TABLE aho_bloqueo_ahorro ADD COLUMN archivo_id TEXT CHECK (archivo_id IS NULL OR length(archivo_id) = 36) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT;
CREATE INDEX IF NOT EXISTS ix_aho_bloqueo_ahorro__archivo_id ON aho_bloqueo_ahorro (archivo_id);

DROP TRIGGER IF EXISTS trg_aho_bloqueo_ahorro__aud_insert;
CREATE TRIGGER trg_aho_bloqueo_ahorro__aud_insert AFTER INSERT ON aho_bloqueo_ahorro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_bloqueo_ahorro', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_bloqueo_ahorro|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.bloqueo_id AS TEXT) AS rid,
               NULL AS ant, json_object('bloqueo_id', NEW.bloqueo_id, 'cuenta_ahorro_id', NEW.cuenta_ahorro_id, 'tipo', NEW.tipo, 'credito_id', NEW.credito_id, 'valor', NEW.valor, 'desde', NEW.desde, 'hasta', NEW.hasta, 'estado', NEW.estado, 'orden_numero', NEW.orden_numero, 'orden_autoridad', NEW.orden_autoridad, 'orden_recibida_en', NEW.orden_recibida_en, 'ratificacion_numero', NEW.ratificacion_numero, 'levantamiento_numero', NEW.levantamiento_numero, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

DROP TRIGGER IF EXISTS trg_aho_bloqueo_ahorro__aud_update;
CREATE TRIGGER trg_aho_bloqueo_ahorro__aud_update AFTER UPDATE ON aho_bloqueo_ahorro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_bloqueo_ahorro', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_bloqueo_ahorro|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.bloqueo_id AS TEXT) AS rid,
               json_object('bloqueo_id', OLD.bloqueo_id, 'cuenta_ahorro_id', OLD.cuenta_ahorro_id, 'tipo', OLD.tipo, 'credito_id', OLD.credito_id, 'valor', OLD.valor, 'desde', OLD.desde, 'hasta', OLD.hasta, 'estado', OLD.estado, 'orden_numero', OLD.orden_numero, 'orden_autoridad', OLD.orden_autoridad, 'orden_recibida_en', OLD.orden_recibida_en, 'ratificacion_numero', OLD.ratificacion_numero, 'levantamiento_numero', OLD.levantamiento_numero, 'archivo_id', OLD.archivo_id) AS ant, json_object('bloqueo_id', NEW.bloqueo_id, 'cuenta_ahorro_id', NEW.cuenta_ahorro_id, 'tipo', NEW.tipo, 'credito_id', NEW.credito_id, 'valor', NEW.valor, 'desde', NEW.desde, 'hasta', NEW.hasta, 'estado', NEW.estado, 'orden_numero', NEW.orden_numero, 'orden_autoridad', NEW.orden_autoridad, 'orden_recibida_en', NEW.orden_recibida_en, 'ratificacion_numero', NEW.ratificacion_numero, 'levantamiento_numero', NEW.levantamiento_numero, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

DROP TRIGGER IF EXISTS trg_aho_bloqueo_ahorro__aud_delete;
CREATE TRIGGER trg_aho_bloqueo_ahorro__aud_delete AFTER DELETE ON aho_bloqueo_ahorro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_bloqueo_ahorro', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_bloqueo_ahorro|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.bloqueo_id AS TEXT) AS rid,
               json_object('bloqueo_id', OLD.bloqueo_id, 'cuenta_ahorro_id', OLD.cuenta_ahorro_id, 'tipo', OLD.tipo, 'credito_id', OLD.credito_id, 'valor', OLD.valor, 'desde', OLD.desde, 'hasta', OLD.hasta, 'estado', OLD.estado, 'orden_numero', OLD.orden_numero, 'orden_autoridad', OLD.orden_autoridad, 'orden_recibida_en', OLD.orden_recibida_en, 'ratificacion_numero', OLD.ratificacion_numero, 'levantamiento_numero', OLD.levantamiento_numero, 'archivo_id', OLD.archivo_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

-- === 4. aud_incidente_seguridad (+medidas_correctivas, +cerrado, +inmutable_cerrado) ===
ALTER TABLE aud_incidente_seguridad ADD COLUMN medidas_correctivas TEXT CHECK (medidas_correctivas IS NULL OR (length(trim(medidas_correctivas)) > 0 AND length(medidas_correctivas) <= 2000));
ALTER TABLE aud_incidente_seguridad ADD COLUMN cerrado INTEGER NOT NULL DEFAULT 0 CHECK (cerrado IN (0, 1));

CREATE TRIGGER IF NOT EXISTS trg_aud_incidente_seguridad__inmutable_cerrado BEFORE UPDATE ON aud_incidente_seguridad
WHEN OLD.cerrado = 1
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_incidente_seguridad: un incidente cerrado es inmutable'); END;

DROP TRIGGER IF EXISTS trg_aud_incidente_seguridad__aud_insert;
CREATE TRIGGER trg_aud_incidente_seguridad__aud_insert AFTER INSERT ON aud_incidente_seguridad
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_incidente_seguridad', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_incidente_seguridad|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.incidente_id AS TEXT) AS rid,
               NULL AS ant, json_object('incidente_id', NEW.incidente_id, 'detectado', NEW.detectado, 'fecha_conocimiento', NEW.fecha_conocimiento, 'tipo', NEW.tipo, 'afecta_datos_personales', NEW.afecta_datos_personales, 'titulares_afectados', NEW.titulares_afectados, 'notificado_autoridad', NEW.notificado_autoridad, 'notificado_seps', NEW.notificado_seps, 'notificado_csirt', NEW.notificado_csirt, 'notificado_titulares', NEW.notificado_titulares, 'notificado_desde_encargado', NEW.notificado_desde_encargado, 'riesgo_improbable', NEW.riesgo_improbable, 'justificacion_riesgo', NEW.justificacion_riesgo, 'medidas', NEW.medidas, 'medidas_correctivas', NEW.medidas_correctivas, 'cerrado', NEW.cerrado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

DROP TRIGGER IF EXISTS trg_aud_incidente_seguridad__aud_update;
CREATE TRIGGER trg_aud_incidente_seguridad__aud_update AFTER UPDATE ON aud_incidente_seguridad
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_incidente_seguridad', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_incidente_seguridad|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.incidente_id AS TEXT) AS rid,
               json_object('incidente_id', OLD.incidente_id, 'detectado', OLD.detectado, 'fecha_conocimiento', OLD.fecha_conocimiento, 'tipo', OLD.tipo, 'afecta_datos_personales', OLD.afecta_datos_personales, 'titulares_afectados', OLD.titulares_afectados, 'notificado_autoridad', OLD.notificado_autoridad, 'notificado_seps', OLD.notificado_seps, 'notificado_csirt', OLD.notificado_csirt, 'notificado_titulares', OLD.notificado_titulares, 'notificado_desde_encargado', OLD.notificado_desde_encargado, 'riesgo_improbable', OLD.riesgo_improbable, 'justificacion_riesgo', OLD.justificacion_riesgo, 'medidas', OLD.medidas, 'medidas_correctivas', OLD.medidas_correctivas, 'cerrado', OLD.cerrado) AS ant, json_object('incidente_id', NEW.incidente_id, 'detectado', NEW.detectado, 'fecha_conocimiento', NEW.fecha_conocimiento, 'tipo', NEW.tipo, 'afecta_datos_personales', NEW.afecta_datos_personales, 'titulares_afectados', NEW.titulares_afectados, 'notificado_autoridad', NEW.notificado_autoridad, 'notificado_seps', NEW.notificado_seps, 'notificado_csirt', NEW.notificado_csirt, 'notificado_titulares', NEW.notificado_titulares, 'notificado_desde_encargado', NEW.notificado_desde_encargado, 'riesgo_improbable', NEW.riesgo_improbable, 'justificacion_riesgo', NEW.justificacion_riesgo, 'medidas', NEW.medidas, 'medidas_correctivas', NEW.medidas_correctivas, 'cerrado', NEW.cerrado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

DROP TRIGGER IF EXISTS trg_aud_incidente_seguridad__aud_delete;
CREATE TRIGGER trg_aud_incidente_seguridad__aud_delete AFTER DELETE ON aud_incidente_seguridad
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_incidente_seguridad', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_incidente_seguridad|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.incidente_id AS TEXT) AS rid,
               json_object('incidente_id', OLD.incidente_id, 'detectado', OLD.detectado, 'fecha_conocimiento', OLD.fecha_conocimiento, 'tipo', OLD.tipo, 'afecta_datos_personales', OLD.afecta_datos_personales, 'titulares_afectados', OLD.titulares_afectados, 'notificado_autoridad', OLD.notificado_autoridad, 'notificado_seps', OLD.notificado_seps, 'notificado_csirt', OLD.notificado_csirt, 'notificado_titulares', OLD.notificado_titulares, 'notificado_desde_encargado', OLD.notificado_desde_encargado, 'riesgo_improbable', OLD.riesgo_improbable, 'justificacion_riesgo', OLD.justificacion_riesgo, 'medidas', OLD.medidas, 'medidas_correctivas', OLD.medidas_correctivas, 'cerrado', OLD.cerrado) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

-- === 5. con_asiento_contable (indice unico parcial en revierte_asiento_id) ===
DROP TRIGGER IF EXISTS trg_tes_transaccion__contabilizacion_atomica;
DROP TRIGGER IF EXISTS trg_tes_transaccion__reverso;
DROP TRIGGER IF EXISTS trg_con_asiento_detalle__solo_borrador;
DROP TRIGGER IF EXISTS trg_con_asiento_detalle__cuenta_vigente;
DROP TRIGGER IF EXISTS trg_con_periodo_contable__sin_borradores;
DROP TRIGGER IF EXISTS trg_cre_informe_calificacion__cobertura_100;
DROP VIEW IF EXISTS v_rep_indicador_corte;
DROP VIEW IF EXISTS v_tes_arqueo_pendiente;
DROP VIEW IF EXISTS v_con_movimiento_cuenta;
DROP VIEW IF EXISTS v_con_presupuesto_real;
DROP VIEW IF EXISTS v_con_flujo_efectivo;
DROP VIEW IF EXISTS v_con_saldo_cuenta_corte;
DROP VIEW IF EXISTS v_con_sumas_saldos;
DROP VIEW IF EXISTS v_con_mayor_general;
DROP VIEW IF EXISTS v_con_diario_general;
DROP VIEW IF EXISTS v_tes_no_contabilizadas;

CREATE TABLE con_asiento_contable__v17 (
    asiento_id TEXT PRIMARY KEY CHECK (length(asiento_id) = 36),
    numero TEXT NOT NULL UNIQUE CHECK (length(trim(numero)) > 0 AND length(numero) <= 200),
    periodo_contable_id TEXT NOT NULL CHECK (length(periodo_contable_id) = 36),
    fecha TEXT NOT NULL CHECK (date(fecha) IS fecha),
    tipo TEXT NOT NULL CHECK (tipo IN ('DIARIO', 'AJUSTE', 'PROVISION', 'DEPRECIACION', 'CIERRE', 'REVERSO')),
    origen TEXT NOT NULL DEFAULT 'MANUAL' CHECK (origen IN ('AUTOMATICO', 'MANUAL')),
    glosa TEXT NOT NULL CHECK (length(trim(glosa)) > 0 AND length(glosa) <= 2000),
    total_debe INTEGER NOT NULL CHECK (total_debe >= 0 AND abs(total_debe) <= 999999999999999),
    total_haber INTEGER NOT NULL CHECK (total_haber >= 0 AND abs(total_haber) <= 999999999999999),
    estado TEXT NOT NULL DEFAULT 'BORRADOR' CHECK (estado IN ('BORRADOR', 'APROBADO', 'ANULADO')),
    revierte_asiento_id TEXT CHECK (length(revierte_asiento_id) = 36),
    motivo_reverso TEXT CHECK (length(motivo_reverso) <= 2000),
    elaborado_por TEXT NOT NULL CHECK (length(elaborado_por) = 36),
    aprobado_por TEXT CHECK (length(aprobado_por) = 36),
    hash_registro TEXT NOT NULL CHECK (length(hash_registro) = 64 AND hash_registro NOT GLOB '*[^0-9a-f]*'),
    CHECK (estado <> 'APROBADO' OR total_debe = total_haber),
    CHECK ((revierte_asiento_id IS NULL) = (motivo_reverso IS NULL)),
    CHECK ((revierte_asiento_id IS NULL) = (tipo <> 'REVERSO')),
    CHECK (revierte_asiento_id IS NOT asiento_id),
    FOREIGN KEY (periodo_contable_id) REFERENCES con_periodo_contable (periodo_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (revierte_asiento_id) REFERENCES con_asiento_contable (asiento_id) ON UPDATE RESTRICT ON DELETE RESTRICT DEFERRABLE INITIALLY DEFERRED,
    FOREIGN KEY (elaborado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (aprobado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;

INSERT INTO con_asiento_contable__v17 (
    asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
    total_debe, total_haber, estado, revierte_asiento_id, motivo_reverso,
    elaborado_por, aprobado_por, hash_registro
)
SELECT
    asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
    total_debe, total_haber, estado, revierte_asiento_id, motivo_reverso,
    elaborado_por, aprobado_por, hash_registro
FROM con_asiento_contable;

DROP TABLE con_asiento_contable;
ALTER TABLE con_asiento_contable__v17 RENAME TO con_asiento_contable;

CREATE INDEX ix_con_asiento_contable__periodo_contable_id ON con_asiento_contable (periodo_contable_id);
CREATE INDEX ix_con_asiento_contable__elaborado_por ON con_asiento_contable (elaborado_por);
CREATE INDEX ix_con_asiento_contable__aprobado_por ON con_asiento_contable (aprobado_por);
CREATE UNIQUE INDEX uq_con_asiento_contable__revierte_activo ON con_asiento_contable (revierte_asiento_id) WHERE revierte_asiento_id IS NOT NULL AND estado <> 'ANULADO';
CREATE INDEX ix_con_asiento_contable__periodo_contable_id_estado ON con_asiento_contable (periodo_contable_id, estado);
CREATE INDEX ix_con_asiento_contable__estado_fecha ON con_asiento_contable (estado, fecha);

CREATE TRIGGER trg_con_asiento_contable__no_delete BEFORE DELETE ON con_asiento_contable
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: con_asiento_contable: registro no eliminable (I)'); END;

CREATE TRIGGER trg_con_asiento_contable__solo_insercion BEFORE UPDATE OF asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa, total_debe, total_haber, revierte_asiento_id, motivo_reverso, elaborado_por, hash_registro ON con_asiento_contable
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: con_asiento_contable: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_con_asiento_contable__aud_insert AFTER INSERT ON con_asiento_contable
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_asiento_contable', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_asiento_contable|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.asiento_id AS TEXT) AS rid,
               NULL AS ant, json_object('asiento_id', NEW.asiento_id, 'numero', NEW.numero, 'periodo_contable_id', NEW.periodo_contable_id, 'fecha', NEW.fecha, 'tipo', NEW.tipo, 'origen', NEW.origen, 'glosa', NEW.glosa, 'total_debe', NEW.total_debe, 'total_haber', NEW.total_haber, 'estado', NEW.estado, 'revierte_asiento_id', NEW.revierte_asiento_id, 'motivo_reverso', NEW.motivo_reverso, 'elaborado_por', NEW.elaborado_por, 'aprobado_por', NEW.aprobado_por, 'hash_registro', NEW.hash_registro) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_asiento_contable__aud_update AFTER UPDATE ON con_asiento_contable
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_asiento_contable', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_asiento_contable|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.asiento_id AS TEXT) AS rid,
               json_object('asiento_id', OLD.asiento_id, 'numero', OLD.numero, 'periodo_contable_id', OLD.periodo_contable_id, 'fecha', OLD.fecha, 'tipo', OLD.tipo, 'origen', OLD.origen, 'glosa', OLD.glosa, 'total_debe', OLD.total_debe, 'total_haber', OLD.total_haber, 'estado', OLD.estado, 'revierte_asiento_id', OLD.revierte_asiento_id, 'motivo_reverso', OLD.motivo_reverso, 'elaborado_por', OLD.elaborado_por, 'aprobado_por', OLD.aprobado_por, 'hash_registro', OLD.hash_registro) AS ant, json_object('asiento_id', NEW.asiento_id, 'numero', NEW.numero, 'periodo_contable_id', NEW.periodo_contable_id, 'fecha', NEW.fecha, 'tipo', NEW.tipo, 'origen', NEW.origen, 'glosa', NEW.glosa, 'total_debe', NEW.total_debe, 'total_haber', NEW.total_haber, 'estado', NEW.estado, 'revierte_asiento_id', NEW.revierte_asiento_id, 'motivo_reverso', NEW.motivo_reverso, 'elaborado_por', NEW.elaborado_por, 'aprobado_por', NEW.aprobado_por, 'hash_registro', NEW.hash_registro) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_asiento_contable__aud_delete AFTER DELETE ON con_asiento_contable
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_asiento_contable', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_asiento_contable|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.asiento_id AS TEXT) AS rid,
               json_object('asiento_id', OLD.asiento_id, 'numero', OLD.numero, 'periodo_contable_id', OLD.periodo_contable_id, 'fecha', OLD.fecha, 'tipo', OLD.tipo, 'origen', OLD.origen, 'glosa', OLD.glosa, 'total_debe', OLD.total_debe, 'total_haber', OLD.total_haber, 'estado', OLD.estado, 'revierte_asiento_id', OLD.revierte_asiento_id, 'motivo_reverso', OLD.motivo_reverso, 'elaborado_por', OLD.elaborado_por, 'aprobado_por', OLD.aprobado_por, 'hash_registro', OLD.hash_registro) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_asiento_contable__actor_sesion_elaborado_por_ins BEFORE INSERT ON con_asiento_contable
WHEN NEW.elaborado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: con_asiento_contable.elaborado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_con_asiento_contable__actor_sesion_aprobado_por_ins BEFORE INSERT ON con_asiento_contable
WHEN NEW.aprobado_por IS NOT NULL
 AND NEW.aprobado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: con_asiento_contable.aprobado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_con_asiento_contable__actor_sesion_aprobado_por_upd BEFORE UPDATE OF aprobado_por ON con_asiento_contable
WHEN NEW.aprobado_por IS NOT NULL
 AND NEW.aprobado_por IS NOT OLD.aprobado_por
 AND NEW.aprobado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: con_asiento_contable.aprobado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_con_asiento_contable__estado_inicial BEFORE INSERT ON con_asiento_contable
WHEN NEW.estado <> 'BORRADOR' OR NEW.aprobado_por IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-CON-001: con_asiento_contable: todo asiento nace en estado BORRADOR y sin aprobador'); END;

CREATE TRIGGER trg_con_asiento_contable__estado BEFORE UPDATE OF estado ON con_asiento_contable
WHEN NOT (OLD.estado = 'BORRADOR' AND NEW.estado IN ('APROBADO', 'ANULADO'))
BEGIN SELECT RAISE(ABORT, 'E-CON-002: con_asiento_contable: transicion de estado no permitida; un asiento aprobado se corrige con su reverso'); END;

CREATE TRIGGER trg_con_asiento_contable__reverso_de_aprobado BEFORE INSERT ON con_asiento_contable
WHEN NEW.revierte_asiento_id IS NOT NULL AND (SELECT estado FROM con_asiento_contable WHERE asiento_id = NEW.revierte_asiento_id) IS NOT 'APROBADO'
BEGIN SELECT RAISE(ABORT, 'E-CON-003: con_asiento_contable: solo se revierte un asiento aprobado'); END;

CREATE TRIGGER trg_con_asiento_contable__reverso_espejo BEFORE UPDATE OF estado ON con_asiento_contable
WHEN NEW.estado = 'APROBADO' AND NEW.revierte_asiento_id IS NOT NULL AND (
  EXISTS (SELECT cuenta_contable_id, socio_id, debe, haber FROM con_asiento_detalle WHERE asiento_id = NEW.asiento_id
          EXCEPT SELECT cuenta_contable_id, socio_id, haber, debe FROM con_asiento_detalle WHERE asiento_id = NEW.revierte_asiento_id)
  OR EXISTS (SELECT cuenta_contable_id, socio_id, haber, debe FROM con_asiento_detalle WHERE asiento_id = NEW.revierte_asiento_id
          EXCEPT SELECT cuenta_contable_id, socio_id, debe, haber FROM con_asiento_detalle WHERE asiento_id = NEW.asiento_id)
  OR NEW.total_debe <> (SELECT total_haber FROM con_asiento_contable WHERE asiento_id = NEW.revierte_asiento_id))
BEGIN SELECT RAISE(ABORT, 'E-CON-004: con_asiento_contable: el reverso debe tener las mismas cuentas y valores del original en sentido contrario'); END;

CREATE TRIGGER trg_con_asiento_contable__partida_doble BEFORE UPDATE OF estado ON con_asiento_contable
WHEN NEW.estado = 'APROBADO' AND (
  (SELECT COALESCE(sum(debe), 0) FROM con_asiento_detalle WHERE asiento_id = NEW.asiento_id) <> NEW.total_debe OR
  (SELECT COALESCE(sum(haber), 0) FROM con_asiento_detalle WHERE asiento_id = NEW.asiento_id) <> NEW.total_haber OR
  NEW.total_debe <> NEW.total_haber OR NEW.total_debe = 0 OR NEW.aprobado_por IS NULL)
BEGIN SELECT RAISE(ABORT, 'E-CON-005: con_asiento_contable: el asiento no cuadra o no tiene aprobador'); END;

CREATE TRIGGER trg_con_asiento_contable__segregacion_r05 BEFORE UPDATE OF estado, aprobado_por ON con_asiento_contable
WHEN NEW.estado = 'APROBADO' AND NEW.origen = 'MANUAL' AND NEW.aprobado_por = NEW.elaborado_por
  AND COALESCE((SELECT exige_aprobacion_asiento FROM reg_institucion LIMIT 1), 1) = 1
BEGIN SELECT RAISE(ABORT, 'E-CON-006: con_asiento_contable: la configuracion institucional exige aprobacion de segunda persona en asientos manuales (R-05)'); END;

CREATE TRIGGER trg_con_asiento_contable__origen_automatico_sistema BEFORE INSERT ON con_asiento_contable
WHEN NEW.origen = 'AUTOMATICO'
  AND NEW.elaborado_por IS NOT '4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1'
BEGIN SELECT RAISE(ABORT, 'E-CON-007: con_asiento_contable: solo el usuario tecnico sistema puede emitir asientos con origen AUTOMATICO (R-05)'); END;

CREATE TRIGGER trg_con_asiento_contable__periodo_abierto BEFORE INSERT ON con_asiento_contable
WHEN (SELECT estado FROM con_periodo_contable WHERE periodo_contable_id = NEW.periodo_contable_id) IS NOT 'ABIERTO'
BEGIN SELECT RAISE(ABORT, 'E-CON-008: con_asiento_contable: el periodo contable no esta abierto'); END;

CREATE TRIGGER trg_con_asiento_contable__fecha_en_periodo BEFORE INSERT ON con_asiento_contable
WHEN NOT EXISTS (SELECT 1 FROM con_periodo_contable p JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id
  WHERE p.periodo_contable_id = NEW.periodo_contable_id
    AND CAST(strftime('%Y', NEW.fecha) AS INTEGER) = e.anio AND CAST(strftime('%m', NEW.fecha) AS INTEGER) = p.mes)
BEGIN SELECT RAISE(ABORT, 'E-CON-017: con_asiento_contable: la fecha del asiento debe caer en el mes y el ejercicio de su periodo contable'); END;

CREATE TRIGGER trg_tes_transaccion__contabilizacion_atomica BEFORE INSERT ON tes_transaccion
WHEN NOT EXISTS (SELECT 1 FROM con_asiento_contable a WHERE a.asiento_id = NEW.asiento_id AND a.estado = 'APROBADO'
  AND a.total_debe = NEW.valor AND a.fecha = NEW.fecha_contable)
BEGIN SELECT RAISE(ABORT, 'E-TES-005: tes_transaccion: la transaccion nace con su asiento aprobado, por su valor y en su fecha contable (contabilizacion atomica)'); END;

CREATE TRIGGER trg_tes_transaccion__reverso BEFORE INSERT ON tes_transaccion
WHEN NEW.reversa_de_id IS NOT NULL AND NOT EXISTS (
  SELECT 1 FROM tes_transaccion o JOIN con_asiento_contable a ON a.asiento_id = NEW.asiento_id
  WHERE o.transaccion_id = NEW.reversa_de_id AND o.estado = 'V' AND o.reversa_de_id IS NULL
    AND o.tipo_id = NEW.tipo_id AND o.valor = NEW.valor AND a.revierte_asiento_id = o.asiento_id)
BEGIN SELECT RAISE(ABORT, 'E-TES-006: tes_transaccion: el reverso debe ser de una transaccion vigente, del mismo tipo y valor, y su asiento debe invertir el original'); END;

CREATE TRIGGER trg_con_asiento_detalle__solo_borrador BEFORE INSERT ON con_asiento_detalle
WHEN (SELECT estado FROM con_asiento_contable WHERE asiento_id = NEW.asiento_id) IS NOT 'BORRADOR'
BEGIN SELECT RAISE(ABORT, 'E-CON-009: con_asiento_detalle: solo se agregan lineas a un asiento en borrador'); END;

CREATE TRIGGER trg_con_asiento_detalle__cuenta_vigente BEFORE INSERT ON con_asiento_detalle
WHEN EXISTS (SELECT 1 FROM con_plan_cuenta pc JOIN con_asiento_contable a ON a.asiento_id = NEW.asiento_id
             WHERE pc.cuenta_contable_id = NEW.cuenta_contable_id AND (a.fecha < pc.vigente_desde OR (pc.vigente_hasta IS NOT NULL AND a.fecha > pc.vigente_hasta)))
BEGIN SELECT RAISE(ABORT, 'E-CON-013: con_asiento_detalle: la cuenta no esta vigente en la fecha del asiento'); END;

CREATE TRIGGER trg_con_periodo_contable__sin_borradores BEFORE UPDATE OF estado ON con_periodo_contable
WHEN NEW.estado = 'CERRADO' AND EXISTS (SELECT 1 FROM con_asiento_contable WHERE periodo_contable_id = NEW.periodo_contable_id AND estado = 'BORRADOR')
BEGIN SELECT RAISE(ABORT, 'E-CON-016: con_periodo_contable: hay asientos en borrador'); END;

CREATE TRIGGER trg_cre_informe_calificacion__cobertura_100 BEFORE UPDATE OF estado ON cre_informe_calificacion
WHEN NEW.estado = 'APROBADO' AND OLD.estado = 'BORRADOR'
  AND (SELECT COALESCE(sum(ajuste_requerido), 0) FROM cre_informe_calificacion_linea WHERE informe_calificacion_id = NEW.informe_calificacion_id) > 0
  AND NOT EXISTS (SELECT 1 FROM con_asiento_contable a WHERE a.asiento_id = NEW.asiento_id AND a.estado = 'APROBADO' AND a.tipo = 'PROVISION'
    AND a.total_debe >= (SELECT sum(ajuste_requerido) FROM cre_informe_calificacion_linea WHERE informe_calificacion_id = NEW.informe_calificacion_id))
BEGIN SELECT RAISE(ABORT, 'E-CRE-014: cre_informe_calificacion: cada categoria debe cubrir el 100 % de su provision minima; falta el asiento de provision aprobado por la suma de los ajustes'); END;

CREATE VIEW v_tes_no_contabilizadas AS
SELECT t.* FROM tes_transaccion t LEFT JOIN con_asiento_contable a ON a.asiento_id = t.asiento_id
WHERE a.asiento_id IS NULL OR a.estado <> 'APROBADO' OR a.total_debe <> t.valor;

CREATE VIEW v_con_diario_general AS
SELECT a.periodo_contable_id, a.fecha, a.numero, a.asiento_id, a.tipo, a.glosa, pc.codigo AS cuenta, pc.nombre AS nombre_cuenta, d.debe, d.haber, d.referencia
FROM con_asiento_contable a JOIN con_asiento_detalle d ON d.asiento_id = a.asiento_id JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = d.cuenta_contable_id
WHERE a.estado = 'APROBADO';

CREATE VIEW v_con_mayor_general AS
SELECT pc.cuenta_contable_id, pc.codigo AS cuenta, pc.nombre AS nombre_cuenta, a.periodo_contable_id, a.fecha, a.numero, a.glosa, d.debe, d.haber,
       sum(CASE WHEN pc.naturaleza = 'D' THEN d.debe - d.haber ELSE d.haber - d.debe END)
         OVER (PARTITION BY pc.cuenta_contable_id ORDER BY a.fecha, a.numero, d.detalle_id) AS saldo
FROM con_asiento_contable a JOIN con_asiento_detalle d ON d.asiento_id = a.asiento_id JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = d.cuenta_contable_id
WHERE a.estado = 'APROBADO';

CREATE VIEW v_con_sumas_saldos AS
SELECT a.periodo_contable_id, pc.cuenta_contable_id, pc.codigo AS cuenta, pc.nombre AS nombre_cuenta, pc.naturaleza,
       sum(d.debe) AS suma_debe, sum(d.haber) AS suma_haber,
       sum(CASE WHEN pc.naturaleza = 'D' THEN d.debe - d.haber ELSE d.haber - d.debe END) AS saldo
FROM con_asiento_contable a JOIN con_asiento_detalle d ON d.asiento_id = a.asiento_id JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = d.cuenta_contable_id
WHERE a.estado = 'APROBADO' GROUP BY a.periodo_contable_id, pc.cuenta_contable_id;

CREATE VIEW v_con_saldo_cuenta_corte AS
SELECT p.periodo_contable_id, e.anio, p.mes, date(printf('%04d-%02d-01', e.anio, p.mes), '+1 month', '-1 day') AS fecha_corte,
       pc.cuenta_contable_id, pc.codigo AS cuenta, pc.nombre AS nombre_cuenta, substr(pc.codigo, 1, 1) AS grupo,
       COALESCE((SELECT sum(CASE WHEN pc.naturaleza = 'D' THEN d.debe - d.haber ELSE d.haber - d.debe END)
         FROM con_asiento_contable a JOIN con_asiento_detalle d ON d.asiento_id = a.asiento_id
         JOIN con_periodo_contable p2 ON p2.periodo_contable_id = a.periodo_contable_id JOIN con_ejercicio e2 ON e2.ejercicio_id = p2.ejercicio_id
         WHERE a.estado = 'APROBADO' AND d.cuenta_contable_id = pc.cuenta_contable_id
           AND (e2.anio * 100 + p2.mes) <= (e.anio * 100 + p.mes)
           AND (substr(pc.codigo, 1, 1) NOT IN ('4', '5') OR a.tipo <> 'CIERRE')
           AND (substr(pc.codigo, 1, 1) NOT IN ('4', '5') OR e2.anio = e.anio)), 0) AS saldo
FROM con_periodo_contable p JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id CROSS JOIN con_plan_cuenta pc;

CREATE VIEW v_con_flujo_efectivo AS
WITH mov_mon AS (
  SELECT p.periodo_contable_id, e.anio, p.mes, pc.cuenta_contable_id, pc.codigo AS cuenta, pc.nombre AS nombre_cuenta,
         substr(pc.codigo, 1, 1) AS grupo, pc.naturaleza,
         CASE WHEN substr(replace(pc.codigo, '.', ''), 1, 2) = '11' THEN 'EFECTIVO'
              WHEN substr(replace(pc.codigo, '.', ''), 1, 2) IN ('13', '18') THEN 'INVERSION'
              WHEN substr(replace(pc.codigo, '.', ''), 1, 2) = '26' OR substr(replace(pc.codigo, '.', ''), 1, 1) = '3' THEN 'FINANCIAMIENTO'
              ELSE 'OPERACION' END AS actividad,
         COALESCE((SELECT sum(CASE WHEN pc.naturaleza = 'D' THEN d.debe - d.haber ELSE d.haber - d.debe END)
           FROM con_asiento_contable a JOIN con_asiento_detalle d ON d.asiento_id = a.asiento_id
           JOIN con_periodo_contable p2 ON p2.periodo_contable_id = a.periodo_contable_id JOIN con_ejercicio e2 ON e2.ejercicio_id = p2.ejercicio_id
           WHERE a.estado = 'APROBADO' AND a.tipo NOT IN ('DEPRECIACION', 'PROVISION', 'CIERRE')
             AND d.cuenta_contable_id = pc.cuenta_contable_id
             AND (e2.anio * 100 + p2.mes) <= (e.anio * 100 + p.mes)), 0) AS saldo_monetario
  FROM con_periodo_contable p JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id CROSS JOIN con_plan_cuenta pc
  WHERE substr(pc.codigo, 1, 1) IN ('1', '2', '3')
),
flujo_base AS (
  SELECT m.periodo_contable_id,
         date(printf('%04d-%02d-01', m.anio, m.mes), '+1 month', '-1 day') AS fecha_corte,
         m.cuenta_contable_id, m.cuenta, m.nombre_cuenta, m.grupo, m.naturaleza, m.actividad,
         m.saldo_monetario AS saldo_final,
         COALESCE((SELECT m0.saldo_monetario FROM mov_mon m0 WHERE m0.cuenta_contable_id = m.cuenta_contable_id
                   AND m0.anio < m.anio ORDER BY m0.anio DESC, m0.mes DESC LIMIT 1), 0) AS saldo_inicial
  FROM mov_mon m
)
SELECT f.periodo_contable_id, f.fecha_corte,
       f.cuenta_contable_id, f.cuenta, f.nombre_cuenta, f.grupo, f.actividad,
       f.saldo_final, f.saldo_inicial,
       CASE
         WHEN f.actividad = 'EFECTIVO' THEN (f.saldo_final - f.saldo_inicial)
         WHEN f.grupo = '1' THEN CASE WHEN f.naturaleza = 'D' THEN -(f.saldo_final - f.saldo_inicial) ELSE (f.saldo_final - f.saldo_inicial) END
         ELSE CASE WHEN f.naturaleza = 'A' THEN (f.saldo_final - f.saldo_inicial) ELSE -(f.saldo_final - f.saldo_inicial) END
       END AS variacion
FROM flujo_base f;

CREATE VIEW v_con_presupuesto_real AS
SELECT pr.ejercicio_id, e.anio, pr.mes, pr.cuenta_contable_id, pc.codigo AS cuenta, pc.nombre AS nombre_cuenta, pr.valor AS presupuestado,
       COALESCE((SELECT sum(CASE WHEN pc.naturaleza = 'D' THEN d.debe - d.haber ELSE d.haber - d.debe END)
         FROM con_asiento_contable a JOIN con_asiento_detalle d ON d.asiento_id = a.asiento_id JOIN con_periodo_contable p ON p.periodo_contable_id = a.periodo_contable_id
         WHERE a.estado = 'APROBADO' AND a.tipo <> 'CIERRE' AND d.cuenta_contable_id = pr.cuenta_contable_id AND p.ejercicio_id = pr.ejercicio_id AND p.mes = pr.mes), 0) AS ejecutado
FROM con_presupuesto pr JOIN con_ejercicio e ON e.ejercicio_id = pr.ejercicio_id JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = pr.cuenta_contable_id;

CREATE VIEW v_con_movimiento_cuenta AS
SELECT d.detalle_id, a.asiento_id, a.numero, a.fecha, a.tipo AS tipo_asiento, a.glosa, a.periodo_contable_id, e.anio,
       pc.cuenta_contable_id, pc.codigo AS cuenta, pc.nombre AS nombre_cuenta, pc.naturaleza, substr(pc.codigo, 1, 1) AS grupo, d.debe, d.haber,
       CASE WHEN pc.naturaleza = 'D' THEN d.debe - d.haber ELSE d.haber - d.debe END AS efecto
FROM con_asiento_contable a JOIN con_asiento_detalle d ON d.asiento_id = a.asiento_id JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = d.cuenta_contable_id
JOIN con_periodo_contable p ON p.periodo_contable_id = a.periodo_contable_id JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id
WHERE a.estado = 'APROBADO';

CREATE VIEW v_rep_indicador_corte AS
SELECT 'MOROSIDAD' AS codigo, cc.fecha_corte, sum(cc.no_devenga + cc.vencido) AS numerador, sum(cc.saldo_total) AS denominador
FROM cre_corte_credito cc WHERE cc.forma_cancelacion IS NULL GROUP BY cc.fecha_corte
UNION ALL
SELECT 'COBERTURA', cc.fecha_corte, sum(cc.provision_constituida), sum(cc.no_devenga + cc.vencido)
FROM cre_corte_credito cc WHERE cc.forma_cancelacion IS NULL GROUP BY cc.fecha_corte
UNION ALL
SELECT 'LIQUIDEZ', s.fecha_corte, sum(CASE WHEN h.codigo_cuc_ancestro = '11' THEN s.saldo ELSE 0 END), sum(CASE WHEN h.codigo_cuc_ancestro = '21' THEN s.saldo ELSE 0 END)
FROM v_con_saldo_cuenta_corte s JOIN v_con_cuenta_ancestro h ON h.cuenta_contable_id = s.cuenta_contable_id
WHERE h.codigo_cuc_ancestro IN ('11', '21') GROUP BY s.fecha_corte;

CREATE VIEW v_tes_arqueo_pendiente AS
SELECT a.* FROM tes_arqueo_caja a
WHERE a.resultado <> 'CUADRA'
  AND (a.asiento_id IS NULL OR NOT EXISTS (SELECT 1 FROM con_asiento_contable c WHERE c.asiento_id = a.asiento_id AND c.estado = 'APROBADO'));

-- === 6. Candados rep_reporte_emitido y aud_solicitud_derecho_datos ===
CREATE UNIQUE INDEX IF NOT EXISTS uq_rep_reporte_emitido__version_inicial ON rep_reporte_emitido (clase, tipo, COALESCE(estructura_id, ''), COALESCE(tipo_estado, ''), COALESCE(obligacion_id, ''), periodo_contable_id, fecha_corte) WHERE reemplaza_emision_id IS NULL AND estado <> 'GENERADO';

CREATE TRIGGER IF NOT EXISTS trg_rep_reporte_emitido__envio_congelado BEFORE UPDATE OF enviado ON rep_reporte_emitido
WHEN OLD.enviado IS NOT NULL AND NEW.enviado IS NOT OLD.enviado
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: rep_reporte_emitido: el registro de envio ya fue fijado y es inmutable'); END;

CREATE TRIGGER IF NOT EXISTS trg_rep_reporte_emitido__acuse_congelado BEFORE UPDATE OF acuse_recibo, acuse_archivo_id ON rep_reporte_emitido
WHEN OLD.acuse_recibo IS NOT NULL AND (NEW.acuse_recibo IS NOT OLD.acuse_recibo OR NEW.acuse_archivo_id IS NOT OLD.acuse_archivo_id)
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: rep_reporte_emitido: el acuse de recibo ya fue registrado y es inmutable'); END;

CREATE TRIGGER IF NOT EXISTS trg_aud_solicitud_derecho_datos__respuesta_congelada BEFORE UPDATE OF respondida, resultado ON aud_solicitud_derecho_datos
WHEN OLD.respondida IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_solicitud_derecho_datos: una solicitud ya respondida no puede modificarse'); END;

-- === 7. con_matriz_contable: permitir TRANSF_AHO interna (componente CAPITAL 210135->210135) ===
DROP TRIGGER IF EXISTS trg_con_matriz_contable__contexto_ins;
CREATE TRIGGER trg_con_matriz_contable__contexto_ins BEFORE INSERT ON con_matriz_contable
WHEN (NEW.cuenta_debe_id = NEW.cuenta_haber_id
      AND NOT ((SELECT codigo FROM tes_tipo_transaccion WHERE tipo_id = NEW.tipo_id) = 'TRANSF_AHO' AND NEW.componente = 'CAPITAL'))
  OR ((SELECT modulo FROM tes_tipo_transaccion WHERE tipo_id = NEW.tipo_id) <> 'CRE'
      AND (NEW.segmento_id IS NOT NULL OR NEW.estado_cartera IS NOT NULL OR NEW.componente = 'MORA'))
  OR (NEW.producto_id IS NOT NULL AND (
      ((SELECT tipo FROM cmp_producto_financiero WHERE producto_id = NEW.producto_id) = 'AHORRO'
       AND (SELECT modulo FROM tes_tipo_transaccion WHERE tipo_id = NEW.tipo_id) <> 'AHO')
      OR ((SELECT tipo FROM cmp_producto_financiero WHERE producto_id = NEW.producto_id) = 'CREDITO'
          AND (SELECT modulo FROM tes_tipo_transaccion WHERE tipo_id = NEW.tipo_id) <> 'CRE')))
  OR (NEW.producto_id IS NOT NULL AND NEW.segmento_id IS NOT NULL
      AND EXISTS (SELECT 1 FROM cre_producto_credito pc WHERE pc.producto_id = NEW.producto_id AND pc.segmento_id <> NEW.segmento_id))
BEGIN SELECT RAISE(ABORT, 'E-CON-021: con_matriz_contable: combinacion contextual invalida entre tipo de transaccion, producto, segmento, estado de cartera o cuentas'); END;

DROP TRIGGER IF EXISTS trg_con_matriz_contable__contexto_upd;
CREATE TRIGGER trg_con_matriz_contable__contexto_upd BEFORE UPDATE OF tipo_id, componente, producto_id, segmento_id, estado_cartera, cuenta_debe_id, cuenta_haber_id ON con_matriz_contable
WHEN (NEW.cuenta_debe_id = NEW.cuenta_haber_id
      AND NOT ((SELECT codigo FROM tes_tipo_transaccion WHERE tipo_id = NEW.tipo_id) = 'TRANSF_AHO' AND NEW.componente = 'CAPITAL'))
  OR ((SELECT modulo FROM tes_tipo_transaccion WHERE tipo_id = NEW.tipo_id) <> 'CRE'
      AND (NEW.segmento_id IS NOT NULL OR NEW.estado_cartera IS NOT NULL OR NEW.componente = 'MORA'))
  OR (NEW.producto_id IS NOT NULL AND (
      ((SELECT tipo FROM cmp_producto_financiero WHERE producto_id = NEW.producto_id) = 'AHORRO'
       AND (SELECT modulo FROM tes_tipo_transaccion WHERE tipo_id = NEW.tipo_id) <> 'AHO')
      OR ((SELECT tipo FROM cmp_producto_financiero WHERE producto_id = NEW.producto_id) = 'CREDITO'
          AND (SELECT modulo FROM tes_tipo_transaccion WHERE tipo_id = NEW.tipo_id) <> 'CRE')))
  OR (NEW.producto_id IS NOT NULL AND NEW.segmento_id IS NOT NULL
      AND EXISTS (SELECT 1 FROM cre_producto_credito pc WHERE pc.producto_id = NEW.producto_id AND pc.segmento_id <> NEW.segmento_id))
BEGIN SELECT RAISE(ABORT, 'E-CON-022: con_matriz_contable: combinacion contextual invalida entre tipo de transaccion, producto, segmento, estado de cartera o cuentas'); END;

-- === 8. Datos existentes: cre_tasa_maxima, RBAC d13, cuentas CUC base, tipos y con_matriz_contable ===
DROP TRIGGER IF EXISTS trg_cre_tasa_maxima__versionado;
UPDATE cre_tasa_maxima
SET tasa_efectiva_maxima = tasa_efectiva_maxima / 100
WHERE tasa_efectiva_maxima > 1000000;
CREATE TRIGGER trg_cre_tasa_maxima__versionado BEFORE UPDATE OF tasa_maxima_id, segmento_id, norma_id, tasa_efectiva_maxima, vigente_desde, registrado_en ON cre_tasa_maxima
BEGIN SELECT RAISE(ABORT, 'E-DAT-003: cre_tasa_maxima: version inmutable; cerrar vigente_hasta y crear una nueva'); END;

INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
SELECT rol_id, 'd13.desbloquear_o_dar_de_baja_a_un_usuario', 0
FROM aud_rol
WHERE rol_id IN ('a07564e0-6d4c-5561-9aa2-8530b9132c29', '01920000-0000-7000-8000-00000000a100');

INSERT OR IGNORE INTO con_plan_cuenta (cuenta_contable_id, codigo, nombre, nivel, padre_id, naturaleza, movimiento, reportable_seps, usada_por_caja, vigente_desde)
SELECT '01920000-0000-7000-8000-110115000001', '110115', 'Efectivo en bóveda', 4, 'c1949f33-9d73-545b-94a4-478ac8f2b294', 'D', 1, 1, 1, '2023-01-01'
WHERE EXISTS (SELECT 1 FROM con_plan_cuenta WHERE cuenta_contable_id = 'c1949f33-9d73-545b-94a4-478ac8f2b294')
  AND NOT EXISTS (SELECT 1 FROM con_plan_cuenta WHERE codigo = '110115');

INSERT OR IGNORE INTO con_plan_cuenta (cuenta_contable_id, codigo, nombre, nivel, padre_id, naturaleza, movimiento, reportable_seps, usada_por_caja, vigente_desde)
SELECT '01920000-0000-7000-8000-250400000001', '2504', 'Fondos institucionales de reserva y auxilio', 3, '2df4c7f5-93db-55e9-96f2-110d6b0d565b', 'A', 1, 1, 1, '2023-01-01'
WHERE EXISTS (SELECT 1 FROM con_plan_cuenta WHERE cuenta_contable_id = '2df4c7f5-93db-55e9-96f2-110d6b0d565b')
  AND NOT EXISTS (SELECT 1 FROM con_plan_cuenta WHERE codigo = '2504');

INSERT OR IGNORE INTO con_plan_cuenta (cuenta_contable_id, codigo, nombre, nivel, padre_id, naturaleza, movimiento, reportable_seps, usada_por_caja, vigente_desde)
SELECT '01920000-0000-7000-8000-340000000001', '34', 'APORTES PATRIMONIALES', 2, '738a5057-7fca-5c5c-892b-649287a280dd', 'A', 0, 1, 1, '2023-01-01'
WHERE EXISTS (SELECT 1 FROM con_plan_cuenta WHERE cuenta_contable_id = '738a5057-7fca-5c5c-892b-649287a280dd')
  AND NOT EXISTS (SELECT 1 FROM con_plan_cuenta WHERE codigo = '34');

INSERT OR IGNORE INTO con_plan_cuenta (cuenta_contable_id, codigo, nombre, nivel, padre_id, naturaleza, movimiento, reportable_seps, usada_por_caja, vigente_desde)
SELECT '01920000-0000-7000-8000-340100000001', '3401', 'Certificados de aportación de socios', 3, '01920000-0000-7000-8000-340000000001', 'A', 1, 1, 1, '2023-01-01'
WHERE EXISTS (SELECT 1 FROM con_plan_cuenta WHERE cuenta_contable_id = '01920000-0000-7000-8000-340000000001')
  AND NOT EXISTS (SELECT 1 FROM con_plan_cuenta WHERE codigo = '3401');

INSERT OR IGNORE INTO con_plan_cuenta (cuenta_contable_id, codigo, nombre, nivel, padre_id, naturaleza, movimiento, reportable_seps, usada_por_caja, vigente_desde)
SELECT '01920000-0000-7000-8000-450100000001', '4501', 'Gastos de personal y nómina', 3, '47339d94-7be7-58ec-9d9d-577995be11ab', 'D', 1, 1, 1, '2023-01-01'
WHERE EXISTS (SELECT 1 FROM con_plan_cuenta WHERE cuenta_contable_id = '47339d94-7be7-58ec-9d9d-577995be11ab')
  AND NOT EXISTS (SELECT 1 FROM con_plan_cuenta WHERE codigo = '4501');

INSERT OR IGNORE INTO con_plan_cuenta (cuenta_contable_id, codigo, nombre, nivel, padre_id, naturaleza, movimiento, reportable_seps, usada_por_caja, vigente_desde)
SELECT '01920000-0000-7000-8000-560500000001', '5605', 'Cuotas administrativas, cargos y otros ingresos operativos', 3, '08cf0dd7-b01a-5b64-9640-41306de1f235', 'A', 1, 1, 1, '2023-01-01'
WHERE EXISTS (SELECT 1 FROM con_plan_cuenta WHERE cuenta_contable_id = '08cf0dd7-b01a-5b64-9640-41306de1f235')
  AND NOT EXISTS (SELECT 1 FROM con_plan_cuenta WHERE codigo = '5605');

INSERT OR IGNORE INTO tes_tipo_transaccion (tipo_id, codigo, modulo, naturaleza, afecta_efectivo, permitida_norma, requiere_doble_firma, monto_doble_firma)
VALUES ('01920000-0000-7000-8000-00000000d001', 'DOTACION_BOVEDA', 'TES', 'I', 1, 1, 0, 0),
       ('01920000-0000-7000-8000-00000000d002', 'DEVOLUCION_BOVEDA', 'TES', 'E', 1, 1, 1, 0),
       ('01920000-0000-7000-8000-00000000d003', 'RECAUDACION_COMPUESTA', 'TES', 'I', 1, 1, 0, 0),
       ('01920000-0000-7000-8000-00000000d004', 'AJUSTE_SOBRANTE_ARQUEO', 'TES', 'I', 1, 1, 0, 0),
       ('01920000-0000-7000-8000-00000000d005', 'AJUSTE_FALTANTE_ARQUEO', 'TES', 'E', 1, 1, 1, 0);

UPDATE con_matriz_contable
SET cuenta_haber_id = '203b484e-563c-5c93-84cd-23e9ce5339dc'
WHERE matriz_id = '15dcb90c-26ed-58d0-91d9-3f083e19f9ce'
  AND cuenta_haber_id = 'e8cbb0d6-5969-5ede-9fee-e2cac0bee255'
  AND EXISTS (SELECT 1 FROM con_plan_cuenta WHERE cuenta_contable_id = '203b484e-563c-5c93-84cd-23e9ce5339dc');

UPDATE con_matriz_contable
SET cuenta_debe_id = '203b484e-563c-5c93-84cd-23e9ce5339dc'
WHERE matriz_id = '877b95fe-a27f-5f43-9f30-fa7033d8430d'
  AND cuenta_debe_id = 'e8cbb0d6-5969-5ede-9fee-e2cac0bee255'
  AND EXISTS (SELECT 1 FROM con_plan_cuenta WHERE cuenta_contable_id = '203b484e-563c-5c93-84cd-23e9ce5339dc');

UPDATE con_matriz_contable
SET cuenta_haber_id = (SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '5605' LIMIT 1)
WHERE matriz_id = '84322138-c7b3-5f8e-820b-3cfddbfe791e'
  AND cuenta_haber_id = '27b70578-b359-529a-ba71-b7841e92c041'
  AND EXISTS (SELECT 1 FROM con_plan_cuenta WHERE codigo = '5605');

INSERT OR IGNORE INTO con_matriz_contable (matriz_id, tipo_id, componente, producto_id, segmento_id, estado_cartera, cuenta_debe_id, cuenta_haber_id, vigente_desde, registrado_en)
SELECT v.matriz_id, v.tipo_id, v.componente, NULL, v.segmento_id, NULL, v.cuenta_debe_id, v.cuenta_haber_id, '2023-01-01', '2026-12-04T00:00:00.000Z'
FROM (
    SELECT '01920000-0000-7000-8000-00000000c101' AS matriz_id, '65a22a78-da7b-5e77-8489-6456ac1f05ef' AS tipo_id, 'CAPITAL' AS componente, NULL AS segmento_id, '27b70578-b359-529a-ba71-b7841e92c041' AS cuenta_debe_id, '27b70578-b359-529a-ba71-b7841e92c041' AS cuenta_haber_id
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c102', '01920000-0000-7000-8000-00000000d001', NULL, NULL, 'e8cbb0d6-5969-5ede-9fee-e2cac0bee255', (SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '110115' LIMIT 1)
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c103', '01920000-0000-7000-8000-00000000d002', NULL, NULL, (SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '110115' LIMIT 1), 'e8cbb0d6-5969-5ede-9fee-e2cac0bee255'
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c104', 'ad587c0a-9859-5bee-bdda-c46d1804bea0', 'FONDEO_EFECTIVO', NULL, '38161a1a-dd23-5c5c-a6ea-66c824db1002', 'e8cbb0d6-5969-5ede-9fee-e2cac0bee255'
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c105', 'ad587c0a-9859-5bee-bdda-c46d1804bea0', 'FONDEO_EFECTIVO', 'bbfb78f8-c75f-59c3-9964-80402e2768a4', '38161a1a-dd23-5c5c-a6ea-66c824db1002', 'e8cbb0d6-5969-5ede-9fee-e2cac0bee255'
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c106', 'ad587c0a-9859-5bee-bdda-c46d1804bea0', 'FONDEO_EFECTIVO', 'e79fae2c-931e-5d16-a3e3-7b0ad4a8269d', 'e3959696-d3c7-51b2-96b5-e60e0631176f', 'e8cbb0d6-5969-5ede-9fee-e2cac0bee255'
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c107', 'ad587c0a-9859-5bee-bdda-c46d1804bea0', 'FONDEO_EFECTIVO', 'c57d5972-704c-504a-8569-b8f555943fd9', 'e3959696-d3c7-51b2-96b5-e60e0631176f', 'e8cbb0d6-5969-5ede-9fee-e2cac0bee255'
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c108', 'ad587c0a-9859-5bee-bdda-c46d1804bea0', 'FONDEO_EFECTIVO', '8a4c2d10-3e5b-5f71-9c12-1b4e6f8a2205', 'e3959696-d3c7-51b2-96b5-e60e0631176f', 'e8cbb0d6-5969-5ede-9fee-e2cac0bee255'
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c109', 'ad587c0a-9859-5bee-bdda-c46d1804bea0', 'FONDEO_BANCO', NULL, '38161a1a-dd23-5c5c-a6ea-66c824db1002', '203b484e-563c-5c93-84cd-23e9ce5339dc'
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c110', 'ad587c0a-9859-5bee-bdda-c46d1804bea0', 'FONDEO_BANCO', 'bbfb78f8-c75f-59c3-9964-80402e2768a4', '38161a1a-dd23-5c5c-a6ea-66c824db1002', '203b484e-563c-5c93-84cd-23e9ce5339dc'
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c111', 'ad587c0a-9859-5bee-bdda-c46d1804bea0', 'FONDEO_BANCO', 'e79fae2c-931e-5d16-a3e3-7b0ad4a8269d', 'e3959696-d3c7-51b2-96b5-e60e0631176f', '203b484e-563c-5c93-84cd-23e9ce5339dc'
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c112', 'ad587c0a-9859-5bee-bdda-c46d1804bea0', 'FONDEO_BANCO', 'c57d5972-704c-504a-8569-b8f555943fd9', 'e3959696-d3c7-51b2-96b5-e60e0631176f', '203b484e-563c-5c93-84cd-23e9ce5339dc'
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c113', 'ad587c0a-9859-5bee-bdda-c46d1804bea0', 'FONDEO_BANCO', '8a4c2d10-3e5b-5f71-9c12-1b4e6f8a2205', 'e3959696-d3c7-51b2-96b5-e60e0631176f', '203b484e-563c-5c93-84cd-23e9ce5339dc'
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c114', 'bc78c104-0198-55d6-8477-af76cd61f8f5', NULL, NULL, 'e8cbb0d6-5969-5ede-9fee-e2cac0bee255', (SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '5605' LIMIT 1)
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c115', '2a822da0-1da8-5880-b91d-82473a3949ee', NULL, NULL, 'e8cbb0d6-5969-5ede-9fee-e2cac0bee255', (SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '5605' LIMIT 1)
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c116', '772f7d78-4931-5ae0-a35a-4c7eeb2ff2b9', NULL, NULL, '27b70578-b359-529a-ba71-b7841e92c041', '38161a1a-dd23-5c5c-a6ea-66c824db1002'
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c117', '772f7d78-4931-5ae0-a35a-4c7eeb2ff2b9', 'CAPITAL', NULL, '27b70578-b359-529a-ba71-b7841e92c041', '38161a1a-dd23-5c5c-a6ea-66c824db1002'
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c118', '772f7d78-4931-5ae0-a35a-4c7eeb2ff2b9', 'FONDEO_EFECTIVO', NULL, 'e8cbb0d6-5969-5ede-9fee-e2cac0bee255', '38161a1a-dd23-5c5c-a6ea-66c824db1002'
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c119', '772f7d78-4931-5ae0-a35a-4c7eeb2ff2b9', 'FONDEO_BANCO', NULL, '203b484e-563c-5c93-84cd-23e9ce5339dc', '38161a1a-dd23-5c5c-a6ea-66c824db1002'
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c120', '5b3cd016-445b-56af-92a6-775163f335f9', NULL, NULL, '259f0066-bf49-5005-b2ee-f3532ab4be9c', '203b484e-563c-5c93-84cd-23e9ce5339dc'
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c121', 'da908d70-8fa5-51f7-9fdf-9f71096a3038', NULL, NULL, (SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '4501' LIMIT 1), '203b484e-563c-5c93-84cd-23e9ce5339dc'
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c122', '568aff7e-22bf-585f-85de-7fb41d72ff84', NULL, NULL, '203b484e-563c-5c93-84cd-23e9ce5339dc', '0448db11-c1b3-5157-a1b7-657a5d77886a'
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c123', '9d876c0d-d70e-5b95-9c49-5b8ffde7475d', NULL, NULL, 'a43c519c-7284-5415-abdd-87863ebe70d1', '27b70578-b359-529a-ba71-b7841e92c041'
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c124', '9bd8766d-168c-5342-96c2-4f5f4cfe7f30', 'FONDEO_EFECTIVO', NULL, 'e8cbb0d6-5969-5ede-9fee-e2cac0bee255', '38161a1a-dd23-5c5c-a6ea-66c824db1002'
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c125', '9bd8766d-168c-5342-96c2-4f5f4cfe7f30', 'FONDEO_AHORRO', NULL, '27b70578-b359-529a-ba71-b7841e92c041', '38161a1a-dd23-5c5c-a6ea-66c824db1002'
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c126', '9bd8766d-168c-5342-96c2-4f5f4cfe7f30', 'FONDEO_BANCO', NULL, '203b484e-563c-5c93-84cd-23e9ce5339dc', '38161a1a-dd23-5c5c-a6ea-66c824db1002'
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c127', '9bd8766d-168c-5342-96c2-4f5f4cfe7f30', 'FONDEO_APORTACION', NULL, (SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '3401' LIMIT 1), '38161a1a-dd23-5c5c-a6ea-66c824db1002'
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c128', '01920000-0000-7000-8000-00000000d003', 'AHORRO', NULL, 'e8cbb0d6-5969-5ede-9fee-e2cac0bee255', '27b70578-b359-529a-ba71-b7841e92c041'
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c129', '01920000-0000-7000-8000-00000000d003', 'APORTACION_PATRIMONIAL', NULL, 'e8cbb0d6-5969-5ede-9fee-e2cac0bee255', (SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '3401' LIMIT 1)
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c130', '01920000-0000-7000-8000-00000000d003', 'FONDO_INSTITUCIONAL', NULL, 'e8cbb0d6-5969-5ede-9fee-e2cac0bee255', (SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '2504' LIMIT 1)
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c131', '01920000-0000-7000-8000-00000000d003', 'CARGO_SOCIO', NULL, 'e8cbb0d6-5969-5ede-9fee-e2cac0bee255', (SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '5605' LIMIT 1)
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c132', '01920000-0000-7000-8000-00000000d004', NULL, NULL, 'e8cbb0d6-5969-5ede-9fee-e2cac0bee255', (SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '5605' LIMIT 1)
    UNION ALL SELECT '01920000-0000-7000-8000-00000000c133', '01920000-0000-7000-8000-00000000d005', NULL, NULL, 'c227169a-2b7a-5b9b-aa9a-8ea002c27121', 'e8cbb0d6-5969-5ede-9fee-e2cac0bee255'
) v
WHERE v.cuenta_debe_id IS NOT NULL
  AND v.cuenta_haber_id IS NOT NULL
  AND EXISTS (SELECT 1 FROM tes_tipo_transaccion t WHERE t.tipo_id = v.tipo_id)
  AND EXISTS (SELECT 1 FROM con_plan_cuenta pd WHERE pd.cuenta_contable_id = v.cuenta_debe_id)
  AND EXISTS (SELECT 1 FROM con_plan_cuenta ph WHERE ph.cuenta_contable_id = v.cuenta_haber_id)
  AND NOT EXISTS (
      SELECT 1 FROM con_matriz_contable m
      WHERE m.tipo_id = v.tipo_id
        AND COALESCE(m.componente, '') = COALESCE(v.componente, '')
        AND m.producto_id IS NULL
        AND COALESCE(m.segmento_id, '') = COALESCE(v.segmento_id, '')
        AND m.estado_cartera IS NULL
        AND m.vigente_desde = '2023-01-01'
  );
