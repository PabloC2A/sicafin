-- SQLite v10 -> v11: garantizar disparadores de auditoría (aud_bitacora_auditoria) en tablas apo_*, fon_* y rec_* tras migración.
CREATE TRIGGER IF NOT EXISTS trg_apo_producto_aportacion__aud_insert AFTER INSERT ON apo_producto_aportacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_producto_aportacion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_producto_aportacion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.producto_aportacion_id AS TEXT) AS rid,
               NULL AS ant, json_object('producto_aportacion_id', NEW.producto_aportacion_id, 'codigo', NEW.codigo, 'nombre', NEW.nombre, 'estado', NEW.estado, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_apo_producto_aportacion__aud_update AFTER UPDATE ON apo_producto_aportacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_producto_aportacion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_producto_aportacion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.producto_aportacion_id AS TEXT) AS rid,
               json_object('producto_aportacion_id', OLD.producto_aportacion_id, 'codigo', OLD.codigo, 'nombre', OLD.nombre, 'estado', OLD.estado, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'resolucion_id', OLD.resolucion_id) AS ant, json_object('producto_aportacion_id', NEW.producto_aportacion_id, 'codigo', NEW.codigo, 'nombre', NEW.nombre, 'estado', NEW.estado, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_apo_producto_aportacion__aud_delete AFTER DELETE ON apo_producto_aportacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_producto_aportacion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_producto_aportacion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.producto_aportacion_id AS TEXT) AS rid,
               json_object('producto_aportacion_id', OLD.producto_aportacion_id, 'codigo', OLD.codigo, 'nombre', OLD.nombre, 'estado', OLD.estado, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'resolucion_id', OLD.resolucion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_apo_version_producto__aud_insert AFTER INSERT ON apo_version_producto
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_version_producto', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_version_producto|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.version_producto_id AS TEXT) AS rid,
               NULL AS ant, json_object('version_producto_id', NEW.version_producto_id, 'producto_aportacion_id', NEW.producto_aportacion_id, 'numero_version', NEW.numero_version, 'codigo', NEW.codigo, 'activo', NEW.activo, 'valor_nominal', NEW.valor_nominal, 'aporte_periodico', NEW.aporte_periodico, 'periodicidad', NEW.periodicidad, 'permite_transferencia', NEW.permite_transferencia, 'permite_aplicacion_credito', NEW.permite_aplicacion_credito, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_apo_version_producto__aud_update AFTER UPDATE ON apo_version_producto
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_version_producto', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_version_producto|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.version_producto_id AS TEXT) AS rid,
               json_object('version_producto_id', OLD.version_producto_id, 'producto_aportacion_id', OLD.producto_aportacion_id, 'numero_version', OLD.numero_version, 'codigo', OLD.codigo, 'activo', OLD.activo, 'valor_nominal', OLD.valor_nominal, 'aporte_periodico', OLD.aporte_periodico, 'periodicidad', OLD.periodicidad, 'permite_transferencia', OLD.permite_transferencia, 'permite_aplicacion_credito', OLD.permite_aplicacion_credito, 'resolucion_id', OLD.resolucion_id) AS ant, json_object('version_producto_id', NEW.version_producto_id, 'producto_aportacion_id', NEW.producto_aportacion_id, 'numero_version', NEW.numero_version, 'codigo', NEW.codigo, 'activo', NEW.activo, 'valor_nominal', NEW.valor_nominal, 'aporte_periodico', NEW.aporte_periodico, 'periodicidad', NEW.periodicidad, 'permite_transferencia', NEW.permite_transferencia, 'permite_aplicacion_credito', NEW.permite_aplicacion_credito, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_apo_version_producto__aud_delete AFTER DELETE ON apo_version_producto
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_version_producto', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_version_producto|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.version_producto_id AS TEXT) AS rid,
               json_object('version_producto_id', OLD.version_producto_id, 'producto_aportacion_id', OLD.producto_aportacion_id, 'numero_version', OLD.numero_version, 'codigo', OLD.codigo, 'activo', OLD.activo, 'valor_nominal', OLD.valor_nominal, 'aporte_periodico', OLD.aporte_periodico, 'periodicidad', OLD.periodicidad, 'permite_transferencia', OLD.permite_transferencia, 'permite_aplicacion_credito', OLD.permite_aplicacion_credito, 'resolucion_id', OLD.resolucion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_apo_cuenta_aportacion__aud_insert AFTER INSERT ON apo_cuenta_aportacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_cuenta_aportacion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_cuenta_aportacion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.cuenta_aportacion_id AS TEXT) AS rid,
               NULL AS ant, json_object('cuenta_aportacion_id', NEW.cuenta_aportacion_id, 'socio_id', NEW.socio_id, 'version_producto_id', NEW.version_producto_id, 'numero_cuenta', NEW.numero_cuenta, 'fecha_apertura', NEW.fecha_apertura, 'capital_aportado', NEW.capital_aportado, 'certificados_emitidos', NEW.certificados_emitidos, 'remanente_pendiente', NEW.remanente_pendiente, 'estado', NEW.estado, 'fecha_cierre', NEW.fecha_cierre) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_apo_cuenta_aportacion__aud_update AFTER UPDATE ON apo_cuenta_aportacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_cuenta_aportacion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_cuenta_aportacion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.cuenta_aportacion_id AS TEXT) AS rid,
               json_object('cuenta_aportacion_id', OLD.cuenta_aportacion_id, 'socio_id', OLD.socio_id, 'version_producto_id', OLD.version_producto_id, 'numero_cuenta', OLD.numero_cuenta, 'fecha_apertura', OLD.fecha_apertura, 'capital_aportado', OLD.capital_aportado, 'certificados_emitidos', OLD.certificados_emitidos, 'remanente_pendiente', OLD.remanente_pendiente, 'estado', OLD.estado, 'fecha_cierre', OLD.fecha_cierre) AS ant, json_object('cuenta_aportacion_id', NEW.cuenta_aportacion_id, 'socio_id', NEW.socio_id, 'version_producto_id', NEW.version_producto_id, 'numero_cuenta', NEW.numero_cuenta, 'fecha_apertura', NEW.fecha_apertura, 'capital_aportado', NEW.capital_aportado, 'certificados_emitidos', NEW.certificados_emitidos, 'remanente_pendiente', NEW.remanente_pendiente, 'estado', NEW.estado, 'fecha_cierre', NEW.fecha_cierre) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_apo_cuenta_aportacion__aud_delete AFTER DELETE ON apo_cuenta_aportacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_cuenta_aportacion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_cuenta_aportacion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.cuenta_aportacion_id AS TEXT) AS rid,
               json_object('cuenta_aportacion_id', OLD.cuenta_aportacion_id, 'socio_id', OLD.socio_id, 'version_producto_id', OLD.version_producto_id, 'numero_cuenta', OLD.numero_cuenta, 'fecha_apertura', OLD.fecha_apertura, 'capital_aportado', OLD.capital_aportado, 'certificados_emitidos', OLD.certificados_emitidos, 'remanente_pendiente', OLD.remanente_pendiente, 'estado', OLD.estado, 'fecha_cierre', OLD.fecha_cierre) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_apo_movimiento_aportacion__aud_insert AFTER INSERT ON apo_movimiento_aportacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_movimiento_aportacion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_movimiento_aportacion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.movimiento_id AS TEXT) AS rid,
               NULL AS ant, json_object('movimiento_id', NEW.movimiento_id, 'transaccion_id', NEW.transaccion_id, 'cuenta_aportacion_id', NEW.cuenta_aportacion_id, 'version_producto_id', NEW.version_producto_id, 'naturaleza', NEW.naturaleza, 'valor', NEW.valor, 'saldo_resultante', NEW.saldo_resultante, 'certificados_emitidos', NEW.certificados_emitidos, 'fecha_valor', NEW.fecha_valor, 'secuencia_movimiento', NEW.secuencia_movimiento, 'revierte_movimiento_id', NEW.revierte_movimiento_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_apo_movimiento_aportacion__aud_update AFTER UPDATE ON apo_movimiento_aportacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_movimiento_aportacion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_movimiento_aportacion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.movimiento_id AS TEXT) AS rid,
               json_object('movimiento_id', OLD.movimiento_id, 'transaccion_id', OLD.transaccion_id, 'cuenta_aportacion_id', OLD.cuenta_aportacion_id, 'version_producto_id', OLD.version_producto_id, 'naturaleza', OLD.naturaleza, 'valor', OLD.valor, 'saldo_resultante', OLD.saldo_resultante, 'certificados_emitidos', OLD.certificados_emitidos, 'fecha_valor', OLD.fecha_valor, 'secuencia_movimiento', OLD.secuencia_movimiento, 'revierte_movimiento_id', OLD.revierte_movimiento_id) AS ant, json_object('movimiento_id', NEW.movimiento_id, 'transaccion_id', NEW.transaccion_id, 'cuenta_aportacion_id', NEW.cuenta_aportacion_id, 'version_producto_id', NEW.version_producto_id, 'naturaleza', NEW.naturaleza, 'valor', NEW.valor, 'saldo_resultante', NEW.saldo_resultante, 'certificados_emitidos', NEW.certificados_emitidos, 'fecha_valor', NEW.fecha_valor, 'secuencia_movimiento', NEW.secuencia_movimiento, 'revierte_movimiento_id', NEW.revierte_movimiento_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_apo_movimiento_aportacion__aud_delete AFTER DELETE ON apo_movimiento_aportacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_movimiento_aportacion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_movimiento_aportacion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.movimiento_id AS TEXT) AS rid,
               json_object('movimiento_id', OLD.movimiento_id, 'transaccion_id', OLD.transaccion_id, 'cuenta_aportacion_id', OLD.cuenta_aportacion_id, 'version_producto_id', OLD.version_producto_id, 'naturaleza', OLD.naturaleza, 'valor', OLD.valor, 'saldo_resultante', OLD.saldo_resultante, 'certificados_emitidos', OLD.certificados_emitidos, 'fecha_valor', OLD.fecha_valor, 'secuencia_movimiento', OLD.secuencia_movimiento, 'revierte_movimiento_id', OLD.revierte_movimiento_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_apo_certificado_aportacion__aud_insert AFTER INSERT ON apo_certificado_aportacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_certificado_aportacion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_certificado_aportacion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.certificado_id AS TEXT) AS rid,
               NULL AS ant, json_object('certificado_id', NEW.certificado_id, 'cuenta_aportacion_id', NEW.cuenta_aportacion_id, 'socio_titular_id', NEW.socio_titular_id, 'movimiento_origen_id', NEW.movimiento_origen_id, 'numero_certificado', NEW.numero_certificado, 'valor_nominal', NEW.valor_nominal, 'fecha_emision', NEW.fecha_emision, 'estado', NEW.estado, 'fecha_estado', NEW.fecha_estado, 'transferido_a_certificado_id', NEW.transferido_a_certificado_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_apo_certificado_aportacion__aud_update AFTER UPDATE ON apo_certificado_aportacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_certificado_aportacion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_certificado_aportacion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.certificado_id AS TEXT) AS rid,
               json_object('certificado_id', OLD.certificado_id, 'cuenta_aportacion_id', OLD.cuenta_aportacion_id, 'socio_titular_id', OLD.socio_titular_id, 'movimiento_origen_id', OLD.movimiento_origen_id, 'numero_certificado', OLD.numero_certificado, 'valor_nominal', OLD.valor_nominal, 'fecha_emision', OLD.fecha_emision, 'estado', OLD.estado, 'fecha_estado', OLD.fecha_estado, 'transferido_a_certificado_id', OLD.transferido_a_certificado_id) AS ant, json_object('certificado_id', NEW.certificado_id, 'cuenta_aportacion_id', NEW.cuenta_aportacion_id, 'socio_titular_id', NEW.socio_titular_id, 'movimiento_origen_id', NEW.movimiento_origen_id, 'numero_certificado', NEW.numero_certificado, 'valor_nominal', NEW.valor_nominal, 'fecha_emision', NEW.fecha_emision, 'estado', NEW.estado, 'fecha_estado', NEW.fecha_estado, 'transferido_a_certificado_id', NEW.transferido_a_certificado_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_apo_certificado_aportacion__aud_delete AFTER DELETE ON apo_certificado_aportacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_certificado_aportacion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_certificado_aportacion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.certificado_id AS TEXT) AS rid,
               json_object('certificado_id', OLD.certificado_id, 'cuenta_aportacion_id', OLD.cuenta_aportacion_id, 'socio_titular_id', OLD.socio_titular_id, 'movimiento_origen_id', OLD.movimiento_origen_id, 'numero_certificado', OLD.numero_certificado, 'valor_nominal', OLD.valor_nominal, 'fecha_emision', OLD.fecha_emision, 'estado', OLD.estado, 'fecha_estado', OLD.fecha_estado, 'transferido_a_certificado_id', OLD.transferido_a_certificado_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_fon_fondo_institucional__aud_insert AFTER INSERT ON fon_fondo_institucional
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'fon_fondo_institucional', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|fon_fondo_institucional|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.fondo_id AS TEXT) AS rid,
               NULL AS ant, json_object('fondo_id', NEW.fondo_id, 'codigo', NEW.codigo, 'nombre', NEW.nombre, 'saldo_disponible', NEW.saldo_disponible, 'activo', NEW.activo, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_fon_fondo_institucional__aud_update AFTER UPDATE ON fon_fondo_institucional
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'fon_fondo_institucional', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|fon_fondo_institucional|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.fondo_id AS TEXT) AS rid,
               json_object('fondo_id', OLD.fondo_id, 'codigo', OLD.codigo, 'nombre', OLD.nombre, 'saldo_disponible', OLD.saldo_disponible, 'activo', OLD.activo, 'resolucion_id', OLD.resolucion_id) AS ant, json_object('fondo_id', NEW.fondo_id, 'codigo', NEW.codigo, 'nombre', NEW.nombre, 'saldo_disponible', NEW.saldo_disponible, 'activo', NEW.activo, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_fon_fondo_institucional__aud_delete AFTER DELETE ON fon_fondo_institucional
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'fon_fondo_institucional', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|fon_fondo_institucional|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.fondo_id AS TEXT) AS rid,
               json_object('fondo_id', OLD.fondo_id, 'codigo', OLD.codigo, 'nombre', OLD.nombre, 'saldo_disponible', OLD.saldo_disponible, 'activo', OLD.activo, 'resolucion_id', OLD.resolucion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_fon_politica_fondo__aud_insert AFTER INSERT ON fon_politica_fondo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'fon_politica_fondo', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|fon_politica_fondo|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.politica_fondo_id AS TEXT) AS rid,
               NULL AS ant, json_object('politica_fondo_id', NEW.politica_fondo_id, 'fondo_id', NEW.fondo_id, 'numero_version', NEW.numero_version, 'modalidad', NEW.modalidad, 'contribucion_periodica', NEW.contribucion_periodica, 'periodicidad', NEW.periodicidad, 'devolutivo', NEW.devolutivo, 'activa', NEW.activa, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_fon_politica_fondo__aud_update AFTER UPDATE ON fon_politica_fondo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'fon_politica_fondo', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|fon_politica_fondo|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.politica_fondo_id AS TEXT) AS rid,
               json_object('politica_fondo_id', OLD.politica_fondo_id, 'fondo_id', OLD.fondo_id, 'numero_version', OLD.numero_version, 'modalidad', OLD.modalidad, 'contribucion_periodica', OLD.contribucion_periodica, 'periodicidad', OLD.periodicidad, 'devolutivo', OLD.devolutivo, 'activa', OLD.activa, 'resolucion_id', OLD.resolucion_id) AS ant, json_object('politica_fondo_id', NEW.politica_fondo_id, 'fondo_id', NEW.fondo_id, 'numero_version', NEW.numero_version, 'modalidad', NEW.modalidad, 'contribucion_periodica', NEW.contribucion_periodica, 'periodicidad', NEW.periodicidad, 'devolutivo', NEW.devolutivo, 'activa', NEW.activa, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_fon_politica_fondo__aud_delete AFTER DELETE ON fon_politica_fondo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'fon_politica_fondo', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|fon_politica_fondo|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.politica_fondo_id AS TEXT) AS rid,
               json_object('politica_fondo_id', OLD.politica_fondo_id, 'fondo_id', OLD.fondo_id, 'numero_version', OLD.numero_version, 'modalidad', OLD.modalidad, 'contribucion_periodica', OLD.contribucion_periodica, 'periodicidad', OLD.periodicidad, 'devolutivo', OLD.devolutivo, 'activa', OLD.activa, 'resolucion_id', OLD.resolucion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_fon_movimiento_fondo__aud_insert AFTER INSERT ON fon_movimiento_fondo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'fon_movimiento_fondo', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|fon_movimiento_fondo|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.movimiento_fondo_id AS TEXT) AS rid,
               NULL AS ant, json_object('movimiento_fondo_id', NEW.movimiento_fondo_id, 'fondo_id', NEW.fondo_id, 'transaccion_id', NEW.transaccion_id, 'socio_id', NEW.socio_id, 'tipo_movimiento', NEW.tipo_movimiento, 'naturaleza', NEW.naturaleza, 'valor', NEW.valor, 'saldo_resultante', NEW.saldo_resultante, 'evento_clave', NEW.evento_clave, 'fecha_valor', NEW.fecha_valor) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_fon_movimiento_fondo__aud_update AFTER UPDATE ON fon_movimiento_fondo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'fon_movimiento_fondo', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|fon_movimiento_fondo|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.movimiento_fondo_id AS TEXT) AS rid,
               json_object('movimiento_fondo_id', OLD.movimiento_fondo_id, 'fondo_id', OLD.fondo_id, 'transaccion_id', OLD.transaccion_id, 'socio_id', OLD.socio_id, 'tipo_movimiento', OLD.tipo_movimiento, 'naturaleza', OLD.naturaleza, 'valor', OLD.valor, 'saldo_resultante', OLD.saldo_resultante, 'evento_clave', OLD.evento_clave, 'fecha_valor', OLD.fecha_valor) AS ant, json_object('movimiento_fondo_id', NEW.movimiento_fondo_id, 'fondo_id', NEW.fondo_id, 'transaccion_id', NEW.transaccion_id, 'socio_id', NEW.socio_id, 'tipo_movimiento', NEW.tipo_movimiento, 'naturaleza', NEW.naturaleza, 'valor', NEW.valor, 'saldo_resultante', NEW.saldo_resultante, 'evento_clave', NEW.evento_clave, 'fecha_valor', NEW.fecha_valor) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_fon_movimiento_fondo__aud_delete AFTER DELETE ON fon_movimiento_fondo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'fon_movimiento_fondo', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|fon_movimiento_fondo|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.movimiento_fondo_id AS TEXT) AS rid,
               json_object('movimiento_fondo_id', OLD.movimiento_fondo_id, 'fondo_id', OLD.fondo_id, 'transaccion_id', OLD.transaccion_id, 'socio_id', OLD.socio_id, 'tipo_movimiento', OLD.tipo_movimiento, 'naturaleza', OLD.naturaleza, 'valor', OLD.valor, 'saldo_resultante', OLD.saldo_resultante, 'evento_clave', OLD.evento_clave, 'fecha_valor', OLD.fecha_valor) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_rec_politica_cuota__aud_insert AFTER INSERT ON rec_politica_cuota
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rec_politica_cuota', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rec_politica_cuota|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.politica_cuota_id AS TEXT) AS rid,
               NULL AS ant, json_object('politica_cuota_id', NEW.politica_cuota_id, 'codigo', NEW.codigo, 'numero_version', NEW.numero_version, 'monto_referencial', NEW.monto_referencial, 'periodicidad', NEW.periodicidad, 'activa', NEW.activa, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_rec_politica_cuota__aud_update AFTER UPDATE ON rec_politica_cuota
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rec_politica_cuota', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rec_politica_cuota|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.politica_cuota_id AS TEXT) AS rid,
               json_object('politica_cuota_id', OLD.politica_cuota_id, 'codigo', OLD.codigo, 'numero_version', OLD.numero_version, 'monto_referencial', OLD.monto_referencial, 'periodicidad', OLD.periodicidad, 'activa', OLD.activa, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'resolucion_id', OLD.resolucion_id) AS ant, json_object('politica_cuota_id', NEW.politica_cuota_id, 'codigo', NEW.codigo, 'numero_version', NEW.numero_version, 'monto_referencial', NEW.monto_referencial, 'periodicidad', NEW.periodicidad, 'activa', NEW.activa, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_rec_politica_cuota__aud_delete AFTER DELETE ON rec_politica_cuota
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rec_politica_cuota', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rec_politica_cuota|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.politica_cuota_id AS TEXT) AS rid,
               json_object('politica_cuota_id', OLD.politica_cuota_id, 'codigo', OLD.codigo, 'numero_version', OLD.numero_version, 'monto_referencial', OLD.monto_referencial, 'periodicidad', OLD.periodicidad, 'activa', OLD.activa, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'resolucion_id', OLD.resolucion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_rec_politica_cuota_regla__aud_insert AFTER INSERT ON rec_politica_cuota_regla
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rec_politica_cuota_regla', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rec_politica_cuota_regla|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.regla_id AS TEXT) AS rid,
               NULL AS ant, json_object('regla_id', NEW.regla_id, 'politica_cuota_id', NEW.politica_cuota_id, 'orden', NEW.orden, 'tipo_destino', NEW.tipo_destino, 'modo', NEW.modo, 'valor_fijo', NEW.valor_fijo, 'porcentaje_millonesimas', NEW.porcentaje_millonesimas, 'destino_id', NEW.destino_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_rec_politica_cuota_regla__aud_update AFTER UPDATE ON rec_politica_cuota_regla
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rec_politica_cuota_regla', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rec_politica_cuota_regla|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.regla_id AS TEXT) AS rid,
               json_object('regla_id', OLD.regla_id, 'politica_cuota_id', OLD.politica_cuota_id, 'orden', OLD.orden, 'tipo_destino', OLD.tipo_destino, 'modo', OLD.modo, 'valor_fijo', OLD.valor_fijo, 'porcentaje_millonesimas', OLD.porcentaje_millonesimas, 'destino_id', OLD.destino_id) AS ant, json_object('regla_id', NEW.regla_id, 'politica_cuota_id', NEW.politica_cuota_id, 'orden', NEW.orden, 'tipo_destino', NEW.tipo_destino, 'modo', NEW.modo, 'valor_fijo', NEW.valor_fijo, 'porcentaje_millonesimas', NEW.porcentaje_millonesimas, 'destino_id', NEW.destino_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_rec_politica_cuota_regla__aud_delete AFTER DELETE ON rec_politica_cuota_regla
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rec_politica_cuota_regla', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rec_politica_cuota_regla|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.regla_id AS TEXT) AS rid,
               json_object('regla_id', OLD.regla_id, 'politica_cuota_id', OLD.politica_cuota_id, 'orden', OLD.orden, 'tipo_destino', OLD.tipo_destino, 'modo', OLD.modo, 'valor_fijo', OLD.valor_fijo, 'porcentaje_millonesimas', OLD.porcentaje_millonesimas, 'destino_id', OLD.destino_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_rec_recaudacion_aplicacion__aud_insert AFTER INSERT ON rec_recaudacion_aplicacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rec_recaudacion_aplicacion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rec_recaudacion_aplicacion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.aplicacion_id AS TEXT) AS rid,
               NULL AS ant, json_object('aplicacion_id', NEW.aplicacion_id, 'transaccion_id', NEW.transaccion_id, 'politica_cuota_id', NEW.politica_cuota_id, 'socio_id', NEW.socio_id, 'tipo_destino', NEW.tipo_destino, 'destino_id', NEW.destino_id, 'valor', NEW.valor) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_rec_recaudacion_aplicacion__aud_update AFTER UPDATE ON rec_recaudacion_aplicacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rec_recaudacion_aplicacion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rec_recaudacion_aplicacion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.aplicacion_id AS TEXT) AS rid,
               json_object('aplicacion_id', OLD.aplicacion_id, 'transaccion_id', OLD.transaccion_id, 'politica_cuota_id', OLD.politica_cuota_id, 'socio_id', OLD.socio_id, 'tipo_destino', OLD.tipo_destino, 'destino_id', OLD.destino_id, 'valor', OLD.valor) AS ant, json_object('aplicacion_id', NEW.aplicacion_id, 'transaccion_id', NEW.transaccion_id, 'politica_cuota_id', NEW.politica_cuota_id, 'socio_id', NEW.socio_id, 'tipo_destino', NEW.tipo_destino, 'destino_id', NEW.destino_id, 'valor', NEW.valor) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER IF NOT EXISTS trg_rec_recaudacion_aplicacion__aud_delete AFTER DELETE ON rec_recaudacion_aplicacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rec_recaudacion_aplicacion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rec_recaudacion_aplicacion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.aplicacion_id AS TEXT) AS rid,
               json_object('aplicacion_id', OLD.aplicacion_id, 'transaccion_id', OLD.transaccion_id, 'politica_cuota_id', OLD.politica_cuota_id, 'socio_id', OLD.socio_id, 'tipo_destino', OLD.tipo_destino, 'destino_id', OLD.destino_id, 'valor', OLD.valor) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

