-- Modelo fisico SQLite · Caja de ahorro / caja comunal · generado desde el diccionario de datos v1.7
-- Consultas de los cuatro reportes contables basicos (CU-D10.7). Se piden siempre AL CORTE ELEGIDO y no se guardan.
-- Parametros con nombre: :corte (fecha AAAA-MM-DD), :nivel (nivel de detalle 1..9, o NULL para todos), :desde (inicio del mayor),
-- :cuenta (cuenta_contable_id o NULL para todas). Balance general, estado de resultados, comprobacion y mayor leen v_con_movimiento_cuenta (asientos APROBADO con fecha <= corte). [FLUJO_EFECTIVO] lee v_con_flujo_efectivo a granularidad de periodo contable completo.
-- Convencion: el saldo sigue la naturaleza de la cuenta (D: debe - haber, A: haber - debe). Una cuenta de grupo suma las cuentas de
-- movimiento que cuelgan de ella por la jerarquia (v_con_cuenta_ancestro), asi que sirve con codigos del CUC (1101) o con puntos (1.1.01.).
-- Grupos del Catalogo Unico de Cuentas: 1 activo, 2 pasivo, 3 patrimonio, 4 gastos, 5 ingresos, 6 contingentes, 7 de orden.

-- [BALANCE_GENERAL] Situacion financiera al corte: grupos 1, 2 y 3 hasta el nivel pedido.
SELECT pc.codigo, pc.nombre, pc.nivel, pc.naturaleza,
       COALESCE(sum(CASE WHEN pc.naturaleza = 'D' THEN m.debe - m.haber ELSE m.haber - m.debe END), 0) AS saldo
FROM con_plan_cuenta pc
LEFT JOIN v_con_cuenta_ancestro h ON h.ancestro_id = pc.cuenta_contable_id
LEFT JOIN v_con_movimiento_cuenta m ON m.cuenta_contable_id = h.cuenta_contable_id AND m.fecha <= :corte
WHERE substr(pc.codigo, 1, 1) IN ('1', '2', '3') AND (:nivel IS NULL OR pc.nivel <= :nivel)
GROUP BY pc.cuenta_contable_id
ORDER BY pc.codigo;
-- [BALANCE_GENERAL · resultado] Resultado del ejercicio pendiente de cierre (grupos 4 y 5 incluyendo asientos CIERRE hasta :corte).
-- Antes del asiento de cierre refleja ingresos menos gastos; tras el cierre queda en 0 porque el resultado ya consta en patrimonio (grupo 3), manteniendo activo = pasivo + patrimonio + resultado sin doble conteo.
SELECT COALESCE(sum(m.haber - m.debe), 0) AS resultado_del_ejercicio
FROM v_con_movimiento_cuenta m
WHERE m.grupo IN ('4', '5') AND m.fecha <= :corte;

-- [ESTADO_RESULTADOS] Del primer dia del ejercicio del corte al corte, grupos 4 y 5 hasta el nivel pedido, sin el asiento de cierre.
SELECT pc.codigo, pc.nombre, pc.nivel, pc.naturaleza,
       COALESCE(sum(CASE WHEN pc.naturaleza = 'D' THEN m.debe - m.haber ELSE m.haber - m.debe END), 0) AS saldo
FROM con_plan_cuenta pc
LEFT JOIN v_con_cuenta_ancestro h ON h.ancestro_id = pc.cuenta_contable_id
LEFT JOIN v_con_movimiento_cuenta m ON m.cuenta_contable_id = h.cuenta_contable_id AND m.tipo_asiento <> 'CIERRE'
     AND m.fecha BETWEEN substr(:corte, 1, 4) || '-01-01' AND :corte
WHERE substr(pc.codigo, 1, 1) IN ('4', '5') AND (:nivel IS NULL OR pc.nivel <= :nivel)
GROUP BY pc.cuenta_contable_id
ORDER BY pc.codigo;
-- [ESTADO_RESULTADOS · resultado] Excedente (positivo) o perdida (negativo) = ingresos - gastos.
SELECT COALESCE(sum(m.haber - m.debe), 0) AS resultado
FROM v_con_movimiento_cuenta m
WHERE m.grupo IN ('4', '5') AND m.tipo_asiento <> 'CIERRE' AND m.fecha BETWEEN substr(:corte, 1, 4) || '-01-01' AND :corte;

-- [BALANCE_COMPROBACION] Sumas y saldos acumulados al corte. Sin nivel: cuentas de movimiento. Con nivel: las cuentas de ese nivel
-- y las de movimiento de niveles menores, de modo que cada linea de asiento cuenta una sola vez. Solo cuentas con actividad.
-- Los totales deben cuadrar: sum(suma_debe) = sum(suma_haber) y sum(saldo_deudor) = sum(saldo_acreedor).
SELECT pc.codigo, pc.nombre, pc.nivel, sum(m.debe) AS suma_debe, sum(m.haber) AS suma_haber,
       CASE WHEN sum(m.debe) > sum(m.haber) THEN sum(m.debe) - sum(m.haber) ELSE 0 END AS saldo_deudor,
       CASE WHEN sum(m.haber) > sum(m.debe) THEN sum(m.haber) - sum(m.debe) ELSE 0 END AS saldo_acreedor
FROM con_plan_cuenta pc
JOIN v_con_cuenta_ancestro h ON h.ancestro_id = pc.cuenta_contable_id
JOIN v_con_movimiento_cuenta m ON m.cuenta_contable_id = h.cuenta_contable_id AND m.fecha <= :corte
WHERE (:nivel IS NULL AND pc.movimiento = 1) OR (pc.nivel = :nivel) OR (pc.movimiento = 1 AND pc.nivel < :nivel)
GROUP BY pc.cuenta_contable_id
ORDER BY pc.codigo;

-- [MAYOR_GENERAL · saldo inicial] Saldo de cada cuenta de movimiento justo antes de :desde (cuentas 4 y 5 aisladas al ejercicio de :desde sin asientos CIERRE).
SELECT m.cuenta AS codigo, m.nombre_cuenta AS nombre, sum(m.efecto) AS saldo_inicial
FROM v_con_movimiento_cuenta m
WHERE m.fecha < :desde
  AND (m.grupo NOT IN ('4', '5') OR (substr(m.fecha, 1, 4) = substr(:desde, 1, 4) AND m.tipo_asiento <> 'CIERRE'))
  AND (:cuenta IS NULL OR EXISTS (SELECT 1 FROM v_con_cuenta_ancestro h WHERE h.cuenta_contable_id = m.cuenta_contable_id AND h.ancestro_id = :cuenta))
GROUP BY m.cuenta_contable_id
ORDER BY m.cuenta;
-- [MAYOR_GENERAL · movimientos] Movimientos entre :desde y el corte con saldo corrido que arranca del saldo inicial (cuentas 4 y 5 excluyen CIERRE de ejercicios previos).
SELECT m.cuenta AS codigo, m.nombre_cuenta AS nombre, m.fecha, m.numero, m.glosa, m.debe, m.haber,
       COALESCE((SELECT sum(i.efecto) FROM v_con_movimiento_cuenta i
                 WHERE i.cuenta_contable_id = m.cuenta_contable_id
                   AND i.fecha < :desde
                   AND (i.grupo NOT IN ('4', '5') OR (substr(i.fecha, 1, 4) = substr(:desde, 1, 4) AND i.tipo_asiento <> 'CIERRE'))), 0)
         + sum(m.efecto) OVER (PARTITION BY m.cuenta_contable_id ORDER BY m.fecha, m.numero, m.detalle_id) AS saldo
FROM v_con_movimiento_cuenta m
WHERE m.fecha BETWEEN :desde AND :corte
  AND (m.grupo NOT IN ('4', '5') OR m.tipo_asiento <> 'CIERRE')
  AND (:cuenta IS NULL OR EXISTS (SELECT 1 FROM v_con_cuenta_ancestro h WHERE h.cuenta_contable_id = m.cuenta_contable_id AND h.ancestro_id = :cuenta))
ORDER BY m.cuenta, m.fecha, m.numero, m.detalle_id;

-- [FLUJO_EFECTIVO] Variacion monetaria a granularidad de periodo contable completo desde v_con_flujo_efectivo hasta el periodo de :corte por actividad (NIC 7), depurando depreciacion, provision y cierre.
SELECT f.actividad, f.cuenta, f.nombre_cuenta, f.saldo_inicial, f.saldo_final, f.variacion
FROM v_con_flujo_efectivo f
WHERE f.fecha_corte = (
  SELECT max(date(printf('%04d-%02d-01', e.anio, p.mes), '+1 month', '-1 day'))
  FROM con_periodo_contable p
  JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id
  WHERE date(printf('%04d-%02d-01', e.anio, p.mes), '+1 month', '-1 day') <= date(:corte, 'start of month', '+1 month', '-1 day')
)
ORDER BY f.actividad, f.cuenta;

-- [PRELIMINAR] El reporte es preliminar si el periodo del corte no esta cerrado (se imprime con la marca "PRELIMINAR").
SELECT COALESCE((SELECT p.estado = 'ABIERTO' FROM con_periodo_contable p JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id
                 WHERE e.anio = CAST(substr(:corte, 1, 4) AS INTEGER) AND p.mes = CAST(substr(:corte, 6, 2) AS INTEGER)), 1) AS preliminar;
