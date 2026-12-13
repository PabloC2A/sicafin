-- SQLite v5 -> v6: fuentes de fondeo por pago de crédito (cre_pago_fuente).
CREATE TABLE cre_pago_fuente (
    pago_fuente_id TEXT PRIMARY KEY CHECK (length(pago_fuente_id) = 36),
    pago_id TEXT NOT NULL CHECK (length(pago_id) = 36),
    tipo_fuente TEXT NOT NULL CHECK (tipo_fuente IN ('EFECTIVO', 'CUENTA_AHORRO', 'TRANSFERENCIA_BANCARIA', 'CERTIFICADO_APORTACION')),
    cuenta_ahorro_id TEXT CHECK (length(cuenta_ahorro_id) = 36),
    cuenta_inst_id TEXT CHECK (length(cuenta_inst_id) = 36),
    referencia TEXT CHECK (referencia IS NULL OR (length(trim(referencia)) > 0 AND length(referencia) <= 100)),
    valor INTEGER NOT NULL CHECK (valor > 0 AND abs(valor) <= 999999999999999),
    CHECK ((tipo_fuente = 'CUENTA_AHORRO') = (cuenta_ahorro_id IS NOT NULL)),
    CHECK ((tipo_fuente = 'TRANSFERENCIA_BANCARIA') = (cuenta_inst_id IS NOT NULL)),
    FOREIGN KEY (pago_id) REFERENCES cre_pago_credito (pago_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (cuenta_ahorro_id) REFERENCES aho_cuenta_ahorro (cuenta_ahorro_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (cuenta_inst_id) REFERENCES tes_cuenta_institucional (cuenta_inst_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;

CREATE INDEX ix_cre_pago_fuente__pago_id ON cre_pago_fuente (pago_id);
CREATE INDEX ix_cre_pago_fuente__cuenta_ahorro_id ON cre_pago_fuente (cuenta_ahorro_id);
CREATE INDEX ix_cre_pago_fuente__cuenta_inst_id ON cre_pago_fuente (cuenta_inst_id);

CREATE TRIGGER trg_cre_pago_fuente__no_delete BEFORE DELETE ON cre_pago_fuente
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_pago_fuente: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cre_pago_fuente__solo_insercion BEFORE UPDATE OF pago_fuente_id, pago_id, tipo_fuente, cuenta_ahorro_id, cuenta_inst_id, referencia, valor ON cre_pago_fuente
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_pago_fuente: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_pago_fuente__aud_insert AFTER INSERT ON cre_pago_fuente
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_pago_fuente', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_pago_fuente|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.pago_fuente_id AS TEXT) AS rid,
               NULL AS ant, json_object('pago_fuente_id', NEW.pago_fuente_id, 'pago_id', NEW.pago_id, 'tipo_fuente', NEW.tipo_fuente, 'cuenta_ahorro_id', NEW.cuenta_ahorro_id, 'cuenta_inst_id', NEW.cuenta_inst_id, 'referencia', NEW.referencia, 'valor', NEW.valor) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_pago_fuente__aud_update AFTER UPDATE ON cre_pago_fuente
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_pago_fuente', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_pago_fuente|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.pago_fuente_id AS TEXT) AS rid,
               json_object('pago_fuente_id', OLD.pago_fuente_id, 'pago_id', OLD.pago_id, 'tipo_fuente', OLD.tipo_fuente, 'cuenta_ahorro_id', OLD.cuenta_ahorro_id, 'cuenta_inst_id', OLD.cuenta_inst_id, 'referencia', OLD.referencia, 'valor', OLD.valor) AS ant,
               json_object('pago_fuente_id', NEW.pago_fuente_id, 'pago_id', NEW.pago_id, 'tipo_fuente', NEW.tipo_fuente, 'cuenta_ahorro_id', NEW.cuenta_ahorro_id, 'cuenta_inst_id', NEW.cuenta_inst_id, 'referencia', NEW.referencia, 'valor', NEW.valor) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_pago_fuente__aud_delete AFTER DELETE ON cre_pago_fuente
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_pago_fuente', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_pago_fuente|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.pago_fuente_id AS TEXT) AS rid,
               json_object('pago_fuente_id', OLD.pago_fuente_id, 'pago_id', OLD.pago_id, 'tipo_fuente', OLD.tipo_fuente, 'cuenta_ahorro_id', OLD.cuenta_ahorro_id, 'cuenta_inst_id', OLD.cuenta_inst_id, 'referencia', OLD.referencia, 'valor', OLD.valor) AS ant,
               NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

-- Ampliar con_matriz_contable.componente para soportar orígenes de fondeo configurables.
CREATE TEMP TABLE copia_con_matriz_contable AS SELECT * FROM con_matriz_contable;
DROP TABLE con_matriz_contable;
CREATE TABLE con_matriz_contable (
    matriz_id TEXT PRIMARY KEY CHECK (length(matriz_id) = 36),
    tipo_id TEXT NOT NULL CHECK (length(tipo_id) = 36),
    componente TEXT CHECK (componente IN ('CAPITAL', 'INTERES', 'MORA', 'FONDEO_EFECTIVO', 'FONDEO_AHORRO', 'FONDEO_BANCO', 'FONDEO_APORTACION')),
    producto_id TEXT CHECK (length(producto_id) = 36),
    segmento_id TEXT CHECK (length(segmento_id) = 36),
    estado_cartera TEXT CHECK (estado_cartera IN ('POR_VENCER', 'NO_DEVENGA', 'VENCIDA', 'CASTIGADA')),
    cuenta_debe_id TEXT NOT NULL CHECK (length(cuenta_debe_id) = 36),
    cuenta_haber_id TEXT NOT NULL CHECK (length(cuenta_haber_id) = 36),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    registrado_en TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')) CHECK (strftime('%Y-%m-%dT%H:%M:%S', registrado_en) IS substr(registrado_en, 1, 19) AND registrado_en LIKE '%Z'),
    FOREIGN KEY (tipo_id) REFERENCES tes_tipo_transaccion (tipo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (producto_id) REFERENCES cmp_producto_financiero (producto_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (segmento_id) REFERENCES cre_segmento_credito (segmento_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (cuenta_debe_id) REFERENCES con_plan_cuenta (cuenta_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (cuenta_haber_id) REFERENCES con_plan_cuenta (cuenta_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
INSERT INTO con_matriz_contable (matriz_id, tipo_id, componente, producto_id, segmento_id, estado_cartera, cuenta_debe_id, cuenta_haber_id, vigente_desde, registrado_en)
SELECT matriz_id, tipo_id, componente, producto_id, segmento_id, estado_cartera, cuenta_debe_id, cuenta_haber_id, vigente_desde, registrado_en FROM temp.copia_con_matriz_contable;
DROP TABLE temp.copia_con_matriz_contable;

CREATE INDEX ix_con_matriz_contable__tipo_id ON con_matriz_contable (tipo_id);
CREATE INDEX ix_con_matriz_contable__producto_id ON con_matriz_contable (producto_id);
CREATE INDEX ix_con_matriz_contable__segmento_id ON con_matriz_contable (segmento_id);
CREATE INDEX ix_con_matriz_contable__cuenta_debe_id ON con_matriz_contable (cuenta_debe_id);
CREATE INDEX ix_con_matriz_contable__cuenta_haber_id ON con_matriz_contable (cuenta_haber_id);
CREATE UNIQUE INDEX uq_con_matriz_contable_regla_vigente ON con_matriz_contable (tipo_id, COALESCE(componente, ''), COALESCE(producto_id, ''), COALESCE(segmento_id, ''), COALESCE(estado_cartera, ''), vigente_desde);

CREATE TRIGGER trg_con_matriz_contable__no_delete BEFORE DELETE ON con_matriz_contable
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: con_matriz_contable: registro no eliminable (V)'); END;

CREATE TRIGGER trg_con_matriz_contable__aud_insert AFTER INSERT ON con_matriz_contable
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_matriz_contable', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_matriz_contable|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.matriz_id AS TEXT) AS rid,
               NULL AS ant, json_object('matriz_id', NEW.matriz_id, 'tipo_id', NEW.tipo_id, 'componente', NEW.componente, 'producto_id', NEW.producto_id, 'segmento_id', NEW.segmento_id, 'estado_cartera', NEW.estado_cartera, 'cuenta_debe_id', NEW.cuenta_debe_id, 'cuenta_haber_id', NEW.cuenta_haber_id, 'vigente_desde', NEW.vigente_desde, 'registrado_en', NEW.registrado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_matriz_contable__aud_update AFTER UPDATE ON con_matriz_contable
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_matriz_contable', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_matriz_contable|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.matriz_id AS TEXT) AS rid,
               json_object('matriz_id', OLD.matriz_id, 'tipo_id', OLD.tipo_id, 'componente', OLD.componente, 'producto_id', OLD.producto_id, 'segmento_id', OLD.segmento_id, 'estado_cartera', OLD.estado_cartera, 'cuenta_debe_id', OLD.cuenta_debe_id, 'cuenta_haber_id', OLD.cuenta_haber_id, 'vigente_desde', OLD.vigente_desde, 'registrado_en', OLD.registrado_en) AS ant, json_object('matriz_id', NEW.matriz_id, 'tipo_id', NEW.tipo_id, 'componente', NEW.componente, 'producto_id', NEW.producto_id, 'segmento_id', NEW.segmento_id, 'estado_cartera', NEW.estado_cartera, 'cuenta_debe_id', NEW.cuenta_debe_id, 'cuenta_haber_id', NEW.cuenta_haber_id, 'vigente_desde', NEW.vigente_desde, 'registrado_en', NEW.registrado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_matriz_contable__aud_delete AFTER DELETE ON con_matriz_contable
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_matriz_contable', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_matriz_contable|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.matriz_id AS TEXT) AS rid,
               json_object('matriz_id', OLD.matriz_id, 'tipo_id', OLD.tipo_id, 'componente', OLD.componente, 'producto_id', OLD.producto_id, 'segmento_id', OLD.segmento_id, 'estado_cartera', OLD.estado_cartera, 'cuenta_debe_id', OLD.cuenta_debe_id, 'cuenta_haber_id', OLD.cuenta_haber_id, 'vigente_desde', OLD.vigente_desde, 'registrado_en', OLD.registrado_en) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_matriz_contable__contexto_ins BEFORE INSERT ON con_matriz_contable
WHEN NEW.cuenta_debe_id = NEW.cuenta_haber_id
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

CREATE TRIGGER trg_con_matriz_contable__contexto_upd BEFORE UPDATE OF tipo_id, componente, producto_id, segmento_id, estado_cartera, cuenta_debe_id, cuenta_haber_id ON con_matriz_contable
WHEN NEW.cuenta_debe_id = NEW.cuenta_haber_id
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
