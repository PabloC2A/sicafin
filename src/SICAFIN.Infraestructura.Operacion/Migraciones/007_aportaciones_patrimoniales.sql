-- SQLite v6 -> v7: productos y cuentas patrimoniales de aportaciones (certificados nominativos).
CREATE TABLE apo_producto_aportacion (
    producto_aportacion_id TEXT PRIMARY KEY CHECK (length(producto_aportacion_id) = 36),
    codigo TEXT NOT NULL CHECK (length(trim(codigo)) > 0 AND length(codigo) <= 100),
    nombre TEXT NOT NULL CHECK (length(trim(nombre)) > 0 AND length(nombre) <= 200),
    estado TEXT NOT NULL DEFAULT 'ACTIVO' CHECK (estado IN ('ACTIVO', 'SUSPENDIDO', 'RETIRADO')),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    vigente_hasta TEXT CHECK (date(vigente_hasta) IS vigente_hasta),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    CHECK (vigente_hasta IS NULL OR vigente_hasta >= vigente_desde),
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;

CREATE TABLE apo_version_producto (
    version_producto_id TEXT PRIMARY KEY CHECK (length(version_producto_id) = 36),
    producto_aportacion_id TEXT NOT NULL CHECK (length(producto_aportacion_id) = 36),
    numero_version INTEGER NOT NULL DEFAULT 1 CHECK (numero_version >= 1),
    codigo TEXT NOT NULL CHECK (length(trim(codigo)) > 0 AND length(codigo) <= 200),
    activo INTEGER NOT NULL CHECK (activo IN (0, 1)),
    valor_nominal INTEGER NOT NULL CHECK (valor_nominal > 0 AND abs(valor_nominal) <= 999999999999999),
    aporte_periodico INTEGER CHECK (aporte_periodico >= 0 AND abs(aporte_periodico) <= 999999999999999),
    periodicidad TEXT CHECK (periodicidad IN ('MENSUAL', 'QUINCENAL', 'POR_REUNION')),
    permite_transferencia INTEGER NOT NULL DEFAULT 1 CHECK (permite_transferencia IN (0, 1)),
    permite_aplicacion_credito INTEGER NOT NULL DEFAULT 0 CHECK (permite_aplicacion_credito IN (0, 1)),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    UNIQUE (producto_aportacion_id, numero_version),
    CHECK ((aporte_periodico IS NULL) = (periodicidad IS NULL)),
    FOREIGN KEY (producto_aportacion_id) REFERENCES apo_producto_aportacion (producto_aportacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;

CREATE TABLE apo_cuenta_aportacion (
    cuenta_aportacion_id TEXT PRIMARY KEY CHECK (length(cuenta_aportacion_id) = 36),
    socio_id TEXT NOT NULL UNIQUE CHECK (length(socio_id) = 36),
    version_producto_id TEXT NOT NULL CHECK (length(version_producto_id) = 36),
    numero_cuenta TEXT NOT NULL UNIQUE CHECK (length(trim(numero_cuenta)) > 0 AND length(numero_cuenta) <= 32),
    fecha_apertura TEXT NOT NULL CHECK (date(fecha_apertura) IS fecha_apertura),
    capital_aportado INTEGER NOT NULL DEFAULT 0 CHECK (capital_aportado >= 0 AND abs(capital_aportado) <= 999999999999999),
    certificados_emitidos INTEGER NOT NULL DEFAULT 0 CHECK (certificados_emitidos >= 0),
    remanente_pendiente INTEGER NOT NULL DEFAULT 0 CHECK (remanente_pendiente >= 0 AND abs(remanente_pendiente) <= 999999999999999),
    estado TEXT NOT NULL DEFAULT 'ACTIVA' CHECK (estado IN ('ACTIVA', 'LIQUIDADA')),
    fecha_cierre TEXT CHECK (date(fecha_cierre) IS fecha_cierre),
    CHECK (fecha_cierre IS NULL OR fecha_cierre >= fecha_apertura),
    FOREIGN KEY (socio_id) REFERENCES per_socio (socio_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (version_producto_id) REFERENCES apo_version_producto (version_producto_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;

CREATE TABLE apo_movimiento_aportacion (
    movimiento_id TEXT PRIMARY KEY CHECK (length(movimiento_id) = 36),
    transaccion_id TEXT NOT NULL CHECK (length(transaccion_id) = 36),
    cuenta_aportacion_id TEXT NOT NULL CHECK (length(cuenta_aportacion_id) = 36),
    version_producto_id TEXT NOT NULL CHECK (length(version_producto_id) = 36),
    naturaleza TEXT NOT NULL CHECK (naturaleza IN ('C', 'D')),
    valor INTEGER NOT NULL CHECK (valor > 0 AND abs(valor) <= 999999999999999),
    saldo_resultante INTEGER NOT NULL CHECK (saldo_resultante >= 0 AND abs(saldo_resultante) <= 999999999999999),
    certificados_emitidos INTEGER NOT NULL DEFAULT 0 CHECK (certificados_emitidos >= 0),
    fecha_valor TEXT NOT NULL CHECK (date(fecha_valor) IS fecha_valor),
    secuencia_movimiento INTEGER NOT NULL DEFAULT 1 CHECK (secuencia_movimiento >= 1),
    revierte_movimiento_id TEXT UNIQUE CHECK (length(revierte_movimiento_id) = 36),
    UNIQUE (cuenta_aportacion_id, secuencia_movimiento),
    CHECK (revierte_movimiento_id IS NOT movimiento_id),
    FOREIGN KEY (transaccion_id) REFERENCES tes_transaccion (transaccion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (cuenta_aportacion_id) REFERENCES apo_cuenta_aportacion (cuenta_aportacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (version_producto_id) REFERENCES apo_version_producto (version_producto_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (revierte_movimiento_id) REFERENCES apo_movimiento_aportacion (movimiento_id) ON UPDATE RESTRICT ON DELETE RESTRICT DEFERRABLE INITIALLY DEFERRED
) STRICT;

CREATE TABLE apo_certificado_aportacion (
    certificado_id TEXT PRIMARY KEY CHECK (length(certificado_id) = 36),
    cuenta_aportacion_id TEXT NOT NULL CHECK (length(cuenta_aportacion_id) = 36),
    socio_titular_id TEXT NOT NULL CHECK (length(socio_titular_id) = 36),
    movimiento_origen_id TEXT NOT NULL CHECK (length(movimiento_origen_id) = 36),
    numero_certificado TEXT NOT NULL UNIQUE CHECK (length(trim(numero_certificado)) > 0 AND length(numero_certificado) <= 32),
    valor_nominal INTEGER NOT NULL CHECK (valor_nominal > 0 AND abs(valor_nominal) <= 999999999999999),
    fecha_emision TEXT NOT NULL CHECK (date(fecha_emision) IS fecha_emision),
    estado TEXT NOT NULL DEFAULT 'VIGENTE' CHECK (estado IN ('VIGENTE', 'TRANSFERIDO', 'APLICADO_CREDITO', 'LIQUIDADO')),
    fecha_estado TEXT CHECK (date(fecha_estado) IS fecha_estado),
    transferido_a_certificado_id TEXT UNIQUE CHECK (length(transferido_a_certificado_id) = 36),
    CHECK ((estado = 'TRANSFERIDO') = (transferido_a_certificado_id IS NOT NULL)),
    CHECK (transferido_a_certificado_id IS NOT certificado_id),
    FOREIGN KEY (cuenta_aportacion_id) REFERENCES apo_cuenta_aportacion (cuenta_aportacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (socio_titular_id) REFERENCES per_socio (socio_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (movimiento_origen_id) REFERENCES apo_movimiento_aportacion (movimiento_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (transferido_a_certificado_id) REFERENCES apo_certificado_aportacion (certificado_id) ON UPDATE RESTRICT ON DELETE RESTRICT DEFERRABLE INITIALLY DEFERRED
) STRICT;

CREATE UNIQUE INDEX uq_apo_producto_codigo_vigente ON apo_producto_aportacion (codigo) WHERE vigente_hasta IS NULL;
CREATE INDEX ix_apo_producto_aportacion__resolucion_id ON apo_producto_aportacion (resolucion_id);
CREATE UNIQUE INDEX uq_apo_version_ofertada ON apo_version_producto (producto_aportacion_id) WHERE activo = 1;
CREATE INDEX ix_apo_version_producto__resolucion_id ON apo_version_producto (resolucion_id);
CREATE INDEX ix_apo_cuenta_aportacion__version_producto_id ON apo_cuenta_aportacion (version_producto_id);
CREATE INDEX ix_apo_movimiento_aportacion__transaccion_id ON apo_movimiento_aportacion (transaccion_id);
CREATE INDEX ix_apo_movimiento_aportacion__cuenta_aportacion_id ON apo_movimiento_aportacion (cuenta_aportacion_id);
CREATE INDEX ix_apo_movimiento_aportacion__version_producto_id ON apo_movimiento_aportacion (version_producto_id);
CREATE INDEX ix_apo_certificado_aportacion__cuenta_aportacion_id ON apo_certificado_aportacion (cuenta_aportacion_id);
CREATE INDEX ix_apo_certificado_aportacion__socio_titular_id ON apo_certificado_aportacion (socio_titular_id);
CREATE INDEX ix_apo_certificado_aportacion__movimiento_origen_id ON apo_certificado_aportacion (movimiento_origen_id);

CREATE TRIGGER trg_apo_producto_aportacion__no_delete BEFORE DELETE ON apo_producto_aportacion
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: apo_producto_aportacion: registro no eliminable (V)'); END;

CREATE TRIGGER trg_apo_version_producto__no_delete BEFORE DELETE ON apo_version_producto
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: apo_version_producto: registro no eliminable (V)'); END;

CREATE TRIGGER trg_apo_cuenta_aportacion__no_delete BEFORE DELETE ON apo_cuenta_aportacion
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: apo_cuenta_aportacion: registro no eliminable (C)'); END;

CREATE TRIGGER trg_apo_movimiento_aportacion__no_delete BEFORE DELETE ON apo_movimiento_aportacion
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: apo_movimiento_aportacion: registro no eliminable (I)'); END;

CREATE TRIGGER trg_apo_certificado_aportacion__no_delete BEFORE DELETE ON apo_certificado_aportacion
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: apo_certificado_aportacion: registro no eliminable (C)'); END;

CREATE TRIGGER trg_apo_movimiento_aportacion__solo_insercion BEFORE UPDATE OF movimiento_id, transaccion_id, cuenta_aportacion_id, version_producto_id, naturaleza, valor, saldo_resultante, certificados_emitidos, fecha_valor, secuencia_movimiento, revierte_movimiento_id ON apo_movimiento_aportacion
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: apo_movimiento_aportacion: registro inmutable; corregir con reverso o ajuste'); END;

CREATE VIEW v_apo_conciliacion_saldos AS
WITH calc AS (
  SELECT c.cuenta_aportacion_id, c.version_producto_id, c.capital_aportado AS saldo_guardado,
         COALESCE((SELECT sum(CASE WHEN m.naturaleza = 'C' THEN m.valor ELSE -m.valor END)
                   FROM apo_movimiento_aportacion m WHERE m.cuenta_aportacion_id = c.cuenta_aportacion_id), 0) AS saldo_movimientos
  FROM apo_cuenta_aportacion c
)
SELECT cuenta_aportacion_id, version_producto_id, saldo_guardado, saldo_movimientos,
       saldo_guardado - saldo_movimientos AS diferencia
FROM calc
WHERE saldo_guardado <> saldo_movimientos;
