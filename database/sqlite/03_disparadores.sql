-- Modelo fisico SQLite · Caja de ahorro / caja comunal · generado desde el diccionario de datos v1.7

-- ===== Clase I · Integridad generica generada desde clase_i.json =====

CREATE TRIGGER trg_cmp_producto_financiero__no_delete BEFORE DELETE ON cmp_producto_financiero
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cmp_producto_financiero: registro no eliminable (V)'); END;

CREATE TRIGGER trg_cmp_archivo_digital__no_delete BEFORE DELETE ON cmp_archivo_digital
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cmp_archivo_digital: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cmp_catalogo_externo__no_delete BEFORE DELETE ON cmp_catalogo_externo
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cmp_catalogo_externo: registro no eliminable (V)'); END;

CREATE TRIGGER trg_cmp_valor_catalogo__no_delete BEFORE DELETE ON cmp_valor_catalogo
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cmp_valor_catalogo: registro no eliminable (V)'); END;

CREATE TRIGGER trg_cmp_homologacion_codigo__no_delete BEFORE DELETE ON cmp_homologacion_codigo
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cmp_homologacion_codigo: registro no eliminable (V)'); END;

CREATE TRIGGER trg_reg_provincia__no_delete BEFORE DELETE ON reg_provincia
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: reg_provincia: registro no eliminable (V)'); END;

CREATE TRIGGER trg_reg_canton__no_delete BEFORE DELETE ON reg_canton
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: reg_canton: registro no eliminable (V)'); END;

CREATE TRIGGER trg_reg_parroquia__no_delete BEFORE DELETE ON reg_parroquia
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: reg_parroquia: registro no eliminable (V)'); END;

CREATE TRIGGER trg_reg_grupo_caja__no_delete BEFORE DELETE ON reg_grupo_caja
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: reg_grupo_caja: registro no eliminable (V)'); END;

CREATE TRIGGER trg_reg_historial_grupo__no_delete BEFORE DELETE ON reg_historial_grupo
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: reg_historial_grupo: registro no eliminable (C)'); END;

CREATE TRIGGER trg_reg_requisito_cargo__no_delete BEFORE DELETE ON reg_requisito_cargo
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: reg_requisito_cargo: registro no eliminable (V)'); END;

CREATE TRIGGER trg_reg_ente_regulador__no_delete BEFORE DELETE ON reg_ente_regulador
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: reg_ente_regulador: registro no eliminable (V)'); END;

CREATE TRIGGER trg_reg_jerarquia_normativa__no_delete BEFORE DELETE ON reg_jerarquia_normativa
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: reg_jerarquia_normativa: registro no eliminable (V)'); END;

CREATE TRIGGER trg_reg_conflicto_normativo__no_delete BEFORE DELETE ON reg_conflicto_normativo
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: reg_conflicto_normativo: registro no eliminable (I)'); END;

CREATE TRIGGER trg_reg_validacion_jerarquica__no_delete BEFORE DELETE ON reg_validacion_jerarquica
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: reg_validacion_jerarquica: registro no eliminable (I)'); END;

CREATE TRIGGER trg_reg_norma__no_delete BEFORE DELETE ON reg_norma
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: reg_norma: registro no eliminable (V)'); END;

CREATE TRIGGER trg_reg_articulo_norma__no_delete BEFORE DELETE ON reg_articulo_norma
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: reg_articulo_norma: registro no eliminable (V)'); END;

CREATE TRIGGER trg_reg_parametro_normativo__no_delete BEFORE DELETE ON reg_parametro_normativo
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: reg_parametro_normativo: registro no eliminable (V)'); END;

CREATE TRIGGER trg_reg_regla_cumplimiento__no_delete BEFORE DELETE ON reg_regla_cumplimiento
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: reg_regla_cumplimiento: registro no eliminable (V)'); END;

CREATE TRIGGER trg_reg_evaluacion_cumplimiento__no_delete BEFORE DELETE ON reg_evaluacion_cumplimiento
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: reg_evaluacion_cumplimiento: registro no eliminable (I)'); END;

CREATE TRIGGER trg_gob_verificacion_requisito__no_delete BEFORE DELETE ON gob_verificacion_requisito
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: gob_verificacion_requisito: registro no eliminable (I)'); END;

CREATE TRIGGER trg_gob_sesion__no_delete BEFORE DELETE ON gob_sesion
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: gob_sesion: registro no eliminable (I)'); END;

CREATE TRIGGER trg_gob_resolucion_organo__no_delete BEFORE DELETE ON gob_resolucion_organo
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: gob_resolucion_organo: registro no eliminable (I)'); END;

CREATE TRIGGER trg_per_persona_direccion__no_delete BEFORE DELETE ON per_persona_direccion
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: per_persona_direccion: registro no eliminable (V)'); END;

CREATE TRIGGER trg_per_tipo_relacion__no_delete BEFORE DELETE ON per_tipo_relacion
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: per_tipo_relacion: registro no eliminable (V)'); END;

CREATE TRIGGER trg_per_persona_relacion__no_delete BEFORE DELETE ON per_persona_relacion
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: per_persona_relacion: registro no eliminable (V)'); END;

CREATE TRIGGER trg_per_consentimiento_datos__no_delete BEFORE DELETE ON per_consentimiento_datos
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: per_consentimiento_datos: registro no eliminable (I)'); END;

CREATE TRIGGER trg_per_verificacion_vinculo__no_delete BEFORE DELETE ON per_verificacion_vinculo
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: per_verificacion_vinculo: registro no eliminable (I)'); END;

CREATE TRIGGER trg_per_socio_estado_hist__no_delete BEFORE DELETE ON per_socio_estado_hist
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: per_socio_estado_hist: registro no eliminable (I)'); END;

CREATE TRIGGER trg_per_concepto_cargo__no_delete BEFORE DELETE ON per_concepto_cargo
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: per_concepto_cargo: registro no eliminable (V)'); END;

CREATE TRIGGER trg_per_cargo_socio__no_delete BEFORE DELETE ON per_cargo_socio
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: per_cargo_socio: registro no eliminable (I)'); END;

CREATE TRIGGER trg_per_liquidacion_haberes__no_delete BEFORE DELETE ON per_liquidacion_haberes
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: per_liquidacion_haberes: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aho_version_producto__no_delete BEFORE DELETE ON aho_version_producto
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aho_version_producto: registro no eliminable (V)'); END;

CREATE TRIGGER trg_aho_tasa_ahorro__no_delete BEFORE DELETE ON aho_tasa_ahorro
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aho_tasa_ahorro: registro no eliminable (V)'); END;

CREATE TRIGGER trg_aho_movimiento_ahorro__no_delete BEFORE DELETE ON aho_movimiento_ahorro
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aho_movimiento_ahorro: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aho_interes_ahorro_diario__no_delete BEFORE DELETE ON aho_interes_ahorro_diario
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aho_interes_ahorro_diario: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aho_capitalizacion_ahorro__no_delete BEFORE DELETE ON aho_capitalizacion_ahorro
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aho_capitalizacion_ahorro: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aho_corte_cuenta_ahorro__no_delete BEFORE DELETE ON aho_corte_cuenta_ahorro
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aho_corte_cuenta_ahorro: registro no eliminable (C)'); END;

CREATE TRIGGER trg_cre_segmento_credito__no_delete BEFORE DELETE ON cre_segmento_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_segmento_credito: registro no eliminable (V)'); END;

CREATE TRIGGER trg_cre_tasa_maxima__no_delete BEFORE DELETE ON cre_tasa_maxima
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_tasa_maxima: registro no eliminable (V)'); END;

CREATE TRIGGER trg_cre_producto_credito__no_delete BEFORE DELETE ON cre_producto_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_producto_credito: registro no eliminable (V)'); END;

CREATE TRIGGER trg_cre_canal_pago__no_delete BEFORE DELETE ON cre_canal_pago
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_canal_pago: registro no eliminable (V)'); END;

CREATE TRIGGER trg_cre_orden_imputacion__no_delete BEFORE DELETE ON cre_orden_imputacion
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_orden_imputacion: registro no eliminable (V)'); END;

CREATE TRIGGER trg_cre_solicitud_credito__no_delete BEFORE DELETE ON cre_solicitud_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_solicitud_credito: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cre_credito__no_delete BEFORE DELETE ON cre_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_credito: operacion financiera no eliminable'); END;

CREATE TRIGGER trg_cre_titulo_credito__no_delete BEFORE DELETE ON cre_titulo_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_titulo_credito: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cre_cargo_credito__no_delete BEFORE DELETE ON cre_cargo_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_cargo_credito: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cre_gestion_cobranza__no_delete BEFORE DELETE ON cre_gestion_cobranza
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_gestion_cobranza: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cre_limite_exposicion__no_delete BEFORE DELETE ON cre_limite_exposicion
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_limite_exposicion: registro no eliminable (V)'); END;

CREATE TRIGGER trg_cre_criterio_tasa__no_delete BEFORE DELETE ON cre_criterio_tasa
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_criterio_tasa: registro no eliminable (V)'); END;

CREATE TRIGGER trg_cre_perfil_sujeto_credito__no_delete BEFORE DELETE ON cre_perfil_sujeto_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_perfil_sujeto_credito: registro no eliminable (V)'); END;

CREATE TRIGGER trg_cre_requisito_documental__no_delete BEFORE DELETE ON cre_requisito_documental
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_requisito_documental: registro no eliminable (V)'); END;

CREATE TRIGGER trg_cre_analisis_credito__no_delete BEFORE DELETE ON cre_analisis_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_analisis_credito: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cre_consulta_buro__no_delete BEFORE DELETE ON cre_consulta_buro
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_consulta_buro: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cre_nivel_aprobacion__no_delete BEFORE DELETE ON cre_nivel_aprobacion
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_nivel_aprobacion: registro no eliminable (V)'); END;

CREATE TRIGGER trg_cre_aprobacion_credito__no_delete BEFORE DELETE ON cre_aprobacion_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_aprobacion_credito: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cre_excepcion_credito__no_delete BEFORE DELETE ON cre_excepcion_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_excepcion_credito: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cre_documento_credito__no_delete BEFORE DELETE ON cre_documento_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_documento_credito: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cre_credito_garantia__no_delete BEFORE DELETE ON cre_credito_garantia
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_credito_garantia: registro no eliminable (V)'); END;

CREATE TRIGGER trg_cre_credito_origen__no_delete BEFORE DELETE ON cre_credito_origen
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_credito_origen: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cre_desembolso__no_delete BEFORE DELETE ON cre_desembolso
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_desembolso: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cre_medida_alivio__no_delete BEFORE DELETE ON cre_medida_alivio
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_medida_alivio: registro no eliminable (V)'); END;

CREATE TRIGGER trg_cre_medida_alivio_territorio__no_delete BEFORE DELETE ON cre_medida_alivio_territorio
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_medida_alivio_territorio: registro no eliminable (V)'); END;

CREATE TRIGGER trg_cre_credito_alivio__no_delete BEFORE DELETE ON cre_credito_alivio
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_credito_alivio: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cre_cancelacion_anticipada__no_delete BEFORE DELETE ON cre_cancelacion_anticipada
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_cancelacion_anticipada: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cre_revision_cartera__no_delete BEFORE DELETE ON cre_revision_cartera
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_revision_cartera: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cre_revision_expediente__no_delete BEFORE DELETE ON cre_revision_expediente
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_revision_expediente: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cre_dacion_pago__no_delete BEFORE DELETE ON cre_dacion_pago
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_dacion_pago: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cre_remate_garantia__no_delete BEFORE DELETE ON cre_remate_garantia
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_remate_garantia: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cre_castigo_credito__no_delete BEFORE DELETE ON cre_castigo_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_castigo_credito: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cre_pago_credito__no_delete BEFORE DELETE ON cre_pago_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_pago_credito: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cre_pago_detalle__no_delete BEFORE DELETE ON cre_pago_detalle
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_pago_detalle: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cre_pago_fuente__no_delete BEFORE DELETE ON cre_pago_fuente
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_pago_fuente: registro no eliminable (I)'); END;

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

CREATE TRIGGER trg_cre_matriz_calificacion__no_delete BEFORE DELETE ON cre_matriz_calificacion
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_matriz_calificacion: registro no eliminable (V)'); END;

CREATE TRIGGER trg_cre_politica_provision__no_delete BEFORE DELETE ON cre_politica_provision
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_politica_provision: registro no eliminable (V)'); END;

CREATE TRIGGER trg_cre_corte_credito__no_delete BEFORE DELETE ON cre_corte_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_corte_credito: registro no eliminable (C)'); END;

CREATE TRIGGER trg_cre_calificacion_activo__no_delete BEFORE DELETE ON cre_calificacion_activo
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_calificacion_activo: registro no eliminable (C)'); END;

CREATE TRIGGER trg_cre_informe_calificacion__no_delete BEFORE DELETE ON cre_informe_calificacion
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_informe_calificacion: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cre_informe_calificacion_linea__no_delete BEFORE DELETE ON cre_informe_calificacion_linea
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: cre_informe_calificacion_linea: registro no eliminable (I)'); END;

CREATE TRIGGER trg_tes_tipo_transaccion__no_delete BEFORE DELETE ON tes_tipo_transaccion
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: tes_tipo_transaccion: registro no eliminable (V)'); END;

CREATE TRIGGER trg_tes_transaccion__no_delete BEFORE DELETE ON tes_transaccion
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: tes_transaccion: registro no eliminable (I)'); END;

CREATE TRIGGER trg_tes_turno_caja__no_delete BEFORE DELETE ON tes_turno_caja
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: tes_turno_caja: registro no eliminable (I)'); END;

CREATE TRIGGER trg_tes_arqueo_caja__no_delete BEFORE DELETE ON tes_arqueo_caja
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: tes_arqueo_caja: registro no eliminable (I)'); END;

CREATE TRIGGER trg_tes_arqueo_detalle__no_delete BEFORE DELETE ON tes_arqueo_detalle
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: tes_arqueo_detalle: registro no eliminable (I)'); END;

CREATE TRIGGER trg_tes_movimiento_bancario__no_delete BEFORE DELETE ON tes_movimiento_bancario
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: tes_movimiento_bancario: registro no eliminable (I)'); END;

CREATE TRIGGER trg_tes_conciliacion_bancaria__no_delete BEFORE DELETE ON tes_conciliacion_bancaria
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: tes_conciliacion_bancaria: registro no eliminable (I)'); END;

CREATE TRIGGER trg_tes_depreciacion__no_delete BEFORE DELETE ON tes_depreciacion
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: tes_depreciacion: registro no eliminable (I)'); END;

CREATE TRIGGER trg_con_plan_cuenta__no_delete BEFORE DELETE ON con_plan_cuenta
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: con_plan_cuenta: registro no eliminable (V)'); END;

CREATE TRIGGER trg_con_asiento_contable__no_delete BEFORE DELETE ON con_asiento_contable
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: con_asiento_contable: registro no eliminable (I)'); END;

CREATE TRIGGER trg_con_asiento_detalle__no_delete BEFORE DELETE ON con_asiento_detalle
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: con_asiento_detalle: registro no eliminable (I)'); END;

CREATE TRIGGER trg_con_matriz_contable__no_delete BEFORE DELETE ON con_matriz_contable
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: con_matriz_contable: registro no eliminable (V)'); END;

CREATE TRIGGER trg_con_saldo_contable__no_delete BEFORE DELETE ON con_saldo_contable
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: con_saldo_contable: registro no eliminable (C)'); END;

CREATE TRIGGER trg_con_cierre_ejercicio__no_delete BEFORE DELETE ON con_cierre_ejercicio
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: con_cierre_ejercicio: registro no eliminable (I)'); END;

CREATE TRIGGER trg_con_reserva_legal__no_delete BEFORE DELETE ON con_reserva_legal
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: con_reserva_legal: registro no eliminable (I)'); END;

CREATE TRIGGER trg_con_distribucion_excedente__no_delete BEFORE DELETE ON con_distribucion_excedente
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: con_distribucion_excedente: registro no eliminable (I)'); END;

CREATE TRIGGER trg_con_excedente_socio__no_delete BEFORE DELETE ON con_excedente_socio
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: con_excedente_socio: registro no eliminable (I)'); END;

CREATE TRIGGER trg_con_presupuesto__no_delete BEFORE DELETE ON con_presupuesto
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: con_presupuesto: registro no eliminable (V)'); END;

CREATE TRIGGER trg_con_concepto_nomina__no_delete BEFORE DELETE ON con_concepto_nomina
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: con_concepto_nomina: registro no eliminable (V)'); END;

CREATE TRIGGER trg_con_rol_pagos__no_delete BEFORE DELETE ON con_rol_pagos
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: con_rol_pagos: registro no eliminable (I)'); END;

CREATE TRIGGER trg_con_rol_pagos_detalle__no_delete BEFORE DELETE ON con_rol_pagos_detalle
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: con_rol_pagos_detalle: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aud_incidente_seguridad__no_delete BEFORE DELETE ON aud_incidente_seguridad
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aud_incidente_seguridad: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aud_evidencia_incidente__no_delete BEFORE DELETE ON aud_evidencia_incidente
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aud_evidencia_incidente: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aud_solicitud_derecho_datos__no_delete BEFORE DELETE ON aud_solicitud_derecho_datos
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aud_solicitud_derecho_datos: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aud_verificacion_independiente_pla__no_delete BEFORE DELETE ON aud_verificacion_independiente_pla
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aud_verificacion_independiente_pla: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aud_rol__no_delete BEFORE DELETE ON aud_rol
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aud_rol: registro no eliminable (V)'); END;

CREATE TRIGGER trg_aud_usuario_rol__no_delete BEFORE DELETE ON aud_usuario_rol
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aud_usuario_rol: registro no eliminable (V)'); END;

CREATE TRIGGER trg_aud_rol_permiso__no_delete BEFORE DELETE ON aud_rol_permiso
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aud_rol_permiso: registro no eliminable (V)'); END;

CREATE TRIGGER trg_aud_incompatibilidad_rol__no_delete BEFORE DELETE ON aud_incompatibilidad_rol
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aud_incompatibilidad_rol: registro no eliminable (V)'); END;

CREATE TRIGGER trg_aud_sesion_usuario__no_delete BEFORE DELETE ON aud_sesion_usuario
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aud_sesion_usuario: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aud_bitacora_auditoria__no_delete BEFORE DELETE ON aud_bitacora_auditoria
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aud_bitacora_auditoria: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aud_sello_bitacora__no_delete BEFORE DELETE ON aud_sello_bitacora
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aud_sello_bitacora: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aud_log_acceso_dato__no_delete BEFORE DELETE ON aud_log_acceso_dato
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aud_log_acceso_dato: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aud_solicitud_aprobacion__no_delete BEFORE DELETE ON aud_solicitud_aprobacion
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aud_solicitud_aprobacion: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aud_plan_trabajo_control__no_delete BEFORE DELETE ON aud_plan_trabajo_control
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aud_plan_trabajo_control: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aud_auditoria__no_delete BEFORE DELETE ON aud_auditoria
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aud_auditoria: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aud_hallazgo__no_delete BEFORE DELETE ON aud_hallazgo
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aud_hallazgo: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aud_seguimiento__no_delete BEFORE DELETE ON aud_seguimiento
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aud_seguimiento: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aud_evidencia__no_delete BEFORE DELETE ON aud_evidencia
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aud_evidencia: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aud_politica_retencion__no_delete BEFORE DELETE ON aud_politica_retencion
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aud_politica_retencion: registro no eliminable (V)'); END;

CREATE TRIGGER trg_pla_evaluacion_riesgo_producto__no_delete BEFORE DELETE ON pla_evaluacion_riesgo_producto
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: pla_evaluacion_riesgo_producto: registro no eliminable (I)'); END;

CREATE TRIGGER trg_pla_retencion_fondos__no_delete BEFORE DELETE ON pla_retencion_fondos
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: pla_retencion_fondos: registro no eliminable (I)'); END;

CREATE TRIGGER trg_pla_datos_transferencia__no_delete BEFORE DELETE ON pla_datos_transferencia
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: pla_datos_transferencia: registro no eliminable (I)'); END;

CREATE TRIGGER trg_pla_formulario_conozca__no_delete BEFORE DELETE ON pla_formulario_conozca
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: pla_formulario_conozca: registro no eliminable (I)'); END;

CREATE TRIGGER trg_pla_declaracion_pep__no_delete BEFORE DELETE ON pla_declaracion_pep
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: pla_declaracion_pep: registro no eliminable (V)'); END;

CREATE TRIGGER trg_pla_lista_control__no_delete BEFORE DELETE ON pla_lista_control
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: pla_lista_control: registro no eliminable (V)'); END;

CREATE TRIGGER trg_pla_consulta_lista__no_delete BEFORE DELETE ON pla_consulta_lista
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: pla_consulta_lista: registro no eliminable (I)'); END;

CREATE TRIGGER trg_pla_factor_riesgo__no_delete BEFORE DELETE ON pla_factor_riesgo
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: pla_factor_riesgo: registro no eliminable (V)'); END;

CREATE TRIGGER trg_pla_perfil_riesgo__no_delete BEFORE DELETE ON pla_perfil_riesgo
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: pla_perfil_riesgo: registro no eliminable (C)'); END;

CREATE TRIGGER trg_pla_perfil_riesgo_detalle__no_delete BEFORE DELETE ON pla_perfil_riesgo_detalle
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: pla_perfil_riesgo_detalle: registro no eliminable (C)'); END;

CREATE TRIGGER trg_pla_perfil_transaccional__no_delete BEFORE DELETE ON pla_perfil_transaccional
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: pla_perfil_transaccional: registro no eliminable (C)'); END;

CREATE TRIGGER trg_pla_debida_diligencia__no_delete BEFORE DELETE ON pla_debida_diligencia
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: pla_debida_diligencia: registro no eliminable (I)'); END;

CREATE TRIGGER trg_pla_formulario_licitud__no_delete BEFORE DELETE ON pla_formulario_licitud
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: pla_formulario_licitud: registro no eliminable (I)'); END;

CREATE TRIGGER trg_pla_senal_alerta__no_delete BEFORE DELETE ON pla_senal_alerta
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: pla_senal_alerta: registro no eliminable (V)'); END;

CREATE TRIGGER trg_pla_reporte_ros__no_delete BEFORE DELETE ON pla_reporte_ros
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: pla_reporte_ros: registro no eliminable (I)'); END;

CREATE TRIGGER trg_pla_plan_anual_pla__no_delete BEFORE DELETE ON pla_plan_anual_pla
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: pla_plan_anual_pla: registro no eliminable (I)'); END;

CREATE TRIGGER trg_pla_capacitacion_pla__no_delete BEFORE DELETE ON pla_capacitacion_pla
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: pla_capacitacion_pla: registro no eliminable (I)'); END;

CREATE TRIGGER trg_pla_asistencia_capacitacion__no_delete BEFORE DELETE ON pla_asistencia_capacitacion
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: pla_asistencia_capacitacion: registro no eliminable (I)'); END;

CREATE TRIGGER trg_pla_version_manual__no_delete BEFORE DELETE ON pla_version_manual
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: pla_version_manual: registro no eliminable (V)'); END;

CREATE TRIGGER trg_rep_estructura_reporte__no_delete BEFORE DELETE ON rep_estructura_reporte
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: rep_estructura_reporte: registro no eliminable (V)'); END;

CREATE TRIGGER trg_rep_campo_estructura__no_delete BEFORE DELETE ON rep_campo_estructura
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: rep_campo_estructura: registro no eliminable (V)'); END;

CREATE TRIGGER trg_rep_regla_cuadre__no_delete BEFORE DELETE ON rep_regla_cuadre
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: rep_regla_cuadre: registro no eliminable (V)'); END;

CREATE TRIGGER trg_rep_obligacion_reporte__no_delete BEFORE DELETE ON rep_obligacion_reporte
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: rep_obligacion_reporte: registro no eliminable (V)'); END;

CREATE TRIGGER trg_rep_reporte_emitido__no_delete BEFORE DELETE ON rep_reporte_emitido
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: rep_reporte_emitido: registro no eliminable (I)'); END;

CREATE TRIGGER trg_rep_reporte_emitido_linea__no_delete BEFORE DELETE ON rep_reporte_emitido_linea
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: rep_reporte_emitido_linea: registro no eliminable (I)'); END;

CREATE TRIGGER trg_rep_indicador__no_delete BEFORE DELETE ON rep_indicador
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: rep_indicador: registro no eliminable (V)'); END;

CREATE TRIGGER trg_aho_contrato_ahorro__no_delete BEFORE DELETE ON aho_contrato_ahorro
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aho_contrato_ahorro: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aud_comando_procesado__no_delete BEFORE DELETE ON aud_comando_procesado
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aud_comando_procesado: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aud_ejecucion_proceso__no_delete BEFORE DELETE ON aud_ejecucion_proceso
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aud_ejecucion_proceso: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aud_suplencia_rol__no_delete BEFORE DELETE ON aud_suplencia_rol
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aud_suplencia_rol: registro no eliminable (V)'); END;

CREATE TRIGGER trg_reg_feriado__no_delete BEFORE DELETE ON reg_feriado
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: reg_feriado: registro no eliminable (V)'); END;

CREATE TRIGGER trg_reg_fecha_operativa__no_delete BEFORE DELETE ON reg_fecha_operativa
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: reg_fecha_operativa: registro no eliminable (I)'); END;

CREATE TRIGGER trg_aud_intencion_financiera__no_delete BEFORE DELETE ON aud_intencion_financiera
BEGIN SELECT RAISE(ABORT, 'E-DAT-001: aud_intencion_financiera: registro no eliminable (I)'); END;

CREATE TRIGGER trg_cmp_producto_financiero__aud_insert AFTER INSERT ON cmp_producto_financiero
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cmp_producto_financiero', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cmp_producto_financiero|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.producto_id AS TEXT) AS rid,
               NULL AS ant, json_object('producto_id', NEW.producto_id, 'tipo', NEW.tipo, 'codigo', NEW.codigo, 'nombre', NEW.nombre, 'estado', NEW.estado, 'monto_minimo_apertura', NEW.monto_minimo_apertura, 'resolucion_id', NEW.resolucion_id, 'evaluacion_riesgo_id', NEW.evaluacion_riesgo_id, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cmp_producto_financiero__aud_update AFTER UPDATE ON cmp_producto_financiero
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cmp_producto_financiero', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cmp_producto_financiero|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.producto_id AS TEXT) AS rid,
               json_object('producto_id', OLD.producto_id, 'tipo', OLD.tipo, 'codigo', OLD.codigo, 'nombre', OLD.nombre, 'estado', OLD.estado, 'monto_minimo_apertura', OLD.monto_minimo_apertura, 'resolucion_id', OLD.resolucion_id, 'evaluacion_riesgo_id', OLD.evaluacion_riesgo_id, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta) AS ant, json_object('producto_id', NEW.producto_id, 'tipo', NEW.tipo, 'codigo', NEW.codigo, 'nombre', NEW.nombre, 'estado', NEW.estado, 'monto_minimo_apertura', NEW.monto_minimo_apertura, 'resolucion_id', NEW.resolucion_id, 'evaluacion_riesgo_id', NEW.evaluacion_riesgo_id, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cmp_producto_financiero__aud_delete AFTER DELETE ON cmp_producto_financiero
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cmp_producto_financiero', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cmp_producto_financiero|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.producto_id AS TEXT) AS rid,
               json_object('producto_id', OLD.producto_id, 'tipo', OLD.tipo, 'codigo', OLD.codigo, 'nombre', OLD.nombre, 'estado', OLD.estado, 'monto_minimo_apertura', OLD.monto_minimo_apertura, 'resolucion_id', OLD.resolucion_id, 'evaluacion_riesgo_id', OLD.evaluacion_riesgo_id, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cmp_archivo_digital__aud_insert AFTER INSERT ON cmp_archivo_digital
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cmp_archivo_digital', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cmp_archivo_digital|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.archivo_id AS TEXT) AS rid,
               NULL AS ant, json_object('archivo_id', NEW.archivo_id, 'nombre', NEW.nombre, 'tipo_documental', NEW.tipo_documental, 'clasificacion', NEW.clasificacion, 'huella', NEW.huella, 'tamano_bytes', NEW.tamano_bytes, 'registrado_en', NEW.registrado_en, 'registrado_por', NEW.registrado_por, 'politica_retencion_id', NEW.politica_retencion_id, 'conservar_hasta', NEW.conservar_hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cmp_archivo_digital__aud_update AFTER UPDATE ON cmp_archivo_digital
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cmp_archivo_digital', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cmp_archivo_digital|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.archivo_id AS TEXT) AS rid,
               json_object('archivo_id', OLD.archivo_id, 'nombre', OLD.nombre, 'tipo_documental', OLD.tipo_documental, 'clasificacion', OLD.clasificacion, 'huella', OLD.huella, 'tamano_bytes', OLD.tamano_bytes, 'registrado_en', OLD.registrado_en, 'registrado_por', OLD.registrado_por, 'politica_retencion_id', OLD.politica_retencion_id, 'conservar_hasta', OLD.conservar_hasta) AS ant, json_object('archivo_id', NEW.archivo_id, 'nombre', NEW.nombre, 'tipo_documental', NEW.tipo_documental, 'clasificacion', NEW.clasificacion, 'huella', NEW.huella, 'tamano_bytes', NEW.tamano_bytes, 'registrado_en', NEW.registrado_en, 'registrado_por', NEW.registrado_por, 'politica_retencion_id', NEW.politica_retencion_id, 'conservar_hasta', NEW.conservar_hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cmp_archivo_digital__aud_delete AFTER DELETE ON cmp_archivo_digital
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cmp_archivo_digital', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cmp_archivo_digital|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.archivo_id AS TEXT) AS rid,
               json_object('archivo_id', OLD.archivo_id, 'nombre', OLD.nombre, 'tipo_documental', OLD.tipo_documental, 'clasificacion', OLD.clasificacion, 'huella', OLD.huella, 'tamano_bytes', OLD.tamano_bytes, 'registrado_en', OLD.registrado_en, 'registrado_por', OLD.registrado_por, 'politica_retencion_id', OLD.politica_retencion_id, 'conservar_hasta', OLD.conservar_hasta) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cmp_catalogo_externo__aud_insert AFTER INSERT ON cmp_catalogo_externo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cmp_catalogo_externo', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cmp_catalogo_externo|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.catalogo_id AS TEXT) AS rid,
               NULL AS ant, json_object('catalogo_id', NEW.catalogo_id, 'ente_id', NEW.ente_id, 'numero', NEW.numero, 'nombre', NEW.nombre, 'version_fuente', NEW.version_fuente, 'vigente_desde', NEW.vigente_desde) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cmp_catalogo_externo__aud_update AFTER UPDATE ON cmp_catalogo_externo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cmp_catalogo_externo', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cmp_catalogo_externo|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.catalogo_id AS TEXT) AS rid,
               json_object('catalogo_id', OLD.catalogo_id, 'ente_id', OLD.ente_id, 'numero', OLD.numero, 'nombre', OLD.nombre, 'version_fuente', OLD.version_fuente, 'vigente_desde', OLD.vigente_desde) AS ant, json_object('catalogo_id', NEW.catalogo_id, 'ente_id', NEW.ente_id, 'numero', NEW.numero, 'nombre', NEW.nombre, 'version_fuente', NEW.version_fuente, 'vigente_desde', NEW.vigente_desde) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cmp_catalogo_externo__aud_delete AFTER DELETE ON cmp_catalogo_externo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cmp_catalogo_externo', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cmp_catalogo_externo|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.catalogo_id AS TEXT) AS rid,
               json_object('catalogo_id', OLD.catalogo_id, 'ente_id', OLD.ente_id, 'numero', OLD.numero, 'nombre', OLD.nombre, 'version_fuente', OLD.version_fuente, 'vigente_desde', OLD.vigente_desde) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cmp_valor_catalogo__aud_insert AFTER INSERT ON cmp_valor_catalogo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cmp_valor_catalogo', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cmp_valor_catalogo|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.valor_id AS TEXT) AS rid,
               NULL AS ant, json_object('valor_id', NEW.valor_id, 'catalogo_id', NEW.catalogo_id, 'codigo', NEW.codigo, 'descripcion', NEW.descripcion, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cmp_valor_catalogo__aud_update AFTER UPDATE ON cmp_valor_catalogo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cmp_valor_catalogo', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cmp_valor_catalogo|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.valor_id AS TEXT) AS rid,
               json_object('valor_id', OLD.valor_id, 'catalogo_id', OLD.catalogo_id, 'codigo', OLD.codigo, 'descripcion', OLD.descripcion, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta) AS ant, json_object('valor_id', NEW.valor_id, 'catalogo_id', NEW.catalogo_id, 'codigo', NEW.codigo, 'descripcion', NEW.descripcion, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cmp_valor_catalogo__aud_delete AFTER DELETE ON cmp_valor_catalogo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cmp_valor_catalogo', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cmp_valor_catalogo|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.valor_id AS TEXT) AS rid,
               json_object('valor_id', OLD.valor_id, 'catalogo_id', OLD.catalogo_id, 'codigo', OLD.codigo, 'descripcion', OLD.descripcion, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cmp_homologacion_codigo__aud_insert AFTER INSERT ON cmp_homologacion_codigo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cmp_homologacion_codigo', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cmp_homologacion_codigo|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.homologacion_id AS TEXT) AS rid,
               NULL AS ant, json_object('homologacion_id', NEW.homologacion_id, 'lista_interna', NEW.lista_interna, 'valor_interno', NEW.valor_interno, 'valor_id', NEW.valor_id, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cmp_homologacion_codigo__aud_update AFTER UPDATE ON cmp_homologacion_codigo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cmp_homologacion_codigo', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cmp_homologacion_codigo|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.homologacion_id AS TEXT) AS rid,
               json_object('homologacion_id', OLD.homologacion_id, 'lista_interna', OLD.lista_interna, 'valor_interno', OLD.valor_interno, 'valor_id', OLD.valor_id, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta) AS ant, json_object('homologacion_id', NEW.homologacion_id, 'lista_interna', NEW.lista_interna, 'valor_interno', NEW.valor_interno, 'valor_id', NEW.valor_id, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cmp_homologacion_codigo__aud_delete AFTER DELETE ON cmp_homologacion_codigo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cmp_homologacion_codigo', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cmp_homologacion_codigo|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.homologacion_id AS TEXT) AS rid,
               json_object('homologacion_id', OLD.homologacion_id, 'lista_interna', OLD.lista_interna, 'valor_interno', OLD.valor_interno, 'valor_id', OLD.valor_id, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_institucion__aud_insert AFTER INSERT ON reg_institucion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_institucion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_institucion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.institucion_id AS TEXT) AS rid,
               NULL AS ant, json_object('institucion_id', NEW.institucion_id, 'ruc', NEW.ruc, 'denominacion', NEW.denominacion, 'tipo_entidad', NEW.tipo_entidad, 'resolucion_seps', NEW.resolucion_seps, 'fecha_resolucion', NEW.fecha_resolucion, 'codigo_catastro', NEW.codigo_catastro, 'codigo_uafe', NEW.codigo_uafe, 'fecha_ultima_actualizacion_uafe', NEW.fecha_ultima_actualizacion_uafe, 'estado_juridico', NEW.estado_juridico, 'estado_regularizacion', NEW.estado_regularizacion, 'fecha_limite_regularizacion', NEW.fecha_limite_regularizacion, 'seguro_depositos', NEW.seguro_depositos, 'telefono', NEW.telefono, 'correo_electronico', NEW.correo_electronico, 'regla_socio_garante', NEW.regla_socio_garante, 'exige_aprobacion_asiento', NEW.exige_aprobacion_asiento, 'exige_testigo_arqueo', NEW.exige_testigo_arqueo) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_institucion__aud_update AFTER UPDATE ON reg_institucion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_institucion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_institucion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.institucion_id AS TEXT) AS rid,
               json_object('institucion_id', OLD.institucion_id, 'ruc', OLD.ruc, 'denominacion', OLD.denominacion, 'tipo_entidad', OLD.tipo_entidad, 'resolucion_seps', OLD.resolucion_seps, 'fecha_resolucion', OLD.fecha_resolucion, 'codigo_catastro', OLD.codigo_catastro, 'codigo_uafe', OLD.codigo_uafe, 'fecha_ultima_actualizacion_uafe', OLD.fecha_ultima_actualizacion_uafe, 'estado_juridico', OLD.estado_juridico, 'estado_regularizacion', OLD.estado_regularizacion, 'fecha_limite_regularizacion', OLD.fecha_limite_regularizacion, 'seguro_depositos', OLD.seguro_depositos, 'telefono', OLD.telefono, 'correo_electronico', OLD.correo_electronico, 'regla_socio_garante', OLD.regla_socio_garante, 'exige_aprobacion_asiento', OLD.exige_aprobacion_asiento, 'exige_testigo_arqueo', OLD.exige_testigo_arqueo) AS ant, json_object('institucion_id', NEW.institucion_id, 'ruc', NEW.ruc, 'denominacion', NEW.denominacion, 'tipo_entidad', NEW.tipo_entidad, 'resolucion_seps', NEW.resolucion_seps, 'fecha_resolucion', NEW.fecha_resolucion, 'codigo_catastro', NEW.codigo_catastro, 'codigo_uafe', NEW.codigo_uafe, 'fecha_ultima_actualizacion_uafe', NEW.fecha_ultima_actualizacion_uafe, 'estado_juridico', NEW.estado_juridico, 'estado_regularizacion', NEW.estado_regularizacion, 'fecha_limite_regularizacion', NEW.fecha_limite_regularizacion, 'seguro_depositos', NEW.seguro_depositos, 'telefono', NEW.telefono, 'correo_electronico', NEW.correo_electronico, 'regla_socio_garante', NEW.regla_socio_garante, 'exige_aprobacion_asiento', NEW.exige_aprobacion_asiento, 'exige_testigo_arqueo', NEW.exige_testigo_arqueo) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_institucion__aud_delete AFTER DELETE ON reg_institucion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_institucion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_institucion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.institucion_id AS TEXT) AS rid,
               json_object('institucion_id', OLD.institucion_id, 'ruc', OLD.ruc, 'denominacion', OLD.denominacion, 'tipo_entidad', OLD.tipo_entidad, 'resolucion_seps', OLD.resolucion_seps, 'fecha_resolucion', OLD.fecha_resolucion, 'codigo_catastro', OLD.codigo_catastro, 'codigo_uafe', OLD.codigo_uafe, 'fecha_ultima_actualizacion_uafe', OLD.fecha_ultima_actualizacion_uafe, 'estado_juridico', OLD.estado_juridico, 'estado_regularizacion', OLD.estado_regularizacion, 'fecha_limite_regularizacion', OLD.fecha_limite_regularizacion, 'seguro_depositos', OLD.seguro_depositos, 'telefono', OLD.telefono, 'correo_electronico', OLD.correo_electronico, 'regla_socio_garante', OLD.regla_socio_garante, 'exige_aprobacion_asiento', OLD.exige_aprobacion_asiento, 'exige_testigo_arqueo', OLD.exige_testigo_arqueo) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_oficina__aud_insert AFTER INSERT ON reg_oficina
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_oficina', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_oficina|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.oficina_id AS TEXT) AS rid,
               NULL AS ant, json_object('oficina_id', NEW.oficina_id, 'institucion_id', NEW.institucion_id, 'parroquia_id', NEW.parroquia_id, 'codigo_seps', NEW.codigo_seps, 'direccion', NEW.direccion, 'referencia', NEW.referencia, 'exhibe_autorizacion', NEW.exhibe_autorizacion) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_oficina__aud_update AFTER UPDATE ON reg_oficina
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_oficina', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_oficina|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.oficina_id AS TEXT) AS rid,
               json_object('oficina_id', OLD.oficina_id, 'institucion_id', OLD.institucion_id, 'parroquia_id', OLD.parroquia_id, 'codigo_seps', OLD.codigo_seps, 'direccion', OLD.direccion, 'referencia', OLD.referencia, 'exhibe_autorizacion', OLD.exhibe_autorizacion) AS ant, json_object('oficina_id', NEW.oficina_id, 'institucion_id', NEW.institucion_id, 'parroquia_id', NEW.parroquia_id, 'codigo_seps', NEW.codigo_seps, 'direccion', NEW.direccion, 'referencia', NEW.referencia, 'exhibe_autorizacion', NEW.exhibe_autorizacion) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_oficina__aud_delete AFTER DELETE ON reg_oficina
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_oficina', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_oficina|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.oficina_id AS TEXT) AS rid,
               json_object('oficina_id', OLD.oficina_id, 'institucion_id', OLD.institucion_id, 'parroquia_id', OLD.parroquia_id, 'codigo_seps', OLD.codigo_seps, 'direccion', OLD.direccion, 'referencia', OLD.referencia, 'exhibe_autorizacion', OLD.exhibe_autorizacion) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_provincia__aud_insert AFTER INSERT ON reg_provincia
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_provincia', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_provincia|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.provincia_id AS TEXT) AS rid,
               NULL AS ant, json_object('provincia_id', NEW.provincia_id, 'nombre', NEW.nombre) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_provincia__aud_update AFTER UPDATE ON reg_provincia
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_provincia', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_provincia|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.provincia_id AS TEXT) AS rid,
               json_object('provincia_id', OLD.provincia_id, 'nombre', OLD.nombre) AS ant, json_object('provincia_id', NEW.provincia_id, 'nombre', NEW.nombre) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_provincia__aud_delete AFTER DELETE ON reg_provincia
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_provincia', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_provincia|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.provincia_id AS TEXT) AS rid,
               json_object('provincia_id', OLD.provincia_id, 'nombre', OLD.nombre) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_canton__aud_insert AFTER INSERT ON reg_canton
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_canton', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_canton|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.canton_id AS TEXT) AS rid,
               NULL AS ant, json_object('canton_id', NEW.canton_id, 'provincia_id', NEW.provincia_id, 'nombre', NEW.nombre) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_canton__aud_update AFTER UPDATE ON reg_canton
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_canton', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_canton|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.canton_id AS TEXT) AS rid,
               json_object('canton_id', OLD.canton_id, 'provincia_id', OLD.provincia_id, 'nombre', OLD.nombre) AS ant, json_object('canton_id', NEW.canton_id, 'provincia_id', NEW.provincia_id, 'nombre', NEW.nombre) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_canton__aud_delete AFTER DELETE ON reg_canton
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_canton', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_canton|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.canton_id AS TEXT) AS rid,
               json_object('canton_id', OLD.canton_id, 'provincia_id', OLD.provincia_id, 'nombre', OLD.nombre) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_parroquia__aud_insert AFTER INSERT ON reg_parroquia
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_parroquia', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_parroquia|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.parroquia_id AS TEXT) AS rid,
               NULL AS ant, json_object('parroquia_id', NEW.parroquia_id, 'canton_id', NEW.canton_id, 'nombre', NEW.nombre, 'tipo', NEW.tipo) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_parroquia__aud_update AFTER UPDATE ON reg_parroquia
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_parroquia', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_parroquia|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.parroquia_id AS TEXT) AS rid,
               json_object('parroquia_id', OLD.parroquia_id, 'canton_id', OLD.canton_id, 'nombre', OLD.nombre, 'tipo', OLD.tipo) AS ant, json_object('parroquia_id', NEW.parroquia_id, 'canton_id', NEW.canton_id, 'nombre', NEW.nombre, 'tipo', NEW.tipo) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_parroquia__aud_delete AFTER DELETE ON reg_parroquia
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_parroquia', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_parroquia|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.parroquia_id AS TEXT) AS rid,
               json_object('parroquia_id', OLD.parroquia_id, 'canton_id', OLD.canton_id, 'nombre', OLD.nombre, 'tipo', OLD.tipo) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_grupo_caja__aud_insert AFTER INSERT ON reg_grupo_caja
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_grupo_caja', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_grupo_caja|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.grupo_id AS TEXT) AS rid,
               NULL AS ant, json_object('grupo_id', NEW.grupo_id, 'codigo', NEW.codigo, 'activos_desde', NEW.activos_desde, 'activos_hasta', NEW.activos_hasta, 'vocales_directivo', NEW.vocales_directivo, 'vocales_control', NEW.vocales_control, 'regimen_prevencion', NEW.regimen_prevencion, 'articulo_id', NEW.articulo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_grupo_caja__aud_update AFTER UPDATE ON reg_grupo_caja
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_grupo_caja', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_grupo_caja|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.grupo_id AS TEXT) AS rid,
               json_object('grupo_id', OLD.grupo_id, 'codigo', OLD.codigo, 'activos_desde', OLD.activos_desde, 'activos_hasta', OLD.activos_hasta, 'vocales_directivo', OLD.vocales_directivo, 'vocales_control', OLD.vocales_control, 'regimen_prevencion', OLD.regimen_prevencion, 'articulo_id', OLD.articulo_id) AS ant, json_object('grupo_id', NEW.grupo_id, 'codigo', NEW.codigo, 'activos_desde', NEW.activos_desde, 'activos_hasta', NEW.activos_hasta, 'vocales_directivo', NEW.vocales_directivo, 'vocales_control', NEW.vocales_control, 'regimen_prevencion', NEW.regimen_prevencion, 'articulo_id', NEW.articulo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_grupo_caja__aud_delete AFTER DELETE ON reg_grupo_caja
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_grupo_caja', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_grupo_caja|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.grupo_id AS TEXT) AS rid,
               json_object('grupo_id', OLD.grupo_id, 'codigo', OLD.codigo, 'activos_desde', OLD.activos_desde, 'activos_hasta', OLD.activos_hasta, 'vocales_directivo', OLD.vocales_directivo, 'vocales_control', OLD.vocales_control, 'regimen_prevencion', OLD.regimen_prevencion, 'articulo_id', OLD.articulo_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_historial_grupo__aud_insert AFTER INSERT ON reg_historial_grupo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_historial_grupo', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_historial_grupo|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.institucion_id || '|' || NEW.fecha_corte AS TEXT) AS rid,
               NULL AS ant, json_object('institucion_id', NEW.institucion_id, 'fecha_corte', NEW.fecha_corte, 'grupo_id', NEW.grupo_id, 'activos_totales', NEW.activos_totales, 'segmento_sfps', NEW.segmento_sfps, 'asiento_cierre_id', NEW.asiento_cierre_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_historial_grupo__aud_update AFTER UPDATE ON reg_historial_grupo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_historial_grupo', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_historial_grupo|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.institucion_id || '|' || NEW.fecha_corte AS TEXT) AS rid,
               json_object('institucion_id', OLD.institucion_id, 'fecha_corte', OLD.fecha_corte, 'grupo_id', OLD.grupo_id, 'activos_totales', OLD.activos_totales, 'segmento_sfps', OLD.segmento_sfps, 'asiento_cierre_id', OLD.asiento_cierre_id) AS ant, json_object('institucion_id', NEW.institucion_id, 'fecha_corte', NEW.fecha_corte, 'grupo_id', NEW.grupo_id, 'activos_totales', NEW.activos_totales, 'segmento_sfps', NEW.segmento_sfps, 'asiento_cierre_id', NEW.asiento_cierre_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_historial_grupo__aud_delete AFTER DELETE ON reg_historial_grupo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_historial_grupo', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_historial_grupo|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.institucion_id || '|' || OLD.fecha_corte AS TEXT) AS rid,
               json_object('institucion_id', OLD.institucion_id, 'fecha_corte', OLD.fecha_corte, 'grupo_id', OLD.grupo_id, 'activos_totales', OLD.activos_totales, 'segmento_sfps', OLD.segmento_sfps, 'asiento_cierre_id', OLD.asiento_cierre_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_requisito_cargo__aud_insert AFTER INSERT ON reg_requisito_cargo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_requisito_cargo', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_requisito_cargo|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.requisito_id AS TEXT) AS rid,
               NULL AS ant, json_object('requisito_id', NEW.requisito_id, 'grupo_id', NEW.grupo_id, 'cargo', NEW.cargo, 'requisito', NEW.requisito, 'articulo_id', NEW.articulo_id, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'registrado_en', NEW.registrado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_requisito_cargo__aud_update AFTER UPDATE ON reg_requisito_cargo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_requisito_cargo', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_requisito_cargo|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.requisito_id AS TEXT) AS rid,
               json_object('requisito_id', OLD.requisito_id, 'grupo_id', OLD.grupo_id, 'cargo', OLD.cargo, 'requisito', OLD.requisito, 'articulo_id', OLD.articulo_id, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'registrado_en', OLD.registrado_en) AS ant, json_object('requisito_id', NEW.requisito_id, 'grupo_id', NEW.grupo_id, 'cargo', NEW.cargo, 'requisito', NEW.requisito, 'articulo_id', NEW.articulo_id, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'registrado_en', NEW.registrado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_requisito_cargo__aud_delete AFTER DELETE ON reg_requisito_cargo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_requisito_cargo', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_requisito_cargo|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.requisito_id AS TEXT) AS rid,
               json_object('requisito_id', OLD.requisito_id, 'grupo_id', OLD.grupo_id, 'cargo', OLD.cargo, 'requisito', OLD.requisito, 'articulo_id', OLD.articulo_id, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'registrado_en', OLD.registrado_en) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_vinculo_comun__aud_insert AFTER INSERT ON reg_vinculo_comun
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_vinculo_comun', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_vinculo_comun|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.vinculo_id AS TEXT) AS rid,
               NULL AS ant, json_object('vinculo_id', NEW.vinculo_id, 'institucion_id', NEW.institucion_id, 'tipo', NEW.tipo, 'entidad_referencia', NEW.entidad_referencia, 'documento_legal', NEW.documento_legal, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_vinculo_comun__aud_update AFTER UPDATE ON reg_vinculo_comun
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_vinculo_comun', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_vinculo_comun|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.vinculo_id AS TEXT) AS rid,
               json_object('vinculo_id', OLD.vinculo_id, 'institucion_id', OLD.institucion_id, 'tipo', OLD.tipo, 'entidad_referencia', OLD.entidad_referencia, 'documento_legal', OLD.documento_legal, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta) AS ant, json_object('vinculo_id', NEW.vinculo_id, 'institucion_id', NEW.institucion_id, 'tipo', NEW.tipo, 'entidad_referencia', NEW.entidad_referencia, 'documento_legal', NEW.documento_legal, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_vinculo_comun__aud_delete AFTER DELETE ON reg_vinculo_comun
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_vinculo_comun', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_vinculo_comun|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.vinculo_id AS TEXT) AS rid,
               json_object('vinculo_id', OLD.vinculo_id, 'institucion_id', OLD.institucion_id, 'tipo', OLD.tipo, 'entidad_referencia', OLD.entidad_referencia, 'documento_legal', OLD.documento_legal, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_ente_regulador__aud_insert AFTER INSERT ON reg_ente_regulador
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_ente_regulador', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_ente_regulador|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.ente_id AS TEXT) AS rid,
               NULL AS ant, json_object('ente_id', NEW.ente_id, 'codigo', NEW.codigo, 'nombre', NEW.nombre) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_ente_regulador__aud_update AFTER UPDATE ON reg_ente_regulador
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_ente_regulador', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_ente_regulador|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.ente_id AS TEXT) AS rid,
               json_object('ente_id', OLD.ente_id, 'codigo', OLD.codigo, 'nombre', OLD.nombre) AS ant, json_object('ente_id', NEW.ente_id, 'codigo', NEW.codigo, 'nombre', NEW.nombre) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_ente_regulador__aud_delete AFTER DELETE ON reg_ente_regulador
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_ente_regulador', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_ente_regulador|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.ente_id AS TEXT) AS rid,
               json_object('ente_id', OLD.ente_id, 'codigo', OLD.codigo, 'nombre', OLD.nombre) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_jerarquia_normativa__aud_insert AFTER INSERT ON reg_jerarquia_normativa
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_jerarquia_normativa', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_jerarquia_normativa|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.nivel AS TEXT) AS rid,
               NULL AS ant, json_object('nivel', NEW.nivel, 'nombre', NEW.nombre, 'ejemplo', NEW.ejemplo) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_jerarquia_normativa__aud_update AFTER UPDATE ON reg_jerarquia_normativa
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_jerarquia_normativa', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_jerarquia_normativa|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.nivel AS TEXT) AS rid,
               json_object('nivel', OLD.nivel, 'nombre', OLD.nombre, 'ejemplo', OLD.ejemplo) AS ant, json_object('nivel', NEW.nivel, 'nombre', NEW.nombre, 'ejemplo', NEW.ejemplo) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_jerarquia_normativa__aud_delete AFTER DELETE ON reg_jerarquia_normativa
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_jerarquia_normativa', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_jerarquia_normativa|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.nivel AS TEXT) AS rid,
               json_object('nivel', OLD.nivel, 'nombre', OLD.nombre, 'ejemplo', OLD.ejemplo) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_conflicto_normativo__aud_insert AFTER INSERT ON reg_conflicto_normativo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_conflicto_normativo', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_conflicto_normativo|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.conflicto_id AS TEXT) AS rid,
               NULL AS ant, json_object('conflicto_id', NEW.conflicto_id, 'norma_a_id', NEW.norma_a_id, 'norma_b_id', NEW.norma_b_id, 'materia', NEW.materia, 'criterio', NEW.criterio, 'norma_prevalece_id', NEW.norma_prevalece_id, 'fundamento', NEW.fundamento, 'fecha_analisis', NEW.fecha_analisis, 'analizado_por', NEW.analizado_por) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_conflicto_normativo__aud_update AFTER UPDATE ON reg_conflicto_normativo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_conflicto_normativo', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_conflicto_normativo|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.conflicto_id AS TEXT) AS rid,
               json_object('conflicto_id', OLD.conflicto_id, 'norma_a_id', OLD.norma_a_id, 'norma_b_id', OLD.norma_b_id, 'materia', OLD.materia, 'criterio', OLD.criterio, 'norma_prevalece_id', OLD.norma_prevalece_id, 'fundamento', OLD.fundamento, 'fecha_analisis', OLD.fecha_analisis, 'analizado_por', OLD.analizado_por) AS ant, json_object('conflicto_id', NEW.conflicto_id, 'norma_a_id', NEW.norma_a_id, 'norma_b_id', NEW.norma_b_id, 'materia', NEW.materia, 'criterio', NEW.criterio, 'norma_prevalece_id', NEW.norma_prevalece_id, 'fundamento', NEW.fundamento, 'fecha_analisis', NEW.fecha_analisis, 'analizado_por', NEW.analizado_por) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_conflicto_normativo__aud_delete AFTER DELETE ON reg_conflicto_normativo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_conflicto_normativo', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_conflicto_normativo|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.conflicto_id AS TEXT) AS rid,
               json_object('conflicto_id', OLD.conflicto_id, 'norma_a_id', OLD.norma_a_id, 'norma_b_id', OLD.norma_b_id, 'materia', OLD.materia, 'criterio', OLD.criterio, 'norma_prevalece_id', OLD.norma_prevalece_id, 'fundamento', OLD.fundamento, 'fecha_analisis', OLD.fecha_analisis, 'analizado_por', OLD.analizado_por) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_validacion_jerarquica__aud_insert AFTER INSERT ON reg_validacion_jerarquica
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_validacion_jerarquica', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_validacion_jerarquica|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.validacion_id AS TEXT) AS rid,
               NULL AS ant, json_object('validacion_id', NEW.validacion_id, 'parametro_inferior_id', NEW.parametro_inferior_id, 'parametro_superior_id', NEW.parametro_superior_id, 'sentido', NEW.sentido, 'resultado', NEW.resultado, 'fecha', NEW.fecha) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_validacion_jerarquica__aud_update AFTER UPDATE ON reg_validacion_jerarquica
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_validacion_jerarquica', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_validacion_jerarquica|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.validacion_id AS TEXT) AS rid,
               json_object('validacion_id', OLD.validacion_id, 'parametro_inferior_id', OLD.parametro_inferior_id, 'parametro_superior_id', OLD.parametro_superior_id, 'sentido', OLD.sentido, 'resultado', OLD.resultado, 'fecha', OLD.fecha) AS ant, json_object('validacion_id', NEW.validacion_id, 'parametro_inferior_id', NEW.parametro_inferior_id, 'parametro_superior_id', NEW.parametro_superior_id, 'sentido', NEW.sentido, 'resultado', NEW.resultado, 'fecha', NEW.fecha) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_validacion_jerarquica__aud_delete AFTER DELETE ON reg_validacion_jerarquica
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_validacion_jerarquica', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_validacion_jerarquica|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.validacion_id AS TEXT) AS rid,
               json_object('validacion_id', OLD.validacion_id, 'parametro_inferior_id', OLD.parametro_inferior_id, 'parametro_superior_id', OLD.parametro_superior_id, 'sentido', OLD.sentido, 'resultado', OLD.resultado, 'fecha', OLD.fecha) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_norma__aud_insert AFTER INSERT ON reg_norma
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_norma', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_norma|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.norma_id AS TEXT) AS rid,
               NULL AS ant, json_object('norma_id', NEW.norma_id, 'ente_id', NEW.ente_id, 'nivel_jerarquico', NEW.nivel_jerarquico, 'tipo_norma', NEW.tipo_norma, 'norma_superior_id', NEW.norma_superior_id, 'ubicacion_codificacion', NEW.ubicacion_codificacion, 'numero', NEW.numero, 'titulo', NEW.titulo, 'fecha_expedicion', NEW.fecha_expedicion, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'registro_oficial', NEW.registro_oficial, 'url_fuente', NEW.url_fuente) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_norma__aud_update AFTER UPDATE ON reg_norma
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_norma', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_norma|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.norma_id AS TEXT) AS rid,
               json_object('norma_id', OLD.norma_id, 'ente_id', OLD.ente_id, 'nivel_jerarquico', OLD.nivel_jerarquico, 'tipo_norma', OLD.tipo_norma, 'norma_superior_id', OLD.norma_superior_id, 'ubicacion_codificacion', OLD.ubicacion_codificacion, 'numero', OLD.numero, 'titulo', OLD.titulo, 'fecha_expedicion', OLD.fecha_expedicion, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'registro_oficial', OLD.registro_oficial, 'url_fuente', OLD.url_fuente) AS ant, json_object('norma_id', NEW.norma_id, 'ente_id', NEW.ente_id, 'nivel_jerarquico', NEW.nivel_jerarquico, 'tipo_norma', NEW.tipo_norma, 'norma_superior_id', NEW.norma_superior_id, 'ubicacion_codificacion', NEW.ubicacion_codificacion, 'numero', NEW.numero, 'titulo', NEW.titulo, 'fecha_expedicion', NEW.fecha_expedicion, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'registro_oficial', NEW.registro_oficial, 'url_fuente', NEW.url_fuente) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_norma__aud_delete AFTER DELETE ON reg_norma
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_norma', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_norma|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.norma_id AS TEXT) AS rid,
               json_object('norma_id', OLD.norma_id, 'ente_id', OLD.ente_id, 'nivel_jerarquico', OLD.nivel_jerarquico, 'tipo_norma', OLD.tipo_norma, 'norma_superior_id', OLD.norma_superior_id, 'ubicacion_codificacion', OLD.ubicacion_codificacion, 'numero', OLD.numero, 'titulo', OLD.titulo, 'fecha_expedicion', OLD.fecha_expedicion, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'registro_oficial', OLD.registro_oficial, 'url_fuente', OLD.url_fuente) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_articulo_norma__aud_insert AFTER INSERT ON reg_articulo_norma
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_articulo_norma', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_articulo_norma|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.articulo_id AS TEXT) AS rid,
               NULL AS ant, json_object('articulo_id', NEW.articulo_id, 'norma_id', NEW.norma_id, 'numero', NEW.numero, 'texto_resumen', NEW.texto_resumen, 'estado_vigencia', NEW.estado_vigencia, 'fecha_derogacion', NEW.fecha_derogacion, 'norma_derogatoria_id', NEW.norma_derogatoria_id, 'ambito', NEW.ambito) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_articulo_norma__aud_update AFTER UPDATE ON reg_articulo_norma
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_articulo_norma', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_articulo_norma|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.articulo_id AS TEXT) AS rid,
               json_object('articulo_id', OLD.articulo_id, 'norma_id', OLD.norma_id, 'numero', OLD.numero, 'texto_resumen', OLD.texto_resumen, 'estado_vigencia', OLD.estado_vigencia, 'fecha_derogacion', OLD.fecha_derogacion, 'norma_derogatoria_id', OLD.norma_derogatoria_id, 'ambito', OLD.ambito) AS ant, json_object('articulo_id', NEW.articulo_id, 'norma_id', NEW.norma_id, 'numero', NEW.numero, 'texto_resumen', NEW.texto_resumen, 'estado_vigencia', NEW.estado_vigencia, 'fecha_derogacion', NEW.fecha_derogacion, 'norma_derogatoria_id', NEW.norma_derogatoria_id, 'ambito', NEW.ambito) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_articulo_norma__aud_delete AFTER DELETE ON reg_articulo_norma
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_articulo_norma', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_articulo_norma|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.articulo_id AS TEXT) AS rid,
               json_object('articulo_id', OLD.articulo_id, 'norma_id', OLD.norma_id, 'numero', OLD.numero, 'texto_resumen', OLD.texto_resumen, 'estado_vigencia', OLD.estado_vigencia, 'fecha_derogacion', OLD.fecha_derogacion, 'norma_derogatoria_id', OLD.norma_derogatoria_id, 'ambito', OLD.ambito) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_parametro_normativo__aud_insert AFTER INSERT ON reg_parametro_normativo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_parametro_normativo', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_parametro_normativo|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.parametro_id AS TEXT) AS rid,
               NULL AS ant, json_object('parametro_id', NEW.parametro_id, 'articulo_id', NEW.articulo_id, 'codigo', NEW.codigo, 'valor', NEW.valor, 'unidad', NEW.unidad, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'registrado_en', NEW.registrado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_parametro_normativo__aud_update AFTER UPDATE ON reg_parametro_normativo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_parametro_normativo', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_parametro_normativo|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.parametro_id AS TEXT) AS rid,
               json_object('parametro_id', OLD.parametro_id, 'articulo_id', OLD.articulo_id, 'codigo', OLD.codigo, 'valor', OLD.valor, 'unidad', OLD.unidad, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'registrado_en', OLD.registrado_en) AS ant, json_object('parametro_id', NEW.parametro_id, 'articulo_id', NEW.articulo_id, 'codigo', NEW.codigo, 'valor', NEW.valor, 'unidad', NEW.unidad, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'registrado_en', NEW.registrado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_parametro_normativo__aud_delete AFTER DELETE ON reg_parametro_normativo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_parametro_normativo', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_parametro_normativo|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.parametro_id AS TEXT) AS rid,
               json_object('parametro_id', OLD.parametro_id, 'articulo_id', OLD.articulo_id, 'codigo', OLD.codigo, 'valor', OLD.valor, 'unidad', OLD.unidad, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'registrado_en', OLD.registrado_en) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_regla_cumplimiento__aud_insert AFTER INSERT ON reg_regla_cumplimiento
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_regla_cumplimiento', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_regla_cumplimiento|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.regla_id AS TEXT) AS rid,
               NULL AS ant, json_object('regla_id', NEW.regla_id, 'articulo_id', NEW.articulo_id, 'parametro_id', NEW.parametro_id, 'grupo_id', NEW.grupo_id, 'codigo', NEW.codigo, 'descripcion', NEW.descripcion, 'tipo_control', NEW.tipo_control, 'momento', NEW.momento, 'expresion', NEW.expresion, 'severidad', NEW.severidad) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_regla_cumplimiento__aud_update AFTER UPDATE ON reg_regla_cumplimiento
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_regla_cumplimiento', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_regla_cumplimiento|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.regla_id AS TEXT) AS rid,
               json_object('regla_id', OLD.regla_id, 'articulo_id', OLD.articulo_id, 'parametro_id', OLD.parametro_id, 'grupo_id', OLD.grupo_id, 'codigo', OLD.codigo, 'descripcion', OLD.descripcion, 'tipo_control', OLD.tipo_control, 'momento', OLD.momento, 'expresion', OLD.expresion, 'severidad', OLD.severidad) AS ant, json_object('regla_id', NEW.regla_id, 'articulo_id', NEW.articulo_id, 'parametro_id', NEW.parametro_id, 'grupo_id', NEW.grupo_id, 'codigo', NEW.codigo, 'descripcion', NEW.descripcion, 'tipo_control', NEW.tipo_control, 'momento', NEW.momento, 'expresion', NEW.expresion, 'severidad', NEW.severidad) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_regla_cumplimiento__aud_delete AFTER DELETE ON reg_regla_cumplimiento
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_regla_cumplimiento', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_regla_cumplimiento|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.regla_id AS TEXT) AS rid,
               json_object('regla_id', OLD.regla_id, 'articulo_id', OLD.articulo_id, 'parametro_id', OLD.parametro_id, 'grupo_id', OLD.grupo_id, 'codigo', OLD.codigo, 'descripcion', OLD.descripcion, 'tipo_control', OLD.tipo_control, 'momento', OLD.momento, 'expresion', OLD.expresion, 'severidad', OLD.severidad) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_evaluacion_cumplimiento__aud_insert AFTER INSERT ON reg_evaluacion_cumplimiento
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_evaluacion_cumplimiento', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_evaluacion_cumplimiento|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.evaluacion_id AS TEXT) AS rid,
               NULL AS ant, json_object('evaluacion_id', NEW.evaluacion_id, 'regla_id', NEW.regla_id, 'transaccion_id', NEW.transaccion_id, 'fecha_corte', NEW.fecha_corte, 'valor_medido', NEW.valor_medido, 'valor_limite', NEW.valor_limite, 'resultado', NEW.resultado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_evaluacion_cumplimiento__aud_update AFTER UPDATE ON reg_evaluacion_cumplimiento
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_evaluacion_cumplimiento', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_evaluacion_cumplimiento|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.evaluacion_id AS TEXT) AS rid,
               json_object('evaluacion_id', OLD.evaluacion_id, 'regla_id', OLD.regla_id, 'transaccion_id', OLD.transaccion_id, 'fecha_corte', OLD.fecha_corte, 'valor_medido', OLD.valor_medido, 'valor_limite', OLD.valor_limite, 'resultado', OLD.resultado) AS ant, json_object('evaluacion_id', NEW.evaluacion_id, 'regla_id', NEW.regla_id, 'transaccion_id', NEW.transaccion_id, 'fecha_corte', NEW.fecha_corte, 'valor_medido', NEW.valor_medido, 'valor_limite', NEW.valor_limite, 'resultado', NEW.resultado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_evaluacion_cumplimiento__aud_delete AFTER DELETE ON reg_evaluacion_cumplimiento
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_evaluacion_cumplimiento', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_evaluacion_cumplimiento|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.evaluacion_id AS TEXT) AS rid,
               json_object('evaluacion_id', OLD.evaluacion_id, 'regla_id', OLD.regla_id, 'transaccion_id', OLD.transaccion_id, 'fecha_corte', OLD.fecha_corte, 'valor_medido', OLD.valor_medido, 'valor_limite', OLD.valor_limite, 'resultado', OLD.resultado) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_alerta_cumplimiento__aud_insert AFTER INSERT ON reg_alerta_cumplimiento
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_alerta_cumplimiento', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_alerta_cumplimiento|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.alerta_cumplimiento_id AS TEXT) AS rid,
               NULL AS ant, json_object('alerta_cumplimiento_id', NEW.alerta_cumplimiento_id, 'evaluacion_id', NEW.evaluacion_id, 'fecha', NEW.fecha, 'estado', NEW.estado, 'responsable_id', NEW.responsable_id, 'justificacion', NEW.justificacion) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_alerta_cumplimiento__aud_update AFTER UPDATE ON reg_alerta_cumplimiento
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_alerta_cumplimiento', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_alerta_cumplimiento|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.alerta_cumplimiento_id AS TEXT) AS rid,
               json_object('alerta_cumplimiento_id', OLD.alerta_cumplimiento_id, 'evaluacion_id', OLD.evaluacion_id, 'fecha', OLD.fecha, 'estado', OLD.estado, 'responsable_id', OLD.responsable_id, 'justificacion', OLD.justificacion) AS ant, json_object('alerta_cumplimiento_id', NEW.alerta_cumplimiento_id, 'evaluacion_id', NEW.evaluacion_id, 'fecha', NEW.fecha, 'estado', NEW.estado, 'responsable_id', NEW.responsable_id, 'justificacion', NEW.justificacion) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_alerta_cumplimiento__aud_delete AFTER DELETE ON reg_alerta_cumplimiento
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_alerta_cumplimiento', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_alerta_cumplimiento|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.alerta_cumplimiento_id AS TEXT) AS rid,
               json_object('alerta_cumplimiento_id', OLD.alerta_cumplimiento_id, 'evaluacion_id', OLD.evaluacion_id, 'fecha', OLD.fecha, 'estado', OLD.estado, 'responsable_id', OLD.responsable_id, 'justificacion', OLD.justificacion) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_gob_organo__aud_insert AFTER INSERT ON gob_organo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'gob_organo', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|gob_organo|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.organo_id AS TEXT) AS rid,
               NULL AS ant, json_object('organo_id', NEW.organo_id, 'tipo', NEW.tipo, 'es_unipersonal', NEW.es_unipersonal, 'modalidad_asamblea', NEW.modalidad_asamblea) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_gob_organo__aud_update AFTER UPDATE ON gob_organo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'gob_organo', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|gob_organo|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.organo_id AS TEXT) AS rid,
               json_object('organo_id', OLD.organo_id, 'tipo', OLD.tipo, 'es_unipersonal', OLD.es_unipersonal, 'modalidad_asamblea', OLD.modalidad_asamblea) AS ant, json_object('organo_id', NEW.organo_id, 'tipo', NEW.tipo, 'es_unipersonal', NEW.es_unipersonal, 'modalidad_asamblea', NEW.modalidad_asamblea) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_gob_organo__aud_delete AFTER DELETE ON gob_organo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'gob_organo', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|gob_organo|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.organo_id AS TEXT) AS rid,
               json_object('organo_id', OLD.organo_id, 'tipo', OLD.tipo, 'es_unipersonal', OLD.es_unipersonal, 'modalidad_asamblea', OLD.modalidad_asamblea) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_gob_dignatario__aud_insert AFTER INSERT ON gob_dignatario
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'gob_dignatario', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|gob_dignatario|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.dignatario_id AS TEXT) AS rid,
               NULL AS ant, json_object('dignatario_id', NEW.dignatario_id, 'organo_id', NEW.organo_id, 'socio_id', NEW.socio_id, 'cargo', NEW.cargo, 'calidad', NEW.calidad, 'posesion', NEW.posesion, 'cese', NEW.cese, 'motivo_cese', NEW.motivo_cese, 'caucion', NEW.caucion) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_gob_dignatario__aud_update AFTER UPDATE ON gob_dignatario
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'gob_dignatario', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|gob_dignatario|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.dignatario_id AS TEXT) AS rid,
               json_object('dignatario_id', OLD.dignatario_id, 'organo_id', OLD.organo_id, 'socio_id', OLD.socio_id, 'cargo', OLD.cargo, 'calidad', OLD.calidad, 'posesion', OLD.posesion, 'cese', OLD.cese, 'motivo_cese', OLD.motivo_cese, 'caucion', OLD.caucion) AS ant, json_object('dignatario_id', NEW.dignatario_id, 'organo_id', NEW.organo_id, 'socio_id', NEW.socio_id, 'cargo', NEW.cargo, 'calidad', NEW.calidad, 'posesion', NEW.posesion, 'cese', NEW.cese, 'motivo_cese', NEW.motivo_cese, 'caucion', NEW.caucion) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_gob_dignatario__aud_delete AFTER DELETE ON gob_dignatario
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'gob_dignatario', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|gob_dignatario|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.dignatario_id AS TEXT) AS rid,
               json_object('dignatario_id', OLD.dignatario_id, 'organo_id', OLD.organo_id, 'socio_id', OLD.socio_id, 'cargo', OLD.cargo, 'calidad', OLD.calidad, 'posesion', OLD.posesion, 'cese', OLD.cese, 'motivo_cese', OLD.motivo_cese, 'caucion', OLD.caucion) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_gob_verificacion_requisito__aud_insert AFTER INSERT ON gob_verificacion_requisito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'gob_verificacion_requisito', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|gob_verificacion_requisito|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.verificacion_id AS TEXT) AS rid,
               NULL AS ant, json_object('verificacion_id', NEW.verificacion_id, 'dignatario_id', NEW.dignatario_id, 'requisito_id', NEW.requisito_id, 'fecha', NEW.fecha, 'cumple', NEW.cumple, 'archivo_id', NEW.archivo_id, 'responsable_id', NEW.responsable_id, 'observacion', NEW.observacion) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_gob_verificacion_requisito__aud_update AFTER UPDATE ON gob_verificacion_requisito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'gob_verificacion_requisito', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|gob_verificacion_requisito|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.verificacion_id AS TEXT) AS rid,
               json_object('verificacion_id', OLD.verificacion_id, 'dignatario_id', OLD.dignatario_id, 'requisito_id', OLD.requisito_id, 'fecha', OLD.fecha, 'cumple', OLD.cumple, 'archivo_id', OLD.archivo_id, 'responsable_id', OLD.responsable_id, 'observacion', OLD.observacion) AS ant, json_object('verificacion_id', NEW.verificacion_id, 'dignatario_id', NEW.dignatario_id, 'requisito_id', NEW.requisito_id, 'fecha', NEW.fecha, 'cumple', NEW.cumple, 'archivo_id', NEW.archivo_id, 'responsable_id', NEW.responsable_id, 'observacion', NEW.observacion) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_gob_verificacion_requisito__aud_delete AFTER DELETE ON gob_verificacion_requisito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'gob_verificacion_requisito', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|gob_verificacion_requisito|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.verificacion_id AS TEXT) AS rid,
               json_object('verificacion_id', OLD.verificacion_id, 'dignatario_id', OLD.dignatario_id, 'requisito_id', OLD.requisito_id, 'fecha', OLD.fecha, 'cumple', OLD.cumple, 'archivo_id', OLD.archivo_id, 'responsable_id', OLD.responsable_id, 'observacion', OLD.observacion) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_gob_sesion__aud_insert AFTER INSERT ON gob_sesion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'gob_sesion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|gob_sesion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.sesion_id AS TEXT) AS rid,
               NULL AS ant, json_object('sesion_id', NEW.sesion_id, 'organo_id', NEW.organo_id, 'clase', NEW.clase, 'modalidad', NEW.modalidad, 'inicio', NEW.inicio, 'fin', NEW.fin, 'socios_habilitados', NEW.socios_habilitados, 'presentes', NEW.presentes, 'quorum', NEW.quorum, 'convocatoria_numero', NEW.convocatoria_numero) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_gob_sesion__aud_update AFTER UPDATE ON gob_sesion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'gob_sesion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|gob_sesion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.sesion_id AS TEXT) AS rid,
               json_object('sesion_id', OLD.sesion_id, 'organo_id', OLD.organo_id, 'clase', OLD.clase, 'modalidad', OLD.modalidad, 'inicio', OLD.inicio, 'fin', OLD.fin, 'socios_habilitados', OLD.socios_habilitados, 'presentes', OLD.presentes, 'quorum', OLD.quorum, 'convocatoria_numero', OLD.convocatoria_numero) AS ant, json_object('sesion_id', NEW.sesion_id, 'organo_id', NEW.organo_id, 'clase', NEW.clase, 'modalidad', NEW.modalidad, 'inicio', NEW.inicio, 'fin', NEW.fin, 'socios_habilitados', NEW.socios_habilitados, 'presentes', NEW.presentes, 'quorum', NEW.quorum, 'convocatoria_numero', NEW.convocatoria_numero) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_gob_sesion__aud_delete AFTER DELETE ON gob_sesion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'gob_sesion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|gob_sesion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.sesion_id AS TEXT) AS rid,
               json_object('sesion_id', OLD.sesion_id, 'organo_id', OLD.organo_id, 'clase', OLD.clase, 'modalidad', OLD.modalidad, 'inicio', OLD.inicio, 'fin', OLD.fin, 'socios_habilitados', OLD.socios_habilitados, 'presentes', OLD.presentes, 'quorum', OLD.quorum, 'convocatoria_numero', OLD.convocatoria_numero) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_gob_resolucion_organo__aud_insert AFTER INSERT ON gob_resolucion_organo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'gob_resolucion_organo', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|gob_resolucion_organo|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.resolucion_id AS TEXT) AS rid,
               NULL AS ant, json_object('resolucion_id', NEW.resolucion_id, 'sesion_id', NEW.sesion_id, 'numero', NEW.numero, 'materia', NEW.materia, 'texto', NEW.texto, 'votos_favor', NEW.votos_favor, 'votos_contra', NEW.votos_contra, 'abstenciones', NEW.abstenciones, 'voto_secreto', NEW.voto_secreto, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_gob_resolucion_organo__aud_update AFTER UPDATE ON gob_resolucion_organo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'gob_resolucion_organo', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|gob_resolucion_organo|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.resolucion_id AS TEXT) AS rid,
               json_object('resolucion_id', OLD.resolucion_id, 'sesion_id', OLD.sesion_id, 'numero', OLD.numero, 'materia', OLD.materia, 'texto', OLD.texto, 'votos_favor', OLD.votos_favor, 'votos_contra', OLD.votos_contra, 'abstenciones', OLD.abstenciones, 'voto_secreto', OLD.voto_secreto, 'archivo_id', OLD.archivo_id) AS ant, json_object('resolucion_id', NEW.resolucion_id, 'sesion_id', NEW.sesion_id, 'numero', NEW.numero, 'materia', NEW.materia, 'texto', NEW.texto, 'votos_favor', NEW.votos_favor, 'votos_contra', NEW.votos_contra, 'abstenciones', NEW.abstenciones, 'voto_secreto', NEW.voto_secreto, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_gob_resolucion_organo__aud_delete AFTER DELETE ON gob_resolucion_organo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'gob_resolucion_organo', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|gob_resolucion_organo|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.resolucion_id AS TEXT) AS rid,
               json_object('resolucion_id', OLD.resolucion_id, 'sesion_id', OLD.sesion_id, 'numero', OLD.numero, 'materia', OLD.materia, 'texto', OLD.texto, 'votos_favor', OLD.votos_favor, 'votos_contra', OLD.votos_contra, 'abstenciones', OLD.abstenciones, 'voto_secreto', OLD.voto_secreto, 'archivo_id', OLD.archivo_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_persona__aud_insert AFTER INSERT ON per_persona
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_persona', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_persona|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.persona_id AS TEXT) AS rid,
               NULL AS ant, json_object('persona_id', NEW.persona_id, 'tipo_persona', NEW.tipo_persona, 'tipo_identificacion', NEW.tipo_identificacion, 'huella_identificacion', sha256(COALESCE(NEW.identificacion, '')), 'en_registro_emprendimiento', NEW.en_registro_emprendimiento, 'es_pep', NEW.es_pep, 'registrado_en', NEW.registrado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_persona__aud_update AFTER UPDATE ON per_persona
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_persona', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_persona|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.persona_id AS TEXT) AS rid,
               json_object('persona_id', OLD.persona_id, 'tipo_persona', OLD.tipo_persona, 'tipo_identificacion', OLD.tipo_identificacion, 'huella_identificacion', sha256(COALESCE(OLD.identificacion, '')), 'en_registro_emprendimiento', OLD.en_registro_emprendimiento, 'es_pep', OLD.es_pep, 'registrado_en', OLD.registrado_en) AS ant, json_object('persona_id', NEW.persona_id, 'tipo_persona', NEW.tipo_persona, 'tipo_identificacion', NEW.tipo_identificacion, 'huella_identificacion', sha256(COALESCE(NEW.identificacion, '')), 'en_registro_emprendimiento', NEW.en_registro_emprendimiento, 'es_pep', NEW.es_pep, 'registrado_en', NEW.registrado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_persona__aud_delete AFTER DELETE ON per_persona
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_persona', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_persona|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.persona_id AS TEXT) AS rid,
               json_object('persona_id', OLD.persona_id, 'tipo_persona', OLD.tipo_persona, 'tipo_identificacion', OLD.tipo_identificacion, 'huella_identificacion', sha256(COALESCE(OLD.identificacion, '')), 'en_registro_emprendimiento', OLD.en_registro_emprendimiento, 'es_pep', OLD.es_pep, 'registrado_en', OLD.registrado_en) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_socio__aud_insert AFTER INSERT ON per_socio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_socio', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_socio|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.socio_id AS TEXT) AS rid,
               NULL AS ant, json_object('socio_id', NEW.socio_id, 'persona_id', NEW.persona_id, 'numero_socio', NEW.numero_socio, 'fecha_ingreso', NEW.fecha_ingreso, 'fecha_salida', NEW.fecha_salida, 'motivo_salida', NEW.motivo_salida, 'estado', NEW.estado, 'es_fundador', NEW.es_fundador) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_socio__aud_update AFTER UPDATE ON per_socio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_socio', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_socio|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.socio_id AS TEXT) AS rid,
               json_object('socio_id', OLD.socio_id, 'persona_id', OLD.persona_id, 'numero_socio', OLD.numero_socio, 'fecha_ingreso', OLD.fecha_ingreso, 'fecha_salida', OLD.fecha_salida, 'motivo_salida', OLD.motivo_salida, 'estado', OLD.estado, 'es_fundador', OLD.es_fundador) AS ant, json_object('socio_id', NEW.socio_id, 'persona_id', NEW.persona_id, 'numero_socio', NEW.numero_socio, 'fecha_ingreso', NEW.fecha_ingreso, 'fecha_salida', NEW.fecha_salida, 'motivo_salida', NEW.motivo_salida, 'estado', NEW.estado, 'es_fundador', NEW.es_fundador) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_socio__aud_delete AFTER DELETE ON per_socio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_socio', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_socio|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.socio_id AS TEXT) AS rid,
               json_object('socio_id', OLD.socio_id, 'persona_id', OLD.persona_id, 'numero_socio', OLD.numero_socio, 'fecha_ingreso', OLD.fecha_ingreso, 'fecha_salida', OLD.fecha_salida, 'motivo_salida', OLD.motivo_salida, 'estado', OLD.estado, 'es_fundador', OLD.es_fundador) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_empleado__aud_insert AFTER INSERT ON per_empleado
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_empleado', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_empleado|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.empleado_id AS TEXT) AS rid,
               NULL AS ant, json_object('empleado_id', NEW.empleado_id, 'persona_id', NEW.persona_id, 'cargo', NEW.cargo, 'sueldo_mensual', NEW.sueldo_mensual, 'afiliado_iess', NEW.afiliado_iess, 'fecha_ingreso', NEW.fecha_ingreso, 'fecha_salida', NEW.fecha_salida) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_empleado__aud_update AFTER UPDATE ON per_empleado
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_empleado', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_empleado|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.empleado_id AS TEXT) AS rid,
               json_object('empleado_id', OLD.empleado_id, 'persona_id', OLD.persona_id, 'cargo', OLD.cargo, 'sueldo_mensual', OLD.sueldo_mensual, 'afiliado_iess', OLD.afiliado_iess, 'fecha_ingreso', OLD.fecha_ingreso, 'fecha_salida', OLD.fecha_salida) AS ant, json_object('empleado_id', NEW.empleado_id, 'persona_id', NEW.persona_id, 'cargo', NEW.cargo, 'sueldo_mensual', NEW.sueldo_mensual, 'afiliado_iess', NEW.afiliado_iess, 'fecha_ingreso', NEW.fecha_ingreso, 'fecha_salida', NEW.fecha_salida) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_empleado__aud_delete AFTER DELETE ON per_empleado
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_empleado', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_empleado|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.empleado_id AS TEXT) AS rid,
               json_object('empleado_id', OLD.empleado_id, 'persona_id', OLD.persona_id, 'cargo', OLD.cargo, 'sueldo_mensual', OLD.sueldo_mensual, 'afiliado_iess', OLD.afiliado_iess, 'fecha_ingreso', OLD.fecha_ingreso, 'fecha_salida', OLD.fecha_salida) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_proveedor__aud_insert AFTER INSERT ON per_proveedor
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_proveedor', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_proveedor|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.proveedor_id AS TEXT) AS rid,
               NULL AS ant, json_object('proveedor_id', NEW.proveedor_id, 'persona_id', NEW.persona_id, 'bien_o_servicio', NEW.bien_o_servicio, 'es_fondeador', NEW.es_fondeador, 'estado', NEW.estado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_proveedor__aud_update AFTER UPDATE ON per_proveedor
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_proveedor', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_proveedor|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.proveedor_id AS TEXT) AS rid,
               json_object('proveedor_id', OLD.proveedor_id, 'persona_id', OLD.persona_id, 'bien_o_servicio', OLD.bien_o_servicio, 'es_fondeador', OLD.es_fondeador, 'estado', OLD.estado) AS ant, json_object('proveedor_id', NEW.proveedor_id, 'persona_id', NEW.persona_id, 'bien_o_servicio', NEW.bien_o_servicio, 'es_fondeador', NEW.es_fondeador, 'estado', NEW.estado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_proveedor__aud_delete AFTER DELETE ON per_proveedor
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_proveedor', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_proveedor|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.proveedor_id AS TEXT) AS rid,
               json_object('proveedor_id', OLD.proveedor_id, 'persona_id', OLD.persona_id, 'bien_o_servicio', OLD.bien_o_servicio, 'es_fondeador', OLD.es_fondeador, 'estado', OLD.estado) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_persona_direccion__aud_insert AFTER INSERT ON per_persona_direccion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_persona_direccion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_persona_direccion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.direccion_id AS TEXT) AS rid,
               NULL AS ant, json_object('direccion_id', NEW.direccion_id, 'persona_id', NEW.persona_id, 'parroquia_id', NEW.parroquia_id, 'tipo', NEW.tipo, 'huella_direccion', sha256(COALESCE(NEW.direccion, '')), 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_persona_direccion__aud_update AFTER UPDATE ON per_persona_direccion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_persona_direccion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_persona_direccion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.direccion_id AS TEXT) AS rid,
               json_object('direccion_id', OLD.direccion_id, 'persona_id', OLD.persona_id, 'parroquia_id', OLD.parroquia_id, 'tipo', OLD.tipo, 'huella_direccion', sha256(COALESCE(OLD.direccion, '')), 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta) AS ant, json_object('direccion_id', NEW.direccion_id, 'persona_id', NEW.persona_id, 'parroquia_id', NEW.parroquia_id, 'tipo', NEW.tipo, 'huella_direccion', sha256(COALESCE(NEW.direccion, '')), 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_persona_direccion__aud_delete AFTER DELETE ON per_persona_direccion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_persona_direccion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_persona_direccion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.direccion_id AS TEXT) AS rid,
               json_object('direccion_id', OLD.direccion_id, 'persona_id', OLD.persona_id, 'parroquia_id', OLD.parroquia_id, 'tipo', OLD.tipo, 'huella_direccion', sha256(COALESCE(OLD.direccion, '')), 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_persona_contacto__aud_insert AFTER INSERT ON per_persona_contacto
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_persona_contacto', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_persona_contacto|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.contacto_id AS TEXT) AS rid,
               NULL AS ant, json_object('contacto_id', NEW.contacto_id, 'persona_id', NEW.persona_id, 'tipo', NEW.tipo, 'huella_valor', sha256(COALESCE(NEW.valor, '')), 'principal', NEW.principal) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_persona_contacto__aud_update AFTER UPDATE ON per_persona_contacto
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_persona_contacto', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_persona_contacto|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.contacto_id AS TEXT) AS rid,
               json_object('contacto_id', OLD.contacto_id, 'persona_id', OLD.persona_id, 'tipo', OLD.tipo, 'huella_valor', sha256(COALESCE(OLD.valor, '')), 'principal', OLD.principal) AS ant, json_object('contacto_id', NEW.contacto_id, 'persona_id', NEW.persona_id, 'tipo', NEW.tipo, 'huella_valor', sha256(COALESCE(NEW.valor, '')), 'principal', NEW.principal) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_persona_contacto__aud_delete AFTER DELETE ON per_persona_contacto
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_persona_contacto', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_persona_contacto|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.contacto_id AS TEXT) AS rid,
               json_object('contacto_id', OLD.contacto_id, 'persona_id', OLD.persona_id, 'tipo', OLD.tipo, 'huella_valor', sha256(COALESCE(OLD.valor, '')), 'principal', OLD.principal) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_tipo_relacion__aud_insert AFTER INSERT ON per_tipo_relacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_tipo_relacion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_tipo_relacion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.tipo_relacion_id AS TEXT) AS rid,
               NULL AS ant, json_object('tipo_relacion_id', NEW.tipo_relacion_id, 'codigo', NEW.codigo, 'grado_maximo', NEW.grado_maximo) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_tipo_relacion__aud_update AFTER UPDATE ON per_tipo_relacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_tipo_relacion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_tipo_relacion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.tipo_relacion_id AS TEXT) AS rid,
               json_object('tipo_relacion_id', OLD.tipo_relacion_id, 'codigo', OLD.codigo, 'grado_maximo', OLD.grado_maximo) AS ant, json_object('tipo_relacion_id', NEW.tipo_relacion_id, 'codigo', NEW.codigo, 'grado_maximo', NEW.grado_maximo) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_tipo_relacion__aud_delete AFTER DELETE ON per_tipo_relacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_tipo_relacion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_tipo_relacion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.tipo_relacion_id AS TEXT) AS rid,
               json_object('tipo_relacion_id', OLD.tipo_relacion_id, 'codigo', OLD.codigo, 'grado_maximo', OLD.grado_maximo) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_persona_relacion__aud_insert AFTER INSERT ON per_persona_relacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_persona_relacion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_persona_relacion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.relacion_id AS TEXT) AS rid,
               NULL AS ant, json_object('relacion_id', NEW.relacion_id, 'persona_origen_id', NEW.persona_origen_id, 'persona_destino_id', NEW.persona_destino_id, 'tipo_relacion_id', NEW.tipo_relacion_id, 'grado', NEW.grado, 'porcentaje', NEW.porcentaje, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_persona_relacion__aud_update AFTER UPDATE ON per_persona_relacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_persona_relacion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_persona_relacion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.relacion_id AS TEXT) AS rid,
               json_object('relacion_id', OLD.relacion_id, 'persona_origen_id', OLD.persona_origen_id, 'persona_destino_id', OLD.persona_destino_id, 'tipo_relacion_id', OLD.tipo_relacion_id, 'grado', OLD.grado, 'porcentaje', OLD.porcentaje, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta) AS ant, json_object('relacion_id', NEW.relacion_id, 'persona_origen_id', NEW.persona_origen_id, 'persona_destino_id', NEW.persona_destino_id, 'tipo_relacion_id', NEW.tipo_relacion_id, 'grado', NEW.grado, 'porcentaje', NEW.porcentaje, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_persona_relacion__aud_delete AFTER DELETE ON per_persona_relacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_persona_relacion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_persona_relacion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.relacion_id AS TEXT) AS rid,
               json_object('relacion_id', OLD.relacion_id, 'persona_origen_id', OLD.persona_origen_id, 'persona_destino_id', OLD.persona_destino_id, 'tipo_relacion_id', OLD.tipo_relacion_id, 'grado', OLD.grado, 'porcentaje', OLD.porcentaje, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_consentimiento_datos__aud_insert AFTER INSERT ON per_consentimiento_datos
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_consentimiento_datos', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_consentimiento_datos|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.consentimiento_id AS TEXT) AS rid,
               NULL AS ant, json_object('consentimiento_id', NEW.consentimiento_id, 'persona_id', NEW.persona_id, 'finalidad', NEW.finalidad, 'otorgado', NEW.otorgado, 'fecha', NEW.fecha, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_consentimiento_datos__aud_update AFTER UPDATE ON per_consentimiento_datos
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_consentimiento_datos', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_consentimiento_datos|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.consentimiento_id AS TEXT) AS rid,
               json_object('consentimiento_id', OLD.consentimiento_id, 'persona_id', OLD.persona_id, 'finalidad', OLD.finalidad, 'otorgado', OLD.otorgado, 'fecha', OLD.fecha, 'archivo_id', OLD.archivo_id) AS ant, json_object('consentimiento_id', NEW.consentimiento_id, 'persona_id', NEW.persona_id, 'finalidad', NEW.finalidad, 'otorgado', NEW.otorgado, 'fecha', NEW.fecha, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_consentimiento_datos__aud_delete AFTER DELETE ON per_consentimiento_datos
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_consentimiento_datos', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_consentimiento_datos|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.consentimiento_id AS TEXT) AS rid,
               json_object('consentimiento_id', OLD.consentimiento_id, 'persona_id', OLD.persona_id, 'finalidad', OLD.finalidad, 'otorgado', OLD.otorgado, 'fecha', OLD.fecha, 'archivo_id', OLD.archivo_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_verificacion_vinculo__aud_insert AFTER INSERT ON per_verificacion_vinculo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_verificacion_vinculo', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_verificacion_vinculo|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.verificacion_vinculo_id AS TEXT) AS rid,
               NULL AS ant, json_object('verificacion_vinculo_id', NEW.verificacion_vinculo_id, 'socio_id', NEW.socio_id, 'vinculo_id', NEW.vinculo_id, 'evidencia', NEW.evidencia, 'archivo_id', NEW.archivo_id, 'certificado_por', NEW.certificado_por, 'fecha', NEW.fecha, 'proxima_revision', NEW.proxima_revision) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_verificacion_vinculo__aud_update AFTER UPDATE ON per_verificacion_vinculo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_verificacion_vinculo', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_verificacion_vinculo|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.verificacion_vinculo_id AS TEXT) AS rid,
               json_object('verificacion_vinculo_id', OLD.verificacion_vinculo_id, 'socio_id', OLD.socio_id, 'vinculo_id', OLD.vinculo_id, 'evidencia', OLD.evidencia, 'archivo_id', OLD.archivo_id, 'certificado_por', OLD.certificado_por, 'fecha', OLD.fecha, 'proxima_revision', OLD.proxima_revision) AS ant, json_object('verificacion_vinculo_id', NEW.verificacion_vinculo_id, 'socio_id', NEW.socio_id, 'vinculo_id', NEW.vinculo_id, 'evidencia', NEW.evidencia, 'archivo_id', NEW.archivo_id, 'certificado_por', NEW.certificado_por, 'fecha', NEW.fecha, 'proxima_revision', NEW.proxima_revision) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_verificacion_vinculo__aud_delete AFTER DELETE ON per_verificacion_vinculo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_verificacion_vinculo', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_verificacion_vinculo|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.verificacion_vinculo_id AS TEXT) AS rid,
               json_object('verificacion_vinculo_id', OLD.verificacion_vinculo_id, 'socio_id', OLD.socio_id, 'vinculo_id', OLD.vinculo_id, 'evidencia', OLD.evidencia, 'archivo_id', OLD.archivo_id, 'certificado_por', OLD.certificado_por, 'fecha', OLD.fecha, 'proxima_revision', OLD.proxima_revision) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_socio_estado_hist__aud_insert AFTER INSERT ON per_socio_estado_hist
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_socio_estado_hist', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_socio_estado_hist|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.hist_id AS TEXT) AS rid,
               NULL AS ant, json_object('hist_id', NEW.hist_id, 'socio_id', NEW.socio_id, 'estado_anterior', NEW.estado_anterior, 'estado_nuevo', NEW.estado_nuevo, 'causa', NEW.causa, 'fecha_solicitud', NEW.fecha_solicitud, 'fecha_efecto', NEW.fecha_efecto, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_socio_estado_hist__aud_update AFTER UPDATE ON per_socio_estado_hist
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_socio_estado_hist', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_socio_estado_hist|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.hist_id AS TEXT) AS rid,
               json_object('hist_id', OLD.hist_id, 'socio_id', OLD.socio_id, 'estado_anterior', OLD.estado_anterior, 'estado_nuevo', OLD.estado_nuevo, 'causa', OLD.causa, 'fecha_solicitud', OLD.fecha_solicitud, 'fecha_efecto', OLD.fecha_efecto, 'resolucion_id', OLD.resolucion_id) AS ant, json_object('hist_id', NEW.hist_id, 'socio_id', NEW.socio_id, 'estado_anterior', NEW.estado_anterior, 'estado_nuevo', NEW.estado_nuevo, 'causa', NEW.causa, 'fecha_solicitud', NEW.fecha_solicitud, 'fecha_efecto', NEW.fecha_efecto, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_socio_estado_hist__aud_delete AFTER DELETE ON per_socio_estado_hist
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_socio_estado_hist', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_socio_estado_hist|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.hist_id AS TEXT) AS rid,
               json_object('hist_id', OLD.hist_id, 'socio_id', OLD.socio_id, 'estado_anterior', OLD.estado_anterior, 'estado_nuevo', OLD.estado_nuevo, 'causa', OLD.causa, 'fecha_solicitud', OLD.fecha_solicitud, 'fecha_efecto', OLD.fecha_efecto, 'resolucion_id', OLD.resolucion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_concepto_cargo__aud_insert AFTER INSERT ON per_concepto_cargo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_concepto_cargo', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_concepto_cargo|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.concepto_id AS TEXT) AS rid,
               NULL AS ant, json_object('concepto_id', NEW.concepto_id, 'codigo', NEW.codigo, 'tipo_valor', NEW.tipo_valor, 'valor', NEW.valor, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_concepto_cargo__aud_update AFTER UPDATE ON per_concepto_cargo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_concepto_cargo', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_concepto_cargo|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.concepto_id AS TEXT) AS rid,
               json_object('concepto_id', OLD.concepto_id, 'codigo', OLD.codigo, 'tipo_valor', OLD.tipo_valor, 'valor', OLD.valor, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'resolucion_id', OLD.resolucion_id) AS ant, json_object('concepto_id', NEW.concepto_id, 'codigo', NEW.codigo, 'tipo_valor', NEW.tipo_valor, 'valor', NEW.valor, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_concepto_cargo__aud_delete AFTER DELETE ON per_concepto_cargo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_concepto_cargo', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_concepto_cargo|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.concepto_id AS TEXT) AS rid,
               json_object('concepto_id', OLD.concepto_id, 'codigo', OLD.codigo, 'tipo_valor', OLD.tipo_valor, 'valor', OLD.valor, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'resolucion_id', OLD.resolucion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_cargo_socio__aud_insert AFTER INSERT ON per_cargo_socio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_cargo_socio', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_cargo_socio|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.cargo_socio_id AS TEXT) AS rid,
               NULL AS ant, json_object('cargo_socio_id', NEW.cargo_socio_id, 'socio_id', NEW.socio_id, 'concepto_id', NEW.concepto_id, 'sesion_id', NEW.sesion_id, 'fecha', NEW.fecha, 'valor', NEW.valor, 'pagado', NEW.pagado, 'estado', NEW.estado, 'resolucion_condonacion_id', NEW.resolucion_condonacion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_cargo_socio__aud_update AFTER UPDATE ON per_cargo_socio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_cargo_socio', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_cargo_socio|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.cargo_socio_id AS TEXT) AS rid,
               json_object('cargo_socio_id', OLD.cargo_socio_id, 'socio_id', OLD.socio_id, 'concepto_id', OLD.concepto_id, 'sesion_id', OLD.sesion_id, 'fecha', OLD.fecha, 'valor', OLD.valor, 'pagado', OLD.pagado, 'estado', OLD.estado, 'resolucion_condonacion_id', OLD.resolucion_condonacion_id) AS ant, json_object('cargo_socio_id', NEW.cargo_socio_id, 'socio_id', NEW.socio_id, 'concepto_id', NEW.concepto_id, 'sesion_id', NEW.sesion_id, 'fecha', NEW.fecha, 'valor', NEW.valor, 'pagado', NEW.pagado, 'estado', NEW.estado, 'resolucion_condonacion_id', NEW.resolucion_condonacion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_cargo_socio__aud_delete AFTER DELETE ON per_cargo_socio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_cargo_socio', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_cargo_socio|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.cargo_socio_id AS TEXT) AS rid,
               json_object('cargo_socio_id', OLD.cargo_socio_id, 'socio_id', OLD.socio_id, 'concepto_id', OLD.concepto_id, 'sesion_id', OLD.sesion_id, 'fecha', OLD.fecha, 'valor', OLD.valor, 'pagado', OLD.pagado, 'estado', OLD.estado, 'resolucion_condonacion_id', OLD.resolucion_condonacion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_liquidacion_haberes__aud_insert AFTER INSERT ON per_liquidacion_haberes
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_liquidacion_haberes', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_liquidacion_haberes|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.liquidacion_id AS TEXT) AS rid,
               NULL AS ant, json_object('liquidacion_id', NEW.liquidacion_id, 'socio_id', NEW.socio_id, 'fecha_perdida_calidad', NEW.fecha_perdida_calidad, 'saldo_ahorro', NEW.saldo_ahorro, 'interes_pendiente', NEW.interes_pendiente, 'deudas_compensadas', NEW.deudas_compensadas, 'valor_neto', NEW.valor_neto, 'fecha_limite', NEW.fecha_limite, 'fecha_pago', NEW.fecha_pago, 'transaccion_id', NEW.transaccion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_liquidacion_haberes__aud_update AFTER UPDATE ON per_liquidacion_haberes
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_liquidacion_haberes', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_liquidacion_haberes|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.liquidacion_id AS TEXT) AS rid,
               json_object('liquidacion_id', OLD.liquidacion_id, 'socio_id', OLD.socio_id, 'fecha_perdida_calidad', OLD.fecha_perdida_calidad, 'saldo_ahorro', OLD.saldo_ahorro, 'interes_pendiente', OLD.interes_pendiente, 'deudas_compensadas', OLD.deudas_compensadas, 'valor_neto', OLD.valor_neto, 'fecha_limite', OLD.fecha_limite, 'fecha_pago', OLD.fecha_pago, 'transaccion_id', OLD.transaccion_id) AS ant, json_object('liquidacion_id', NEW.liquidacion_id, 'socio_id', NEW.socio_id, 'fecha_perdida_calidad', NEW.fecha_perdida_calidad, 'saldo_ahorro', NEW.saldo_ahorro, 'interes_pendiente', NEW.interes_pendiente, 'deudas_compensadas', NEW.deudas_compensadas, 'valor_neto', NEW.valor_neto, 'fecha_limite', NEW.fecha_limite, 'fecha_pago', NEW.fecha_pago, 'transaccion_id', NEW.transaccion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_per_liquidacion_haberes__aud_delete AFTER DELETE ON per_liquidacion_haberes
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'per_liquidacion_haberes', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|per_liquidacion_haberes|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.liquidacion_id AS TEXT) AS rid,
               json_object('liquidacion_id', OLD.liquidacion_id, 'socio_id', OLD.socio_id, 'fecha_perdida_calidad', OLD.fecha_perdida_calidad, 'saldo_ahorro', OLD.saldo_ahorro, 'interes_pendiente', OLD.interes_pendiente, 'deudas_compensadas', OLD.deudas_compensadas, 'valor_neto', OLD.valor_neto, 'fecha_limite', OLD.fecha_limite, 'fecha_pago', OLD.fecha_pago, 'transaccion_id', OLD.transaccion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aho_cuenta_ahorro__aud_insert AFTER INSERT ON aho_cuenta_ahorro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_cuenta_ahorro', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_cuenta_ahorro|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.cuenta_ahorro_id AS TEXT) AS rid,
               NULL AS ant, json_object('cuenta_ahorro_id', NEW.cuenta_ahorro_id, 'socio_id', NEW.socio_id, 'numero_cuenta', NEW.numero_cuenta, 'tipo_cuenta', NEW.tipo_cuenta, 'tipo_deposito', NEW.tipo_deposito, 'fecha_apertura', NEW.fecha_apertura, 'saldo_contable', NEW.saldo_contable, 'saldo_bloqueado', NEW.saldo_bloqueado, 'interes_acumulado', NEW.interes_acumulado, 'saldo_promedio_mes', NEW.saldo_promedio_mes, 'fecha_ultimo_movimiento', NEW.fecha_ultimo_movimiento, 'estado', NEW.estado, 'fecha_cierre', NEW.fecha_cierre, 'causal_cierre', NEW.causal_cierre) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aho_cuenta_ahorro__aud_update AFTER UPDATE ON aho_cuenta_ahorro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_cuenta_ahorro', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_cuenta_ahorro|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.cuenta_ahorro_id AS TEXT) AS rid,
               json_object('cuenta_ahorro_id', OLD.cuenta_ahorro_id, 'socio_id', OLD.socio_id, 'numero_cuenta', OLD.numero_cuenta, 'tipo_cuenta', OLD.tipo_cuenta, 'tipo_deposito', OLD.tipo_deposito, 'fecha_apertura', OLD.fecha_apertura, 'saldo_contable', OLD.saldo_contable, 'saldo_bloqueado', OLD.saldo_bloqueado, 'interes_acumulado', OLD.interes_acumulado, 'saldo_promedio_mes', OLD.saldo_promedio_mes, 'fecha_ultimo_movimiento', OLD.fecha_ultimo_movimiento, 'estado', OLD.estado, 'fecha_cierre', OLD.fecha_cierre, 'causal_cierre', OLD.causal_cierre) AS ant, json_object('cuenta_ahorro_id', NEW.cuenta_ahorro_id, 'socio_id', NEW.socio_id, 'numero_cuenta', NEW.numero_cuenta, 'tipo_cuenta', NEW.tipo_cuenta, 'tipo_deposito', NEW.tipo_deposito, 'fecha_apertura', NEW.fecha_apertura, 'saldo_contable', NEW.saldo_contable, 'saldo_bloqueado', NEW.saldo_bloqueado, 'interes_acumulado', NEW.interes_acumulado, 'saldo_promedio_mes', NEW.saldo_promedio_mes, 'fecha_ultimo_movimiento', NEW.fecha_ultimo_movimiento, 'estado', NEW.estado, 'fecha_cierre', NEW.fecha_cierre, 'causal_cierre', NEW.causal_cierre) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aho_cuenta_ahorro__aud_delete AFTER DELETE ON aho_cuenta_ahorro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_cuenta_ahorro', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_cuenta_ahorro|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.cuenta_ahorro_id AS TEXT) AS rid,
               json_object('cuenta_ahorro_id', OLD.cuenta_ahorro_id, 'socio_id', OLD.socio_id, 'numero_cuenta', OLD.numero_cuenta, 'tipo_cuenta', OLD.tipo_cuenta, 'tipo_deposito', OLD.tipo_deposito, 'fecha_apertura', OLD.fecha_apertura, 'saldo_contable', OLD.saldo_contable, 'saldo_bloqueado', OLD.saldo_bloqueado, 'interes_acumulado', OLD.interes_acumulado, 'saldo_promedio_mes', OLD.saldo_promedio_mes, 'fecha_ultimo_movimiento', OLD.fecha_ultimo_movimiento, 'estado', OLD.estado, 'fecha_cierre', OLD.fecha_cierre, 'causal_cierre', OLD.causal_cierre) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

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

CREATE TRIGGER trg_aho_interes_ahorro_diario__aud_insert AFTER INSERT ON aho_interes_ahorro_diario
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_interes_ahorro_diario', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_interes_ahorro_diario|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.devengo_id AS TEXT) AS rid,
               NULL AS ant, json_object('devengo_id', NEW.devengo_id, 'cuenta_ahorro_id', NEW.cuenta_ahorro_id, 'fecha', NEW.fecha, 'saldo_base', NEW.saldo_base, 'tasa', NEW.tasa, 'base_dias', NEW.base_dias, 'interes', NEW.interes, 'capitalizacion_id', NEW.capitalizacion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aho_interes_ahorro_diario__aud_update AFTER UPDATE ON aho_interes_ahorro_diario
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_interes_ahorro_diario', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_interes_ahorro_diario|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.devengo_id AS TEXT) AS rid,
               json_object('devengo_id', OLD.devengo_id, 'cuenta_ahorro_id', OLD.cuenta_ahorro_id, 'fecha', OLD.fecha, 'saldo_base', OLD.saldo_base, 'tasa', OLD.tasa, 'base_dias', OLD.base_dias, 'interes', OLD.interes, 'capitalizacion_id', OLD.capitalizacion_id) AS ant, json_object('devengo_id', NEW.devengo_id, 'cuenta_ahorro_id', NEW.cuenta_ahorro_id, 'fecha', NEW.fecha, 'saldo_base', NEW.saldo_base, 'tasa', NEW.tasa, 'base_dias', NEW.base_dias, 'interes', NEW.interes, 'capitalizacion_id', NEW.capitalizacion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aho_interes_ahorro_diario__aud_delete AFTER DELETE ON aho_interes_ahorro_diario
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_interes_ahorro_diario', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_interes_ahorro_diario|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.devengo_id AS TEXT) AS rid,
               json_object('devengo_id', OLD.devengo_id, 'cuenta_ahorro_id', OLD.cuenta_ahorro_id, 'fecha', OLD.fecha, 'saldo_base', OLD.saldo_base, 'tasa', OLD.tasa, 'base_dias', OLD.base_dias, 'interes', OLD.interes, 'capitalizacion_id', OLD.capitalizacion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aho_capitalizacion_ahorro__aud_insert AFTER INSERT ON aho_capitalizacion_ahorro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_capitalizacion_ahorro', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_capitalizacion_ahorro|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.capitalizacion_id AS TEXT) AS rid,
               NULL AS ant, json_object('capitalizacion_id', NEW.capitalizacion_id, 'cuenta_ahorro_id', NEW.cuenta_ahorro_id, 'periodo', NEW.periodo, 'interes_total', NEW.interes_total, 'movimiento_id', NEW.movimiento_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aho_capitalizacion_ahorro__aud_update AFTER UPDATE ON aho_capitalizacion_ahorro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_capitalizacion_ahorro', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_capitalizacion_ahorro|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.capitalizacion_id AS TEXT) AS rid,
               json_object('capitalizacion_id', OLD.capitalizacion_id, 'cuenta_ahorro_id', OLD.cuenta_ahorro_id, 'periodo', OLD.periodo, 'interes_total', OLD.interes_total, 'movimiento_id', OLD.movimiento_id) AS ant, json_object('capitalizacion_id', NEW.capitalizacion_id, 'cuenta_ahorro_id', NEW.cuenta_ahorro_id, 'periodo', NEW.periodo, 'interes_total', NEW.interes_total, 'movimiento_id', NEW.movimiento_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aho_capitalizacion_ahorro__aud_delete AFTER DELETE ON aho_capitalizacion_ahorro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_capitalizacion_ahorro', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_capitalizacion_ahorro|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.capitalizacion_id AS TEXT) AS rid,
               json_object('capitalizacion_id', OLD.capitalizacion_id, 'cuenta_ahorro_id', OLD.cuenta_ahorro_id, 'periodo', OLD.periodo, 'interes_total', OLD.interes_total, 'movimiento_id', OLD.movimiento_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aho_corte_cuenta_ahorro__aud_insert AFTER INSERT ON aho_corte_cuenta_ahorro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_corte_cuenta_ahorro', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_corte_cuenta_ahorro|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.cuenta_ahorro_id || '|' || NEW.fecha_corte AS TEXT) AS rid,
               NULL AS ant, json_object('cuenta_ahorro_id', NEW.cuenta_ahorro_id, 'fecha_corte', NEW.fecha_corte, 'periodo_contable_id', NEW.periodo_contable_id, 'saldo_inicial', NEW.saldo_inicial, 'valor_ingresos', NEW.valor_ingresos, 'valor_egresos', NEW.valor_egresos, 'numero_ingresos', NEW.numero_ingresos, 'numero_egresos', NEW.numero_egresos, 'saldo_final', NEW.saldo_final, 'interes_por_pagar', NEW.interes_por_pagar, 'tasa_vigente', NEW.tasa_vigente, 'fecha_ultima_transaccion', NEW.fecha_ultima_transaccion, 'estado_operacion', NEW.estado_operacion, 'estado_cuenta', NEW.estado_cuenta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aho_corte_cuenta_ahorro__aud_update AFTER UPDATE ON aho_corte_cuenta_ahorro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_corte_cuenta_ahorro', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_corte_cuenta_ahorro|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.cuenta_ahorro_id || '|' || NEW.fecha_corte AS TEXT) AS rid,
               json_object('cuenta_ahorro_id', OLD.cuenta_ahorro_id, 'fecha_corte', OLD.fecha_corte, 'periodo_contable_id', OLD.periodo_contable_id, 'saldo_inicial', OLD.saldo_inicial, 'valor_ingresos', OLD.valor_ingresos, 'valor_egresos', OLD.valor_egresos, 'numero_ingresos', OLD.numero_ingresos, 'numero_egresos', OLD.numero_egresos, 'saldo_final', OLD.saldo_final, 'interes_por_pagar', OLD.interes_por_pagar, 'tasa_vigente', OLD.tasa_vigente, 'fecha_ultima_transaccion', OLD.fecha_ultima_transaccion, 'estado_operacion', OLD.estado_operacion, 'estado_cuenta', OLD.estado_cuenta) AS ant, json_object('cuenta_ahorro_id', NEW.cuenta_ahorro_id, 'fecha_corte', NEW.fecha_corte, 'periodo_contable_id', NEW.periodo_contable_id, 'saldo_inicial', NEW.saldo_inicial, 'valor_ingresos', NEW.valor_ingresos, 'valor_egresos', NEW.valor_egresos, 'numero_ingresos', NEW.numero_ingresos, 'numero_egresos', NEW.numero_egresos, 'saldo_final', NEW.saldo_final, 'interes_por_pagar', NEW.interes_por_pagar, 'tasa_vigente', NEW.tasa_vigente, 'fecha_ultima_transaccion', NEW.fecha_ultima_transaccion, 'estado_operacion', NEW.estado_operacion, 'estado_cuenta', NEW.estado_cuenta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aho_corte_cuenta_ahorro__aud_delete AFTER DELETE ON aho_corte_cuenta_ahorro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_corte_cuenta_ahorro', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_corte_cuenta_ahorro|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.cuenta_ahorro_id || '|' || OLD.fecha_corte AS TEXT) AS rid,
               json_object('cuenta_ahorro_id', OLD.cuenta_ahorro_id, 'fecha_corte', OLD.fecha_corte, 'periodo_contable_id', OLD.periodo_contable_id, 'saldo_inicial', OLD.saldo_inicial, 'valor_ingresos', OLD.valor_ingresos, 'valor_egresos', OLD.valor_egresos, 'numero_ingresos', OLD.numero_ingresos, 'numero_egresos', OLD.numero_egresos, 'saldo_final', OLD.saldo_final, 'interes_por_pagar', OLD.interes_por_pagar, 'tasa_vigente', OLD.tasa_vigente, 'fecha_ultima_transaccion', OLD.fecha_ultima_transaccion, 'estado_operacion', OLD.estado_operacion, 'estado_cuenta', OLD.estado_cuenta) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aho_bloqueo_ahorro__aud_insert AFTER INSERT ON aho_bloqueo_ahorro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_bloqueo_ahorro', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_bloqueo_ahorro|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.bloqueo_id AS TEXT) AS rid,
               NULL AS ant, json_object('bloqueo_id', NEW.bloqueo_id, 'cuenta_ahorro_id', NEW.cuenta_ahorro_id, 'tipo', NEW.tipo, 'credito_id', NEW.credito_id, 'valor', NEW.valor, 'desde', NEW.desde, 'hasta', NEW.hasta, 'estado', NEW.estado, 'orden_numero', NEW.orden_numero, 'orden_autoridad', NEW.orden_autoridad, 'orden_recibida_en', NEW.orden_recibida_en, 'ratificacion_numero', NEW.ratificacion_numero, 'levantamiento_numero', NEW.levantamiento_numero) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aho_bloqueo_ahorro__aud_update AFTER UPDATE ON aho_bloqueo_ahorro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_bloqueo_ahorro', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_bloqueo_ahorro|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.bloqueo_id AS TEXT) AS rid,
               json_object('bloqueo_id', OLD.bloqueo_id, 'cuenta_ahorro_id', OLD.cuenta_ahorro_id, 'tipo', OLD.tipo, 'credito_id', OLD.credito_id, 'valor', OLD.valor, 'desde', OLD.desde, 'hasta', OLD.hasta, 'estado', OLD.estado, 'orden_numero', OLD.orden_numero, 'orden_autoridad', OLD.orden_autoridad, 'orden_recibida_en', OLD.orden_recibida_en, 'ratificacion_numero', OLD.ratificacion_numero, 'levantamiento_numero', OLD.levantamiento_numero) AS ant, json_object('bloqueo_id', NEW.bloqueo_id, 'cuenta_ahorro_id', NEW.cuenta_ahorro_id, 'tipo', NEW.tipo, 'credito_id', NEW.credito_id, 'valor', NEW.valor, 'desde', NEW.desde, 'hasta', NEW.hasta, 'estado', NEW.estado, 'orden_numero', NEW.orden_numero, 'orden_autoridad', NEW.orden_autoridad, 'orden_recibida_en', NEW.orden_recibida_en, 'ratificacion_numero', NEW.ratificacion_numero, 'levantamiento_numero', NEW.levantamiento_numero) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aho_bloqueo_ahorro__aud_delete AFTER DELETE ON aho_bloqueo_ahorro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aho_bloqueo_ahorro', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aho_bloqueo_ahorro|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.bloqueo_id AS TEXT) AS rid,
               json_object('bloqueo_id', OLD.bloqueo_id, 'cuenta_ahorro_id', OLD.cuenta_ahorro_id, 'tipo', OLD.tipo, 'credito_id', OLD.credito_id, 'valor', OLD.valor, 'desde', OLD.desde, 'hasta', OLD.hasta, 'estado', OLD.estado, 'orden_numero', OLD.orden_numero, 'orden_autoridad', OLD.orden_autoridad, 'orden_recibida_en', OLD.orden_recibida_en, 'ratificacion_numero', OLD.ratificacion_numero, 'levantamiento_numero', OLD.levantamiento_numero) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_segmento_credito__aud_insert AFTER INSERT ON cre_segmento_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_segmento_credito', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_segmento_credito|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.segmento_id AS TEXT) AS rid,
               NULL AS ant, json_object('segmento_id', NEW.segmento_id, 'codigo', NEW.codigo, 'nombre', NEW.nombre) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_segmento_credito__aud_update AFTER UPDATE ON cre_segmento_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_segmento_credito', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_segmento_credito|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.segmento_id AS TEXT) AS rid,
               json_object('segmento_id', OLD.segmento_id, 'codigo', OLD.codigo, 'nombre', OLD.nombre) AS ant, json_object('segmento_id', NEW.segmento_id, 'codigo', NEW.codigo, 'nombre', NEW.nombre) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_segmento_credito__aud_delete AFTER DELETE ON cre_segmento_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_segmento_credito', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_segmento_credito|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.segmento_id AS TEXT) AS rid,
               json_object('segmento_id', OLD.segmento_id, 'codigo', OLD.codigo, 'nombre', OLD.nombre) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_tasa_maxima__aud_insert AFTER INSERT ON cre_tasa_maxima
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_tasa_maxima', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_tasa_maxima|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.tasa_maxima_id AS TEXT) AS rid,
               NULL AS ant, json_object('tasa_maxima_id', NEW.tasa_maxima_id, 'segmento_id', NEW.segmento_id, 'norma_id', NEW.norma_id, 'tasa_efectiva_maxima', NEW.tasa_efectiva_maxima, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'registrado_en', NEW.registrado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_tasa_maxima__aud_update AFTER UPDATE ON cre_tasa_maxima
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_tasa_maxima', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_tasa_maxima|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.tasa_maxima_id AS TEXT) AS rid,
               json_object('tasa_maxima_id', OLD.tasa_maxima_id, 'segmento_id', OLD.segmento_id, 'norma_id', OLD.norma_id, 'tasa_efectiva_maxima', OLD.tasa_efectiva_maxima, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'registrado_en', OLD.registrado_en) AS ant, json_object('tasa_maxima_id', NEW.tasa_maxima_id, 'segmento_id', NEW.segmento_id, 'norma_id', NEW.norma_id, 'tasa_efectiva_maxima', NEW.tasa_efectiva_maxima, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'registrado_en', NEW.registrado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_tasa_maxima__aud_delete AFTER DELETE ON cre_tasa_maxima
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_tasa_maxima', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_tasa_maxima|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.tasa_maxima_id AS TEXT) AS rid,
               json_object('tasa_maxima_id', OLD.tasa_maxima_id, 'segmento_id', OLD.segmento_id, 'norma_id', OLD.norma_id, 'tasa_efectiva_maxima', OLD.tasa_efectiva_maxima, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'registrado_en', OLD.registrado_en) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_producto_credito__aud_insert AFTER INSERT ON cre_producto_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_producto_credito', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_producto_credito|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.producto_id AS TEXT) AS rid,
               NULL AS ant, json_object('producto_id', NEW.producto_id, 'segmento_id', NEW.segmento_id, 'nombre', NEW.nombre, 'metodo', NEW.metodo, 'tasa_nominal_anual', NEW.tasa_nominal_anual, 'monto_maximo', NEW.monto_maximo, 'plazo_max_meses', NEW.plazo_max_meses, 'pct_encaje', NEW.pct_encaje, 'garantes_requeridos', NEW.garantes_requeridos, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_producto_credito__aud_update AFTER UPDATE ON cre_producto_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_producto_credito', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_producto_credito|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.producto_id AS TEXT) AS rid,
               json_object('producto_id', OLD.producto_id, 'segmento_id', OLD.segmento_id, 'nombre', OLD.nombre, 'metodo', OLD.metodo, 'tasa_nominal_anual', OLD.tasa_nominal_anual, 'monto_maximo', OLD.monto_maximo, 'plazo_max_meses', OLD.plazo_max_meses, 'pct_encaje', OLD.pct_encaje, 'garantes_requeridos', OLD.garantes_requeridos, 'resolucion_id', OLD.resolucion_id) AS ant, json_object('producto_id', NEW.producto_id, 'segmento_id', NEW.segmento_id, 'nombre', NEW.nombre, 'metodo', NEW.metodo, 'tasa_nominal_anual', NEW.tasa_nominal_anual, 'monto_maximo', NEW.monto_maximo, 'plazo_max_meses', NEW.plazo_max_meses, 'pct_encaje', NEW.pct_encaje, 'garantes_requeridos', NEW.garantes_requeridos, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_producto_credito__aud_delete AFTER DELETE ON cre_producto_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_producto_credito', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_producto_credito|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.producto_id AS TEXT) AS rid,
               json_object('producto_id', OLD.producto_id, 'segmento_id', OLD.segmento_id, 'nombre', OLD.nombre, 'metodo', OLD.metodo, 'tasa_nominal_anual', OLD.tasa_nominal_anual, 'monto_maximo', OLD.monto_maximo, 'plazo_max_meses', OLD.plazo_max_meses, 'pct_encaje', OLD.pct_encaje, 'garantes_requeridos', OLD.garantes_requeridos, 'resolucion_id', OLD.resolucion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_canal_pago__aud_insert AFTER INSERT ON cre_canal_pago
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_canal_pago', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_canal_pago|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.canal_id AS TEXT) AS rid,
               NULL AS ant, json_object('canal_id', NEW.canal_id, 'codigo', NEW.codigo) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_canal_pago__aud_update AFTER UPDATE ON cre_canal_pago
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_canal_pago', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_canal_pago|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.canal_id AS TEXT) AS rid,
               json_object('canal_id', OLD.canal_id, 'codigo', OLD.codigo) AS ant, json_object('canal_id', NEW.canal_id, 'codigo', NEW.codigo) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_canal_pago__aud_delete AFTER DELETE ON cre_canal_pago
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_canal_pago', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_canal_pago|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.canal_id AS TEXT) AS rid,
               json_object('canal_id', OLD.canal_id, 'codigo', OLD.codigo) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_orden_imputacion__aud_insert AFTER INSERT ON cre_orden_imputacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_orden_imputacion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_orden_imputacion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.producto_id || '|' || NEW.canal_id || '|' || NEW.componente AS TEXT) AS rid,
               NULL AS ant, json_object('producto_id', NEW.producto_id, 'canal_id', NEW.canal_id, 'componente', NEW.componente, 'orden', NEW.orden) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_orden_imputacion__aud_update AFTER UPDATE ON cre_orden_imputacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_orden_imputacion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_orden_imputacion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.producto_id || '|' || NEW.canal_id || '|' || NEW.componente AS TEXT) AS rid,
               json_object('producto_id', OLD.producto_id, 'canal_id', OLD.canal_id, 'componente', OLD.componente, 'orden', OLD.orden) AS ant, json_object('producto_id', NEW.producto_id, 'canal_id', NEW.canal_id, 'componente', NEW.componente, 'orden', NEW.orden) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_orden_imputacion__aud_delete AFTER DELETE ON cre_orden_imputacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_orden_imputacion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_orden_imputacion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.producto_id || '|' || OLD.canal_id || '|' || OLD.componente AS TEXT) AS rid,
               json_object('producto_id', OLD.producto_id, 'canal_id', OLD.canal_id, 'componente', OLD.componente, 'orden', OLD.orden) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_solicitud_credito__aud_insert AFTER INSERT ON cre_solicitud_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_solicitud_credito', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_solicitud_credito|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.solicitud_id AS TEXT) AS rid,
               NULL AS ant, json_object('solicitud_id', NEW.solicitud_id, 'socio_id', NEW.socio_id, 'producto_id', NEW.producto_id, 'version_manual_id', NEW.version_manual_id, 'monto', NEW.monto, 'plazo_meses', NEW.plazo_meses, 'destino', NEW.destino, 'capacidad_pago', NEW.capacidad_pago, 'pct_sobre_activos', NEW.pct_sobre_activos, 'socio_es_dignatario', NEW.socio_es_dignatario, 'resolucion_id', NEW.resolucion_id, 'estado', NEW.estado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_solicitud_credito__aud_update AFTER UPDATE ON cre_solicitud_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_solicitud_credito', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_solicitud_credito|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.solicitud_id AS TEXT) AS rid,
               json_object('solicitud_id', OLD.solicitud_id, 'socio_id', OLD.socio_id, 'producto_id', OLD.producto_id, 'version_manual_id', OLD.version_manual_id, 'monto', OLD.monto, 'plazo_meses', OLD.plazo_meses, 'destino', OLD.destino, 'capacidad_pago', OLD.capacidad_pago, 'pct_sobre_activos', OLD.pct_sobre_activos, 'socio_es_dignatario', OLD.socio_es_dignatario, 'resolucion_id', OLD.resolucion_id, 'estado', OLD.estado) AS ant, json_object('solicitud_id', NEW.solicitud_id, 'socio_id', NEW.socio_id, 'producto_id', NEW.producto_id, 'version_manual_id', NEW.version_manual_id, 'monto', NEW.monto, 'plazo_meses', NEW.plazo_meses, 'destino', NEW.destino, 'capacidad_pago', NEW.capacidad_pago, 'pct_sobre_activos', NEW.pct_sobre_activos, 'socio_es_dignatario', NEW.socio_es_dignatario, 'resolucion_id', NEW.resolucion_id, 'estado', NEW.estado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_solicitud_credito__aud_delete AFTER DELETE ON cre_solicitud_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_solicitud_credito', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_solicitud_credito|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.solicitud_id AS TEXT) AS rid,
               json_object('solicitud_id', OLD.solicitud_id, 'socio_id', OLD.socio_id, 'producto_id', OLD.producto_id, 'version_manual_id', OLD.version_manual_id, 'monto', OLD.monto, 'plazo_meses', OLD.plazo_meses, 'destino', OLD.destino, 'capacidad_pago', OLD.capacidad_pago, 'pct_sobre_activos', OLD.pct_sobre_activos, 'socio_es_dignatario', OLD.socio_es_dignatario, 'resolucion_id', OLD.resolucion_id, 'estado', OLD.estado) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_credito__aud_insert AFTER INSERT ON cre_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_credito', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_credito|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.credito_id AS TEXT) AS rid,
               NULL AS ant, json_object('credito_id', NEW.credito_id, 'numero_operacion', NEW.numero_operacion, 'solicitud_id', NEW.solicitud_id, 'socio_id', NEW.socio_id, 'producto_id', NEW.producto_id, 'monto', NEW.monto, 'numero_cuotas', NEW.numero_cuotas, 'periodicidad_pago', NEW.periodicidad_pago, 'tipo_origen', NEW.tipo_origen, 'financiamiento_id', NEW.financiamiento_id, 'origen_operacion', NEW.origen_operacion, 'tipo_operacion', NEW.tipo_operacion, 'condicion_mujer_emprendedora', NEW.condicion_mujer_emprendedora, 'destino_financiero', NEW.destino_financiero, 'actividad_destino', NEW.actividad_destino, 'parroquia_destino_id', NEW.parroquia_destino_id, 'causal_vinculacion', NEW.causal_vinculacion, 'clase_garantia', NEW.clase_garantia, 'fecha_concesion', NEW.fecha_concesion, 'fecha_vencimiento', NEW.fecha_vencimiento, 'tasa_nominal_anual', NEW.tasa_nominal_anual, 'tasa_efectiva_anual', NEW.tasa_efectiva_anual, 'fecha_desembolso', NEW.fecha_desembolso, 'tasa_maxima_aplicada', NEW.tasa_maxima_aplicada, 'interes_devengado', NEW.interes_devengado, 'interes_en_suspenso', NEW.interes_en_suspenso, 'saldo_capital', NEW.saldo_capital, 'capital_vencido', NEW.capital_vencido, 'dias_mora', NEW.dias_mora, 'estado_cartera', NEW.estado_cartera, 'estado', NEW.estado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_credito__aud_update AFTER UPDATE ON cre_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_credito', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_credito|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.credito_id AS TEXT) AS rid,
               json_object('credito_id', OLD.credito_id, 'numero_operacion', OLD.numero_operacion, 'solicitud_id', OLD.solicitud_id, 'socio_id', OLD.socio_id, 'producto_id', OLD.producto_id, 'monto', OLD.monto, 'numero_cuotas', OLD.numero_cuotas, 'periodicidad_pago', OLD.periodicidad_pago, 'tipo_origen', OLD.tipo_origen, 'financiamiento_id', OLD.financiamiento_id, 'origen_operacion', OLD.origen_operacion, 'tipo_operacion', OLD.tipo_operacion, 'condicion_mujer_emprendedora', OLD.condicion_mujer_emprendedora, 'destino_financiero', OLD.destino_financiero, 'actividad_destino', OLD.actividad_destino, 'parroquia_destino_id', OLD.parroquia_destino_id, 'causal_vinculacion', OLD.causal_vinculacion, 'clase_garantia', OLD.clase_garantia, 'fecha_concesion', OLD.fecha_concesion, 'fecha_vencimiento', OLD.fecha_vencimiento, 'tasa_nominal_anual', OLD.tasa_nominal_anual, 'tasa_efectiva_anual', OLD.tasa_efectiva_anual, 'fecha_desembolso', OLD.fecha_desembolso, 'tasa_maxima_aplicada', OLD.tasa_maxima_aplicada, 'interes_devengado', OLD.interes_devengado, 'interes_en_suspenso', OLD.interes_en_suspenso, 'saldo_capital', OLD.saldo_capital, 'capital_vencido', OLD.capital_vencido, 'dias_mora', OLD.dias_mora, 'estado_cartera', OLD.estado_cartera, 'estado', OLD.estado) AS ant, json_object('credito_id', NEW.credito_id, 'numero_operacion', NEW.numero_operacion, 'solicitud_id', NEW.solicitud_id, 'socio_id', NEW.socio_id, 'producto_id', NEW.producto_id, 'monto', NEW.monto, 'numero_cuotas', NEW.numero_cuotas, 'periodicidad_pago', NEW.periodicidad_pago, 'tipo_origen', NEW.tipo_origen, 'financiamiento_id', NEW.financiamiento_id, 'origen_operacion', NEW.origen_operacion, 'tipo_operacion', NEW.tipo_operacion, 'condicion_mujer_emprendedora', NEW.condicion_mujer_emprendedora, 'destino_financiero', NEW.destino_financiero, 'actividad_destino', NEW.actividad_destino, 'parroquia_destino_id', NEW.parroquia_destino_id, 'causal_vinculacion', NEW.causal_vinculacion, 'clase_garantia', NEW.clase_garantia, 'fecha_concesion', NEW.fecha_concesion, 'fecha_vencimiento', NEW.fecha_vencimiento, 'tasa_nominal_anual', NEW.tasa_nominal_anual, 'tasa_efectiva_anual', NEW.tasa_efectiva_anual, 'fecha_desembolso', NEW.fecha_desembolso, 'tasa_maxima_aplicada', NEW.tasa_maxima_aplicada, 'interes_devengado', NEW.interes_devengado, 'interes_en_suspenso', NEW.interes_en_suspenso, 'saldo_capital', NEW.saldo_capital, 'capital_vencido', NEW.capital_vencido, 'dias_mora', NEW.dias_mora, 'estado_cartera', NEW.estado_cartera, 'estado', NEW.estado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_credito__aud_delete AFTER DELETE ON cre_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_credito', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_credito|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.credito_id AS TEXT) AS rid,
               json_object('credito_id', OLD.credito_id, 'numero_operacion', OLD.numero_operacion, 'solicitud_id', OLD.solicitud_id, 'socio_id', OLD.socio_id, 'producto_id', OLD.producto_id, 'monto', OLD.monto, 'numero_cuotas', OLD.numero_cuotas, 'periodicidad_pago', OLD.periodicidad_pago, 'tipo_origen', OLD.tipo_origen, 'financiamiento_id', OLD.financiamiento_id, 'origen_operacion', OLD.origen_operacion, 'tipo_operacion', OLD.tipo_operacion, 'condicion_mujer_emprendedora', OLD.condicion_mujer_emprendedora, 'destino_financiero', OLD.destino_financiero, 'actividad_destino', OLD.actividad_destino, 'parroquia_destino_id', OLD.parroquia_destino_id, 'causal_vinculacion', OLD.causal_vinculacion, 'clase_garantia', OLD.clase_garantia, 'fecha_concesion', OLD.fecha_concesion, 'fecha_vencimiento', OLD.fecha_vencimiento, 'tasa_nominal_anual', OLD.tasa_nominal_anual, 'tasa_efectiva_anual', OLD.tasa_efectiva_anual, 'fecha_desembolso', OLD.fecha_desembolso, 'tasa_maxima_aplicada', OLD.tasa_maxima_aplicada, 'interes_devengado', OLD.interes_devengado, 'interes_en_suspenso', OLD.interes_en_suspenso, 'saldo_capital', OLD.saldo_capital, 'capital_vencido', OLD.capital_vencido, 'dias_mora', OLD.dias_mora, 'estado_cartera', OLD.estado_cartera, 'estado', OLD.estado) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_titulo_credito__aud_insert AFTER INSERT ON cre_titulo_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_titulo_credito', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_titulo_credito|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.titulo_id AS TEXT) AS rid,
               NULL AS ant, json_object('titulo_id', NEW.titulo_id, 'credito_id', NEW.credito_id, 'tipo', NEW.tipo, 'numero', NEW.numero, 'fecha_suscripcion', NEW.fecha_suscripcion, 'custodio', NEW.custodio, 'archivo_id', NEW.archivo_id, 'fecha_devolucion', NEW.fecha_devolucion) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_titulo_credito__aud_update AFTER UPDATE ON cre_titulo_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_titulo_credito', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_titulo_credito|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.titulo_id AS TEXT) AS rid,
               json_object('titulo_id', OLD.titulo_id, 'credito_id', OLD.credito_id, 'tipo', OLD.tipo, 'numero', OLD.numero, 'fecha_suscripcion', OLD.fecha_suscripcion, 'custodio', OLD.custodio, 'archivo_id', OLD.archivo_id, 'fecha_devolucion', OLD.fecha_devolucion) AS ant, json_object('titulo_id', NEW.titulo_id, 'credito_id', NEW.credito_id, 'tipo', NEW.tipo, 'numero', NEW.numero, 'fecha_suscripcion', NEW.fecha_suscripcion, 'custodio', NEW.custodio, 'archivo_id', NEW.archivo_id, 'fecha_devolucion', NEW.fecha_devolucion) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_titulo_credito__aud_delete AFTER DELETE ON cre_titulo_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_titulo_credito', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_titulo_credito|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.titulo_id AS TEXT) AS rid,
               json_object('titulo_id', OLD.titulo_id, 'credito_id', OLD.credito_id, 'tipo', OLD.tipo, 'numero', OLD.numero, 'fecha_suscripcion', OLD.fecha_suscripcion, 'custodio', OLD.custodio, 'archivo_id', OLD.archivo_id, 'fecha_devolucion', OLD.fecha_devolucion) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_garante_credito__aud_insert AFTER INSERT ON cre_garante_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_garante_credito', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_garante_credito|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.garante_id AS TEXT) AS rid,
               NULL AS ant, json_object('garante_id', NEW.garante_id, 'credito_id', NEW.credito_id, 'socio_garante_id', NEW.socio_garante_id, 'pct_bloqueo', NEW.pct_bloqueo) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_garante_credito__aud_update AFTER UPDATE ON cre_garante_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_garante_credito', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_garante_credito|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.garante_id AS TEXT) AS rid,
               json_object('garante_id', OLD.garante_id, 'credito_id', OLD.credito_id, 'socio_garante_id', OLD.socio_garante_id, 'pct_bloqueo', OLD.pct_bloqueo) AS ant, json_object('garante_id', NEW.garante_id, 'credito_id', NEW.credito_id, 'socio_garante_id', NEW.socio_garante_id, 'pct_bloqueo', NEW.pct_bloqueo) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_garante_credito__aud_delete AFTER DELETE ON cre_garante_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_garante_credito', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_garante_credito|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.garante_id AS TEXT) AS rid,
               json_object('garante_id', OLD.garante_id, 'credito_id', OLD.credito_id, 'socio_garante_id', OLD.socio_garante_id, 'pct_bloqueo', OLD.pct_bloqueo) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_cuota_credito__aud_insert AFTER INSERT ON cre_cuota_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_cuota_credito', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_cuota_credito|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.cuota_id AS TEXT) AS rid,
               NULL AS ant, json_object('cuota_id', NEW.cuota_id, 'credito_id', NEW.credito_id, 'numero', NEW.numero, 'vencimiento', NEW.vencimiento, 'capital', NEW.capital, 'interes', NEW.interes, 'capital_pagado', NEW.capital_pagado, 'interes_pagado', NEW.interes_pagado, 'estado', NEW.estado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_cuota_credito__aud_update AFTER UPDATE ON cre_cuota_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_cuota_credito', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_cuota_credito|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.cuota_id AS TEXT) AS rid,
               json_object('cuota_id', OLD.cuota_id, 'credito_id', OLD.credito_id, 'numero', OLD.numero, 'vencimiento', OLD.vencimiento, 'capital', OLD.capital, 'interes', OLD.interes, 'capital_pagado', OLD.capital_pagado, 'interes_pagado', OLD.interes_pagado, 'estado', OLD.estado) AS ant, json_object('cuota_id', NEW.cuota_id, 'credito_id', NEW.credito_id, 'numero', NEW.numero, 'vencimiento', NEW.vencimiento, 'capital', NEW.capital, 'interes', NEW.interes, 'capital_pagado', NEW.capital_pagado, 'interes_pagado', NEW.interes_pagado, 'estado', NEW.estado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_cuota_credito__aud_delete AFTER DELETE ON cre_cuota_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_cuota_credito', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_cuota_credito|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.cuota_id AS TEXT) AS rid,
               json_object('cuota_id', OLD.cuota_id, 'credito_id', OLD.credito_id, 'numero', OLD.numero, 'vencimiento', OLD.vencimiento, 'capital', OLD.capital, 'interes', OLD.interes, 'capital_pagado', OLD.capital_pagado, 'interes_pagado', OLD.interes_pagado, 'estado', OLD.estado) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_cargo_credito__aud_insert AFTER INSERT ON cre_cargo_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_cargo_credito', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_cargo_credito|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.cargo_id AS TEXT) AS rid,
               NULL AS ant, json_object('cargo_id', NEW.cargo_id, 'cuota_id', NEW.cuota_id, 'tipo', NEW.tipo, 'base_capital_vencido', NEW.base_capital_vencido, 'valor', NEW.valor, 'pagado', NEW.pagado, 'condonado', NEW.condonado, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_cargo_credito__aud_update AFTER UPDATE ON cre_cargo_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_cargo_credito', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_cargo_credito|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.cargo_id AS TEXT) AS rid,
               json_object('cargo_id', OLD.cargo_id, 'cuota_id', OLD.cuota_id, 'tipo', OLD.tipo, 'base_capital_vencido', OLD.base_capital_vencido, 'valor', OLD.valor, 'pagado', OLD.pagado, 'condonado', OLD.condonado, 'resolucion_id', OLD.resolucion_id) AS ant, json_object('cargo_id', NEW.cargo_id, 'cuota_id', NEW.cuota_id, 'tipo', NEW.tipo, 'base_capital_vencido', NEW.base_capital_vencido, 'valor', NEW.valor, 'pagado', NEW.pagado, 'condonado', NEW.condonado, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_cargo_credito__aud_delete AFTER DELETE ON cre_cargo_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_cargo_credito', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_cargo_credito|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.cargo_id AS TEXT) AS rid,
               json_object('cargo_id', OLD.cargo_id, 'cuota_id', OLD.cuota_id, 'tipo', OLD.tipo, 'base_capital_vencido', OLD.base_capital_vencido, 'valor', OLD.valor, 'pagado', OLD.pagado, 'condonado', OLD.condonado, 'resolucion_id', OLD.resolucion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_gestion_cobranza__aud_insert AFTER INSERT ON cre_gestion_cobranza
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_gestion_cobranza', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_gestion_cobranza|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.gestion_id AS TEXT) AS rid,
               NULL AS ant, json_object('gestion_id', NEW.gestion_id, 'credito_id', NEW.credito_id, 'etapa', NEW.etapa, 'fecha', NEW.fecha, 'medio', NEW.medio, 'resultado', NEW.resultado, 'compromiso_pago', NEW.compromiso_pago, 'numero_juicio', NEW.numero_juicio, 'gestor_id', NEW.gestor_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_gestion_cobranza__aud_update AFTER UPDATE ON cre_gestion_cobranza
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_gestion_cobranza', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_gestion_cobranza|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.gestion_id AS TEXT) AS rid,
               json_object('gestion_id', OLD.gestion_id, 'credito_id', OLD.credito_id, 'etapa', OLD.etapa, 'fecha', OLD.fecha, 'medio', OLD.medio, 'resultado', OLD.resultado, 'compromiso_pago', OLD.compromiso_pago, 'numero_juicio', OLD.numero_juicio, 'gestor_id', OLD.gestor_id) AS ant, json_object('gestion_id', NEW.gestion_id, 'credito_id', NEW.credito_id, 'etapa', NEW.etapa, 'fecha', NEW.fecha, 'medio', NEW.medio, 'resultado', NEW.resultado, 'compromiso_pago', NEW.compromiso_pago, 'numero_juicio', NEW.numero_juicio, 'gestor_id', NEW.gestor_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_gestion_cobranza__aud_delete AFTER DELETE ON cre_gestion_cobranza
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_gestion_cobranza', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_gestion_cobranza|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.gestion_id AS TEXT) AS rid,
               json_object('gestion_id', OLD.gestion_id, 'credito_id', OLD.credito_id, 'etapa', OLD.etapa, 'fecha', OLD.fecha, 'medio', OLD.medio, 'resultado', OLD.resultado, 'compromiso_pago', OLD.compromiso_pago, 'numero_juicio', OLD.numero_juicio, 'gestor_id', OLD.gestor_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_limite_exposicion__aud_insert AFTER INSERT ON cre_limite_exposicion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_limite_exposicion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_limite_exposicion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.limite_id AS TEXT) AS rid,
               NULL AS ant, json_object('limite_id', NEW.limite_id, 'version_manual_id', NEW.version_manual_id, 'dimension', NEW.dimension, 'valor_dimension', NEW.valor_dimension, 'limite_pct', NEW.limite_pct, 'limite_monto', NEW.limite_monto, 'base', NEW.base, 'articulo_id', NEW.articulo_id, 'registrado_en', NEW.registrado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_limite_exposicion__aud_update AFTER UPDATE ON cre_limite_exposicion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_limite_exposicion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_limite_exposicion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.limite_id AS TEXT) AS rid,
               json_object('limite_id', OLD.limite_id, 'version_manual_id', OLD.version_manual_id, 'dimension', OLD.dimension, 'valor_dimension', OLD.valor_dimension, 'limite_pct', OLD.limite_pct, 'limite_monto', OLD.limite_monto, 'base', OLD.base, 'articulo_id', OLD.articulo_id, 'registrado_en', OLD.registrado_en) AS ant, json_object('limite_id', NEW.limite_id, 'version_manual_id', NEW.version_manual_id, 'dimension', NEW.dimension, 'valor_dimension', NEW.valor_dimension, 'limite_pct', NEW.limite_pct, 'limite_monto', NEW.limite_monto, 'base', NEW.base, 'articulo_id', NEW.articulo_id, 'registrado_en', NEW.registrado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_limite_exposicion__aud_delete AFTER DELETE ON cre_limite_exposicion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_limite_exposicion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_limite_exposicion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.limite_id AS TEXT) AS rid,
               json_object('limite_id', OLD.limite_id, 'version_manual_id', OLD.version_manual_id, 'dimension', OLD.dimension, 'valor_dimension', OLD.valor_dimension, 'limite_pct', OLD.limite_pct, 'limite_monto', OLD.limite_monto, 'base', OLD.base, 'articulo_id', OLD.articulo_id, 'registrado_en', OLD.registrado_en) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_criterio_tasa__aud_insert AFTER INSERT ON cre_criterio_tasa
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_criterio_tasa', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_criterio_tasa|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.criterio_id AS TEXT) AS rid,
               NULL AS ant, json_object('criterio_id', NEW.criterio_id, 'producto_id', NEW.producto_id, 'version_manual_id', NEW.version_manual_id, 'monto_desde', NEW.monto_desde, 'monto_hasta', NEW.monto_hasta, 'plazo_desde', NEW.plazo_desde, 'plazo_hasta', NEW.plazo_hasta, 'tipo_garantia', NEW.tipo_garantia, 'destino', NEW.destino, 'tasa_nominal_anual', NEW.tasa_nominal_anual, 'registrado_en', NEW.registrado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_criterio_tasa__aud_update AFTER UPDATE ON cre_criterio_tasa
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_criterio_tasa', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_criterio_tasa|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.criterio_id AS TEXT) AS rid,
               json_object('criterio_id', OLD.criterio_id, 'producto_id', OLD.producto_id, 'version_manual_id', OLD.version_manual_id, 'monto_desde', OLD.monto_desde, 'monto_hasta', OLD.monto_hasta, 'plazo_desde', OLD.plazo_desde, 'plazo_hasta', OLD.plazo_hasta, 'tipo_garantia', OLD.tipo_garantia, 'destino', OLD.destino, 'tasa_nominal_anual', OLD.tasa_nominal_anual, 'registrado_en', OLD.registrado_en) AS ant, json_object('criterio_id', NEW.criterio_id, 'producto_id', NEW.producto_id, 'version_manual_id', NEW.version_manual_id, 'monto_desde', NEW.monto_desde, 'monto_hasta', NEW.monto_hasta, 'plazo_desde', NEW.plazo_desde, 'plazo_hasta', NEW.plazo_hasta, 'tipo_garantia', NEW.tipo_garantia, 'destino', NEW.destino, 'tasa_nominal_anual', NEW.tasa_nominal_anual, 'registrado_en', NEW.registrado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_criterio_tasa__aud_delete AFTER DELETE ON cre_criterio_tasa
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_criterio_tasa', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_criterio_tasa|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.criterio_id AS TEXT) AS rid,
               json_object('criterio_id', OLD.criterio_id, 'producto_id', OLD.producto_id, 'version_manual_id', OLD.version_manual_id, 'monto_desde', OLD.monto_desde, 'monto_hasta', OLD.monto_hasta, 'plazo_desde', OLD.plazo_desde, 'plazo_hasta', OLD.plazo_hasta, 'tipo_garantia', OLD.tipo_garantia, 'destino', OLD.destino, 'tasa_nominal_anual', OLD.tasa_nominal_anual, 'registrado_en', OLD.registrado_en) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_perfil_sujeto_credito__aud_insert AFTER INSERT ON cre_perfil_sujeto_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_perfil_sujeto_credito', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_perfil_sujeto_credito|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.perfil_sujeto_id AS TEXT) AS rid,
               NULL AS ant, json_object('perfil_sujeto_id', NEW.perfil_sujeto_id, 'producto_id', NEW.producto_id, 'edad_min', NEW.edad_min, 'edad_max', NEW.edad_max, 'actividades', NEW.actividades, 'genero', NEW.genero, 'ingreso_minimo', NEW.ingreso_minimo) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_perfil_sujeto_credito__aud_update AFTER UPDATE ON cre_perfil_sujeto_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_perfil_sujeto_credito', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_perfil_sujeto_credito|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.perfil_sujeto_id AS TEXT) AS rid,
               json_object('perfil_sujeto_id', OLD.perfil_sujeto_id, 'producto_id', OLD.producto_id, 'edad_min', OLD.edad_min, 'edad_max', OLD.edad_max, 'actividades', OLD.actividades, 'genero', OLD.genero, 'ingreso_minimo', OLD.ingreso_minimo) AS ant, json_object('perfil_sujeto_id', NEW.perfil_sujeto_id, 'producto_id', NEW.producto_id, 'edad_min', NEW.edad_min, 'edad_max', NEW.edad_max, 'actividades', NEW.actividades, 'genero', NEW.genero, 'ingreso_minimo', NEW.ingreso_minimo) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_perfil_sujeto_credito__aud_delete AFTER DELETE ON cre_perfil_sujeto_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_perfil_sujeto_credito', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_perfil_sujeto_credito|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.perfil_sujeto_id AS TEXT) AS rid,
               json_object('perfil_sujeto_id', OLD.perfil_sujeto_id, 'producto_id', OLD.producto_id, 'edad_min', OLD.edad_min, 'edad_max', OLD.edad_max, 'actividades', OLD.actividades, 'genero', OLD.genero, 'ingreso_minimo', OLD.ingreso_minimo) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_requisito_documental__aud_insert AFTER INSERT ON cre_requisito_documental
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_requisito_documental', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_requisito_documental|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.requisito_documental_id AS TEXT) AS rid,
               NULL AS ant, json_object('requisito_documental_id', NEW.requisito_documental_id, 'producto_id', NEW.producto_id, 'documento', NEW.documento, 'obligatorio', NEW.obligatorio, 'aplica_garante', NEW.aplica_garante) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_requisito_documental__aud_update AFTER UPDATE ON cre_requisito_documental
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_requisito_documental', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_requisito_documental|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.requisito_documental_id AS TEXT) AS rid,
               json_object('requisito_documental_id', OLD.requisito_documental_id, 'producto_id', OLD.producto_id, 'documento', OLD.documento, 'obligatorio', OLD.obligatorio, 'aplica_garante', OLD.aplica_garante) AS ant, json_object('requisito_documental_id', NEW.requisito_documental_id, 'producto_id', NEW.producto_id, 'documento', NEW.documento, 'obligatorio', NEW.obligatorio, 'aplica_garante', NEW.aplica_garante) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_requisito_documental__aud_delete AFTER DELETE ON cre_requisito_documental
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_requisito_documental', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_requisito_documental|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.requisito_documental_id AS TEXT) AS rid,
               json_object('requisito_documental_id', OLD.requisito_documental_id, 'producto_id', OLD.producto_id, 'documento', OLD.documento, 'obligatorio', OLD.obligatorio, 'aplica_garante', OLD.aplica_garante) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_analisis_credito__aud_insert AFTER INSERT ON cre_analisis_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_analisis_credito', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_analisis_credito|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.analisis_id AS TEXT) AS rid,
               NULL AS ant, json_object('analisis_id', NEW.analisis_id, 'solicitud_id', NEW.solicitud_id, 'ingresos', NEW.ingresos, 'gastos', NEW.gastos, 'capacidad_pago', NEW.capacidad_pago, 'cuota_propuesta', NEW.cuota_propuesta, 'ratio_endeudamiento', NEW.ratio_endeudamiento, 'sobreendeudado', NEW.sobreendeudado, 'puntaje_caracter', NEW.puntaje_caracter, 'puntaje_capacidad', NEW.puntaje_capacidad, 'puntaje_capital', NEW.puntaje_capital, 'puntaje_colateral', NEW.puntaje_colateral, 'puntaje_condiciones', NEW.puntaje_condiciones, 'recomendacion', NEW.recomendacion, 'analista_id', NEW.analista_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_analisis_credito__aud_update AFTER UPDATE ON cre_analisis_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_analisis_credito', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_analisis_credito|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.analisis_id AS TEXT) AS rid,
               json_object('analisis_id', OLD.analisis_id, 'solicitud_id', OLD.solicitud_id, 'ingresos', OLD.ingresos, 'gastos', OLD.gastos, 'capacidad_pago', OLD.capacidad_pago, 'cuota_propuesta', OLD.cuota_propuesta, 'ratio_endeudamiento', OLD.ratio_endeudamiento, 'sobreendeudado', OLD.sobreendeudado, 'puntaje_caracter', OLD.puntaje_caracter, 'puntaje_capacidad', OLD.puntaje_capacidad, 'puntaje_capital', OLD.puntaje_capital, 'puntaje_colateral', OLD.puntaje_colateral, 'puntaje_condiciones', OLD.puntaje_condiciones, 'recomendacion', OLD.recomendacion, 'analista_id', OLD.analista_id) AS ant, json_object('analisis_id', NEW.analisis_id, 'solicitud_id', NEW.solicitud_id, 'ingresos', NEW.ingresos, 'gastos', NEW.gastos, 'capacidad_pago', NEW.capacidad_pago, 'cuota_propuesta', NEW.cuota_propuesta, 'ratio_endeudamiento', NEW.ratio_endeudamiento, 'sobreendeudado', NEW.sobreendeudado, 'puntaje_caracter', NEW.puntaje_caracter, 'puntaje_capacidad', NEW.puntaje_capacidad, 'puntaje_capital', NEW.puntaje_capital, 'puntaje_colateral', NEW.puntaje_colateral, 'puntaje_condiciones', NEW.puntaje_condiciones, 'recomendacion', NEW.recomendacion, 'analista_id', NEW.analista_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_analisis_credito__aud_delete AFTER DELETE ON cre_analisis_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_analisis_credito', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_analisis_credito|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.analisis_id AS TEXT) AS rid,
               json_object('analisis_id', OLD.analisis_id, 'solicitud_id', OLD.solicitud_id, 'ingresos', OLD.ingresos, 'gastos', OLD.gastos, 'capacidad_pago', OLD.capacidad_pago, 'cuota_propuesta', OLD.cuota_propuesta, 'ratio_endeudamiento', OLD.ratio_endeudamiento, 'sobreendeudado', OLD.sobreendeudado, 'puntaje_caracter', OLD.puntaje_caracter, 'puntaje_capacidad', OLD.puntaje_capacidad, 'puntaje_capital', OLD.puntaje_capital, 'puntaje_colateral', OLD.puntaje_colateral, 'puntaje_condiciones', OLD.puntaje_condiciones, 'recomendacion', OLD.recomendacion, 'analista_id', OLD.analista_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_consulta_buro__aud_insert AFTER INSERT ON cre_consulta_buro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_consulta_buro', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_consulta_buro|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.consulta_buro_id AS TEXT) AS rid,
               NULL AS ant, json_object('consulta_buro_id', NEW.consulta_buro_id, 'analisis_id', NEW.analisis_id, 'buro', NEW.buro, 'fecha', NEW.fecha, 'puntaje', NEW.puntaje, 'deuda_sistema', NEW.deuda_sistema, 'max_dias_mora', NEW.max_dias_mora, 'consentimiento_id', NEW.consentimiento_id, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_consulta_buro__aud_update AFTER UPDATE ON cre_consulta_buro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_consulta_buro', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_consulta_buro|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.consulta_buro_id AS TEXT) AS rid,
               json_object('consulta_buro_id', OLD.consulta_buro_id, 'analisis_id', OLD.analisis_id, 'buro', OLD.buro, 'fecha', OLD.fecha, 'puntaje', OLD.puntaje, 'deuda_sistema', OLD.deuda_sistema, 'max_dias_mora', OLD.max_dias_mora, 'consentimiento_id', OLD.consentimiento_id, 'archivo_id', OLD.archivo_id) AS ant, json_object('consulta_buro_id', NEW.consulta_buro_id, 'analisis_id', NEW.analisis_id, 'buro', NEW.buro, 'fecha', NEW.fecha, 'puntaje', NEW.puntaje, 'deuda_sistema', NEW.deuda_sistema, 'max_dias_mora', NEW.max_dias_mora, 'consentimiento_id', NEW.consentimiento_id, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_consulta_buro__aud_delete AFTER DELETE ON cre_consulta_buro
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_consulta_buro', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_consulta_buro|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.consulta_buro_id AS TEXT) AS rid,
               json_object('consulta_buro_id', OLD.consulta_buro_id, 'analisis_id', OLD.analisis_id, 'buro', OLD.buro, 'fecha', OLD.fecha, 'puntaje', OLD.puntaje, 'deuda_sistema', OLD.deuda_sistema, 'max_dias_mora', OLD.max_dias_mora, 'consentimiento_id', OLD.consentimiento_id, 'archivo_id', OLD.archivo_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_nivel_aprobacion__aud_insert AFTER INSERT ON cre_nivel_aprobacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_nivel_aprobacion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_nivel_aprobacion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.nivel_id AS TEXT) AS rid,
               NULL AS ant, json_object('nivel_id', NEW.nivel_id, 'version_manual_id', NEW.version_manual_id, 'monto_desde', NEW.monto_desde, 'monto_hasta', NEW.monto_hasta, 'riesgo_max', NEW.riesgo_max, 'organo_id', NEW.organo_id, 'firmas_requeridas', NEW.firmas_requeridas, 'registrado_en', NEW.registrado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_nivel_aprobacion__aud_update AFTER UPDATE ON cre_nivel_aprobacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_nivel_aprobacion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_nivel_aprobacion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.nivel_id AS TEXT) AS rid,
               json_object('nivel_id', OLD.nivel_id, 'version_manual_id', OLD.version_manual_id, 'monto_desde', OLD.monto_desde, 'monto_hasta', OLD.monto_hasta, 'riesgo_max', OLD.riesgo_max, 'organo_id', OLD.organo_id, 'firmas_requeridas', OLD.firmas_requeridas, 'registrado_en', OLD.registrado_en) AS ant, json_object('nivel_id', NEW.nivel_id, 'version_manual_id', NEW.version_manual_id, 'monto_desde', NEW.monto_desde, 'monto_hasta', NEW.monto_hasta, 'riesgo_max', NEW.riesgo_max, 'organo_id', NEW.organo_id, 'firmas_requeridas', NEW.firmas_requeridas, 'registrado_en', NEW.registrado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_nivel_aprobacion__aud_delete AFTER DELETE ON cre_nivel_aprobacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_nivel_aprobacion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_nivel_aprobacion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.nivel_id AS TEXT) AS rid,
               json_object('nivel_id', OLD.nivel_id, 'version_manual_id', OLD.version_manual_id, 'monto_desde', OLD.monto_desde, 'monto_hasta', OLD.monto_hasta, 'riesgo_max', OLD.riesgo_max, 'organo_id', OLD.organo_id, 'firmas_requeridas', OLD.firmas_requeridas, 'registrado_en', OLD.registrado_en) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_aprobacion_credito__aud_insert AFTER INSERT ON cre_aprobacion_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_aprobacion_credito', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_aprobacion_credito|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.aprobacion_credito_id AS TEXT) AS rid,
               NULL AS ant, json_object('aprobacion_credito_id', NEW.aprobacion_credito_id, 'solicitud_id', NEW.solicitud_id, 'nivel_id', NEW.nivel_id, 'dignatario_id', NEW.dignatario_id, 'decision', NEW.decision, 'resolucion_id', NEW.resolucion_id, 'fecha', NEW.fecha, 'conflicto_interes', NEW.conflicto_interes) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_aprobacion_credito__aud_update AFTER UPDATE ON cre_aprobacion_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_aprobacion_credito', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_aprobacion_credito|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.aprobacion_credito_id AS TEXT) AS rid,
               json_object('aprobacion_credito_id', OLD.aprobacion_credito_id, 'solicitud_id', OLD.solicitud_id, 'nivel_id', OLD.nivel_id, 'dignatario_id', OLD.dignatario_id, 'decision', OLD.decision, 'resolucion_id', OLD.resolucion_id, 'fecha', OLD.fecha, 'conflicto_interes', OLD.conflicto_interes) AS ant, json_object('aprobacion_credito_id', NEW.aprobacion_credito_id, 'solicitud_id', NEW.solicitud_id, 'nivel_id', NEW.nivel_id, 'dignatario_id', NEW.dignatario_id, 'decision', NEW.decision, 'resolucion_id', NEW.resolucion_id, 'fecha', NEW.fecha, 'conflicto_interes', NEW.conflicto_interes) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_aprobacion_credito__aud_delete AFTER DELETE ON cre_aprobacion_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_aprobacion_credito', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_aprobacion_credito|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.aprobacion_credito_id AS TEXT) AS rid,
               json_object('aprobacion_credito_id', OLD.aprobacion_credito_id, 'solicitud_id', OLD.solicitud_id, 'nivel_id', OLD.nivel_id, 'dignatario_id', OLD.dignatario_id, 'decision', OLD.decision, 'resolucion_id', OLD.resolucion_id, 'fecha', OLD.fecha, 'conflicto_interes', OLD.conflicto_interes) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_excepcion_credito__aud_insert AFTER INSERT ON cre_excepcion_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_excepcion_credito', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_excepcion_credito|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.excepcion_id AS TEXT) AS rid,
               NULL AS ant, json_object('excepcion_id', NEW.excepcion_id, 'solicitud_id', NEW.solicitud_id, 'politica_exceptuada', NEW.politica_exceptuada, 'justificacion', NEW.justificacion, 'aprobado_por', NEW.aprobado_por, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_excepcion_credito__aud_update AFTER UPDATE ON cre_excepcion_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_excepcion_credito', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_excepcion_credito|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.excepcion_id AS TEXT) AS rid,
               json_object('excepcion_id', OLD.excepcion_id, 'solicitud_id', OLD.solicitud_id, 'politica_exceptuada', OLD.politica_exceptuada, 'justificacion', OLD.justificacion, 'aprobado_por', OLD.aprobado_por, 'resolucion_id', OLD.resolucion_id) AS ant, json_object('excepcion_id', NEW.excepcion_id, 'solicitud_id', NEW.solicitud_id, 'politica_exceptuada', NEW.politica_exceptuada, 'justificacion', NEW.justificacion, 'aprobado_por', NEW.aprobado_por, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_excepcion_credito__aud_delete AFTER DELETE ON cre_excepcion_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_excepcion_credito', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_excepcion_credito|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.excepcion_id AS TEXT) AS rid,
               json_object('excepcion_id', OLD.excepcion_id, 'solicitud_id', OLD.solicitud_id, 'politica_exceptuada', OLD.politica_exceptuada, 'justificacion', OLD.justificacion, 'aprobado_por', OLD.aprobado_por, 'resolucion_id', OLD.resolucion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_expediente_credito__aud_insert AFTER INSERT ON cre_expediente_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_expediente_credito', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_expediente_credito|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.expediente_credito_id AS TEXT) AS rid,
               NULL AS ant, json_object('expediente_credito_id', NEW.expediente_credito_id, 'solicitud_id', NEW.solicitud_id, 'ubicacion_fisica', NEW.ubicacion_fisica, 'estado', NEW.estado, 'fecha_cierre', NEW.fecha_cierre) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_expediente_credito__aud_update AFTER UPDATE ON cre_expediente_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_expediente_credito', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_expediente_credito|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.expediente_credito_id AS TEXT) AS rid,
               json_object('expediente_credito_id', OLD.expediente_credito_id, 'solicitud_id', OLD.solicitud_id, 'ubicacion_fisica', OLD.ubicacion_fisica, 'estado', OLD.estado, 'fecha_cierre', OLD.fecha_cierre) AS ant, json_object('expediente_credito_id', NEW.expediente_credito_id, 'solicitud_id', NEW.solicitud_id, 'ubicacion_fisica', NEW.ubicacion_fisica, 'estado', NEW.estado, 'fecha_cierre', NEW.fecha_cierre) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_expediente_credito__aud_delete AFTER DELETE ON cre_expediente_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_expediente_credito', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_expediente_credito|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.expediente_credito_id AS TEXT) AS rid,
               json_object('expediente_credito_id', OLD.expediente_credito_id, 'solicitud_id', OLD.solicitud_id, 'ubicacion_fisica', OLD.ubicacion_fisica, 'estado', OLD.estado, 'fecha_cierre', OLD.fecha_cierre) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_documento_credito__aud_insert AFTER INSERT ON cre_documento_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_documento_credito', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_documento_credito|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.documento_credito_id AS TEXT) AS rid,
               NULL AS ant, json_object('documento_credito_id', NEW.documento_credito_id, 'expediente_credito_id', NEW.expediente_credito_id, 'requisito_documental_id', NEW.requisito_documental_id, 'tipo', NEW.tipo, 'archivo_id', NEW.archivo_id, 'fecha', NEW.fecha) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_documento_credito__aud_update AFTER UPDATE ON cre_documento_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_documento_credito', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_documento_credito|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.documento_credito_id AS TEXT) AS rid,
               json_object('documento_credito_id', OLD.documento_credito_id, 'expediente_credito_id', OLD.expediente_credito_id, 'requisito_documental_id', OLD.requisito_documental_id, 'tipo', OLD.tipo, 'archivo_id', OLD.archivo_id, 'fecha', OLD.fecha) AS ant, json_object('documento_credito_id', NEW.documento_credito_id, 'expediente_credito_id', NEW.expediente_credito_id, 'requisito_documental_id', NEW.requisito_documental_id, 'tipo', NEW.tipo, 'archivo_id', NEW.archivo_id, 'fecha', NEW.fecha) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_documento_credito__aud_delete AFTER DELETE ON cre_documento_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_documento_credito', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_documento_credito|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.documento_credito_id AS TEXT) AS rid,
               json_object('documento_credito_id', OLD.documento_credito_id, 'expediente_credito_id', OLD.expediente_credito_id, 'requisito_documental_id', OLD.requisito_documental_id, 'tipo', OLD.tipo, 'archivo_id', OLD.archivo_id, 'fecha', OLD.fecha) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_garantia_real__aud_insert AFTER INSERT ON cre_garantia_real
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_garantia_real', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_garantia_real|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.garantia_id AS TEXT) AS rid,
               NULL AS ant, json_object('garantia_id', NEW.garantia_id, 'tipo', NEW.tipo, 'numero_registro', NEW.numero_registro, 'persona_propietaria_id', NEW.persona_propietaria_id, 'descripcion', NEW.descripcion, 'valor_avaluo', NEW.valor_avaluo, 'valor_realizacion', NEW.valor_realizacion, 'fecha_avaluo', NEW.fecha_avaluo, 'perito', NEW.perito) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_garantia_real__aud_update AFTER UPDATE ON cre_garantia_real
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_garantia_real', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_garantia_real|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.garantia_id AS TEXT) AS rid,
               json_object('garantia_id', OLD.garantia_id, 'tipo', OLD.tipo, 'numero_registro', OLD.numero_registro, 'persona_propietaria_id', OLD.persona_propietaria_id, 'descripcion', OLD.descripcion, 'valor_avaluo', OLD.valor_avaluo, 'valor_realizacion', OLD.valor_realizacion, 'fecha_avaluo', OLD.fecha_avaluo, 'perito', OLD.perito) AS ant, json_object('garantia_id', NEW.garantia_id, 'tipo', NEW.tipo, 'numero_registro', NEW.numero_registro, 'persona_propietaria_id', NEW.persona_propietaria_id, 'descripcion', NEW.descripcion, 'valor_avaluo', NEW.valor_avaluo, 'valor_realizacion', NEW.valor_realizacion, 'fecha_avaluo', NEW.fecha_avaluo, 'perito', NEW.perito) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_garantia_real__aud_delete AFTER DELETE ON cre_garantia_real
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_garantia_real', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_garantia_real|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.garantia_id AS TEXT) AS rid,
               json_object('garantia_id', OLD.garantia_id, 'tipo', OLD.tipo, 'numero_registro', OLD.numero_registro, 'persona_propietaria_id', OLD.persona_propietaria_id, 'descripcion', OLD.descripcion, 'valor_avaluo', OLD.valor_avaluo, 'valor_realizacion', OLD.valor_realizacion, 'fecha_avaluo', OLD.fecha_avaluo, 'perito', OLD.perito) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_credito_garantia__aud_insert AFTER INSERT ON cre_credito_garantia
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_credito_garantia', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_credito_garantia|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.credito_id || '|' || NEW.garantia_id AS TEXT) AS rid,
               NULL AS ant, json_object('credito_id', NEW.credito_id, 'garantia_id', NEW.garantia_id, 'valor_cubierto', NEW.valor_cubierto, 'desde', NEW.desde, 'hasta', NEW.hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_credito_garantia__aud_update AFTER UPDATE ON cre_credito_garantia
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_credito_garantia', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_credito_garantia|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.credito_id || '|' || NEW.garantia_id AS TEXT) AS rid,
               json_object('credito_id', OLD.credito_id, 'garantia_id', OLD.garantia_id, 'valor_cubierto', OLD.valor_cubierto, 'desde', OLD.desde, 'hasta', OLD.hasta) AS ant, json_object('credito_id', NEW.credito_id, 'garantia_id', NEW.garantia_id, 'valor_cubierto', NEW.valor_cubierto, 'desde', NEW.desde, 'hasta', NEW.hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_credito_garantia__aud_delete AFTER DELETE ON cre_credito_garantia
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_credito_garantia', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_credito_garantia|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.credito_id || '|' || OLD.garantia_id AS TEXT) AS rid,
               json_object('credito_id', OLD.credito_id, 'garantia_id', OLD.garantia_id, 'valor_cubierto', OLD.valor_cubierto, 'desde', OLD.desde, 'hasta', OLD.hasta) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_credito_origen__aud_insert AFTER INSERT ON cre_credito_origen
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_credito_origen', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_credito_origen|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.credito_id || '|' || NEW.credito_anterior_id AS TEXT) AS rid,
               NULL AS ant, json_object('credito_id', NEW.credito_id, 'credito_anterior_id', NEW.credito_anterior_id, 'saldo_cancelado', NEW.saldo_cancelado, 'fecha', NEW.fecha) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_credito_origen__aud_update AFTER UPDATE ON cre_credito_origen
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_credito_origen', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_credito_origen|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.credito_id || '|' || NEW.credito_anterior_id AS TEXT) AS rid,
               json_object('credito_id', OLD.credito_id, 'credito_anterior_id', OLD.credito_anterior_id, 'saldo_cancelado', OLD.saldo_cancelado, 'fecha', OLD.fecha) AS ant, json_object('credito_id', NEW.credito_id, 'credito_anterior_id', NEW.credito_anterior_id, 'saldo_cancelado', NEW.saldo_cancelado, 'fecha', NEW.fecha) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_credito_origen__aud_delete AFTER DELETE ON cre_credito_origen
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_credito_origen', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_credito_origen|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.credito_id || '|' || OLD.credito_anterior_id AS TEXT) AS rid,
               json_object('credito_id', OLD.credito_id, 'credito_anterior_id', OLD.credito_anterior_id, 'saldo_cancelado', OLD.saldo_cancelado, 'fecha', OLD.fecha) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_desembolso__aud_insert AFTER INSERT ON cre_desembolso
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_desembolso', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_desembolso|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.desembolso_id AS TEXT) AS rid,
               NULL AS ant, json_object('desembolso_id', NEW.desembolso_id, 'credito_id', NEW.credito_id, 'transaccion_id', NEW.transaccion_id, 'cuenta_ahorro_id', NEW.cuenta_ahorro_id, 'valor_bruto', NEW.valor_bruto, 'pct_retencion_reserva', NEW.pct_retencion_reserva, 'valor_retenido_reserva', NEW.valor_retenido_reserva, 'monto_adicional_novacion', NEW.monto_adicional_novacion, 'otros_descuentos', NEW.otros_descuentos, 'valor_neto', NEW.valor_neto, 'fecha', NEW.fecha) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_desembolso__aud_update AFTER UPDATE ON cre_desembolso
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_desembolso', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_desembolso|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.desembolso_id AS TEXT) AS rid,
               json_object('desembolso_id', OLD.desembolso_id, 'credito_id', OLD.credito_id, 'transaccion_id', OLD.transaccion_id, 'cuenta_ahorro_id', OLD.cuenta_ahorro_id, 'valor_bruto', OLD.valor_bruto, 'pct_retencion_reserva', OLD.pct_retencion_reserva, 'valor_retenido_reserva', OLD.valor_retenido_reserva, 'monto_adicional_novacion', OLD.monto_adicional_novacion, 'otros_descuentos', OLD.otros_descuentos, 'valor_neto', OLD.valor_neto, 'fecha', OLD.fecha) AS ant, json_object('desembolso_id', NEW.desembolso_id, 'credito_id', NEW.credito_id, 'transaccion_id', NEW.transaccion_id, 'cuenta_ahorro_id', NEW.cuenta_ahorro_id, 'valor_bruto', NEW.valor_bruto, 'pct_retencion_reserva', NEW.pct_retencion_reserva, 'valor_retenido_reserva', NEW.valor_retenido_reserva, 'monto_adicional_novacion', NEW.monto_adicional_novacion, 'otros_descuentos', NEW.otros_descuentos, 'valor_neto', NEW.valor_neto, 'fecha', NEW.fecha) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_desembolso__aud_delete AFTER DELETE ON cre_desembolso
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_desembolso', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_desembolso|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.desembolso_id AS TEXT) AS rid,
               json_object('desembolso_id', OLD.desembolso_id, 'credito_id', OLD.credito_id, 'transaccion_id', OLD.transaccion_id, 'cuenta_ahorro_id', OLD.cuenta_ahorro_id, 'valor_bruto', OLD.valor_bruto, 'pct_retencion_reserva', OLD.pct_retencion_reserva, 'valor_retenido_reserva', OLD.valor_retenido_reserva, 'monto_adicional_novacion', OLD.monto_adicional_novacion, 'otros_descuentos', OLD.otros_descuentos, 'valor_neto', OLD.valor_neto, 'fecha', OLD.fecha) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_medida_alivio__aud_insert AFTER INSERT ON cre_medida_alivio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_medida_alivio', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_medida_alivio|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.medida_id AS TEXT) AS rid,
               NULL AS ant, json_object('medida_id', NEW.medida_id, 'norma_id', NEW.norma_id, 'codigo_reporte', NEW.codigo_reporte, 'aplicable_desde', NEW.aplicable_desde, 'aplicable_hasta', NEW.aplicable_hasta, 'reportar_hasta', NEW.reportar_hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_medida_alivio__aud_update AFTER UPDATE ON cre_medida_alivio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_medida_alivio', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_medida_alivio|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.medida_id AS TEXT) AS rid,
               json_object('medida_id', OLD.medida_id, 'norma_id', OLD.norma_id, 'codigo_reporte', OLD.codigo_reporte, 'aplicable_desde', OLD.aplicable_desde, 'aplicable_hasta', OLD.aplicable_hasta, 'reportar_hasta', OLD.reportar_hasta) AS ant, json_object('medida_id', NEW.medida_id, 'norma_id', NEW.norma_id, 'codigo_reporte', NEW.codigo_reporte, 'aplicable_desde', NEW.aplicable_desde, 'aplicable_hasta', NEW.aplicable_hasta, 'reportar_hasta', NEW.reportar_hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_medida_alivio__aud_delete AFTER DELETE ON cre_medida_alivio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_medida_alivio', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_medida_alivio|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.medida_id AS TEXT) AS rid,
               json_object('medida_id', OLD.medida_id, 'norma_id', OLD.norma_id, 'codigo_reporte', OLD.codigo_reporte, 'aplicable_desde', OLD.aplicable_desde, 'aplicable_hasta', OLD.aplicable_hasta, 'reportar_hasta', OLD.reportar_hasta) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_medida_alivio_territorio__aud_insert AFTER INSERT ON cre_medida_alivio_territorio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_medida_alivio_territorio', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_medida_alivio_territorio|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.territorio_alivio_id AS TEXT) AS rid,
               NULL AS ant, json_object('territorio_alivio_id', NEW.territorio_alivio_id, 'medida_id', NEW.medida_id, 'provincia_id', NEW.provincia_id, 'canton_id', NEW.canton_id, 'parroquia_id', NEW.parroquia_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_medida_alivio_territorio__aud_update AFTER UPDATE ON cre_medida_alivio_territorio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_medida_alivio_territorio', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_medida_alivio_territorio|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.territorio_alivio_id AS TEXT) AS rid,
               json_object('territorio_alivio_id', OLD.territorio_alivio_id, 'medida_id', OLD.medida_id, 'provincia_id', OLD.provincia_id, 'canton_id', OLD.canton_id, 'parroquia_id', OLD.parroquia_id) AS ant, json_object('territorio_alivio_id', NEW.territorio_alivio_id, 'medida_id', NEW.medida_id, 'provincia_id', NEW.provincia_id, 'canton_id', NEW.canton_id, 'parroquia_id', NEW.parroquia_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_medida_alivio_territorio__aud_delete AFTER DELETE ON cre_medida_alivio_territorio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_medida_alivio_territorio', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_medida_alivio_territorio|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.territorio_alivio_id AS TEXT) AS rid,
               json_object('territorio_alivio_id', OLD.territorio_alivio_id, 'medida_id', OLD.medida_id, 'provincia_id', OLD.provincia_id, 'canton_id', OLD.canton_id, 'parroquia_id', OLD.parroquia_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_credito_alivio__aud_insert AFTER INSERT ON cre_credito_alivio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_credito_alivio', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_credito_alivio|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.credito_id || '|' || NEW.medida_id AS TEXT) AS rid,
               NULL AS ant, json_object('credito_id', NEW.credito_id, 'medida_id', NEW.medida_id, 'periodo_gracia', NEW.periodo_gracia, 'numero_periodos_gracia', NEW.numero_periodos_gracia, 'condonacion_interes', NEW.condonacion_interes, 'condonacion_mora', NEW.condonacion_mora, 'condonacion_gastos_legales', NEW.condonacion_gastos_legales, 'condonacion_demanda_judicial', NEW.condonacion_demanda_judicial, 'resolucion_id', NEW.resolucion_id, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_credito_alivio__aud_update AFTER UPDATE ON cre_credito_alivio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_credito_alivio', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_credito_alivio|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.credito_id || '|' || NEW.medida_id AS TEXT) AS rid,
               json_object('credito_id', OLD.credito_id, 'medida_id', OLD.medida_id, 'periodo_gracia', OLD.periodo_gracia, 'numero_periodos_gracia', OLD.numero_periodos_gracia, 'condonacion_interes', OLD.condonacion_interes, 'condonacion_mora', OLD.condonacion_mora, 'condonacion_gastos_legales', OLD.condonacion_gastos_legales, 'condonacion_demanda_judicial', OLD.condonacion_demanda_judicial, 'resolucion_id', OLD.resolucion_id, 'archivo_id', OLD.archivo_id) AS ant, json_object('credito_id', NEW.credito_id, 'medida_id', NEW.medida_id, 'periodo_gracia', NEW.periodo_gracia, 'numero_periodos_gracia', NEW.numero_periodos_gracia, 'condonacion_interes', NEW.condonacion_interes, 'condonacion_mora', NEW.condonacion_mora, 'condonacion_gastos_legales', NEW.condonacion_gastos_legales, 'condonacion_demanda_judicial', NEW.condonacion_demanda_judicial, 'resolucion_id', NEW.resolucion_id, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_credito_alivio__aud_delete AFTER DELETE ON cre_credito_alivio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_credito_alivio', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_credito_alivio|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.credito_id || '|' || OLD.medida_id AS TEXT) AS rid,
               json_object('credito_id', OLD.credito_id, 'medida_id', OLD.medida_id, 'periodo_gracia', OLD.periodo_gracia, 'numero_periodos_gracia', OLD.numero_periodos_gracia, 'condonacion_interes', OLD.condonacion_interes, 'condonacion_mora', OLD.condonacion_mora, 'condonacion_gastos_legales', OLD.condonacion_gastos_legales, 'condonacion_demanda_judicial', OLD.condonacion_demanda_judicial, 'resolucion_id', OLD.resolucion_id, 'archivo_id', OLD.archivo_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_cancelacion_anticipada__aud_insert AFTER INSERT ON cre_cancelacion_anticipada
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_cancelacion_anticipada', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_cancelacion_anticipada|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.precancelacion_id AS TEXT) AS rid,
               NULL AS ant, json_object('precancelacion_id', NEW.precancelacion_id, 'credito_id', NEW.credito_id, 'fecha', NEW.fecha, 'capital_pagado', NEW.capital_pagado, 'total', NEW.total, 'recalculo', NEW.recalculo) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_cancelacion_anticipada__aud_update AFTER UPDATE ON cre_cancelacion_anticipada
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_cancelacion_anticipada', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_cancelacion_anticipada|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.precancelacion_id AS TEXT) AS rid,
               json_object('precancelacion_id', OLD.precancelacion_id, 'credito_id', OLD.credito_id, 'fecha', OLD.fecha, 'capital_pagado', OLD.capital_pagado, 'total', OLD.total, 'recalculo', OLD.recalculo) AS ant, json_object('precancelacion_id', NEW.precancelacion_id, 'credito_id', NEW.credito_id, 'fecha', NEW.fecha, 'capital_pagado', NEW.capital_pagado, 'total', NEW.total, 'recalculo', NEW.recalculo) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_cancelacion_anticipada__aud_delete AFTER DELETE ON cre_cancelacion_anticipada
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_cancelacion_anticipada', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_cancelacion_anticipada|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.precancelacion_id AS TEXT) AS rid,
               json_object('precancelacion_id', OLD.precancelacion_id, 'credito_id', OLD.credito_id, 'fecha', OLD.fecha, 'capital_pagado', OLD.capital_pagado, 'total', OLD.total, 'recalculo', OLD.recalculo) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_revision_cartera__aud_insert AFTER INSERT ON cre_revision_cartera
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_revision_cartera', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_revision_cartera|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.revision_cartera_id AS TEXT) AS rid,
               NULL AS ant, json_object('revision_cartera_id', NEW.revision_cartera_id, 'periodicidad', NEW.periodicidad, 'fecha_corte', NEW.fecha_corte, 'morosidad_ampliada', NEW.morosidad_ampliada, 'cobertura_provisiones', NEW.cobertura_provisiones, 'conclusiones', NEW.conclusiones, 'revisado_por', NEW.revisado_por) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_revision_cartera__aud_update AFTER UPDATE ON cre_revision_cartera
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_revision_cartera', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_revision_cartera|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.revision_cartera_id AS TEXT) AS rid,
               json_object('revision_cartera_id', OLD.revision_cartera_id, 'periodicidad', OLD.periodicidad, 'fecha_corte', OLD.fecha_corte, 'morosidad_ampliada', OLD.morosidad_ampliada, 'cobertura_provisiones', OLD.cobertura_provisiones, 'conclusiones', OLD.conclusiones, 'revisado_por', OLD.revisado_por) AS ant, json_object('revision_cartera_id', NEW.revision_cartera_id, 'periodicidad', NEW.periodicidad, 'fecha_corte', NEW.fecha_corte, 'morosidad_ampliada', NEW.morosidad_ampliada, 'cobertura_provisiones', NEW.cobertura_provisiones, 'conclusiones', NEW.conclusiones, 'revisado_por', NEW.revisado_por) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_revision_cartera__aud_delete AFTER DELETE ON cre_revision_cartera
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_revision_cartera', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_revision_cartera|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.revision_cartera_id AS TEXT) AS rid,
               json_object('revision_cartera_id', OLD.revision_cartera_id, 'periodicidad', OLD.periodicidad, 'fecha_corte', OLD.fecha_corte, 'morosidad_ampliada', OLD.morosidad_ampliada, 'cobertura_provisiones', OLD.cobertura_provisiones, 'conclusiones', OLD.conclusiones, 'revisado_por', OLD.revisado_por) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_revision_expediente__aud_insert AFTER INSERT ON cre_revision_expediente
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_revision_expediente', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_revision_expediente|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.revision_cartera_id || '|' || NEW.expediente_credito_id AS TEXT) AS rid,
               NULL AS ant, json_object('revision_cartera_id', NEW.revision_cartera_id, 'expediente_credito_id', NEW.expediente_credito_id, 'resultado', NEW.resultado, 'observaciones', NEW.observaciones) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_revision_expediente__aud_update AFTER UPDATE ON cre_revision_expediente
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_revision_expediente', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_revision_expediente|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.revision_cartera_id || '|' || NEW.expediente_credito_id AS TEXT) AS rid,
               json_object('revision_cartera_id', OLD.revision_cartera_id, 'expediente_credito_id', OLD.expediente_credito_id, 'resultado', OLD.resultado, 'observaciones', OLD.observaciones) AS ant, json_object('revision_cartera_id', NEW.revision_cartera_id, 'expediente_credito_id', NEW.expediente_credito_id, 'resultado', NEW.resultado, 'observaciones', NEW.observaciones) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_revision_expediente__aud_delete AFTER DELETE ON cre_revision_expediente
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_revision_expediente', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_revision_expediente|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.revision_cartera_id || '|' || OLD.expediente_credito_id AS TEXT) AS rid,
               json_object('revision_cartera_id', OLD.revision_cartera_id, 'expediente_credito_id', OLD.expediente_credito_id, 'resultado', OLD.resultado, 'observaciones', OLD.observaciones) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_dacion_pago__aud_insert AFTER INSERT ON cre_dacion_pago
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_dacion_pago', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_dacion_pago|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.dacion_id AS TEXT) AS rid,
               NULL AS ant, json_object('dacion_id', NEW.dacion_id, 'credito_id', NEW.credito_id, 'bien', NEW.bien, 'fecha_recepcion', NEW.fecha_recepcion, 'valor_avaluo', NEW.valor_avaluo, 'deuda_extinguida', NEW.deuda_extinguida, 'valor_libros', NEW.valor_libros, 'fecha_limite_tenencia', NEW.fecha_limite_tenencia, 'fecha_enajenacion', NEW.fecha_enajenacion, 'valor_enajenacion', NEW.valor_enajenacion, 'resolucion_id', NEW.resolucion_id, 'asiento_id', NEW.asiento_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_dacion_pago__aud_update AFTER UPDATE ON cre_dacion_pago
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_dacion_pago', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_dacion_pago|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.dacion_id AS TEXT) AS rid,
               json_object('dacion_id', OLD.dacion_id, 'credito_id', OLD.credito_id, 'bien', OLD.bien, 'fecha_recepcion', OLD.fecha_recepcion, 'valor_avaluo', OLD.valor_avaluo, 'deuda_extinguida', OLD.deuda_extinguida, 'valor_libros', OLD.valor_libros, 'fecha_limite_tenencia', OLD.fecha_limite_tenencia, 'fecha_enajenacion', OLD.fecha_enajenacion, 'valor_enajenacion', OLD.valor_enajenacion, 'resolucion_id', OLD.resolucion_id, 'asiento_id', OLD.asiento_id) AS ant, json_object('dacion_id', NEW.dacion_id, 'credito_id', NEW.credito_id, 'bien', NEW.bien, 'fecha_recepcion', NEW.fecha_recepcion, 'valor_avaluo', NEW.valor_avaluo, 'deuda_extinguida', NEW.deuda_extinguida, 'valor_libros', NEW.valor_libros, 'fecha_limite_tenencia', NEW.fecha_limite_tenencia, 'fecha_enajenacion', NEW.fecha_enajenacion, 'valor_enajenacion', NEW.valor_enajenacion, 'resolucion_id', NEW.resolucion_id, 'asiento_id', NEW.asiento_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_dacion_pago__aud_delete AFTER DELETE ON cre_dacion_pago
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_dacion_pago', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_dacion_pago|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.dacion_id AS TEXT) AS rid,
               json_object('dacion_id', OLD.dacion_id, 'credito_id', OLD.credito_id, 'bien', OLD.bien, 'fecha_recepcion', OLD.fecha_recepcion, 'valor_avaluo', OLD.valor_avaluo, 'deuda_extinguida', OLD.deuda_extinguida, 'valor_libros', OLD.valor_libros, 'fecha_limite_tenencia', OLD.fecha_limite_tenencia, 'fecha_enajenacion', OLD.fecha_enajenacion, 'valor_enajenacion', OLD.valor_enajenacion, 'resolucion_id', OLD.resolucion_id, 'asiento_id', OLD.asiento_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_remate_garantia__aud_insert AFTER INSERT ON cre_remate_garantia
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_remate_garantia', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_remate_garantia|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.remate_id AS TEXT) AS rid,
               NULL AS ant, json_object('remate_id', NEW.remate_id, 'garantia_id', NEW.garantia_id, 'fecha', NEW.fecha, 'valor_adjudicado', NEW.valor_adjudicado, 'juicio', NEW.juicio, 'asiento_id', NEW.asiento_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_remate_garantia__aud_update AFTER UPDATE ON cre_remate_garantia
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_remate_garantia', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_remate_garantia|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.remate_id AS TEXT) AS rid,
               json_object('remate_id', OLD.remate_id, 'garantia_id', OLD.garantia_id, 'fecha', OLD.fecha, 'valor_adjudicado', OLD.valor_adjudicado, 'juicio', OLD.juicio, 'asiento_id', OLD.asiento_id) AS ant, json_object('remate_id', NEW.remate_id, 'garantia_id', NEW.garantia_id, 'fecha', NEW.fecha, 'valor_adjudicado', NEW.valor_adjudicado, 'juicio', NEW.juicio, 'asiento_id', NEW.asiento_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_remate_garantia__aud_delete AFTER DELETE ON cre_remate_garantia
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_remate_garantia', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_remate_garantia|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.remate_id AS TEXT) AS rid,
               json_object('remate_id', OLD.remate_id, 'garantia_id', OLD.garantia_id, 'fecha', OLD.fecha, 'valor_adjudicado', OLD.valor_adjudicado, 'juicio', OLD.juicio, 'asiento_id', OLD.asiento_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_castigo_credito__aud_insert AFTER INSERT ON cre_castigo_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_castigo_credito', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_castigo_credito|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.castigo_id AS TEXT) AS rid,
               NULL AS ant, json_object('castigo_id', NEW.castigo_id, 'credito_id', NEW.credito_id, 'fecha', NEW.fecha, 'capital', NEW.capital, 'intereses', NEW.intereses, 'resolucion_id', NEW.resolucion_id, 'asiento_id', NEW.asiento_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_castigo_credito__aud_update AFTER UPDATE ON cre_castigo_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_castigo_credito', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_castigo_credito|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.castigo_id AS TEXT) AS rid,
               json_object('castigo_id', OLD.castigo_id, 'credito_id', OLD.credito_id, 'fecha', OLD.fecha, 'capital', OLD.capital, 'intereses', OLD.intereses, 'resolucion_id', OLD.resolucion_id, 'asiento_id', OLD.asiento_id) AS ant, json_object('castigo_id', NEW.castigo_id, 'credito_id', NEW.credito_id, 'fecha', NEW.fecha, 'capital', NEW.capital, 'intereses', NEW.intereses, 'resolucion_id', NEW.resolucion_id, 'asiento_id', NEW.asiento_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_castigo_credito__aud_delete AFTER DELETE ON cre_castigo_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_castigo_credito', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_castigo_credito|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.castigo_id AS TEXT) AS rid,
               json_object('castigo_id', OLD.castigo_id, 'credito_id', OLD.credito_id, 'fecha', OLD.fecha, 'capital', OLD.capital, 'intereses', OLD.intereses, 'resolucion_id', OLD.resolucion_id, 'asiento_id', OLD.asiento_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_pago_credito__aud_insert AFTER INSERT ON cre_pago_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_pago_credito', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_pago_credito|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.pago_id AS TEXT) AS rid,
               NULL AS ant, json_object('pago_id', NEW.pago_id, 'transaccion_id', NEW.transaccion_id, 'credito_id', NEW.credito_id, 'canal_id', NEW.canal_id, 'valor', NEW.valor) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_pago_credito__aud_update AFTER UPDATE ON cre_pago_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_pago_credito', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_pago_credito|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.pago_id AS TEXT) AS rid,
               json_object('pago_id', OLD.pago_id, 'transaccion_id', OLD.transaccion_id, 'credito_id', OLD.credito_id, 'canal_id', OLD.canal_id, 'valor', OLD.valor) AS ant, json_object('pago_id', NEW.pago_id, 'transaccion_id', NEW.transaccion_id, 'credito_id', NEW.credito_id, 'canal_id', NEW.canal_id, 'valor', NEW.valor) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_pago_credito__aud_delete AFTER DELETE ON cre_pago_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_pago_credito', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_pago_credito|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.pago_id AS TEXT) AS rid,
               json_object('pago_id', OLD.pago_id, 'transaccion_id', OLD.transaccion_id, 'credito_id', OLD.credito_id, 'canal_id', OLD.canal_id, 'valor', OLD.valor) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_pago_detalle__aud_insert AFTER INSERT ON cre_pago_detalle
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_pago_detalle', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_pago_detalle|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.pago_detalle_id AS TEXT) AS rid,
               NULL AS ant, json_object('pago_detalle_id', NEW.pago_detalle_id, 'pago_id', NEW.pago_id, 'cuota_id', NEW.cuota_id, 'cargo_id', NEW.cargo_id, 'componente', NEW.componente, 'valor', NEW.valor) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_pago_detalle__aud_update AFTER UPDATE ON cre_pago_detalle
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_pago_detalle', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_pago_detalle|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.pago_detalle_id AS TEXT) AS rid,
               json_object('pago_detalle_id', OLD.pago_detalle_id, 'pago_id', OLD.pago_id, 'cuota_id', OLD.cuota_id, 'cargo_id', OLD.cargo_id, 'componente', OLD.componente, 'valor', OLD.valor) AS ant, json_object('pago_detalle_id', NEW.pago_detalle_id, 'pago_id', NEW.pago_id, 'cuota_id', NEW.cuota_id, 'cargo_id', NEW.cargo_id, 'componente', NEW.componente, 'valor', NEW.valor) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_pago_detalle__aud_delete AFTER DELETE ON cre_pago_detalle
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_pago_detalle', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_pago_detalle|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.pago_detalle_id AS TEXT) AS rid,
               json_object('pago_detalle_id', OLD.pago_detalle_id, 'pago_id', OLD.pago_id, 'cuota_id', OLD.cuota_id, 'cargo_id', OLD.cargo_id, 'componente', OLD.componente, 'valor', OLD.valor) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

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
               json_object('pago_fuente_id', OLD.pago_fuente_id, 'pago_id', OLD.pago_id, 'tipo_fuente', OLD.tipo_fuente, 'cuenta_ahorro_id', OLD.cuenta_ahorro_id, 'cuenta_inst_id', OLD.cuenta_inst_id, 'referencia', OLD.referencia, 'valor', OLD.valor) AS ant, json_object('pago_fuente_id', NEW.pago_fuente_id, 'pago_id', NEW.pago_id, 'tipo_fuente', NEW.tipo_fuente, 'cuenta_ahorro_id', NEW.cuenta_ahorro_id, 'cuenta_inst_id', NEW.cuenta_inst_id, 'referencia', NEW.referencia, 'valor', NEW.valor) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_pago_fuente__aud_delete AFTER DELETE ON cre_pago_fuente
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_pago_fuente', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_pago_fuente|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.pago_fuente_id AS TEXT) AS rid,
               json_object('pago_fuente_id', OLD.pago_fuente_id, 'pago_id', OLD.pago_id, 'tipo_fuente', OLD.tipo_fuente, 'cuenta_ahorro_id', OLD.cuenta_ahorro_id, 'cuenta_inst_id', OLD.cuenta_inst_id, 'referencia', OLD.referencia, 'valor', OLD.valor) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_apo_producto_aportacion__aud_insert AFTER INSERT ON apo_producto_aportacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_producto_aportacion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_producto_aportacion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.producto_aportacion_id AS TEXT) AS rid,
               NULL AS ant, json_object('producto_aportacion_id', NEW.producto_aportacion_id, 'codigo', NEW.codigo, 'nombre', NEW.nombre, 'estado', NEW.estado, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_apo_producto_aportacion__aud_update AFTER UPDATE ON apo_producto_aportacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_producto_aportacion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_producto_aportacion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.producto_aportacion_id AS TEXT) AS rid,
               json_object('producto_aportacion_id', OLD.producto_aportacion_id, 'codigo', OLD.codigo, 'nombre', OLD.nombre, 'estado', OLD.estado, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'resolucion_id', OLD.resolucion_id) AS ant, json_object('producto_aportacion_id', NEW.producto_aportacion_id, 'codigo', NEW.codigo, 'nombre', NEW.nombre, 'estado', NEW.estado, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_apo_producto_aportacion__aud_delete AFTER DELETE ON apo_producto_aportacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_producto_aportacion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_producto_aportacion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.producto_aportacion_id AS TEXT) AS rid,
               json_object('producto_aportacion_id', OLD.producto_aportacion_id, 'codigo', OLD.codigo, 'nombre', OLD.nombre, 'estado', OLD.estado, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'resolucion_id', OLD.resolucion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_apo_version_producto__aud_insert AFTER INSERT ON apo_version_producto
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_version_producto', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_version_producto|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.version_producto_id AS TEXT) AS rid,
               NULL AS ant, json_object('version_producto_id', NEW.version_producto_id, 'producto_aportacion_id', NEW.producto_aportacion_id, 'numero_version', NEW.numero_version, 'codigo', NEW.codigo, 'activo', NEW.activo, 'valor_nominal', NEW.valor_nominal, 'aporte_periodico', NEW.aporte_periodico, 'periodicidad', NEW.periodicidad, 'permite_transferencia', NEW.permite_transferencia, 'permite_aplicacion_credito', NEW.permite_aplicacion_credito, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_apo_version_producto__aud_update AFTER UPDATE ON apo_version_producto
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_version_producto', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_version_producto|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.version_producto_id AS TEXT) AS rid,
               json_object('version_producto_id', OLD.version_producto_id, 'producto_aportacion_id', OLD.producto_aportacion_id, 'numero_version', OLD.numero_version, 'codigo', OLD.codigo, 'activo', OLD.activo, 'valor_nominal', OLD.valor_nominal, 'aporte_periodico', OLD.aporte_periodico, 'periodicidad', OLD.periodicidad, 'permite_transferencia', OLD.permite_transferencia, 'permite_aplicacion_credito', OLD.permite_aplicacion_credito, 'resolucion_id', OLD.resolucion_id) AS ant, json_object('version_producto_id', NEW.version_producto_id, 'producto_aportacion_id', NEW.producto_aportacion_id, 'numero_version', NEW.numero_version, 'codigo', NEW.codigo, 'activo', NEW.activo, 'valor_nominal', NEW.valor_nominal, 'aporte_periodico', NEW.aporte_periodico, 'periodicidad', NEW.periodicidad, 'permite_transferencia', NEW.permite_transferencia, 'permite_aplicacion_credito', NEW.permite_aplicacion_credito, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_apo_version_producto__aud_delete AFTER DELETE ON apo_version_producto
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_version_producto', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_version_producto|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.version_producto_id AS TEXT) AS rid,
               json_object('version_producto_id', OLD.version_producto_id, 'producto_aportacion_id', OLD.producto_aportacion_id, 'numero_version', OLD.numero_version, 'codigo', OLD.codigo, 'activo', OLD.activo, 'valor_nominal', OLD.valor_nominal, 'aporte_periodico', OLD.aporte_periodico, 'periodicidad', OLD.periodicidad, 'permite_transferencia', OLD.permite_transferencia, 'permite_aplicacion_credito', OLD.permite_aplicacion_credito, 'resolucion_id', OLD.resolucion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_apo_cuenta_aportacion__aud_insert AFTER INSERT ON apo_cuenta_aportacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_cuenta_aportacion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_cuenta_aportacion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.cuenta_aportacion_id AS TEXT) AS rid,
               NULL AS ant, json_object('cuenta_aportacion_id', NEW.cuenta_aportacion_id, 'socio_id', NEW.socio_id, 'version_producto_id', NEW.version_producto_id, 'numero_cuenta', NEW.numero_cuenta, 'fecha_apertura', NEW.fecha_apertura, 'capital_aportado', NEW.capital_aportado, 'certificados_emitidos', NEW.certificados_emitidos, 'remanente_pendiente', NEW.remanente_pendiente, 'estado', NEW.estado, 'fecha_cierre', NEW.fecha_cierre) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_apo_cuenta_aportacion__aud_update AFTER UPDATE ON apo_cuenta_aportacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_cuenta_aportacion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_cuenta_aportacion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.cuenta_aportacion_id AS TEXT) AS rid,
               json_object('cuenta_aportacion_id', OLD.cuenta_aportacion_id, 'socio_id', OLD.socio_id, 'version_producto_id', OLD.version_producto_id, 'numero_cuenta', OLD.numero_cuenta, 'fecha_apertura', OLD.fecha_apertura, 'capital_aportado', OLD.capital_aportado, 'certificados_emitidos', OLD.certificados_emitidos, 'remanente_pendiente', OLD.remanente_pendiente, 'estado', OLD.estado, 'fecha_cierre', OLD.fecha_cierre) AS ant, json_object('cuenta_aportacion_id', NEW.cuenta_aportacion_id, 'socio_id', NEW.socio_id, 'version_producto_id', NEW.version_producto_id, 'numero_cuenta', NEW.numero_cuenta, 'fecha_apertura', NEW.fecha_apertura, 'capital_aportado', NEW.capital_aportado, 'certificados_emitidos', NEW.certificados_emitidos, 'remanente_pendiente', NEW.remanente_pendiente, 'estado', NEW.estado, 'fecha_cierre', NEW.fecha_cierre) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_apo_cuenta_aportacion__aud_delete AFTER DELETE ON apo_cuenta_aportacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_cuenta_aportacion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_cuenta_aportacion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.cuenta_aportacion_id AS TEXT) AS rid,
               json_object('cuenta_aportacion_id', OLD.cuenta_aportacion_id, 'socio_id', OLD.socio_id, 'version_producto_id', OLD.version_producto_id, 'numero_cuenta', OLD.numero_cuenta, 'fecha_apertura', OLD.fecha_apertura, 'capital_aportado', OLD.capital_aportado, 'certificados_emitidos', OLD.certificados_emitidos, 'remanente_pendiente', OLD.remanente_pendiente, 'estado', OLD.estado, 'fecha_cierre', OLD.fecha_cierre) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_apo_movimiento_aportacion__aud_insert AFTER INSERT ON apo_movimiento_aportacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_movimiento_aportacion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_movimiento_aportacion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.movimiento_id AS TEXT) AS rid,
               NULL AS ant, json_object('movimiento_id', NEW.movimiento_id, 'transaccion_id', NEW.transaccion_id, 'cuenta_aportacion_id', NEW.cuenta_aportacion_id, 'version_producto_id', NEW.version_producto_id, 'naturaleza', NEW.naturaleza, 'valor', NEW.valor, 'saldo_resultante', NEW.saldo_resultante, 'certificados_emitidos', NEW.certificados_emitidos, 'fecha_valor', NEW.fecha_valor, 'secuencia_movimiento', NEW.secuencia_movimiento, 'revierte_movimiento_id', NEW.revierte_movimiento_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_apo_movimiento_aportacion__aud_update AFTER UPDATE ON apo_movimiento_aportacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_movimiento_aportacion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_movimiento_aportacion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.movimiento_id AS TEXT) AS rid,
               json_object('movimiento_id', OLD.movimiento_id, 'transaccion_id', OLD.transaccion_id, 'cuenta_aportacion_id', OLD.cuenta_aportacion_id, 'version_producto_id', OLD.version_producto_id, 'naturaleza', OLD.naturaleza, 'valor', OLD.valor, 'saldo_resultante', OLD.saldo_resultante, 'certificados_emitidos', OLD.certificados_emitidos, 'fecha_valor', OLD.fecha_valor, 'secuencia_movimiento', OLD.secuencia_movimiento, 'revierte_movimiento_id', OLD.revierte_movimiento_id) AS ant, json_object('movimiento_id', NEW.movimiento_id, 'transaccion_id', NEW.transaccion_id, 'cuenta_aportacion_id', NEW.cuenta_aportacion_id, 'version_producto_id', NEW.version_producto_id, 'naturaleza', NEW.naturaleza, 'valor', NEW.valor, 'saldo_resultante', NEW.saldo_resultante, 'certificados_emitidos', NEW.certificados_emitidos, 'fecha_valor', NEW.fecha_valor, 'secuencia_movimiento', NEW.secuencia_movimiento, 'revierte_movimiento_id', NEW.revierte_movimiento_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_apo_movimiento_aportacion__aud_delete AFTER DELETE ON apo_movimiento_aportacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_movimiento_aportacion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_movimiento_aportacion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.movimiento_id AS TEXT) AS rid,
               json_object('movimiento_id', OLD.movimiento_id, 'transaccion_id', OLD.transaccion_id, 'cuenta_aportacion_id', OLD.cuenta_aportacion_id, 'version_producto_id', OLD.version_producto_id, 'naturaleza', OLD.naturaleza, 'valor', OLD.valor, 'saldo_resultante', OLD.saldo_resultante, 'certificados_emitidos', OLD.certificados_emitidos, 'fecha_valor', OLD.fecha_valor, 'secuencia_movimiento', OLD.secuencia_movimiento, 'revierte_movimiento_id', OLD.revierte_movimiento_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_apo_certificado_aportacion__aud_insert AFTER INSERT ON apo_certificado_aportacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_certificado_aportacion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_certificado_aportacion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.certificado_id AS TEXT) AS rid,
               NULL AS ant, json_object('certificado_id', NEW.certificado_id, 'cuenta_aportacion_id', NEW.cuenta_aportacion_id, 'socio_titular_id', NEW.socio_titular_id, 'movimiento_origen_id', NEW.movimiento_origen_id, 'numero_certificado', NEW.numero_certificado, 'valor_nominal', NEW.valor_nominal, 'fecha_emision', NEW.fecha_emision, 'estado', NEW.estado, 'fecha_estado', NEW.fecha_estado, 'transferido_a_certificado_id', NEW.transferido_a_certificado_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_apo_certificado_aportacion__aud_update AFTER UPDATE ON apo_certificado_aportacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_certificado_aportacion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_certificado_aportacion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.certificado_id AS TEXT) AS rid,
               json_object('certificado_id', OLD.certificado_id, 'cuenta_aportacion_id', OLD.cuenta_aportacion_id, 'socio_titular_id', OLD.socio_titular_id, 'movimiento_origen_id', OLD.movimiento_origen_id, 'numero_certificado', OLD.numero_certificado, 'valor_nominal', OLD.valor_nominal, 'fecha_emision', OLD.fecha_emision, 'estado', OLD.estado, 'fecha_estado', OLD.fecha_estado, 'transferido_a_certificado_id', OLD.transferido_a_certificado_id) AS ant, json_object('certificado_id', NEW.certificado_id, 'cuenta_aportacion_id', NEW.cuenta_aportacion_id, 'socio_titular_id', NEW.socio_titular_id, 'movimiento_origen_id', NEW.movimiento_origen_id, 'numero_certificado', NEW.numero_certificado, 'valor_nominal', NEW.valor_nominal, 'fecha_emision', NEW.fecha_emision, 'estado', NEW.estado, 'fecha_estado', NEW.fecha_estado, 'transferido_a_certificado_id', NEW.transferido_a_certificado_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_apo_certificado_aportacion__aud_delete AFTER DELETE ON apo_certificado_aportacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'apo_certificado_aportacion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|apo_certificado_aportacion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.certificado_id AS TEXT) AS rid,
               json_object('certificado_id', OLD.certificado_id, 'cuenta_aportacion_id', OLD.cuenta_aportacion_id, 'socio_titular_id', OLD.socio_titular_id, 'movimiento_origen_id', OLD.movimiento_origen_id, 'numero_certificado', OLD.numero_certificado, 'valor_nominal', OLD.valor_nominal, 'fecha_emision', OLD.fecha_emision, 'estado', OLD.estado, 'fecha_estado', OLD.fecha_estado, 'transferido_a_certificado_id', OLD.transferido_a_certificado_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_fon_fondo_institucional__aud_insert AFTER INSERT ON fon_fondo_institucional
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'fon_fondo_institucional', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|fon_fondo_institucional|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.fondo_id AS TEXT) AS rid,
               NULL AS ant, json_object('fondo_id', NEW.fondo_id, 'codigo', NEW.codigo, 'nombre', NEW.nombre, 'saldo_disponible', NEW.saldo_disponible, 'activo', NEW.activo, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_fon_fondo_institucional__aud_update AFTER UPDATE ON fon_fondo_institucional
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'fon_fondo_institucional', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|fon_fondo_institucional|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.fondo_id AS TEXT) AS rid,
               json_object('fondo_id', OLD.fondo_id, 'codigo', OLD.codigo, 'nombre', OLD.nombre, 'saldo_disponible', OLD.saldo_disponible, 'activo', OLD.activo, 'resolucion_id', OLD.resolucion_id) AS ant, json_object('fondo_id', NEW.fondo_id, 'codigo', NEW.codigo, 'nombre', NEW.nombre, 'saldo_disponible', NEW.saldo_disponible, 'activo', NEW.activo, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_fon_fondo_institucional__aud_delete AFTER DELETE ON fon_fondo_institucional
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'fon_fondo_institucional', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|fon_fondo_institucional|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.fondo_id AS TEXT) AS rid,
               json_object('fondo_id', OLD.fondo_id, 'codigo', OLD.codigo, 'nombre', OLD.nombre, 'saldo_disponible', OLD.saldo_disponible, 'activo', OLD.activo, 'resolucion_id', OLD.resolucion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_fon_politica_fondo__aud_insert AFTER INSERT ON fon_politica_fondo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'fon_politica_fondo', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|fon_politica_fondo|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.politica_fondo_id AS TEXT) AS rid,
               NULL AS ant, json_object('politica_fondo_id', NEW.politica_fondo_id, 'fondo_id', NEW.fondo_id, 'numero_version', NEW.numero_version, 'modalidad', NEW.modalidad, 'contribucion_periodica', NEW.contribucion_periodica, 'periodicidad', NEW.periodicidad, 'devolutivo', NEW.devolutivo, 'activa', NEW.activa, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_fon_politica_fondo__aud_update AFTER UPDATE ON fon_politica_fondo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'fon_politica_fondo', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|fon_politica_fondo|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.politica_fondo_id AS TEXT) AS rid,
               json_object('politica_fondo_id', OLD.politica_fondo_id, 'fondo_id', OLD.fondo_id, 'numero_version', OLD.numero_version, 'modalidad', OLD.modalidad, 'contribucion_periodica', OLD.contribucion_periodica, 'periodicidad', OLD.periodicidad, 'devolutivo', OLD.devolutivo, 'activa', OLD.activa, 'resolucion_id', OLD.resolucion_id) AS ant, json_object('politica_fondo_id', NEW.politica_fondo_id, 'fondo_id', NEW.fondo_id, 'numero_version', NEW.numero_version, 'modalidad', NEW.modalidad, 'contribucion_periodica', NEW.contribucion_periodica, 'periodicidad', NEW.periodicidad, 'devolutivo', NEW.devolutivo, 'activa', NEW.activa, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_fon_politica_fondo__aud_delete AFTER DELETE ON fon_politica_fondo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'fon_politica_fondo', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|fon_politica_fondo|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.politica_fondo_id AS TEXT) AS rid,
               json_object('politica_fondo_id', OLD.politica_fondo_id, 'fondo_id', OLD.fondo_id, 'numero_version', OLD.numero_version, 'modalidad', OLD.modalidad, 'contribucion_periodica', OLD.contribucion_periodica, 'periodicidad', OLD.periodicidad, 'devolutivo', OLD.devolutivo, 'activa', OLD.activa, 'resolucion_id', OLD.resolucion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_fon_movimiento_fondo__aud_insert AFTER INSERT ON fon_movimiento_fondo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'fon_movimiento_fondo', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|fon_movimiento_fondo|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.movimiento_fondo_id AS TEXT) AS rid,
               NULL AS ant, json_object('movimiento_fondo_id', NEW.movimiento_fondo_id, 'fondo_id', NEW.fondo_id, 'transaccion_id', NEW.transaccion_id, 'socio_id', NEW.socio_id, 'tipo_movimiento', NEW.tipo_movimiento, 'naturaleza', NEW.naturaleza, 'valor', NEW.valor, 'saldo_resultante', NEW.saldo_resultante, 'evento_clave', NEW.evento_clave, 'fecha_valor', NEW.fecha_valor) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_fon_movimiento_fondo__aud_update AFTER UPDATE ON fon_movimiento_fondo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'fon_movimiento_fondo', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|fon_movimiento_fondo|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.movimiento_fondo_id AS TEXT) AS rid,
               json_object('movimiento_fondo_id', OLD.movimiento_fondo_id, 'fondo_id', OLD.fondo_id, 'transaccion_id', OLD.transaccion_id, 'socio_id', OLD.socio_id, 'tipo_movimiento', OLD.tipo_movimiento, 'naturaleza', OLD.naturaleza, 'valor', OLD.valor, 'saldo_resultante', OLD.saldo_resultante, 'evento_clave', OLD.evento_clave, 'fecha_valor', OLD.fecha_valor) AS ant, json_object('movimiento_fondo_id', NEW.movimiento_fondo_id, 'fondo_id', NEW.fondo_id, 'transaccion_id', NEW.transaccion_id, 'socio_id', NEW.socio_id, 'tipo_movimiento', NEW.tipo_movimiento, 'naturaleza', NEW.naturaleza, 'valor', NEW.valor, 'saldo_resultante', NEW.saldo_resultante, 'evento_clave', NEW.evento_clave, 'fecha_valor', NEW.fecha_valor) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_fon_movimiento_fondo__aud_delete AFTER DELETE ON fon_movimiento_fondo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'fon_movimiento_fondo', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|fon_movimiento_fondo|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.movimiento_fondo_id AS TEXT) AS rid,
               json_object('movimiento_fondo_id', OLD.movimiento_fondo_id, 'fondo_id', OLD.fondo_id, 'transaccion_id', OLD.transaccion_id, 'socio_id', OLD.socio_id, 'tipo_movimiento', OLD.tipo_movimiento, 'naturaleza', OLD.naturaleza, 'valor', OLD.valor, 'saldo_resultante', OLD.saldo_resultante, 'evento_clave', OLD.evento_clave, 'fecha_valor', OLD.fecha_valor) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rec_politica_cuota__aud_insert AFTER INSERT ON rec_politica_cuota
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rec_politica_cuota', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rec_politica_cuota|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.politica_cuota_id AS TEXT) AS rid,
               NULL AS ant, json_object('politica_cuota_id', NEW.politica_cuota_id, 'codigo', NEW.codigo, 'numero_version', NEW.numero_version, 'monto_referencial', NEW.monto_referencial, 'periodicidad', NEW.periodicidad, 'activa', NEW.activa, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rec_politica_cuota__aud_update AFTER UPDATE ON rec_politica_cuota
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rec_politica_cuota', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rec_politica_cuota|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.politica_cuota_id AS TEXT) AS rid,
               json_object('politica_cuota_id', OLD.politica_cuota_id, 'codigo', OLD.codigo, 'numero_version', OLD.numero_version, 'monto_referencial', OLD.monto_referencial, 'periodicidad', OLD.periodicidad, 'activa', OLD.activa, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'resolucion_id', OLD.resolucion_id) AS ant, json_object('politica_cuota_id', NEW.politica_cuota_id, 'codigo', NEW.codigo, 'numero_version', NEW.numero_version, 'monto_referencial', NEW.monto_referencial, 'periodicidad', NEW.periodicidad, 'activa', NEW.activa, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rec_politica_cuota__aud_delete AFTER DELETE ON rec_politica_cuota
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rec_politica_cuota', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rec_politica_cuota|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.politica_cuota_id AS TEXT) AS rid,
               json_object('politica_cuota_id', OLD.politica_cuota_id, 'codigo', OLD.codigo, 'numero_version', OLD.numero_version, 'monto_referencial', OLD.monto_referencial, 'periodicidad', OLD.periodicidad, 'activa', OLD.activa, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'resolucion_id', OLD.resolucion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rec_politica_cuota_regla__aud_insert AFTER INSERT ON rec_politica_cuota_regla
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rec_politica_cuota_regla', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rec_politica_cuota_regla|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.regla_id AS TEXT) AS rid,
               NULL AS ant, json_object('regla_id', NEW.regla_id, 'politica_cuota_id', NEW.politica_cuota_id, 'orden', NEW.orden, 'tipo_destino', NEW.tipo_destino, 'modo', NEW.modo, 'valor_fijo', NEW.valor_fijo, 'porcentaje_millonesimas', NEW.porcentaje_millonesimas, 'destino_id', NEW.destino_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rec_politica_cuota_regla__aud_update AFTER UPDATE ON rec_politica_cuota_regla
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rec_politica_cuota_regla', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rec_politica_cuota_regla|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.regla_id AS TEXT) AS rid,
               json_object('regla_id', OLD.regla_id, 'politica_cuota_id', OLD.politica_cuota_id, 'orden', OLD.orden, 'tipo_destino', OLD.tipo_destino, 'modo', OLD.modo, 'valor_fijo', OLD.valor_fijo, 'porcentaje_millonesimas', OLD.porcentaje_millonesimas, 'destino_id', OLD.destino_id) AS ant, json_object('regla_id', NEW.regla_id, 'politica_cuota_id', NEW.politica_cuota_id, 'orden', NEW.orden, 'tipo_destino', NEW.tipo_destino, 'modo', NEW.modo, 'valor_fijo', NEW.valor_fijo, 'porcentaje_millonesimas', NEW.porcentaje_millonesimas, 'destino_id', NEW.destino_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rec_politica_cuota_regla__aud_delete AFTER DELETE ON rec_politica_cuota_regla
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rec_politica_cuota_regla', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rec_politica_cuota_regla|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.regla_id AS TEXT) AS rid,
               json_object('regla_id', OLD.regla_id, 'politica_cuota_id', OLD.politica_cuota_id, 'orden', OLD.orden, 'tipo_destino', OLD.tipo_destino, 'modo', OLD.modo, 'valor_fijo', OLD.valor_fijo, 'porcentaje_millonesimas', OLD.porcentaje_millonesimas, 'destino_id', OLD.destino_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rec_recaudacion_aplicacion__aud_insert AFTER INSERT ON rec_recaudacion_aplicacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rec_recaudacion_aplicacion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rec_recaudacion_aplicacion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.aplicacion_id AS TEXT) AS rid,
               NULL AS ant, json_object('aplicacion_id', NEW.aplicacion_id, 'transaccion_id', NEW.transaccion_id, 'politica_cuota_id', NEW.politica_cuota_id, 'socio_id', NEW.socio_id, 'tipo_destino', NEW.tipo_destino, 'destino_id', NEW.destino_id, 'valor', NEW.valor) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rec_recaudacion_aplicacion__aud_update AFTER UPDATE ON rec_recaudacion_aplicacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rec_recaudacion_aplicacion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rec_recaudacion_aplicacion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.aplicacion_id AS TEXT) AS rid,
               json_object('aplicacion_id', OLD.aplicacion_id, 'transaccion_id', OLD.transaccion_id, 'politica_cuota_id', OLD.politica_cuota_id, 'socio_id', OLD.socio_id, 'tipo_destino', OLD.tipo_destino, 'destino_id', OLD.destino_id, 'valor', OLD.valor) AS ant, json_object('aplicacion_id', NEW.aplicacion_id, 'transaccion_id', NEW.transaccion_id, 'politica_cuota_id', NEW.politica_cuota_id, 'socio_id', NEW.socio_id, 'tipo_destino', NEW.tipo_destino, 'destino_id', NEW.destino_id, 'valor', NEW.valor) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rec_recaudacion_aplicacion__aud_delete AFTER DELETE ON rec_recaudacion_aplicacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rec_recaudacion_aplicacion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rec_recaudacion_aplicacion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.aplicacion_id AS TEXT) AS rid,
               json_object('aplicacion_id', OLD.aplicacion_id, 'transaccion_id', OLD.transaccion_id, 'politica_cuota_id', OLD.politica_cuota_id, 'socio_id', OLD.socio_id, 'tipo_destino', OLD.tipo_destino, 'destino_id', OLD.destino_id, 'valor', OLD.valor) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_matriz_calificacion__aud_insert AFTER INSERT ON cre_matriz_calificacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_matriz_calificacion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_matriz_calificacion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.matriz_calificacion_id AS TEXT) AS rid,
               NULL AS ant, json_object('matriz_calificacion_id', NEW.matriz_calificacion_id, 'articulo_id', NEW.articulo_id, 'tipo_activo', NEW.tipo_activo, 'segmento_id', NEW.segmento_id, 'categoria', NEW.categoria, 'metodo', NEW.metodo, 'dias_desde', NEW.dias_desde, 'dias_hasta', NEW.dias_hasta, 'pct_minimo', NEW.pct_minimo, 'pct_maximo', NEW.pct_maximo, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'registrado_en', NEW.registrado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_matriz_calificacion__aud_update AFTER UPDATE ON cre_matriz_calificacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_matriz_calificacion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_matriz_calificacion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.matriz_calificacion_id AS TEXT) AS rid,
               json_object('matriz_calificacion_id', OLD.matriz_calificacion_id, 'articulo_id', OLD.articulo_id, 'tipo_activo', OLD.tipo_activo, 'segmento_id', OLD.segmento_id, 'categoria', OLD.categoria, 'metodo', OLD.metodo, 'dias_desde', OLD.dias_desde, 'dias_hasta', OLD.dias_hasta, 'pct_minimo', OLD.pct_minimo, 'pct_maximo', OLD.pct_maximo, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'registrado_en', OLD.registrado_en) AS ant, json_object('matriz_calificacion_id', NEW.matriz_calificacion_id, 'articulo_id', NEW.articulo_id, 'tipo_activo', NEW.tipo_activo, 'segmento_id', NEW.segmento_id, 'categoria', NEW.categoria, 'metodo', NEW.metodo, 'dias_desde', NEW.dias_desde, 'dias_hasta', NEW.dias_hasta, 'pct_minimo', NEW.pct_minimo, 'pct_maximo', NEW.pct_maximo, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'registrado_en', NEW.registrado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_matriz_calificacion__aud_delete AFTER DELETE ON cre_matriz_calificacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_matriz_calificacion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_matriz_calificacion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.matriz_calificacion_id AS TEXT) AS rid,
               json_object('matriz_calificacion_id', OLD.matriz_calificacion_id, 'articulo_id', OLD.articulo_id, 'tipo_activo', OLD.tipo_activo, 'segmento_id', OLD.segmento_id, 'categoria', OLD.categoria, 'metodo', OLD.metodo, 'dias_desde', OLD.dias_desde, 'dias_hasta', OLD.dias_hasta, 'pct_minimo', OLD.pct_minimo, 'pct_maximo', OLD.pct_maximo, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'registrado_en', OLD.registrado_en) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_politica_provision__aud_insert AFTER INSERT ON cre_politica_provision
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_politica_provision', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_politica_provision|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.politica_provision_id AS TEXT) AS rid,
               NULL AS ant, json_object('politica_provision_id', NEW.politica_provision_id, 'matriz_calificacion_id', NEW.matriz_calificacion_id, 'pct_provision', NEW.pct_provision, 'resolucion_id', NEW.resolucion_id, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'registrado_en', NEW.registrado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_politica_provision__aud_update AFTER UPDATE ON cre_politica_provision
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_politica_provision', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_politica_provision|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.politica_provision_id AS TEXT) AS rid,
               json_object('politica_provision_id', OLD.politica_provision_id, 'matriz_calificacion_id', OLD.matriz_calificacion_id, 'pct_provision', OLD.pct_provision, 'resolucion_id', OLD.resolucion_id, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'registrado_en', OLD.registrado_en) AS ant, json_object('politica_provision_id', NEW.politica_provision_id, 'matriz_calificacion_id', NEW.matriz_calificacion_id, 'pct_provision', NEW.pct_provision, 'resolucion_id', NEW.resolucion_id, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'registrado_en', NEW.registrado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_politica_provision__aud_delete AFTER DELETE ON cre_politica_provision
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_politica_provision', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_politica_provision|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.politica_provision_id AS TEXT) AS rid,
               json_object('politica_provision_id', OLD.politica_provision_id, 'matriz_calificacion_id', OLD.matriz_calificacion_id, 'pct_provision', OLD.pct_provision, 'resolucion_id', OLD.resolucion_id, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'registrado_en', OLD.registrado_en) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_corte_credito__aud_insert AFTER INSERT ON cre_corte_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_corte_credito', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_corte_credito|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.credito_id || '|' || NEW.fecha_corte AS TEXT) AS rid,
               NULL AS ant, json_object('credito_id', NEW.credito_id, 'fecha_corte', NEW.fecha_corte, 'periodo_contable_id', NEW.periodo_contable_id, 'dias_mora', NEW.dias_mora, 'categoria', NEW.categoria, 'politica_provision_id', NEW.politica_provision_id, 'por_vencer', NEW.por_vencer, 'no_devenga', NEW.no_devenga, 'vencido', NEW.vencido, 'saldo_total', NEW.saldo_total, 'cuota_periodo', NEW.cuota_periodo, 'tipo_operacion', NEW.tipo_operacion, 'forma_cancelacion', NEW.forma_cancelacion, 'valor_demanda_judicial', NEW.valor_demanda_judicial, 'valor_castigado', NEW.valor_castigado, 'fecha_castigo', NEW.fecha_castigo, 'cobertura_autoliquidable', NEW.cobertura_autoliquidable, 'base_provision', NEW.base_provision, 'provision_requerida', NEW.provision_requerida, 'provision_constituida', NEW.provision_constituida, 'interes_devengado', NEW.interes_devengado, 'interes_en_suspenso', NEW.interes_en_suspenso, 'cobertura_hipotecaria', NEW.cobertura_hipotecaria, 'gastos_cobranza_extrajudicial', NEW.gastos_cobranza_extrajudicial, 'gastos_cobranza_judicial', NEW.gastos_cobranza_judicial) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_corte_credito__aud_update AFTER UPDATE ON cre_corte_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_corte_credito', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_corte_credito|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.credito_id || '|' || NEW.fecha_corte AS TEXT) AS rid,
               json_object('credito_id', OLD.credito_id, 'fecha_corte', OLD.fecha_corte, 'periodo_contable_id', OLD.periodo_contable_id, 'dias_mora', OLD.dias_mora, 'categoria', OLD.categoria, 'politica_provision_id', OLD.politica_provision_id, 'por_vencer', OLD.por_vencer, 'no_devenga', OLD.no_devenga, 'vencido', OLD.vencido, 'saldo_total', OLD.saldo_total, 'cuota_periodo', OLD.cuota_periodo, 'tipo_operacion', OLD.tipo_operacion, 'forma_cancelacion', OLD.forma_cancelacion, 'valor_demanda_judicial', OLD.valor_demanda_judicial, 'valor_castigado', OLD.valor_castigado, 'fecha_castigo', OLD.fecha_castigo, 'cobertura_autoliquidable', OLD.cobertura_autoliquidable, 'base_provision', OLD.base_provision, 'provision_requerida', OLD.provision_requerida, 'provision_constituida', OLD.provision_constituida, 'interes_devengado', OLD.interes_devengado, 'interes_en_suspenso', OLD.interes_en_suspenso, 'cobertura_hipotecaria', OLD.cobertura_hipotecaria, 'gastos_cobranza_extrajudicial', OLD.gastos_cobranza_extrajudicial, 'gastos_cobranza_judicial', OLD.gastos_cobranza_judicial) AS ant, json_object('credito_id', NEW.credito_id, 'fecha_corte', NEW.fecha_corte, 'periodo_contable_id', NEW.periodo_contable_id, 'dias_mora', NEW.dias_mora, 'categoria', NEW.categoria, 'politica_provision_id', NEW.politica_provision_id, 'por_vencer', NEW.por_vencer, 'no_devenga', NEW.no_devenga, 'vencido', NEW.vencido, 'saldo_total', NEW.saldo_total, 'cuota_periodo', NEW.cuota_periodo, 'tipo_operacion', NEW.tipo_operacion, 'forma_cancelacion', NEW.forma_cancelacion, 'valor_demanda_judicial', NEW.valor_demanda_judicial, 'valor_castigado', NEW.valor_castigado, 'fecha_castigo', NEW.fecha_castigo, 'cobertura_autoliquidable', NEW.cobertura_autoliquidable, 'base_provision', NEW.base_provision, 'provision_requerida', NEW.provision_requerida, 'provision_constituida', NEW.provision_constituida, 'interes_devengado', NEW.interes_devengado, 'interes_en_suspenso', NEW.interes_en_suspenso, 'cobertura_hipotecaria', NEW.cobertura_hipotecaria, 'gastos_cobranza_extrajudicial', NEW.gastos_cobranza_extrajudicial, 'gastos_cobranza_judicial', NEW.gastos_cobranza_judicial) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_corte_credito__aud_delete AFTER DELETE ON cre_corte_credito
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_corte_credito', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_corte_credito|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.credito_id || '|' || OLD.fecha_corte AS TEXT) AS rid,
               json_object('credito_id', OLD.credito_id, 'fecha_corte', OLD.fecha_corte, 'periodo_contable_id', OLD.periodo_contable_id, 'dias_mora', OLD.dias_mora, 'categoria', OLD.categoria, 'politica_provision_id', OLD.politica_provision_id, 'por_vencer', OLD.por_vencer, 'no_devenga', OLD.no_devenga, 'vencido', OLD.vencido, 'saldo_total', OLD.saldo_total, 'cuota_periodo', OLD.cuota_periodo, 'tipo_operacion', OLD.tipo_operacion, 'forma_cancelacion', OLD.forma_cancelacion, 'valor_demanda_judicial', OLD.valor_demanda_judicial, 'valor_castigado', OLD.valor_castigado, 'fecha_castigo', OLD.fecha_castigo, 'cobertura_autoliquidable', OLD.cobertura_autoliquidable, 'base_provision', OLD.base_provision, 'provision_requerida', OLD.provision_requerida, 'provision_constituida', OLD.provision_constituida, 'interes_devengado', OLD.interes_devengado, 'interes_en_suspenso', OLD.interes_en_suspenso, 'cobertura_hipotecaria', OLD.cobertura_hipotecaria, 'gastos_cobranza_extrajudicial', OLD.gastos_cobranza_extrajudicial, 'gastos_cobranza_judicial', OLD.gastos_cobranza_judicial) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_calificacion_activo__aud_insert AFTER INSERT ON cre_calificacion_activo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_calificacion_activo', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_calificacion_activo|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.calificacion_activo_id AS TEXT) AS rid,
               NULL AS ant, json_object('calificacion_activo_id', NEW.calificacion_activo_id, 'periodo_contable_id', NEW.periodo_contable_id, 'fecha_corte', NEW.fecha_corte, 'tipo_activo', NEW.tipo_activo, 'cuenta_contable_id', NEW.cuenta_contable_id, 'inversion_id', NEW.inversion_id, 'dacion_id', NEW.dacion_id, 'referencia', NEW.referencia, 'fecha_exigibilidad', NEW.fecha_exigibilidad, 'dias_mora', NEW.dias_mora, 'categoria', NEW.categoria, 'politica_provision_id', NEW.politica_provision_id, 'exento', NEW.exento, 'fundamento', NEW.fundamento, 'saldo', NEW.saldo, 'provision_requerida', NEW.provision_requerida, 'provision_constituida', NEW.provision_constituida) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_calificacion_activo__aud_update AFTER UPDATE ON cre_calificacion_activo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_calificacion_activo', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_calificacion_activo|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.calificacion_activo_id AS TEXT) AS rid,
               json_object('calificacion_activo_id', OLD.calificacion_activo_id, 'periodo_contable_id', OLD.periodo_contable_id, 'fecha_corte', OLD.fecha_corte, 'tipo_activo', OLD.tipo_activo, 'cuenta_contable_id', OLD.cuenta_contable_id, 'inversion_id', OLD.inversion_id, 'dacion_id', OLD.dacion_id, 'referencia', OLD.referencia, 'fecha_exigibilidad', OLD.fecha_exigibilidad, 'dias_mora', OLD.dias_mora, 'categoria', OLD.categoria, 'politica_provision_id', OLD.politica_provision_id, 'exento', OLD.exento, 'fundamento', OLD.fundamento, 'saldo', OLD.saldo, 'provision_requerida', OLD.provision_requerida, 'provision_constituida', OLD.provision_constituida) AS ant, json_object('calificacion_activo_id', NEW.calificacion_activo_id, 'periodo_contable_id', NEW.periodo_contable_id, 'fecha_corte', NEW.fecha_corte, 'tipo_activo', NEW.tipo_activo, 'cuenta_contable_id', NEW.cuenta_contable_id, 'inversion_id', NEW.inversion_id, 'dacion_id', NEW.dacion_id, 'referencia', NEW.referencia, 'fecha_exigibilidad', NEW.fecha_exigibilidad, 'dias_mora', NEW.dias_mora, 'categoria', NEW.categoria, 'politica_provision_id', NEW.politica_provision_id, 'exento', NEW.exento, 'fundamento', NEW.fundamento, 'saldo', NEW.saldo, 'provision_requerida', NEW.provision_requerida, 'provision_constituida', NEW.provision_constituida) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_calificacion_activo__aud_delete AFTER DELETE ON cre_calificacion_activo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_calificacion_activo', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_calificacion_activo|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.calificacion_activo_id AS TEXT) AS rid,
               json_object('calificacion_activo_id', OLD.calificacion_activo_id, 'periodo_contable_id', OLD.periodo_contable_id, 'fecha_corte', OLD.fecha_corte, 'tipo_activo', OLD.tipo_activo, 'cuenta_contable_id', OLD.cuenta_contable_id, 'inversion_id', OLD.inversion_id, 'dacion_id', OLD.dacion_id, 'referencia', OLD.referencia, 'fecha_exigibilidad', OLD.fecha_exigibilidad, 'dias_mora', OLD.dias_mora, 'categoria', OLD.categoria, 'politica_provision_id', OLD.politica_provision_id, 'exento', OLD.exento, 'fundamento', OLD.fundamento, 'saldo', OLD.saldo, 'provision_requerida', OLD.provision_requerida, 'provision_constituida', OLD.provision_constituida) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_informe_calificacion__aud_insert AFTER INSERT ON cre_informe_calificacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_informe_calificacion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_informe_calificacion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.informe_calificacion_id AS TEXT) AS rid,
               NULL AS ant, json_object('informe_calificacion_id', NEW.informe_calificacion_id, 'periodo_contable_id', NEW.periodo_contable_id, 'fecha_corte', NEW.fecha_corte, 'elaborado_por', NEW.elaborado_por, 'firmado_representante', NEW.firmado_representante, 'resolucion_directivo_id', NEW.resolucion_directivo_id, 'resolucion_control_id', NEW.resolucion_control_id, 'archivo_id', NEW.archivo_id, 'asiento_id', NEW.asiento_id, 'estado', NEW.estado, 'fecha_presentacion', NEW.fecha_presentacion, 'recomendaciones', NEW.recomendaciones) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_informe_calificacion__aud_update AFTER UPDATE ON cre_informe_calificacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_informe_calificacion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_informe_calificacion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.informe_calificacion_id AS TEXT) AS rid,
               json_object('informe_calificacion_id', OLD.informe_calificacion_id, 'periodo_contable_id', OLD.periodo_contable_id, 'fecha_corte', OLD.fecha_corte, 'elaborado_por', OLD.elaborado_por, 'firmado_representante', OLD.firmado_representante, 'resolucion_directivo_id', OLD.resolucion_directivo_id, 'resolucion_control_id', OLD.resolucion_control_id, 'archivo_id', OLD.archivo_id, 'asiento_id', OLD.asiento_id, 'estado', OLD.estado, 'fecha_presentacion', OLD.fecha_presentacion, 'recomendaciones', OLD.recomendaciones) AS ant, json_object('informe_calificacion_id', NEW.informe_calificacion_id, 'periodo_contable_id', NEW.periodo_contable_id, 'fecha_corte', NEW.fecha_corte, 'elaborado_por', NEW.elaborado_por, 'firmado_representante', NEW.firmado_representante, 'resolucion_directivo_id', NEW.resolucion_directivo_id, 'resolucion_control_id', NEW.resolucion_control_id, 'archivo_id', NEW.archivo_id, 'asiento_id', NEW.asiento_id, 'estado', NEW.estado, 'fecha_presentacion', NEW.fecha_presentacion, 'recomendaciones', NEW.recomendaciones) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_informe_calificacion__aud_delete AFTER DELETE ON cre_informe_calificacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_informe_calificacion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_informe_calificacion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.informe_calificacion_id AS TEXT) AS rid,
               json_object('informe_calificacion_id', OLD.informe_calificacion_id, 'periodo_contable_id', OLD.periodo_contable_id, 'fecha_corte', OLD.fecha_corte, 'elaborado_por', OLD.elaborado_por, 'firmado_representante', OLD.firmado_representante, 'resolucion_directivo_id', OLD.resolucion_directivo_id, 'resolucion_control_id', OLD.resolucion_control_id, 'archivo_id', OLD.archivo_id, 'asiento_id', OLD.asiento_id, 'estado', OLD.estado, 'fecha_presentacion', OLD.fecha_presentacion, 'recomendaciones', OLD.recomendaciones) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_informe_calificacion_linea__aud_insert AFTER INSERT ON cre_informe_calificacion_linea
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_informe_calificacion_linea', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_informe_calificacion_linea|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.informe_calificacion_id || '|' || NEW.renglon AS TEXT) AS rid,
               NULL AS ant, json_object('informe_calificacion_id', NEW.informe_calificacion_id, 'renglon', NEW.renglon, 'tipo_activo', NEW.tipo_activo, 'segmento_id', NEW.segmento_id, 'categoria', NEW.categoria, 'agrupacion', NEW.agrupacion, 'saldo', NEW.saldo, 'provision_requerida', NEW.provision_requerida, 'provision_minima', NEW.provision_minima, 'provision_constituida', NEW.provision_constituida, 'ajuste_requerido', NEW.ajuste_requerido, 'diferencia', NEW.diferencia) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_informe_calificacion_linea__aud_update AFTER UPDATE ON cre_informe_calificacion_linea
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_informe_calificacion_linea', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_informe_calificacion_linea|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.informe_calificacion_id || '|' || NEW.renglon AS TEXT) AS rid,
               json_object('informe_calificacion_id', OLD.informe_calificacion_id, 'renglon', OLD.renglon, 'tipo_activo', OLD.tipo_activo, 'segmento_id', OLD.segmento_id, 'categoria', OLD.categoria, 'agrupacion', OLD.agrupacion, 'saldo', OLD.saldo, 'provision_requerida', OLD.provision_requerida, 'provision_minima', OLD.provision_minima, 'provision_constituida', OLD.provision_constituida, 'ajuste_requerido', OLD.ajuste_requerido, 'diferencia', OLD.diferencia) AS ant, json_object('informe_calificacion_id', NEW.informe_calificacion_id, 'renglon', NEW.renglon, 'tipo_activo', NEW.tipo_activo, 'segmento_id', NEW.segmento_id, 'categoria', NEW.categoria, 'agrupacion', NEW.agrupacion, 'saldo', NEW.saldo, 'provision_requerida', NEW.provision_requerida, 'provision_minima', NEW.provision_minima, 'provision_constituida', NEW.provision_constituida, 'ajuste_requerido', NEW.ajuste_requerido, 'diferencia', NEW.diferencia) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_cre_informe_calificacion_linea__aud_delete AFTER DELETE ON cre_informe_calificacion_linea
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'cre_informe_calificacion_linea', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|cre_informe_calificacion_linea|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.informe_calificacion_id || '|' || OLD.renglon AS TEXT) AS rid,
               json_object('informe_calificacion_id', OLD.informe_calificacion_id, 'renglon', OLD.renglon, 'tipo_activo', OLD.tipo_activo, 'segmento_id', OLD.segmento_id, 'categoria', OLD.categoria, 'agrupacion', OLD.agrupacion, 'saldo', OLD.saldo, 'provision_requerida', OLD.provision_requerida, 'provision_minima', OLD.provision_minima, 'provision_constituida', OLD.provision_constituida, 'ajuste_requerido', OLD.ajuste_requerido, 'diferencia', OLD.diferencia) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_tipo_transaccion__aud_insert AFTER INSERT ON tes_tipo_transaccion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_tipo_transaccion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_tipo_transaccion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.tipo_id AS TEXT) AS rid,
               NULL AS ant, json_object('tipo_id', NEW.tipo_id, 'codigo', NEW.codigo, 'modulo', NEW.modulo, 'naturaleza', NEW.naturaleza, 'afecta_efectivo', NEW.afecta_efectivo, 'permitida_norma', NEW.permitida_norma, 'requiere_doble_firma', NEW.requiere_doble_firma, 'monto_doble_firma', NEW.monto_doble_firma) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_tipo_transaccion__aud_update AFTER UPDATE ON tes_tipo_transaccion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_tipo_transaccion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_tipo_transaccion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.tipo_id AS TEXT) AS rid,
               json_object('tipo_id', OLD.tipo_id, 'codigo', OLD.codigo, 'modulo', OLD.modulo, 'naturaleza', OLD.naturaleza, 'afecta_efectivo', OLD.afecta_efectivo, 'permitida_norma', OLD.permitida_norma, 'requiere_doble_firma', OLD.requiere_doble_firma, 'monto_doble_firma', OLD.monto_doble_firma) AS ant, json_object('tipo_id', NEW.tipo_id, 'codigo', NEW.codigo, 'modulo', NEW.modulo, 'naturaleza', NEW.naturaleza, 'afecta_efectivo', NEW.afecta_efectivo, 'permitida_norma', NEW.permitida_norma, 'requiere_doble_firma', NEW.requiere_doble_firma, 'monto_doble_firma', NEW.monto_doble_firma) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_tipo_transaccion__aud_delete AFTER DELETE ON tes_tipo_transaccion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_tipo_transaccion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_tipo_transaccion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.tipo_id AS TEXT) AS rid,
               json_object('tipo_id', OLD.tipo_id, 'codigo', OLD.codigo, 'modulo', OLD.modulo, 'naturaleza', OLD.naturaleza, 'afecta_efectivo', OLD.afecta_efectivo, 'permitida_norma', OLD.permitida_norma, 'requiere_doble_firma', OLD.requiere_doble_firma, 'monto_doble_firma', OLD.monto_doble_firma) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_transaccion__aud_insert AFTER INSERT ON tes_transaccion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_transaccion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_transaccion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.transaccion_id AS TEXT) AS rid,
               NULL AS ant, json_object('transaccion_id', NEW.transaccion_id, 'comprobante', NEW.comprobante, 'turno_id', NEW.turno_id, 'tipo_id', NEW.tipo_id, 'socio_id', NEW.socio_id, 'proveedor_id', NEW.proveedor_id, 'documento_soporte', NEW.documento_soporte, 'fecha_contable', NEW.fecha_contable, 'fecha_hora_real', NEW.fecha_hora_real, 'valor', NEW.valor, 'estado', NEW.estado, 'reversa_de_id', NEW.reversa_de_id, 'motivo_reverso', NEW.motivo_reverso, 'registrado_por', NEW.registrado_por, 'aprobado_por', NEW.aprobado_por, 'asiento_id', NEW.asiento_id, 'hash_registro', NEW.hash_registro, 'solicitud_aprobacion_id', NEW.solicitud_aprobacion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_transaccion__aud_update AFTER UPDATE ON tes_transaccion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_transaccion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_transaccion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.transaccion_id AS TEXT) AS rid,
               json_object('transaccion_id', OLD.transaccion_id, 'comprobante', OLD.comprobante, 'turno_id', OLD.turno_id, 'tipo_id', OLD.tipo_id, 'socio_id', OLD.socio_id, 'proveedor_id', OLD.proveedor_id, 'documento_soporte', OLD.documento_soporte, 'fecha_contable', OLD.fecha_contable, 'fecha_hora_real', OLD.fecha_hora_real, 'valor', OLD.valor, 'estado', OLD.estado, 'reversa_de_id', OLD.reversa_de_id, 'motivo_reverso', OLD.motivo_reverso, 'registrado_por', OLD.registrado_por, 'aprobado_por', OLD.aprobado_por, 'asiento_id', OLD.asiento_id, 'hash_registro', OLD.hash_registro, 'solicitud_aprobacion_id', OLD.solicitud_aprobacion_id) AS ant, json_object('transaccion_id', NEW.transaccion_id, 'comprobante', NEW.comprobante, 'turno_id', NEW.turno_id, 'tipo_id', NEW.tipo_id, 'socio_id', NEW.socio_id, 'proveedor_id', NEW.proveedor_id, 'documento_soporte', NEW.documento_soporte, 'fecha_contable', NEW.fecha_contable, 'fecha_hora_real', NEW.fecha_hora_real, 'valor', NEW.valor, 'estado', NEW.estado, 'reversa_de_id', NEW.reversa_de_id, 'motivo_reverso', NEW.motivo_reverso, 'registrado_por', NEW.registrado_por, 'aprobado_por', NEW.aprobado_por, 'asiento_id', NEW.asiento_id, 'hash_registro', NEW.hash_registro, 'solicitud_aprobacion_id', NEW.solicitud_aprobacion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_transaccion__aud_delete AFTER DELETE ON tes_transaccion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_transaccion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_transaccion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.transaccion_id AS TEXT) AS rid,
               json_object('transaccion_id', OLD.transaccion_id, 'comprobante', OLD.comprobante, 'turno_id', OLD.turno_id, 'tipo_id', OLD.tipo_id, 'socio_id', OLD.socio_id, 'proveedor_id', OLD.proveedor_id, 'documento_soporte', OLD.documento_soporte, 'fecha_contable', OLD.fecha_contable, 'fecha_hora_real', OLD.fecha_hora_real, 'valor', OLD.valor, 'estado', OLD.estado, 'reversa_de_id', OLD.reversa_de_id, 'motivo_reverso', OLD.motivo_reverso, 'registrado_por', OLD.registrado_por, 'aprobado_por', OLD.aprobado_por, 'asiento_id', OLD.asiento_id, 'hash_registro', OLD.hash_registro, 'solicitud_aprobacion_id', OLD.solicitud_aprobacion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_caja__aud_insert AFTER INSERT ON tes_caja
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_caja', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_caja|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.caja_id AS TEXT) AS rid,
               NULL AS ant, json_object('caja_id', NEW.caja_id, 'oficina_id', NEW.oficina_id, 'tipo', NEW.tipo, 'limite_efectivo', NEW.limite_efectivo) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_caja__aud_update AFTER UPDATE ON tes_caja
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_caja', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_caja|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.caja_id AS TEXT) AS rid,
               json_object('caja_id', OLD.caja_id, 'oficina_id', OLD.oficina_id, 'tipo', OLD.tipo, 'limite_efectivo', OLD.limite_efectivo) AS ant, json_object('caja_id', NEW.caja_id, 'oficina_id', NEW.oficina_id, 'tipo', NEW.tipo, 'limite_efectivo', NEW.limite_efectivo) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_caja__aud_delete AFTER DELETE ON tes_caja
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_caja', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_caja|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.caja_id AS TEXT) AS rid,
               json_object('caja_id', OLD.caja_id, 'oficina_id', OLD.oficina_id, 'tipo', OLD.tipo, 'limite_efectivo', OLD.limite_efectivo) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_turno_caja__aud_insert AFTER INSERT ON tes_turno_caja
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_turno_caja', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_turno_caja|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.turno_id AS TEXT) AS rid,
               NULL AS ant, json_object('turno_id', NEW.turno_id, 'caja_id', NEW.caja_id, 'cajero_id', NEW.cajero_id, 'fecha', NEW.fecha, 'saldo_inicial', NEW.saldo_inicial, 'saldo_sistema', NEW.saldo_sistema, 'estado', NEW.estado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_turno_caja__aud_update AFTER UPDATE ON tes_turno_caja
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_turno_caja', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_turno_caja|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.turno_id AS TEXT) AS rid,
               json_object('turno_id', OLD.turno_id, 'caja_id', OLD.caja_id, 'cajero_id', OLD.cajero_id, 'fecha', OLD.fecha, 'saldo_inicial', OLD.saldo_inicial, 'saldo_sistema', OLD.saldo_sistema, 'estado', OLD.estado) AS ant, json_object('turno_id', NEW.turno_id, 'caja_id', NEW.caja_id, 'cajero_id', NEW.cajero_id, 'fecha', NEW.fecha, 'saldo_inicial', NEW.saldo_inicial, 'saldo_sistema', NEW.saldo_sistema, 'estado', NEW.estado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_turno_caja__aud_delete AFTER DELETE ON tes_turno_caja
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_turno_caja', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_turno_caja|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.turno_id AS TEXT) AS rid,
               json_object('turno_id', OLD.turno_id, 'caja_id', OLD.caja_id, 'cajero_id', OLD.cajero_id, 'fecha', OLD.fecha, 'saldo_inicial', OLD.saldo_inicial, 'saldo_sistema', OLD.saldo_sistema, 'estado', OLD.estado) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_arqueo_caja__aud_insert AFTER INSERT ON tes_arqueo_caja
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_arqueo_caja', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_arqueo_caja|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.arqueo_id AS TEXT) AS rid,
               NULL AS ant, json_object('arqueo_id', NEW.arqueo_id, 'caja_id', NEW.caja_id, 'turno_id', NEW.turno_id, 'tipo', NEW.tipo, 'fecha_hora', NEW.fecha_hora, 'total_sistema', NEW.total_sistema, 'total_fisico', NEW.total_fisico, 'diferencia', NEW.diferencia, 'resultado', NEW.resultado, 'realizado_por', NEW.realizado_por, 'testigo_id', NEW.testigo_id, 'archivo_id', NEW.archivo_id, 'asiento_id', NEW.asiento_id, 'justificacion', NEW.justificacion) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_arqueo_caja__aud_update AFTER UPDATE ON tes_arqueo_caja
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_arqueo_caja', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_arqueo_caja|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.arqueo_id AS TEXT) AS rid,
               json_object('arqueo_id', OLD.arqueo_id, 'caja_id', OLD.caja_id, 'turno_id', OLD.turno_id, 'tipo', OLD.tipo, 'fecha_hora', OLD.fecha_hora, 'total_sistema', OLD.total_sistema, 'total_fisico', OLD.total_fisico, 'diferencia', OLD.diferencia, 'resultado', OLD.resultado, 'realizado_por', OLD.realizado_por, 'testigo_id', OLD.testigo_id, 'archivo_id', OLD.archivo_id, 'asiento_id', OLD.asiento_id, 'justificacion', OLD.justificacion) AS ant, json_object('arqueo_id', NEW.arqueo_id, 'caja_id', NEW.caja_id, 'turno_id', NEW.turno_id, 'tipo', NEW.tipo, 'fecha_hora', NEW.fecha_hora, 'total_sistema', NEW.total_sistema, 'total_fisico', NEW.total_fisico, 'diferencia', NEW.diferencia, 'resultado', NEW.resultado, 'realizado_por', NEW.realizado_por, 'testigo_id', NEW.testigo_id, 'archivo_id', NEW.archivo_id, 'asiento_id', NEW.asiento_id, 'justificacion', NEW.justificacion) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_arqueo_caja__aud_delete AFTER DELETE ON tes_arqueo_caja
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_arqueo_caja', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_arqueo_caja|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.arqueo_id AS TEXT) AS rid,
               json_object('arqueo_id', OLD.arqueo_id, 'caja_id', OLD.caja_id, 'turno_id', OLD.turno_id, 'tipo', OLD.tipo, 'fecha_hora', OLD.fecha_hora, 'total_sistema', OLD.total_sistema, 'total_fisico', OLD.total_fisico, 'diferencia', OLD.diferencia, 'resultado', OLD.resultado, 'realizado_por', OLD.realizado_por, 'testigo_id', OLD.testigo_id, 'archivo_id', OLD.archivo_id, 'asiento_id', OLD.asiento_id, 'justificacion', OLD.justificacion) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_arqueo_detalle__aud_insert AFTER INSERT ON tes_arqueo_detalle
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_arqueo_detalle', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_arqueo_detalle|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.arqueo_id || '|' || NEW.denominacion AS TEXT) AS rid,
               NULL AS ant, json_object('arqueo_id', NEW.arqueo_id, 'denominacion', NEW.denominacion, 'cantidad', NEW.cantidad) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_arqueo_detalle__aud_update AFTER UPDATE ON tes_arqueo_detalle
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_arqueo_detalle', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_arqueo_detalle|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.arqueo_id || '|' || NEW.denominacion AS TEXT) AS rid,
               json_object('arqueo_id', OLD.arqueo_id, 'denominacion', OLD.denominacion, 'cantidad', OLD.cantidad) AS ant, json_object('arqueo_id', NEW.arqueo_id, 'denominacion', NEW.denominacion, 'cantidad', NEW.cantidad) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_arqueo_detalle__aud_delete AFTER DELETE ON tes_arqueo_detalle
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_arqueo_detalle', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_arqueo_detalle|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.arqueo_id || '|' || OLD.denominacion AS TEXT) AS rid,
               json_object('arqueo_id', OLD.arqueo_id, 'denominacion', OLD.denominacion, 'cantidad', OLD.cantidad) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_entidad_sfn__aud_insert AFTER INSERT ON tes_entidad_sfn
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_entidad_sfn', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_entidad_sfn|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.entidad_sfn_id AS TEXT) AS rid,
               NULL AS ant, json_object('entidad_sfn_id', NEW.entidad_sfn_id, 'persona_id', NEW.persona_id, 'tipo', NEW.tipo, 'codigo_entidad', NEW.codigo_entidad) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_entidad_sfn__aud_update AFTER UPDATE ON tes_entidad_sfn
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_entidad_sfn', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_entidad_sfn|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.entidad_sfn_id AS TEXT) AS rid,
               json_object('entidad_sfn_id', OLD.entidad_sfn_id, 'persona_id', OLD.persona_id, 'tipo', OLD.tipo, 'codigo_entidad', OLD.codigo_entidad) AS ant, json_object('entidad_sfn_id', NEW.entidad_sfn_id, 'persona_id', NEW.persona_id, 'tipo', NEW.tipo, 'codigo_entidad', NEW.codigo_entidad) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_entidad_sfn__aud_delete AFTER DELETE ON tes_entidad_sfn
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_entidad_sfn', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_entidad_sfn|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.entidad_sfn_id AS TEXT) AS rid,
               json_object('entidad_sfn_id', OLD.entidad_sfn_id, 'persona_id', OLD.persona_id, 'tipo', OLD.tipo, 'codigo_entidad', OLD.codigo_entidad) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_cuenta_institucional__aud_insert AFTER INSERT ON tes_cuenta_institucional
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_cuenta_institucional', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_cuenta_institucional|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.cuenta_inst_id AS TEXT) AS rid,
               NULL AS ant, json_object('cuenta_inst_id', NEW.cuenta_inst_id, 'entidad_sfn_id', NEW.entidad_sfn_id, 'numero', NEW.numero, 'tipo', NEW.tipo, 'firmas_autorizadas', NEW.firmas_autorizadas, 'cuenta_contable_id', NEW.cuenta_contable_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_cuenta_institucional__aud_update AFTER UPDATE ON tes_cuenta_institucional
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_cuenta_institucional', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_cuenta_institucional|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.cuenta_inst_id AS TEXT) AS rid,
               json_object('cuenta_inst_id', OLD.cuenta_inst_id, 'entidad_sfn_id', OLD.entidad_sfn_id, 'numero', OLD.numero, 'tipo', OLD.tipo, 'firmas_autorizadas', OLD.firmas_autorizadas, 'cuenta_contable_id', OLD.cuenta_contable_id) AS ant, json_object('cuenta_inst_id', NEW.cuenta_inst_id, 'entidad_sfn_id', NEW.entidad_sfn_id, 'numero', NEW.numero, 'tipo', NEW.tipo, 'firmas_autorizadas', NEW.firmas_autorizadas, 'cuenta_contable_id', NEW.cuenta_contable_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_cuenta_institucional__aud_delete AFTER DELETE ON tes_cuenta_institucional
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_cuenta_institucional', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_cuenta_institucional|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.cuenta_inst_id AS TEXT) AS rid,
               json_object('cuenta_inst_id', OLD.cuenta_inst_id, 'entidad_sfn_id', OLD.entidad_sfn_id, 'numero', OLD.numero, 'tipo', OLD.tipo, 'firmas_autorizadas', OLD.firmas_autorizadas, 'cuenta_contable_id', OLD.cuenta_contable_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_movimiento_bancario__aud_insert AFTER INSERT ON tes_movimiento_bancario
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_movimiento_bancario', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_movimiento_bancario|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.mov_banco_id AS TEXT) AS rid,
               NULL AS ant, json_object('mov_banco_id', NEW.mov_banco_id, 'tipo', NEW.tipo, 'cuenta_inst_id', NEW.cuenta_inst_id, 'transaccion_id', NEW.transaccion_id, 'fecha', NEW.fecha, 'valor', NEW.valor, 'referencia', NEW.referencia) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_movimiento_bancario__aud_update AFTER UPDATE ON tes_movimiento_bancario
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_movimiento_bancario', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_movimiento_bancario|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.mov_banco_id AS TEXT) AS rid,
               json_object('mov_banco_id', OLD.mov_banco_id, 'tipo', OLD.tipo, 'cuenta_inst_id', OLD.cuenta_inst_id, 'transaccion_id', OLD.transaccion_id, 'fecha', OLD.fecha, 'valor', OLD.valor, 'referencia', OLD.referencia) AS ant, json_object('mov_banco_id', NEW.mov_banco_id, 'tipo', NEW.tipo, 'cuenta_inst_id', NEW.cuenta_inst_id, 'transaccion_id', NEW.transaccion_id, 'fecha', NEW.fecha, 'valor', NEW.valor, 'referencia', NEW.referencia) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_movimiento_bancario__aud_delete AFTER DELETE ON tes_movimiento_bancario
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_movimiento_bancario', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_movimiento_bancario|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.mov_banco_id AS TEXT) AS rid,
               json_object('mov_banco_id', OLD.mov_banco_id, 'tipo', OLD.tipo, 'cuenta_inst_id', OLD.cuenta_inst_id, 'transaccion_id', OLD.transaccion_id, 'fecha', OLD.fecha, 'valor', OLD.valor, 'referencia', OLD.referencia) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_conciliacion_bancaria__aud_insert AFTER INSERT ON tes_conciliacion_bancaria
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_conciliacion_bancaria', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_conciliacion_bancaria|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.conciliacion_id AS TEXT) AS rid,
               NULL AS ant, json_object('conciliacion_id', NEW.conciliacion_id, 'cuenta_inst_id', NEW.cuenta_inst_id, 'periodo', NEW.periodo, 'saldo_estado_cuenta', NEW.saldo_estado_cuenta, 'saldo_libros', NEW.saldo_libros, 'diferencia', NEW.diferencia, 'elaborado_por', NEW.elaborado_por, 'revisado_por', NEW.revisado_por) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_conciliacion_bancaria__aud_update AFTER UPDATE ON tes_conciliacion_bancaria
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_conciliacion_bancaria', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_conciliacion_bancaria|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.conciliacion_id AS TEXT) AS rid,
               json_object('conciliacion_id', OLD.conciliacion_id, 'cuenta_inst_id', OLD.cuenta_inst_id, 'periodo', OLD.periodo, 'saldo_estado_cuenta', OLD.saldo_estado_cuenta, 'saldo_libros', OLD.saldo_libros, 'diferencia', OLD.diferencia, 'elaborado_por', OLD.elaborado_por, 'revisado_por', OLD.revisado_por) AS ant, json_object('conciliacion_id', NEW.conciliacion_id, 'cuenta_inst_id', NEW.cuenta_inst_id, 'periodo', NEW.periodo, 'saldo_estado_cuenta', NEW.saldo_estado_cuenta, 'saldo_libros', NEW.saldo_libros, 'diferencia', NEW.diferencia, 'elaborado_por', NEW.elaborado_por, 'revisado_por', NEW.revisado_por) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_conciliacion_bancaria__aud_delete AFTER DELETE ON tes_conciliacion_bancaria
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_conciliacion_bancaria', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_conciliacion_bancaria|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.conciliacion_id AS TEXT) AS rid,
               json_object('conciliacion_id', OLD.conciliacion_id, 'cuenta_inst_id', OLD.cuenta_inst_id, 'periodo', OLD.periodo, 'saldo_estado_cuenta', OLD.saldo_estado_cuenta, 'saldo_libros', OLD.saldo_libros, 'diferencia', OLD.diferencia, 'elaborado_por', OLD.elaborado_por, 'revisado_por', OLD.revisado_por) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_inversion__aud_insert AFTER INSERT ON tes_inversion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_inversion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_inversion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.inversion_id AS TEXT) AS rid,
               NULL AS ant, json_object('inversion_id', NEW.inversion_id, 'entidad_sfn_id', NEW.entidad_sfn_id, 'tipo', NEW.tipo, 'monto', NEW.monto, 'tasa', NEW.tasa, 'apertura', NEW.apertura, 'vencimiento', NEW.vencimiento, 'estado', NEW.estado, 'base_dias', NEW.base_dias, 'periodicidad_pago_interes', NEW.periodicidad_pago_interes, 'interes_devengado', NEW.interes_devengado, 'retencion_ir', NEW.retencion_ir, 'cuenta_contable_id', NEW.cuenta_contable_id, 'asiento_id', NEW.asiento_id, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_inversion__aud_update AFTER UPDATE ON tes_inversion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_inversion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_inversion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.inversion_id AS TEXT) AS rid,
               json_object('inversion_id', OLD.inversion_id, 'entidad_sfn_id', OLD.entidad_sfn_id, 'tipo', OLD.tipo, 'monto', OLD.monto, 'tasa', OLD.tasa, 'apertura', OLD.apertura, 'vencimiento', OLD.vencimiento, 'estado', OLD.estado, 'base_dias', OLD.base_dias, 'periodicidad_pago_interes', OLD.periodicidad_pago_interes, 'interes_devengado', OLD.interes_devengado, 'retencion_ir', OLD.retencion_ir, 'cuenta_contable_id', OLD.cuenta_contable_id, 'asiento_id', OLD.asiento_id, 'resolucion_id', OLD.resolucion_id) AS ant, json_object('inversion_id', NEW.inversion_id, 'entidad_sfn_id', NEW.entidad_sfn_id, 'tipo', NEW.tipo, 'monto', NEW.monto, 'tasa', NEW.tasa, 'apertura', NEW.apertura, 'vencimiento', NEW.vencimiento, 'estado', NEW.estado, 'base_dias', NEW.base_dias, 'periodicidad_pago_interes', NEW.periodicidad_pago_interes, 'interes_devengado', NEW.interes_devengado, 'retencion_ir', NEW.retencion_ir, 'cuenta_contable_id', NEW.cuenta_contable_id, 'asiento_id', NEW.asiento_id, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_inversion__aud_delete AFTER DELETE ON tes_inversion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_inversion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_inversion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.inversion_id AS TEXT) AS rid,
               json_object('inversion_id', OLD.inversion_id, 'entidad_sfn_id', OLD.entidad_sfn_id, 'tipo', OLD.tipo, 'monto', OLD.monto, 'tasa', OLD.tasa, 'apertura', OLD.apertura, 'vencimiento', OLD.vencimiento, 'estado', OLD.estado, 'base_dias', OLD.base_dias, 'periodicidad_pago_interes', OLD.periodicidad_pago_interes, 'interes_devengado', OLD.interes_devengado, 'retencion_ir', OLD.retencion_ir, 'cuenta_contable_id', OLD.cuenta_contable_id, 'asiento_id', OLD.asiento_id, 'resolucion_id', OLD.resolucion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_financiamiento__aud_insert AFTER INSERT ON tes_financiamiento
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_financiamiento', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_financiamiento|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.financiamiento_id AS TEXT) AS rid,
               NULL AS ant, json_object('financiamiento_id', NEW.financiamiento_id, 'proveedor_id', NEW.proveedor_id, 'numero_operacion', NEW.numero_operacion, 'clase', NEW.clase, 'fecha_concesion', NEW.fecha_concesion, 'fecha_vencimiento', NEW.fecha_vencimiento, 'monto', NEW.monto, 'tasa', NEW.tasa, 'periodicidad_pago', NEW.periodicidad_pago, 'saldo', NEW.saldo, 'estado', NEW.estado, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_financiamiento__aud_update AFTER UPDATE ON tes_financiamiento
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_financiamiento', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_financiamiento|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.financiamiento_id AS TEXT) AS rid,
               json_object('financiamiento_id', OLD.financiamiento_id, 'proveedor_id', OLD.proveedor_id, 'numero_operacion', OLD.numero_operacion, 'clase', OLD.clase, 'fecha_concesion', OLD.fecha_concesion, 'fecha_vencimiento', OLD.fecha_vencimiento, 'monto', OLD.monto, 'tasa', OLD.tasa, 'periodicidad_pago', OLD.periodicidad_pago, 'saldo', OLD.saldo, 'estado', OLD.estado, 'resolucion_id', OLD.resolucion_id) AS ant, json_object('financiamiento_id', NEW.financiamiento_id, 'proveedor_id', NEW.proveedor_id, 'numero_operacion', NEW.numero_operacion, 'clase', NEW.clase, 'fecha_concesion', NEW.fecha_concesion, 'fecha_vencimiento', NEW.fecha_vencimiento, 'monto', NEW.monto, 'tasa', NEW.tasa, 'periodicidad_pago', NEW.periodicidad_pago, 'saldo', NEW.saldo, 'estado', NEW.estado, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_financiamiento__aud_delete AFTER DELETE ON tes_financiamiento
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_financiamiento', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_financiamiento|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.financiamiento_id AS TEXT) AS rid,
               json_object('financiamiento_id', OLD.financiamiento_id, 'proveedor_id', OLD.proveedor_id, 'numero_operacion', OLD.numero_operacion, 'clase', OLD.clase, 'fecha_concesion', OLD.fecha_concesion, 'fecha_vencimiento', OLD.fecha_vencimiento, 'monto', OLD.monto, 'tasa', OLD.tasa, 'periodicidad_pago', OLD.periodicidad_pago, 'saldo', OLD.saldo, 'estado', OLD.estado, 'resolucion_id', OLD.resolucion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_activo_fijo__aud_insert AFTER INSERT ON tes_activo_fijo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_activo_fijo', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_activo_fijo|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.activo_id AS TEXT) AS rid,
               NULL AS ant, json_object('activo_id', NEW.activo_id, 'descripcion', NEW.descripcion, 'clase_activo', NEW.clase_activo, 'metodo_depreciacion', NEW.metodo_depreciacion, 'fecha_compra', NEW.fecha_compra, 'fecha_disponible_uso', NEW.fecha_disponible_uso, 'costo', NEW.costo, 'valor_residual', NEW.valor_residual, 'vida_util_meses', NEW.vida_util_meses, 'pct_sobre_activos', NEW.pct_sobre_activos, 'cuenta_activo_id', NEW.cuenta_activo_id, 'cuenta_gasto_dep_id', NEW.cuenta_gasto_dep_id, 'cuenta_dep_acum_id', NEW.cuenta_dep_acum_id, 'estado', NEW.estado, 'fecha_baja', NEW.fecha_baja, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_activo_fijo__aud_update AFTER UPDATE ON tes_activo_fijo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_activo_fijo', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_activo_fijo|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.activo_id AS TEXT) AS rid,
               json_object('activo_id', OLD.activo_id, 'descripcion', OLD.descripcion, 'clase_activo', OLD.clase_activo, 'metodo_depreciacion', OLD.metodo_depreciacion, 'fecha_compra', OLD.fecha_compra, 'fecha_disponible_uso', OLD.fecha_disponible_uso, 'costo', OLD.costo, 'valor_residual', OLD.valor_residual, 'vida_util_meses', OLD.vida_util_meses, 'pct_sobre_activos', OLD.pct_sobre_activos, 'cuenta_activo_id', OLD.cuenta_activo_id, 'cuenta_gasto_dep_id', OLD.cuenta_gasto_dep_id, 'cuenta_dep_acum_id', OLD.cuenta_dep_acum_id, 'estado', OLD.estado, 'fecha_baja', OLD.fecha_baja, 'resolucion_id', OLD.resolucion_id) AS ant, json_object('activo_id', NEW.activo_id, 'descripcion', NEW.descripcion, 'clase_activo', NEW.clase_activo, 'metodo_depreciacion', NEW.metodo_depreciacion, 'fecha_compra', NEW.fecha_compra, 'fecha_disponible_uso', NEW.fecha_disponible_uso, 'costo', NEW.costo, 'valor_residual', NEW.valor_residual, 'vida_util_meses', NEW.vida_util_meses, 'pct_sobre_activos', NEW.pct_sobre_activos, 'cuenta_activo_id', NEW.cuenta_activo_id, 'cuenta_gasto_dep_id', NEW.cuenta_gasto_dep_id, 'cuenta_dep_acum_id', NEW.cuenta_dep_acum_id, 'estado', NEW.estado, 'fecha_baja', NEW.fecha_baja, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_activo_fijo__aud_delete AFTER DELETE ON tes_activo_fijo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_activo_fijo', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_activo_fijo|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.activo_id AS TEXT) AS rid,
               json_object('activo_id', OLD.activo_id, 'descripcion', OLD.descripcion, 'clase_activo', OLD.clase_activo, 'metodo_depreciacion', OLD.metodo_depreciacion, 'fecha_compra', OLD.fecha_compra, 'fecha_disponible_uso', OLD.fecha_disponible_uso, 'costo', OLD.costo, 'valor_residual', OLD.valor_residual, 'vida_util_meses', OLD.vida_util_meses, 'pct_sobre_activos', OLD.pct_sobre_activos, 'cuenta_activo_id', OLD.cuenta_activo_id, 'cuenta_gasto_dep_id', OLD.cuenta_gasto_dep_id, 'cuenta_dep_acum_id', OLD.cuenta_dep_acum_id, 'estado', OLD.estado, 'fecha_baja', OLD.fecha_baja, 'resolucion_id', OLD.resolucion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_depreciacion__aud_insert AFTER INSERT ON tes_depreciacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_depreciacion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_depreciacion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.activo_id || '|' || NEW.periodo AS TEXT) AS rid,
               NULL AS ant, json_object('activo_id', NEW.activo_id, 'periodo', NEW.periodo, 'valor', NEW.valor, 'asiento_id', NEW.asiento_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_depreciacion__aud_update AFTER UPDATE ON tes_depreciacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_depreciacion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_depreciacion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.activo_id || '|' || NEW.periodo AS TEXT) AS rid,
               json_object('activo_id', OLD.activo_id, 'periodo', OLD.periodo, 'valor', OLD.valor, 'asiento_id', OLD.asiento_id) AS ant, json_object('activo_id', NEW.activo_id, 'periodo', NEW.periodo, 'valor', NEW.valor, 'asiento_id', NEW.asiento_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_tes_depreciacion__aud_delete AFTER DELETE ON tes_depreciacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'tes_depreciacion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|tes_depreciacion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.activo_id || '|' || OLD.periodo AS TEXT) AS rid,
               json_object('activo_id', OLD.activo_id, 'periodo', OLD.periodo, 'valor', OLD.valor, 'asiento_id', OLD.asiento_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_plan_cuenta__aud_insert AFTER INSERT ON con_plan_cuenta
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_plan_cuenta', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_plan_cuenta|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.cuenta_contable_id AS TEXT) AS rid,
               NULL AS ant, json_object('cuenta_contable_id', NEW.cuenta_contable_id, 'codigo', NEW.codigo, 'nombre', NEW.nombre, 'nivel', NEW.nivel, 'padre_id', NEW.padre_id, 'naturaleza', NEW.naturaleza, 'movimiento', NEW.movimiento, 'reportable_seps', NEW.reportable_seps, 'usada_por_caja', NEW.usada_por_caja, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_plan_cuenta__aud_update AFTER UPDATE ON con_plan_cuenta
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_plan_cuenta', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_plan_cuenta|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.cuenta_contable_id AS TEXT) AS rid,
               json_object('cuenta_contable_id', OLD.cuenta_contable_id, 'codigo', OLD.codigo, 'nombre', OLD.nombre, 'nivel', OLD.nivel, 'padre_id', OLD.padre_id, 'naturaleza', OLD.naturaleza, 'movimiento', OLD.movimiento, 'reportable_seps', OLD.reportable_seps, 'usada_por_caja', OLD.usada_por_caja, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta) AS ant, json_object('cuenta_contable_id', NEW.cuenta_contable_id, 'codigo', NEW.codigo, 'nombre', NEW.nombre, 'nivel', NEW.nivel, 'padre_id', NEW.padre_id, 'naturaleza', NEW.naturaleza, 'movimiento', NEW.movimiento, 'reportable_seps', NEW.reportable_seps, 'usada_por_caja', NEW.usada_por_caja, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_plan_cuenta__aud_delete AFTER DELETE ON con_plan_cuenta
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_plan_cuenta', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_plan_cuenta|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.cuenta_contable_id AS TEXT) AS rid,
               json_object('cuenta_contable_id', OLD.cuenta_contable_id, 'codigo', OLD.codigo, 'nombre', OLD.nombre, 'nivel', OLD.nivel, 'padre_id', OLD.padre_id, 'naturaleza', OLD.naturaleza, 'movimiento', OLD.movimiento, 'reportable_seps', OLD.reportable_seps, 'usada_por_caja', OLD.usada_por_caja, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_ejercicio__aud_insert AFTER INSERT ON con_ejercicio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_ejercicio', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_ejercicio|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.ejercicio_id AS TEXT) AS rid,
               NULL AS ant, json_object('ejercicio_id', NEW.ejercicio_id, 'anio', NEW.anio, 'estado', NEW.estado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_ejercicio__aud_update AFTER UPDATE ON con_ejercicio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_ejercicio', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_ejercicio|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.ejercicio_id AS TEXT) AS rid,
               json_object('ejercicio_id', OLD.ejercicio_id, 'anio', OLD.anio, 'estado', OLD.estado) AS ant, json_object('ejercicio_id', NEW.ejercicio_id, 'anio', NEW.anio, 'estado', NEW.estado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_ejercicio__aud_delete AFTER DELETE ON con_ejercicio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_ejercicio', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_ejercicio|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.ejercicio_id AS TEXT) AS rid,
               json_object('ejercicio_id', OLD.ejercicio_id, 'anio', OLD.anio, 'estado', OLD.estado) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_periodo_contable__aud_insert AFTER INSERT ON con_periodo_contable
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_periodo_contable', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_periodo_contable|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.periodo_contable_id AS TEXT) AS rid,
               NULL AS ant, json_object('periodo_contable_id', NEW.periodo_contable_id, 'ejercicio_id', NEW.ejercicio_id, 'mes', NEW.mes, 'estado', NEW.estado, 'fecha_validacion_b11', NEW.fecha_validacion_b11, 'cerrado_por', NEW.cerrado_por, 'fecha_cierre', NEW.fecha_cierre) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_periodo_contable__aud_update AFTER UPDATE ON con_periodo_contable
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_periodo_contable', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_periodo_contable|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.periodo_contable_id AS TEXT) AS rid,
               json_object('periodo_contable_id', OLD.periodo_contable_id, 'ejercicio_id', OLD.ejercicio_id, 'mes', OLD.mes, 'estado', OLD.estado, 'fecha_validacion_b11', OLD.fecha_validacion_b11, 'cerrado_por', OLD.cerrado_por, 'fecha_cierre', OLD.fecha_cierre) AS ant, json_object('periodo_contable_id', NEW.periodo_contable_id, 'ejercicio_id', NEW.ejercicio_id, 'mes', NEW.mes, 'estado', NEW.estado, 'fecha_validacion_b11', NEW.fecha_validacion_b11, 'cerrado_por', NEW.cerrado_por, 'fecha_cierre', NEW.fecha_cierre) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_periodo_contable__aud_delete AFTER DELETE ON con_periodo_contable
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_periodo_contable', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_periodo_contable|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.periodo_contable_id AS TEXT) AS rid,
               json_object('periodo_contable_id', OLD.periodo_contable_id, 'ejercicio_id', OLD.ejercicio_id, 'mes', OLD.mes, 'estado', OLD.estado, 'fecha_validacion_b11', OLD.fecha_validacion_b11, 'cerrado_por', OLD.cerrado_por, 'fecha_cierre', OLD.fecha_cierre) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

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

CREATE TRIGGER trg_con_asiento_detalle__aud_insert AFTER INSERT ON con_asiento_detalle
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_asiento_detalle', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_asiento_detalle|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.detalle_id AS TEXT) AS rid,
               NULL AS ant, json_object('detalle_id', NEW.detalle_id, 'asiento_id', NEW.asiento_id, 'cuenta_contable_id', NEW.cuenta_contable_id, 'socio_id', NEW.socio_id, 'debe', NEW.debe, 'haber', NEW.haber, 'referencia', NEW.referencia) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_asiento_detalle__aud_update AFTER UPDATE ON con_asiento_detalle
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_asiento_detalle', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_asiento_detalle|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.detalle_id AS TEXT) AS rid,
               json_object('detalle_id', OLD.detalle_id, 'asiento_id', OLD.asiento_id, 'cuenta_contable_id', OLD.cuenta_contable_id, 'socio_id', OLD.socio_id, 'debe', OLD.debe, 'haber', OLD.haber, 'referencia', OLD.referencia) AS ant, json_object('detalle_id', NEW.detalle_id, 'asiento_id', NEW.asiento_id, 'cuenta_contable_id', NEW.cuenta_contable_id, 'socio_id', NEW.socio_id, 'debe', NEW.debe, 'haber', NEW.haber, 'referencia', NEW.referencia) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_asiento_detalle__aud_delete AFTER DELETE ON con_asiento_detalle
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_asiento_detalle', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_asiento_detalle|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.detalle_id AS TEXT) AS rid,
               json_object('detalle_id', OLD.detalle_id, 'asiento_id', OLD.asiento_id, 'cuenta_contable_id', OLD.cuenta_contable_id, 'socio_id', OLD.socio_id, 'debe', OLD.debe, 'haber', OLD.haber, 'referencia', OLD.referencia) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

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

CREATE TRIGGER trg_con_saldo_contable__aud_insert AFTER INSERT ON con_saldo_contable
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_saldo_contable', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_saldo_contable|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.cuenta_contable_id || '|' || NEW.periodo_contable_id AS TEXT) AS rid,
               NULL AS ant, json_object('cuenta_contable_id', NEW.cuenta_contable_id, 'periodo_contable_id', NEW.periodo_contable_id, 'saldo_inicial', NEW.saldo_inicial, 'debitos', NEW.debitos, 'creditos', NEW.creditos, 'saldo_final', NEW.saldo_final) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_saldo_contable__aud_update AFTER UPDATE ON con_saldo_contable
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_saldo_contable', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_saldo_contable|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.cuenta_contable_id || '|' || NEW.periodo_contable_id AS TEXT) AS rid,
               json_object('cuenta_contable_id', OLD.cuenta_contable_id, 'periodo_contable_id', OLD.periodo_contable_id, 'saldo_inicial', OLD.saldo_inicial, 'debitos', OLD.debitos, 'creditos', OLD.creditos, 'saldo_final', OLD.saldo_final) AS ant, json_object('cuenta_contable_id', NEW.cuenta_contable_id, 'periodo_contable_id', NEW.periodo_contable_id, 'saldo_inicial', NEW.saldo_inicial, 'debitos', NEW.debitos, 'creditos', NEW.creditos, 'saldo_final', NEW.saldo_final) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_saldo_contable__aud_delete AFTER DELETE ON con_saldo_contable
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_saldo_contable', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_saldo_contable|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.cuenta_contable_id || '|' || OLD.periodo_contable_id AS TEXT) AS rid,
               json_object('cuenta_contable_id', OLD.cuenta_contable_id, 'periodo_contable_id', OLD.periodo_contable_id, 'saldo_inicial', OLD.saldo_inicial, 'debitos', OLD.debitos, 'creditos', OLD.creditos, 'saldo_final', OLD.saldo_final) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_cierre_ejercicio__aud_insert AFTER INSERT ON con_cierre_ejercicio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_cierre_ejercicio', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_cierre_ejercicio|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.cierre_id AS TEXT) AS rid,
               NULL AS ant, json_object('cierre_id', NEW.cierre_id, 'ejercicio_id', NEW.ejercicio_id, 'resultado', NEW.resultado, 'excedente_socios', NEW.excedente_socios, 'utilidad_terceros', NEW.utilidad_terceros, 'es_excedente', NEW.es_excedente, 'resolucion_asamblea_id', NEW.resolucion_asamblea_id, 'auditoria_control_id', NEW.auditoria_control_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_cierre_ejercicio__aud_update AFTER UPDATE ON con_cierre_ejercicio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_cierre_ejercicio', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_cierre_ejercicio|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.cierre_id AS TEXT) AS rid,
               json_object('cierre_id', OLD.cierre_id, 'ejercicio_id', OLD.ejercicio_id, 'resultado', OLD.resultado, 'excedente_socios', OLD.excedente_socios, 'utilidad_terceros', OLD.utilidad_terceros, 'es_excedente', OLD.es_excedente, 'resolucion_asamblea_id', OLD.resolucion_asamblea_id, 'auditoria_control_id', OLD.auditoria_control_id) AS ant, json_object('cierre_id', NEW.cierre_id, 'ejercicio_id', NEW.ejercicio_id, 'resultado', NEW.resultado, 'excedente_socios', NEW.excedente_socios, 'utilidad_terceros', NEW.utilidad_terceros, 'es_excedente', NEW.es_excedente, 'resolucion_asamblea_id', NEW.resolucion_asamblea_id, 'auditoria_control_id', NEW.auditoria_control_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_cierre_ejercicio__aud_delete AFTER DELETE ON con_cierre_ejercicio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_cierre_ejercicio', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_cierre_ejercicio|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.cierre_id AS TEXT) AS rid,
               json_object('cierre_id', OLD.cierre_id, 'ejercicio_id', OLD.ejercicio_id, 'resultado', OLD.resultado, 'excedente_socios', OLD.excedente_socios, 'utilidad_terceros', OLD.utilidad_terceros, 'es_excedente', OLD.es_excedente, 'resolucion_asamblea_id', OLD.resolucion_asamblea_id, 'auditoria_control_id', OLD.auditoria_control_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_reserva_legal__aud_insert AFTER INSERT ON con_reserva_legal
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_reserva_legal', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_reserva_legal|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.reserva_id AS TEXT) AS rid,
               NULL AS ant, json_object('reserva_id', NEW.reserva_id, 'cierre_id', NEW.cierre_id, 'pct_excedente', NEW.pct_excedente, 'valor', NEW.valor, 'origen', NEW.origen, 'asiento_id', NEW.asiento_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_reserva_legal__aud_update AFTER UPDATE ON con_reserva_legal
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_reserva_legal', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_reserva_legal|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.reserva_id AS TEXT) AS rid,
               json_object('reserva_id', OLD.reserva_id, 'cierre_id', OLD.cierre_id, 'pct_excedente', OLD.pct_excedente, 'valor', OLD.valor, 'origen', OLD.origen, 'asiento_id', OLD.asiento_id) AS ant, json_object('reserva_id', NEW.reserva_id, 'cierre_id', NEW.cierre_id, 'pct_excedente', NEW.pct_excedente, 'valor', NEW.valor, 'origen', NEW.origen, 'asiento_id', NEW.asiento_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_reserva_legal__aud_delete AFTER DELETE ON con_reserva_legal
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_reserva_legal', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_reserva_legal|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.reserva_id AS TEXT) AS rid,
               json_object('reserva_id', OLD.reserva_id, 'cierre_id', OLD.cierre_id, 'pct_excedente', OLD.pct_excedente, 'valor', OLD.valor, 'origen', OLD.origen, 'asiento_id', OLD.asiento_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_distribucion_excedente__aud_insert AFTER INSERT ON con_distribucion_excedente
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_distribucion_excedente', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_distribucion_excedente|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.distribucion_id AS TEXT) AS rid,
               NULL AS ant, json_object('distribucion_id', NEW.distribucion_id, 'cierre_id', NEW.cierre_id, 'monto', NEW.monto, 'base', NEW.base, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_distribucion_excedente__aud_update AFTER UPDATE ON con_distribucion_excedente
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_distribucion_excedente', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_distribucion_excedente|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.distribucion_id AS TEXT) AS rid,
               json_object('distribucion_id', OLD.distribucion_id, 'cierre_id', OLD.cierre_id, 'monto', OLD.monto, 'base', OLD.base, 'resolucion_id', OLD.resolucion_id) AS ant, json_object('distribucion_id', NEW.distribucion_id, 'cierre_id', NEW.cierre_id, 'monto', NEW.monto, 'base', NEW.base, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_distribucion_excedente__aud_delete AFTER DELETE ON con_distribucion_excedente
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_distribucion_excedente', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_distribucion_excedente|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.distribucion_id AS TEXT) AS rid,
               json_object('distribucion_id', OLD.distribucion_id, 'cierre_id', OLD.cierre_id, 'monto', OLD.monto, 'base', OLD.base, 'resolucion_id', OLD.resolucion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_excedente_socio__aud_insert AFTER INSERT ON con_excedente_socio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_excedente_socio', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_excedente_socio|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.distribucion_id || '|' || NEW.socio_id AS TEXT) AS rid,
               NULL AS ant, json_object('distribucion_id', NEW.distribucion_id, 'socio_id', NEW.socio_id, 'base_socio', NEW.base_socio, 'valor', NEW.valor, 'transaccion_id', NEW.transaccion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_excedente_socio__aud_update AFTER UPDATE ON con_excedente_socio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_excedente_socio', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_excedente_socio|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.distribucion_id || '|' || NEW.socio_id AS TEXT) AS rid,
               json_object('distribucion_id', OLD.distribucion_id, 'socio_id', OLD.socio_id, 'base_socio', OLD.base_socio, 'valor', OLD.valor, 'transaccion_id', OLD.transaccion_id) AS ant, json_object('distribucion_id', NEW.distribucion_id, 'socio_id', NEW.socio_id, 'base_socio', NEW.base_socio, 'valor', NEW.valor, 'transaccion_id', NEW.transaccion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_excedente_socio__aud_delete AFTER DELETE ON con_excedente_socio
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_excedente_socio', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_excedente_socio|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.distribucion_id || '|' || OLD.socio_id AS TEXT) AS rid,
               json_object('distribucion_id', OLD.distribucion_id, 'socio_id', OLD.socio_id, 'base_socio', OLD.base_socio, 'valor', OLD.valor, 'transaccion_id', OLD.transaccion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_presupuesto__aud_insert AFTER INSERT ON con_presupuesto
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_presupuesto', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_presupuesto|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.presupuesto_id AS TEXT) AS rid,
               NULL AS ant, json_object('presupuesto_id', NEW.presupuesto_id, 'ejercicio_id', NEW.ejercicio_id, 'cuenta_contable_id', NEW.cuenta_contable_id, 'mes', NEW.mes, 'valor', NEW.valor, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_presupuesto__aud_update AFTER UPDATE ON con_presupuesto
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_presupuesto', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_presupuesto|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.presupuesto_id AS TEXT) AS rid,
               json_object('presupuesto_id', OLD.presupuesto_id, 'ejercicio_id', OLD.ejercicio_id, 'cuenta_contable_id', OLD.cuenta_contable_id, 'mes', OLD.mes, 'valor', OLD.valor, 'resolucion_id', OLD.resolucion_id) AS ant, json_object('presupuesto_id', NEW.presupuesto_id, 'ejercicio_id', NEW.ejercicio_id, 'cuenta_contable_id', NEW.cuenta_contable_id, 'mes', NEW.mes, 'valor', NEW.valor, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_presupuesto__aud_delete AFTER DELETE ON con_presupuesto
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_presupuesto', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_presupuesto|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.presupuesto_id AS TEXT) AS rid,
               json_object('presupuesto_id', OLD.presupuesto_id, 'ejercicio_id', OLD.ejercicio_id, 'cuenta_contable_id', OLD.cuenta_contable_id, 'mes', OLD.mes, 'valor', OLD.valor, 'resolucion_id', OLD.resolucion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_concepto_nomina__aud_insert AFTER INSERT ON con_concepto_nomina
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_concepto_nomina', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_concepto_nomina|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.concepto_nomina_id AS TEXT) AS rid,
               NULL AS ant, json_object('concepto_nomina_id', NEW.concepto_nomina_id, 'codigo', NEW.codigo, 'nombre', NEW.nombre, 'tipo', NEW.tipo, 'calculo', NEW.calculo, 'porcentaje', NEW.porcentaje, 'cuenta_debe_id', NEW.cuenta_debe_id, 'cuenta_haber_id', NEW.cuenta_haber_id, 'articulo_id', NEW.articulo_id, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'registrado_en', NEW.registrado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_concepto_nomina__aud_update AFTER UPDATE ON con_concepto_nomina
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_concepto_nomina', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_concepto_nomina|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.concepto_nomina_id AS TEXT) AS rid,
               json_object('concepto_nomina_id', OLD.concepto_nomina_id, 'codigo', OLD.codigo, 'nombre', OLD.nombre, 'tipo', OLD.tipo, 'calculo', OLD.calculo, 'porcentaje', OLD.porcentaje, 'cuenta_debe_id', OLD.cuenta_debe_id, 'cuenta_haber_id', OLD.cuenta_haber_id, 'articulo_id', OLD.articulo_id, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'registrado_en', OLD.registrado_en) AS ant, json_object('concepto_nomina_id', NEW.concepto_nomina_id, 'codigo', NEW.codigo, 'nombre', NEW.nombre, 'tipo', NEW.tipo, 'calculo', NEW.calculo, 'porcentaje', NEW.porcentaje, 'cuenta_debe_id', NEW.cuenta_debe_id, 'cuenta_haber_id', NEW.cuenta_haber_id, 'articulo_id', NEW.articulo_id, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'registrado_en', NEW.registrado_en) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_concepto_nomina__aud_delete AFTER DELETE ON con_concepto_nomina
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_concepto_nomina', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_concepto_nomina|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.concepto_nomina_id AS TEXT) AS rid,
               json_object('concepto_nomina_id', OLD.concepto_nomina_id, 'codigo', OLD.codigo, 'nombre', OLD.nombre, 'tipo', OLD.tipo, 'calculo', OLD.calculo, 'porcentaje', OLD.porcentaje, 'cuenta_debe_id', OLD.cuenta_debe_id, 'cuenta_haber_id', OLD.cuenta_haber_id, 'articulo_id', OLD.articulo_id, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'registrado_en', OLD.registrado_en) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_rol_pagos__aud_insert AFTER INSERT ON con_rol_pagos
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_rol_pagos', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_rol_pagos|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.rol_pagos_id AS TEXT) AS rid,
               NULL AS ant, json_object('rol_pagos_id', NEW.rol_pagos_id, 'periodo_contable_id', NEW.periodo_contable_id, 'periodo', NEW.periodo, 'estado', NEW.estado, 'elaborado_por', NEW.elaborado_por, 'aprobado_por', NEW.aprobado_por, 'asiento_id', NEW.asiento_id, 'transaccion_id', NEW.transaccion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_rol_pagos__aud_update AFTER UPDATE ON con_rol_pagos
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_rol_pagos', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_rol_pagos|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.rol_pagos_id AS TEXT) AS rid,
               json_object('rol_pagos_id', OLD.rol_pagos_id, 'periodo_contable_id', OLD.periodo_contable_id, 'periodo', OLD.periodo, 'estado', OLD.estado, 'elaborado_por', OLD.elaborado_por, 'aprobado_por', OLD.aprobado_por, 'asiento_id', OLD.asiento_id, 'transaccion_id', OLD.transaccion_id) AS ant, json_object('rol_pagos_id', NEW.rol_pagos_id, 'periodo_contable_id', NEW.periodo_contable_id, 'periodo', NEW.periodo, 'estado', NEW.estado, 'elaborado_por', NEW.elaborado_por, 'aprobado_por', NEW.aprobado_por, 'asiento_id', NEW.asiento_id, 'transaccion_id', NEW.transaccion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_rol_pagos__aud_delete AFTER DELETE ON con_rol_pagos
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_rol_pagos', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_rol_pagos|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.rol_pagos_id AS TEXT) AS rid,
               json_object('rol_pagos_id', OLD.rol_pagos_id, 'periodo_contable_id', OLD.periodo_contable_id, 'periodo', OLD.periodo, 'estado', OLD.estado, 'elaborado_por', OLD.elaborado_por, 'aprobado_por', OLD.aprobado_por, 'asiento_id', OLD.asiento_id, 'transaccion_id', OLD.transaccion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_rol_pagos_detalle__aud_insert AFTER INSERT ON con_rol_pagos_detalle
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_rol_pagos_detalle', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_rol_pagos_detalle|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.rol_pagos_id || '|' || NEW.empleado_id || '|' || NEW.concepto_nomina_id AS TEXT) AS rid,
               NULL AS ant, json_object('rol_pagos_id', NEW.rol_pagos_id, 'empleado_id', NEW.empleado_id, 'concepto_nomina_id', NEW.concepto_nomina_id, 'base', NEW.base, 'valor', NEW.valor) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_rol_pagos_detalle__aud_update AFTER UPDATE ON con_rol_pagos_detalle
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_rol_pagos_detalle', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_rol_pagos_detalle|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.rol_pagos_id || '|' || NEW.empleado_id || '|' || NEW.concepto_nomina_id AS TEXT) AS rid,
               json_object('rol_pagos_id', OLD.rol_pagos_id, 'empleado_id', OLD.empleado_id, 'concepto_nomina_id', OLD.concepto_nomina_id, 'base', OLD.base, 'valor', OLD.valor) AS ant, json_object('rol_pagos_id', NEW.rol_pagos_id, 'empleado_id', NEW.empleado_id, 'concepto_nomina_id', NEW.concepto_nomina_id, 'base', NEW.base, 'valor', NEW.valor) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_con_rol_pagos_detalle__aud_delete AFTER DELETE ON con_rol_pagos_detalle
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'con_rol_pagos_detalle', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|con_rol_pagos_detalle|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.rol_pagos_id || '|' || OLD.empleado_id || '|' || OLD.concepto_nomina_id AS TEXT) AS rid,
               json_object('rol_pagos_id', OLD.rol_pagos_id, 'empleado_id', OLD.empleado_id, 'concepto_nomina_id', OLD.concepto_nomina_id, 'base', OLD.base, 'valor', OLD.valor) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_incidente_seguridad__aud_insert AFTER INSERT ON aud_incidente_seguridad
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_incidente_seguridad', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_incidente_seguridad|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.incidente_id AS TEXT) AS rid,
               NULL AS ant, json_object('incidente_id', NEW.incidente_id, 'detectado', NEW.detectado, 'fecha_conocimiento', NEW.fecha_conocimiento, 'tipo', NEW.tipo, 'afecta_datos_personales', NEW.afecta_datos_personales, 'titulares_afectados', NEW.titulares_afectados, 'notificado_autoridad', NEW.notificado_autoridad, 'notificado_seps', NEW.notificado_seps, 'notificado_csirt', NEW.notificado_csirt, 'notificado_titulares', NEW.notificado_titulares, 'notificado_desde_encargado', NEW.notificado_desde_encargado, 'riesgo_improbable', NEW.riesgo_improbable, 'justificacion_riesgo', NEW.justificacion_riesgo, 'medidas', NEW.medidas) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_incidente_seguridad__aud_update AFTER UPDATE ON aud_incidente_seguridad
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_incidente_seguridad', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_incidente_seguridad|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.incidente_id AS TEXT) AS rid,
               json_object('incidente_id', OLD.incidente_id, 'detectado', OLD.detectado, 'fecha_conocimiento', OLD.fecha_conocimiento, 'tipo', OLD.tipo, 'afecta_datos_personales', OLD.afecta_datos_personales, 'titulares_afectados', OLD.titulares_afectados, 'notificado_autoridad', OLD.notificado_autoridad, 'notificado_seps', OLD.notificado_seps, 'notificado_csirt', OLD.notificado_csirt, 'notificado_titulares', OLD.notificado_titulares, 'notificado_desde_encargado', OLD.notificado_desde_encargado, 'riesgo_improbable', OLD.riesgo_improbable, 'justificacion_riesgo', OLD.justificacion_riesgo, 'medidas', OLD.medidas) AS ant, json_object('incidente_id', NEW.incidente_id, 'detectado', NEW.detectado, 'fecha_conocimiento', NEW.fecha_conocimiento, 'tipo', NEW.tipo, 'afecta_datos_personales', NEW.afecta_datos_personales, 'titulares_afectados', NEW.titulares_afectados, 'notificado_autoridad', NEW.notificado_autoridad, 'notificado_seps', NEW.notificado_seps, 'notificado_csirt', NEW.notificado_csirt, 'notificado_titulares', NEW.notificado_titulares, 'notificado_desde_encargado', NEW.notificado_desde_encargado, 'riesgo_improbable', NEW.riesgo_improbable, 'justificacion_riesgo', NEW.justificacion_riesgo, 'medidas', NEW.medidas) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_incidente_seguridad__aud_delete AFTER DELETE ON aud_incidente_seguridad
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_incidente_seguridad', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_incidente_seguridad|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.incidente_id AS TEXT) AS rid,
               json_object('incidente_id', OLD.incidente_id, 'detectado', OLD.detectado, 'fecha_conocimiento', OLD.fecha_conocimiento, 'tipo', OLD.tipo, 'afecta_datos_personales', OLD.afecta_datos_personales, 'titulares_afectados', OLD.titulares_afectados, 'notificado_autoridad', OLD.notificado_autoridad, 'notificado_seps', OLD.notificado_seps, 'notificado_csirt', OLD.notificado_csirt, 'notificado_titulares', OLD.notificado_titulares, 'notificado_desde_encargado', OLD.notificado_desde_encargado, 'riesgo_improbable', OLD.riesgo_improbable, 'justificacion_riesgo', OLD.justificacion_riesgo, 'medidas', OLD.medidas) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_evidencia_incidente__aud_insert AFTER INSERT ON aud_evidencia_incidente
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_evidencia_incidente', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_evidencia_incidente|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.incidente_id || '|' || NEW.evidencia_id AS TEXT) AS rid,
               NULL AS ant, json_object('incidente_id', NEW.incidente_id, 'evidencia_id', NEW.evidencia_id, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_evidencia_incidente__aud_update AFTER UPDATE ON aud_evidencia_incidente
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_evidencia_incidente', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_evidencia_incidente|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.incidente_id || '|' || NEW.evidencia_id AS TEXT) AS rid,
               json_object('incidente_id', OLD.incidente_id, 'evidencia_id', OLD.evidencia_id, 'archivo_id', OLD.archivo_id) AS ant, json_object('incidente_id', NEW.incidente_id, 'evidencia_id', NEW.evidencia_id, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_evidencia_incidente__aud_delete AFTER DELETE ON aud_evidencia_incidente
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_evidencia_incidente', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_evidencia_incidente|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.incidente_id || '|' || OLD.evidencia_id AS TEXT) AS rid,
               json_object('incidente_id', OLD.incidente_id, 'evidencia_id', OLD.evidencia_id, 'archivo_id', OLD.archivo_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_solicitud_derecho_datos__aud_insert AFTER INSERT ON aud_solicitud_derecho_datos
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_solicitud_derecho_datos', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_solicitud_derecho_datos|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.solicitud_derecho_id AS TEXT) AS rid,
               NULL AS ant, json_object('solicitud_derecho_id', NEW.solicitud_derecho_id, 'socio_id', NEW.socio_id, 'derecho', NEW.derecho, 'recibida', NEW.recibida, 'fecha_limite', NEW.fecha_limite, 'respondida', NEW.respondida, 'resultado', NEW.resultado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_solicitud_derecho_datos__aud_update AFTER UPDATE ON aud_solicitud_derecho_datos
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_solicitud_derecho_datos', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_solicitud_derecho_datos|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.solicitud_derecho_id AS TEXT) AS rid,
               json_object('solicitud_derecho_id', OLD.solicitud_derecho_id, 'socio_id', OLD.socio_id, 'derecho', OLD.derecho, 'recibida', OLD.recibida, 'fecha_limite', OLD.fecha_limite, 'respondida', OLD.respondida, 'resultado', OLD.resultado) AS ant, json_object('solicitud_derecho_id', NEW.solicitud_derecho_id, 'socio_id', NEW.socio_id, 'derecho', NEW.derecho, 'recibida', NEW.recibida, 'fecha_limite', NEW.fecha_limite, 'respondida', NEW.respondida, 'resultado', NEW.resultado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_solicitud_derecho_datos__aud_delete AFTER DELETE ON aud_solicitud_derecho_datos
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_solicitud_derecho_datos', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_solicitud_derecho_datos|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.solicitud_derecho_id AS TEXT) AS rid,
               json_object('solicitud_derecho_id', OLD.solicitud_derecho_id, 'socio_id', OLD.socio_id, 'derecho', OLD.derecho, 'recibida', OLD.recibida, 'fecha_limite', OLD.fecha_limite, 'respondida', OLD.respondida, 'resultado', OLD.resultado) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_verificacion_independiente_pla__aud_insert AFTER INSERT ON aud_verificacion_independiente_pla
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_verificacion_independiente_pla', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_verificacion_independiente_pla|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.verificacion_pla_id AS TEXT) AS rid,
               NULL AS ant, json_object('verificacion_pla_id', NEW.verificacion_pla_id, 'auditoria_id', NEW.auditoria_id, 'anio', NEW.anio, 'conclusion', NEW.conclusion) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_verificacion_independiente_pla__aud_update AFTER UPDATE ON aud_verificacion_independiente_pla
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_verificacion_independiente_pla', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_verificacion_independiente_pla|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.verificacion_pla_id AS TEXT) AS rid,
               json_object('verificacion_pla_id', OLD.verificacion_pla_id, 'auditoria_id', OLD.auditoria_id, 'anio', OLD.anio, 'conclusion', OLD.conclusion) AS ant, json_object('verificacion_pla_id', NEW.verificacion_pla_id, 'auditoria_id', NEW.auditoria_id, 'anio', NEW.anio, 'conclusion', NEW.conclusion) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_verificacion_independiente_pla__aud_delete AFTER DELETE ON aud_verificacion_independiente_pla
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_verificacion_independiente_pla', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_verificacion_independiente_pla|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.verificacion_pla_id AS TEXT) AS rid,
               json_object('verificacion_pla_id', OLD.verificacion_pla_id, 'auditoria_id', OLD.auditoria_id, 'anio', OLD.anio, 'conclusion', OLD.conclusion) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_usuario__aud_insert AFTER INSERT ON aud_usuario
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_usuario', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_usuario|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.usuario_id AS TEXT) AS rid,
               NULL AS ant, json_object('usuario_id', NEW.usuario_id, 'persona_id', NEW.persona_id, 'nombre_usuario', NEW.nombre_usuario, 'clave_modificada', 1, 'segundo_factor_activo', NEW.segundo_factor_activo, 'estado', NEW.estado, 'fecha_alta', NEW.fecha_alta, 'fecha_baja', NEW.fecha_baja) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_usuario__aud_update AFTER UPDATE ON aud_usuario
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_usuario', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_usuario|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.usuario_id AS TEXT) AS rid,
               json_object('usuario_id', OLD.usuario_id, 'persona_id', OLD.persona_id, 'nombre_usuario', OLD.nombre_usuario, 'clave_modificada', 0, 'segundo_factor_activo', OLD.segundo_factor_activo, 'estado', OLD.estado, 'fecha_alta', OLD.fecha_alta, 'fecha_baja', OLD.fecha_baja) AS ant, json_object('usuario_id', NEW.usuario_id, 'persona_id', NEW.persona_id, 'nombre_usuario', NEW.nombre_usuario, 'clave_modificada', CASE WHEN OLD.hash_clave IS NOT NEW.hash_clave THEN 1 ELSE 0 END, 'segundo_factor_activo', NEW.segundo_factor_activo, 'estado', NEW.estado, 'fecha_alta', NEW.fecha_alta, 'fecha_baja', NEW.fecha_baja) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_usuario__aud_delete AFTER DELETE ON aud_usuario
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_usuario', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_usuario|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.usuario_id AS TEXT) AS rid,
               json_object('usuario_id', OLD.usuario_id, 'persona_id', OLD.persona_id, 'nombre_usuario', OLD.nombre_usuario, 'clave_modificada', 0, 'segundo_factor_activo', OLD.segundo_factor_activo, 'estado', OLD.estado, 'fecha_alta', OLD.fecha_alta, 'fecha_baja', OLD.fecha_baja) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_rol__aud_insert AFTER INSERT ON aud_rol
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_rol', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_rol|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.rol_id AS TEXT) AS rid,
               NULL AS ant, json_object('rol_id', NEW.rol_id, 'nombre', NEW.nombre) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_rol__aud_update AFTER UPDATE ON aud_rol
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_rol', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_rol|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.rol_id AS TEXT) AS rid,
               json_object('rol_id', OLD.rol_id, 'nombre', OLD.nombre) AS ant, json_object('rol_id', NEW.rol_id, 'nombre', NEW.nombre) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_rol__aud_delete AFTER DELETE ON aud_rol
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_rol', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_rol|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.rol_id AS TEXT) AS rid,
               json_object('rol_id', OLD.rol_id, 'nombre', OLD.nombre) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_usuario_rol__aud_insert AFTER INSERT ON aud_usuario_rol
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_usuario_rol', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_usuario_rol|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.usuario_id || '|' || NEW.rol_id AS TEXT) AS rid,
               NULL AS ant, json_object('usuario_id', NEW.usuario_id, 'rol_id', NEW.rol_id, 'desde', NEW.desde, 'hasta', NEW.hasta, 'asignado_por', NEW.asignado_por) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_usuario_rol__aud_update AFTER UPDATE ON aud_usuario_rol
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_usuario_rol', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_usuario_rol|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.usuario_id || '|' || NEW.rol_id AS TEXT) AS rid,
               json_object('usuario_id', OLD.usuario_id, 'rol_id', OLD.rol_id, 'desde', OLD.desde, 'hasta', OLD.hasta, 'asignado_por', OLD.asignado_por) AS ant, json_object('usuario_id', NEW.usuario_id, 'rol_id', NEW.rol_id, 'desde', NEW.desde, 'hasta', NEW.hasta, 'asignado_por', NEW.asignado_por) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_usuario_rol__aud_delete AFTER DELETE ON aud_usuario_rol
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_usuario_rol', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_usuario_rol|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.usuario_id || '|' || OLD.rol_id AS TEXT) AS rid,
               json_object('usuario_id', OLD.usuario_id, 'rol_id', OLD.rol_id, 'desde', OLD.desde, 'hasta', OLD.hasta, 'asignado_por', OLD.asignado_por) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_rol_permiso__aud_insert AFTER INSERT ON aud_rol_permiso
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_rol_permiso', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_rol_permiso|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.rol_id || '|' || NEW.permiso AS TEXT) AS rid,
               NULL AS ant, json_object('rol_id', NEW.rol_id, 'permiso', NEW.permiso, 'monto_limite', NEW.monto_limite) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_rol_permiso__aud_update AFTER UPDATE ON aud_rol_permiso
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_rol_permiso', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_rol_permiso|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.rol_id || '|' || NEW.permiso AS TEXT) AS rid,
               json_object('rol_id', OLD.rol_id, 'permiso', OLD.permiso, 'monto_limite', OLD.monto_limite) AS ant, json_object('rol_id', NEW.rol_id, 'permiso', NEW.permiso, 'monto_limite', NEW.monto_limite) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_rol_permiso__aud_delete AFTER DELETE ON aud_rol_permiso
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_rol_permiso', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_rol_permiso|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.rol_id || '|' || OLD.permiso AS TEXT) AS rid,
               json_object('rol_id', OLD.rol_id, 'permiso', OLD.permiso, 'monto_limite', OLD.monto_limite) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_incompatibilidad_rol__aud_insert AFTER INSERT ON aud_incompatibilidad_rol
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_incompatibilidad_rol', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_incompatibilidad_rol|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.rol_id || '|' || NEW.rol_incompatible_id AS TEXT) AS rid,
               NULL AS ant, json_object('rol_id', NEW.rol_id, 'rol_incompatible_id', NEW.rol_incompatible_id, 'motivo', NEW.motivo) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_incompatibilidad_rol__aud_update AFTER UPDATE ON aud_incompatibilidad_rol
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_incompatibilidad_rol', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_incompatibilidad_rol|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.rol_id || '|' || NEW.rol_incompatible_id AS TEXT) AS rid,
               json_object('rol_id', OLD.rol_id, 'rol_incompatible_id', OLD.rol_incompatible_id, 'motivo', OLD.motivo) AS ant, json_object('rol_id', NEW.rol_id, 'rol_incompatible_id', NEW.rol_incompatible_id, 'motivo', NEW.motivo) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_incompatibilidad_rol__aud_delete AFTER DELETE ON aud_incompatibilidad_rol
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_incompatibilidad_rol', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_incompatibilidad_rol|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.rol_id || '|' || OLD.rol_incompatible_id AS TEXT) AS rid,
               json_object('rol_id', OLD.rol_id, 'rol_incompatible_id', OLD.rol_incompatible_id, 'motivo', OLD.motivo) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_sello_bitacora__aud_insert AFTER INSERT ON aud_sello_bitacora
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_sello_bitacora', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_sello_bitacora|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.sello_id AS TEXT) AS rid,
               NULL AS ant, json_object('sello_id', NEW.sello_id, 'fecha', NEW.fecha, 'evento_desde', NEW.evento_desde, 'evento_hasta', NEW.evento_hasta, 'hash_raiz', NEW.hash_raiz, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_sello_bitacora__aud_update AFTER UPDATE ON aud_sello_bitacora
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_sello_bitacora', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_sello_bitacora|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.sello_id AS TEXT) AS rid,
               json_object('sello_id', OLD.sello_id, 'fecha', OLD.fecha, 'evento_desde', OLD.evento_desde, 'evento_hasta', OLD.evento_hasta, 'hash_raiz', OLD.hash_raiz, 'archivo_id', OLD.archivo_id) AS ant, json_object('sello_id', NEW.sello_id, 'fecha', NEW.fecha, 'evento_desde', NEW.evento_desde, 'evento_hasta', NEW.evento_hasta, 'hash_raiz', NEW.hash_raiz, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_sello_bitacora__aud_delete AFTER DELETE ON aud_sello_bitacora
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_sello_bitacora', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_sello_bitacora|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.sello_id AS TEXT) AS rid,
               json_object('sello_id', OLD.sello_id, 'fecha', OLD.fecha, 'evento_desde', OLD.evento_desde, 'evento_hasta', OLD.evento_hasta, 'hash_raiz', OLD.hash_raiz, 'archivo_id', OLD.archivo_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_solicitud_aprobacion__aud_insert AFTER INSERT ON aud_solicitud_aprobacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_solicitud_aprobacion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_solicitud_aprobacion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.solicitud_aprobacion_id AS TEXT) AS rid,
               NULL AS ant, json_object('solicitud_aprobacion_id', NEW.solicitud_aprobacion_id, 'operacion', NEW.operacion, 'tabla', NEW.tabla, 'registro_id', NEW.registro_id, 'solicitante_id', NEW.solicitante_id, 'aprobador_id', NEW.aprobador_id, 'estado', NEW.estado, 'fecha_solicitud', NEW.fecha_solicitud, 'fecha_resolucion', NEW.fecha_resolucion, 'intencion_financiera_id', NEW.intencion_financiera_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_solicitud_aprobacion__aud_update AFTER UPDATE ON aud_solicitud_aprobacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_solicitud_aprobacion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_solicitud_aprobacion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.solicitud_aprobacion_id AS TEXT) AS rid,
               json_object('solicitud_aprobacion_id', OLD.solicitud_aprobacion_id, 'operacion', OLD.operacion, 'tabla', OLD.tabla, 'registro_id', OLD.registro_id, 'solicitante_id', OLD.solicitante_id, 'aprobador_id', OLD.aprobador_id, 'estado', OLD.estado, 'fecha_solicitud', OLD.fecha_solicitud, 'fecha_resolucion', OLD.fecha_resolucion, 'intencion_financiera_id', OLD.intencion_financiera_id) AS ant, json_object('solicitud_aprobacion_id', NEW.solicitud_aprobacion_id, 'operacion', NEW.operacion, 'tabla', NEW.tabla, 'registro_id', NEW.registro_id, 'solicitante_id', NEW.solicitante_id, 'aprobador_id', NEW.aprobador_id, 'estado', NEW.estado, 'fecha_solicitud', NEW.fecha_solicitud, 'fecha_resolucion', NEW.fecha_resolucion, 'intencion_financiera_id', NEW.intencion_financiera_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_solicitud_aprobacion__aud_delete AFTER DELETE ON aud_solicitud_aprobacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_solicitud_aprobacion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_solicitud_aprobacion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.solicitud_aprobacion_id AS TEXT) AS rid,
               json_object('solicitud_aprobacion_id', OLD.solicitud_aprobacion_id, 'operacion', OLD.operacion, 'tabla', OLD.tabla, 'registro_id', OLD.registro_id, 'solicitante_id', OLD.solicitante_id, 'aprobador_id', OLD.aprobador_id, 'estado', OLD.estado, 'fecha_solicitud', OLD.fecha_solicitud, 'fecha_resolucion', OLD.fecha_resolucion, 'intencion_financiera_id', OLD.intencion_financiera_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_auditor__aud_insert AFTER INSERT ON aud_auditor
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_auditor', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_auditor|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.auditor_id AS TEXT) AS rid,
               NULL AS ant, json_object('auditor_id', NEW.auditor_id, 'persona_id', NEW.persona_id, 'tipo', NEW.tipo, 'registro_calificacion_seps', NEW.registro_calificacion_seps) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_auditor__aud_update AFTER UPDATE ON aud_auditor
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_auditor', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_auditor|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.auditor_id AS TEXT) AS rid,
               json_object('auditor_id', OLD.auditor_id, 'persona_id', OLD.persona_id, 'tipo', OLD.tipo, 'registro_calificacion_seps', OLD.registro_calificacion_seps) AS ant, json_object('auditor_id', NEW.auditor_id, 'persona_id', NEW.persona_id, 'tipo', NEW.tipo, 'registro_calificacion_seps', NEW.registro_calificacion_seps) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_auditor__aud_delete AFTER DELETE ON aud_auditor
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_auditor', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_auditor|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.auditor_id AS TEXT) AS rid,
               json_object('auditor_id', OLD.auditor_id, 'persona_id', OLD.persona_id, 'tipo', OLD.tipo, 'registro_calificacion_seps', OLD.registro_calificacion_seps) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_plan_trabajo_control__aud_insert AFTER INSERT ON aud_plan_trabajo_control
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_plan_trabajo_control', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_plan_trabajo_control|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.plan_control_id AS TEXT) AS rid,
               NULL AS ant, json_object('plan_control_id', NEW.plan_control_id, 'anio', NEW.anio, 'actividades', NEW.actividades, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_plan_trabajo_control__aud_update AFTER UPDATE ON aud_plan_trabajo_control
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_plan_trabajo_control', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_plan_trabajo_control|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.plan_control_id AS TEXT) AS rid,
               json_object('plan_control_id', OLD.plan_control_id, 'anio', OLD.anio, 'actividades', OLD.actividades, 'resolucion_id', OLD.resolucion_id) AS ant, json_object('plan_control_id', NEW.plan_control_id, 'anio', NEW.anio, 'actividades', NEW.actividades, 'resolucion_id', NEW.resolucion_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_plan_trabajo_control__aud_delete AFTER DELETE ON aud_plan_trabajo_control
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_plan_trabajo_control', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_plan_trabajo_control|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.plan_control_id AS TEXT) AS rid,
               json_object('plan_control_id', OLD.plan_control_id, 'anio', OLD.anio, 'actividades', OLD.actividades, 'resolucion_id', OLD.resolucion_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_auditoria__aud_insert AFTER INSERT ON aud_auditoria
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_auditoria', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_auditoria|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.auditoria_id AS TEXT) AS rid,
               NULL AS ant, json_object('auditoria_id', NEW.auditoria_id, 'auditor_id', NEW.auditor_id, 'plan_control_id', NEW.plan_control_id, 'resolucion_id', NEW.resolucion_id, 'tipo', NEW.tipo, 'periodo_desde', NEW.periodo_desde, 'periodo_hasta', NEW.periodo_hasta, 'opinion', NEW.opinion, 'archivo_informe_id', NEW.archivo_informe_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_auditoria__aud_update AFTER UPDATE ON aud_auditoria
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_auditoria', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_auditoria|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.auditoria_id AS TEXT) AS rid,
               json_object('auditoria_id', OLD.auditoria_id, 'auditor_id', OLD.auditor_id, 'plan_control_id', OLD.plan_control_id, 'resolucion_id', OLD.resolucion_id, 'tipo', OLD.tipo, 'periodo_desde', OLD.periodo_desde, 'periodo_hasta', OLD.periodo_hasta, 'opinion', OLD.opinion, 'archivo_informe_id', OLD.archivo_informe_id) AS ant, json_object('auditoria_id', NEW.auditoria_id, 'auditor_id', NEW.auditor_id, 'plan_control_id', NEW.plan_control_id, 'resolucion_id', NEW.resolucion_id, 'tipo', NEW.tipo, 'periodo_desde', NEW.periodo_desde, 'periodo_hasta', NEW.periodo_hasta, 'opinion', NEW.opinion, 'archivo_informe_id', NEW.archivo_informe_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_auditoria__aud_delete AFTER DELETE ON aud_auditoria
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_auditoria', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_auditoria|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.auditoria_id AS TEXT) AS rid,
               json_object('auditoria_id', OLD.auditoria_id, 'auditor_id', OLD.auditor_id, 'plan_control_id', OLD.plan_control_id, 'resolucion_id', OLD.resolucion_id, 'tipo', OLD.tipo, 'periodo_desde', OLD.periodo_desde, 'periodo_hasta', OLD.periodo_hasta, 'opinion', OLD.opinion, 'archivo_informe_id', OLD.archivo_informe_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_hallazgo__aud_insert AFTER INSERT ON aud_hallazgo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_hallazgo', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_hallazgo|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.hallazgo_id AS TEXT) AS rid,
               NULL AS ant, json_object('hallazgo_id', NEW.hallazgo_id, 'auditoria_id', NEW.auditoria_id, 'titulo', NEW.titulo, 'condicion', NEW.condicion, 'criterio', NEW.criterio, 'articulo_id', NEW.articulo_id, 'riesgo', NEW.riesgo, 'recomendacion', NEW.recomendacion) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_hallazgo__aud_update AFTER UPDATE ON aud_hallazgo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_hallazgo', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_hallazgo|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.hallazgo_id AS TEXT) AS rid,
               json_object('hallazgo_id', OLD.hallazgo_id, 'auditoria_id', OLD.auditoria_id, 'titulo', OLD.titulo, 'condicion', OLD.condicion, 'criterio', OLD.criterio, 'articulo_id', OLD.articulo_id, 'riesgo', OLD.riesgo, 'recomendacion', OLD.recomendacion) AS ant, json_object('hallazgo_id', NEW.hallazgo_id, 'auditoria_id', NEW.auditoria_id, 'titulo', NEW.titulo, 'condicion', NEW.condicion, 'criterio', NEW.criterio, 'articulo_id', NEW.articulo_id, 'riesgo', NEW.riesgo, 'recomendacion', NEW.recomendacion) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_hallazgo__aud_delete AFTER DELETE ON aud_hallazgo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_hallazgo', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_hallazgo|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.hallazgo_id AS TEXT) AS rid,
               json_object('hallazgo_id', OLD.hallazgo_id, 'auditoria_id', OLD.auditoria_id, 'titulo', OLD.titulo, 'condicion', OLD.condicion, 'criterio', OLD.criterio, 'articulo_id', OLD.articulo_id, 'riesgo', OLD.riesgo, 'recomendacion', OLD.recomendacion) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_plan_accion__aud_insert AFTER INSERT ON aud_plan_accion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_plan_accion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_plan_accion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.plan_accion_id AS TEXT) AS rid,
               NULL AS ant, json_object('plan_accion_id', NEW.plan_accion_id, 'hallazgo_id', NEW.hallazgo_id, 'accion', NEW.accion, 'responsable_id', NEW.responsable_id, 'fecha_compromiso', NEW.fecha_compromiso, 'estado', NEW.estado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_plan_accion__aud_update AFTER UPDATE ON aud_plan_accion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_plan_accion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_plan_accion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.plan_accion_id AS TEXT) AS rid,
               json_object('plan_accion_id', OLD.plan_accion_id, 'hallazgo_id', OLD.hallazgo_id, 'accion', OLD.accion, 'responsable_id', OLD.responsable_id, 'fecha_compromiso', OLD.fecha_compromiso, 'estado', OLD.estado) AS ant, json_object('plan_accion_id', NEW.plan_accion_id, 'hallazgo_id', NEW.hallazgo_id, 'accion', NEW.accion, 'responsable_id', NEW.responsable_id, 'fecha_compromiso', NEW.fecha_compromiso, 'estado', NEW.estado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_plan_accion__aud_delete AFTER DELETE ON aud_plan_accion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_plan_accion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_plan_accion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.plan_accion_id AS TEXT) AS rid,
               json_object('plan_accion_id', OLD.plan_accion_id, 'hallazgo_id', OLD.hallazgo_id, 'accion', OLD.accion, 'responsable_id', OLD.responsable_id, 'fecha_compromiso', OLD.fecha_compromiso, 'estado', OLD.estado) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_seguimiento__aud_insert AFTER INSERT ON aud_seguimiento
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_seguimiento', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_seguimiento|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.seguimiento_id AS TEXT) AS rid,
               NULL AS ant, json_object('seguimiento_id', NEW.seguimiento_id, 'plan_accion_id', NEW.plan_accion_id, 'fecha', NEW.fecha, 'avance', NEW.avance, 'verificado_por', NEW.verificado_por) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_seguimiento__aud_update AFTER UPDATE ON aud_seguimiento
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_seguimiento', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_seguimiento|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.seguimiento_id AS TEXT) AS rid,
               json_object('seguimiento_id', OLD.seguimiento_id, 'plan_accion_id', OLD.plan_accion_id, 'fecha', OLD.fecha, 'avance', OLD.avance, 'verificado_por', OLD.verificado_por) AS ant, json_object('seguimiento_id', NEW.seguimiento_id, 'plan_accion_id', NEW.plan_accion_id, 'fecha', NEW.fecha, 'avance', NEW.avance, 'verificado_por', NEW.verificado_por) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_seguimiento__aud_delete AFTER DELETE ON aud_seguimiento
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_seguimiento', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_seguimiento|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.seguimiento_id AS TEXT) AS rid,
               json_object('seguimiento_id', OLD.seguimiento_id, 'plan_accion_id', OLD.plan_accion_id, 'fecha', OLD.fecha, 'avance', OLD.avance, 'verificado_por', OLD.verificado_por) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_evidencia__aud_insert AFTER INSERT ON aud_evidencia
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_evidencia', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_evidencia|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.evidencia_id AS TEXT) AS rid,
               NULL AS ant, json_object('evidencia_id', NEW.evidencia_id, 'hallazgo_id', NEW.hallazgo_id, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_evidencia__aud_update AFTER UPDATE ON aud_evidencia
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_evidencia', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_evidencia|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.evidencia_id AS TEXT) AS rid,
               json_object('evidencia_id', OLD.evidencia_id, 'hallazgo_id', OLD.hallazgo_id, 'archivo_id', OLD.archivo_id) AS ant, json_object('evidencia_id', NEW.evidencia_id, 'hallazgo_id', NEW.hallazgo_id, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_evidencia__aud_delete AFTER DELETE ON aud_evidencia
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_evidencia', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_evidencia|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.evidencia_id AS TEXT) AS rid,
               json_object('evidencia_id', OLD.evidencia_id, 'hallazgo_id', OLD.hallazgo_id, 'archivo_id', OLD.archivo_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_politica_retencion__aud_insert AFTER INSERT ON aud_politica_retencion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_politica_retencion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_politica_retencion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.politica_retencion_id AS TEXT) AS rid,
               NULL AS ant, json_object('politica_retencion_id', NEW.politica_retencion_id, 'tipo_registro', NEW.tipo_registro, 'soporte', NEW.soporte, 'evento_inicio', NEW.evento_inicio, 'anios', NEW.anios, 'articulo_id', NEW.articulo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_politica_retencion__aud_update AFTER UPDATE ON aud_politica_retencion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_politica_retencion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_politica_retencion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.politica_retencion_id AS TEXT) AS rid,
               json_object('politica_retencion_id', OLD.politica_retencion_id, 'tipo_registro', OLD.tipo_registro, 'soporte', OLD.soporte, 'evento_inicio', OLD.evento_inicio, 'anios', OLD.anios, 'articulo_id', OLD.articulo_id) AS ant, json_object('politica_retencion_id', NEW.politica_retencion_id, 'tipo_registro', NEW.tipo_registro, 'soporte', NEW.soporte, 'evento_inicio', NEW.evento_inicio, 'anios', NEW.anios, 'articulo_id', NEW.articulo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_politica_retencion__aud_delete AFTER DELETE ON aud_politica_retencion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_politica_retencion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_politica_retencion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.politica_retencion_id AS TEXT) AS rid,
               json_object('politica_retencion_id', OLD.politica_retencion_id, 'tipo_registro', OLD.tipo_registro, 'soporte', OLD.soporte, 'evento_inicio', OLD.evento_inicio, 'anios', OLD.anios, 'articulo_id', OLD.articulo_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_evaluacion_riesgo_producto__aud_insert AFTER INSERT ON pla_evaluacion_riesgo_producto
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_evaluacion_riesgo_producto', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_evaluacion_riesgo_producto|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.evaluacion_riesgo_id AS TEXT) AS rid,
               NULL AS ant, json_object('evaluacion_riesgo_id', NEW.evaluacion_riesgo_id, 'producto_id', NEW.producto_id, 'riesgos_identificados', NEW.riesgos_identificados, 'nivel_riesgo', NEW.nivel_riesgo, 'controles', NEW.controles, 'resolucion_id', NEW.resolucion_id, 'fecha', NEW.fecha) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_evaluacion_riesgo_producto__aud_update AFTER UPDATE ON pla_evaluacion_riesgo_producto
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_evaluacion_riesgo_producto', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_evaluacion_riesgo_producto|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.evaluacion_riesgo_id AS TEXT) AS rid,
               json_object('evaluacion_riesgo_id', OLD.evaluacion_riesgo_id, 'producto_id', OLD.producto_id, 'riesgos_identificados', OLD.riesgos_identificados, 'nivel_riesgo', OLD.nivel_riesgo, 'controles', OLD.controles, 'resolucion_id', OLD.resolucion_id, 'fecha', OLD.fecha) AS ant, json_object('evaluacion_riesgo_id', NEW.evaluacion_riesgo_id, 'producto_id', NEW.producto_id, 'riesgos_identificados', NEW.riesgos_identificados, 'nivel_riesgo', NEW.nivel_riesgo, 'controles', NEW.controles, 'resolucion_id', NEW.resolucion_id, 'fecha', NEW.fecha) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_evaluacion_riesgo_producto__aud_delete AFTER DELETE ON pla_evaluacion_riesgo_producto
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_evaluacion_riesgo_producto', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_evaluacion_riesgo_producto|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.evaluacion_riesgo_id AS TEXT) AS rid,
               json_object('evaluacion_riesgo_id', OLD.evaluacion_riesgo_id, 'producto_id', OLD.producto_id, 'riesgos_identificados', OLD.riesgos_identificados, 'nivel_riesgo', OLD.nivel_riesgo, 'controles', OLD.controles, 'resolucion_id', OLD.resolucion_id, 'fecha', OLD.fecha) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_retencion_fondos__aud_insert AFTER INSERT ON pla_retencion_fondos
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_retencion_fondos', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_retencion_fondos|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.retencion_id AS TEXT) AS rid,
               NULL AS ant, json_object('retencion_id', NEW.retencion_id, 'alerta_lavado_id', NEW.alerta_lavado_id, 'cuenta_ahorro_id', NEW.cuenta_ahorro_id, 'monto', NEW.monto, 'fecha_retencion', NEW.fecha_retencion, 'fecha_limite_transferencia', NEW.fecha_limite_transferencia, 'comprobante_bce', NEW.comprobante_bce) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_retencion_fondos__aud_update AFTER UPDATE ON pla_retencion_fondos
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_retencion_fondos', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_retencion_fondos|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.retencion_id AS TEXT) AS rid,
               json_object('retencion_id', OLD.retencion_id, 'alerta_lavado_id', OLD.alerta_lavado_id, 'cuenta_ahorro_id', OLD.cuenta_ahorro_id, 'monto', OLD.monto, 'fecha_retencion', OLD.fecha_retencion, 'fecha_limite_transferencia', OLD.fecha_limite_transferencia, 'comprobante_bce', OLD.comprobante_bce) AS ant, json_object('retencion_id', NEW.retencion_id, 'alerta_lavado_id', NEW.alerta_lavado_id, 'cuenta_ahorro_id', NEW.cuenta_ahorro_id, 'monto', NEW.monto, 'fecha_retencion', NEW.fecha_retencion, 'fecha_limite_transferencia', NEW.fecha_limite_transferencia, 'comprobante_bce', NEW.comprobante_bce) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_retencion_fondos__aud_delete AFTER DELETE ON pla_retencion_fondos
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_retencion_fondos', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_retencion_fondos|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.retencion_id AS TEXT) AS rid,
               json_object('retencion_id', OLD.retencion_id, 'alerta_lavado_id', OLD.alerta_lavado_id, 'cuenta_ahorro_id', OLD.cuenta_ahorro_id, 'monto', OLD.monto, 'fecha_retencion', OLD.fecha_retencion, 'fecha_limite_transferencia', OLD.fecha_limite_transferencia, 'comprobante_bce', OLD.comprobante_bce) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_datos_transferencia__aud_insert AFTER INSERT ON pla_datos_transferencia
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_datos_transferencia', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_datos_transferencia|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.mov_banco_id AS TEXT) AS rid,
               NULL AS ant, json_object('mov_banco_id', NEW.mov_banco_id, 'originador_nombre', NEW.originador_nombre, 'originador_identificacion', NEW.originador_identificacion, 'originador_cuenta', NEW.originador_cuenta, 'beneficiario_nombre', NEW.beneficiario_nombre, 'beneficiario_cuenta', NEW.beneficiario_cuenta, 'referencia_unica', NEW.referencia_unica) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_datos_transferencia__aud_update AFTER UPDATE ON pla_datos_transferencia
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_datos_transferencia', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_datos_transferencia|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.mov_banco_id AS TEXT) AS rid,
               json_object('mov_banco_id', OLD.mov_banco_id, 'originador_nombre', OLD.originador_nombre, 'originador_identificacion', OLD.originador_identificacion, 'originador_cuenta', OLD.originador_cuenta, 'beneficiario_nombre', OLD.beneficiario_nombre, 'beneficiario_cuenta', OLD.beneficiario_cuenta, 'referencia_unica', OLD.referencia_unica) AS ant, json_object('mov_banco_id', NEW.mov_banco_id, 'originador_nombre', NEW.originador_nombre, 'originador_identificacion', NEW.originador_identificacion, 'originador_cuenta', NEW.originador_cuenta, 'beneficiario_nombre', NEW.beneficiario_nombre, 'beneficiario_cuenta', NEW.beneficiario_cuenta, 'referencia_unica', NEW.referencia_unica) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_datos_transferencia__aud_delete AFTER DELETE ON pla_datos_transferencia
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_datos_transferencia', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_datos_transferencia|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.mov_banco_id AS TEXT) AS rid,
               json_object('mov_banco_id', OLD.mov_banco_id, 'originador_nombre', OLD.originador_nombre, 'originador_identificacion', OLD.originador_identificacion, 'originador_cuenta', OLD.originador_cuenta, 'beneficiario_nombre', OLD.beneficiario_nombre, 'beneficiario_cuenta', OLD.beneficiario_cuenta, 'referencia_unica', OLD.referencia_unica) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_contraparte__aud_insert AFTER INSERT ON pla_contraparte
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_contraparte', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_contraparte|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.contraparte_id AS TEXT) AS rid,
               NULL AS ant, json_object('contraparte_id', NEW.contraparte_id, 'persona_id', NEW.persona_id, 'tipo_rol', NEW.tipo_rol, 'nivel_riesgo_actual', NEW.nivel_riesgo_actual, 'frecuencia_actualizacion_meses', NEW.frecuencia_actualizacion_meses, 'ultima_actualizacion', NEW.ultima_actualizacion, 'desde', NEW.desde, 'hasta', NEW.hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_contraparte__aud_update AFTER UPDATE ON pla_contraparte
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_contraparte', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_contraparte|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.contraparte_id AS TEXT) AS rid,
               json_object('contraparte_id', OLD.contraparte_id, 'persona_id', OLD.persona_id, 'tipo_rol', OLD.tipo_rol, 'nivel_riesgo_actual', OLD.nivel_riesgo_actual, 'frecuencia_actualizacion_meses', OLD.frecuencia_actualizacion_meses, 'ultima_actualizacion', OLD.ultima_actualizacion, 'desde', OLD.desde, 'hasta', OLD.hasta) AS ant, json_object('contraparte_id', NEW.contraparte_id, 'persona_id', NEW.persona_id, 'tipo_rol', NEW.tipo_rol, 'nivel_riesgo_actual', NEW.nivel_riesgo_actual, 'frecuencia_actualizacion_meses', NEW.frecuencia_actualizacion_meses, 'ultima_actualizacion', NEW.ultima_actualizacion, 'desde', NEW.desde, 'hasta', NEW.hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_contraparte__aud_delete AFTER DELETE ON pla_contraparte
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_contraparte', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_contraparte|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.contraparte_id AS TEXT) AS rid,
               json_object('contraparte_id', OLD.contraparte_id, 'persona_id', OLD.persona_id, 'tipo_rol', OLD.tipo_rol, 'nivel_riesgo_actual', OLD.nivel_riesgo_actual, 'frecuencia_actualizacion_meses', OLD.frecuencia_actualizacion_meses, 'ultima_actualizacion', OLD.ultima_actualizacion, 'desde', OLD.desde, 'hasta', OLD.hasta) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_formulario_conozca__aud_insert AFTER INSERT ON pla_formulario_conozca
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_formulario_conozca', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_formulario_conozca|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.formulario_id AS TEXT) AS rid,
               NULL AS ant, json_object('formulario_id', NEW.formulario_id, 'contraparte_id', NEW.contraparte_id, 'tipo', NEW.tipo, 'version_formato', NEW.version_formato, 'datos', NEW.datos, 'declara_conflicto_interes', NEW.declara_conflicto_interes, 'firmado', NEW.firmado, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_formulario_conozca__aud_update AFTER UPDATE ON pla_formulario_conozca
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_formulario_conozca', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_formulario_conozca|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.formulario_id AS TEXT) AS rid,
               json_object('formulario_id', OLD.formulario_id, 'contraparte_id', OLD.contraparte_id, 'tipo', OLD.tipo, 'version_formato', OLD.version_formato, 'datos', OLD.datos, 'declara_conflicto_interes', OLD.declara_conflicto_interes, 'firmado', OLD.firmado, 'archivo_id', OLD.archivo_id) AS ant, json_object('formulario_id', NEW.formulario_id, 'contraparte_id', NEW.contraparte_id, 'tipo', NEW.tipo, 'version_formato', NEW.version_formato, 'datos', NEW.datos, 'declara_conflicto_interes', NEW.declara_conflicto_interes, 'firmado', NEW.firmado, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_formulario_conozca__aud_delete AFTER DELETE ON pla_formulario_conozca
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_formulario_conozca', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_formulario_conozca|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.formulario_id AS TEXT) AS rid,
               json_object('formulario_id', OLD.formulario_id, 'contraparte_id', OLD.contraparte_id, 'tipo', OLD.tipo, 'version_formato', OLD.version_formato, 'datos', OLD.datos, 'declara_conflicto_interes', OLD.declara_conflicto_interes, 'firmado', OLD.firmado, 'archivo_id', OLD.archivo_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_declaracion_pep__aud_insert AFTER INSERT ON pla_declaracion_pep
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_declaracion_pep', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_declaracion_pep|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.pep_id AS TEXT) AS rid,
               NULL AS ant, json_object('pep_id', NEW.pep_id, 'persona_id', NEW.persona_id, 'categoria', NEW.categoria, 'cargo', NEW.cargo, 'institucion', NEW.institucion, 'aprobado_por', NEW.aprobado_por, 'origen_patrimonio', NEW.origen_patrimonio, 'desde', NEW.desde, 'hasta', NEW.hasta, 'relacionados', NEW.relacionados) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_declaracion_pep__aud_update AFTER UPDATE ON pla_declaracion_pep
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_declaracion_pep', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_declaracion_pep|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.pep_id AS TEXT) AS rid,
               json_object('pep_id', OLD.pep_id, 'persona_id', OLD.persona_id, 'categoria', OLD.categoria, 'cargo', OLD.cargo, 'institucion', OLD.institucion, 'aprobado_por', OLD.aprobado_por, 'origen_patrimonio', OLD.origen_patrimonio, 'desde', OLD.desde, 'hasta', OLD.hasta, 'relacionados', OLD.relacionados) AS ant, json_object('pep_id', NEW.pep_id, 'persona_id', NEW.persona_id, 'categoria', NEW.categoria, 'cargo', NEW.cargo, 'institucion', NEW.institucion, 'aprobado_por', NEW.aprobado_por, 'origen_patrimonio', NEW.origen_patrimonio, 'desde', NEW.desde, 'hasta', NEW.hasta, 'relacionados', NEW.relacionados) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_declaracion_pep__aud_delete AFTER DELETE ON pla_declaracion_pep
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_declaracion_pep', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_declaracion_pep|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.pep_id AS TEXT) AS rid,
               json_object('pep_id', OLD.pep_id, 'persona_id', OLD.persona_id, 'categoria', OLD.categoria, 'cargo', OLD.cargo, 'institucion', OLD.institucion, 'aprobado_por', OLD.aprobado_por, 'origen_patrimonio', OLD.origen_patrimonio, 'desde', OLD.desde, 'hasta', OLD.hasta, 'relacionados', OLD.relacionados) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_lista_control__aud_insert AFTER INSERT ON pla_lista_control
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_lista_control', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_lista_control|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.lista_id AS TEXT) AS rid,
               NULL AS ant, json_object('lista_id', NEW.lista_id, 'fuente', NEW.fuente, 'fecha_version', NEW.fecha_version) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_lista_control__aud_update AFTER UPDATE ON pla_lista_control
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_lista_control', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_lista_control|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.lista_id AS TEXT) AS rid,
               json_object('lista_id', OLD.lista_id, 'fuente', OLD.fuente, 'fecha_version', OLD.fecha_version) AS ant, json_object('lista_id', NEW.lista_id, 'fuente', NEW.fuente, 'fecha_version', NEW.fecha_version) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_lista_control__aud_delete AFTER DELETE ON pla_lista_control
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_lista_control', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_lista_control|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.lista_id AS TEXT) AS rid,
               json_object('lista_id', OLD.lista_id, 'fuente', OLD.fuente, 'fecha_version', OLD.fecha_version) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_consulta_lista__aud_insert AFTER INSERT ON pla_consulta_lista
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_consulta_lista', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_consulta_lista|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.consulta_lista_id AS TEXT) AS rid,
               NULL AS ant, json_object('consulta_lista_id', NEW.consulta_lista_id, 'persona_id', NEW.persona_id, 'lista_id', NEW.lista_id, 'fecha_lista', NEW.fecha_lista, 'fecha_consulta', NEW.fecha_consulta, 'coincidencia', NEW.coincidencia, 'responsable_id', NEW.responsable_id, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_consulta_lista__aud_update AFTER UPDATE ON pla_consulta_lista
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_consulta_lista', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_consulta_lista|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.consulta_lista_id AS TEXT) AS rid,
               json_object('consulta_lista_id', OLD.consulta_lista_id, 'persona_id', OLD.persona_id, 'lista_id', OLD.lista_id, 'fecha_lista', OLD.fecha_lista, 'fecha_consulta', OLD.fecha_consulta, 'coincidencia', OLD.coincidencia, 'responsable_id', OLD.responsable_id, 'archivo_id', OLD.archivo_id) AS ant, json_object('consulta_lista_id', NEW.consulta_lista_id, 'persona_id', NEW.persona_id, 'lista_id', NEW.lista_id, 'fecha_lista', NEW.fecha_lista, 'fecha_consulta', NEW.fecha_consulta, 'coincidencia', NEW.coincidencia, 'responsable_id', NEW.responsable_id, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_consulta_lista__aud_delete AFTER DELETE ON pla_consulta_lista
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_consulta_lista', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_consulta_lista|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.consulta_lista_id AS TEXT) AS rid,
               json_object('consulta_lista_id', OLD.consulta_lista_id, 'persona_id', OLD.persona_id, 'lista_id', OLD.lista_id, 'fecha_lista', OLD.fecha_lista, 'fecha_consulta', OLD.fecha_consulta, 'coincidencia', OLD.coincidencia, 'responsable_id', OLD.responsable_id, 'archivo_id', OLD.archivo_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_factor_riesgo__aud_insert AFTER INSERT ON pla_factor_riesgo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_factor_riesgo', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_factor_riesgo|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.factor_id AS TEXT) AS rid,
               NULL AS ant, json_object('factor_id', NEW.factor_id, 'dimension', NEW.dimension, 'descripcion', NEW.descripcion, 'peso', NEW.peso, 'metodologia_version', NEW.metodologia_version) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_factor_riesgo__aud_update AFTER UPDATE ON pla_factor_riesgo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_factor_riesgo', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_factor_riesgo|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.factor_id AS TEXT) AS rid,
               json_object('factor_id', OLD.factor_id, 'dimension', OLD.dimension, 'descripcion', OLD.descripcion, 'peso', OLD.peso, 'metodologia_version', OLD.metodologia_version) AS ant, json_object('factor_id', NEW.factor_id, 'dimension', NEW.dimension, 'descripcion', NEW.descripcion, 'peso', NEW.peso, 'metodologia_version', NEW.metodologia_version) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_factor_riesgo__aud_delete AFTER DELETE ON pla_factor_riesgo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_factor_riesgo', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_factor_riesgo|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.factor_id AS TEXT) AS rid,
               json_object('factor_id', OLD.factor_id, 'dimension', OLD.dimension, 'descripcion', OLD.descripcion, 'peso', OLD.peso, 'metodologia_version', OLD.metodologia_version) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_perfil_riesgo__aud_insert AFTER INSERT ON pla_perfil_riesgo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_perfil_riesgo', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_perfil_riesgo|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.perfil_riesgo_id AS TEXT) AS rid,
               NULL AS ant, json_object('perfil_riesgo_id', NEW.perfil_riesgo_id, 'contraparte_id', NEW.contraparte_id, 'fecha', NEW.fecha, 'puntaje_total', NEW.puntaje_total, 'nivel', NEW.nivel, 'metodologia_version', NEW.metodologia_version) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_perfil_riesgo__aud_update AFTER UPDATE ON pla_perfil_riesgo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_perfil_riesgo', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_perfil_riesgo|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.perfil_riesgo_id AS TEXT) AS rid,
               json_object('perfil_riesgo_id', OLD.perfil_riesgo_id, 'contraparte_id', OLD.contraparte_id, 'fecha', OLD.fecha, 'puntaje_total', OLD.puntaje_total, 'nivel', OLD.nivel, 'metodologia_version', OLD.metodologia_version) AS ant, json_object('perfil_riesgo_id', NEW.perfil_riesgo_id, 'contraparte_id', NEW.contraparte_id, 'fecha', NEW.fecha, 'puntaje_total', NEW.puntaje_total, 'nivel', NEW.nivel, 'metodologia_version', NEW.metodologia_version) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_perfil_riesgo__aud_delete AFTER DELETE ON pla_perfil_riesgo
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_perfil_riesgo', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_perfil_riesgo|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.perfil_riesgo_id AS TEXT) AS rid,
               json_object('perfil_riesgo_id', OLD.perfil_riesgo_id, 'contraparte_id', OLD.contraparte_id, 'fecha', OLD.fecha, 'puntaje_total', OLD.puntaje_total, 'nivel', OLD.nivel, 'metodologia_version', OLD.metodologia_version) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_perfil_riesgo_detalle__aud_insert AFTER INSERT ON pla_perfil_riesgo_detalle
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_perfil_riesgo_detalle', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_perfil_riesgo_detalle|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.perfil_riesgo_id || '|' || NEW.factor_id AS TEXT) AS rid,
               NULL AS ant, json_object('perfil_riesgo_id', NEW.perfil_riesgo_id, 'factor_id', NEW.factor_id, 'probabilidad', NEW.probabilidad, 'impacto', NEW.impacto, 'valor_ponderado', NEW.valor_ponderado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_perfil_riesgo_detalle__aud_update AFTER UPDATE ON pla_perfil_riesgo_detalle
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_perfil_riesgo_detalle', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_perfil_riesgo_detalle|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.perfil_riesgo_id || '|' || NEW.factor_id AS TEXT) AS rid,
               json_object('perfil_riesgo_id', OLD.perfil_riesgo_id, 'factor_id', OLD.factor_id, 'probabilidad', OLD.probabilidad, 'impacto', OLD.impacto, 'valor_ponderado', OLD.valor_ponderado) AS ant, json_object('perfil_riesgo_id', NEW.perfil_riesgo_id, 'factor_id', NEW.factor_id, 'probabilidad', NEW.probabilidad, 'impacto', NEW.impacto, 'valor_ponderado', NEW.valor_ponderado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_perfil_riesgo_detalle__aud_delete AFTER DELETE ON pla_perfil_riesgo_detalle
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_perfil_riesgo_detalle', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_perfil_riesgo_detalle|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.perfil_riesgo_id || '|' || OLD.factor_id AS TEXT) AS rid,
               json_object('perfil_riesgo_id', OLD.perfil_riesgo_id, 'factor_id', OLD.factor_id, 'probabilidad', OLD.probabilidad, 'impacto', OLD.impacto, 'valor_ponderado', OLD.valor_ponderado) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_perfil_transaccional__aud_insert AFTER INSERT ON pla_perfil_transaccional
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_perfil_transaccional', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_perfil_transaccional|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.contraparte_id || '|' || NEW.periodo AS TEXT) AS rid,
               NULL AS ant, json_object('contraparte_id', NEW.contraparte_id, 'periodo', NEW.periodo, 'monto_promedio', NEW.monto_promedio, 'numero_transacciones', NEW.numero_transacciones, 'monto_maximo_esperado', NEW.monto_maximo_esperado, 'desviacion', NEW.desviacion) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_perfil_transaccional__aud_update AFTER UPDATE ON pla_perfil_transaccional
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_perfil_transaccional', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_perfil_transaccional|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.contraparte_id || '|' || NEW.periodo AS TEXT) AS rid,
               json_object('contraparte_id', OLD.contraparte_id, 'periodo', OLD.periodo, 'monto_promedio', OLD.monto_promedio, 'numero_transacciones', OLD.numero_transacciones, 'monto_maximo_esperado', OLD.monto_maximo_esperado, 'desviacion', OLD.desviacion) AS ant, json_object('contraparte_id', NEW.contraparte_id, 'periodo', NEW.periodo, 'monto_promedio', NEW.monto_promedio, 'numero_transacciones', NEW.numero_transacciones, 'monto_maximo_esperado', NEW.monto_maximo_esperado, 'desviacion', NEW.desviacion) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_perfil_transaccional__aud_delete AFTER DELETE ON pla_perfil_transaccional
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_perfil_transaccional', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_perfil_transaccional|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.contraparte_id || '|' || OLD.periodo AS TEXT) AS rid,
               json_object('contraparte_id', OLD.contraparte_id, 'periodo', OLD.periodo, 'monto_promedio', OLD.monto_promedio, 'numero_transacciones', OLD.numero_transacciones, 'monto_maximo_esperado', OLD.monto_maximo_esperado, 'desviacion', OLD.desviacion) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_debida_diligencia__aud_insert AFTER INSERT ON pla_debida_diligencia
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_debida_diligencia', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_debida_diligencia|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.dd_id AS TEXT) AS rid,
               NULL AS ant, json_object('dd_id', NEW.dd_id, 'contraparte_id', NEW.contraparte_id, 'tipo', NEW.tipo, 'etapa', NEW.etapa, 'fecha_limite_verificacion', NEW.fecha_limite_verificacion, 'bloquea_operaciones', NEW.bloquea_operaciones, 'disparador', NEW.disparador, 'medidas', NEW.medidas, 'fecha', NEW.fecha, 'resultado', NEW.resultado, 'analista_id', NEW.analista_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_debida_diligencia__aud_update AFTER UPDATE ON pla_debida_diligencia
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_debida_diligencia', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_debida_diligencia|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.dd_id AS TEXT) AS rid,
               json_object('dd_id', OLD.dd_id, 'contraparte_id', OLD.contraparte_id, 'tipo', OLD.tipo, 'etapa', OLD.etapa, 'fecha_limite_verificacion', OLD.fecha_limite_verificacion, 'bloquea_operaciones', OLD.bloquea_operaciones, 'disparador', OLD.disparador, 'medidas', OLD.medidas, 'fecha', OLD.fecha, 'resultado', OLD.resultado, 'analista_id', OLD.analista_id) AS ant, json_object('dd_id', NEW.dd_id, 'contraparte_id', NEW.contraparte_id, 'tipo', NEW.tipo, 'etapa', NEW.etapa, 'fecha_limite_verificacion', NEW.fecha_limite_verificacion, 'bloquea_operaciones', NEW.bloquea_operaciones, 'disparador', NEW.disparador, 'medidas', NEW.medidas, 'fecha', NEW.fecha, 'resultado', NEW.resultado, 'analista_id', NEW.analista_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_debida_diligencia__aud_delete AFTER DELETE ON pla_debida_diligencia
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_debida_diligencia', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_debida_diligencia|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.dd_id AS TEXT) AS rid,
               json_object('dd_id', OLD.dd_id, 'contraparte_id', OLD.contraparte_id, 'tipo', OLD.tipo, 'etapa', OLD.etapa, 'fecha_limite_verificacion', OLD.fecha_limite_verificacion, 'bloquea_operaciones', OLD.bloquea_operaciones, 'disparador', OLD.disparador, 'medidas', OLD.medidas, 'fecha', OLD.fecha, 'resultado', OLD.resultado, 'analista_id', OLD.analista_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_formulario_licitud__aud_insert AFTER INSERT ON pla_formulario_licitud
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_formulario_licitud', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_formulario_licitud|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.licitud_id AS TEXT) AS rid,
               NULL AS ant, json_object('licitud_id', NEW.licitud_id, 'transaccion_id', NEW.transaccion_id, 'contraparte_id', NEW.contraparte_id, 'periodo', NEW.periodo, 'efectivo_acumulado_mes', NEW.efectivo_acumulado_mes, 'beneficiario_final', NEW.beneficiario_final, 'origen_fondos', NEW.origen_fondos, 'destino_fondos', NEW.destino_fondos, 'forma', NEW.forma, 'firmado', NEW.firmado, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_formulario_licitud__aud_update AFTER UPDATE ON pla_formulario_licitud
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_formulario_licitud', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_formulario_licitud|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.licitud_id AS TEXT) AS rid,
               json_object('licitud_id', OLD.licitud_id, 'transaccion_id', OLD.transaccion_id, 'contraparte_id', OLD.contraparte_id, 'periodo', OLD.periodo, 'efectivo_acumulado_mes', OLD.efectivo_acumulado_mes, 'beneficiario_final', OLD.beneficiario_final, 'origen_fondos', OLD.origen_fondos, 'destino_fondos', OLD.destino_fondos, 'forma', OLD.forma, 'firmado', OLD.firmado, 'archivo_id', OLD.archivo_id) AS ant, json_object('licitud_id', NEW.licitud_id, 'transaccion_id', NEW.transaccion_id, 'contraparte_id', NEW.contraparte_id, 'periodo', NEW.periodo, 'efectivo_acumulado_mes', NEW.efectivo_acumulado_mes, 'beneficiario_final', NEW.beneficiario_final, 'origen_fondos', NEW.origen_fondos, 'destino_fondos', NEW.destino_fondos, 'forma', NEW.forma, 'firmado', NEW.firmado, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_formulario_licitud__aud_delete AFTER DELETE ON pla_formulario_licitud
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_formulario_licitud', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_formulario_licitud|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.licitud_id AS TEXT) AS rid,
               json_object('licitud_id', OLD.licitud_id, 'transaccion_id', OLD.transaccion_id, 'contraparte_id', OLD.contraparte_id, 'periodo', OLD.periodo, 'efectivo_acumulado_mes', OLD.efectivo_acumulado_mes, 'beneficiario_final', OLD.beneficiario_final, 'origen_fondos', OLD.origen_fondos, 'destino_fondos', OLD.destino_fondos, 'forma', OLD.forma, 'firmado', OLD.firmado, 'archivo_id', OLD.archivo_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_senal_alerta__aud_insert AFTER INSERT ON pla_senal_alerta
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_senal_alerta', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_senal_alerta|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.senal_id AS TEXT) AS rid,
               NULL AS ant, json_object('senal_id', NEW.senal_id, 'codigo', NEW.codigo, 'descripcion', NEW.descripcion, 'tipologia', NEW.tipologia) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_senal_alerta__aud_update AFTER UPDATE ON pla_senal_alerta
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_senal_alerta', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_senal_alerta|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.senal_id AS TEXT) AS rid,
               json_object('senal_id', OLD.senal_id, 'codigo', OLD.codigo, 'descripcion', OLD.descripcion, 'tipologia', OLD.tipologia) AS ant, json_object('senal_id', NEW.senal_id, 'codigo', NEW.codigo, 'descripcion', NEW.descripcion, 'tipologia', NEW.tipologia) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_senal_alerta__aud_delete AFTER DELETE ON pla_senal_alerta
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_senal_alerta', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_senal_alerta|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.senal_id AS TEXT) AS rid,
               json_object('senal_id', OLD.senal_id, 'codigo', OLD.codigo, 'descripcion', OLD.descripcion, 'tipologia', OLD.tipologia) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_alerta_lavado__aud_insert AFTER INSERT ON pla_alerta_lavado
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_alerta_lavado', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_alerta_lavado|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.alerta_lavado_id AS TEXT) AS rid,
               NULL AS ant, json_object('alerta_lavado_id', NEW.alerta_lavado_id, 'huella_contraparte', sha256(COALESCE(NEW.contraparte_id, '')), 'senal_id', NEW.senal_id, 'transaccion_id', NEW.transaccion_id, 'fecha', NEW.fecha, 'monto', NEW.monto, 'estado', NEW.estado, 'fecha_revision', NEW.fecha_revision, 'decision', NEW.decision, 'oficial_id', NEW.oficial_id, 'huella_detalle', sha256(COALESCE(NEW.motivo, '') || '|' || COALESCE(NEW.analisis, ''))) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_alerta_lavado__aud_update AFTER UPDATE ON pla_alerta_lavado
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_alerta_lavado', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_alerta_lavado|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.alerta_lavado_id AS TEXT) AS rid,
               json_object('alerta_lavado_id', OLD.alerta_lavado_id, 'huella_contraparte', sha256(COALESCE(OLD.contraparte_id, '')), 'senal_id', OLD.senal_id, 'transaccion_id', OLD.transaccion_id, 'fecha', OLD.fecha, 'monto', OLD.monto, 'estado', OLD.estado, 'fecha_revision', OLD.fecha_revision, 'decision', OLD.decision, 'oficial_id', OLD.oficial_id, 'huella_detalle', sha256(COALESCE(OLD.motivo, '') || '|' || COALESCE(OLD.analisis, ''))) AS ant, json_object('alerta_lavado_id', NEW.alerta_lavado_id, 'huella_contraparte', sha256(COALESCE(NEW.contraparte_id, '')), 'senal_id', NEW.senal_id, 'transaccion_id', NEW.transaccion_id, 'fecha', NEW.fecha, 'monto', NEW.monto, 'estado', NEW.estado, 'fecha_revision', NEW.fecha_revision, 'decision', NEW.decision, 'oficial_id', NEW.oficial_id, 'huella_detalle', sha256(COALESCE(NEW.motivo, '') || '|' || COALESCE(NEW.analisis, ''))) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_alerta_lavado__aud_delete AFTER DELETE ON pla_alerta_lavado
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_alerta_lavado', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_alerta_lavado|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.alerta_lavado_id AS TEXT) AS rid,
               json_object('alerta_lavado_id', OLD.alerta_lavado_id, 'huella_contraparte', sha256(COALESCE(OLD.contraparte_id, '')), 'senal_id', OLD.senal_id, 'transaccion_id', OLD.transaccion_id, 'fecha', OLD.fecha, 'monto', OLD.monto, 'estado', OLD.estado, 'fecha_revision', OLD.fecha_revision, 'decision', OLD.decision, 'oficial_id', OLD.oficial_id, 'huella_detalle', sha256(COALESCE(OLD.motivo, '') || '|' || COALESCE(OLD.analisis, ''))) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_reporte_ros__aud_insert AFTER INSERT ON pla_reporte_ros
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_reporte_ros', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_reporte_ros|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.ros_id AS TEXT) AS rid,
               NULL AS ant, json_object('ros_id', NEW.ros_id, 'alerta_lavado_id', NEW.alerta_lavado_id, 'fecha_conocimiento', NEW.fecha_conocimiento, 'fecha_envio', NEW.fecha_envio, 'tiene_numero_uafe', CASE WHEN NEW.numero_uafe IS NOT NULL THEN 1 ELSE 0 END, 'oficial_id', NEW.oficial_id, 'sesion_comite_id', NEW.sesion_comite_id, 'reporte_emitido_id', NEW.reporte_emitido_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_reporte_ros__aud_update AFTER UPDATE ON pla_reporte_ros
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_reporte_ros', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_reporte_ros|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.ros_id AS TEXT) AS rid,
               json_object('ros_id', OLD.ros_id, 'alerta_lavado_id', OLD.alerta_lavado_id, 'fecha_conocimiento', OLD.fecha_conocimiento, 'fecha_envio', OLD.fecha_envio, 'tiene_numero_uafe', CASE WHEN OLD.numero_uafe IS NOT NULL THEN 1 ELSE 0 END, 'oficial_id', OLD.oficial_id, 'sesion_comite_id', OLD.sesion_comite_id, 'reporte_emitido_id', OLD.reporte_emitido_id) AS ant, json_object('ros_id', NEW.ros_id, 'alerta_lavado_id', NEW.alerta_lavado_id, 'fecha_conocimiento', NEW.fecha_conocimiento, 'fecha_envio', NEW.fecha_envio, 'tiene_numero_uafe', CASE WHEN NEW.numero_uafe IS NOT NULL THEN 1 ELSE 0 END, 'oficial_id', NEW.oficial_id, 'sesion_comite_id', NEW.sesion_comite_id, 'reporte_emitido_id', NEW.reporte_emitido_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_reporte_ros__aud_delete AFTER DELETE ON pla_reporte_ros
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_reporte_ros', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_reporte_ros|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.ros_id AS TEXT) AS rid,
               json_object('ros_id', OLD.ros_id, 'alerta_lavado_id', OLD.alerta_lavado_id, 'fecha_conocimiento', OLD.fecha_conocimiento, 'fecha_envio', OLD.fecha_envio, 'tiene_numero_uafe', CASE WHEN OLD.numero_uafe IS NOT NULL THEN 1 ELSE 0 END, 'oficial_id', OLD.oficial_id, 'sesion_comite_id', OLD.sesion_comite_id, 'reporte_emitido_id', OLD.reporte_emitido_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_oficial_cumplimiento__aud_insert AFTER INSERT ON pla_oficial_cumplimiento
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_oficial_cumplimiento', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_oficial_cumplimiento|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.oficial_id AS TEXT) AS rid,
               NULL AS ant, json_object('oficial_id', NEW.oficial_id, 'contraparte_id', NEW.contraparte_id, 'modalidad', NEW.modalidad, 'calidad', NEW.calidad, 'resolucion_designacion_id', NEW.resolucion_designacion_id, 'numero_calificacion_seps', NEW.numero_calificacion_seps, 'fecha_calificacion', NEW.fecha_calificacion, 'vigencia_hasta', NEW.vigencia_hasta, 'codigo_uafe', NEW.codigo_uafe, 'horas_capacitacion_pla', NEW.horas_capacitacion_pla, 'fecha_verificacion_impedimentos', NEW.fecha_verificacion_impedimentos, 'fecha_separacion', NEW.fecha_separacion, 'archivo_informe_fin_id', NEW.archivo_informe_fin_id, 'fecha_aviso_salida_seps', NEW.fecha_aviso_salida_seps, 'archivo_aviso_salida_seps_id', NEW.archivo_aviso_salida_seps_id, 'fecha_aviso_salida_uafe', NEW.fecha_aviso_salida_uafe, 'archivo_aviso_salida_uafe_id', NEW.archivo_aviso_salida_uafe_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_oficial_cumplimiento__aud_update AFTER UPDATE ON pla_oficial_cumplimiento
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_oficial_cumplimiento', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_oficial_cumplimiento|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.oficial_id AS TEXT) AS rid,
               json_object('oficial_id', OLD.oficial_id, 'contraparte_id', OLD.contraparte_id, 'modalidad', OLD.modalidad, 'calidad', OLD.calidad, 'resolucion_designacion_id', OLD.resolucion_designacion_id, 'numero_calificacion_seps', OLD.numero_calificacion_seps, 'fecha_calificacion', OLD.fecha_calificacion, 'vigencia_hasta', OLD.vigencia_hasta, 'codigo_uafe', OLD.codigo_uafe, 'horas_capacitacion_pla', OLD.horas_capacitacion_pla, 'fecha_verificacion_impedimentos', OLD.fecha_verificacion_impedimentos, 'fecha_separacion', OLD.fecha_separacion, 'archivo_informe_fin_id', OLD.archivo_informe_fin_id, 'fecha_aviso_salida_seps', OLD.fecha_aviso_salida_seps, 'archivo_aviso_salida_seps_id', OLD.archivo_aviso_salida_seps_id, 'fecha_aviso_salida_uafe', OLD.fecha_aviso_salida_uafe, 'archivo_aviso_salida_uafe_id', OLD.archivo_aviso_salida_uafe_id) AS ant, json_object('oficial_id', NEW.oficial_id, 'contraparte_id', NEW.contraparte_id, 'modalidad', NEW.modalidad, 'calidad', NEW.calidad, 'resolucion_designacion_id', NEW.resolucion_designacion_id, 'numero_calificacion_seps', NEW.numero_calificacion_seps, 'fecha_calificacion', NEW.fecha_calificacion, 'vigencia_hasta', NEW.vigencia_hasta, 'codigo_uafe', NEW.codigo_uafe, 'horas_capacitacion_pla', NEW.horas_capacitacion_pla, 'fecha_verificacion_impedimentos', NEW.fecha_verificacion_impedimentos, 'fecha_separacion', NEW.fecha_separacion, 'archivo_informe_fin_id', NEW.archivo_informe_fin_id, 'fecha_aviso_salida_seps', NEW.fecha_aviso_salida_seps, 'archivo_aviso_salida_seps_id', NEW.archivo_aviso_salida_seps_id, 'fecha_aviso_salida_uafe', NEW.fecha_aviso_salida_uafe, 'archivo_aviso_salida_uafe_id', NEW.archivo_aviso_salida_uafe_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_oficial_cumplimiento__aud_delete AFTER DELETE ON pla_oficial_cumplimiento
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_oficial_cumplimiento', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_oficial_cumplimiento|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.oficial_id AS TEXT) AS rid,
               json_object('oficial_id', OLD.oficial_id, 'contraparte_id', OLD.contraparte_id, 'modalidad', OLD.modalidad, 'calidad', OLD.calidad, 'resolucion_designacion_id', OLD.resolucion_designacion_id, 'numero_calificacion_seps', OLD.numero_calificacion_seps, 'fecha_calificacion', OLD.fecha_calificacion, 'vigencia_hasta', OLD.vigencia_hasta, 'codigo_uafe', OLD.codigo_uafe, 'horas_capacitacion_pla', OLD.horas_capacitacion_pla, 'fecha_verificacion_impedimentos', OLD.fecha_verificacion_impedimentos, 'fecha_separacion', OLD.fecha_separacion, 'archivo_informe_fin_id', OLD.archivo_informe_fin_id, 'fecha_aviso_salida_seps', OLD.fecha_aviso_salida_seps, 'archivo_aviso_salida_seps_id', OLD.archivo_aviso_salida_seps_id, 'fecha_aviso_salida_uafe', OLD.fecha_aviso_salida_uafe, 'archivo_aviso_salida_uafe_id', OLD.archivo_aviso_salida_uafe_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_plan_anual_pla__aud_insert AFTER INSERT ON pla_plan_anual_pla
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_plan_anual_pla', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_plan_anual_pla|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.plan_pla_id AS TEXT) AS rid,
               NULL AS ant, json_object('plan_pla_id', NEW.plan_pla_id, 'anio', NEW.anio, 'oficial_id', NEW.oficial_id, 'resolucion_aprobacion_id', NEW.resolucion_aprobacion_id, 'archivo_informe_anual_id', NEW.archivo_informe_anual_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_plan_anual_pla__aud_update AFTER UPDATE ON pla_plan_anual_pla
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_plan_anual_pla', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_plan_anual_pla|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.plan_pla_id AS TEXT) AS rid,
               json_object('plan_pla_id', OLD.plan_pla_id, 'anio', OLD.anio, 'oficial_id', OLD.oficial_id, 'resolucion_aprobacion_id', OLD.resolucion_aprobacion_id, 'archivo_informe_anual_id', OLD.archivo_informe_anual_id) AS ant, json_object('plan_pla_id', NEW.plan_pla_id, 'anio', NEW.anio, 'oficial_id', NEW.oficial_id, 'resolucion_aprobacion_id', NEW.resolucion_aprobacion_id, 'archivo_informe_anual_id', NEW.archivo_informe_anual_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_plan_anual_pla__aud_delete AFTER DELETE ON pla_plan_anual_pla
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_plan_anual_pla', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_plan_anual_pla|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.plan_pla_id AS TEXT) AS rid,
               json_object('plan_pla_id', OLD.plan_pla_id, 'anio', OLD.anio, 'oficial_id', OLD.oficial_id, 'resolucion_aprobacion_id', OLD.resolucion_aprobacion_id, 'archivo_informe_anual_id', OLD.archivo_informe_anual_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_capacitacion_pla__aud_insert AFTER INSERT ON pla_capacitacion_pla
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_capacitacion_pla', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_capacitacion_pla|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.capacitacion_id AS TEXT) AS rid,
               NULL AS ant, json_object('capacitacion_id', NEW.capacitacion_id, 'plan_pla_id', NEW.plan_pla_id, 'tema', NEW.tema, 'fecha', NEW.fecha, 'horas', NEW.horas) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_capacitacion_pla__aud_update AFTER UPDATE ON pla_capacitacion_pla
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_capacitacion_pla', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_capacitacion_pla|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.capacitacion_id AS TEXT) AS rid,
               json_object('capacitacion_id', OLD.capacitacion_id, 'plan_pla_id', OLD.plan_pla_id, 'tema', OLD.tema, 'fecha', OLD.fecha, 'horas', OLD.horas) AS ant, json_object('capacitacion_id', NEW.capacitacion_id, 'plan_pla_id', NEW.plan_pla_id, 'tema', NEW.tema, 'fecha', NEW.fecha, 'horas', NEW.horas) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_capacitacion_pla__aud_delete AFTER DELETE ON pla_capacitacion_pla
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_capacitacion_pla', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_capacitacion_pla|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.capacitacion_id AS TEXT) AS rid,
               json_object('capacitacion_id', OLD.capacitacion_id, 'plan_pla_id', OLD.plan_pla_id, 'tema', OLD.tema, 'fecha', OLD.fecha, 'horas', OLD.horas) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_asistencia_capacitacion__aud_insert AFTER INSERT ON pla_asistencia_capacitacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_asistencia_capacitacion', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_asistencia_capacitacion|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.capacitacion_id || '|' || NEW.contraparte_id AS TEXT) AS rid,
               NULL AS ant, json_object('capacitacion_id', NEW.capacitacion_id, 'contraparte_id', NEW.contraparte_id, 'aprobada', NEW.aprobada) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_asistencia_capacitacion__aud_update AFTER UPDATE ON pla_asistencia_capacitacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_asistencia_capacitacion', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_asistencia_capacitacion|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.capacitacion_id || '|' || NEW.contraparte_id AS TEXT) AS rid,
               json_object('capacitacion_id', OLD.capacitacion_id, 'contraparte_id', OLD.contraparte_id, 'aprobada', OLD.aprobada) AS ant, json_object('capacitacion_id', NEW.capacitacion_id, 'contraparte_id', NEW.contraparte_id, 'aprobada', NEW.aprobada) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_asistencia_capacitacion__aud_delete AFTER DELETE ON pla_asistencia_capacitacion
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_asistencia_capacitacion', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_asistencia_capacitacion|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.capacitacion_id || '|' || OLD.contraparte_id AS TEXT) AS rid,
               json_object('capacitacion_id', OLD.capacitacion_id, 'contraparte_id', OLD.contraparte_id, 'aprobada', OLD.aprobada) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_manual_interno__aud_insert AFTER INSERT ON pla_manual_interno
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_manual_interno', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_manual_interno|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.manual_id AS TEXT) AS rid,
               NULL AS ant, json_object('manual_id', NEW.manual_id, 'tipo', NEW.tipo) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_manual_interno__aud_update AFTER UPDATE ON pla_manual_interno
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_manual_interno', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_manual_interno|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.manual_id AS TEXT) AS rid,
               json_object('manual_id', OLD.manual_id, 'tipo', OLD.tipo) AS ant, json_object('manual_id', NEW.manual_id, 'tipo', NEW.tipo) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_manual_interno__aud_delete AFTER DELETE ON pla_manual_interno
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_manual_interno', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_manual_interno|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.manual_id AS TEXT) AS rid,
               json_object('manual_id', OLD.manual_id, 'tipo', OLD.tipo) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_version_manual__aud_insert AFTER INSERT ON pla_version_manual
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_version_manual', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_version_manual|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.version_manual_id AS TEXT) AS rid,
               NULL AS ant, json_object('version_manual_id', NEW.version_manual_id, 'manual_id', NEW.manual_id, 'version', NEW.version, 'resolucion_aprobacion_id', NEW.resolucion_aprobacion_id, 'vigente_desde', NEW.vigente_desde, 'fecha_ultima_revision', NEW.fecha_ultima_revision, 'fecha_envio_seps', NEW.fecha_envio_seps, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_version_manual__aud_update AFTER UPDATE ON pla_version_manual
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_version_manual', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_version_manual|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.version_manual_id AS TEXT) AS rid,
               json_object('version_manual_id', OLD.version_manual_id, 'manual_id', OLD.manual_id, 'version', OLD.version, 'resolucion_aprobacion_id', OLD.resolucion_aprobacion_id, 'vigente_desde', OLD.vigente_desde, 'fecha_ultima_revision', OLD.fecha_ultima_revision, 'fecha_envio_seps', OLD.fecha_envio_seps, 'archivo_id', OLD.archivo_id) AS ant, json_object('version_manual_id', NEW.version_manual_id, 'manual_id', NEW.manual_id, 'version', NEW.version, 'resolucion_aprobacion_id', NEW.resolucion_aprobacion_id, 'vigente_desde', NEW.vigente_desde, 'fecha_ultima_revision', NEW.fecha_ultima_revision, 'fecha_envio_seps', NEW.fecha_envio_seps, 'archivo_id', NEW.archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_pla_version_manual__aud_delete AFTER DELETE ON pla_version_manual
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'pla_version_manual', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|pla_version_manual|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.version_manual_id AS TEXT) AS rid,
               json_object('version_manual_id', OLD.version_manual_id, 'manual_id', OLD.manual_id, 'version', OLD.version, 'resolucion_aprobacion_id', OLD.resolucion_aprobacion_id, 'vigente_desde', OLD.vigente_desde, 'fecha_ultima_revision', OLD.fecha_ultima_revision, 'fecha_envio_seps', OLD.fecha_envio_seps, 'archivo_id', OLD.archivo_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rep_estructura_reporte__aud_insert AFTER INSERT ON rep_estructura_reporte
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rep_estructura_reporte', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rep_estructura_reporte|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.estructura_id AS TEXT) AS rid,
               NULL AS ant, json_object('estructura_id', NEW.estructura_id, 'ente_id', NEW.ente_id, 'codigo', NEW.codigo, 'version_manual', NEW.version_manual, 'formato', NEW.formato, 'patron_nombre', NEW.patron_nombre, 'aplicabilidad', NEW.aplicabilidad, 'requiere_estructura_id', NEW.requiere_estructura_id, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rep_estructura_reporte__aud_update AFTER UPDATE ON rep_estructura_reporte
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rep_estructura_reporte', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rep_estructura_reporte|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.estructura_id AS TEXT) AS rid,
               json_object('estructura_id', OLD.estructura_id, 'ente_id', OLD.ente_id, 'codigo', OLD.codigo, 'version_manual', OLD.version_manual, 'formato', OLD.formato, 'patron_nombre', OLD.patron_nombre, 'aplicabilidad', OLD.aplicabilidad, 'requiere_estructura_id', OLD.requiere_estructura_id, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta) AS ant, json_object('estructura_id', NEW.estructura_id, 'ente_id', NEW.ente_id, 'codigo', NEW.codigo, 'version_manual', NEW.version_manual, 'formato', NEW.formato, 'patron_nombre', NEW.patron_nombre, 'aplicabilidad', NEW.aplicabilidad, 'requiere_estructura_id', NEW.requiere_estructura_id, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rep_estructura_reporte__aud_delete AFTER DELETE ON rep_estructura_reporte
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rep_estructura_reporte', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rep_estructura_reporte|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.estructura_id AS TEXT) AS rid,
               json_object('estructura_id', OLD.estructura_id, 'ente_id', OLD.ente_id, 'codigo', OLD.codigo, 'version_manual', OLD.version_manual, 'formato', OLD.formato, 'patron_nombre', OLD.patron_nombre, 'aplicabilidad', OLD.aplicabilidad, 'requiere_estructura_id', OLD.requiere_estructura_id, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rep_campo_estructura__aud_insert AFTER INSERT ON rep_campo_estructura
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rep_campo_estructura', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rep_campo_estructura|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.campo_id AS TEXT) AS rid,
               NULL AS ant, json_object('campo_id', NEW.campo_id, 'estructura_id', NEW.estructura_id, 'orden', NEW.orden, 'nombre', NEW.nombre, 'dominio', NEW.dominio, 'longitud', NEW.longitud, 'obligatorio', NEW.obligatorio, 'origen', NEW.origen, 'catalogo_id', NEW.catalogo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rep_campo_estructura__aud_update AFTER UPDATE ON rep_campo_estructura
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rep_campo_estructura', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rep_campo_estructura|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.campo_id AS TEXT) AS rid,
               json_object('campo_id', OLD.campo_id, 'estructura_id', OLD.estructura_id, 'orden', OLD.orden, 'nombre', OLD.nombre, 'dominio', OLD.dominio, 'longitud', OLD.longitud, 'obligatorio', OLD.obligatorio, 'origen', OLD.origen, 'catalogo_id', OLD.catalogo_id) AS ant, json_object('campo_id', NEW.campo_id, 'estructura_id', NEW.estructura_id, 'orden', NEW.orden, 'nombre', NEW.nombre, 'dominio', NEW.dominio, 'longitud', NEW.longitud, 'obligatorio', NEW.obligatorio, 'origen', NEW.origen, 'catalogo_id', NEW.catalogo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rep_campo_estructura__aud_delete AFTER DELETE ON rep_campo_estructura
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rep_campo_estructura', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rep_campo_estructura|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.campo_id AS TEXT) AS rid,
               json_object('campo_id', OLD.campo_id, 'estructura_id', OLD.estructura_id, 'orden', OLD.orden, 'nombre', OLD.nombre, 'dominio', OLD.dominio, 'longitud', OLD.longitud, 'obligatorio', OLD.obligatorio, 'origen', OLD.origen, 'catalogo_id', OLD.catalogo_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rep_regla_cuadre__aud_insert AFTER INSERT ON rep_regla_cuadre
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rep_regla_cuadre', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rep_regla_cuadre|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.regla_cuadre_id AS TEXT) AS rid,
               NULL AS ant, json_object('regla_cuadre_id', NEW.regla_cuadre_id, 'estructura_id', NEW.estructura_id, 'descripcion', NEW.descripcion, 'cuenta_contable_id', NEW.cuenta_contable_id, 'filtro', NEW.filtro, 'tolerancia', NEW.tolerancia) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rep_regla_cuadre__aud_update AFTER UPDATE ON rep_regla_cuadre
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rep_regla_cuadre', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rep_regla_cuadre|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.regla_cuadre_id AS TEXT) AS rid,
               json_object('regla_cuadre_id', OLD.regla_cuadre_id, 'estructura_id', OLD.estructura_id, 'descripcion', OLD.descripcion, 'cuenta_contable_id', OLD.cuenta_contable_id, 'filtro', OLD.filtro, 'tolerancia', OLD.tolerancia) AS ant, json_object('regla_cuadre_id', NEW.regla_cuadre_id, 'estructura_id', NEW.estructura_id, 'descripcion', NEW.descripcion, 'cuenta_contable_id', NEW.cuenta_contable_id, 'filtro', NEW.filtro, 'tolerancia', NEW.tolerancia) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rep_regla_cuadre__aud_delete AFTER DELETE ON rep_regla_cuadre
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rep_regla_cuadre', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rep_regla_cuadre|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.regla_cuadre_id AS TEXT) AS rid,
               json_object('regla_cuadre_id', OLD.regla_cuadre_id, 'estructura_id', OLD.estructura_id, 'descripcion', OLD.descripcion, 'cuenta_contable_id', OLD.cuenta_contable_id, 'filtro', OLD.filtro, 'tolerancia', OLD.tolerancia) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rep_obligacion_reporte__aud_insert AFTER INSERT ON rep_obligacion_reporte
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rep_obligacion_reporte', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rep_obligacion_reporte|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.obligacion_id AS TEXT) AS rid,
               NULL AS ant, json_object('obligacion_id', NEW.obligacion_id, 'ente_id', NEW.ente_id, 'norma_id', NEW.norma_id, 'estructura_id', NEW.estructura_id, 'codigo', NEW.codigo, 'periodicidad', NEW.periodicidad, 'dia_limite', NEW.dia_limite, 'plazo_dias_evento', NEW.plazo_dias_evento, 'formato', NEW.formato) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rep_obligacion_reporte__aud_update AFTER UPDATE ON rep_obligacion_reporte
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rep_obligacion_reporte', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rep_obligacion_reporte|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.obligacion_id AS TEXT) AS rid,
               json_object('obligacion_id', OLD.obligacion_id, 'ente_id', OLD.ente_id, 'norma_id', OLD.norma_id, 'estructura_id', OLD.estructura_id, 'codigo', OLD.codigo, 'periodicidad', OLD.periodicidad, 'dia_limite', OLD.dia_limite, 'plazo_dias_evento', OLD.plazo_dias_evento, 'formato', OLD.formato) AS ant, json_object('obligacion_id', NEW.obligacion_id, 'ente_id', NEW.ente_id, 'norma_id', NEW.norma_id, 'estructura_id', NEW.estructura_id, 'codigo', NEW.codigo, 'periodicidad', NEW.periodicidad, 'dia_limite', NEW.dia_limite, 'plazo_dias_evento', NEW.plazo_dias_evento, 'formato', NEW.formato) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rep_obligacion_reporte__aud_delete AFTER DELETE ON rep_obligacion_reporte
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rep_obligacion_reporte', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rep_obligacion_reporte|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.obligacion_id AS TEXT) AS rid,
               json_object('obligacion_id', OLD.obligacion_id, 'ente_id', OLD.ente_id, 'norma_id', OLD.norma_id, 'estructura_id', OLD.estructura_id, 'codigo', OLD.codigo, 'periodicidad', OLD.periodicidad, 'dia_limite', OLD.dia_limite, 'plazo_dias_evento', OLD.plazo_dias_evento, 'formato', OLD.formato) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rep_reporte_emitido__aud_insert AFTER INSERT ON rep_reporte_emitido
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rep_reporte_emitido', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rep_reporte_emitido|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.reporte_emitido_id AS TEXT) AS rid,
               NULL AS ant, json_object('reporte_emitido_id', NEW.reporte_emitido_id, 'clase', NEW.clase, 'tipo', NEW.tipo, 'estructura_id', NEW.estructura_id, 'tipo_estado', NEW.tipo_estado, 'obligacion_id', NEW.obligacion_id, 'periodo_contable_id', NEW.periodo_contable_id, 'fecha_corte', NEW.fecha_corte, 'version', NEW.version, 'reemplaza_emision_id', NEW.reemplaza_emision_id, 'generado', NEW.generado, 'elaborado_por', NEW.elaborado_por, 'registros', NEW.registros, 'es_carga_inicial', NEW.es_carga_inicial, 'archivo_id', NEW.archivo_id, 'firmado_contador', NEW.firmado_contador, 'firmado_representante', NEW.firmado_representante, 'sesion_id', NEW.sesion_id, 'estado', NEW.estado, 'enviado', NEW.enviado, 'acuse_recibo', NEW.acuse_recibo, 'acuse_archivo_id', NEW.acuse_archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rep_reporte_emitido__aud_update AFTER UPDATE ON rep_reporte_emitido
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rep_reporte_emitido', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rep_reporte_emitido|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.reporte_emitido_id AS TEXT) AS rid,
               json_object('reporte_emitido_id', OLD.reporte_emitido_id, 'clase', OLD.clase, 'tipo', OLD.tipo, 'estructura_id', OLD.estructura_id, 'tipo_estado', OLD.tipo_estado, 'obligacion_id', OLD.obligacion_id, 'periodo_contable_id', OLD.periodo_contable_id, 'fecha_corte', OLD.fecha_corte, 'version', OLD.version, 'reemplaza_emision_id', OLD.reemplaza_emision_id, 'generado', OLD.generado, 'elaborado_por', OLD.elaborado_por, 'registros', OLD.registros, 'es_carga_inicial', OLD.es_carga_inicial, 'archivo_id', OLD.archivo_id, 'firmado_contador', OLD.firmado_contador, 'firmado_representante', OLD.firmado_representante, 'sesion_id', OLD.sesion_id, 'estado', OLD.estado, 'enviado', OLD.enviado, 'acuse_recibo', OLD.acuse_recibo, 'acuse_archivo_id', OLD.acuse_archivo_id) AS ant, json_object('reporte_emitido_id', NEW.reporte_emitido_id, 'clase', NEW.clase, 'tipo', NEW.tipo, 'estructura_id', NEW.estructura_id, 'tipo_estado', NEW.tipo_estado, 'obligacion_id', NEW.obligacion_id, 'periodo_contable_id', NEW.periodo_contable_id, 'fecha_corte', NEW.fecha_corte, 'version', NEW.version, 'reemplaza_emision_id', NEW.reemplaza_emision_id, 'generado', NEW.generado, 'elaborado_por', NEW.elaborado_por, 'registros', NEW.registros, 'es_carga_inicial', NEW.es_carga_inicial, 'archivo_id', NEW.archivo_id, 'firmado_contador', NEW.firmado_contador, 'firmado_representante', NEW.firmado_representante, 'sesion_id', NEW.sesion_id, 'estado', NEW.estado, 'enviado', NEW.enviado, 'acuse_recibo', NEW.acuse_recibo, 'acuse_archivo_id', NEW.acuse_archivo_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rep_reporte_emitido__aud_delete AFTER DELETE ON rep_reporte_emitido
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rep_reporte_emitido', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rep_reporte_emitido|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.reporte_emitido_id AS TEXT) AS rid,
               json_object('reporte_emitido_id', OLD.reporte_emitido_id, 'clase', OLD.clase, 'tipo', OLD.tipo, 'estructura_id', OLD.estructura_id, 'tipo_estado', OLD.tipo_estado, 'obligacion_id', OLD.obligacion_id, 'periodo_contable_id', OLD.periodo_contable_id, 'fecha_corte', OLD.fecha_corte, 'version', OLD.version, 'reemplaza_emision_id', OLD.reemplaza_emision_id, 'generado', OLD.generado, 'elaborado_por', OLD.elaborado_por, 'registros', OLD.registros, 'es_carga_inicial', OLD.es_carga_inicial, 'archivo_id', OLD.archivo_id, 'firmado_contador', OLD.firmado_contador, 'firmado_representante', OLD.firmado_representante, 'sesion_id', OLD.sesion_id, 'estado', OLD.estado, 'enviado', OLD.enviado, 'acuse_recibo', OLD.acuse_recibo, 'acuse_archivo_id', OLD.acuse_archivo_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rep_reporte_emitido_linea__aud_insert AFTER INSERT ON rep_reporte_emitido_linea
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rep_reporte_emitido_linea', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rep_reporte_emitido_linea|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.reporte_emitido_id || '|' || NEW.linea AS TEXT) AS rid,
               NULL AS ant, json_object('reporte_emitido_id', NEW.reporte_emitido_id, 'linea', NEW.linea, 'tipo', NEW.tipo, 'cuenta_contable_id', NEW.cuenta_contable_id, 'indicador_id', NEW.indicador_id, 'regla_cuadre_id', NEW.regla_cuadre_id, 'transaccion_id', NEW.transaccion_id, 'socio_id', NEW.socio_id, 'valor', NEW.valor, 'numerador', NEW.numerador, 'denominador', NEW.denominador, 'tasa', NEW.tasa, 'valor_contable', NEW.valor_contable, 'diferencia', NEW.diferencia, 'umbral_aplicado', NEW.umbral_aplicado, 'resultado', NEW.resultado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rep_reporte_emitido_linea__aud_update AFTER UPDATE ON rep_reporte_emitido_linea
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rep_reporte_emitido_linea', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rep_reporte_emitido_linea|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.reporte_emitido_id || '|' || NEW.linea AS TEXT) AS rid,
               json_object('reporte_emitido_id', OLD.reporte_emitido_id, 'linea', OLD.linea, 'tipo', OLD.tipo, 'cuenta_contable_id', OLD.cuenta_contable_id, 'indicador_id', OLD.indicador_id, 'regla_cuadre_id', OLD.regla_cuadre_id, 'transaccion_id', OLD.transaccion_id, 'socio_id', OLD.socio_id, 'valor', OLD.valor, 'numerador', OLD.numerador, 'denominador', OLD.denominador, 'tasa', OLD.tasa, 'valor_contable', OLD.valor_contable, 'diferencia', OLD.diferencia, 'umbral_aplicado', OLD.umbral_aplicado, 'resultado', OLD.resultado) AS ant, json_object('reporte_emitido_id', NEW.reporte_emitido_id, 'linea', NEW.linea, 'tipo', NEW.tipo, 'cuenta_contable_id', NEW.cuenta_contable_id, 'indicador_id', NEW.indicador_id, 'regla_cuadre_id', NEW.regla_cuadre_id, 'transaccion_id', NEW.transaccion_id, 'socio_id', NEW.socio_id, 'valor', NEW.valor, 'numerador', NEW.numerador, 'denominador', NEW.denominador, 'tasa', NEW.tasa, 'valor_contable', NEW.valor_contable, 'diferencia', NEW.diferencia, 'umbral_aplicado', NEW.umbral_aplicado, 'resultado', NEW.resultado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rep_reporte_emitido_linea__aud_delete AFTER DELETE ON rep_reporte_emitido_linea
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rep_reporte_emitido_linea', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rep_reporte_emitido_linea|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.reporte_emitido_id || '|' || OLD.linea AS TEXT) AS rid,
               json_object('reporte_emitido_id', OLD.reporte_emitido_id, 'linea', OLD.linea, 'tipo', OLD.tipo, 'cuenta_contable_id', OLD.cuenta_contable_id, 'indicador_id', OLD.indicador_id, 'regla_cuadre_id', OLD.regla_cuadre_id, 'transaccion_id', OLD.transaccion_id, 'socio_id', OLD.socio_id, 'valor', OLD.valor, 'numerador', OLD.numerador, 'denominador', OLD.denominador, 'tasa', OLD.tasa, 'valor_contable', OLD.valor_contable, 'diferencia', OLD.diferencia, 'umbral_aplicado', OLD.umbral_aplicado, 'resultado', OLD.resultado) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rep_indicador__aud_insert AFTER INSERT ON rep_indicador
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rep_indicador', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rep_indicador|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.indicador_id AS TEXT) AS rid,
               NULL AS ant, json_object('indicador_id', NEW.indicador_id, 'codigo', NEW.codigo, 'formula', NEW.formula, 'umbral_alerta', NEW.umbral_alerta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rep_indicador__aud_update AFTER UPDATE ON rep_indicador
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rep_indicador', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rep_indicador|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.indicador_id AS TEXT) AS rid,
               json_object('indicador_id', OLD.indicador_id, 'codigo', OLD.codigo, 'formula', OLD.formula, 'umbral_alerta', OLD.umbral_alerta) AS ant, json_object('indicador_id', NEW.indicador_id, 'codigo', NEW.codigo, 'formula', NEW.formula, 'umbral_alerta', NEW.umbral_alerta) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_rep_indicador__aud_delete AFTER DELETE ON rep_indicador
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'rep_indicador', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|rep_indicador|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.indicador_id AS TEXT) AS rid,
               json_object('indicador_id', OLD.indicador_id, 'codigo', OLD.codigo, 'formula', OLD.formula, 'umbral_alerta', OLD.umbral_alerta) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_ejecucion_proceso__aud_insert AFTER INSERT ON aud_ejecucion_proceso
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_ejecucion_proceso', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_ejecucion_proceso|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.ejecucion_id AS TEXT) AS rid,
               NULL AS ant, json_object('ejecucion_id', NEW.ejecucion_id, 'proceso_codigo', NEW.proceso_codigo, 'fecha_negocio', NEW.fecha_negocio, 'usuario_sistema_id', NEW.usuario_sistema_id, 'estado', NEW.estado, 'reintentos', NEW.reintentos, 'respaldo_verificado', NEW.respaldo_verificado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_ejecucion_proceso__aud_update AFTER UPDATE ON aud_ejecucion_proceso
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_ejecucion_proceso', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_ejecucion_proceso|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.ejecucion_id AS TEXT) AS rid,
               json_object('ejecucion_id', OLD.ejecucion_id, 'proceso_codigo', OLD.proceso_codigo, 'fecha_negocio', OLD.fecha_negocio, 'usuario_sistema_id', OLD.usuario_sistema_id, 'estado', OLD.estado, 'reintentos', OLD.reintentos, 'respaldo_verificado', OLD.respaldo_verificado) AS ant, json_object('ejecucion_id', NEW.ejecucion_id, 'proceso_codigo', NEW.proceso_codigo, 'fecha_negocio', NEW.fecha_negocio, 'usuario_sistema_id', NEW.usuario_sistema_id, 'estado', NEW.estado, 'reintentos', NEW.reintentos, 'respaldo_verificado', NEW.respaldo_verificado) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_feriado__aud_insert AFTER INSERT ON reg_feriado
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_feriado', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_feriado|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, NEW.feriado_id AS rid,
               NULL AS ant, json_object('feriado_id', NEW.feriado_id, 'fecha', NEW.fecha, 'nombre', NEW.nombre, 'ambito', NEW.ambito, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'norma_id', NEW.norma_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_feriado__aud_update AFTER UPDATE ON reg_feriado
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_feriado', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_feriado|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, NEW.feriado_id AS rid,
               json_object('feriado_id', OLD.feriado_id, 'fecha', OLD.fecha, 'nombre', OLD.nombre, 'ambito', OLD.ambito, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'norma_id', OLD.norma_id) AS ant, json_object('feriado_id', NEW.feriado_id, 'fecha', NEW.fecha, 'nombre', NEW.nombre, 'ambito', NEW.ambito, 'vigente_desde', NEW.vigente_desde, 'vigente_hasta', NEW.vigente_hasta, 'norma_id', NEW.norma_id) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_feriado__aud_delete AFTER DELETE ON reg_feriado
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_feriado', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_feriado|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, OLD.feriado_id AS rid,
               json_object('feriado_id', OLD.feriado_id, 'fecha', OLD.fecha, 'nombre', OLD.nombre, 'ambito', OLD.ambito, 'vigente_desde', OLD.vigente_desde, 'vigente_hasta', OLD.vigente_hasta, 'norma_id', OLD.norma_id) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_suplencia_rol__aud_insert AFTER INSERT ON aud_suplencia_rol
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_suplencia_rol', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_suplencia_rol|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, NEW.suplencia_rol_id AS rid,
               NULL AS ant, json_object('suplencia_rol_id', NEW.suplencia_rol_id, 'usuario_suplente_id', NEW.usuario_suplente_id, 'rol_titular_id', NEW.rol_titular_id, 'rol_suplido_id', NEW.rol_suplido_id, 'resolucion_organo_control_id', NEW.resolucion_organo_control_id, 'desde', NEW.desde, 'hasta', NEW.hasta, 'motivo', NEW.motivo, 'estado', NEW.estado, 'registrado_por', NEW.registrado_por, 'cerrado_por', NEW.cerrado_por, 'fecha_cierre', NEW.fecha_cierre) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_suplencia_rol__aud_update AFTER UPDATE ON aud_suplencia_rol
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_suplencia_rol', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_suplencia_rol|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, NEW.suplencia_rol_id AS rid,
               json_object('suplencia_rol_id', OLD.suplencia_rol_id, 'usuario_suplente_id', OLD.usuario_suplente_id, 'rol_titular_id', OLD.rol_titular_id, 'rol_suplido_id', OLD.rol_suplido_id, 'resolucion_organo_control_id', OLD.resolucion_organo_control_id, 'desde', OLD.desde, 'hasta', OLD.hasta, 'motivo', OLD.motivo, 'estado', OLD.estado, 'registrado_por', OLD.registrado_por, 'cerrado_por', OLD.cerrado_por, 'fecha_cierre', OLD.fecha_cierre) AS ant, json_object('suplencia_rol_id', NEW.suplencia_rol_id, 'usuario_suplente_id', NEW.usuario_suplente_id, 'rol_titular_id', NEW.rol_titular_id, 'rol_suplido_id', NEW.rol_suplido_id, 'resolucion_organo_control_id', NEW.resolucion_organo_control_id, 'desde', NEW.desde, 'hasta', NEW.hasta, 'motivo', NEW.motivo, 'estado', NEW.estado, 'registrado_por', NEW.registrado_por, 'cerrado_por', NEW.cerrado_por, 'fecha_cierre', NEW.fecha_cierre) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_aud_suplencia_rol__aud_delete AFTER DELETE ON aud_suplencia_rol
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'aud_suplencia_rol', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|aud_suplencia_rol|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, OLD.suplencia_rol_id AS rid,
               json_object('suplencia_rol_id', OLD.suplencia_rol_id, 'usuario_suplente_id', OLD.usuario_suplente_id, 'rol_titular_id', OLD.rol_titular_id, 'rol_suplido_id', OLD.rol_suplido_id, 'resolucion_organo_control_id', OLD.resolucion_organo_control_id, 'desde', OLD.desde, 'hasta', OLD.hasta, 'motivo', OLD.motivo, 'estado', OLD.estado, 'registrado_por', OLD.registrado_por, 'cerrado_por', OLD.cerrado_por, 'fecha_cierre', OLD.fecha_cierre) AS ant, NULL AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_fecha_operativa__aud_insert AFTER INSERT ON reg_fecha_operativa
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_fecha_operativa', x.rid, 'INSERT', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_fecha_operativa|' || x.rid || '|INSERT|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.fecha_operativa_id AS TEXT) AS rid,
               NULL AS ant, json_object('fecha_operativa_id', NEW.fecha_operativa_id, 'fecha_negocio', NEW.fecha_negocio, 'estado', NEW.estado, 'abierta_en', NEW.abierta_en, 'cerrada_en', NEW.cerrada_en, 'ejecucion_cierre_id', NEW.ejecucion_cierre_id, 'abierta_por', NEW.abierta_por) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_fecha_operativa__aud_update AFTER UPDATE ON reg_fecha_operativa
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_fecha_operativa', x.rid, 'UPDATE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_fecha_operativa|' || x.rid || '|UPDATE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(NEW.fecha_operativa_id AS TEXT) AS rid,
               json_object('fecha_operativa_id', OLD.fecha_operativa_id, 'fecha_negocio', OLD.fecha_negocio, 'estado', OLD.estado, 'abierta_en', OLD.abierta_en, 'cerrada_en', OLD.cerrada_en, 'ejecucion_cierre_id', OLD.ejecucion_cierre_id, 'abierta_por', OLD.abierta_por) AS ant, json_object('fecha_operativa_id', NEW.fecha_operativa_id, 'fecha_negocio', NEW.fecha_negocio, 'estado', NEW.estado, 'abierta_en', NEW.abierta_en, 'cerrada_en', NEW.cerrada_en, 'ejecucion_cierre_id', NEW.ejecucion_cierre_id, 'abierta_por', NEW.abierta_por) AS nue,
               (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1) AS prev) x;
END;

CREATE TRIGGER trg_reg_fecha_operativa__aud_delete AFTER DELETE ON reg_fecha_operativa
BEGIN
  INSERT INTO aud_bitacora_auditoria (sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, hash_anterior, hash_actual)
  SELECT x.ses, '01920000-0000-7000-8000-0000000000b1', x.t, 'reg_fecha_operativa', x.rid, 'DELETE', x.ant, x.nue, x.prev,
         sha256(COALESCE(x.prev, '') || '|' || x.t || '|reg_fecha_operativa|' || x.rid || '|DELETE|' || COALESCE(x.ant, '') || '|' || COALESCE(x.nue, ''))
  FROM (SELECT ctx_sesion() AS ses, strftime('%Y-%m-%dT%H:%M:%fZ','now') AS t, CAST(OLD.fecha_operativa_id AS TEXT) AS rid,
               json_object('fecha_operativa_id', OLD.fecha_operativa_id, 'fecha_negocio', OLD.fecha_negocio, 'estado', OLD.estado, 'abierta_en', OLD.abierta_en, 'cerrada_en', OLD.cerrada_en, 'ejecucion_cierre_id', OLD.ejecucion_cierre_id, 'abierta_por', OLD.abierta_por) AS ant, NULL AS nue,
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

CREATE TRIGGER trg_cmp_archivo_digital__solo_insercion BEFORE UPDATE OF archivo_id, nombre, tipo_documental, clasificacion, huella, tamano_bytes, registrado_en, registrado_por, politica_retencion_id ON cmp_archivo_digital
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cmp_archivo_digital: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_reg_conflicto_normativo__solo_insercion BEFORE UPDATE OF conflicto_id, norma_a_id, norma_b_id, materia, criterio, norma_prevalece_id, fundamento, fecha_analisis, analizado_por ON reg_conflicto_normativo
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: reg_conflicto_normativo: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_reg_validacion_jerarquica__solo_insercion BEFORE UPDATE OF validacion_id, parametro_inferior_id, parametro_superior_id, sentido, resultado, fecha ON reg_validacion_jerarquica
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: reg_validacion_jerarquica: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_reg_evaluacion_cumplimiento__solo_insercion BEFORE UPDATE OF evaluacion_id, regla_id, transaccion_id, fecha_corte, valor_medido, valor_limite, resultado ON reg_evaluacion_cumplimiento
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: reg_evaluacion_cumplimiento: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_gob_verificacion_requisito__solo_insercion BEFORE UPDATE OF verificacion_id, dignatario_id, requisito_id, fecha, cumple, archivo_id, responsable_id, observacion ON gob_verificacion_requisito
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: gob_verificacion_requisito: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_gob_sesion__solo_insercion BEFORE UPDATE OF sesion_id, organo_id, clase, modalidad, inicio, socios_habilitados, convocatoria_numero ON gob_sesion
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: gob_sesion: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_gob_resolucion_organo__solo_insercion BEFORE UPDATE OF resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto ON gob_resolucion_organo
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: gob_resolucion_organo: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_per_consentimiento_datos__solo_insercion BEFORE UPDATE OF consentimiento_id, persona_id, finalidad, otorgado, fecha, archivo_id ON per_consentimiento_datos
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: per_consentimiento_datos: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_per_verificacion_vinculo__solo_insercion BEFORE UPDATE OF verificacion_vinculo_id, socio_id, vinculo_id, evidencia, archivo_id, certificado_por, fecha, proxima_revision ON per_verificacion_vinculo
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: per_verificacion_vinculo: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_per_socio_estado_hist__solo_insercion BEFORE UPDATE OF hist_id, socio_id, estado_anterior, estado_nuevo, causa, fecha_solicitud, fecha_efecto, resolucion_id ON per_socio_estado_hist
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: per_socio_estado_hist: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_per_cargo_socio__solo_insercion BEFORE UPDATE OF cargo_socio_id, socio_id, concepto_id, sesion_id, fecha, valor ON per_cargo_socio
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: per_cargo_socio: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_per_liquidacion_haberes__solo_insercion BEFORE UPDATE OF liquidacion_id, socio_id, fecha_perdida_calidad, saldo_ahorro, interes_pendiente, deudas_compensadas, valor_neto, fecha_limite ON per_liquidacion_haberes
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: per_liquidacion_haberes: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_aho_movimiento_ahorro__solo_insercion BEFORE UPDATE OF movimiento_id, transaccion_id, cuenta_ahorro_id, version_producto_id, naturaleza, valor, saldo_resultante, fecha_valor, secuencia_movimiento, revierte_movimiento_id ON aho_movimiento_ahorro
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aho_movimiento_ahorro: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_aho_interes_ahorro_diario__solo_insercion BEFORE UPDATE OF devengo_id, cuenta_ahorro_id, fecha, saldo_base, tasa, base_dias, interes ON aho_interes_ahorro_diario
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aho_interes_ahorro_diario: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_aho_capitalizacion_ahorro__solo_insercion BEFORE UPDATE OF capitalizacion_id, cuenta_ahorro_id, periodo, interes_total, movimiento_id ON aho_capitalizacion_ahorro
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aho_capitalizacion_ahorro: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_solicitud_credito__solo_insercion BEFORE UPDATE OF solicitud_id, socio_id, producto_id, version_manual_id, monto, plazo_meses, destino, capacidad_pago, pct_sobre_activos, socio_es_dignatario ON cre_solicitud_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_solicitud_credito: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_titulo_credito__solo_insercion BEFORE UPDATE OF titulo_id, credito_id, tipo, numero, fecha_suscripcion, archivo_id ON cre_titulo_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_titulo_credito: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_cargo_credito__solo_insercion BEFORE UPDATE OF cargo_id, cuota_id, tipo, base_capital_vencido, valor ON cre_cargo_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_cargo_credito: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_gestion_cobranza__solo_insercion BEFORE UPDATE OF gestion_id, credito_id, etapa, fecha, medio, resultado, compromiso_pago, numero_juicio, gestor_id ON cre_gestion_cobranza
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_gestion_cobranza: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_analisis_credito__solo_insercion BEFORE UPDATE OF analisis_id, solicitud_id, ingresos, gastos, capacidad_pago, cuota_propuesta, ratio_endeudamiento, sobreendeudado, puntaje_caracter, puntaje_capacidad, puntaje_capital, puntaje_colateral, puntaje_condiciones, recomendacion, analista_id ON cre_analisis_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_analisis_credito: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_consulta_buro__solo_insercion BEFORE UPDATE OF consulta_buro_id, analisis_id, buro, fecha, puntaje, deuda_sistema, max_dias_mora, consentimiento_id, archivo_id ON cre_consulta_buro
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_consulta_buro: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_aprobacion_credito__solo_insercion BEFORE UPDATE OF aprobacion_credito_id, solicitud_id, nivel_id, dignatario_id, decision, resolucion_id, fecha, conflicto_interes ON cre_aprobacion_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_aprobacion_credito: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_excepcion_credito__solo_insercion BEFORE UPDATE OF excepcion_id, solicitud_id, politica_exceptuada, justificacion, aprobado_por, resolucion_id ON cre_excepcion_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_excepcion_credito: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_documento_credito__solo_insercion BEFORE UPDATE OF documento_credito_id, expediente_credito_id, requisito_documental_id, tipo, archivo_id, fecha ON cre_documento_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_documento_credito: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_credito_origen__solo_insercion BEFORE UPDATE OF credito_id, credito_anterior_id, saldo_cancelado, fecha ON cre_credito_origen
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_credito_origen: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_desembolso__solo_insercion BEFORE UPDATE OF desembolso_id, credito_id, transaccion_id, cuenta_ahorro_id, valor_bruto, pct_retencion_reserva, valor_retenido_reserva, monto_adicional_novacion, otros_descuentos, valor_neto, fecha ON cre_desembolso
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_desembolso: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_credito_alivio__solo_insercion BEFORE UPDATE OF credito_id, medida_id, periodo_gracia, numero_periodos_gracia, condonacion_interes, condonacion_mora, condonacion_gastos_legales, condonacion_demanda_judicial, resolucion_id, archivo_id ON cre_credito_alivio
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_credito_alivio: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_cancelacion_anticipada__solo_insercion BEFORE UPDATE OF precancelacion_id, credito_id, fecha, capital_pagado, total, recalculo ON cre_cancelacion_anticipada
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_cancelacion_anticipada: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_revision_cartera__solo_insercion BEFORE UPDATE OF revision_cartera_id, periodicidad, fecha_corte, morosidad_ampliada, cobertura_provisiones, conclusiones, revisado_por ON cre_revision_cartera
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_revision_cartera: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_revision_expediente__solo_insercion BEFORE UPDATE OF revision_cartera_id, expediente_credito_id, resultado, observaciones ON cre_revision_expediente
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_revision_expediente: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_dacion_pago__solo_insercion BEFORE UPDATE OF dacion_id, credito_id, bien, fecha_recepcion, valor_avaluo, deuda_extinguida, valor_libros, fecha_limite_tenencia, resolucion_id, asiento_id ON cre_dacion_pago
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_dacion_pago: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_remate_garantia__solo_insercion BEFORE UPDATE OF remate_id, garantia_id, fecha, valor_adjudicado, juicio, asiento_id ON cre_remate_garantia
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_remate_garantia: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_castigo_credito__solo_insercion BEFORE UPDATE OF castigo_id, credito_id, fecha, capital, intereses, resolucion_id, asiento_id ON cre_castigo_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_castigo_credito: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_pago_credito__solo_insercion BEFORE UPDATE OF pago_id, transaccion_id, credito_id, canal_id, valor ON cre_pago_credito
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_pago_credito: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_pago_detalle__solo_insercion BEFORE UPDATE OF pago_detalle_id, pago_id, cuota_id, cargo_id, componente, valor ON cre_pago_detalle
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_pago_detalle: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_pago_fuente__solo_insercion BEFORE UPDATE OF pago_fuente_id, pago_id, tipo_fuente, cuenta_ahorro_id, cuenta_inst_id, referencia, valor ON cre_pago_fuente
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_pago_fuente: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_apo_movimiento_aportacion__solo_insercion BEFORE UPDATE OF movimiento_id, transaccion_id, cuenta_aportacion_id, version_producto_id, naturaleza, valor, saldo_resultante, certificados_emitidos, fecha_valor, secuencia_movimiento, revierte_movimiento_id ON apo_movimiento_aportacion
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: apo_movimiento_aportacion: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_fon_movimiento_fondo__solo_insercion BEFORE UPDATE OF movimiento_fondo_id, fondo_id, transaccion_id, socio_id, tipo_movimiento, naturaleza, valor, saldo_resultante, evento_clave, fecha_valor ON fon_movimiento_fondo
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: fon_movimiento_fondo: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_rec_recaudacion_aplicacion__solo_insercion BEFORE UPDATE OF aplicacion_id, transaccion_id, politica_cuota_id, socio_id, tipo_destino, destino_id, valor ON rec_recaudacion_aplicacion
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: rec_recaudacion_aplicacion: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_informe_calificacion__solo_insercion BEFORE UPDATE OF informe_calificacion_id, periodo_contable_id, fecha_corte, elaborado_por ON cre_informe_calificacion
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_informe_calificacion: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cre_informe_calificacion_linea__solo_insercion BEFORE UPDATE OF informe_calificacion_id, renglon, tipo_activo, segmento_id, categoria, agrupacion, saldo, provision_requerida, provision_minima, provision_constituida, ajuste_requerido, diferencia ON cre_informe_calificacion_linea
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: cre_informe_calificacion_linea: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_tes_transaccion__solo_insercion BEFORE UPDATE OF transaccion_id, comprobante, turno_id, tipo_id, socio_id, proveedor_id, documento_soporte, fecha_contable, fecha_hora_real, valor, reversa_de_id, motivo_reverso, registrado_por, aprobado_por, asiento_id, hash_registro ON tes_transaccion
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: tes_transaccion: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_tes_turno_caja__solo_insercion BEFORE UPDATE OF turno_id, caja_id, cajero_id, fecha, saldo_inicial ON tes_turno_caja
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: tes_turno_caja: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_tes_arqueo_caja__solo_insercion BEFORE UPDATE OF arqueo_id, caja_id, turno_id, tipo, fecha_hora, total_sistema, total_fisico, diferencia, resultado, realizado_por, testigo_id, justificacion ON tes_arqueo_caja
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: tes_arqueo_caja: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_tes_arqueo_detalle__solo_insercion BEFORE UPDATE OF arqueo_id, denominacion, cantidad ON tes_arqueo_detalle
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: tes_arqueo_detalle: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_tes_movimiento_bancario__solo_insercion BEFORE UPDATE OF mov_banco_id, tipo, cuenta_inst_id, transaccion_id, fecha, valor, referencia ON tes_movimiento_bancario
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: tes_movimiento_bancario: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_tes_conciliacion_bancaria__solo_insercion BEFORE UPDATE OF conciliacion_id, cuenta_inst_id, periodo, saldo_estado_cuenta, saldo_libros, diferencia, elaborado_por ON tes_conciliacion_bancaria
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: tes_conciliacion_bancaria: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_tes_depreciacion__solo_insercion BEFORE UPDATE OF activo_id, periodo, valor, asiento_id ON tes_depreciacion
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: tes_depreciacion: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_con_asiento_contable__solo_insercion BEFORE UPDATE OF asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa, total_debe, total_haber, revierte_asiento_id, motivo_reverso, elaborado_por, hash_registro ON con_asiento_contable
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: con_asiento_contable: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_con_asiento_detalle__solo_insercion BEFORE UPDATE OF detalle_id, asiento_id, cuenta_contable_id, socio_id, debe, haber, referencia ON con_asiento_detalle
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: con_asiento_detalle: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_con_cierre_ejercicio__solo_insercion BEFORE UPDATE OF cierre_id, ejercicio_id, resultado, excedente_socios, utilidad_terceros, es_excedente ON con_cierre_ejercicio
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: con_cierre_ejercicio: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_con_reserva_legal__solo_insercion BEFORE UPDATE OF reserva_id, cierre_id, pct_excedente, valor, origen, asiento_id ON con_reserva_legal
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: con_reserva_legal: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_con_distribucion_excedente__solo_insercion BEFORE UPDATE OF distribucion_id, cierre_id, monto, base, resolucion_id ON con_distribucion_excedente
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: con_distribucion_excedente: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_con_excedente_socio__solo_insercion BEFORE UPDATE OF distribucion_id, socio_id, base_socio, valor ON con_excedente_socio
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: con_excedente_socio: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_con_rol_pagos__solo_insercion BEFORE UPDATE OF rol_pagos_id, periodo_contable_id, periodo, elaborado_por ON con_rol_pagos
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: con_rol_pagos: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_con_rol_pagos_detalle__solo_insercion BEFORE UPDATE OF rol_pagos_id, empleado_id, concepto_nomina_id, base, valor ON con_rol_pagos_detalle
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: con_rol_pagos_detalle: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_aud_incidente_seguridad__solo_insercion BEFORE UPDATE OF incidente_id, detectado, tipo, afecta_datos_personales, titulares_afectados ON aud_incidente_seguridad
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_incidente_seguridad: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_aud_evidencia_incidente__solo_insercion BEFORE UPDATE OF incidente_id, evidencia_id, archivo_id ON aud_evidencia_incidente
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_evidencia_incidente: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_aud_solicitud_derecho_datos__solo_insercion BEFORE UPDATE OF solicitud_derecho_id, socio_id, derecho, recibida, fecha_limite ON aud_solicitud_derecho_datos
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_solicitud_derecho_datos: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_aud_verificacion_independiente_pla__solo_insercion BEFORE UPDATE OF verificacion_pla_id, auditoria_id, anio, conclusion ON aud_verificacion_independiente_pla
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_verificacion_independiente_pla: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_aud_sesion_usuario__solo_insercion BEFORE UPDATE OF sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token ON aud_sesion_usuario
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_sesion_usuario: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_aud_bitacora_auditoria__solo_insercion BEFORE UPDATE OF evento_id, sesion_usuario_id, politica_retencion_id, fecha_hora_utc, tabla, registro_id, accion, valor_anterior, valor_nuevo, motivo, hash_anterior, hash_actual ON aud_bitacora_auditoria
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_bitacora_auditoria: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_aud_sello_bitacora__solo_insercion BEFORE UPDATE OF sello_id, fecha, evento_desde, evento_hasta, hash_raiz ON aud_sello_bitacora
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_sello_bitacora: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_aud_log_acceso_dato__solo_insercion BEFORE UPDATE OF acceso_id, sesion_usuario_id, socio_id, dato, finalidad, fecha ON aud_log_acceso_dato
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_log_acceso_dato: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_aud_solicitud_aprobacion__solo_insercion BEFORE UPDATE OF solicitud_aprobacion_id, operacion, tabla, registro_id, solicitante_id, fecha_solicitud ON aud_solicitud_aprobacion
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_solicitud_aprobacion: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_aud_plan_trabajo_control__solo_insercion BEFORE UPDATE OF plan_control_id, anio, actividades, resolucion_id ON aud_plan_trabajo_control
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_plan_trabajo_control: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_aud_auditoria__solo_insercion BEFORE UPDATE OF auditoria_id, auditor_id, plan_control_id, resolucion_id, tipo, periodo_desde ON aud_auditoria
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_auditoria: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_aud_hallazgo__solo_insercion BEFORE UPDATE OF hallazgo_id, auditoria_id, titulo, condicion, criterio, articulo_id, riesgo, recomendacion ON aud_hallazgo
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_hallazgo: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_aud_seguimiento__solo_insercion BEFORE UPDATE OF seguimiento_id, plan_accion_id, fecha, avance, verificado_por ON aud_seguimiento
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_seguimiento: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_aud_evidencia__solo_insercion BEFORE UPDATE OF evidencia_id, hallazgo_id, archivo_id ON aud_evidencia
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_evidencia: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_pla_evaluacion_riesgo_producto__solo_insercion BEFORE UPDATE OF evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, fecha ON pla_evaluacion_riesgo_producto
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: pla_evaluacion_riesgo_producto: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_pla_retencion_fondos__solo_insercion BEFORE UPDATE OF retencion_id, alerta_lavado_id, cuenta_ahorro_id, monto, fecha_retencion, fecha_limite_transferencia ON pla_retencion_fondos
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: pla_retencion_fondos: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_pla_datos_transferencia__solo_insercion BEFORE UPDATE OF mov_banco_id, originador_nombre, originador_identificacion, originador_cuenta, beneficiario_nombre, beneficiario_cuenta, referencia_unica ON pla_datos_transferencia
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: pla_datos_transferencia: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_pla_formulario_conozca__solo_insercion BEFORE UPDATE OF formulario_id, contraparte_id, tipo, version_formato, datos, declara_conflicto_interes, firmado, archivo_id ON pla_formulario_conozca
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: pla_formulario_conozca: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_pla_consulta_lista__solo_insercion BEFORE UPDATE OF consulta_lista_id, persona_id, lista_id, fecha_lista, fecha_consulta, coincidencia, responsable_id, archivo_id ON pla_consulta_lista
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: pla_consulta_lista: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_pla_debida_diligencia__solo_insercion BEFORE UPDATE OF dd_id, contraparte_id, tipo, fecha_limite_verificacion, bloquea_operaciones, disparador, medidas, fecha, analista_id ON pla_debida_diligencia
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: pla_debida_diligencia: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_pla_formulario_licitud__solo_insercion BEFORE UPDATE OF licitud_id, transaccion_id, contraparte_id, periodo, efectivo_acumulado_mes, beneficiario_final, origen_fondos, destino_fondos, forma, firmado, archivo_id ON pla_formulario_licitud
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: pla_formulario_licitud: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_pla_reporte_ros__solo_insercion BEFORE UPDATE OF ros_id, alerta_lavado_id, fecha_conocimiento, oficial_id ON pla_reporte_ros
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: pla_reporte_ros: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_pla_plan_anual_pla__solo_insercion BEFORE UPDATE OF plan_pla_id, anio, oficial_id ON pla_plan_anual_pla
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: pla_plan_anual_pla: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_pla_capacitacion_pla__solo_insercion BEFORE UPDATE OF capacitacion_id, plan_pla_id, tema, fecha, horas ON pla_capacitacion_pla
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: pla_capacitacion_pla: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_pla_asistencia_capacitacion__solo_insercion BEFORE UPDATE OF capacitacion_id, contraparte_id, aprobada ON pla_asistencia_capacitacion
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: pla_asistencia_capacitacion: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_rep_reporte_emitido__solo_insercion BEFORE UPDATE OF reporte_emitido_id, clase, tipo, estructura_id, tipo_estado, obligacion_id, periodo_contable_id, fecha_corte, version, reemplaza_emision_id, generado, elaborado_por, registros, es_carga_inicial, archivo_id, sesion_id ON rep_reporte_emitido
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: rep_reporte_emitido: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_rep_reporte_emitido_linea__solo_insercion BEFORE UPDATE OF reporte_emitido_id, linea, tipo, cuenta_contable_id, indicador_id, regla_cuadre_id, transaccion_id, socio_id, valor, numerador, denominador, tasa, valor_contable, diferencia, umbral_aplicado, resultado ON rep_reporte_emitido_linea
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: rep_reporte_emitido_linea: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_aud_comando_procesado__solo_insercion BEFORE UPDATE ON aud_comando_procesado
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_comando_procesado: registro inmutable'); END;

CREATE TRIGGER trg_reg_fecha_operativa__solo_insercion BEFORE UPDATE OF fecha_operativa_id, fecha_negocio, abierta_en, abierta_por ON reg_fecha_operativa
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: reg_fecha_operativa: registro inmutable'); END;

CREATE TRIGGER trg_aud_intencion_financiera__solo_insercion BEFORE UPDATE ON aud_intencion_financiera
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_intencion_financiera: registro inmutable'); END;

CREATE TRIGGER trg_aho_contrato_ahorro__solo_insercion BEFORE UPDATE OF cuenta_ahorro_id, version_producto_id ON aho_contrato_ahorro
BEGIN SELECT RAISE(ABORT, 'E-DAT-002: aho_contrato_ahorro: registro inmutable; corregir con reverso o ajuste'); END;

CREATE TRIGGER trg_cmp_producto_financiero__versionado BEFORE UPDATE OF producto_id, tipo, codigo, nombre, monto_minimo_apertura, vigente_desde ON cmp_producto_financiero
BEGIN SELECT RAISE(ABORT, 'E-DAT-003: cmp_producto_financiero: version inmutable; cerrar vigente_hasta y crear una nueva'); END;

CREATE TRIGGER trg_cmp_producto_financiero__cierre_vigencia BEFORE UPDATE OF vigente_hasta ON cmp_producto_financiero
WHEN OLD.vigente_hasta IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-DAT-004: cmp_producto_financiero: la vigencia ya estaba cerrada'); END;

CREATE TRIGGER trg_cmp_valor_catalogo__versionado BEFORE UPDATE OF valor_id, catalogo_id, codigo, descripcion, vigente_desde ON cmp_valor_catalogo
BEGIN SELECT RAISE(ABORT, 'E-DAT-003: cmp_valor_catalogo: version inmutable; cerrar vigente_hasta y crear una nueva'); END;

CREATE TRIGGER trg_cmp_valor_catalogo__cierre_vigencia BEFORE UPDATE OF vigente_hasta ON cmp_valor_catalogo
WHEN OLD.vigente_hasta IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-DAT-004: cmp_valor_catalogo: la vigencia ya estaba cerrada'); END;

CREATE TRIGGER trg_cmp_homologacion_codigo__versionado BEFORE UPDATE OF homologacion_id, lista_interna, valor_interno, valor_id, vigente_desde ON cmp_homologacion_codigo
BEGIN SELECT RAISE(ABORT, 'E-DAT-003: cmp_homologacion_codigo: version inmutable; cerrar vigente_hasta y crear una nueva'); END;

CREATE TRIGGER trg_cmp_homologacion_codigo__cierre_vigencia BEFORE UPDATE OF vigente_hasta ON cmp_homologacion_codigo
WHEN OLD.vigente_hasta IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-DAT-004: cmp_homologacion_codigo: la vigencia ya estaba cerrada'); END;

CREATE TRIGGER trg_reg_requisito_cargo__versionado BEFORE UPDATE OF requisito_id, grupo_id, cargo, requisito, articulo_id, vigente_desde, registrado_en ON reg_requisito_cargo
BEGIN SELECT RAISE(ABORT, 'E-DAT-003: reg_requisito_cargo: version inmutable; cerrar vigente_hasta y crear una nueva'); END;

CREATE TRIGGER trg_reg_requisito_cargo__cierre_vigencia BEFORE UPDATE OF vigente_hasta ON reg_requisito_cargo
WHEN OLD.vigente_hasta IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-DAT-004: reg_requisito_cargo: la vigencia ya estaba cerrada'); END;

CREATE TRIGGER trg_reg_norma__versionado BEFORE UPDATE OF norma_id, ente_id, nivel_jerarquico, tipo_norma, norma_superior_id, ubicacion_codificacion, numero, titulo, fecha_expedicion, vigente_desde, registro_oficial, url_fuente ON reg_norma
BEGIN SELECT RAISE(ABORT, 'E-DAT-003: reg_norma: version inmutable; cerrar vigente_hasta y crear una nueva'); END;

CREATE TRIGGER trg_reg_norma__cierre_vigencia BEFORE UPDATE OF vigente_hasta ON reg_norma
WHEN OLD.vigente_hasta IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-DAT-004: reg_norma: la vigencia ya estaba cerrada'); END;

CREATE TRIGGER trg_reg_parametro_normativo__versionado BEFORE UPDATE OF parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, registrado_en ON reg_parametro_normativo
BEGIN SELECT RAISE(ABORT, 'E-DAT-003: reg_parametro_normativo: version inmutable; cerrar vigente_hasta y crear una nueva'); END;

CREATE TRIGGER trg_reg_parametro_normativo__cierre_vigencia BEFORE UPDATE OF vigente_hasta ON reg_parametro_normativo
WHEN OLD.vigente_hasta IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-DAT-004: reg_parametro_normativo: la vigencia ya estaba cerrada'); END;

CREATE TRIGGER trg_per_persona_direccion__versionado BEFORE UPDATE OF direccion_id, persona_id, parroquia_id, tipo, direccion, referencia, vigente_desde ON per_persona_direccion
BEGIN SELECT RAISE(ABORT, 'E-DAT-003: per_persona_direccion: version inmutable; cerrar vigente_hasta y crear una nueva'); END;

CREATE TRIGGER trg_per_persona_direccion__cierre_vigencia BEFORE UPDATE OF vigente_hasta ON per_persona_direccion
WHEN OLD.vigente_hasta IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-DAT-004: per_persona_direccion: la vigencia ya estaba cerrada'); END;

CREATE TRIGGER trg_per_persona_relacion__versionado BEFORE UPDATE OF relacion_id, persona_origen_id, persona_destino_id, tipo_relacion_id, grado, porcentaje, vigente_desde ON per_persona_relacion
BEGIN SELECT RAISE(ABORT, 'E-DAT-003: per_persona_relacion: version inmutable; cerrar vigente_hasta y crear una nueva'); END;

CREATE TRIGGER trg_per_persona_relacion__cierre_vigencia BEFORE UPDATE OF vigente_hasta ON per_persona_relacion
WHEN OLD.vigente_hasta IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-DAT-004: per_persona_relacion: la vigencia ya estaba cerrada'); END;

CREATE TRIGGER trg_per_concepto_cargo__versionado BEFORE UPDATE OF concepto_id, codigo, tipo_valor, valor, vigente_desde, resolucion_id ON per_concepto_cargo
BEGIN SELECT RAISE(ABORT, 'E-DAT-003: per_concepto_cargo: version inmutable; cerrar vigente_hasta y crear una nueva'); END;

CREATE TRIGGER trg_per_concepto_cargo__cierre_vigencia BEFORE UPDATE OF vigente_hasta ON per_concepto_cargo
WHEN OLD.vigente_hasta IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-DAT-004: per_concepto_cargo: la vigencia ya estaba cerrada'); END;

CREATE TRIGGER trg_aho_tasa_ahorro__versionado BEFORE UPDATE OF tasa_id, version_producto_id, tasa_nominal_anual, vigente_desde, resolucion_id, registrado_en ON aho_tasa_ahorro
BEGIN SELECT RAISE(ABORT, 'E-DAT-003: aho_tasa_ahorro: version inmutable; cerrar vigente_hasta y crear una nueva'); END;

CREATE TRIGGER trg_aho_tasa_ahorro__cierre_vigencia BEFORE UPDATE OF vigente_hasta ON aho_tasa_ahorro
WHEN OLD.vigente_hasta IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-DAT-004: aho_tasa_ahorro: la vigencia ya estaba cerrada'); END;

CREATE TRIGGER trg_cre_tasa_maxima__versionado BEFORE UPDATE OF tasa_maxima_id, segmento_id, norma_id, tasa_efectiva_maxima, vigente_desde, registrado_en ON cre_tasa_maxima
BEGIN SELECT RAISE(ABORT, 'E-DAT-003: cre_tasa_maxima: version inmutable; cerrar vigente_hasta y crear una nueva'); END;

CREATE TRIGGER trg_cre_tasa_maxima__cierre_vigencia BEFORE UPDATE OF vigente_hasta ON cre_tasa_maxima
WHEN OLD.vigente_hasta IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-DAT-004: cre_tasa_maxima: la vigencia ya estaba cerrada'); END;

CREATE TRIGGER trg_cre_matriz_calificacion__versionado BEFORE UPDATE OF matriz_calificacion_id, articulo_id, tipo_activo, segmento_id, categoria, metodo, dias_desde, dias_hasta, pct_minimo, pct_maximo, vigente_desde, registrado_en ON cre_matriz_calificacion
BEGIN SELECT RAISE(ABORT, 'E-DAT-003: cre_matriz_calificacion: version inmutable; cerrar vigente_hasta y crear una nueva'); END;

CREATE TRIGGER trg_cre_matriz_calificacion__cierre_vigencia BEFORE UPDATE OF vigente_hasta ON cre_matriz_calificacion
WHEN OLD.vigente_hasta IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-DAT-004: cre_matriz_calificacion: la vigencia ya estaba cerrada'); END;

CREATE TRIGGER trg_cre_politica_provision__versionado BEFORE UPDATE OF politica_provision_id, matriz_calificacion_id, pct_provision, resolucion_id, vigente_desde, registrado_en ON cre_politica_provision
BEGIN SELECT RAISE(ABORT, 'E-DAT-003: cre_politica_provision: version inmutable; cerrar vigente_hasta y crear una nueva'); END;

CREATE TRIGGER trg_cre_politica_provision__cierre_vigencia BEFORE UPDATE OF vigente_hasta ON cre_politica_provision
WHEN OLD.vigente_hasta IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-DAT-004: cre_politica_provision: la vigencia ya estaba cerrada'); END;

CREATE TRIGGER trg_con_plan_cuenta__versionado BEFORE UPDATE OF cuenta_contable_id, codigo, nivel, padre_id, naturaleza, movimiento, vigente_desde ON con_plan_cuenta
BEGIN SELECT RAISE(ABORT, 'E-DAT-003: con_plan_cuenta: version inmutable; cerrar vigente_hasta y crear una nueva'); END;

CREATE TRIGGER trg_con_plan_cuenta__cierre_vigencia BEFORE UPDATE OF vigente_hasta ON con_plan_cuenta
WHEN OLD.vigente_hasta IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-DAT-004: con_plan_cuenta: la vigencia ya estaba cerrada'); END;

CREATE TRIGGER trg_con_concepto_nomina__versionado BEFORE UPDATE OF concepto_nomina_id, codigo, nombre, tipo, calculo, porcentaje, cuenta_debe_id, cuenta_haber_id, articulo_id, vigente_desde, registrado_en ON con_concepto_nomina
BEGIN SELECT RAISE(ABORT, 'E-DAT-003: con_concepto_nomina: version inmutable; cerrar vigente_hasta y crear una nueva'); END;

CREATE TRIGGER trg_con_concepto_nomina__cierre_vigencia BEFORE UPDATE OF vigente_hasta ON con_concepto_nomina
WHEN OLD.vigente_hasta IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-DAT-004: con_concepto_nomina: la vigencia ya estaba cerrada'); END;

CREATE TRIGGER trg_rep_estructura_reporte__versionado BEFORE UPDATE OF estructura_id, ente_id, codigo, version_manual, formato, patron_nombre, aplicabilidad, requiere_estructura_id, vigente_desde ON rep_estructura_reporte
BEGIN SELECT RAISE(ABORT, 'E-DAT-003: rep_estructura_reporte: version inmutable; cerrar vigente_hasta y crear una nueva'); END;

CREATE TRIGGER trg_rep_estructura_reporte__cierre_vigencia BEFORE UPDATE OF vigente_hasta ON rep_estructura_reporte
WHEN OLD.vigente_hasta IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-DAT-004: rep_estructura_reporte: la vigencia ya estaba cerrada'); END;

CREATE TRIGGER trg_reg_feriado__versionado BEFORE UPDATE OF feriado_id, fecha, nombre, ambito, vigente_desde, norma_id ON reg_feriado
BEGIN SELECT RAISE(ABORT, 'E-DAT-003: reg_feriado: version inmutable; cerrar vigente_hasta y crear una nueva'); END;

CREATE TRIGGER trg_reg_feriado__cierre_vigencia BEFORE UPDATE OF vigente_hasta ON reg_feriado
WHEN OLD.vigente_hasta IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-DAT-004: reg_feriado: la vigencia ya estaba cerrada'); END;

CREATE TRIGGER trg_reg_historial_grupo__corte_congelado BEFORE UPDATE ON reg_historial_grupo
BEGIN SELECT RAISE(ABORT, 'E-DAT-005: reg_historial_grupo: foto de corte congelada'); END;

CREATE TRIGGER trg_aho_corte_cuenta_ahorro__corte_congelado BEFORE UPDATE ON aho_corte_cuenta_ahorro
WHEN (SELECT estado FROM con_periodo_contable WHERE periodo_contable_id = OLD.periodo_contable_id) <> 'ABIERTO'
BEGIN SELECT RAISE(ABORT, 'E-DAT-005: aho_corte_cuenta_ahorro: el periodo contable ya no esta abierto'); END;

CREATE TRIGGER trg_cre_corte_credito__corte_congelado BEFORE UPDATE ON cre_corte_credito
WHEN (SELECT estado FROM con_periodo_contable WHERE periodo_contable_id = OLD.periodo_contable_id) <> 'ABIERTO'
BEGIN SELECT RAISE(ABORT, 'E-DAT-005: cre_corte_credito: el periodo contable ya no esta abierto'); END;

CREATE TRIGGER trg_cre_calificacion_activo__corte_congelado BEFORE UPDATE ON cre_calificacion_activo
WHEN (SELECT estado FROM con_periodo_contable WHERE periodo_contable_id = OLD.periodo_contable_id) <> 'ABIERTO'
BEGIN SELECT RAISE(ABORT, 'E-DAT-005: cre_calificacion_activo: el periodo contable ya no esta abierto'); END;

CREATE TRIGGER trg_con_saldo_contable__corte_congelado BEFORE UPDATE ON con_saldo_contable
WHEN (SELECT estado FROM con_periodo_contable WHERE periodo_contable_id = OLD.periodo_contable_id) <> 'ABIERTO'
BEGIN SELECT RAISE(ABORT, 'E-DAT-005: con_saldo_contable: el periodo contable ya no esta abierto'); END;

CREATE TRIGGER trg_pla_perfil_riesgo__corte_congelado BEFORE UPDATE ON pla_perfil_riesgo
BEGIN SELECT RAISE(ABORT, 'E-DAT-005: pla_perfil_riesgo: foto de corte congelada'); END;

CREATE TRIGGER trg_pla_perfil_riesgo_detalle__corte_congelado BEFORE UPDATE ON pla_perfil_riesgo_detalle
BEGIN SELECT RAISE(ABORT, 'E-DAT-005: pla_perfil_riesgo_detalle: foto de corte congelada'); END;

CREATE TRIGGER trg_pla_perfil_transaccional__corte_congelado BEFORE UPDATE ON pla_perfil_transaccional
BEGIN SELECT RAISE(ABORT, 'E-DAT-005: pla_perfil_transaccional: foto de corte congelada'); END;

CREATE TRIGGER trg_cmp_valor_catalogo__sin_solape BEFORE INSERT ON cmp_valor_catalogo
WHEN EXISTS (SELECT 1 FROM cmp_valor_catalogo t WHERE t.catalogo_id IS NEW.catalogo_id AND t.codigo IS NEW.codigo
  AND t.vigente_desde <= COALESCE(NEW.vigente_hasta, '9999-12-31') AND NEW.vigente_desde <= COALESCE(t.vigente_hasta, '9999-12-31'))
BEGIN SELECT RAISE(ABORT, 'E-DAT-006: cmp_valor_catalogo: la vigencia se solapa con otra version'); END;

CREATE TRIGGER trg_cmp_homologacion_codigo__sin_solape BEFORE INSERT ON cmp_homologacion_codigo
WHEN EXISTS (SELECT 1 FROM cmp_homologacion_codigo t WHERE t.lista_interna IS NEW.lista_interna AND t.valor_interno IS NEW.valor_interno
  AND t.vigente_desde <= COALESCE(NEW.vigente_hasta, '9999-12-31') AND NEW.vigente_desde <= COALESCE(t.vigente_hasta, '9999-12-31'))
BEGIN SELECT RAISE(ABORT, 'E-DAT-006: cmp_homologacion_codigo: la vigencia se solapa con otra version'); END;

CREATE TRIGGER trg_reg_requisito_cargo__sin_solape BEFORE INSERT ON reg_requisito_cargo
WHEN EXISTS (SELECT 1 FROM reg_requisito_cargo t WHERE t.grupo_id IS NEW.grupo_id AND t.cargo IS NEW.cargo AND t.requisito IS NEW.requisito
  AND t.vigente_desde <= COALESCE(NEW.vigente_hasta, '9999-12-31') AND NEW.vigente_desde <= COALESCE(t.vigente_hasta, '9999-12-31'))
BEGIN SELECT RAISE(ABORT, 'E-DAT-006: reg_requisito_cargo: la vigencia se solapa con otra version'); END;

CREATE TRIGGER trg_reg_norma__sin_solape BEFORE INSERT ON reg_norma
WHEN EXISTS (SELECT 1 FROM reg_norma t WHERE t.numero IS NEW.numero
  AND t.vigente_desde <= COALESCE(NEW.vigente_hasta, '9999-12-31') AND NEW.vigente_desde <= COALESCE(t.vigente_hasta, '9999-12-31'))
BEGIN SELECT RAISE(ABORT, 'E-DAT-006: reg_norma: la vigencia se solapa con otra version'); END;

CREATE TRIGGER trg_reg_parametro_normativo__sin_solape BEFORE INSERT ON reg_parametro_normativo
WHEN EXISTS (SELECT 1 FROM reg_parametro_normativo t WHERE t.codigo IS NEW.codigo
  AND t.vigente_desde <= COALESCE(NEW.vigente_hasta, '9999-12-31') AND NEW.vigente_desde <= COALESCE(t.vigente_hasta, '9999-12-31'))
BEGIN SELECT RAISE(ABORT, 'E-DAT-006: reg_parametro_normativo: la vigencia se solapa con otra version'); END;

CREATE TRIGGER trg_per_persona_direccion__sin_solape BEFORE INSERT ON per_persona_direccion
WHEN EXISTS (SELECT 1 FROM per_persona_direccion t WHERE t.persona_id IS NEW.persona_id AND t.tipo IS NEW.tipo
  AND t.vigente_desde <= COALESCE(NEW.vigente_hasta, '9999-12-31') AND NEW.vigente_desde <= COALESCE(t.vigente_hasta, '9999-12-31'))
BEGIN SELECT RAISE(ABORT, 'E-DAT-006: per_persona_direccion: la vigencia se solapa con otra version'); END;

CREATE TRIGGER trg_per_persona_relacion__sin_solape BEFORE INSERT ON per_persona_relacion
WHEN EXISTS (SELECT 1 FROM per_persona_relacion t WHERE t.persona_origen_id IS NEW.persona_origen_id AND t.persona_destino_id IS NEW.persona_destino_id AND t.tipo_relacion_id IS NEW.tipo_relacion_id
  AND t.vigente_desde <= COALESCE(NEW.vigente_hasta, '9999-12-31') AND NEW.vigente_desde <= COALESCE(t.vigente_hasta, '9999-12-31'))
BEGIN SELECT RAISE(ABORT, 'E-DAT-006: per_persona_relacion: la vigencia se solapa con otra version'); END;

CREATE TRIGGER trg_aho_tasa_ahorro__sin_solape BEFORE INSERT ON aho_tasa_ahorro
WHEN EXISTS (SELECT 1 FROM aho_tasa_ahorro t WHERE t.version_producto_id IS NEW.version_producto_id
  AND t.vigente_desde <= COALESCE(NEW.vigente_hasta, '9999-12-31') AND NEW.vigente_desde <= COALESCE(t.vigente_hasta, '9999-12-31'))
BEGIN SELECT RAISE(ABORT, 'E-DAT-006: aho_tasa_ahorro: la vigencia se solapa con otra version'); END;

CREATE TRIGGER trg_cre_tasa_maxima__sin_solape BEFORE INSERT ON cre_tasa_maxima
WHEN EXISTS (SELECT 1 FROM cre_tasa_maxima t WHERE t.segmento_id IS NEW.segmento_id
  AND t.vigente_desde <= COALESCE(NEW.vigente_hasta, '9999-12-31') AND NEW.vigente_desde <= COALESCE(t.vigente_hasta, '9999-12-31'))
BEGIN SELECT RAISE(ABORT, 'E-DAT-006: cre_tasa_maxima: la vigencia se solapa con otra version'); END;

CREATE TRIGGER trg_cre_credito_garantia__sin_solape BEFORE INSERT ON cre_credito_garantia
WHEN EXISTS (SELECT 1 FROM cre_credito_garantia t WHERE t.credito_id IS NEW.credito_id AND t.garantia_id IS NEW.garantia_id
  AND t.desde <= COALESCE(NEW.hasta, '9999-12-31') AND NEW.desde <= COALESCE(t.hasta, '9999-12-31'))
BEGIN SELECT RAISE(ABORT, 'E-DAT-006: cre_credito_garantia: la vigencia se solapa con otra version'); END;

CREATE TRIGGER trg_cre_matriz_calificacion__sin_solape BEFORE INSERT ON cre_matriz_calificacion
WHEN EXISTS (SELECT 1 FROM cre_matriz_calificacion t WHERE t.tipo_activo IS NEW.tipo_activo AND t.segmento_id IS NEW.segmento_id AND t.categoria IS NEW.categoria
  AND t.vigente_desde <= COALESCE(NEW.vigente_hasta, '9999-12-31') AND NEW.vigente_desde <= COALESCE(t.vigente_hasta, '9999-12-31'))
BEGIN SELECT RAISE(ABORT, 'E-DAT-006: cre_matriz_calificacion: la vigencia se solapa con otra version'); END;

CREATE TRIGGER trg_cre_politica_provision__sin_solape BEFORE INSERT ON cre_politica_provision
WHEN EXISTS (SELECT 1 FROM cre_politica_provision t WHERE t.matriz_calificacion_id IS NEW.matriz_calificacion_id
  AND t.vigente_desde <= COALESCE(NEW.vigente_hasta, '9999-12-31') AND NEW.vigente_desde <= COALESCE(t.vigente_hasta, '9999-12-31'))
BEGIN SELECT RAISE(ABORT, 'E-DAT-006: cre_politica_provision: la vigencia se solapa con otra version'); END;

CREATE TRIGGER trg_con_concepto_nomina__sin_solape BEFORE INSERT ON con_concepto_nomina
WHEN EXISTS (SELECT 1 FROM con_concepto_nomina t WHERE t.codigo IS NEW.codigo
  AND t.vigente_desde <= COALESCE(NEW.vigente_hasta, '9999-12-31') AND NEW.vigente_desde <= COALESCE(t.vigente_hasta, '9999-12-31'))
BEGIN SELECT RAISE(ABORT, 'E-DAT-006: con_concepto_nomina: la vigencia se solapa con otra version'); END;

CREATE TRIGGER trg_aud_usuario_rol__sin_solape BEFORE INSERT ON aud_usuario_rol
WHEN EXISTS (SELECT 1 FROM aud_usuario_rol t WHERE t.usuario_id IS NEW.usuario_id AND t.rol_id IS NEW.rol_id
  AND t.desde <= COALESCE(NEW.hasta, '9999-12-31') AND NEW.desde <= COALESCE(t.hasta, '9999-12-31'))
BEGIN SELECT RAISE(ABORT, 'E-DAT-006: aud_usuario_rol: la vigencia se solapa con otra version'); END;

CREATE TRIGGER trg_rep_estructura_reporte__sin_solape BEFORE INSERT ON rep_estructura_reporte
WHEN EXISTS (SELECT 1 FROM rep_estructura_reporte t WHERE t.codigo IS NEW.codigo
  AND t.vigente_desde <= COALESCE(NEW.vigente_hasta, '9999-12-31') AND NEW.vigente_desde <= COALESCE(t.vigente_hasta, '9999-12-31'))
BEGIN SELECT RAISE(ABORT, 'E-DAT-006: rep_estructura_reporte: la vigencia se solapa con otra version'); END;

CREATE TRIGGER trg_aud_suplencia_rol__sin_solape BEFORE INSERT ON aud_suplencia_rol
WHEN EXISTS (
  SELECT 1 FROM aud_suplencia_rol s
  WHERE s.usuario_suplente_id = NEW.usuario_suplente_id
    AND s.rol_suplido_id = NEW.rol_suplido_id
    AND s.estado = 'VIGENTE'
    AND s.desde <= NEW.hasta
    AND NEW.desde <= s.hasta
)
BEGIN SELECT RAISE(ABORT, 'E-DAT-006: aud_suplencia_rol: ya existe una suplencia VIGENTE solapada para el mismo suplente'); END;

CREATE TRIGGER trg_aud_ejecucion_proceso__actor_sesion_usuario_sistema_id_ins BEFORE INSERT ON aud_ejecucion_proceso
WHEN NEW.usuario_sistema_id IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: aud_ejecucion_proceso.usuario_sistema_id: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_aud_ejecucion_proceso__actor_sesion_usuario_sistema_id_upd BEFORE UPDATE OF usuario_sistema_id ON aud_ejecucion_proceso
WHEN NEW.usuario_sistema_id IS NOT NULL
 AND NEW.usuario_sistema_id IS NOT OLD.usuario_sistema_id
 AND NEW.usuario_sistema_id IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: aud_ejecucion_proceso.usuario_sistema_id: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_aud_solicitud_aprobacion__actor_sesion_solicitante_id_ins BEFORE INSERT ON aud_solicitud_aprobacion
WHEN NEW.solicitante_id IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: aud_solicitud_aprobacion.solicitante_id: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_aud_usuario_rol__actor_sesion_asignado_por_ins BEFORE INSERT ON aud_usuario_rol
WHEN NEW.asignado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: aud_usuario_rol.asignado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_aud_usuario_rol__actor_sesion_asignado_por_upd BEFORE UPDATE OF asignado_por ON aud_usuario_rol
WHEN NEW.asignado_por IS NOT NULL
 AND NEW.asignado_por IS NOT OLD.asignado_por
 AND NEW.asignado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: aud_usuario_rol.asignado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_cmp_archivo_digital__actor_sesion_registrado_por_ins BEFORE INSERT ON cmp_archivo_digital
WHEN NEW.registrado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: cmp_archivo_digital.registrado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_con_asiento_contable__actor_sesion_elaborado_por_ins BEFORE INSERT ON con_asiento_contable
WHEN NEW.elaborado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: con_asiento_contable.elaborado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_con_rol_pagos__actor_sesion_elaborado_por_ins BEFORE INSERT ON con_rol_pagos
WHEN NEW.elaborado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: con_rol_pagos.elaborado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_cre_informe_calificacion__actor_sesion_elaborado_por_ins BEFORE INSERT ON cre_informe_calificacion
WHEN NEW.elaborado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: cre_informe_calificacion.elaborado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_reg_conflicto_normativo__actor_sesion_analizado_por_ins BEFORE INSERT ON reg_conflicto_normativo
WHEN NEW.analizado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: reg_conflicto_normativo.analizado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_rep_reporte_emitido__actor_sesion_elaborado_por_ins BEFORE INSERT ON rep_reporte_emitido
WHEN NEW.elaborado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: rep_reporte_emitido.elaborado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_tes_arqueo_caja__actor_sesion_realizado_por_ins BEFORE INSERT ON tes_arqueo_caja
WHEN NEW.realizado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: tes_arqueo_caja.realizado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_tes_conciliacion_bancaria__actor_sesion_elaborado_por_ins BEFORE INSERT ON tes_conciliacion_bancaria
WHEN NEW.elaborado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: tes_conciliacion_bancaria.elaborado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_tes_transaccion__actor_sesion_registrado_por_ins BEFORE INSERT ON tes_transaccion
WHEN NEW.registrado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: tes_transaccion.registrado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_aud_seguimiento__actor_sesion_verificado_por_ins BEFORE INSERT ON aud_seguimiento
WHEN NEW.verificado_por IS NOT NULL
 AND NEW.verificado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: aud_seguimiento.verificado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_aud_solicitud_aprobacion__actor_sesion_aprobador_id_ins BEFORE INSERT ON aud_solicitud_aprobacion
WHEN NEW.aprobador_id IS NOT NULL
 AND NEW.aprobador_id IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: aud_solicitud_aprobacion.aprobador_id: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_aud_solicitud_aprobacion__actor_sesion_aprobador_id_upd BEFORE UPDATE OF aprobador_id ON aud_solicitud_aprobacion
WHEN NEW.aprobador_id IS NOT NULL
 AND NEW.aprobador_id IS NOT OLD.aprobador_id
 AND NEW.aprobador_id IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: aud_solicitud_aprobacion.aprobador_id: el actor debe coincidir con el usuario de la sesion activa');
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

CREATE TRIGGER trg_con_periodo_contable__actor_sesion_cerrado_por_ins BEFORE INSERT ON con_periodo_contable
WHEN NEW.cerrado_por IS NOT NULL
 AND NEW.cerrado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: con_periodo_contable.cerrado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_con_periodo_contable__actor_sesion_cerrado_por_upd BEFORE UPDATE OF cerrado_por ON con_periodo_contable
WHEN NEW.cerrado_por IS NOT NULL
 AND NEW.cerrado_por IS NOT OLD.cerrado_por
 AND NEW.cerrado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: con_periodo_contable.cerrado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_con_rol_pagos__actor_sesion_aprobado_por_ins BEFORE INSERT ON con_rol_pagos
WHEN NEW.aprobado_por IS NOT NULL
 AND NEW.aprobado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: con_rol_pagos.aprobado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_con_rol_pagos__actor_sesion_aprobado_por_upd BEFORE UPDATE OF aprobado_por ON con_rol_pagos
WHEN NEW.aprobado_por IS NOT NULL
 AND NEW.aprobado_por IS NOT OLD.aprobado_por
 AND NEW.aprobado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: con_rol_pagos.aprobado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_cre_analisis_credito__actor_sesion_analista_id_ins BEFORE INSERT ON cre_analisis_credito
WHEN NEW.analista_id IS NOT NULL
 AND NEW.analista_id IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: cre_analisis_credito.analista_id: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_cre_excepcion_credito__actor_sesion_aprobado_por_ins BEFORE INSERT ON cre_excepcion_credito
WHEN NEW.aprobado_por IS NOT NULL
 AND NEW.aprobado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: cre_excepcion_credito.aprobado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_cre_revision_cartera__actor_sesion_revisado_por_ins BEFORE INSERT ON cre_revision_cartera
WHEN NEW.revisado_por IS NOT NULL
 AND NEW.revisado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: cre_revision_cartera.revisado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_pla_debida_diligencia__actor_sesion_analista_id_ins BEFORE INSERT ON pla_debida_diligencia
WHEN NEW.analista_id IS NOT NULL
 AND NEW.analista_id IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: pla_debida_diligencia.analista_id: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_pla_declaracion_pep__actor_sesion_aprobado_por_ins BEFORE INSERT ON pla_declaracion_pep
WHEN NEW.aprobado_por IS NOT NULL
 AND NEW.aprobado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: pla_declaracion_pep.aprobado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_pla_declaracion_pep__actor_sesion_aprobado_por_upd BEFORE UPDATE OF aprobado_por ON pla_declaracion_pep
WHEN NEW.aprobado_por IS NOT NULL
 AND NEW.aprobado_por IS NOT OLD.aprobado_por
 AND NEW.aprobado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: pla_declaracion_pep.aprobado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_rep_reporte_emitido__actor_sesion_firmado_contador_ins BEFORE INSERT ON rep_reporte_emitido
WHEN NEW.firmado_contador IS NOT NULL
 AND NEW.firmado_contador IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: rep_reporte_emitido.firmado_contador: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_rep_reporte_emitido__actor_sesion_firmado_contador_upd BEFORE UPDATE OF firmado_contador ON rep_reporte_emitido
WHEN NEW.firmado_contador IS NOT NULL
 AND NEW.firmado_contador IS NOT OLD.firmado_contador
 AND NEW.firmado_contador IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: rep_reporte_emitido.firmado_contador: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_tes_conciliacion_bancaria__actor_sesion_revisado_por_ins BEFORE INSERT ON tes_conciliacion_bancaria
WHEN NEW.revisado_por IS NOT NULL
 AND NEW.revisado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: tes_conciliacion_bancaria.revisado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_tes_conciliacion_bancaria__actor_sesion_revisado_por_upd BEFORE UPDATE OF revisado_por ON tes_conciliacion_bancaria
WHEN NEW.revisado_por IS NOT NULL
 AND NEW.revisado_por IS NOT OLD.revisado_por
 AND NEW.revisado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: tes_conciliacion_bancaria.revisado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_aud_suplencia_rol__actor_sesion_registrado_por_ins BEFORE INSERT ON aud_suplencia_rol
WHEN NEW.registrado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: aud_suplencia_rol.registrado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_aud_suplencia_rol__actor_sesion_cerrado_por_upd BEFORE UPDATE OF cerrado_por ON aud_suplencia_rol
WHEN NEW.cerrado_por IS NOT NULL
 AND NEW.cerrado_por IS NOT OLD.cerrado_por
 AND NEW.cerrado_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: aud_suplencia_rol.cerrado_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_reg_fecha_operativa__actor_sesion_abierta_por_ins BEFORE INSERT ON reg_fecha_operativa
WHEN NEW.abierta_por IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: reg_fecha_operativa.abierta_por: el actor debe coincidir con el usuario de la sesion activa');
END;

CREATE TRIGGER trg_aud_intencion_financiera__actor_sesion_solicitante_id_ins BEFORE INSERT ON aud_intencion_financiera
WHEN NEW.solicitante_id IS NOT (SELECT s.usuario_id FROM aud_sesion_usuario s JOIN aud_usuario u ON u.usuario_id = s.usuario_id WHERE s.sesion_usuario_id = ctx_sesion() AND s.fin IS NULL AND s.resultado = 'EXITO' AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL)
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: aud_intencion_financiera.solicitante_id: el actor debe coincidir con el usuario de la sesion activa');
END;

-- ===== Clase II y III · Reglas especificas de integridad y negocio =====

CREATE TRIGGER trg_cmp_producto_financiero__estado BEFORE UPDATE OF estado ON cmp_producto_financiero
WHEN NOT ((OLD.estado = 'EN_EVALUACION' AND NEW.estado = 'ACTIVO')
       OR (OLD.estado = 'ACTIVO' AND NEW.estado IN ('SUSPENDIDO', 'RETIRADO'))
       OR (OLD.estado = 'SUSPENDIDO' AND NEW.estado IN ('ACTIVO', 'RETIRADO')))
BEGIN SELECT RAISE(ABORT, 'E-CMP-001: cmp_producto_financiero: transicion de estado no permitida'); END;

CREATE TRIGGER trg_tes_turno_caja__cerrado_inmutable BEFORE UPDATE ON tes_turno_caja
WHEN OLD.estado = 'CERRADO'
BEGIN SELECT RAISE(ABORT, 'E-TES-001: tes_turno_caja: un turno CERRADO es inmutable y no puede reabrirse ni modificarse'); END;

CREATE TRIGGER trg_tes_turno_caja__un_turno_por_caja_upd BEFORE UPDATE OF estado, caja_id ON tes_turno_caja
WHEN NEW.estado = 'ABIERTO' AND EXISTS (SELECT 1 FROM tes_turno_caja t WHERE t.caja_id = NEW.caja_id AND t.estado = 'ABIERTO' AND t.turno_id <> NEW.turno_id)
BEGIN SELECT RAISE(ABORT, 'E-TES-002: tes_turno_caja: la caja ya tiene un turno abierto'); END;

CREATE TRIGGER trg_tes_turno_caja__un_turno_por_cajero_upd BEFORE UPDATE OF estado, cajero_id ON tes_turno_caja
WHEN NEW.estado = 'ABIERTO' AND EXISTS (SELECT 1 FROM tes_turno_caja t WHERE t.cajero_id = NEW.cajero_id AND t.estado = 'ABIERTO' AND t.turno_id <> NEW.turno_id)
BEGIN SELECT RAISE(ABORT, 'E-TES-003: tes_turno_caja: el cajero ya tiene un turno abierto en otra caja'); END;

CREATE TRIGGER trg_con_asiento_contable__estado_inicial BEFORE INSERT ON con_asiento_contable
WHEN NEW.estado <> 'BORRADOR' OR NEW.aprobado_por IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-CON-001: con_asiento_contable: todo asiento nace en estado BORRADOR y sin aprobador'); END;

CREATE TRIGGER trg_aud_usuario__nombre_usuario_inmutable BEFORE UPDATE OF nombre_usuario ON aud_usuario
WHEN NEW.nombre_usuario IS NOT OLD.nombre_usuario
BEGIN SELECT RAISE(ABORT, 'E-AUD-001: aud_usuario: el nombre_usuario es inmutable'); END;

CREATE TRIGGER trg_aud_usuario__sistema_inmutable BEFORE UPDATE OF usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta, fecha_baja ON aud_usuario
WHEN OLD.usuario_id = '4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1'
BEGIN SELECT RAISE(ABORT, 'E-AUD-002: aud_usuario: la cuenta tecnica sistema es completamente inmutable'); END;

CREATE TRIGGER trg_aud_sesion_usuario__cierre_unico BEFORE UPDATE OF fin ON aud_sesion_usuario
WHEN OLD.fin IS NOT NULL OR NEW.fin IS NULL OR OLD.sesion_usuario_id = '01920000-0000-7000-8000-000000000001'
BEGIN SELECT RAISE(ABORT, 'E-AUD-003: aud_sesion_usuario: fin solo puede pasar de NULL a una fecha una unica vez y no cierra la sesion tecnica sembrada'); END;

CREATE TRIGGER trg_aud_sesion_usuario__exito_usuario_activo BEFORE INSERT ON aud_sesion_usuario
WHEN NEW.resultado = 'EXITO'
  AND NOT EXISTS (
    SELECT 1 FROM aud_usuario u
    WHERE u.usuario_id = NEW.usuario_id AND u.estado = 'ACTIVO' AND u.fecha_baja IS NULL
  )
BEGIN SELECT RAISE(ABORT, 'E-AUD-004: aud_sesion_usuario: solo un usuario ACTIVO sin fecha_baja puede abrir sesion EXITO'); END;

CREATE TRIGGER trg_aud_sesion_usuario__sin_sesion_nueva_sistema BEFORE INSERT ON aud_sesion_usuario
WHEN NEW.usuario_id = '4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1'
  AND (
    NEW.sesion_usuario_id IS NOT '01920000-0000-7000-8000-000000000001'
    OR EXISTS (SELECT 1 FROM aud_sesion_usuario WHERE usuario_id = '4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1')
  )
BEGIN SELECT RAISE(ABORT, 'E-AUD-005: aud_sesion_usuario: el usuario tecnico sistema solo admite la sesion tecnica sembrada'); END;

CREATE TRIGGER trg_aud_sesion_usuario__huella_token_valida BEFORE INSERT ON aud_sesion_usuario
WHEN NEW.huella_token IS NOT NULL AND NEW.huella_token = sha256(NEW.sesion_usuario_id)
BEGIN SELECT RAISE(ABORT, 'E-AUD-006: aud_sesion_usuario: huella_token debe corresponder a un secreto aleatorio de al menos 256 bits distinto de sesion_usuario_id'); END;

CREATE TRIGGER trg_aud_sello_bitacora__archivo_inmutable BEFORE UPDATE OF archivo_id ON aud_sello_bitacora
WHEN OLD.archivo_id IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-AUD-007: aud_sello_bitacora: la evidencia archivada del sello ya no se reemplaza'); END;

CREATE TRIGGER trg_aud_bitacora_auditoria__cadena BEFORE INSERT ON aud_bitacora_auditoria
WHEN NEW.hash_anterior IS NOT (SELECT hash_actual FROM aud_bitacora_auditoria ORDER BY evento_id DESC LIMIT 1)
  OR NEW.hash_actual <> sha256(COALESCE(NEW.hash_anterior, '') || '|' || NEW.fecha_hora_utc || '|' || NEW.tabla || '|' || NEW.registro_id || '|' || NEW.accion || '|' || COALESCE(NEW.valor_anterior, '') || '|' || COALESCE(NEW.valor_nuevo, ''))
BEGIN SELECT RAISE(ABORT, 'E-AUD-008: aud_bitacora_auditoria: la cadena de huellas no coincide'); END;

CREATE TRIGGER trg_aud_bitacora_auditoria__sello_unico BEFORE UPDATE OF sello_id ON aud_bitacora_auditoria
WHEN OLD.sello_id IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-AUD-009: aud_bitacora_auditoria: el evento ya fue sellado'); END;

CREATE TRIGGER trg_reg_institucion__unica BEFORE INSERT ON reg_institucion
WHEN (SELECT count(*) FROM reg_institucion) > 0
BEGIN SELECT RAISE(ABORT, 'E-REG-001: reg_institucion: una instalacion corresponde a una sola caja'); END;

CREATE TRIGGER trg_per_socio__persona_natural BEFORE INSERT ON per_socio
WHEN (SELECT tipo_persona FROM per_persona WHERE persona_id = NEW.persona_id) IS NOT 'N'
BEGIN SELECT RAISE(ABORT, 'E-PER-001: per_socio: solo una persona natural puede ser socia (JPRF Art. 306)'); END;

CREATE TRIGGER trg_tes_transaccion__revertida BEFORE UPDATE OF estado ON tes_transaccion
WHEN NOT (OLD.estado = 'V' AND NEW.estado = 'R' AND EXISTS (SELECT 1 FROM tes_transaccion r WHERE r.reversa_de_id = OLD.transaccion_id))
BEGIN SELECT RAISE(ABORT, 'E-TES-004: tes_transaccion: solo pasa a revertida una transaccion vigente que ya tiene su reverso'); END;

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

CREATE TRIGGER trg_aho_movimiento_ahorro__reverso BEFORE INSERT ON aho_movimiento_ahorro
WHEN NEW.revierte_movimiento_id IS NOT NULL AND NOT EXISTS (
  SELECT 1 FROM aho_movimiento_ahorro o JOIN tes_transaccion t ON t.transaccion_id = NEW.transaccion_id
  WHERE o.movimiento_id = NEW.revierte_movimiento_id AND o.revierte_movimiento_id IS NULL
    AND o.cuenta_ahorro_id = NEW.cuenta_ahorro_id AND o.version_producto_id IS NEW.version_producto_id AND o.valor = NEW.valor
    AND o.naturaleza <> NEW.naturaleza AND t.reversa_de_id = o.transaccion_id)
BEGIN SELECT RAISE(ABORT, 'E-AHO-001: aho_movimiento_ahorro: el reverso compensa un movimiento original de la misma cuenta, versión y valor, con naturaleza contraria y dentro del reverso de su transaccion'); END;

CREATE TRIGGER trg_aho_interes_ahorro_diario__capitalizacion BEFORE UPDATE OF capitalizacion_id ON aho_interes_ahorro_diario
WHEN OLD.capitalizacion_id IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-AHO-002: aho_interes_ahorro_diario: el devengo ya fue capitalizado'); END;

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

CREATE TRIGGER trg_con_asiento_detalle__solo_borrador BEFORE INSERT ON con_asiento_detalle
WHEN (SELECT estado FROM con_asiento_contable WHERE asiento_id = NEW.asiento_id) IS NOT 'BORRADOR'
BEGIN SELECT RAISE(ABORT, 'E-CON-009: con_asiento_detalle: solo se agregan lineas a un asiento en borrador'); END;

CREATE TRIGGER trg_con_plan_cuenta__art316_bloqueo BEFORE INSERT ON con_plan_cuenta
WHEN (
  replace(NEW.codigo, '.', '') GLOB '1401*'
  OR replace(NEW.codigo, '.', '') GLOB '1403*'
  OR replace(NEW.codigo, '.', '') GLOB '210110*'
  OR replace(NEW.codigo, '.', '') GLOB '2102*'
  OR replace(NEW.codigo, '.', '') GLOB '2103*'
  OR replace(NEW.codigo, '.', '') GLOB '2302*'
  OR replace(NEW.codigo, '.', '') GLOB '2303*'
  OR replace(NEW.codigo, '.', '') GLOB '2304*'
  OR replace(NEW.codigo, '.', '') GLOB '2690*'
  OR replace(NEW.codigo, '.', '') GLOB '2903*'
  OR replace(NEW.codigo, '.', '') GLOB '2990*'
  OR replace(NEW.codigo, '.', '') GLOB '3101*'
  OR replace(NEW.codigo, '.', '') GLOB '3103*'
  OR (substr(replace(NEW.codigo, '.', ''), 1, 1) = '6'
      AND replace(NEW.codigo, '.', '') NOT IN ('6', '64')
      AND replace(NEW.codigo, '.', '') NOT GLOB '6404*')
)
BEGIN SELECT RAISE(ABORT, 'E-CON-010: con_plan_cuenta: cuenta prohibida para cajas comunales y de ahorro por JPRF-F-2025-0154 Art. 316'); END;

CREATE TRIGGER trg_con_plan_cuenta__jerarquia BEFORE INSERT ON con_plan_cuenta
WHEN NEW.padre_id IS NOT NULL AND NOT EXISTS (SELECT 1 FROM con_plan_cuenta p WHERE p.cuenta_contable_id = NEW.padre_id
     AND p.nivel = NEW.nivel - 1 AND p.movimiento = 0 AND length(NEW.codigo) > length(p.codigo) AND substr(NEW.codigo, 1, length(p.codigo)) = p.codigo)
BEGIN SELECT RAISE(ABORT, 'E-CON-011: con_plan_cuenta: el padre debe ser una cuenta de grupo del nivel anterior y el codigo debe empezar con el codigo del padre'); END;

CREATE TRIGGER trg_con_plan_cuenta__padre_sin_movimiento BEFORE INSERT ON con_plan_cuenta
WHEN NEW.movimiento = 1 AND EXISTS (SELECT 1 FROM con_plan_cuenta h WHERE h.padre_id = NEW.cuenta_contable_id)
BEGIN SELECT RAISE(ABORT, 'E-CON-012: con_plan_cuenta: una cuenta con subcuentas no acepta movimiento'); END;

CREATE TRIGGER trg_con_asiento_detalle__cuenta_vigente BEFORE INSERT ON con_asiento_detalle
WHEN EXISTS (SELECT 1 FROM con_plan_cuenta pc JOIN con_asiento_contable a ON a.asiento_id = NEW.asiento_id
             WHERE pc.cuenta_contable_id = NEW.cuenta_contable_id AND (a.fecha < pc.vigente_desde OR (pc.vigente_hasta IS NOT NULL AND a.fecha > pc.vigente_hasta)))
BEGIN SELECT RAISE(ABORT, 'E-CON-013: con_asiento_detalle: la cuenta no esta vigente en la fecha del asiento'); END;

CREATE TRIGGER trg_con_asiento_detalle__cuenta_movimiento BEFORE INSERT ON con_asiento_detalle
WHEN (SELECT movimiento FROM con_plan_cuenta WHERE cuenta_contable_id = NEW.cuenta_contable_id) IS NOT 1
BEGIN SELECT RAISE(ABORT, 'E-CON-014: con_asiento_detalle: la cuenta no acepta movimiento'); END;

CREATE TRIGGER trg_con_periodo_contable__estado BEFORE UPDATE OF estado ON con_periodo_contable
WHEN NOT ((OLD.estado = 'ABIERTO' AND NEW.estado = 'CERRADO') OR (OLD.estado = 'CERRADO' AND NEW.estado = 'B11_VALIDADO') OR (OLD.estado = 'B11_VALIDADO' AND NEW.estado = 'REPORTES_ENVIADOS'))
BEGIN SELECT RAISE(ABORT, 'E-CON-015: con_periodo_contable: transicion de estado no permitida; un periodo cerrado no se reabre'); END;

CREATE TRIGGER trg_con_periodo_contable__sin_borradores BEFORE UPDATE OF estado ON con_periodo_contable
WHEN NEW.estado = 'CERRADO' AND EXISTS (SELECT 1 FROM con_asiento_contable WHERE periodo_contable_id = NEW.periodo_contable_id AND estado = 'BORRADOR')
BEGIN SELECT RAISE(ABORT, 'E-CON-016: con_periodo_contable: hay asientos en borrador'); END;

CREATE TRIGGER trg_aud_solicitud_aprobacion__estado_inicial BEFORE INSERT ON aud_solicitud_aprobacion
WHEN NEW.estado <> 'PENDIENTE' OR NEW.aprobador_id IS NOT NULL OR NEW.fecha_resolucion IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-AUD-010: aud_solicitud_aprobacion: toda solicitud nace en estado PENDIENTE sin resolucion'); END;

CREATE TRIGGER trg_aud_solicitud_aprobacion__resolver BEFORE UPDATE OF estado ON aud_solicitud_aprobacion
WHEN OLD.estado <> 'PENDIENTE' OR NEW.aprobador_id IS NULL OR NEW.fecha_resolucion IS NULL
BEGIN SELECT RAISE(ABORT, 'E-AUD-011: aud_solicitud_aprobacion: solo se resuelve una solicitud pendiente, con aprobador y fecha'); END;

CREATE TRIGGER trg_aud_usuario_rol__incompatible BEFORE INSERT ON aud_usuario_rol
WHEN EXISTS (SELECT 1 FROM aud_usuario_rol ur JOIN aud_incompatibilidad_rol ir
  ON (ir.rol_id = ur.rol_id AND ir.rol_incompatible_id = NEW.rol_id) OR (ir.rol_incompatible_id = ur.rol_id AND ir.rol_id = NEW.rol_id)
  WHERE ur.usuario_id = NEW.usuario_id
    AND ur.desde <= COALESCE(NEW.hasta, '9999-12-31') AND NEW.desde <= COALESCE(ur.hasta, '9999-12-31')
    AND NOT (
      ur.rol_id = '4c87f77b-deed-55a2-ac01-f70f80e03581'
      AND NEW.rol_id = '3907235b-8e5f-5c1a-9303-cf24aa7c4dbd'
      AND NEW.hasta IS NOT NULL
      AND EXISTS (
        SELECT 1 FROM aud_suplencia_rol sr
        WHERE sr.usuario_suplente_id = NEW.usuario_id
          AND sr.rol_titular_id = ur.rol_id
          AND sr.rol_suplido_id = NEW.rol_id
          AND sr.estado = 'VIGENTE'
          AND sr.desde <= NEW.desde
          AND sr.hasta >= NEW.hasta
      )
    ))
BEGIN SELECT RAISE(ABORT, 'E-AUD-012: aud_usuario_rol: el usuario tiene un rol incompatible en el mismo periodo'); END;

CREATE TRIGGER trg_aud_usuario_rol__incompatible_update BEFORE UPDATE OF usuario_id, rol_id, desde, hasta ON aud_usuario_rol
WHEN EXISTS (SELECT 1 FROM aud_usuario_rol ur JOIN aud_incompatibilidad_rol ir
  ON (ir.rol_id = ur.rol_id AND ir.rol_incompatible_id = NEW.rol_id) OR (ir.rol_incompatible_id = ur.rol_id AND ir.rol_id = NEW.rol_id)
  WHERE ur.usuario_id = NEW.usuario_id AND NOT (ur.usuario_id = OLD.usuario_id AND ur.rol_id = OLD.rol_id)
    AND ur.desde <= COALESCE(NEW.hasta, '9999-12-31') AND NEW.desde <= COALESCE(ur.hasta, '9999-12-31')
    AND NOT (
      (ur.rol_id = '4c87f77b-deed-55a2-ac01-f70f80e03581' AND NEW.rol_id = '3907235b-8e5f-5c1a-9303-cf24aa7c4dbd' AND NEW.hasta IS NOT NULL
        AND EXISTS (
          SELECT 1 FROM aud_suplencia_rol sr
          WHERE sr.usuario_suplente_id = NEW.usuario_id
            AND sr.rol_titular_id = ur.rol_id
            AND sr.rol_suplido_id = NEW.rol_id
            AND sr.desde <= NEW.desde
            AND (
              (sr.estado = 'VIGENTE' AND sr.hasta >= NEW.hasta)
              OR (sr.estado IN ('FINALIZADA', 'REVOCADA') AND (OLD.hasta IS NULL OR NEW.hasta <= OLD.hasta) AND NEW.hasta <= sr.fecha_cierre)
            )
        ))
      OR
      (NEW.rol_id = '4c87f77b-deed-55a2-ac01-f70f80e03581' AND ur.rol_id = '3907235b-8e5f-5c1a-9303-cf24aa7c4dbd' AND ur.hasta IS NOT NULL
        AND EXISTS (
          SELECT 1 FROM aud_suplencia_rol sr
          WHERE sr.usuario_suplente_id = NEW.usuario_id
            AND sr.rol_titular_id = NEW.rol_id
            AND sr.rol_suplido_id = ur.rol_id
            AND sr.desde <= ur.desde
            AND (
              (sr.estado = 'VIGENTE' AND sr.hasta >= ur.hasta)
              OR (sr.estado IN ('FINALIZADA', 'REVOCADA') AND ur.hasta <= COALESCE(sr.fecha_cierre, sr.hasta))
            )
        ))
    ))
BEGIN SELECT RAISE(ABORT, 'E-AUD-013: aud_usuario_rol: el cambio deja al usuario con un rol incompatible en el mismo periodo'); END;

CREATE TRIGGER trg_tes_arqueo_caja__testigo_exigido BEFORE INSERT ON tes_arqueo_caja
WHEN NEW.testigo_id IS NULL AND (NEW.tipo = 'SORPRESIVO' OR (SELECT exige_testigo_arqueo FROM reg_institucion LIMIT 1) IS NOT 0)
BEGIN SELECT RAISE(ABORT, 'E-TES-007: tes_arqueo_caja: la caja exige testigo del arqueo (el sorpresivo siempre lo lleva)'); END;

CREATE TRIGGER trg_reg_vinculo_comun__tipo_entidad BEFORE INSERT ON reg_vinculo_comun
WHEN ((SELECT tipo_entidad FROM reg_institucion WHERE institucion_id = NEW.institucion_id) = 'COMUNAL') <> (NEW.tipo = 'GEOGRAFICO')
BEGIN SELECT RAISE(ABORT, 'E-REG-002: reg_vinculo_comun: la caja comunal tiene vinculo geografico y la caja de ahorro gremial, institucional, laboral, familiar o barrial (SEPS-2025-0148 Arts. 4 y 5)'); END;

CREATE TRIGGER trg_cre_credito__tasa_maxima_desembolso BEFORE UPDATE OF producto_id, fecha_desembolso, tasa_maxima_aplicada, tasa_efectiva_anual ON cre_credito
WHEN NEW.fecha_desembolso IS NOT NULL AND (
  (SELECT tm.tasa_efectiva_maxima FROM cre_tasa_maxima tm JOIN cre_producto_credito p ON p.segmento_id = tm.segmento_id
   WHERE p.producto_id = NEW.producto_id AND tm.vigente_desde <= NEW.fecha_desembolso AND (tm.vigente_hasta IS NULL OR tm.vigente_hasta >= NEW.fecha_desembolso)
   ORDER BY tm.vigente_desde DESC LIMIT 1) IS NULL
  OR NEW.tasa_maxima_aplicada IS NULL
  OR NEW.tasa_maxima_aplicada <> (SELECT tm.tasa_efectiva_maxima FROM cre_tasa_maxima tm JOIN cre_producto_credito p ON p.segmento_id = tm.segmento_id
   WHERE p.producto_id = NEW.producto_id AND tm.vigente_desde <= NEW.fecha_desembolso AND (tm.vigente_hasta IS NULL OR tm.vigente_hasta >= NEW.fecha_desembolso)
   ORDER BY tm.vigente_desde DESC LIMIT 1)
  OR NEW.tasa_efectiva_anual > NEW.tasa_maxima_aplicada)
BEGIN SELECT RAISE(ABORT, 'E-CRE-001: cre_credito: al desembolsar, debe existir tasa maxima vigente del segmento y la tasa efectiva no puede superarla (Libro I Cap. XI Arts. 9 y 12)'); END;

CREATE TRIGGER trg_cre_credito__tasa_maxima_alta BEFORE INSERT ON cre_credito
WHEN NEW.fecha_desembolso IS NOT NULL AND (
  (SELECT tm.tasa_efectiva_maxima FROM cre_tasa_maxima tm JOIN cre_producto_credito p ON p.segmento_id = tm.segmento_id
   WHERE p.producto_id = NEW.producto_id AND tm.vigente_desde <= NEW.fecha_desembolso AND (tm.vigente_hasta IS NULL OR tm.vigente_hasta >= NEW.fecha_desembolso)
   ORDER BY tm.vigente_desde DESC LIMIT 1) IS NULL
  OR NEW.tasa_maxima_aplicada IS NULL
  OR NEW.tasa_maxima_aplicada <> (SELECT tm.tasa_efectiva_maxima FROM cre_tasa_maxima tm JOIN cre_producto_credito p ON p.segmento_id = tm.segmento_id
   WHERE p.producto_id = NEW.producto_id AND tm.vigente_desde <= NEW.fecha_desembolso AND (tm.vigente_hasta IS NULL OR tm.vigente_hasta >= NEW.fecha_desembolso)
   ORDER BY tm.vigente_desde DESC LIMIT 1)
  OR NEW.tasa_efectiva_anual > NEW.tasa_maxima_aplicada)
BEGIN SELECT RAISE(ABORT, 'E-CRE-002: cre_credito: al desembolsar, debe existir tasa maxima vigente del segmento y la tasa efectiva no puede superarla (Libro I Cap. XI Arts. 9 y 12)'); END;

CREATE TRIGGER trg_cre_cargo_credito__sin_anatocismo BEFORE INSERT ON cre_cargo_credito
WHEN NEW.base_capital_vencido > (SELECT capital - capital_pagado FROM cre_cuota_credito WHERE cuota_id = NEW.cuota_id)
BEGIN SELECT RAISE(ABORT, 'E-CRE-003: cre_cargo_credito: la mora se liquida solo sobre el capital vencido de la cuota, nunca sobre intereses (Libro I Cap. XI Art. 37; COMYF Art. 130)'); END;

CREATE TRIGGER trg_pla_alerta_lavado__oficial_vigente BEFORE INSERT ON pla_alerta_lavado
WHEN (SELECT fecha_separacion FROM pla_oficial_cumplimiento WHERE oficial_id = NEW.oficial_id) IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-PLA-001: pla_alerta_lavado: la alerta se asigna al oficial de cumplimiento vigente, no a uno separado'); END;

CREATE TRIGGER trg_reg_parametro_normativo__articulo_vigente BEFORE INSERT ON reg_parametro_normativo
WHEN (SELECT estado_vigencia FROM reg_articulo_norma WHERE articulo_id = NEW.articulo_id) = 'DEROGADO'
BEGIN SELECT RAISE(ABORT, 'E-REG-003: reg_parametro_normativo: el articulo que lo fundamenta esta derogado'); END;

CREATE TRIGGER trg_reg_articulo_norma__derogar_sin_parametros BEFORE UPDATE OF estado_vigencia ON reg_articulo_norma
WHEN NEW.estado_vigencia = 'DEROGADO' AND EXISTS (SELECT 1 FROM reg_parametro_normativo p WHERE p.articulo_id = NEW.articulo_id AND (p.vigente_hasta IS NULL OR p.vigente_hasta >= NEW.fecha_derogacion))
BEGIN SELECT RAISE(ABORT, 'E-REG-004: reg_articulo_norma: cierre antes la vigencia de los parametros que fundamenta'); END;

CREATE TRIGGER trg_pla_oficial_cumplimiento__uno_vigente BEFORE INSERT ON pla_oficial_cumplimiento
WHEN NEW.fecha_separacion IS NULL AND EXISTS (SELECT 1 FROM pla_oficial_cumplimiento WHERE fecha_separacion IS NULL)
BEGIN SELECT RAISE(ABORT, 'E-PLA-002: pla_oficial_cumplimiento: registre antes la separacion del oficial vigente; hay un solo oficial vigente (SEPS-2025-0174 Art. 25)'); END;

CREATE TRIGGER trg_aud_bitacora_auditoria__con_sesion BEFORE INSERT ON aud_bitacora_auditoria
WHEN NEW.sesion_usuario_id IS NULL
  OR (
    NOT EXISTS (
      SELECT 1 FROM aud_sesion_usuario s
      WHERE s.sesion_usuario_id = NEW.sesion_usuario_id
        AND s.resultado = 'EXITO'
        AND s.fin IS NULL
    )
    AND NOT (
      NEW.sesion_usuario_id = '01920000-0000-7000-8000-000000000001'
      AND NOT EXISTS (SELECT 1 FROM aud_sesion_usuario)
    )
  )
BEGIN SELECT RAISE(ABORT, 'E-AUD-014: aud_bitacora_auditoria: toda escritura necesita una sesion activa valida con resultado EXITO y fin NULL (ctx_sesion)'); END;

CREATE TRIGGER trg_cre_credito_origen__mismo_socio BEFORE INSERT ON cre_credito_origen
WHEN (SELECT socio_id FROM cre_credito WHERE credito_id = NEW.credito_id) IS NOT (SELECT socio_id FROM cre_credito WHERE credito_id = NEW.credito_anterior_id)
BEGIN SELECT RAISE(ABORT, 'E-CRE-004: cre_credito_origen: la operacion anterior debe ser del mismo socio (C01 V20.0)'); END;

CREATE TRIGGER trg_aho_movimiento_ahorro__secuencia BEFORE INSERT ON aho_movimiento_ahorro
WHEN NEW.secuencia_movimiento <= COALESCE((SELECT max(m.secuencia_movimiento) FROM aho_movimiento_ahorro m WHERE m.cuenta_ahorro_id = NEW.cuenta_ahorro_id), 0)
BEGIN SELECT RAISE(ABORT, 'E-AHO-003: aho_movimiento_ahorro: secuencia_movimiento debe ser estrictamente creciente por cuenta'); END;

CREATE TRIGGER trg_aho_movimiento_ahorro__saldo_resultante BEFORE INSERT ON aho_movimiento_ahorro
WHEN NEW.saldo_resultante IS NOT COALESCE((SELECT m.saldo_resultante FROM aho_movimiento_ahorro m
  WHERE m.cuenta_ahorro_id = NEW.cuenta_ahorro_id ORDER BY m.secuencia_movimiento DESC LIMIT 1), 0)
  + CASE NEW.naturaleza WHEN 'C' THEN NEW.valor ELSE -NEW.valor END
BEGIN SELECT RAISE(ABORT, 'E-AHO-004: aho_movimiento_ahorro: el saldo resultante es el saldo anterior de la cuenta mas o menos el valor; un retiro no puede dejarlo negativo'); END;

CREATE TRIGGER trg_tes_turno_caja__un_turno_por_caja BEFORE INSERT ON tes_turno_caja
WHEN NEW.estado = 'ABIERTO' AND EXISTS (SELECT 1 FROM tes_turno_caja t WHERE t.caja_id = NEW.caja_id AND t.estado = 'ABIERTO')
BEGIN SELECT RAISE(ABORT, 'E-TES-008: tes_turno_caja: la caja ya tiene un turno abierto'); END;

CREATE TRIGGER trg_tes_turno_caja__un_turno_por_cajero BEFORE INSERT ON tes_turno_caja
WHEN NEW.estado = 'ABIERTO' AND EXISTS (SELECT 1 FROM tes_turno_caja t WHERE t.cajero_id = NEW.cajero_id AND t.estado = 'ABIERTO')
BEGIN SELECT RAISE(ABORT, 'E-TES-009: tes_turno_caja: el cajero ya tiene un turno abierto en otra caja'); END;

CREATE TRIGGER trg_aho_movimiento_ahorro__cuenta_cancelada BEFORE INSERT ON aho_movimiento_ahorro
WHEN (SELECT estado FROM aho_cuenta_ahorro WHERE cuenta_ahorro_id = NEW.cuenta_ahorro_id) = 'CANCELADA'
BEGIN SELECT RAISE(ABORT, 'E-AHO-007: aho_movimiento_ahorro: una cuenta cancelada no recibe movimientos'); END;

CREATE TRIGGER trg_con_asiento_contable__fecha_en_periodo BEFORE INSERT ON con_asiento_contable
WHEN NOT EXISTS (SELECT 1 FROM con_periodo_contable p JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id
  WHERE p.periodo_contable_id = NEW.periodo_contable_id
    AND CAST(strftime('%Y', NEW.fecha) AS INTEGER) = e.anio AND CAST(strftime('%m', NEW.fecha) AS INTEGER) = p.mes)
BEGIN SELECT RAISE(ABORT, 'E-CON-017: con_asiento_contable: la fecha del asiento debe caer en el mes y el ejercicio de su periodo contable'); END;

CREATE TRIGGER trg_tes_transaccion__tipo_permitido BEFORE INSERT ON tes_transaccion
WHEN (SELECT permitida_norma FROM tes_tipo_transaccion WHERE tipo_id = NEW.tipo_id) IS NOT 1
BEGIN SELECT RAISE(ABORT, 'E-TES-010: tes_transaccion: operacion no permitida por la JPRF (Art. 316)'); END;

CREATE TRIGGER trg_cre_politica_provision__dentro_rango BEFORE INSERT ON cre_politica_provision
WHEN NOT EXISTS (SELECT 1 FROM cre_matriz_calificacion m WHERE m.matriz_calificacion_id = NEW.matriz_calificacion_id
  AND NEW.pct_provision BETWEEN m.pct_minimo AND m.pct_maximo AND NEW.vigente_desde >= m.vigente_desde
  AND (m.vigente_hasta IS NULL OR NEW.vigente_desde <= m.vigente_hasta))
BEGIN SELECT RAISE(ABORT, 'E-CRE-005: cre_politica_provision: porcentaje fuera del rango de la banda o banda no vigente (Art. 60)'); END;

CREATE TRIGGER trg_cre_corte_credito__banda_insert BEFORE INSERT ON cre_corte_credito
WHEN NEW.forma_cancelacion IS NULL AND NOT EXISTS (
  SELECT 1 FROM cre_politica_provision p JOIN cre_matriz_calificacion m ON m.matriz_calificacion_id = p.matriz_calificacion_id
  JOIN cre_credito c ON c.credito_id = NEW.credito_id JOIN cre_producto_credito pc ON pc.producto_id = c.producto_id
  WHERE p.politica_provision_id = NEW.politica_provision_id AND m.tipo_activo = 'CARTERA' AND m.segmento_id = pc.segmento_id
    AND m.categoria = NEW.categoria
    AND (NEW.valor_castigado > 0 OR NEW.dias_mora BETWEEN m.dias_desde AND COALESCE(m.dias_hasta, 1000000))
    AND p.vigente_desde <= NEW.fecha_corte AND (p.vigente_hasta IS NULL OR p.vigente_hasta >= NEW.fecha_corte))
BEGIN SELECT RAISE(ABORT, 'E-CRE-006: cre_corte_credito: la categoria no corresponde al segmento y a los dias de mora, o la politica no esta vigente (Art. 44; C02 V20.0)'); END;

CREATE TRIGGER trg_cre_calificacion_activo__banda_insert BEFORE INSERT ON cre_calificacion_activo
WHEN NOT EXISTS (
  SELECT 1 FROM cre_politica_provision p JOIN cre_matriz_calificacion m ON m.matriz_calificacion_id = p.matriz_calificacion_id
  WHERE p.politica_provision_id = NEW.politica_provision_id AND m.tipo_activo = NEW.tipo_activo AND m.categoria = NEW.categoria
    AND (m.metodo <> 'DIAS_MORA' OR NEW.dias_mora BETWEEN m.dias_desde AND COALESCE(m.dias_hasta, 1000000) OR (NEW.fecha_exigibilidad IS NULL AND m.categoria = 'E'))
    AND p.vigente_desde <= NEW.fecha_corte AND (p.vigente_hasta IS NULL OR p.vigente_hasta >= NEW.fecha_corte))
BEGIN SELECT RAISE(ABORT, 'E-CRE-007: cre_calificacion_activo: la categoria no corresponde al tipo de activo y a los dias de mora, o la politica no esta vigente (Arts. 46, 63, 65, 67)'); END;

CREATE TRIGGER trg_cre_corte_credito__banda_update BEFORE UPDATE OF categoria, dias_mora, politica_provision_id, valor_castigado, forma_cancelacion ON cre_corte_credito
WHEN NEW.forma_cancelacion IS NULL AND NOT EXISTS (
  SELECT 1 FROM cre_politica_provision p JOIN cre_matriz_calificacion m ON m.matriz_calificacion_id = p.matriz_calificacion_id
  JOIN cre_credito c ON c.credito_id = NEW.credito_id JOIN cre_producto_credito pc ON pc.producto_id = c.producto_id
  WHERE p.politica_provision_id = NEW.politica_provision_id AND m.tipo_activo = 'CARTERA' AND m.segmento_id = pc.segmento_id
    AND m.categoria = NEW.categoria
    AND (NEW.valor_castigado > 0 OR NEW.dias_mora BETWEEN m.dias_desde AND COALESCE(m.dias_hasta, 1000000))
    AND p.vigente_desde <= NEW.fecha_corte AND (p.vigente_hasta IS NULL OR p.vigente_hasta >= NEW.fecha_corte))
BEGIN SELECT RAISE(ABORT, 'E-CRE-008: cre_corte_credito: la categoria no corresponde al segmento y a los dias de mora, o la politica no esta vigente (Art. 44; C02 V20.0)'); END;

CREATE TRIGGER trg_cre_calificacion_activo__banda_update BEFORE UPDATE OF categoria, dias_mora, politica_provision_id, tipo_activo ON cre_calificacion_activo
WHEN NOT EXISTS (
  SELECT 1 FROM cre_politica_provision p JOIN cre_matriz_calificacion m ON m.matriz_calificacion_id = p.matriz_calificacion_id
  WHERE p.politica_provision_id = NEW.politica_provision_id AND m.tipo_activo = NEW.tipo_activo AND m.categoria = NEW.categoria
    AND (m.metodo <> 'DIAS_MORA' OR NEW.dias_mora BETWEEN m.dias_desde AND COALESCE(m.dias_hasta, 1000000) OR (NEW.fecha_exigibilidad IS NULL AND m.categoria = 'E'))
    AND p.vigente_desde <= NEW.fecha_corte AND (p.vigente_hasta IS NULL OR p.vigente_hasta >= NEW.fecha_corte))
BEGIN SELECT RAISE(ABORT, 'E-CRE-009: cre_calificacion_activo: la categoria no corresponde al tipo de activo y a los dias de mora, o la politica no esta vigente (Arts. 46, 63, 65, 67)'); END;

CREATE TRIGGER trg_cre_informe_calificacion__estado_inicial BEFORE INSERT ON cre_informe_calificacion
WHEN NEW.estado <> 'BORRADOR' OR NEW.resolucion_directivo_id IS NOT NULL OR NEW.resolucion_control_id IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-CRE-010: cre_informe_calificacion: todo informe nace en estado BORRADOR sin resoluciones asignadas'); END;

CREATE TRIGGER trg_cre_informe_calificacion__estado BEFORE UPDATE OF estado ON cre_informe_calificacion
WHEN NOT ((OLD.estado = 'BORRADOR' AND NEW.estado = 'APROBADO') OR (OLD.estado = 'APROBADO' AND NEW.estado = 'PRESENTADO') OR OLD.estado = NEW.estado)
BEGIN SELECT RAISE(ABORT, 'E-CRE-011: cre_informe_calificacion: transicion de estado no permitida'); END;

CREATE TRIGGER trg_cre_informe_calificacion__congelado BEFORE UPDATE OF firmado_representante, resolucion_directivo_id, resolucion_control_id, archivo_id, asiento_id, recomendaciones ON cre_informe_calificacion
WHEN OLD.estado <> 'BORRADOR'
BEGIN SELECT RAISE(ABORT, 'E-CRE-012: cre_informe_calificacion: un informe aprobado no se modifica'); END;

CREATE TRIGGER trg_cre_informe_calificacion__organos BEFORE UPDATE OF resolucion_directivo_id, resolucion_control_id ON cre_informe_calificacion
WHEN (NEW.resolucion_directivo_id IS NOT NULL AND (SELECT o.tipo FROM gob_resolucion_organo r JOIN gob_sesion s ON s.sesion_id = r.sesion_id JOIN gob_organo o ON o.organo_id = s.organo_id WHERE r.resolucion_id = NEW.resolucion_directivo_id) IS NOT 'DIRECTIVO')
  OR (NEW.resolucion_control_id IS NOT NULL AND (SELECT o.tipo FROM gob_resolucion_organo r JOIN gob_sesion s ON s.sesion_id = r.sesion_id JOIN gob_organo o ON o.organo_id = s.organo_id WHERE r.resolucion_id = NEW.resolucion_control_id) IS NOT 'CONTROL')
BEGIN SELECT RAISE(ABORT, 'E-CRE-013: cre_informe_calificacion: cada resolucion debe ser del organo que corresponde (Disposicion General Segunda)'); END;

CREATE TRIGGER trg_reg_historial_grupo__segmento_g3 BEFORE INSERT ON reg_historial_grupo
WHEN ((SELECT codigo FROM reg_grupo_caja WHERE grupo_id = NEW.grupo_id) = 'G3') <> (NEW.segmento_sfps IS NOT NULL)
BEGIN SELECT RAISE(ABORT, 'E-REG-005: reg_historial_grupo: el segmento de la JPRF-F-2023-074 se registra solo, y siempre, en el grupo 3 (SEPS 0174 DG 1.a)'); END;

CREATE TRIGGER trg_reg_historial_grupo__grupo_por_activos BEFORE INSERT ON reg_historial_grupo
WHEN NOT EXISTS (SELECT 1 FROM reg_grupo_caja g WHERE g.grupo_id = NEW.grupo_id AND NEW.activos_totales >= g.activos_desde
  AND (g.activos_hasta IS NULL OR NEW.activos_totales <= g.activos_hasta))
BEGIN SELECT RAISE(ABORT, 'E-REG-006: reg_historial_grupo: el grupo no corresponde a los activos totales (SEPS 0148 Art. 14)'); END;

CREATE TRIGGER trg_gob_verificacion_requisito__cargo BEFORE INSERT ON gob_verificacion_requisito
WHEN NOT EXISTS (SELECT 1 FROM gob_dignatario d JOIN gob_organo o ON o.organo_id = d.organo_id JOIN reg_requisito_cargo r ON r.requisito_id = NEW.requisito_id
  WHERE d.dignatario_id = NEW.dignatario_id AND ((r.cargo = 'REPRESENTANTE_LEGAL' AND d.cargo = 'REPRESENTANTE_LEGAL') OR (r.cargo = 'VOCAL' AND o.tipo IN ('DIRECTIVO', 'CONTROL') AND d.cargo IN ('PRESIDENTE', 'VICEPRESIDENTE', 'SECRETARIO', 'VOCAL')))
    AND r.vigente_desde <= NEW.fecha AND (r.vigente_hasta IS NULL OR r.vigente_hasta >= NEW.fecha))
BEGIN SELECT RAISE(ABORT, 'E-GOB-001: gob_verificacion_requisito: el requisito no corresponde al cargo del dignatario o no esta vigente a la fecha'); END;

CREATE TRIGGER trg_cre_informe_calificacion__cobertura_100 BEFORE UPDATE OF estado ON cre_informe_calificacion
WHEN NEW.estado = 'APROBADO' AND OLD.estado = 'BORRADOR'
  AND (SELECT COALESCE(sum(ajuste_requerido), 0) FROM cre_informe_calificacion_linea WHERE informe_calificacion_id = NEW.informe_calificacion_id) > 0
  AND NOT EXISTS (SELECT 1 FROM con_asiento_contable a WHERE a.asiento_id = NEW.asiento_id AND a.estado = 'APROBADO' AND a.tipo = 'PROVISION'
    AND a.total_debe >= (SELECT sum(ajuste_requerido) FROM cre_informe_calificacion_linea WHERE informe_calificacion_id = NEW.informe_calificacion_id))
BEGIN SELECT RAISE(ABORT, 'E-CRE-014: cre_informe_calificacion: cada categoria debe cubrir el 100 % de su provision minima; falta el asiento de provision aprobado por la suma de los ajustes'); END;

CREATE TRIGGER trg_cre_calificacion_activo__antiguo_e BEFORE INSERT ON cre_calificacion_activo
WHEN NEW.tipo_activo IN ('CUENTA_POR_COBRAR', 'OTRO_ACTIVO')
  AND (NEW.fecha_exigibilidad IS NULL OR NEW.dias_mora > (SELECT valor FROM reg_parametro_normativo WHERE codigo = 'DIAS_ALERTA_CASTIGO'
       AND vigente_desde <= NEW.fecha_corte AND (vigente_hasta IS NULL OR vigente_hasta >= NEW.fecha_corte)))
  AND NOT (NEW.categoria = 'E' AND NEW.provision_constituida = NEW.saldo)
BEGIN SELECT RAISE(ABORT, 'E-CRE-015: cre_calificacion_activo: sin fecha de vencimiento o con mas de DIAS_ALERTA_CASTIGO dias va en E con provision total y se castiga'); END;

CREATE TRIGGER trg_rep_reporte_emitido_linea__generado BEFORE INSERT ON rep_reporte_emitido_linea
WHEN (SELECT estado FROM rep_reporte_emitido WHERE reporte_emitido_id = NEW.reporte_emitido_id) IS NOT 'GENERADO'
BEGIN SELECT RAISE(ABORT, 'E-REP-001: rep_reporte_emitido_linea: solo se agregan renglones a una emision recien generada'); END;

CREATE TRIGGER trg_rep_reporte_emitido__estado_inicial BEFORE INSERT ON rep_reporte_emitido
WHEN NEW.estado <> 'GENERADO' OR NEW.firmado_contador IS NOT NULL OR NEW.firmado_representante IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-REP-002: rep_reporte_emitido: toda emision nace en estado GENERADO y sin firmantes'); END;

CREATE TRIGGER trg_rep_reporte_emitido__firmantes_distintos BEFORE UPDATE OF estado, firmado_contador, firmado_representante ON rep_reporte_emitido
WHEN NEW.firmado_contador IS NOT NULL AND NEW.firmado_representante IS NOT NULL
  AND (SELECT u.persona_id FROM aud_usuario u WHERE u.usuario_id = NEW.firmado_contador)
    = (SELECT s.persona_id FROM gob_dignatario d JOIN per_socio s ON s.socio_id = d.socio_id WHERE d.dignatario_id = NEW.firmado_representante)
BEGIN SELECT RAISE(ABORT, 'E-REP-003: rep_reporte_emitido: el contador y el representante legal firmantes deben ser personas distintas'); END;

CREATE TRIGGER trg_rep_reporte_emitido__estado BEFORE UPDATE OF estado ON rep_reporte_emitido
WHEN NOT (OLD.estado = NEW.estado
  OR (OLD.estado = 'GENERADO' AND NEW.estado = 'VALIDADO')
  OR (OLD.estado = 'VALIDADO' AND NEW.estado IN ('FIRMADO', 'ENVIADO'))
  OR (OLD.estado = 'ENVIADO' AND NEW.estado IN ('ACEPTADO', 'RECHAZADO'))
  OR (OLD.estado IN ('FIRMADO', 'ACEPTADO', 'RECHAZADO') AND NEW.estado = 'REEMPLAZADO'))
BEGIN SELECT RAISE(ABORT, 'E-REP-004: rep_reporte_emitido: transicion de estado no permitida'); END;

CREATE TRIGGER trg_rep_reporte_emitido__firma_congelada BEFORE UPDATE OF firmado_contador, firmado_representante ON rep_reporte_emitido
WHEN OLD.estado NOT IN ('GENERADO', 'VALIDADO')
BEGIN SELECT RAISE(ABORT, 'E-REP-005: rep_reporte_emitido: una emision firmada no cambia de firmantes'); END;

CREATE TRIGGER trg_rep_reporte_emitido__cuadre BEFORE UPDATE OF estado ON rep_reporte_emitido
WHEN NEW.estado = 'VALIDADO' AND OLD.estado = 'GENERADO'
  AND EXISTS (SELECT 1 FROM rep_reporte_emitido_linea l WHERE l.reporte_emitido_id = NEW.reporte_emitido_id AND l.tipo = 'CUADRE' AND l.resultado = 'NO_CUADRA')
BEGIN SELECT RAISE(ABORT, 'E-REP-006: rep_reporte_emitido: ninguna estructura se valida si algun cuadre contra la contabilidad no cuadra'); END;

CREATE TRIGGER trg_rep_reporte_emitido__dependencia BEFORE UPDATE OF estado ON rep_reporte_emitido
WHEN NEW.estado = 'ENVIADO' AND NEW.estructura_id IS NOT NULL
  AND (SELECT requiere_estructura_id FROM rep_estructura_reporte WHERE estructura_id = NEW.estructura_id) IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM rep_reporte_emitido r WHERE r.fecha_corte = NEW.fecha_corte AND r.estado = 'ACEPTADO'
    AND r.estructura_id = (SELECT requiere_estructura_id FROM rep_estructura_reporte WHERE estructura_id = NEW.estructura_id))
BEGIN SELECT RAISE(ABORT, 'E-REP-007: rep_reporte_emitido: la estructura requerida del mismo corte debe estar aceptada antes de enviar esta'); END;

CREATE TRIGGER trg_rep_reporte_emitido__version BEFORE INSERT ON rep_reporte_emitido
WHEN NEW.reemplaza_emision_id IS NOT NULL AND NOT EXISTS (SELECT 1 FROM rep_reporte_emitido o WHERE o.reporte_emitido_id = NEW.reemplaza_emision_id
  AND o.version + 1 = NEW.version AND o.tipo = NEW.tipo AND o.fecha_corte = NEW.fecha_corte
  AND o.estructura_id IS NEW.estructura_id AND o.tipo_estado IS NEW.tipo_estado)
BEGIN SELECT RAISE(ABORT, 'E-REP-008: rep_reporte_emitido: un reemplazo es del mismo reporte y corte, con la version siguiente'); END;

CREATE TRIGGER trg_rep_reporte_emitido__marca_reemplazada AFTER INSERT ON rep_reporte_emitido
WHEN NEW.reemplaza_emision_id IS NOT NULL
BEGIN UPDATE rep_reporte_emitido SET estado = 'REEMPLAZADO' WHERE reporte_emitido_id = NEW.reemplaza_emision_id; END;

CREATE TRIGGER trg_cre_informe_calificacion_linea__borrador BEFORE INSERT ON cre_informe_calificacion_linea
WHEN (SELECT estado FROM cre_informe_calificacion WHERE informe_calificacion_id = NEW.informe_calificacion_id) IS NOT 'BORRADOR'
BEGIN SELECT RAISE(ABORT, 'E-CRE-016: cre_informe_calificacion_linea: solo se agregan renglones a un informe en borrador'); END;

CREATE TRIGGER trg_con_rol_pagos__estado BEFORE UPDATE OF estado ON con_rol_pagos
WHEN NOT ((OLD.estado = 'BORRADOR' AND NEW.estado = 'APROBADO') OR (OLD.estado = 'APROBADO' AND NEW.estado = 'PAGADO') OR OLD.estado = NEW.estado)
BEGIN SELECT RAISE(ABORT, 'E-CON-018: con_rol_pagos: transicion de estado no permitida'); END;

CREATE TRIGGER trg_con_rol_pagos__aprobado_congelado BEFORE UPDATE OF aprobado_por ON con_rol_pagos
WHEN OLD.estado <> 'BORRADOR'
BEGIN SELECT RAISE(ABORT, 'E-CON-019: con_rol_pagos: un rol aprobado no cambia de aprobador'); END;

CREATE TRIGGER trg_con_rol_pagos_detalle__borrador BEFORE INSERT ON con_rol_pagos_detalle
WHEN (SELECT estado FROM con_rol_pagos WHERE rol_pagos_id = NEW.rol_pagos_id) IS NOT 'BORRADOR'
BEGIN SELECT RAISE(ABORT, 'E-CON-020: con_rol_pagos_detalle: solo se agregan lineas a un rol en borrador'); END;

CREATE TRIGGER trg_aho_interes_ahorro_diario__base_360 BEFORE INSERT ON aho_interes_ahorro_diario
WHEN NEW.base_dias IS NOT (SELECT valor FROM reg_parametro_normativo WHERE codigo = 'BASE_DIAS_ANIO'
  AND vigente_desde <= NEW.fecha AND (vigente_hasta IS NULL OR vigente_hasta >= NEW.fecha))
BEGIN SELECT RAISE(ABORT, 'E-AHO-008: aho_interes_ahorro_diario: la base de dias debe ser la del parametro BASE_DIAS_ANIO vigente (Codificacion JPRF L. I Cap. X Art. 45)'); END;

CREATE TRIGGER trg_tes_arqueo_caja__testigo_distinto BEFORE INSERT ON tes_arqueo_caja
WHEN NEW.turno_id IS NOT NULL AND NEW.testigo_id = (SELECT cajero_id FROM tes_turno_caja WHERE turno_id = NEW.turno_id)
BEGIN SELECT RAISE(ABORT, 'E-TES-011: tes_arqueo_caja: el testigo no puede ser el cajero del turno'); END;

CREATE TRIGGER trg_aud_suplencia_rol__estado_insert BEFORE INSERT ON aud_suplencia_rol
WHEN NEW.estado <> 'VIGENTE'
BEGIN SELECT RAISE(ABORT, 'E-AUD-015: aud_suplencia_rol: la suplencia solo puede registrarse en estado VIGENTE'); END;

CREATE TRIGGER trg_aud_suplencia_rol__transicion_estado BEFORE UPDATE ON aud_suplencia_rol
WHEN OLD.estado <> 'VIGENTE'
  OR NEW.estado NOT IN ('FINALIZADA', 'REVOCADA')
  OR NEW.fecha_cierre IS NULL
  OR NEW.fecha_cierre < OLD.desde
  OR NEW.usuario_suplente_id IS NOT OLD.usuario_suplente_id
  OR NEW.rol_titular_id IS NOT OLD.rol_titular_id
  OR NEW.rol_suplido_id IS NOT OLD.rol_suplido_id
  OR NEW.resolucion_organo_control_id IS NOT OLD.resolucion_organo_control_id
  OR NEW.desde IS NOT OLD.desde
  OR NEW.hasta IS NOT OLD.hasta
  OR NEW.motivo IS NOT OLD.motivo
  OR NEW.registrado_por IS NOT OLD.registrado_por
BEGIN SELECT RAISE(ABORT, 'E-AUD-016: aud_suplencia_rol: solo se admite cerrar o revocar una suplencia VIGENTE con fecha_cierre >= desde sin alterar sus datos aprobados'); END;

CREATE TRIGGER trg_aud_suplencia_rol__cierre_atomico_rol AFTER UPDATE OF estado, fecha_cierre ON aud_suplencia_rol
WHEN OLD.estado = 'VIGENTE' AND NEW.estado IN ('FINALIZADA', 'REVOCADA')
BEGIN
  UPDATE aud_usuario_rol
  SET hasta = NEW.fecha_cierre
  WHERE usuario_id = NEW.usuario_suplente_id
    AND rol_id = NEW.rol_suplido_id
    AND desde >= NEW.desde
    AND desde <= NEW.fecha_cierre
    AND (hasta IS NULL OR hasta > NEW.fecha_cierre);
END;

CREATE TRIGGER trg_reg_parametro_normativo__tope_suplencia_oc_ins BEFORE INSERT ON reg_parametro_normativo
WHEN NEW.codigo = 'PLAZO_SUPLENCIA_OC' AND NEW.valor > 30
BEGIN SELECT RAISE(ABORT, 'E-REG-007: reg_parametro_normativo: PLAZO_SUPLENCIA_OC no puede superar el tope legal de 30 dias termino (SEPS-2025-0174 Art. 25)'); END;

CREATE TRIGGER trg_reg_parametro_normativo__tope_suplencia_oc_upd BEFORE UPDATE OF codigo, valor ON reg_parametro_normativo
WHEN NEW.codigo = 'PLAZO_SUPLENCIA_OC' AND NEW.valor > 30
BEGIN SELECT RAISE(ABORT, 'E-REG-008: reg_parametro_normativo: PLAZO_SUPLENCIA_OC no puede superar el tope legal de 30 dias termino (SEPS-2025-0174 Art. 25)'); END;

CREATE TRIGGER trg_aud_suplencia_rol__solo_rep_legal_oc BEFORE INSERT ON aud_suplencia_rol
WHEN NEW.rol_titular_id <> '4c87f77b-deed-55a2-ac01-f70f80e03581'
  OR NEW.rol_suplido_id <> '3907235b-8e5f-5c1a-9303-cf24aa7c4dbd'
  OR NOT EXISTS (
    SELECT 1 FROM aud_usuario_rol ur
    WHERE ur.usuario_id = NEW.usuario_suplente_id
      AND ur.rol_id = '4c87f77b-deed-55a2-ac01-f70f80e03581'
      AND ur.desde <= NEW.desde
      AND COALESCE(ur.hasta, '9999-12-31') >= NEW.hasta
  )
  OR NEW.registrado_por IS NOT NEW.usuario_suplente_id
BEGIN SELECT RAISE(ABORT, 'E-AUD-017: aud_suplencia_rol: la suplencia temporal solo aplica al Representante Legal vigente asumiendo Oficial de Cumplimiento y la registra el propio Representante Legal (SEPS-2025-0174 Arts. 24 num. 4 y 25)'); END;

CREATE TRIGGER trg_aud_suplencia_rol__plazo_maximo BEFORE INSERT ON aud_suplencia_rol
WHEN (SELECT valor FROM reg_parametro_normativo
      WHERE codigo = 'PLAZO_SUPLENCIA_OC'
        AND vigente_desde <= NEW.desde
        AND (vigente_hasta IS NULL OR vigente_hasta >= NEW.desde)
      ORDER BY vigente_desde DESC LIMIT 1) IS NULL
  OR ((((CAST(julianday(NEW.hasta) - julianday(NEW.desde) AS INTEGER) + 1) / 7) * 5 + ((CAST(julianday(NEW.hasta) - julianday(NEW.desde) AS INTEGER) + 1) % 7) - (CASE WHEN ((CAST(julianday(NEW.hasta) - julianday(NEW.desde) AS INTEGER) + 1) % 7) = 0 THEN 0 WHEN CAST(strftime('%w', NEW.desde) AS INTEGER) = 0 THEN 1 WHEN CAST(strftime('%w', NEW.desde) AS INTEGER) = 6 THEN CASE WHEN ((CAST(julianday(NEW.hasta) - julianday(NEW.desde) AS INTEGER) + 1) % 7) >= 2 THEN 2 ELSE 1 END WHEN CAST(strftime('%w', NEW.desde) AS INTEGER) + ((CAST(julianday(NEW.hasta) - julianday(NEW.desde) AS INTEGER) + 1) % 7) > 7 THEN 2 WHEN CAST(strftime('%w', NEW.desde) AS INTEGER) + ((CAST(julianday(NEW.hasta) - julianday(NEW.desde) AS INTEGER) + 1) % 7) = 7 THEN 1 ELSE 0 END))
      - (SELECT COUNT(DISTINCT f.fecha) FROM reg_feriado f
         WHERE f.fecha BETWEEN NEW.desde AND NEW.hasta
           AND CAST(strftime('%w', f.fecha) AS INTEGER) BETWEEN 1 AND 5
           AND f.vigente_desde <= f.fecha
           AND (f.vigente_hasta IS NULL OR f.vigente_hasta >= f.fecha))) > (
      SELECT valor FROM reg_parametro_normativo
      WHERE codigo = 'PLAZO_SUPLENCIA_OC'
        AND vigente_desde <= NEW.desde
        AND (vigente_hasta IS NULL OR vigente_hasta >= NEW.desde)
      ORDER BY vigente_desde DESC LIMIT 1)
BEGIN SELECT RAISE(ABORT, 'E-AUD-018: aud_suplencia_rol: la duracion excede el parametro vigente PLAZO_SUPLENCIA_OC en dias termino'); END;

CREATE TRIGGER trg_reg_feriado__sin_duplicado_vigente BEFORE INSERT ON reg_feriado
WHEN EXISTS (
  SELECT 1 FROM reg_feriado f
  WHERE f.fecha = NEW.fecha
    AND f.ambito = NEW.ambito
    AND f.vigente_desde <= COALESCE(NEW.vigente_hasta, '9999-12-31')
    AND NEW.vigente_desde <= COALESCE(f.vigente_hasta, '9999-12-31')
)
BEGIN SELECT RAISE(ABORT, 'E-REG-009: reg_feriado: ya existe un feriado vigente para la misma fecha y ambito con vigencia solapada'); END;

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

-- Coherencia temporal normativa (SCRUM-82 CA-11 / T09): ningun parametro puede regir antes que su norma

CREATE TRIGGER trg_reg_parametro_normativo__vigencia_norma_ins BEFORE INSERT ON reg_parametro_normativo
WHEN NEW.vigente_desde < (
  SELECT n.vigente_desde
  FROM reg_articulo_norma a
  JOIN reg_norma n ON n.norma_id = a.norma_id
  WHERE a.articulo_id = NEW.articulo_id
)
BEGIN SELECT RAISE(ABORT, 'E-REG-010: reg_parametro_normativo: vigente_desde no puede ser anterior al vigente_desde de su norma'); END;

CREATE TRIGGER trg_reg_parametro_normativo__vigencia_norma_upd BEFORE UPDATE OF articulo_id, vigente_desde ON reg_parametro_normativo
WHEN NEW.vigente_desde < (
  SELECT n.vigente_desde
  FROM reg_articulo_norma a
  JOIN reg_norma n ON n.norma_id = a.norma_id
  WHERE a.articulo_id = NEW.articulo_id
)
BEGIN SELECT RAISE(ABORT, 'E-REG-011: reg_parametro_normativo: vigente_desde no puede ser anterior al vigente_desde de su norma'); END;

CREATE TRIGGER trg_reg_fecha_operativa__estado_inicial BEFORE INSERT ON reg_fecha_operativa
WHEN NEW.estado <> 'ABIERTA' OR NEW.cerrada_en IS NOT NULL OR NEW.ejecucion_cierre_id IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'E-REG-012: reg_fecha_operativa: toda fecha operativa nace ABIERTA y sin cierre'); END;

CREATE TRIGGER trg_reg_fecha_operativa__transicion_estado BEFORE UPDATE OF estado, cerrada_en, ejecucion_cierre_id ON reg_fecha_operativa
WHEN NOT (
  (OLD.estado = 'ABIERTA' AND NEW.estado = 'EN_CIERRE' AND NEW.cerrada_en IS NULL)
  OR (OLD.estado = 'EN_CIERRE' AND NEW.estado = 'EN_CIERRE' AND NEW.cerrada_en IS NULL)
  OR (OLD.estado = 'EN_CIERRE' AND NEW.estado = 'CERRADA' AND NEW.cerrada_en IS NOT NULL)
)
BEGIN SELECT RAISE(ABORT, 'E-REG-013: reg_fecha_operativa: transicion de estado no permitida'); END;

CREATE TRIGGER trg_tes_transaccion__turno_segun_efectivo BEFORE INSERT ON tes_transaccion
WHEN NEW.turno_id IS NULL AND (SELECT afecta_efectivo FROM tes_tipo_transaccion WHERE tipo_id = NEW.tipo_id) IS 1
BEGIN SELECT RAISE(ABORT, 'E-TES-012: tes_transaccion: las operaciones con efecto en efectivo exigen turno_id'); END;

CREATE TRIGGER trg_tes_transaccion__solicitud_aprobada BEFORE INSERT ON tes_transaccion
WHEN NEW.solicitud_aprobacion_id IS NOT NULL
 AND NOT EXISTS (SELECT 1 FROM aud_solicitud_aprobacion s WHERE s.solicitud_aprobacion_id = NEW.solicitud_aprobacion_id AND s.estado = 'APROBADA')
BEGIN SELECT RAISE(ABORT, 'E-TES-013: tes_transaccion: la solicitud de aprobacion referenciada debe estar APROBADA'); END;

CREATE TRIGGER trg_tes_transaccion__referencias_inmutables BEFORE UPDATE OF turno_id, solicitud_aprobacion_id ON tes_transaccion
WHEN OLD.turno_id IS NOT NEW.turno_id OR OLD.solicitud_aprobacion_id IS NOT NEW.solicitud_aprobacion_id
BEGIN SELECT RAISE(ABORT, 'E-TES-014: tes_transaccion: turno_id y solicitud_aprobacion_id son inmutables tras el registro'); END;

CREATE TRIGGER trg_aud_solicitud_aprobacion__intencion_inmutable BEFORE UPDATE OF intencion_financiera_id ON aud_solicitud_aprobacion
WHEN OLD.intencion_financiera_id IS NOT NEW.intencion_financiera_id
BEGIN SELECT RAISE(ABORT, 'E-AUD-019: aud_solicitud_aprobacion: intencion_financiera_id es inmutable tras el registro'); END;

CREATE TRIGGER trg_tes_transaccion__actor_sesion_aprobado_por_ins BEFORE INSERT ON tes_transaccion
WHEN NEW.aprobado_por IS NOT NULL
 AND (
   NEW.solicitud_aprobacion_id IS NULL
   OR NEW.aprobado_por = NEW.registrado_por
   OR NOT EXISTS (
     SELECT 1 FROM aud_solicitud_aprobacion sa
     WHERE sa.solicitud_aprobacion_id = NEW.solicitud_aprobacion_id
       AND sa.estado = 'APROBADA'
       AND sa.solicitante_id = NEW.registrado_por
       AND sa.aprobador_id = NEW.aprobado_por
       AND sa.aprobador_id <> NEW.registrado_por
   )
   OR EXISTS (
     SELECT 1 FROM tes_transaccion t2
     WHERE t2.solicitud_aprobacion_id = NEW.solicitud_aprobacion_id
   )
 )
BEGIN
  SELECT RAISE(ABORT, 'E-SEG-001: tes_transaccion.aprobado_por: requiere solicitud de aprobacion APROBADA vigente y no reutilizada de otro usuario');
END;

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
