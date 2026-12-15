-- Reconstruct only the prior tables affected by the v4->v9 migration chain. All records are synthetic.
DROP VIEW v_aho_saldo_disponible;
DROP VIEW v_aho_conciliacion_saldos;
DROP VIEW v_apo_conciliacion_saldos;
DROP VIEW v_fon_conciliacion_saldos;
DROP TRIGGER trg_aho_cuenta_ahorro__saldo_respaldado;
DROP TABLE rec_recaudacion_aplicacion;
DROP TABLE rec_politica_cuota_regla;
DROP TABLE rec_politica_cuota;
DROP TABLE fon_movimiento_fondo;
DROP TABLE fon_politica_fondo;
DROP TABLE fon_fondo_institucional;
DROP TABLE apo_certificado_aportacion;
DROP TABLE apo_movimiento_aportacion;
DROP TABLE apo_cuenta_aportacion;
DROP TABLE apo_version_producto;
DROP TABLE apo_producto_aportacion;
DROP TABLE cre_pago_fuente;
DROP TABLE cre_medida_alivio_territorio;
CREATE TABLE cre_medida_alivio_territorio (
    medida_id TEXT NOT NULL CHECK (length(medida_id) = 36),
    provincia_id TEXT NOT NULL CHECK (length(provincia_id) <= 30),
    canton_id TEXT CHECK (length(canton_id) <= 30),
    parroquia_id TEXT CHECK (length(parroquia_id) <= 30),
    PRIMARY KEY (medida_id, provincia_id),
    FOREIGN KEY (medida_id) REFERENCES cre_medida_alivio (medida_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (provincia_id) REFERENCES reg_provincia (provincia_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (canton_id) REFERENCES reg_canton (canton_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (parroquia_id) REFERENCES reg_parroquia (parroquia_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT, WITHOUT ROWID;
DROP TABLE aho_contrato_ahorro;
DROP TABLE aho_movimiento_ahorro;
DROP TABLE aho_tasa_ahorro;
DROP TABLE aud_intencion_financiera;
DROP TABLE aho_version_producto;
CREATE TABLE aho_componente_ahorro (
    componente_id TEXT PRIMARY KEY CHECK (length(componente_id) = 36),
    producto_id TEXT NOT NULL UNIQUE CHECK (length(producto_id) = 36),
    codigo TEXT NOT NULL CHECK (length(trim(codigo)) > 0 AND length(codigo) <= 200),
    activo INTEGER NOT NULL CHECK (activo IN (0, 1)),
    retirable INTEGER NOT NULL CHECK (retirable IN (0, 1)),
    aporte_periodico INTEGER CHECK (aporte_periodico >= 0 AND abs(aporte_periodico) <= 999999999999999),
    periodicidad TEXT CHECK (periodicidad IN ('MENSUAL', 'QUINCENAL', 'POR_REUNION')),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    saldo_minimo INTEGER NOT NULL DEFAULT 0 CHECK (saldo_minimo >= 0 AND abs(saldo_minimo) <= 999999999999999),
    CHECK ((aporte_periodico IS NULL) = (periodicidad IS NULL)),
    FOREIGN KEY (producto_id) REFERENCES cmp_producto_financiero (producto_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE aho_saldo_componente (
    cuenta_ahorro_id TEXT NOT NULL CHECK (length(cuenta_ahorro_id) = 36),
    componente_id TEXT NOT NULL CHECK (length(componente_id) = 36),
    saldo INTEGER NOT NULL DEFAULT 0 CHECK (saldo >= 0 AND abs(saldo) <= 999999999999999),
    PRIMARY KEY (cuenta_ahorro_id, componente_id),
    FOREIGN KEY (cuenta_ahorro_id) REFERENCES aho_cuenta_ahorro (cuenta_ahorro_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (componente_id) REFERENCES aho_componente_ahorro (componente_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT, WITHOUT ROWID;
CREATE TABLE aho_tasa_ahorro (
    tasa_id TEXT PRIMARY KEY CHECK (length(tasa_id) = 36),
    componente_id TEXT NOT NULL CHECK (length(componente_id) = 36),
    tasa_nominal_anual INTEGER NOT NULL CHECK (tasa_nominal_anual >= 0 AND abs(tasa_nominal_anual) <= 999999999),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    vigente_hasta TEXT CHECK (date(vigente_hasta) IS vigente_hasta),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    registrado_en TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')) CHECK (strftime('%Y-%m-%dT%H:%M:%S', registrado_en) IS substr(registrado_en, 1, 19) AND registrado_en LIKE '%Z'),
    CHECK (vigente_hasta IS NULL OR vigente_hasta >= vigente_desde),
    FOREIGN KEY (componente_id) REFERENCES aho_componente_ahorro (componente_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE aho_movimiento_ahorro (
    movimiento_id TEXT PRIMARY KEY CHECK (length(movimiento_id) = 36),
    transaccion_id TEXT NOT NULL CHECK (length(transaccion_id) = 36),
    cuenta_ahorro_id TEXT NOT NULL CHECK (length(cuenta_ahorro_id) = 36),
    componente_id TEXT NOT NULL CHECK (length(componente_id) = 36),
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
    FOREIGN KEY (componente_id) REFERENCES aho_componente_ahorro (componente_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (revierte_movimiento_id) REFERENCES aho_movimiento_ahorro (movimiento_id) ON UPDATE RESTRICT ON DELETE RESTRICT DEFERRABLE INITIALLY DEFERRED
) STRICT;
CREATE TABLE aud_intencion_financiera (
    intencion_financiera_id TEXT PRIMARY KEY CHECK (length(intencion_financiera_id) = 36),
    version INTEGER NOT NULL DEFAULT 1 CHECK (version >= 1),
    tipo_operacion TEXT NOT NULL CHECK (length(trim(tipo_operacion)) > 0 AND length(tipo_operacion) <= 100),
    cuenta_id TEXT CHECK (length(cuenta_id) = 36),
    componente_id TEXT CHECK (length(componente_id) = 36),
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
CREATE UNIQUE INDEX uq_cmp_producto_financiero_ahorro_activo ON cmp_producto_financiero (tipo) WHERE tipo = 'AHORRO' AND estado = 'ACTIVO';
CREATE VIEW v_aho_saldo_disponible AS
SELECT c.cuenta_ahorro_id, c.socio_id,
       COALESCE((SELECT sum(sc.saldo) FROM aho_saldo_componente sc JOIN aho_componente_ahorro ca ON ca.componente_id = sc.componente_id
                 WHERE sc.cuenta_ahorro_id = c.cuenta_ahorro_id AND ca.retirable = 1), 0)
     - COALESCE((SELECT sum(b.valor) FROM aho_bloqueo_ahorro b WHERE b.cuenta_ahorro_id = c.cuenta_ahorro_id AND b.estado = 'VIGENTE' AND b.hasta IS NULL), 0) AS saldo_disponible
FROM aho_cuenta_ahorro c;
CREATE VIEW v_aho_conciliacion_saldos AS
WITH pares AS (
  SELECT cuenta_ahorro_id, componente_id FROM aho_saldo_componente
  UNION
  SELECT cuenta_ahorro_id, componente_id FROM aho_movimiento_ahorro
),
calc AS (
  SELECT p.cuenta_ahorro_id, p.componente_id,
         COALESCE(sc.saldo, 0) AS saldo_guardado,
         COALESCE((SELECT sum(CASE WHEN m.naturaleza = 'C' THEN m.valor ELSE -m.valor END)
                   FROM aho_movimiento_ahorro m
                   WHERE m.cuenta_ahorro_id = p.cuenta_ahorro_id AND m.componente_id = p.componente_id), 0) AS saldo_movimientos
  FROM pares p
  LEFT JOIN aho_saldo_componente sc ON sc.cuenta_ahorro_id = p.cuenta_ahorro_id AND sc.componente_id = p.componente_id
)
SELECT cuenta_ahorro_id, componente_id, saldo_guardado, saldo_movimientos,
       saldo_guardado - saldo_movimientos AS diferencia
FROM calc
WHERE saldo_guardado <> saldo_movimientos;

INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
VALUES('00000000-0000-0000-0000-00000000000a','N','C','1770600001','Maria','Capital','1990-01-01','F','SOLTERO','ECU','ECU','SUPERIOR','EMPLEADO','SERVICIOS',100000,0,'2025-01-01T00:00:00.000Z'),
('00000000-0000-0000-0000-00000000000b','N','C','1770600099','Oficial','PLA','1985-01-01','F','SOLTERO','ECU','ECU','SUPERIOR','EMPLEADO','SERVICIOS',120000,0,'2025-01-01T00:00:00.000Z');
INSERT INTO per_socio(socio_id,persona_id,numero_socio,fecha_ingreso,estado,es_fundador)
VALUES('00000000-0000-0000-0000-00000000000e','00000000-0000-0000-0000-00000000000a','SOC-MIG-1','2025-01-10','ACTIVO',1);
INSERT INTO cmp_producto_financiero(producto_id,tipo,codigo,nombre,estado,vigente_desde)
VALUES('00000000-0000-0000-0000-00000000000d','AHORRO','AHO-VISTA-60','Ahorro Vista','EN_EVALUACION','2025-01-01');
INSERT INTO pla_evaluacion_riesgo_producto(evaluacion_riesgo_id,producto_id,riesgos_identificados,nivel_riesgo,controles,fecha)
VALUES('00000000-0000-0000-0000-00000000000d','00000000-0000-0000-0000-00000000000d','Riesgo','BAJO','Control','2025-01-01');
UPDATE cmp_producto_financiero SET estado='ACTIVO', evaluacion_riesgo_id='00000000-0000-0000-0000-00000000000d' WHERE producto_id='00000000-0000-0000-0000-00000000000d';
INSERT INTO aho_componente_ahorro(componente_id,producto_id,codigo,activo,retirable,saldo_minimo)
VALUES('00000000-0000-0000-0000-000000000003','00000000-0000-0000-0000-00000000000d','VISTA',1,1,0);
INSERT INTO aho_cuenta_ahorro(cuenta_ahorro_id,socio_id,numero_cuenta,tipo_cuenta,tipo_deposito,fecha_apertura,saldo_contable,interes_acumulado,estado)
VALUES('00000000-0000-0000-0000-000000000002','00000000-0000-0000-0000-00000000000e','CTA-MIG-001','V','DA','2025-01-10',50000,167,'ACTIVA');
INSERT INTO aho_saldo_componente VALUES('00000000-0000-0000-0000-000000000002','00000000-0000-0000-0000-000000000003',50000);
INSERT INTO aho_tasa_ahorro(tasa_id,componente_id,tasa_nominal_anual,vigente_desde)
VALUES('00000000-0000-0000-0000-000000000011','00000000-0000-0000-0000-000000000003',45000,'2025-01-10');
INSERT INTO con_ejercicio(ejercicio_id,anio,estado) VALUES('00000000-0000-0000-0000-000000000008',2026,'ABIERTO');
INSERT INTO con_periodo_contable(periodo_contable_id,ejercicio_id,mes,estado) VALUES('00000000-0000-0000-0000-00000000000c','00000000-0000-0000-0000-000000000008',11,'ABIERTO');
INSERT INTO con_asiento_contable(asiento_id,numero,periodo_contable_id,fecha,tipo,origen,glosa,total_debe,total_haber,estado,elaborado_por,hash_registro)
VALUES('00000000-0000-0000-0000-000000000001','ASI-INICIAL','00000000-0000-0000-0000-00000000000c','2026-11-01','DIARIO','AUTOMATICO','Saldo inicial ahorro',50000,50000,'BORRADOR','4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1','0000000000000000000000000000000000000000000000000000000000000001');
INSERT INTO con_asiento_detalle(detalle_id,asiento_id,cuenta_contable_id,debe,haber)
VALUES('00000000-0000-0000-0000-000000000006','00000000-0000-0000-0000-000000000001','203b484e-563c-5c93-84cd-23e9ce5339dc',50000,0),
('00000000-0000-0000-0000-000000000007','00000000-0000-0000-0000-000000000001','e8cbb0d6-5969-5ede-9fee-e2cac0bee255',0,50000);
UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = '4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1' WHERE asiento_id = '00000000-0000-0000-0000-000000000001';
INSERT INTO tes_transaccion(transaccion_id,comprobante,tipo_id,socio_id,fecha_contable,fecha_hora_real,valor,estado,registrado_por,asiento_id,hash_registro)
VALUES('00000000-0000-0000-0000-000000000013','CMP-INICIAL','a06eaf0e-27a5-5f98-9541-e844d2b84687','00000000-0000-0000-0000-00000000000e','2026-11-01','2026-11-01T10:00:00.000Z',50000,'V','4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1','00000000-0000-0000-0000-000000000001','0000000000000000000000000000000000000000000000000000000000000002');
INSERT INTO aho_movimiento_ahorro(movimiento_id,transaccion_id,cuenta_ahorro_id,componente_id,naturaleza,valor,saldo_resultante,fecha_valor,secuencia_movimiento)
VALUES('00000000-0000-0000-0000-000000000009','00000000-0000-0000-0000-000000000013','00000000-0000-0000-0000-000000000002','00000000-0000-0000-0000-000000000003','C',50000,50000,'2026-11-01',1);
