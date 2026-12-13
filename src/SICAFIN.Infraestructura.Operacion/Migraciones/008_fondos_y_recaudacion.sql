-- SQLite v7 -> v8: fondos institucionales (fon_*) y recaudación compuesta configurable (rec_*).
CREATE TABLE fon_fondo_institucional (
    fondo_id TEXT PRIMARY KEY CHECK (length(fondo_id) = 36),
    codigo TEXT NOT NULL UNIQUE CHECK (length(trim(codigo)) > 0 AND length(codigo) <= 100),
    nombre TEXT NOT NULL CHECK (length(trim(nombre)) > 0 AND length(nombre) <= 200),
    saldo_disponible INTEGER NOT NULL DEFAULT 0 CHECK (saldo_disponible >= 0 AND abs(saldo_disponible) <= 999999999999999),
    activo INTEGER NOT NULL DEFAULT 1 CHECK (activo IN (0, 1)),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;

CREATE TABLE fon_politica_fondo (
    politica_fondo_id TEXT PRIMARY KEY CHECK (length(politica_fondo_id) = 36),
    fondo_id TEXT NOT NULL CHECK (length(fondo_id) = 36),
    numero_version INTEGER NOT NULL DEFAULT 1 CHECK (numero_version >= 1),
    modalidad TEXT NOT NULL CHECK (modalidad IN ('CONTRIBUCION_SOCIO', 'PROVISION_INSTITUCIONAL', 'MIXTO')),
    contribucion_periodica INTEGER CHECK (contribucion_periodica > 0 AND abs(contribucion_periodica) <= 999999999999999),
    periodicidad TEXT CHECK (periodicidad IN ('MENSUAL', 'QUINCENAL', 'POR_REUNION', 'ANUAL')),
    devolutivo INTEGER NOT NULL DEFAULT 0 CHECK (devolutivo IN (0, 1)),
    activa INTEGER NOT NULL DEFAULT 1 CHECK (activa IN (0, 1)),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    UNIQUE (fondo_id, numero_version),
    CHECK ((contribucion_periodica IS NULL) = (periodicidad IS NULL)),
    FOREIGN KEY (fondo_id) REFERENCES fon_fondo_institucional (fondo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;

CREATE TABLE fon_movimiento_fondo (
    movimiento_fondo_id TEXT PRIMARY KEY CHECK (length(movimiento_fondo_id) = 36),
    fondo_id TEXT NOT NULL CHECK (length(fondo_id) = 36),
    transaccion_id TEXT NOT NULL CHECK (length(transaccion_id) = 36),
    socio_id TEXT CHECK (length(socio_id) = 36),
    tipo_movimiento TEXT NOT NULL CHECK (tipo_movimiento IN ('CONTRIBUCION', 'PROVISION', 'BENEFICIO', 'AJUSTE')),
    naturaleza TEXT NOT NULL CHECK (naturaleza IN ('C', 'D')),
    valor INTEGER NOT NULL CHECK (valor > 0 AND abs(valor) <= 999999999999999),
    saldo_resultante INTEGER NOT NULL CHECK (saldo_resultante >= 0 AND abs(saldo_resultante) <= 999999999999999),
    evento_clave TEXT UNIQUE CHECK (evento_clave IS NULL OR (length(trim(evento_clave)) > 0 AND length(evento_clave) <= 120)),
    fecha_valor TEXT NOT NULL CHECK (date(fecha_valor) IS fecha_valor),
    FOREIGN KEY (fondo_id) REFERENCES fon_fondo_institucional (fondo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (transaccion_id) REFERENCES tes_transaccion (transaccion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (socio_id) REFERENCES per_socio (socio_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;

CREATE TABLE rec_politica_cuota (
    politica_cuota_id TEXT PRIMARY KEY CHECK (length(politica_cuota_id) = 36),
    codigo TEXT NOT NULL CHECK (length(trim(codigo)) > 0 AND length(codigo) <= 100),
    numero_version INTEGER NOT NULL DEFAULT 1 CHECK (numero_version >= 1),
    monto_referencial INTEGER NOT NULL CHECK (monto_referencial > 0 AND abs(monto_referencial) <= 999999999999999),
    periodicidad TEXT NOT NULL CHECK (periodicidad IN ('MENSUAL', 'QUINCENAL', 'POR_REUNION')),
    activa INTEGER NOT NULL DEFAULT 1 CHECK (activa IN (0, 1)),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    vigente_hasta TEXT CHECK (date(vigente_hasta) IS vigente_hasta),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    UNIQUE (codigo, numero_version),
    CHECK (vigente_hasta IS NULL OR vigente_hasta >= vigente_desde),
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;

CREATE TABLE rec_politica_cuota_regla (
    regla_id TEXT PRIMARY KEY CHECK (length(regla_id) = 36),
    politica_cuota_id TEXT NOT NULL CHECK (length(politica_cuota_id) = 36),
    orden INTEGER NOT NULL CHECK (orden >= 1),
    tipo_destino TEXT NOT NULL CHECK (tipo_destino IN ('AHORRO', 'APORTACION_PATRIMONIAL', 'FONDO_INSTITUCIONAL', 'CARGO_SOCIO')),
    modo TEXT NOT NULL CHECK (modo IN ('VALOR_FIJO', 'PORCENTAJE', 'REMANENTE')),
    valor_fijo INTEGER CHECK (valor_fijo > 0 AND abs(valor_fijo) <= 999999999999999),
    porcentaje_millonesimas INTEGER CHECK (porcentaje_millonesimas > 0 AND porcentaje_millonesimas <= 100000000),
    destino_id TEXT CHECK (length(destino_id) = 36),
    UNIQUE (politica_cuota_id, orden),
    FOREIGN KEY (politica_cuota_id) REFERENCES rec_politica_cuota (politica_cuota_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;

CREATE TABLE rec_recaudacion_aplicacion (
    aplicacion_id TEXT PRIMARY KEY CHECK (length(aplicacion_id) = 36),
    transaccion_id TEXT NOT NULL CHECK (length(transaccion_id) = 36),
    politica_cuota_id TEXT NOT NULL CHECK (length(politica_cuota_id) = 36),
    socio_id TEXT NOT NULL CHECK (length(socio_id) = 36),
    tipo_destino TEXT NOT NULL CHECK (tipo_destino IN ('AHORRO', 'APORTACION_PATRIMONIAL', 'FONDO_INSTITUCIONAL', 'CARGO_SOCIO')),
    destino_id TEXT CHECK (length(destino_id) = 36),
    valor INTEGER NOT NULL CHECK (valor > 0 AND abs(valor) <= 999999999999999),
    FOREIGN KEY (transaccion_id) REFERENCES tes_transaccion (transaccion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (politica_cuota_id) REFERENCES rec_politica_cuota (politica_cuota_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (socio_id) REFERENCES per_socio (socio_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;

CREATE INDEX ix_fon_fondo_institucional__resolucion_id ON fon_fondo_institucional (resolucion_id);
CREATE UNIQUE INDEX uq_fon_politica_activa ON fon_politica_fondo (fondo_id) WHERE activa = 1;
CREATE INDEX ix_fon_politica_fondo__resolucion_id ON fon_politica_fondo (resolucion_id);
CREATE INDEX ix_fon_movimiento_fondo__fondo_id ON fon_movimiento_fondo (fondo_id);
CREATE INDEX ix_fon_movimiento_fondo__transaccion_id ON fon_movimiento_fondo (transaccion_id);
CREATE INDEX ix_fon_movimiento_fondo__socio_id ON fon_movimiento_fondo (socio_id);
CREATE UNIQUE INDEX uq_rec_politica_cuota_activa ON rec_politica_cuota (codigo) WHERE activa = 1;
CREATE INDEX ix_rec_politica_cuota__resolucion_id ON rec_politica_cuota (resolucion_id);
CREATE INDEX ix_rec_recaudacion_aplicacion__transaccion_id ON rec_recaudacion_aplicacion (transaccion_id);
CREATE INDEX ix_rec_recaudacion_aplicacion__politica_cuota_id ON rec_recaudacion_aplicacion (politica_cuota_id);
CREATE INDEX ix_rec_recaudacion_aplicacion__socio_id ON rec_recaudacion_aplicacion (socio_id);

CREATE TRIGGER trg_fon_fondo_institucional__no_delete BEFORE DELETE ON fon_fondo_institucional
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: fon_fondo_institucional: registro no eliminable (C)'); END;
CREATE TRIGGER trg_fon_politica_fondo__no_delete BEFORE DELETE ON fon_politica_fondo
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: fon_politica_fondo: registro no eliminable (V)'); END;
CREATE TRIGGER trg_fon_movimiento_fondo__no_delete BEFORE DELETE ON fon_movimiento_fondo
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: fon_movimiento_fondo: registro no eliminable (I)'); END;
CREATE TRIGGER trg_rec_politica_cuota__no_delete BEFORE DELETE ON rec_politica_cuota
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: rec_politica_cuota: registro no eliminable (V)'); END;
CREATE TRIGGER trg_rec_politica_cuota_regla__no_delete BEFORE DELETE ON rec_politica_cuota_regla
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: rec_politica_cuota_regla: registro no eliminable (I)'); END;
CREATE TRIGGER trg_rec_recaudacion_aplicacion__no_delete BEFORE DELETE ON rec_recaudacion_aplicacion
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: rec_recaudacion_aplicacion: registro no eliminable (I)'); END;

CREATE TRIGGER trg_fon_movimiento_fondo__solo_insercion BEFORE UPDATE OF movimiento_fondo_id, fondo_id, transaccion_id, socio_id, tipo_movimiento, naturaleza, valor, saldo_resultante, evento_clave, fecha_valor ON fon_movimiento_fondo
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: fon_movimiento_fondo: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_rec_recaudacion_aplicacion__solo_insercion BEFORE UPDATE OF aplicacion_id, transaccion_id, politica_cuota_id, socio_id, tipo_destino, destino_id, valor ON rec_recaudacion_aplicacion
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: rec_recaudacion_aplicacion: registro inmutable; corregir con reverso o ajuste'); END;

CREATE VIEW v_fon_conciliacion_saldos AS
WITH calc AS (
  SELECT f.fondo_id, f.saldo_disponible AS saldo_guardado,
         COALESCE((SELECT sum(CASE WHEN m.naturaleza = 'C' THEN m.valor ELSE -m.valor END)
                   FROM fon_movimiento_fondo m WHERE m.fondo_id = f.fondo_id), 0) AS saldo_movimientos
  FROM fon_fondo_institucional f
)
SELECT fondo_id, saldo_guardado, saldo_movimientos,
       saldo_guardado - saldo_movimientos AS diferencia
FROM calc
WHERE saldo_guardado <> saldo_movimientos;
