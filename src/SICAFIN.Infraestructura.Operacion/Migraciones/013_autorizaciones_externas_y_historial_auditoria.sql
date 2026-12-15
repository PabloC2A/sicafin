-- SQLite v12 -> v13: Autorizaciones Institucionales Externas e Historial Funcional de Auditoría (Audit Trail)
CREATE TABLE IF NOT EXISTS aut_referencia_autorizacion (
    autorizacion_id TEXT PRIMARY KEY CHECK (length(autorizacion_id) = 36),
    referencia TEXT NOT NULL CHECK (length(trim(referencia)) > 0 AND length(referencia) <= 200),
    fecha_autorizacion TEXT CHECK (fecha_autorizacion IS NULL OR date(fecha_autorizacion) IS fecha_autorizacion),
    emitida_por TEXT CHECK (emitida_por IS NULL OR length(emitida_por) <= 200),
    documento_id TEXT CHECK (documento_id IS NULL OR length(documento_id) = 36),
    observacion TEXT CHECK (observacion IS NULL OR length(observacion) <= 500),
    registrado_por TEXT NOT NULL CHECK (length(registrado_por) = 36),
    registrado_en TEXT NOT NULL CHECK (length(trim(registrado_en)) > 0),
    FOREIGN KEY (documento_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (registrado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;

ALTER TABLE cmp_producto_financiero ADD COLUMN autorizacion_id TEXT CHECK (autorizacion_id IS NULL OR length(autorizacion_id) = 36) REFERENCES aut_referencia_autorizacion (autorizacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT;
ALTER TABLE per_socio ADD COLUMN autorizacion_id TEXT CHECK (autorizacion_id IS NULL OR length(autorizacion_id) = 36) REFERENCES aut_referencia_autorizacion (autorizacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT;
ALTER TABLE per_socio_estado_hist ADD COLUMN autorizacion_id TEXT CHECK (autorizacion_id IS NULL OR length(autorizacion_id) = 36) REFERENCES aut_referencia_autorizacion (autorizacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT;
ALTER TABLE cre_solicitud_credito ADD COLUMN autorizacion_id TEXT CHECK (autorizacion_id IS NULL OR length(autorizacion_id) = 36) REFERENCES aut_referencia_autorizacion (autorizacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT;
ALTER TABLE con_cierre_ejercicio ADD COLUMN autorizacion_id TEXT CHECK (autorizacion_id IS NULL OR length(autorizacion_id) = 36) REFERENCES aut_referencia_autorizacion (autorizacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT;

-- Reconstruir per_verificacion_vinculo para permitir certificación por usuario autenticado (sin gob_dignatario)
CREATE TABLE per_verificacion_vinculo__v13 (
    verificacion_vinculo_id TEXT PRIMARY KEY CHECK (length(verificacion_vinculo_id) = 36),
    socio_id TEXT NOT NULL CHECK (length(socio_id) = 36),
    vinculo_id TEXT NOT NULL CHECK (length(vinculo_id) = 36),
    evidencia TEXT NOT NULL CHECK (length(trim(evidencia)) > 0 AND length(evidencia) <= 2000),
    archivo_id TEXT CHECK (length(archivo_id) = 36),
    certificado_por TEXT CHECK (certificado_por IS NULL OR length(certificado_por) = 36),
    certificado_por_usuario_id TEXT CHECK (certificado_por_usuario_id IS NULL OR length(certificado_por_usuario_id) = 36),
    fecha TEXT NOT NULL CHECK (date(fecha) IS fecha),
    proxima_revision TEXT NOT NULL CHECK (date(proxima_revision) IS proxima_revision),
    CHECK (certificado_por IS NOT NULL OR certificado_por_usuario_id IS NOT NULL),
    FOREIGN KEY (socio_id) REFERENCES per_socio (socio_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (vinculo_id) REFERENCES reg_vinculo_comun (vinculo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (certificado_por) REFERENCES gob_dignatario (dignatario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (certificado_por_usuario_id) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;

INSERT INTO per_verificacion_vinculo__v13 (
    verificacion_vinculo_id, socio_id, vinculo_id, evidencia, archivo_id,
    certificado_por, certificado_por_usuario_id, fecha, proxima_revision
)
SELECT
    verificacion_vinculo_id, socio_id, vinculo_id, evidencia, archivo_id,
    certificado_por, NULL, fecha, proxima_revision
FROM per_verificacion_vinculo;

DROP TABLE per_verificacion_vinculo;
ALTER TABLE per_verificacion_vinculo__v13 RENAME TO per_verificacion_vinculo;

CREATE INDEX IF NOT EXISTS ix_per_verificacion_vinculo__socio_id ON per_verificacion_vinculo (socio_id);
CREATE INDEX IF NOT EXISTS ix_per_verificacion_vinculo__vinculo_id ON per_verificacion_vinculo (vinculo_id);
CREATE INDEX IF NOT EXISTS ix_per_verificacion_vinculo__archivo_id ON per_verificacion_vinculo (archivo_id);
CREATE INDEX IF NOT EXISTS ix_per_verificacion_vinculo__certificado_por ON per_verificacion_vinculo (certificado_por);
CREATE INDEX IF NOT EXISTS ix_per_verificacion_vinculo__certificado_por_usuario_id ON per_verificacion_vinculo (certificado_por_usuario_id);

CREATE TRIGGER IF NOT EXISTS trg_per_verificacion_vinculo__no_delete BEFORE DELETE ON per_verificacion_vinculo
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: per_verificacion_vinculo: registro no eliminable (I)'); END;

CREATE TRIGGER IF NOT EXISTS trg_per_verificacion_vinculo__solo_insercion BEFORE UPDATE OF verificacion_vinculo_id, socio_id, vinculo_id, evidencia, archivo_id, certificado_por, certificado_por_usuario_id, fecha, proxima_revision ON per_verificacion_vinculo
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: per_verificacion_vinculo: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER IF NOT EXISTS trg_per_verificacion_vinculo__aud_insert AFTER INSERT ON per_verificacion_vinculo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_verificacion_vinculo', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_verificacion_vinculo|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.verificacion_vinculo_id AS TEXT) AS rid,
               NULL AS ant, json_object('verificacion_vinculo_id', NEW.verificacion_vinculo_id, 'socio_id', NEW.socio_id, 'vinculo_id', NEW.vinculo_id, 'evidencia', NEW.evidencia, 'archivo_id', NEW.archivo_id, 'certificado_por', NEW.certificado_por, 'certificado_por_usuario_id', NEW.certificado_por_usuario_id, 'fecha', NEW.fecha, 'proxima_revision', NEW.proxima_revision) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE INDEX IF NOT EXISTS idx_aut_referencia_fecha ON aut_referencia_autorizacion (fecha_autorizacion);
CREATE INDEX IF NOT EXISTS idx_aut_referencia_registrado_en ON aut_referencia_autorizacion (registrado_en DESC);

CREATE TRIGGER IF NOT EXISTS trg_aut_referencia_autorizacion__no_delete BEFORE DELETE ON aut_referencia_autorizacion
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-002: no se puede eliminar referencias de autorización institucional');
END;

CREATE TRIGGER IF NOT EXISTS trg_aut_referencia_autorizacion__aud_insert AFTER INSERT ON aut_referencia_autorizacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aut_referencia_autorizacion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aut_referencia_autorizacion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.autorizacion_id AS TEXT) AS rid,
               NULL AS ant, json_object('autorizacion_id', NEW.autorizacion_id, 'referencia', NEW.referencia, 'fecha_autorizacion', NEW.fecha_autorizacion, 'emitida_por', NEW.emitida_por, 'documento_id', NEW.documento_id, 'registrado_por', NEW.registrado_por) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_aut_referencia_autorizacion__aud_update AFTER UPDATE ON aut_referencia_autorizacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aut_referencia_autorizacion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aut_referencia_autorizacion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.autorizacion_id AS TEXT) AS rid,
               json_object('autorizacion_id', OLD.autorizacion_id, 'referencia', OLD.referencia, 'fecha_autorizacion', OLD.fecha_autorizacion, 'emitida_por', OLD.emitida_por, 'documento_id', OLD.documento_id) AS ant,
               json_object('autorizacion_id', NEW.autorizacion_id, 'referencia', NEW.referencia, 'fecha_autorizacion', NEW.fecha_autorizacion, 'emitida_por', NEW.emitida_por, 'documento_id', NEW.documento_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TABLE IF NOT EXISTS aud_evento_operacion (
    evento_operacion_id TEXT PRIMARY KEY CHECK (length(evento_operacion_id) = 36),
    sesion_usuario_id TEXT NOT NULL CHECK (length(sesion_usuario_id) = 36),
    usuario_id TEXT NOT NULL CHECK (length(usuario_id) = 36),
    comando_id TEXT CHECK (comando_id IS NULL OR length(comando_id) = 36),
    fecha_hora_utc TEXT NOT NULL CHECK (length(trim(fecha_hora_utc)) > 0),
    modulo TEXT NOT NULL CHECK (length(trim(modulo)) > 0 AND length(modulo) <= 60),
    operacion TEXT NOT NULL CHECK (length(trim(operacion)) > 0 AND length(operacion) <= 120),
    entidad TEXT NOT NULL CHECK (length(trim(entidad)) > 0 AND length(entidad) <= 80),
    recurso_id TEXT NOT NULL CHECK (length(trim(recurso_id)) > 0 AND length(recurso_id) <= 80),
    resultado TEXT NOT NULL CHECK (resultado IN ('EXITO', 'RECHAZADO', 'REVERTIDO')),
    motivo TEXT CHECK (motivo IS NULL OR length(motivo) <= 500),
    autorizacion_id TEXT CHECK (autorizacion_id IS NULL OR length(autorizacion_id) = 36),
    asiento_id TEXT CHECK (asiento_id IS NULL OR length(asiento_id) = 36),
    comprobante_codigo TEXT CHECK (comprobante_codigo IS NULL OR length(comprobante_codigo) <= 80),
    detalle_resumen TEXT CHECK (detalle_resumen IS NULL OR length(detalle_resumen) <= 2000),
    FOREIGN KEY (sesion_usuario_id) REFERENCES aud_sesion_usuario (sesion_usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (usuario_id) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (autorizacion_id) REFERENCES aut_referencia_autorizacion (autorizacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (asiento_id) REFERENCES con_asiento_contable (asiento_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;

CREATE INDEX IF NOT EXISTS idx_aud_evento_operacion_fecha ON aud_evento_operacion (fecha_hora_utc DESC);
CREATE INDEX IF NOT EXISTS idx_aud_evento_operacion_modulo_op ON aud_evento_operacion (modulo, operacion);
CREATE INDEX IF NOT EXISTS idx_aud_evento_operacion_usuario_fecha ON aud_evento_operacion (usuario_id, fecha_hora_utc DESC);
CREATE INDEX IF NOT EXISTS idx_aud_evento_operacion_entidad_rec ON aud_evento_operacion (entidad, recurso_id);

CREATE TRIGGER IF NOT EXISTS trg_aud_evento_operacion__no_update BEFORE UPDATE ON aud_evento_operacion
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-002: el historial funcional de auditoría es de solo inserción');
END;

CREATE TRIGGER IF NOT EXISTS trg_aud_evento_operacion__no_delete BEFORE DELETE ON aud_evento_operacion
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-002: no se puede eliminar registros del historial funcional de auditoría');
END;
