-- SQLite v4 -> v5. The host owns the exclusive transaction and the backup.
-- A contract must be unambiguous and reconciled before rebuilding any table.
CREATE TEMP TABLE validar_contratos (
    valido INTEGER NOT NULL CONSTRAINT contrato_unico_y_conciliado CHECK (valido = 1)
);
INSERT INTO validar_contratos
SELECT NOT EXISTS (
    SELECT 1 FROM aho_cuenta_ahorro AS c
    LEFT JOIN aho_saldo_componente AS s USING (cuenta_ahorro_id)
    GROUP BY c.cuenta_ahorro_id
    HAVING count(s.componente_id) <> 1 OR max(s.saldo) <> c.saldo_contable
) AND NOT EXISTS (SELECT 1 FROM v_aho_conciliacion_saldos)
  AND NOT EXISTS (
    SELECT 1 FROM aho_movimiento_ahorro AS m
    LEFT JOIN aho_saldo_componente AS s USING (cuenta_ahorro_id, componente_id)
    WHERE s.componente_id IS NULL
);
DROP TABLE temp.validar_contratos;

DROP VIEW v_aho_saldo_disponible;
DROP VIEW v_aho_conciliacion_saldos;
DROP INDEX uq_cmp_producto_financiero_ahorro_activo;

CREATE TEMP TABLE copia_aho_componente_ahorro AS SELECT * FROM aho_componente_ahorro;
DROP TABLE aho_componente_ahorro;
CREATE TABLE aho_version_producto (
    version_producto_id TEXT PRIMARY KEY CHECK (length(version_producto_id) = 36),
    producto_id TEXT NOT NULL CHECK (length(producto_id) = 36),
    codigo TEXT NOT NULL CHECK (length(trim(codigo)) > 0 AND length(codigo) <= 200),
    activo INTEGER NOT NULL CHECK (activo IN (0, 1)),
    retirable INTEGER NOT NULL CHECK (retirable IN (0, 1)),
    aporte_periodico INTEGER CHECK (aporte_periodico >= 0 AND abs(aporte_periodico) <= 999999999999999),
    periodicidad TEXT CHECK (periodicidad IN ('MENSUAL', 'QUINCENAL', 'POR_REUNION')),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    saldo_minimo INTEGER NOT NULL DEFAULT 0 CHECK (saldo_minimo >= 0 AND abs(saldo_minimo) <= 999999999999999),
    numero_version INTEGER NOT NULL DEFAULT 1 CHECK (numero_version >= 1),
    UNIQUE (producto_id, numero_version),
    CHECK ((aporte_periodico IS NULL) = (periodicidad IS NULL)),
    FOREIGN KEY (producto_id) REFERENCES cmp_producto_financiero (producto_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
INSERT INTO aho_version_producto (version_producto_id, producto_id, codigo, activo, retirable, aporte_periodico, periodicidad, resolucion_id, saldo_minimo)
SELECT componente_id, producto_id, codigo, activo, retirable, aporte_periodico, periodicidad, resolucion_id, saldo_minimo FROM temp.copia_aho_componente_ahorro;
DROP TABLE temp.copia_aho_componente_ahorro;

CREATE TEMP TABLE copia_aho_saldo_componente AS SELECT * FROM aho_saldo_componente;
DROP TABLE aho_saldo_componente;
CREATE TABLE aho_contrato_ahorro (
    cuenta_ahorro_id TEXT NOT NULL CHECK (length(cuenta_ahorro_id) = 36),
    version_producto_id TEXT NOT NULL CHECK (length(version_producto_id) = 36),
    PRIMARY KEY (cuenta_ahorro_id),
    FOREIGN KEY (cuenta_ahorro_id) REFERENCES aho_cuenta_ahorro (cuenta_ahorro_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (version_producto_id) REFERENCES aho_version_producto (version_producto_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    UNIQUE (cuenta_ahorro_id, version_producto_id)
) STRICT, WITHOUT ROWID;
INSERT INTO aho_contrato_ahorro (cuenta_ahorro_id, version_producto_id)
SELECT cuenta_ahorro_id, componente_id FROM temp.copia_aho_saldo_componente;
DROP TABLE temp.copia_aho_saldo_componente;

CREATE TEMP TABLE copia_aho_tasa_ahorro AS SELECT * FROM aho_tasa_ahorro;
DROP TABLE aho_tasa_ahorro;
CREATE TABLE aho_tasa_ahorro (
    tasa_id TEXT PRIMARY KEY CHECK (length(tasa_id) = 36),
    version_producto_id TEXT NOT NULL CHECK (length(version_producto_id) = 36),
    tasa_nominal_anual INTEGER NOT NULL CHECK (tasa_nominal_anual >= 0 AND abs(tasa_nominal_anual) <= 999999999),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    vigente_hasta TEXT CHECK (date(vigente_hasta) IS vigente_hasta),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    registrado_en TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')) CHECK (strftime('%Y-%m-%dT%H:%M:%S', registrado_en) IS substr(registrado_en, 1, 19) AND registrado_en LIKE '%Z'),
    CHECK (vigente_hasta IS NULL OR vigente_hasta >= vigente_desde),
    FOREIGN KEY (version_producto_id) REFERENCES aho_version_producto (version_producto_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
INSERT INTO aho_tasa_ahorro (tasa_id, version_producto_id, tasa_nominal_anual, vigente_desde, vigente_hasta, resolucion_id, registrado_en)
SELECT tasa_id, componente_id, tasa_nominal_anual, vigente_desde, vigente_hasta, resolucion_id, registrado_en FROM temp.copia_aho_tasa_ahorro;
DROP TABLE temp.copia_aho_tasa_ahorro;

CREATE TEMP TABLE copia_aho_movimiento_ahorro AS SELECT * FROM aho_movimiento_ahorro;
DROP TABLE aho_movimiento_ahorro;
CREATE TABLE aho_movimiento_ahorro (
    movimiento_id TEXT PRIMARY KEY CHECK (length(movimiento_id) = 36),
    transaccion_id TEXT NOT NULL CHECK (length(transaccion_id) = 36),
    cuenta_ahorro_id TEXT NOT NULL CHECK (length(cuenta_ahorro_id) = 36),
    version_producto_id TEXT NOT NULL CHECK (length(version_producto_id) = 36),
    naturaleza TEXT NOT NULL CHECK (naturaleza IN ('C', 'D')),
    valor INTEGER NOT NULL CHECK (valor >= 0 AND abs(valor) <= 999999999999999),
    saldo_resultante INTEGER NOT NULL CHECK (saldo_resultante >= 0 AND abs(saldo_resultante) <= 999999999999999),
    fecha_valor TEXT NOT NULL CHECK (date(fecha_valor) IS fecha_valor),
    secuencia_movimiento INTEGER NOT NULL DEFAULT 1 CHECK (secuencia_movimiento >= 1),
    revierte_movimiento_id TEXT UNIQUE CHECK (length(revierte_movimiento_id) = 36),
    UNIQUE (cuenta_ahorro_id, secuencia_movimiento),
    CHECK (valor > 0),
    CHECK (revierte_movimiento_id IS NOT movimiento_id),
    FOREIGN KEY (transaccion_id) REFERENCES tes_transaccion (transaccion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (cuenta_ahorro_id) REFERENCES aho_cuenta_ahorro (cuenta_ahorro_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (version_producto_id) REFERENCES aho_version_producto (version_producto_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (revierte_movimiento_id) REFERENCES aho_movimiento_ahorro (movimiento_id) ON UPDATE RESTRICT ON DELETE RESTRICT DEFERRABLE INITIALLY DEFERRED,
    FOREIGN KEY (cuenta_ahorro_id, version_producto_id) REFERENCES aho_contrato_ahorro (cuenta_ahorro_id, version_producto_id) ON UPDATE RESTRICT ON DELETE RESTRICT DEFERRABLE INITIALLY DEFERRED
) STRICT;
INSERT INTO aho_movimiento_ahorro (movimiento_id, transaccion_id, cuenta_ahorro_id, version_producto_id, naturaleza, valor, saldo_resultante, fecha_valor, secuencia_movimiento, revierte_movimiento_id)
SELECT movimiento_id, transaccion_id, cuenta_ahorro_id, componente_id, naturaleza, valor, saldo_resultante, fecha_valor, secuencia_movimiento, revierte_movimiento_id FROM temp.copia_aho_movimiento_ahorro;
DROP TABLE temp.copia_aho_movimiento_ahorro;

CREATE TEMP TABLE copia_aud_intencion_financiera AS SELECT * FROM aud_intencion_financiera;
DROP TABLE aud_intencion_financiera;
CREATE TABLE aud_intencion_financiera (
    intencion_financiera_id TEXT PRIMARY KEY CHECK (length(intencion_financiera_id) = 36),
    version INTEGER NOT NULL DEFAULT 1 CHECK (version >= 1),
    tipo_operacion TEXT NOT NULL CHECK (length(trim(tipo_operacion)) > 0 AND length(tipo_operacion) <= 100),
    cuenta_id TEXT CHECK (length(cuenta_id) = 36),
    version_producto_id TEXT CHECK (length(version_producto_id) = 36),
    monto_centavos INTEGER NOT NULL CHECK (monto_centavos > 0 AND abs(monto_centavos) <= 999999999999999),
    turno_id TEXT CHECK (length(turno_id) = 36),
    fecha_operativa TEXT NOT NULL CHECK (date(fecha_operativa) IS fecha_operativa),
    solicitante_id TEXT NOT NULL CHECK (length(solicitante_id) = 36),
    payload_canonico_json TEXT NOT NULL CHECK (length(trim(payload_canonico_json)) > 0),
    huella_intencion TEXT NOT NULL CHECK (length(huella_intencion) = 64 AND huella_intencion NOT GLOB '*[^0-9a-f]*'),
    creada_en TEXT NOT NULL CHECK (strftime('%Y-%m-%dT%H:%M:%S', creada_en) IS substr(creada_en, 1, 19) AND creada_en LIKE '%Z'),
    FOREIGN KEY (turno_id) REFERENCES tes_turno_caja (turno_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (solicitante_id) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
INSERT INTO aud_intencion_financiera (intencion_financiera_id, version, tipo_operacion, cuenta_id, version_producto_id, monto_centavos, turno_id, fecha_operativa, solicitante_id, payload_canonico_json, huella_intencion, creada_en)
SELECT intencion_financiera_id, version, tipo_operacion, cuenta_id, componente_id, monto_centavos, turno_id, fecha_operativa, solicitante_id, payload_canonico_json, huella_intencion, creada_en FROM temp.copia_aud_intencion_financiera;
DROP TABLE temp.copia_aud_intencion_financiera;

CREATE INDEX ix_aho_version_producto__resolucion_id ON aho_version_producto (resolucion_id);

CREATE INDEX ix_aho_contrato_ahorro__version_producto_id ON aho_contrato_ahorro (version_producto_id);

CREATE INDEX ix_aho_tasa_ahorro__version_producto_id ON aho_tasa_ahorro (version_producto_id);

CREATE INDEX ix_aho_tasa_ahorro__resolucion_id ON aho_tasa_ahorro (resolucion_id);

CREATE INDEX ix_aho_movimiento_ahorro__transaccion_id ON aho_movimiento_ahorro (transaccion_id);

CREATE INDEX ix_aho_movimiento_ahorro__cuenta_ahorro_id ON aho_movimiento_ahorro (cuenta_ahorro_id);

CREATE INDEX ix_aho_movimiento_ahorro__version_producto_id ON aho_movimiento_ahorro (version_producto_id);

CREATE INDEX ix_aho_movimiento_ahorro__cuenta_ahorro_id_fecha_valor ON aho_movimiento_ahorro (cuenta_ahorro_id, fecha_valor);

CREATE INDEX ix_aud_intencion_financiera__turno_id ON aud_intencion_financiera (turno_id);

CREATE INDEX ix_aud_intencion_financiera__solicitante_id ON aud_intencion_financiera (solicitante_id);

CREATE INDEX ix_aud_intencion_financiera__fecha_operativa ON aud_intencion_financiera (fecha_operativa);

CREATE UNIQUE INDEX uq_aho_version_ofertada ON aho_version_producto (producto_id) WHERE activo = 1;

CREATE TRIGGER trg_aho_version_producto__no_delete BEFORE DELETE ON aho_version_producto
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aho_version_producto: registro no eliminable (V)'); END;

CREATE TRIGGER trg_aho_tasa_ahorro__no_delete BEFORE DELETE ON aho_tasa_ahorro
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aho_tasa_ahorro: registro no eliminable (V)'); END;

CREATE TRIGGER trg_aho_movimiento_ahorro__no_delete BEFORE DELETE ON aho_movimiento_ahorro
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aho_movimiento_ahorro: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aho_contrato_ahorro__no_delete BEFORE DELETE ON aho_contrato_ahorro
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aho_contrato_ahorro: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aud_intencion_financiera__no_delete BEFORE DELETE ON aud_intencion_financiera
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aud_intencion_financiera: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aho_version_producto__aud_insert AFTER INSERT ON aho_version_producto
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_version_producto', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_version_producto|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.version_producto_id AS TEXT) AS rid,
               NULL AS ant, json_object('version_producto_id', NEW.version_producto_id, 'producto_id', NEW.producto_id, 'codigo', NEW.codigo, 'activo', NEW.activo, 'retirable', NEW.retirable, 'aporte_periodico', NEW.aporte_periodico, 'periodicidad', NEW.periodicidad, 'resolucion_id', NEW.resolucion_id, 'saldo_minimo', NEW.saldo_minimo, 'numero_version', NEW.numero_version) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aho_version_producto__aud_update AFTER UPDATE ON aho_version_producto
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_version_producto', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_version_producto|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.version_producto_id AS TEXT) AS rid,
               json_object('version_producto_id', OLD.version_producto_id, 'producto_id', OLD.producto_id, 'codigo', OLD.codigo, 'activo', OLD.activo, 'retirable', OLD.retirable, 'aporte_periodico', OLD.aporte_periodico, 'periodicidad', OLD.periodicidad, 'resolucion_id', OLD.resolucion_id, 'saldo_minimo', OLD.saldo_minimo, 'numero_version', OLD.numero_version) AS ant, json_object('version_producto_id', NEW.version_producto_id, 'producto_id', NEW.producto_id, 'codigo', NEW.codigo, 'activo', NEW.activo, 'retirable', NEW.retirable, 'aporte_periodico', NEW.aporte_periodico, 'periodicidad', NEW.periodicidad, 'resolucion_id', NEW.resolucion_id, 'saldo_minimo', NEW.saldo_minimo, 'numero_version', NEW.numero_version) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aho_version_producto__aud_delete AFTER DELETE ON aho_version_producto
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_version_producto', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_version_producto|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.version_producto_id AS TEXT) AS rid,
               json_object('version_producto_id', OLD.version_producto_id, 'producto_id', OLD.producto_id, 'codigo', OLD.codigo, 'activo', OLD.activo, 'retirable', OLD.retirable, 'aporte_periodico', OLD.aporte_periodico, 'periodicidad', OLD.periodicidad, 'resolucion_id', OLD.resolucion_id, 'saldo_minimo', OLD.saldo_minimo, 'numero_version', OLD.numero_version) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aho_contrato_ahorro__aud_insert AFTER INSERT ON aho_contrato_ahorro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_contrato_ahorro', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_contrato_ahorro|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.cuenta_ahorro_id AS TEXT) AS rid,
               NULL AS ant, json_object('cuenta_ahorro_id', NEW.cuenta_ahorro_id, 'version_producto_id', NEW.version_producto_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aho_tasa_ahorro__aud_insert AFTER INSERT ON aho_tasa_ahorro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_tasa_ahorro', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_tasa_ahorro|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.tasa_id AS TEXT) AS rid,
               NULL AS ant, json_object('tasa_id', NEW.tasa_id, 'version_producto_id', NEW.version_producto_id, 'tasa_nominal_anual', NEW.tasa_nominal_anual, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'resolucion_id', NEW.resolucion_id, 'registrado_en', NEW.registrado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aho_tasa_ahorro__aud_update AFTER UPDATE ON aho_tasa_ahorro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_tasa_ahorro', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_tasa_ahorro|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.tasa_id AS TEXT) AS rid,
               json_object('tasa_id', OLD.tasa_id, 'version_producto_id', OLD.version_producto_id, 'tasa_nominal_anual', OLD.tasa_nominal_anual, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'resolucion_id', OLD.resolucion_id, 'registrado_en', OLD.registrado_en) AS ant, json_object('tasa_id', NEW.tasa_id, 'version_producto_id', NEW.version_producto_id, 'tasa_nominal_anual', NEW.tasa_nominal_anual, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'resolucion_id', NEW.resolucion_id, 'registrado_en', NEW.registrado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aho_tasa_ahorro__aud_delete AFTER DELETE ON aho_tasa_ahorro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_tasa_ahorro', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_tasa_ahorro|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.tasa_id AS TEXT) AS rid,
               json_object('tasa_id', OLD.tasa_id, 'version_producto_id', OLD.version_producto_id, 'tasa_nominal_anual', OLD.tasa_nominal_anual, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'resolucion_id', OLD.resolucion_id, 'registrado_en', OLD.registrado_en) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aho_movimiento_ahorro__aud_insert AFTER INSERT ON aho_movimiento_ahorro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_movimiento_ahorro', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_movimiento_ahorro|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.movimiento_id AS TEXT) AS rid,
               NULL AS ant, json_object('movimiento_id', NEW.movimiento_id, 'transaccion_id', NEW.transaccion_id, 'cuenta_ahorro_id', NEW.cuenta_ahorro_id, 'version_producto_id', NEW.version_producto_id, 'naturaleza', NEW.naturaleza, 'valor', NEW.valor, 'saldo_resultante', NEW.saldo_resultante, 'fecha_valor', NEW.fecha_valor, 'secuencia_movimiento', NEW.secuencia_movimiento, 'revierte_movimiento_id', NEW.revierte_movimiento_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aho_movimiento_ahorro__aud_update AFTER UPDATE ON aho_movimiento_ahorro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_movimiento_ahorro', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_movimiento_ahorro|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.movimiento_id AS TEXT) AS rid,
               json_object('movimiento_id', OLD.movimiento_id, 'transaccion_id', OLD.transaccion_id, 'cuenta_ahorro_id', OLD.cuenta_ahorro_id, 'version_producto_id', OLD.version_producto_id, 'naturaleza', OLD.naturaleza, 'valor', OLD.valor, 'saldo_resultante', OLD.saldo_resultante, 'fecha_valor', OLD.fecha_valor, 'secuencia_movimiento', OLD.secuencia_movimiento, 'revierte_movimiento_id', OLD.revierte_movimiento_id) AS ant, json_object('movimiento_id', NEW.movimiento_id, 'transaccion_id', NEW.transaccion_id, 'cuenta_ahorro_id', NEW.cuenta_ahorro_id, 'version_producto_id', NEW.version_producto_id, 'naturaleza', NEW.naturaleza, 'valor', NEW.valor, 'saldo_resultante', NEW.saldo_resultante, 'fecha_valor', NEW.fecha_valor, 'secuencia_movimiento', NEW.secuencia_movimiento, 'revierte_movimiento_id', NEW.revierte_movimiento_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aho_movimiento_ahorro__aud_delete AFTER DELETE ON aho_movimiento_ahorro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_movimiento_ahorro', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_movimiento_ahorro|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.movimiento_id AS TEXT) AS rid,
               json_object('movimiento_id', OLD.movimiento_id, 'transaccion_id', OLD.transaccion_id, 'cuenta_ahorro_id', OLD.cuenta_ahorro_id, 'version_producto_id', OLD.version_producto_id, 'naturaleza', OLD.naturaleza, 'valor', OLD.valor, 'saldo_resultante', OLD.saldo_resultante, 'fecha_valor', OLD.fecha_valor, 'secuencia_movimiento', OLD.secuencia_movimiento, 'revierte_movimiento_id', OLD.revierte_movimiento_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_intencion_financiera__aud_insert AFTER INSERT ON aud_intencion_financiera
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_intencion_financiera', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_intencion_financiera|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.intencion_financiera_id AS TEXT) AS rid,
               NULL AS ant, json_object('intencion_financiera_id', NEW.intencion_financiera_id, 'version', NEW.version, 'tipo_operacion', NEW.tipo_operacion, 'cuenta_id', NEW.cuenta_id, 'version_producto_id', NEW.version_producto_id, 'monto_centavos', NEW.monto_centavos, 'turno_id', NEW.turno_id, 'fecha_operativa', NEW.fecha_operativa, 'solicitante_id', NEW.solicitante_id, 'payload_canonico_json', NEW.payload_canonico_json, 'huella_intencion', NEW.huella_intencion, 'creada_en', NEW.creada_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_intencion_financiera__aud_update AFTER UPDATE ON aud_intencion_financiera
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_intencion_financiera', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_intencion_financiera|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.intencion_financiera_id AS TEXT) AS rid,
               json_object('intencion_financiera_id', OLD.intencion_financiera_id, 'version', OLD.version, 'tipo_operacion', OLD.tipo_operacion, 'cuenta_id', OLD.cuenta_id, 'version_producto_id', OLD.version_producto_id, 'monto_centavos', OLD.monto_centavos, 'turno_id', OLD.turno_id, 'fecha_operativa', OLD.fecha_operativa, 'solicitante_id', OLD.solicitante_id, 'payload_canonico_json', OLD.payload_canonico_json, 'huella_intencion', OLD.huella_intencion, 'creada_en', OLD.creada_en) AS ant, json_object('intencion_financiera_id', NEW.intencion_financiera_id, 'version', NEW.version, 'tipo_operacion', NEW.tipo_operacion, 'cuenta_id', NEW.cuenta_id, 'version_producto_id', NEW.version_producto_id, 'monto_centavos', NEW.monto_centavos, 'turno_id', NEW.turno_id, 'fecha_operativa', NEW.fecha_operativa, 'solicitante_id', NEW.solicitante_id, 'payload_canonico_json', NEW.payload_canonico_json, 'huella_intencion', NEW.huella_intencion, 'creada_en', NEW.creada_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_intencion_financiera__aud_delete AFTER DELETE ON aud_intencion_financiera
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_intencion_financiera', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_intencion_financiera|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.intencion_financiera_id AS TEXT) AS rid,
               json_object('intencion_financiera_id', OLD.intencion_financiera_id, 'version', OLD.version, 'tipo_operacion', OLD.tipo_operacion, 'cuenta_id', OLD.cuenta_id, 'version_producto_id', OLD.version_producto_id, 'monto_centavos', OLD.monto_centavos, 'turno_id', OLD.turno_id, 'fecha_operativa', OLD.fecha_operativa, 'solicitante_id', OLD.solicitante_id, 'payload_canonico_json', OLD.payload_canonico_json, 'huella_intencion', OLD.huella_intencion, 'creada_en', OLD.creada_en) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aho_movimiento_ahorro__solo_insercion BEFORE UPDATE OF movimiento_id, transaccion_id, cuenta_ahorro_id, version_producto_id, naturaleza, valor, saldo_resultante, fecha_valor, secuencia_movimiento, revierte_movimiento_id ON aho_movimiento_ahorro
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aho_movimiento_ahorro: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_aud_intencion_financiera__solo_insercion BEFORE UPDATE ON aud_intencion_financiera
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_intencion_financiera: registro inmutable'); END;

CREATE TRIGGER trg_aho_contrato_ahorro__solo_insercion BEFORE UPDATE OF cuenta_ahorro_id, version_producto_id ON aho_contrato_ahorro
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aho_contrato_ahorro: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_aho_tasa_ahorro__versionado BEFORE UPDATE OF tasa_id, version_producto_id, tasa_nominal_anual, vigente_desde, resolucion_id, registrado_en ON aho_tasa_ahorro
BEGIN SELECT RAISE(ABORT, 'E-DAT-003: aho_tasa_ahorro: version inmutable; cerrar vigente_hasta y crear una nueva'); END;

CREATE TRIGGER trg_aho_tasa_ahorro__cierre_vigencia BEFORE UPDATE OF vigente_hasta ON aho_tasa_ahorro
WHEN OLD.vigente_hasta IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-DAT-004: aho_tasa_ahorro: la vigencia ya estaba cerrada'); END;

CREATE TRIGGER trg_aho_tasa_ahorro__sin_solape BEFORE INSERT ON aho_tasa_ahorro
WHEN EXISTS (SELECT 1 FROM aho_tasa_ahorro t WHERE t.version_producto_id IS NEW.version_producto_id
  AND t.vigente_desde <= COALESCE(NEW.vigente_hasta, '9999-12-31') AND NEW.vigente_desde <= COALESCE(t.vigente_hasta, '9999-12-31'))
BEGIN SELECT RAISE(ABORT, 'E-DAT-006: aho_tasa_ahorro: la vigencia se solapa con otra version'); END;

CREATE TRIGGER trg_aud_intencion_financiera__actor_sesion_solicitante_id_ins BEFORE INSERT ON aud_intencion_financiera
WHEN NEW.solicitante_id IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: aud_intencion_financiera.solicitante_id: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_aho_movimiento_ahorro__reverso BEFORE INSERT ON aho_movimiento_ahorro
WHEN NEW.revierte_movimiento_id IS NOT NULL AND NOT EXISTS (
  SELECT 1 FROM aho_movimiento_ahorro o JOIN tes_transaccion t ON t.transaccion_id = NEW.transaccion_id
  WHERE o.movimiento_id = NEW.revierte_movimiento_id AND o.revierte_movimiento_id IS NULL
    AND o.cuenta_ahorro_id = NEW.cuenta_ahorro_id AND o.version_producto_id IS NEW.version_producto_id AND o.valor = NEW.valor
    AND o.naturaleza <> NEW.naturaleza AND t.reversa_de_id = o.transaccion_id)
BEGIN SELECT RAISE(ABORT, 'E-AHO-001: aho_movimiento_ahorro: el reverso compensa un movimiento original de la misma cuenta, versión y valor, con naturaleza contraria y dentro del reverso de su transaccion'); END;

CREATE TRIGGER trg_aho_movimiento_ahorro__secuencia BEFORE INSERT ON aho_movimiento_ahorro
WHEN NEW.secuencia_movimiento <= COALESCE((SELECT max(m.secuencia_movimiento) FROM aho_movimiento_ahorro m WHERE m.cuenta_ahorro_id = NEW.cuenta_ahorro_id), 0)
BEGIN SELECT RAISE(ABORT, 'E-AHO-003: aho_movimiento_ahorro: secuencia_movimiento debe ser estrictamente creciente por cuenta'); END;

CREATE TRIGGER trg_aho_movimiento_ahorro__saldo_resultante BEFORE INSERT ON aho_movimiento_ahorro
WHEN NEW.saldo_resultante IS NOT COALESCE((SELECT m.saldo_resultante FROM aho_movimiento_ahorro m
  WHERE m.cuenta_ahorro_id = NEW.cuenta_ahorro_id ORDER BY m.secuencia_movimiento DESC LIMIT 1), 0)
  + CASE NEW.naturaleza WHEN 'C' THEN NEW.valor ELSE -NEW.valor END
BEGIN SELECT RAISE(ABORT, 'E-AHO-004: aho_movimiento_ahorro: el saldo resultante es el saldo anterior de la cuenta mas o menos el valor; un retiro no puede dejarlo negativo'); END;

CREATE TRIGGER trg_aho_movimiento_ahorro__cuenta_cancelada BEFORE INSERT ON aho_movimiento_ahorro
WHEN (SELECT estado FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = NEW.cuenta_ahorro_id) = 'CANCELADA'
BEGIN SELECT RAISE(ABORT, 'E-AHO-007: aho_movimiento_ahorro: una cuenta cancelada no recibe movimientos'); END;

CREATE TRIGGER trg_aho_cuenta_ahorro__saldo_respaldado BEFORE UPDATE OF saldo_contable ON aho_cuenta_ahorro
WHEN NEW.saldo_contable IS NOT COALESCE((SELECT m.saldo_resultante FROM aho_movimiento_ahorro m
  WHERE m.cuenta_ahorro_id = NEW.cuenta_ahorro_id ORDER BY m.secuencia_movimiento DESC LIMIT 1), 0)
BEGIN SELECT RAISE(ABORT, 'E-AHO-006: aho_cuenta_ahorro: saldo distinto del ultimo movimiento'); END;

CREATE TRIGGER trg_aho_version_producto__inmutable BEFORE UPDATE OF producto_id, version_producto_id, numero_version, codigo, retirable, saldo_minimo, aporte_periodico, periodicidad ON aho_version_producto
WHEN 1
BEGIN SELECT RAISE(ABORT, 'E-AHO-010: aho_version_producto: nuevas condiciones requieren otra version'); END;

CREATE TRIGGER trg_aho_contrato_ahorro__oferta BEFORE INSERT ON aho_contrato_ahorro
WHEN NOT EXISTS (SELECT 1 FROM aho_version_producto v JOIN cmp_producto_financiero p USING (producto_id)
  WHERE v.version_producto_id = NEW.version_producto_id AND v.activo = 1 AND p.tipo = 'AHORRO' AND p.estado = 'ACTIVO')
BEGIN SELECT RAISE(ABORT, 'E-AHO-009: aho_contrato_ahorro: la version no admite nuevas contrataciones'); END;

CREATE VIEW v_aho_saldo_disponible AS
SELECT c.cuenta_ahorro_id, c.socio_id,
       CASE WHEN v.retirable = 1 THEN max(0, c.saldo_contable
          - COALESCE((SELECT sum(b.valor) FROM aho_bloqueo_ahorro b
                      WHERE b.cuenta_ahorro_id = c.cuenta_ahorro_id AND b.estado = 'VIGENTE'), 0))
          ELSE 0 END AS saldo_disponible
FROM aho_cuenta_ahorro c
JOIN aho_contrato_ahorro a USING (cuenta_ahorro_id)
JOIN aho_version_producto v USING (version_producto_id);

CREATE VIEW v_aho_conciliacion_saldos AS
WITH calc AS (
  SELECT c.cuenta_ahorro_id, a.version_producto_id, c.saldo_contable AS saldo_guardado,
         COALESCE((SELECT sum(CASE WHEN m.naturaleza = 'C' THEN m.valor ELSE -m.valor END)
                   FROM aho_movimiento_ahorro m WHERE m.cuenta_ahorro_id = c.cuenta_ahorro_id), 0) AS saldo_movimientos
  FROM aho_cuenta_ahorro c LEFT JOIN aho_contrato_ahorro a USING (cuenta_ahorro_id)
)
SELECT cuenta_ahorro_id, version_producto_id, saldo_guardado, saldo_movimientos,
       saldo_guardado - saldo_movimientos AS diferencia
FROM calc
WHERE saldo_guardado <> saldo_movimientos;
