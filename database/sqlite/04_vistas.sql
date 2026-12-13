-- Modelo fisico SQLite · Caja de ahorro / caja comunal · generado desde el diccionario de datos v1.7
-- Disponible de la cuenta bajo las condiciones contratadas.
CREATE VIEW v_aho_saldo_disponible AS
SELECT c.cuenta_ahorro_id, c.socio_id,
       CASE WHEN v.retirable = 1 THEN max(0, c.saldo_contable
          - COALESCE((SELECT sum(b.valor) FROM aho_bloqueo_ahorro b
                      WHERE b.cuenta_ahorro_id = c.cuenta_ahorro_id AND b.estado = 'VIGENTE'), 0))
          ELSE 0 END AS saldo_disponible
FROM aho_cuenta_ahorro c
JOIN aho_contrato_ahorro a USING (cuenta_ahorro_id)
JOIN aho_version_producto v USING (version_producto_id);

-- Control de deteccion (proceso 40): transacciones sin asiento aprobado que las respalde. Con contabilizacion atomica debe estar vacia
CREATE VIEW v_tes_no_contabilizadas AS
SELECT t.* FROM tes_transaccion t LEFT JOIN con_asiento_contable a ON a.asiento_id = t.asiento_id
WHERE a.asiento_id IS NULL OR a.estado <> 'APROBADO' OR a.total_debe <> t.valor;

-- Cuentas por cobrar y otros activos del ultimo corte que deben castigarse: sin vencimiento o con mas de DIAS_ALERTA_CASTIGO dias
CREATE VIEW v_cre_castigo_pendiente AS
SELECT c.* FROM cre_calificacion_activo c
WHERE c.tipo_activo IN ('CUENTA_POR_COBRAR', 'OTRO_ACTIVO')
  AND c.fecha_corte = (SELECT max(fecha_corte) FROM cre_calificacion_activo)
  AND (c.fecha_exigibilidad IS NULL OR c.dias_mora > (SELECT p.valor FROM reg_parametro_normativo p WHERE p.codigo = 'DIAS_ALERTA_CASTIGO'
       AND p.vigente_desde <= c.fecha_corte AND (p.vigente_hasta IS NULL OR p.vigente_hasta >= c.fecha_corte)));

-- Requisitos que le faltan a cada dignatario en funciones segun el grupo vigente de la caja (SEPS 0148 Arts. 52 y 55):
-- sin verificacion, o con la ultima verificacion en no cumple
CREATE VIEW v_gob_requisitos_pendientes AS
SELECT d.dignatario_id, d.socio_id, d.cargo, o.tipo AS organo, g.codigo AS grupo, r.requisito_id, r.requisito
FROM gob_dignatario d JOIN gob_organo o ON o.organo_id = d.organo_id
LEFT JOIN (SELECT grupo_id FROM reg_historial_grupo ORDER BY fecha_corte DESC LIMIT 1) h ON 1 = 1
JOIN reg_grupo_caja g ON g.grupo_id = COALESCE(h.grupo_id, (SELECT grupo_id FROM reg_grupo_caja WHERE codigo = 'G1' LIMIT 1))
JOIN reg_fecha_operativa fo ON fo.estado IN ('ABIERTA', 'EN_CIERRE')
JOIN reg_requisito_cargo r ON r.grupo_id = g.grupo_id AND r.vigente_desde <= fo.fecha_negocio AND (r.vigente_hasta IS NULL OR r.vigente_hasta >= fo.fecha_negocio)
WHERE d.cese IS NULL AND ((r.cargo = 'REPRESENTANTE_LEGAL' AND d.cargo = 'REPRESENTANTE_LEGAL') OR (r.cargo = 'VOCAL' AND o.tipo IN ('DIRECTIVO', 'CONTROL') AND d.cargo IN ('PRESIDENTE', 'VICEPRESIDENTE', 'SECRETARIO', 'VOCAL')))
  AND COALESCE((SELECT v.cumple FROM gob_verificacion_requisito v WHERE v.dignatario_id = d.dignatario_id AND v.requisito_id = r.requisito_id
                ORDER BY v.fecha DESC LIMIT 1), 0) = 0;

-- Composicion de los organos directivo y de control frente a lo que exige el grupo vigente (SEPS 0148 Arts. 49 y 50)
CREATE VIEW v_gob_composicion_organos AS
SELECT o.organo_id, o.tipo, g.codigo AS grupo,
       CASE o.tipo WHEN 'DIRECTIVO' THEN g.vocales_directivo ELSE g.vocales_control END AS exigidos,
       (SELECT count(*) FROM gob_dignatario d WHERE d.organo_id = o.organo_id AND d.cese IS NULL AND d.calidad = 'PRINCIPAL' AND d.cargo IN ('PRESIDENTE', 'VICEPRESIDENTE', 'SECRETARIO', 'VOCAL')) AS principales,
       (SELECT count(*) FROM gob_dignatario d WHERE d.organo_id = o.organo_id AND d.cese IS NULL AND d.calidad = 'SUPLENTE' AND d.cargo IN ('PRESIDENTE', 'VICEPRESIDENTE', 'SECRETARIO', 'VOCAL')) AS suplentes
FROM gob_organo o
LEFT JOIN (SELECT grupo_id FROM reg_historial_grupo ORDER BY fecha_corte DESC LIMIT 1) h ON 1 = 1
JOIN reg_grupo_caja g ON g.grupo_id = COALESCE(h.grupo_id, (SELECT grupo_id FROM reg_grupo_caja WHERE codigo = 'G1' LIMIT 1))
WHERE o.tipo IN ('DIRECTIVO', 'CONTROL');

-- ===== Reportes operativos: salen de los asientos aprobados y del plan de cuentas; no se guardan
-- 1. Diario general: cada linea de asiento aprobado en orden cronologico
CREATE VIEW v_con_diario_general AS
SELECT a.periodo_contable_id, a.fecha, a.numero, a.asiento_id, a.tipo, a.glosa, pc.codigo AS cuenta, pc.nombre AS nombre_cuenta, d.debe, d.haber, d.referencia
FROM con_asiento_contable a JOIN con_asiento_detalle d ON d.asiento_id = a.asiento_id JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = d.cuenta_contable_id
WHERE a.estado = 'APROBADO';

-- 2. Mayor general: movimientos por cuenta con saldo acumulado segun la naturaleza de la cuenta
CREATE VIEW v_con_mayor_general AS
SELECT pc.cuenta_contable_id, pc.codigo AS cuenta, pc.nombre AS nombre_cuenta, a.periodo_contable_id, a.fecha, a.numero, a.glosa, d.debe, d.haber,
       sum(CASE WHEN pc.naturaleza = 'D' THEN d.debe - d.haber ELSE d.haber - d.debe END)
         OVER (PARTITION BY pc.cuenta_contable_id ORDER BY a.fecha, a.numero, d.detalle_id) AS saldo
FROM con_asiento_contable a JOIN con_asiento_detalle d ON d.asiento_id = a.asiento_id JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = d.cuenta_contable_id
WHERE a.estado = 'APROBADO';

-- 3. Sumas y saldos por periodo; la comprobacion es la misma vista: suma del debe = suma del haber en cada periodo
CREATE VIEW v_con_sumas_saldos AS
SELECT a.periodo_contable_id, pc.cuenta_contable_id, pc.codigo AS cuenta, pc.nombre AS nombre_cuenta, pc.naturaleza,
       sum(d.debe) AS suma_debe, sum(d.haber) AS suma_haber,
       sum(CASE WHEN pc.naturaleza = 'D' THEN d.debe - d.haber ELSE d.haber - d.debe END) AS saldo
FROM con_asiento_contable a JOIN con_asiento_detalle d ON d.asiento_id = a.asiento_id JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = d.cuenta_contable_id
WHERE a.estado = 'APROBADO' GROUP BY a.periodo_contable_id, pc.cuenta_contable_id;

-- 4. Saldo de cada cuenta al cierre de cada periodo: balance general (1, 2 y 3), resultados (4 y 5 dentro del ejercicio sin CIERRE) y cuentas contingentes/de orden (6 y 7 acumulados)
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

-- 5. Flujo de efectivo (NIC 7): variacion acumulada del ejercicio de cuentas 1, 2 y 3 con signos de flujo de efectivo (-Delta Activo no monetario, +Delta Pasivo/Patrimonio), excluyendo partidas no monetarias (depreciacion, provision y cierre)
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

-- 6. Presupuesto contra real por cuenta y mes; da el balance y el resumen de presupuesto
CREATE VIEW v_con_presupuesto_real AS
SELECT pr.ejercicio_id, e.anio, pr.mes, pr.cuenta_contable_id, pc.codigo AS cuenta, pc.nombre AS nombre_cuenta, pr.valor AS presupuestado,
       COALESCE((SELECT sum(CASE WHEN pc.naturaleza = 'D' THEN d.debe - d.haber ELSE d.haber - d.debe END)
         FROM con_asiento_contable a JOIN con_asiento_detalle d ON d.asiento_id = a.asiento_id JOIN con_periodo_contable p ON p.periodo_contable_id = a.periodo_contable_id
         WHERE a.estado = 'APROBADO' AND a.tipo <> 'CIERRE' AND d.cuenta_contable_id = pr.cuenta_contable_id AND p.ejercicio_id = pr.ejercicio_id AND p.mes = pr.mes), 0) AS ejecutado
FROM con_presupuesto pr JOIN con_ejercicio e ON e.ejercicio_id = pr.ejercicio_id JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = pr.cuenta_contable_id;

-- 7. Plan de cuentas con su jerarquia
CREATE VIEW v_con_plan_cuentas AS
SELECT pc.cuenta_contable_id, pc.codigo, pc.nombre, pc.nivel, pc.naturaleza, pc.movimiento, padre.codigo AS codigo_padre, pc.vigente_desde, pc.vigente_hasta
FROM con_plan_cuenta pc LEFT JOIN con_plan_cuenta padre ON padre.cuenta_contable_id = pc.padre_id;

-- 8. Jerarquia del plan de cuentas: cada cuenta con todos sus ancestros (incluida ella misma); sirve para sumar por nivel sin depender del formato del codigo
CREATE VIEW v_con_cuenta_ancestro AS
WITH RECURSIVE anc(cuenta_contable_id, ancestro_id) AS (
  SELECT cuenta_contable_id, cuenta_contable_id FROM con_plan_cuenta
  UNION ALL
  SELECT a.cuenta_contable_id, p.padre_id FROM anc a JOIN con_plan_cuenta p ON p.cuenta_contable_id = a.ancestro_id WHERE p.padre_id IS NOT NULL)
SELECT a.cuenta_contable_id, a.ancestro_id, pa.codigo AS codigo_ancestro, replace(pa.codigo, '.', '') AS codigo_cuc_ancestro, pa.nivel AS nivel_ancestro
FROM anc a JOIN con_plan_cuenta pa ON pa.cuenta_contable_id = a.ancestro_id;

-- 9. Movimiento por cuenta: cada linea de asiento aprobado con su efecto segun la naturaleza; base de los cuatro reportes basicos al corte (balance general, estado de resultados, balance de comprobacion y mayor general)
CREATE VIEW v_con_movimiento_cuenta AS
SELECT d.detalle_id, a.asiento_id, a.numero, a.fecha, a.tipo AS tipo_asiento, a.glosa, a.periodo_contable_id, e.anio,
       pc.cuenta_contable_id, pc.codigo AS cuenta, pc.nombre AS nombre_cuenta, pc.naturaleza, substr(pc.codigo, 1, 1) AS grupo, d.debe, d.haber,
       CASE WHEN pc.naturaleza = 'D' THEN d.debe - d.haber ELSE d.haber - d.debe END AS efecto
FROM con_asiento_contable a JOIN con_asiento_detalle d ON d.asiento_id = a.asiento_id JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = d.cuenta_contable_id
JOIN con_periodo_contable p ON p.periodo_contable_id = a.periodo_contable_id JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id
WHERE a.estado = 'APROBADO';

-- Indicadores calculados al pedirlos: morosidad y cobertura desde los cortes de cartera, liquidez desde los saldos contables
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

-- Vencimiento de cada obligacion periodica por periodo contable y si ya se cumplio con una emision enviada o aceptada
CREATE VIEW v_rep_vencimiento AS
SELECT o.obligacion_id, o.codigo, p.periodo_contable_id, printf('%04d-%02d', e.anio, p.mes) AS periodo,
       date(printf('%04d-%02d-01', e.anio, p.mes), '+1 month', '+' || (COALESCE(o.dia_limite, 1) - 1) || ' days') AS fecha_limite,
       CASE WHEN EXISTS (SELECT 1 FROM rep_reporte_emitido r WHERE r.obligacion_id = o.obligacion_id AND r.periodo_contable_id = p.periodo_contable_id
                         AND r.estado IN ('ENVIADO', 'ACEPTADO')) THEN 'CUMPLIDO'
            WHEN fo.fecha_negocio > date(printf('%04d-%02d-01', e.anio, p.mes), '+1 month', '+' || (COALESCE(o.dia_limite, 1) - 1) || ' days') THEN 'VENCIDO'
            ELSE 'PENDIENTE' END AS estado
FROM rep_obligacion_reporte o CROSS JOIN con_periodo_contable p JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id JOIN reg_fecha_operativa fo ON fo.estado IN ('ABIERTA', 'EN_CIERRE')
WHERE o.periodicidad = 'MENSUAL' OR (o.periodicidad = 'TRIMESTRAL' AND p.mes IN (3, 6, 9, 12)) OR (o.periodicidad = 'ANUAL' AND p.mes = 12);

-- Saldo de cada cuenta de ahorro al cierre de cada dia con movimientos, ordenado por secuencia_movimiento monotona
CREATE VIEW v_aho_saldo_diario AS
SELECT cuenta_ahorro_id, fecha, saldo FROM (
  SELECT m.cuenta_ahorro_id, m.fecha_valor AS fecha,
         sum(CASE WHEN m.naturaleza = 'C' THEN m.valor ELSE -m.valor END) OVER (PARTITION BY m.cuenta_ahorro_id ORDER BY m.fecha_valor, m.secuencia_movimiento) AS saldo,
         row_number() OVER (PARTITION BY m.cuenta_ahorro_id, m.fecha_valor ORDER BY m.secuencia_movimiento DESC) AS ultimo
  FROM aho_movimiento_ahorro m) WHERE ultimo = 1;

-- Conciliacion de saldos de ahorro contra movimientos netos: devuelve cero filas en estado consistente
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

-- Valor vigente de cada parametro normativo
CREATE VIEW v_reg_parametro_vigente AS
SELECT p.* FROM reg_parametro_normativo p
JOIN reg_fecha_operativa fo ON fo.estado IN ('ABIERTA', 'EN_CIERRE')
WHERE p.vigente_desde <= fo.fecha_negocio AND (p.vigente_hasta IS NULL OR p.vigente_hasta >= fo.fecha_negocio);

-- Tope del RESU de cada cuenta de ahorro (DEC-42; JPRF Art. 316 num. 6; Ley de Lavado Art. 58): saldo actual y creditos a favor del socio
-- en la ventana vigente (DIAS_ACUMULADO_UMBRAL dias hasta hoy; los debitos no suman) frente a UMBRAL_RESU, con la comparacion de TOPE_RESU_INCLUSIVO. El servicio suma la operacion nueva.
CREATE VIEW v_pla_tope_resu AS
WITH par AS (SELECT (SELECT valor FROM v_reg_parametro_vigente WHERE codigo = 'UMBRAL_RESU') AS umbral,
                    (SELECT valor FROM v_reg_parametro_vigente WHERE codigo = 'DIAS_ACUMULADO_UMBRAL') AS dias,
                    (SELECT valor FROM v_reg_parametro_vigente WHERE codigo = 'TOPE_RESU_INCLUSIVO') AS inclusivo,
                    (SELECT fecha_negocio FROM reg_fecha_operativa WHERE estado IN ('ABIERTA', 'EN_CIERRE') LIMIT 1) AS fecha_op),
c AS (SELECT a.cuenta_ahorro_id, a.socio_id,
             COALESCE((SELECT sum(CASE WHEN m.naturaleza = 'C' THEN m.valor ELSE -m.valor END) FROM aho_movimiento_ahorro m WHERE m.cuenta_ahorro_id = a.cuenta_ahorro_id), 0) AS saldo,
             COALESCE((SELECT sum(m.valor) FROM aho_movimiento_ahorro m, par WHERE m.cuenta_ahorro_id = a.cuenta_ahorro_id AND m.naturaleza = 'C'
                        AND m.fecha_valor > date(par.fecha_op, '-' || par.dias || ' days')), 0) AS creditos_ventana
      FROM aho_cuenta_ahorro a)
SELECT c.cuenta_ahorro_id, c.socio_id, c.saldo, c.creditos_ventana, par.umbral, par.dias, par.inclusivo,
       CASE WHEN par.inclusivo = 1 THEN (c.saldo >= par.umbral OR c.creditos_ventana >= par.umbral)
            ELSE (c.saldo > par.umbral OR c.creditos_ventana > par.umbral) END AS alcanza_tope
FROM c, par;

-- Verificacion de la cadena de la bitacora: filas cuyo hash_anterior no coincide con el evento previo o cuyo hash_actual no coincide con el contenido
CREATE VIEW v_aud_cadena_rota AS
SELECT b.evento_id FROM aud_bitacora_auditoria b
WHERE b.hash_anterior IS NOT (SELECT p.hash_actual FROM aud_bitacora_auditoria p WHERE p.evento_id < b.evento_id ORDER BY p.evento_id DESC LIMIT 1)
   OR sha256(COALESCE(b.hash_anterior, '') || '|' || b.fecha_hora_utc || '|' || b.tabla || '|' || b.registro_id || '|' || b.accion || '|' || COALESCE(b.valor_anterior, '') || '|' || COALESCE(b.valor_nuevo, '')) IS NOT b.hash_actual;

-- Cuadre del D01 contra la cuenta 2101 del balance para un corte
CREATE VIEW v_rep_cuadre_d01 AS
SELECT cc.fecha_corte, cc.periodo_contable_id, sum(cc.saldo_final) AS suma_d01,
       (SELECT sum(sc.saldo_final) FROM con_saldo_contable sc JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = sc.cuenta_contable_id
        JOIN v_con_cuenta_ancestro h ON h.cuenta_contable_id = sc.cuenta_contable_id
        WHERE pc.movimiento = 1 AND h.codigo_cuc_ancestro = '2101' AND sc.periodo_contable_id = cc.periodo_contable_id) AS cuenta_2101
FROM aho_corte_cuenta_ahorro cc WHERE cc.estado_cuenta <> 'CANCELADA' GROUP BY cc.fecha_corte, cc.periodo_contable_id;

-- Totales del rol de pagos: ingresos, descuentos, neto a pagar y costo patronal
CREATE VIEW v_con_rol_pagos_totales AS
SELECT r.rol_pagos_id, r.periodo, r.estado, d.empleado_id,
       sum(CASE WHEN c.tipo = 'INGRESO' THEN d.valor ELSE 0 END) AS ingresos,
       sum(CASE WHEN c.tipo = 'DESCUENTO' THEN d.valor ELSE 0 END) AS descuentos,
       sum(CASE WHEN c.tipo = 'INGRESO' THEN d.valor WHEN c.tipo = 'DESCUENTO' THEN -d.valor ELSE 0 END) AS neto_a_pagar,
       sum(CASE WHEN c.tipo IN ('APORTE_PATRONAL', 'PROVISION') THEN d.valor ELSE 0 END) AS costo_patronal
FROM con_rol_pagos r JOIN con_rol_pagos_detalle d ON d.rol_pagos_id = r.rol_pagos_id JOIN con_concepto_nomina c ON c.concepto_nomina_id = d.concepto_nomina_id
GROUP BY r.rol_pagos_id, r.periodo, r.estado, d.empleado_id;

-- Arqueos con diferencia aun no regularizada con asiento contable aprobado
CREATE VIEW v_tes_arqueo_pendiente AS
SELECT a.* FROM tes_arqueo_caja a
WHERE a.resultado <> 'CUADRA'
  AND (a.asiento_id IS NULL OR NOT EXISTS (SELECT 1 FROM con_asiento_contable c WHERE c.asiento_id = a.asiento_id AND c.estado = 'APROBADO'));

-- Cobertura de provisiones de cartera por segmento y categoria (anexo del Oficio SEPS-SGD-IGT-2021-26914-OFC)
CREATE VIEW v_cre_cobertura_cartera AS
SELECT cc.fecha_corte, pc.segmento_id, cc.categoria, count(*) AS operaciones, sum(cc.saldo_total) AS saldo,
       sum(cc.provision_requerida) AS provision_requerida, sum(cc.provision_constituida) AS provision_constituida,
       sum(cc.provision_constituida) - sum(cc.provision_requerida) AS diferencia,
       CASE WHEN sum(cc.provision_requerida) > 0 THEN round(100.0 * sum(cc.provision_constituida) / sum(cc.provision_requerida), 2) END AS pct_cumplimiento
FROM cre_corte_credito cc JOIN cre_credito c ON c.credito_id = cc.credito_id JOIN cre_producto_credito pc ON pc.producto_id = c.producto_id
WHERE cc.forma_cancelacion IS NULL
GROUP BY cc.fecha_corte, pc.segmento_id, cc.categoria;

-- Cobertura de provisiones de los demas activos de riesgo por tipo y categoria
CREATE VIEW v_cre_cobertura_otros_activos AS
SELECT fecha_corte, tipo_activo, categoria, sum(saldo) AS saldo, sum(provision_requerida) AS provision_requerida,
       sum(provision_constituida) AS provision_constituida, sum(provision_constituida) - sum(provision_requerida) AS diferencia
FROM cre_calificacion_activo GROUP BY fecha_corte, tipo_activo, categoria;

-- Activos con mas de DIAS_ALERTA_CASTIGO dias de mora sin castigar: deben estar provisionados al 100 % y castigarse
CREATE VIEW v_cre_alerta_castigo AS
SELECT 'CARTERA' AS tipo_activo, cc.credito_id AS registro_id, cc.fecha_corte, cc.dias_mora, cc.saldo_total AS saldo, cc.provision_constituida
FROM cre_corte_credito cc
WHERE cc.dias_mora > (SELECT p.valor FROM reg_parametro_normativo p WHERE p.codigo = 'DIAS_ALERTA_CASTIGO'
       AND p.vigente_desde <= cc.fecha_corte AND (p.vigente_hasta IS NULL OR p.vigente_hasta >= cc.fecha_corte))
  AND cc.valor_castigado = 0 AND cc.forma_cancelacion IS NULL
UNION ALL
SELECT ca.tipo_activo, ca.calificacion_activo_id, ca.fecha_corte, ca.dias_mora, ca.saldo, ca.provision_constituida
FROM cre_calificacion_activo ca
WHERE ca.dias_mora > (SELECT p.valor FROM reg_parametro_normativo p WHERE p.codigo = 'DIAS_ALERTA_CASTIGO'
       AND p.vigente_desde <= ca.fecha_corte AND (p.vigente_hasta IS NULL OR p.vigente_hasta >= ca.fecha_corte))
  AND ca.tipo_activo IN ('CUENTA_POR_COBRAR', 'OTRO_ACTIVO');

-- Conciliacion de capital patrimonial de aportaciones contra su libro auxiliar de movimientos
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

-- Conciliacion de saldo disponible de fondos institucionales contra su libro auxiliar de movimientos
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
