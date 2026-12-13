-- Modelo fisico SQLite · Caja de ahorro / caja comunal · generado desde el diccionario de datos v1.7
CREATE TABLE cmp_producto_financiero (
    producto_id TEXT PRIMARY KEY CHECK (length(producto_id) = 36),
    tipo TEXT NOT NULL CHECK (tipo IN ('AHORRO', 'CREDITO')),
    codigo TEXT NOT NULL CHECK (length(trim(codigo)) > 0 AND length(codigo) <= 200),
    nombre TEXT NOT NULL CHECK (length(trim(nombre)) > 0 AND length(nombre) <= 200),
    estado TEXT NOT NULL DEFAULT 'EN_EVALUACION' CHECK (estado IN ('EN_EVALUACION', 'ACTIVO', 'SUSPENDIDO', 'RETIRADO')),
    monto_minimo_apertura INTEGER NOT NULL DEFAULT 0 CHECK (monto_minimo_apertura >= 0 AND abs(monto_minimo_apertura) <= 999999999999999),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    evaluacion_riesgo_id TEXT CHECK (length(evaluacion_riesgo_id) = 36),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    vigente_hasta TEXT CHECK (date(vigente_hasta) IS vigente_hasta),
    CHECK (vigente_hasta IS NULL OR vigente_hasta >= vigente_desde),
    CHECK (estado <> 'ACTIVO' OR evaluacion_riesgo_id IS NOT NULL),
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (evaluacion_riesgo_id) REFERENCES pla_evaluacion_riesgo_producto (evaluacion_riesgo_id) ON UPDATE RESTRICT ON DELETE RESTRICT DEFERRABLE INITIALLY DEFERRED
) STRICT;
CREATE TABLE cmp_archivo_digital (
    archivo_id TEXT PRIMARY KEY CHECK (length(archivo_id) = 36),
    nombre TEXT NOT NULL CHECK (length(trim(nombre)) > 0 AND length(nombre) <= 200),
    tipo_documental TEXT NOT NULL CHECK (tipo_documental IN ('ACTA', 'PAGARE', 'CONTRATO', 'INFORME', 'EVIDENCIA', 'REPORTE', 'MANUAL', 'ESTADO_FINANCIERO', 'FORMULARIO')),
    clasificacion TEXT NOT NULL CHECK (clasificacion IN ('PUBLICA', 'INTERNA', 'CONFIDENCIAL', 'RESERVADA_PLA')),
    huella TEXT NOT NULL CHECK (length(huella) = 64 AND huella NOT GLOB '*[^0-9a-f]*'),
    tamano_bytes INTEGER NOT NULL CHECK (tamano_bytes >= 0),
    registrado_en TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')) CHECK (strftime('%Y-%m-%dT%H:%M:%S', registrado_en) IS substr(registrado_en, 1, 19) AND registrado_en LIKE '%Z'),
    registrado_por TEXT NOT NULL CHECK (length(registrado_por) = 36),
    politica_retencion_id TEXT NOT NULL CHECK (length(politica_retencion_id) = 36),
    conservar_hasta TEXT CHECK (date(conservar_hasta) IS conservar_hasta),
    FOREIGN KEY (registrado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (politica_retencion_id) REFERENCES aud_politica_retencion (politica_retencion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cmp_catalogo_externo (
    catalogo_id TEXT PRIMARY KEY CHECK (length(catalogo_id) = 36),
    ente_id TEXT NOT NULL CHECK (length(ente_id) = 36),
    numero TEXT NOT NULL CHECK (length(trim(numero)) > 0 AND length(numero) <= 200),
    nombre TEXT NOT NULL CHECK (length(trim(nombre)) > 0 AND length(nombre) <= 200),
    version_fuente TEXT NOT NULL CHECK (length(trim(version_fuente)) > 0 AND length(version_fuente) <= 200),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    UNIQUE (ente_id, numero, version_fuente),
    FOREIGN KEY (ente_id) REFERENCES reg_ente_regulador (ente_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cmp_valor_catalogo (
    valor_id TEXT PRIMARY KEY CHECK (length(valor_id) = 36),
    catalogo_id TEXT NOT NULL CHECK (length(catalogo_id) = 36),
    codigo TEXT NOT NULL CHECK (length(trim(codigo)) > 0 AND length(codigo) <= 200),
    descripcion TEXT NOT NULL CHECK (length(trim(descripcion)) > 0 AND length(descripcion) <= 2000),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    vigente_hasta TEXT CHECK (date(vigente_hasta) IS vigente_hasta),
    UNIQUE (catalogo_id, codigo, vigente_desde),
    CHECK (vigente_hasta IS NULL OR vigente_hasta >= vigente_desde),
    FOREIGN KEY (catalogo_id) REFERENCES cmp_catalogo_externo (catalogo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cmp_homologacion_codigo (
    homologacion_id TEXT PRIMARY KEY CHECK (length(homologacion_id) = 36),
    lista_interna TEXT NOT NULL CHECK (length(trim(lista_interna)) > 0 AND length(lista_interna) <= 200),
    valor_interno TEXT NOT NULL CHECK (length(trim(valor_interno)) > 0 AND length(valor_interno) <= 200),
    valor_id TEXT NOT NULL CHECK (length(valor_id) = 36),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    vigente_hasta TEXT CHECK (date(vigente_hasta) IS vigente_hasta),
    CHECK (vigente_hasta IS NULL OR vigente_hasta >= vigente_desde),
    FOREIGN KEY (valor_id) REFERENCES cmp_valor_catalogo (valor_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE reg_institucion (
    institucion_id TEXT PRIMARY KEY CHECK (length(institucion_id) = 36),
    ruc TEXT NOT NULL UNIQUE CHECK (length(trim(ruc)) > 0 AND length(ruc) <= 13),
    denominacion TEXT NOT NULL CHECK (length(trim(denominacion)) > 0 AND length(denominacion) <= 200),
    tipo_entidad TEXT NOT NULL CHECK (tipo_entidad IN ('COMUNAL', 'AHORRO')),
    resolucion_seps TEXT NOT NULL CHECK (length(trim(resolucion_seps)) > 0 AND length(resolucion_seps) <= 200),
    fecha_resolucion TEXT NOT NULL CHECK (date(fecha_resolucion) IS fecha_resolucion),
    codigo_catastro TEXT UNIQUE CHECK (length(codigo_catastro) <= 200),
    codigo_uafe TEXT CHECK (length(codigo_uafe) <= 20),
    fecha_ultima_actualizacion_uafe TEXT CHECK (date(fecha_ultima_actualizacion_uafe) IS fecha_ultima_actualizacion_uafe),
    estado_juridico TEXT NOT NULL CHECK (estado_juridico IN ('ACTIVA', 'EN_LIQUIDACION', 'LIQUIDADA')),
    estado_regularizacion TEXT NOT NULL CHECK (estado_regularizacion IN ('CONSTITUCION_EXTRAORDINARIA', 'ADECUACION', 'REGULARIZADA')),
    fecha_limite_regularizacion TEXT NOT NULL CHECK (date(fecha_limite_regularizacion) IS fecha_limite_regularizacion),
    seguro_depositos INTEGER NOT NULL DEFAULT 0 CHECK (seguro_depositos IN (0, 1)),
    telefono TEXT NOT NULL CHECK (length(trim(telefono)) > 0 AND length(telefono) <= 20),
    correo_electronico TEXT NOT NULL CHECK (length(trim(correo_electronico)) > 0 AND length(correo_electronico) <= 254),
    regla_socio_garante TEXT NOT NULL DEFAULT 'RECHAZAR_BAJA' CHECK (regla_socio_garante IN ('RECHAZAR_BAJA', 'RETENER_AHORRO')),
    exige_aprobacion_asiento INTEGER NOT NULL DEFAULT 1 CHECK (exige_aprobacion_asiento IN (0, 1)),
    exige_testigo_arqueo INTEGER NOT NULL DEFAULT 1 CHECK (exige_testigo_arqueo IN (0, 1)),
    CHECK (seguro_depositos = 0)
) STRICT;
CREATE TABLE reg_oficina (
    oficina_id TEXT PRIMARY KEY CHECK (length(oficina_id) = 36),
    institucion_id TEXT NOT NULL UNIQUE CHECK (length(institucion_id) = 36),
    parroquia_id TEXT NOT NULL CHECK (length(parroquia_id) <= 30),
    codigo_seps TEXT NOT NULL CHECK (length(trim(codigo_seps)) > 0 AND length(codigo_seps) <= 200),
    direccion TEXT NOT NULL CHECK (length(trim(direccion)) > 0 AND length(direccion) <= 2000),
    referencia TEXT CHECK (length(referencia) <= 200),
    exhibe_autorizacion INTEGER NOT NULL CHECK (exhibe_autorizacion IN (0, 1)),
    FOREIGN KEY (institucion_id) REFERENCES reg_institucion (institucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (parroquia_id) REFERENCES reg_parroquia (parroquia_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE reg_provincia (
    provincia_id TEXT PRIMARY KEY CHECK (length(provincia_id) <= 30),
    nombre TEXT NOT NULL CHECK (length(trim(nombre)) > 0 AND length(nombre) <= 200)
) STRICT;
CREATE TABLE reg_canton (
    canton_id TEXT PRIMARY KEY CHECK (length(canton_id) <= 30),
    provincia_id TEXT NOT NULL CHECK (length(provincia_id) <= 30),
    nombre TEXT NOT NULL CHECK (length(trim(nombre)) > 0 AND length(nombre) <= 200),
    FOREIGN KEY (provincia_id) REFERENCES reg_provincia (provincia_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE reg_parroquia (
    parroquia_id TEXT PRIMARY KEY CHECK (length(parroquia_id) <= 30),
    canton_id TEXT NOT NULL CHECK (length(canton_id) <= 30),
    nombre TEXT NOT NULL CHECK (length(trim(nombre)) > 0 AND length(nombre) <= 200),
    tipo TEXT NOT NULL CHECK (tipo IN ('URBANA', 'RURAL')),
    FOREIGN KEY (canton_id) REFERENCES reg_canton (canton_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE reg_grupo_caja (
    grupo_id TEXT PRIMARY KEY CHECK (length(grupo_id) = 36),
    codigo TEXT NOT NULL CHECK (codigo IN ('G1', 'G2', 'G3')),
    activos_desde INTEGER NOT NULL CHECK (activos_desde >= 0 AND abs(activos_desde) <= 999999999999999),
    activos_hasta INTEGER CHECK (activos_hasta >= 0 AND abs(activos_hasta) <= 999999999999999),
    vocales_directivo INTEGER NOT NULL CHECK (vocales_directivo >= 0),
    vocales_control INTEGER NOT NULL CHECK (vocales_control >= 0),
    regimen_prevencion TEXT NOT NULL CHECK (length(regimen_prevencion) = 36),
    articulo_id TEXT NOT NULL CHECK (length(articulo_id) = 36),
    CHECK (activos_hasta IS NULL OR activos_hasta >= activos_desde),
    FOREIGN KEY (regimen_prevencion) REFERENCES reg_norma (norma_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (articulo_id) REFERENCES reg_articulo_norma (articulo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE reg_historial_grupo (
    institucion_id TEXT NOT NULL CHECK (length(institucion_id) = 36),
    fecha_corte TEXT NOT NULL CHECK (date(fecha_corte) IS fecha_corte),
    grupo_id TEXT NOT NULL CHECK (length(grupo_id) = 36),
    activos_totales INTEGER NOT NULL CHECK (activos_totales >= 0 AND abs(activos_totales) <= 999999999999999),
    segmento_sfps TEXT CHECK (segmento_sfps IN ('1', '2', '3', '4', '5')),
    asiento_cierre_id TEXT CHECK (length(asiento_cierre_id) = 36),
    PRIMARY KEY (institucion_id, fecha_corte),
    FOREIGN KEY (institucion_id) REFERENCES reg_institucion (institucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (grupo_id) REFERENCES reg_grupo_caja (grupo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (asiento_cierre_id) REFERENCES con_asiento_contable (asiento_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT, WITHOUT ROWID;
CREATE TABLE reg_requisito_cargo (
    requisito_id TEXT PRIMARY KEY CHECK (length(requisito_id) = 36),
    grupo_id TEXT NOT NULL CHECK (length(grupo_id) = 36),
    cargo TEXT NOT NULL CHECK (cargo IN ('REPRESENTANTE_LEGAL', 'VOCAL')),
    requisito TEXT NOT NULL CHECK (requisito IN ('SER_SOCIO', 'AL_DIA', 'TITULO_TERCER_NIVEL', 'CAPACITACION_20H_2_ANIOS', 'SIN_PARENTESCO_VOCALES', 'CAUCION', 'ANTIGUEDAD_1_ANIO', 'ANTIGUEDAD_2_ANIOS', 'NO_REELEGIDO', 'SIN_IMPEDIMENTO_COMYF_258', 'SIN_PARENTESCO_VOCALES_GERENTE', 'SER_REPRESENTANTE', 'CAPACITACION_20H_POSESION')),
    articulo_id TEXT NOT NULL CHECK (length(articulo_id) = 36),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    vigente_hasta TEXT CHECK (date(vigente_hasta) IS vigente_hasta),
    registrado_en TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')) CHECK (strftime('%Y-%m-%dT%H:%M:%S', registrado_en) IS substr(registrado_en, 1, 19) AND registrado_en LIKE '%Z'),
    CHECK (vigente_hasta IS NULL OR vigente_hasta >= vigente_desde),
    FOREIGN KEY (grupo_id) REFERENCES reg_grupo_caja (grupo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (articulo_id) REFERENCES reg_articulo_norma (articulo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE reg_vinculo_comun (
    vinculo_id TEXT PRIMARY KEY CHECK (length(vinculo_id) = 36),
    institucion_id TEXT NOT NULL CHECK (length(institucion_id) = 36),
    tipo TEXT NOT NULL CHECK (tipo IN ('GEOGRAFICO', 'GREMIO', 'INSTITUCION', 'EMPLEADOR', 'FAMILIAR', 'BARRIAL', 'COOPERATIVA_NO_AYC')),
    entidad_referencia TEXT CHECK (length(entidad_referencia) <= 200),
    documento_legal TEXT NOT NULL CHECK (length(trim(documento_legal)) > 0 AND length(documento_legal) <= 200),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    vigente_hasta TEXT CHECK (date(vigente_hasta) IS vigente_hasta),
    CHECK (vigente_hasta IS NULL OR vigente_hasta >= vigente_desde),
    FOREIGN KEY (institucion_id) REFERENCES reg_institucion (institucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE reg_ente_regulador (
    ente_id TEXT PRIMARY KEY CHECK (length(ente_id) = 36),
    codigo TEXT NOT NULL UNIQUE CHECK (length(trim(codigo)) > 0 AND length(codigo) <= 200),
    nombre TEXT NOT NULL CHECK (length(trim(nombre)) > 0 AND length(nombre) <= 200)
) STRICT;
CREATE TABLE reg_jerarquia_normativa (
    nivel INTEGER PRIMARY KEY CHECK (nivel >= 0),
    nombre TEXT NOT NULL CHECK (length(trim(nombre)) > 0 AND length(nombre) <= 200),
    ejemplo TEXT NOT NULL CHECK (length(trim(ejemplo)) > 0 AND length(ejemplo) <= 2000)
) STRICT;
CREATE TABLE reg_conflicto_normativo (
    conflicto_id TEXT PRIMARY KEY CHECK (length(conflicto_id) = 36),
    norma_a_id TEXT NOT NULL CHECK (length(norma_a_id) = 36),
    norma_b_id TEXT NOT NULL CHECK (length(norma_b_id) = 36),
    materia TEXT NOT NULL CHECK (length(trim(materia)) > 0 AND length(materia) <= 200),
    criterio TEXT NOT NULL CHECK (criterio IN ('JERARQUIA', 'COMPETENCIA', 'ESPECIALIDAD', 'POSTERIORIDAD')),
    norma_prevalece_id TEXT NOT NULL CHECK (length(norma_prevalece_id) = 36),
    fundamento TEXT NOT NULL CHECK (length(trim(fundamento)) > 0 AND length(fundamento) <= 2000),
    fecha_analisis TEXT NOT NULL CHECK (date(fecha_analisis) IS fecha_analisis),
    analizado_por TEXT NOT NULL CHECK (length(analizado_por) = 36),
    CHECK (norma_a_id <> norma_b_id),
    FOREIGN KEY (norma_a_id) REFERENCES reg_norma (norma_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (norma_b_id) REFERENCES reg_norma (norma_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (norma_prevalece_id) REFERENCES reg_norma (norma_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (analizado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE reg_validacion_jerarquica (
    validacion_id TEXT PRIMARY KEY CHECK (length(validacion_id) = 36),
    parametro_inferior_id TEXT NOT NULL CHECK (length(parametro_inferior_id) = 36),
    parametro_superior_id TEXT NOT NULL CHECK (length(parametro_superior_id) = 36),
    sentido TEXT NOT NULL CHECK (sentido IN ('MAXIMO', 'MINIMO')),
    resultado TEXT NOT NULL CHECK (resultado IN ('CONFORME', 'MAS_ESTRICTO', 'CONTRADICE')),
    fecha TEXT NOT NULL CHECK (strftime('%Y-%m-%dT%H:%M:%S', fecha) IS substr(fecha, 1, 19) AND fecha LIKE '%Z'),
    FOREIGN KEY (parametro_inferior_id) REFERENCES reg_parametro_normativo (parametro_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (parametro_superior_id) REFERENCES reg_parametro_normativo (parametro_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE reg_norma (
    norma_id TEXT PRIMARY KEY CHECK (length(norma_id) = 36),
    ente_id TEXT NOT NULL CHECK (length(ente_id) = 36),
    nivel_jerarquico INTEGER NOT NULL CHECK (nivel_jerarquico >= 0),
    tipo_norma TEXT NOT NULL CHECK (tipo_norma IN ('CONSTITUCION', 'TRATADO', 'LEY_ORGANICA', 'LEY_ORDINARIA', 'REGLAMENTO', 'RESOLUCION', 'OFICIO_CIRCULAR', 'ESTATUTO', 'MANUAL', 'POLITICA')),
    norma_superior_id TEXT CHECK (length(norma_superior_id) = 36),
    ubicacion_codificacion TEXT NOT NULL CHECK (length(trim(ubicacion_codificacion)) > 0 AND length(ubicacion_codificacion) <= 200),
    numero TEXT NOT NULL CHECK (length(trim(numero)) > 0 AND length(numero) <= 200),
    titulo TEXT NOT NULL CHECK (length(trim(titulo)) > 0 AND length(titulo) <= 2000),
    fecha_expedicion TEXT NOT NULL CHECK (date(fecha_expedicion) IS fecha_expedicion),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    vigente_hasta TEXT CHECK (date(vigente_hasta) IS vigente_hasta),
    registro_oficial TEXT NOT NULL CHECK (length(trim(registro_oficial)) > 0 AND length(registro_oficial) <= 60),
    url_fuente TEXT NOT NULL CHECK (length(trim(url_fuente)) > 0 AND length(url_fuente) <= 500),
    CHECK (vigente_hasta IS NULL OR vigente_hasta >= vigente_desde),
    FOREIGN KEY (ente_id) REFERENCES reg_ente_regulador (ente_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (nivel_jerarquico) REFERENCES reg_jerarquia_normativa (nivel) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (norma_superior_id) REFERENCES reg_norma (norma_id) ON UPDATE RESTRICT ON DELETE RESTRICT DEFERRABLE INITIALLY DEFERRED
) STRICT;
CREATE TABLE reg_articulo_norma (
    articulo_id TEXT PRIMARY KEY CHECK (length(articulo_id) = 36),
    norma_id TEXT NOT NULL CHECK (length(norma_id) = 36),
    numero TEXT NOT NULL CHECK (length(trim(numero)) > 0 AND length(numero) <= 200),
    texto_resumen TEXT NOT NULL CHECK (length(trim(texto_resumen)) > 0 AND length(texto_resumen) <= 2000),
    estado_vigencia TEXT NOT NULL CHECK (estado_vigencia IN ('VIGENTE', 'DEROGADO', 'REFORMADO')),
    fecha_derogacion TEXT CHECK (date(fecha_derogacion) IS fecha_derogacion),
    norma_derogatoria_id TEXT CHECK (length(norma_derogatoria_id) = 36),
    ambito TEXT NOT NULL CHECK (ambito IN ('EXPRESO_CAJAS', 'INTEGRACION_SFPS', 'SUPLETORIO')),
    UNIQUE (norma_id, numero),
    CHECK ((estado_vigencia = 'DEROGADO') = (fecha_derogacion IS NOT NULL)),
    CHECK (norma_derogatoria_id IS NULL OR estado_vigencia = 'DEROGADO'),
    FOREIGN KEY (norma_id) REFERENCES reg_norma (norma_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (norma_derogatoria_id) REFERENCES reg_norma (norma_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE reg_parametro_normativo (
    parametro_id TEXT PRIMARY KEY CHECK (length(parametro_id) = 36),
    articulo_id TEXT NOT NULL CHECK (length(articulo_id) = 36),
    codigo TEXT NOT NULL CHECK (length(trim(codigo)) > 0 AND length(codigo) <= 200),
    valor INTEGER NOT NULL CHECK (valor >= 0),
    unidad TEXT NOT NULL CHECK (length(trim(unidad)) > 0 AND length(unidad) <= 200),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    vigente_hasta TEXT CHECK (date(vigente_hasta) IS vigente_hasta),
    registrado_en TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')) CHECK (strftime('%Y-%m-%dT%H:%M:%S', registrado_en) IS substr(registrado_en, 1, 19) AND registrado_en LIKE '%Z'),
    CHECK (vigente_hasta IS NULL OR vigente_hasta >= vigente_desde),
    FOREIGN KEY (articulo_id) REFERENCES reg_articulo_norma (articulo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE reg_feriado (
    feriado_id TEXT PRIMARY KEY CHECK (length(feriado_id) = 36),
    fecha TEXT NOT NULL CHECK (date(fecha) IS fecha),
    nombre TEXT NOT NULL CHECK (length(trim(nombre)) > 0 AND length(nombre) <= 200),
    ambito TEXT NOT NULL DEFAULT 'NACIONAL' CHECK (ambito IN ('NACIONAL', 'LOCAL')),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    vigente_hasta TEXT CHECK (date(vigente_hasta) IS vigente_hasta),
    norma_id TEXT CHECK (length(norma_id) = 36),
    CHECK (vigente_hasta IS NULL OR vigente_hasta >= vigente_desde),
    FOREIGN KEY (norma_id) REFERENCES reg_norma (norma_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE reg_regla_cumplimiento (
    regla_id TEXT PRIMARY KEY CHECK (length(regla_id) = 36),
    articulo_id TEXT NOT NULL CHECK (length(articulo_id) = 36),
    parametro_id TEXT NOT NULL CHECK (length(parametro_id) = 36),
    grupo_id TEXT CHECK (length(grupo_id) = 36),
    codigo TEXT NOT NULL UNIQUE CHECK (length(trim(codigo)) > 0 AND length(codigo) <= 200),
    descripcion TEXT NOT NULL CHECK (length(trim(descripcion)) > 0 AND length(descripcion) <= 2000),
    tipo_control TEXT NOT NULL CHECK (tipo_control IN ('PREVENTIVO', 'DETECTIVO')),
    momento TEXT NOT NULL CHECK (momento IN ('TRANSACCION', 'CIERRE_DIARIO', 'CIERRE_MENSUAL')),
    expresion TEXT NOT NULL CHECK (length(trim(expresion)) > 0 AND length(expresion) <= 200),
    severidad TEXT NOT NULL CHECK (severidad IN ('BLOQUEO', 'ALERTA')),
    FOREIGN KEY (articulo_id) REFERENCES reg_articulo_norma (articulo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (parametro_id) REFERENCES reg_parametro_normativo (parametro_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (grupo_id) REFERENCES reg_grupo_caja (grupo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE reg_evaluacion_cumplimiento (
    evaluacion_id TEXT PRIMARY KEY CHECK (length(evaluacion_id) = 36),
    regla_id TEXT NOT NULL CHECK (length(regla_id) = 36),
    transaccion_id TEXT CHECK (length(transaccion_id) = 36),
    fecha_corte TEXT NOT NULL CHECK (date(fecha_corte) IS fecha_corte),
    valor_medido INTEGER NOT NULL CHECK (valor_medido >= 0 AND abs(valor_medido) <= 999999999999999),
    valor_limite INTEGER NOT NULL CHECK (valor_limite >= 0 AND abs(valor_limite) <= 999999999999999),
    resultado TEXT NOT NULL CHECK (resultado IN ('CUMPLE', 'INCUMPLE')),
    FOREIGN KEY (regla_id) REFERENCES reg_regla_cumplimiento (regla_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (transaccion_id) REFERENCES tes_transaccion (transaccion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE reg_alerta_cumplimiento (
    alerta_cumplimiento_id TEXT PRIMARY KEY CHECK (length(alerta_cumplimiento_id) = 36),
    evaluacion_id TEXT NOT NULL CHECK (length(evaluacion_id) = 36),
    fecha TEXT NOT NULL CHECK (strftime('%Y-%m-%dT%H:%M:%S', fecha) IS substr(fecha, 1, 19) AND fecha LIKE '%Z'),
    estado TEXT NOT NULL CHECK (estado IN ('ABIERTA', 'EN_GESTION', 'CERRADA')),
    responsable_id TEXT NOT NULL CHECK (length(responsable_id) = 36),
    justificacion TEXT CHECK (length(justificacion) <= 2000),
    FOREIGN KEY (evaluacion_id) REFERENCES reg_evaluacion_cumplimiento (evaluacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (responsable_id) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE gob_organo (
    organo_id TEXT PRIMARY KEY CHECK (length(organo_id) = 36),
    tipo TEXT NOT NULL CHECK (tipo IN ('GOBIERNO', 'DIRECTIVO', 'CONTROL', 'COMITE_CREDITO', 'ELECTORAL', 'CUMPLIMIENTO')),
    es_unipersonal INTEGER NOT NULL CHECK (es_unipersonal IN (0, 1)),
    modalidad_asamblea TEXT NOT NULL CHECK (modalidad_asamblea IN ('SOCIOS', 'REPRESENTANTES'))
) STRICT;
CREATE TABLE gob_dignatario (
    dignatario_id TEXT PRIMARY KEY CHECK (length(dignatario_id) = 36),
    organo_id TEXT NOT NULL CHECK (length(organo_id) = 36),
    socio_id TEXT NOT NULL CHECK (length(socio_id) = 36),
    cargo TEXT NOT NULL CHECK (cargo IN ('PRESIDENTE', 'VICEPRESIDENTE', 'SECRETARIO', 'VOCAL', 'REPRESENTANTE_ASAMBLEA', 'REPRESENTANTE_LEGAL', 'OFICIAL_CUMPLIMIENTO')),
    calidad TEXT NOT NULL CHECK (calidad IN ('PRINCIPAL', 'SUPLENTE')),
    posesion TEXT NOT NULL CHECK (date(posesion) IS posesion),
    cese TEXT CHECK (date(cese) IS cese),
    motivo_cese TEXT CHECK (motivo_cese IN ('FIN_PERIODO', 'RENUNCIA', 'REMOCION', 'FALLECIMIENTO')),
    caucion INTEGER CHECK (caucion >= 0 AND abs(caucion) <= 999999999999999),
    UNIQUE (organo_id, socio_id, cargo, posesion),
    FOREIGN KEY (organo_id) REFERENCES gob_organo (organo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (socio_id) REFERENCES per_socio (socio_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE gob_verificacion_requisito (
    verificacion_id TEXT PRIMARY KEY CHECK (length(verificacion_id) = 36),
    dignatario_id TEXT NOT NULL CHECK (length(dignatario_id) = 36),
    requisito_id TEXT NOT NULL CHECK (length(requisito_id) = 36),
    fecha TEXT NOT NULL CHECK (date(fecha) IS fecha),
    cumple INTEGER NOT NULL CHECK (cumple IN (0, 1)),
    archivo_id TEXT CHECK (length(archivo_id) = 36),
    responsable_id TEXT NOT NULL CHECK (length(responsable_id) = 36),
    observacion TEXT CHECK (length(observacion) <= 2000),
    CHECK (cumple = 1 OR observacion IS NOT NULL),
    FOREIGN KEY (dignatario_id) REFERENCES gob_dignatario (dignatario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (requisito_id) REFERENCES reg_requisito_cargo (requisito_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (responsable_id) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE gob_sesion (
    sesion_id TEXT PRIMARY KEY CHECK (length(sesion_id) = 36),
    organo_id TEXT NOT NULL CHECK (length(organo_id) = 36),
    clase TEXT NOT NULL CHECK (clase IN ('ORDINARIA', 'EXTRAORDINARIA', 'INFORMATIVA')),
    modalidad TEXT NOT NULL CHECK (modalidad IN ('PRESENCIAL', 'VIRTUAL')),
    inicio TEXT NOT NULL CHECK (strftime('%Y-%m-%dT%H:%M:%S', inicio) IS substr(inicio, 1, 19) AND inicio LIKE '%Z'),
    fin TEXT CHECK (strftime('%Y-%m-%dT%H:%M:%S', fin) IS substr(fin, 1, 19) AND fin LIKE '%Z'),
    socios_habilitados INTEGER NOT NULL CHECK (socios_habilitados >= 0),
    presentes INTEGER NOT NULL CHECK (presentes >= 0),
    quorum INTEGER NOT NULL CHECK (quorum IN (0, 1)),
    convocatoria_numero INTEGER NOT NULL CHECK (convocatoria_numero IN (1, 2)),
    CHECK (fin IS NULL OR fin >= inicio),
    FOREIGN KEY (organo_id) REFERENCES gob_organo (organo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE gob_resolucion_organo (
    resolucion_id TEXT PRIMARY KEY CHECK (length(resolucion_id) = 36),
    sesion_id TEXT NOT NULL CHECK (length(sesion_id) = 36),
    numero TEXT NOT NULL CHECK (length(trim(numero)) > 0 AND length(numero) <= 200),
    materia TEXT NOT NULL CHECK (materia IN ('APROBACION_EEFF', 'CREDITO', 'TASAS', 'EXCEDENTES', 'AUDITOR', 'EXCLUSION', 'ELECCION', 'REGLAMENTO', 'OTRA')),
    texto TEXT NOT NULL CHECK (length(trim(texto)) > 0 AND length(texto) <= 2000),
    votos_favor INTEGER NOT NULL CHECK (votos_favor >= 0),
    votos_contra INTEGER NOT NULL CHECK (votos_contra >= 0),
    abstenciones INTEGER NOT NULL CHECK (abstenciones >= 0),
    voto_secreto INTEGER NOT NULL CHECK (voto_secreto IN (0, 1)),
    archivo_id TEXT CHECK (length(archivo_id) = 36),
    FOREIGN KEY (sesion_id) REFERENCES gob_sesion (sesion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE per_persona (
    persona_id TEXT PRIMARY KEY CHECK (length(persona_id) = 36),
    tipo_persona TEXT NOT NULL CHECK (tipo_persona IN ('N', 'J')),
    tipo_identificacion TEXT NOT NULL CHECK (tipo_identificacion IN ('C', 'R', 'P', 'F')),
    identificacion TEXT NOT NULL UNIQUE CHECK (length(trim(identificacion)) > 0 AND length(identificacion) <= 15),
    nombres TEXT NOT NULL CHECK (length(trim(nombres)) > 0 AND length(nombres) <= 200),
    apellidos TEXT CHECK (length(apellidos) <= 200),
    razon_social TEXT CHECK (length(razon_social) <= 200),
    fecha_nacimiento TEXT NOT NULL CHECK (date(fecha_nacimiento) IS fecha_nacimiento),
    genero TEXT NOT NULL CHECK (length(genero) <= 30),
    estado_civil TEXT NOT NULL CHECK (estado_civil IN ('SOLTERO', 'CASADO', 'DIVORCIADO', 'VIUDO', 'UNION_DE_HECHO', 'NO_APLICA')),
    nacionalidad TEXT NOT NULL CHECK (length(trim(nacionalidad)) > 0 AND length(nacionalidad) <= 200),
    pais_nacimiento TEXT NOT NULL CHECK (length(pais_nacimiento) <= 30),
    nivel_instruccion TEXT NOT NULL CHECK (length(nivel_instruccion) <= 30),
    actividad_sujeto TEXT NOT NULL CHECK (length(actividad_sujeto) <= 30),
    actividad_economica TEXT NOT NULL CHECK (length(actividad_economica) <= 30),
    ingreso_mensual INTEGER NOT NULL CHECK (ingreso_mensual >= 0 AND abs(ingreso_mensual) <= 999999999999999),
    origen_fondos TEXT CHECK (length(origen_fondos) <= 2000),
    ruc_persona_natural TEXT CHECK (length(ruc_persona_natural) <= 13),
    en_registro_emprendimiento INTEGER NOT NULL CHECK (en_registro_emprendimiento IN (0, 1)),
    es_pep INTEGER CHECK (es_pep IN (0, 1)),
    registrado_en TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')) CHECK (strftime('%Y-%m-%dT%H:%M:%S', registrado_en) IS substr(registrado_en, 1, 19) AND registrado_en LIKE '%Z'),
    CHECK ((tipo_persona = 'N' AND apellidos IS NOT NULL) OR (tipo_persona = 'J' AND razon_social IS NOT NULL)),
    CHECK (tipo_identificacion <> 'C' OR (length(identificacion) = 10 AND identificacion NOT GLOB '*[^0-9]*')),
    CHECK (tipo_identificacion <> 'R' OR (length(identificacion) = 13 AND identificacion NOT GLOB '*[^0-9]*')),
    CHECK (tipo_identificacion NOT IN ('P','F') OR length(identificacion) BETWEEN 3 AND 15)
) STRICT;
CREATE TABLE per_socio (
    socio_id TEXT PRIMARY KEY CHECK (length(socio_id) = 36),
    persona_id TEXT NOT NULL UNIQUE CHECK (length(persona_id) = 36),
    numero_socio TEXT NOT NULL UNIQUE CHECK (length(trim(numero_socio)) > 0 AND length(numero_socio) <= 200),
    fecha_ingreso TEXT NOT NULL CHECK (date(fecha_ingreso) IS fecha_ingreso),
    fecha_salida TEXT CHECK (date(fecha_salida) IS fecha_salida),
    motivo_salida TEXT CHECK (length(motivo_salida) <= 30),
    estado TEXT NOT NULL DEFAULT 'ACTIVO' CHECK (estado IN ('ACTIVO', 'RETIRADO', 'EXCLUIDO', 'FALLECIDO')),
    es_fundador INTEGER NOT NULL CHECK (es_fundador IN (0, 1)),
    FOREIGN KEY (persona_id) REFERENCES per_persona (persona_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE per_empleado (
    empleado_id TEXT PRIMARY KEY CHECK (length(empleado_id) = 36),
    persona_id TEXT NOT NULL CHECK (length(persona_id) = 36),
    cargo TEXT NOT NULL CHECK (length(trim(cargo)) > 0 AND length(cargo) <= 200),
    sueldo_mensual INTEGER NOT NULL CHECK (sueldo_mensual >= 0 AND abs(sueldo_mensual) <= 999999999999999),
    afiliado_iess INTEGER NOT NULL DEFAULT 1 CHECK (afiliado_iess IN (0, 1)),
    fecha_ingreso TEXT NOT NULL CHECK (date(fecha_ingreso) IS fecha_ingreso),
    fecha_salida TEXT CHECK (date(fecha_salida) IS fecha_salida),
    FOREIGN KEY (persona_id) REFERENCES per_persona (persona_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE per_proveedor (
    proveedor_id TEXT PRIMARY KEY CHECK (length(proveedor_id) = 36),
    persona_id TEXT NOT NULL CHECK (length(persona_id) = 36),
    bien_o_servicio TEXT NOT NULL CHECK (length(trim(bien_o_servicio)) > 0 AND length(bien_o_servicio) <= 2000),
    es_fondeador INTEGER NOT NULL CHECK (es_fondeador IN (0, 1)),
    estado TEXT NOT NULL CHECK (estado IN ('ACTIVO', 'INACTIVO')),
    FOREIGN KEY (persona_id) REFERENCES per_persona (persona_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE per_persona_direccion (
    direccion_id TEXT PRIMARY KEY CHECK (length(direccion_id) = 36),
    persona_id TEXT NOT NULL CHECK (length(persona_id) = 36),
    parroquia_id TEXT NOT NULL CHECK (length(parroquia_id) <= 30),
    tipo TEXT NOT NULL CHECK (tipo IN ('DOMICILIO', 'TRABAJO')),
    direccion TEXT NOT NULL CHECK (length(trim(direccion)) > 0 AND length(direccion) <= 2000),
    referencia TEXT CHECK (length(referencia) <= 200),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    vigente_hasta TEXT CHECK (date(vigente_hasta) IS vigente_hasta),
    CHECK (vigente_hasta IS NULL OR vigente_hasta >= vigente_desde),
    FOREIGN KEY (persona_id) REFERENCES per_persona (persona_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (parroquia_id) REFERENCES reg_parroquia (parroquia_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE per_persona_contacto (
    contacto_id TEXT PRIMARY KEY CHECK (length(contacto_id) = 36),
    persona_id TEXT NOT NULL CHECK (length(persona_id) = 36),
    tipo TEXT NOT NULL CHECK (tipo IN ('CELULAR', 'FIJO', 'EMAIL')),
    valor TEXT NOT NULL CHECK (length(trim(valor)) > 0 AND length(valor) <= 200),
    principal INTEGER NOT NULL CHECK (principal IN (0, 1)),
    FOREIGN KEY (persona_id) REFERENCES per_persona (persona_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE per_tipo_relacion (
    tipo_relacion_id TEXT PRIMARY KEY CHECK (length(tipo_relacion_id) = 36),
    codigo TEXT NOT NULL CHECK (length(codigo) <= 30),
    grado_maximo INTEGER NOT NULL CHECK (grado_maximo >= 0)
) STRICT;
CREATE TABLE per_persona_relacion (
    relacion_id TEXT PRIMARY KEY CHECK (length(relacion_id) = 36),
    persona_origen_id TEXT NOT NULL CHECK (length(persona_origen_id) = 36),
    persona_destino_id TEXT NOT NULL CHECK (length(persona_destino_id) = 36),
    tipo_relacion_id TEXT NOT NULL CHECK (length(tipo_relacion_id) = 36),
    grado INTEGER CHECK (grado >= 0),
    porcentaje INTEGER CHECK (abs(porcentaje) <= 999999999),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    vigente_hasta TEXT CHECK (date(vigente_hasta) IS vigente_hasta),
    CHECK (vigente_hasta IS NULL OR vigente_hasta >= vigente_desde),
    CHECK (persona_origen_id <> persona_destino_id),
    FOREIGN KEY (persona_origen_id) REFERENCES per_persona (persona_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (persona_destino_id) REFERENCES per_persona (persona_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (tipo_relacion_id) REFERENCES per_tipo_relacion (tipo_relacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE per_consentimiento_datos (
    consentimiento_id TEXT PRIMARY KEY CHECK (length(consentimiento_id) = 36),
    persona_id TEXT NOT NULL CHECK (length(persona_id) = 36),
    finalidad TEXT NOT NULL CHECK (length(trim(finalidad)) > 0 AND length(finalidad) <= 2000),
    otorgado INTEGER NOT NULL CHECK (otorgado IN (0, 1)),
    fecha TEXT NOT NULL CHECK (strftime('%Y-%m-%dT%H:%M:%S', fecha) IS substr(fecha, 1, 19) AND fecha LIKE '%Z'),
    archivo_id TEXT CHECK (length(archivo_id) = 36),
    FOREIGN KEY (persona_id) REFERENCES per_persona (persona_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE per_verificacion_vinculo (
    verificacion_vinculo_id TEXT PRIMARY KEY CHECK (length(verificacion_vinculo_id) = 36),
    socio_id TEXT NOT NULL CHECK (length(socio_id) = 36),
    vinculo_id TEXT NOT NULL CHECK (length(vinculo_id) = 36),
    evidencia TEXT NOT NULL CHECK (length(trim(evidencia)) > 0 AND length(evidencia) <= 2000),
    archivo_id TEXT CHECK (length(archivo_id) = 36),
    certificado_por TEXT NOT NULL CHECK (length(certificado_por) = 36),
    fecha TEXT NOT NULL CHECK (date(fecha) IS fecha),
    proxima_revision TEXT NOT NULL CHECK (date(proxima_revision) IS proxima_revision),
    FOREIGN KEY (socio_id) REFERENCES per_socio (socio_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (vinculo_id) REFERENCES reg_vinculo_comun (vinculo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (certificado_por) REFERENCES gob_dignatario (dignatario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE per_socio_estado_hist (
    hist_id TEXT PRIMARY KEY CHECK (length(hist_id) = 36),
    socio_id TEXT NOT NULL CHECK (length(socio_id) = 36),
    estado_anterior TEXT NOT NULL CHECK (estado_anterior IN ('ACTIVO', 'RETIRADO', 'EXCLUIDO', 'FALLECIDO')),
    estado_nuevo TEXT NOT NULL CHECK (estado_nuevo IN ('ACTIVO', 'RETIRADO', 'EXCLUIDO', 'FALLECIDO')),
    causa TEXT NOT NULL CHECK (causa IN ('ADMISION', 'RETIRO', 'EXCLUSION', 'PERDIDA_DE_VINCULO', 'FALLECIMIENTO')),
    fecha_solicitud TEXT NOT NULL CHECK (date(fecha_solicitud) IS fecha_solicitud),
    fecha_efecto TEXT NOT NULL CHECK (date(fecha_efecto) IS fecha_efecto),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    FOREIGN KEY (socio_id) REFERENCES per_socio (socio_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE per_concepto_cargo (
    concepto_id TEXT PRIMARY KEY CHECK (length(concepto_id) = 36),
    codigo TEXT NOT NULL CHECK (length(codigo) <= 30),
    tipo_valor TEXT NOT NULL CHECK (tipo_valor IN ('FIJO', 'PORCENTAJE')),
    valor INTEGER NOT NULL CHECK (valor >= 0 AND abs(valor) <= 999999999999999),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    vigente_hasta TEXT CHECK (date(vigente_hasta) IS vigente_hasta),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    CHECK (vigente_hasta IS NULL OR vigente_hasta >= vigente_desde),
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE per_cargo_socio (
    cargo_socio_id TEXT PRIMARY KEY CHECK (length(cargo_socio_id) = 36),
    socio_id TEXT CHECK (length(socio_id) = 36),
    concepto_id TEXT NOT NULL CHECK (length(concepto_id) = 36),
    sesion_id TEXT CHECK (length(sesion_id) = 36),
    fecha TEXT NOT NULL CHECK (date(fecha) IS fecha),
    valor INTEGER NOT NULL CHECK (valor >= 0 AND abs(valor) <= 999999999999999),
    pagado INTEGER NOT NULL DEFAULT 0 CHECK (pagado >= 0 AND abs(pagado) <= 999999999999999),
    estado TEXT NOT NULL CHECK (estado IN ('PENDIENTE', 'PAGADO', 'CONDONADO')),
    resolucion_condonacion_id TEXT CHECK (length(resolucion_condonacion_id) = 36),
    CHECK ((estado = 'CONDONADO') = (resolucion_condonacion_id IS NOT NULL)),
    FOREIGN KEY (socio_id) REFERENCES per_socio (socio_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (concepto_id) REFERENCES per_concepto_cargo (concepto_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (sesion_id) REFERENCES gob_sesion (sesion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_condonacion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE per_liquidacion_haberes (
    liquidacion_id TEXT PRIMARY KEY CHECK (length(liquidacion_id) = 36),
    socio_id TEXT NOT NULL UNIQUE CHECK (length(socio_id) = 36),
    fecha_perdida_calidad TEXT NOT NULL CHECK (date(fecha_perdida_calidad) IS fecha_perdida_calidad),
    saldo_ahorro INTEGER NOT NULL CHECK (saldo_ahorro >= 0 AND abs(saldo_ahorro) <= 999999999999999),
    interes_pendiente INTEGER NOT NULL CHECK (interes_pendiente >= 0 AND abs(interes_pendiente) <= 999999999999999),
    deudas_compensadas INTEGER NOT NULL CHECK (deudas_compensadas >= 0 AND abs(deudas_compensadas) <= 999999999999999),
    valor_neto INTEGER NOT NULL DEFAULT 0 CHECK (valor_neto >= 0 AND abs(valor_neto) <= 999999999999999),
    fecha_limite TEXT NOT NULL CHECK (date(fecha_limite) IS fecha_limite),
    fecha_pago TEXT CHECK (date(fecha_pago) IS fecha_pago),
    transaccion_id TEXT CHECK (length(transaccion_id) = 36),
    FOREIGN KEY (socio_id) REFERENCES per_socio (socio_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (transaccion_id) REFERENCES tes_transaccion (transaccion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE aho_cuenta_ahorro (
    cuenta_ahorro_id TEXT PRIMARY KEY CHECK (length(cuenta_ahorro_id) = 36),
    socio_id TEXT NOT NULL UNIQUE CHECK (length(socio_id) = 36),
    numero_cuenta TEXT NOT NULL UNIQUE CHECK (length(trim(numero_cuenta)) > 0 AND length(numero_cuenta) <= 32),
    tipo_cuenta TEXT NOT NULL CHECK (tipo_cuenta IN ('V')),
    tipo_deposito TEXT NOT NULL CHECK (tipo_deposito IN ('DA')),
    fecha_apertura TEXT NOT NULL CHECK (date(fecha_apertura) IS fecha_apertura),
    saldo_contable INTEGER NOT NULL DEFAULT 0 CHECK (saldo_contable >= 0 AND abs(saldo_contable) <= 999999999999999),
    saldo_bloqueado INTEGER NOT NULL DEFAULT 0 CHECK (saldo_bloqueado >= 0 AND abs(saldo_bloqueado) <= 999999999999999),
    interes_acumulado INTEGER NOT NULL DEFAULT 0 CHECK (interes_acumulado >= 0 AND abs(interes_acumulado) <= 999999999999999),
    saldo_promedio_mes INTEGER NOT NULL DEFAULT 0 CHECK (saldo_promedio_mes >= 0 AND abs(saldo_promedio_mes) <= 999999999999999),
    fecha_ultimo_movimiento TEXT CHECK (date(fecha_ultimo_movimiento) IS fecha_ultimo_movimiento),
    estado TEXT NOT NULL DEFAULT 'ACTIVA' CHECK (estado IN ('ACTIVA', 'INACTIVA', 'BLOQUEADA', 'CANCELADA')),
    fecha_cierre TEXT CHECK (date(fecha_cierre) IS fecha_cierre),
    causal_cierre TEXT CHECK (length(causal_cierre) <= 30),
    FOREIGN KEY (socio_id) REFERENCES per_socio (socio_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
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
CREATE TABLE aho_contrato_ahorro (
    cuenta_ahorro_id TEXT NOT NULL CHECK (length(cuenta_ahorro_id) = 36),
    version_producto_id TEXT NOT NULL CHECK (length(version_producto_id) = 36),
    PRIMARY KEY (cuenta_ahorro_id),
    FOREIGN KEY (cuenta_ahorro_id) REFERENCES aho_cuenta_ahorro (cuenta_ahorro_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (version_producto_id) REFERENCES aho_version_producto (version_producto_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    UNIQUE (cuenta_ahorro_id, version_producto_id)
) STRICT, WITHOUT ROWID;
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
CREATE TABLE aho_interes_ahorro_diario (
    devengo_id TEXT PRIMARY KEY CHECK (length(devengo_id) = 36),
    cuenta_ahorro_id TEXT NOT NULL CHECK (length(cuenta_ahorro_id) = 36),
    fecha TEXT NOT NULL CHECK (date(fecha) IS fecha),
    saldo_base INTEGER NOT NULL CHECK (saldo_base >= 0 AND abs(saldo_base) <= 999999999999999),
    tasa INTEGER NOT NULL CHECK (abs(tasa) <= 999999999),
    base_dias INTEGER NOT NULL DEFAULT 360 CHECK (base_dias >= 0),
    interes INTEGER NOT NULL DEFAULT 0 CHECK (interes >= 0 AND abs(interes) <= 999999999999999),
    capitalizacion_id TEXT CHECK (length(capitalizacion_id) = 36),
    UNIQUE (cuenta_ahorro_id, fecha),
    CHECK (base_dias > 0),
    FOREIGN KEY (cuenta_ahorro_id) REFERENCES aho_cuenta_ahorro (cuenta_ahorro_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (capitalizacion_id) REFERENCES aho_capitalizacion_ahorro (capitalizacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE aho_capitalizacion_ahorro (
    capitalizacion_id TEXT PRIMARY KEY CHECK (length(capitalizacion_id) = 36),
    cuenta_ahorro_id TEXT NOT NULL CHECK (length(cuenta_ahorro_id) = 36),
    periodo TEXT NOT NULL CHECK (date(periodo || '-01') IS periodo || '-01' AND length(periodo) <= 30),
    interes_total INTEGER NOT NULL CHECK (interes_total >= 0 AND abs(interes_total) <= 999999999999999),
    movimiento_id TEXT NOT NULL CHECK (length(movimiento_id) = 36),
    UNIQUE (cuenta_ahorro_id, periodo),
    FOREIGN KEY (cuenta_ahorro_id) REFERENCES aho_cuenta_ahorro (cuenta_ahorro_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (movimiento_id) REFERENCES aho_movimiento_ahorro (movimiento_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE aho_corte_cuenta_ahorro (
    cuenta_ahorro_id TEXT NOT NULL CHECK (length(cuenta_ahorro_id) = 36),
    fecha_corte TEXT NOT NULL CHECK (date(fecha_corte) IS fecha_corte),
    periodo_contable_id TEXT NOT NULL CHECK (length(periodo_contable_id) = 36),
    saldo_inicial INTEGER NOT NULL CHECK (abs(saldo_inicial) <= 999999999999999),
    valor_ingresos INTEGER NOT NULL CHECK (valor_ingresos >= 0 AND abs(valor_ingresos) <= 999999999999999),
    valor_egresos INTEGER NOT NULL CHECK (valor_egresos >= 0 AND abs(valor_egresos) <= 999999999999999),
    numero_ingresos INTEGER NOT NULL CHECK (numero_ingresos >= 0),
    numero_egresos INTEGER NOT NULL CHECK (numero_egresos >= 0),
    saldo_final INTEGER NOT NULL CHECK (abs(saldo_final) <= 999999999999999),
    interes_por_pagar INTEGER NOT NULL CHECK (interes_por_pagar >= 0 AND abs(interes_por_pagar) <= 999999999999999),
    tasa_vigente INTEGER NOT NULL CHECK (abs(tasa_vigente) <= 999999999),
    fecha_ultima_transaccion TEXT NOT NULL CHECK (date(fecha_ultima_transaccion) IS fecha_ultima_transaccion),
    estado_operacion TEXT NOT NULL CHECK (estado_operacion IN ('NV', 'VG')),
    estado_cuenta TEXT NOT NULL CHECK (length(estado_cuenta) <= 30),
    PRIMARY KEY (cuenta_ahorro_id, fecha_corte),
    CHECK (saldo_final = saldo_inicial + valor_ingresos - valor_egresos),
    FOREIGN KEY (cuenta_ahorro_id) REFERENCES aho_cuenta_ahorro (cuenta_ahorro_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (periodo_contable_id) REFERENCES con_periodo_contable (periodo_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT, WITHOUT ROWID;
CREATE TABLE aho_bloqueo_ahorro (
    bloqueo_id TEXT PRIMARY KEY CHECK (length(bloqueo_id) = 36),
    cuenta_ahorro_id TEXT CHECK (length(cuenta_ahorro_id) = 36),
    tipo TEXT NOT NULL CHECK (tipo IN ('ENCAJE_CREDITO', 'GARANTE', 'JUDICIAL', 'RETENCION_PLA')),
    credito_id TEXT CHECK (length(credito_id) = 36),
    valor INTEGER NOT NULL CHECK (valor >= 0 AND abs(valor) <= 999999999999999),
    desde TEXT NOT NULL CHECK (date(desde) IS desde),
    hasta TEXT CHECK (date(hasta) IS hasta),
    estado TEXT NOT NULL CHECK (estado IN ('VIGENTE', 'LIBERADO')),
    orden_numero TEXT CHECK (length(trim(orden_numero)) > 0 AND length(orden_numero) <= 200),
    orden_autoridad TEXT CHECK (length(trim(orden_autoridad)) > 0 AND length(orden_autoridad) <= 200),
    orden_recibida_en TEXT CHECK (strftime('%Y-%m-%dT%H:%M:%S', orden_recibida_en) IS substr(orden_recibida_en, 1, 19) AND orden_recibida_en LIKE '%Z'),
    ratificacion_numero TEXT CHECK (length(trim(ratificacion_numero)) > 0 AND length(ratificacion_numero) <= 200),
    levantamiento_numero TEXT CHECK (length(trim(levantamiento_numero)) > 0 AND length(levantamiento_numero) <= 200),
    CHECK (hasta IS NULL OR hasta >= desde),
    CHECK ((estado = 'VIGENTE' AND hasta IS NULL) OR (estado = 'LIBERADO' AND hasta IS NOT NULL)),
    CHECK (tipo NOT IN ('JUDICIAL', 'RETENCION_PLA') OR (orden_numero IS NOT NULL AND orden_autoridad IS NOT NULL AND orden_recibida_en IS NOT NULL)),
    CHECK (tipo IN ('JUDICIAL', 'RETENCION_PLA') OR (orden_numero IS NULL AND orden_autoridad IS NULL AND orden_recibida_en IS NULL AND levantamiento_numero IS NULL)),
    CHECK (ratificacion_numero IS NULL OR tipo = 'RETENCION_PLA'),
    CHECK (estado = 'VIGENTE' OR tipo NOT IN ('JUDICIAL', 'RETENCION_PLA') OR levantamiento_numero IS NOT NULL),
    FOREIGN KEY (cuenta_ahorro_id) REFERENCES aho_cuenta_ahorro (cuenta_ahorro_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (credito_id) REFERENCES cre_credito (credito_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_segmento_credito (
    segmento_id TEXT PRIMARY KEY CHECK (length(segmento_id) = 36),
    codigo TEXT NOT NULL CHECK (length(trim(codigo)) > 0 AND length(codigo) <= 200),
    nombre TEXT NOT NULL CHECK (length(trim(nombre)) > 0 AND length(nombre) <= 200)
) STRICT;
CREATE TABLE cre_tasa_maxima (
    tasa_maxima_id TEXT PRIMARY KEY CHECK (length(tasa_maxima_id) = 36),
    segmento_id TEXT NOT NULL CHECK (length(segmento_id) = 36),
    norma_id TEXT NOT NULL CHECK (length(norma_id) = 36),
    tasa_efectiva_maxima INTEGER NOT NULL CHECK (tasa_efectiva_maxima >= 0 AND abs(tasa_efectiva_maxima) <= 999999999),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    vigente_hasta TEXT CHECK (date(vigente_hasta) IS vigente_hasta),
    registrado_en TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')) CHECK (strftime('%Y-%m-%dT%H:%M:%S', registrado_en) IS substr(registrado_en, 1, 19) AND registrado_en LIKE '%Z'),
    CHECK (vigente_hasta IS NULL OR vigente_hasta >= vigente_desde),
    FOREIGN KEY (segmento_id) REFERENCES cre_segmento_credito (segmento_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (norma_id) REFERENCES reg_norma (norma_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_producto_credito (
    producto_id TEXT PRIMARY KEY CHECK (length(producto_id) = 36),
    segmento_id TEXT NOT NULL CHECK (length(segmento_id) = 36),
    nombre TEXT NOT NULL CHECK (length(trim(nombre)) > 0 AND length(nombre) <= 200),
    metodo TEXT NOT NULL CHECK (metodo IN ('FRANCES', 'ALEMAN')),
    tasa_nominal_anual INTEGER NOT NULL CHECK (tasa_nominal_anual >= 0 AND abs(tasa_nominal_anual) <= 999999999),
    monto_maximo INTEGER NOT NULL CHECK (monto_maximo >= 0 AND abs(monto_maximo) <= 999999999999999),
    plazo_max_meses INTEGER NOT NULL CHECK (plazo_max_meses >= 0),
    pct_encaje INTEGER NOT NULL CHECK (abs(pct_encaje) <= 999999999),
    garantes_requeridos INTEGER NOT NULL CHECK (garantes_requeridos >= 0),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    FOREIGN KEY (producto_id) REFERENCES cmp_producto_financiero (producto_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (segmento_id) REFERENCES cre_segmento_credito (segmento_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_canal_pago (
    canal_id TEXT PRIMARY KEY CHECK (length(canal_id) = 36),
    codigo TEXT NOT NULL CHECK (length(trim(codigo)) > 0 AND length(codigo) <= 200)
) STRICT;
CREATE TABLE cre_orden_imputacion (
    producto_id TEXT NOT NULL CHECK (length(producto_id) = 36),
    canal_id TEXT NOT NULL CHECK (length(canal_id) = 36),
    componente TEXT NOT NULL CHECK (componente IN ('MORA', 'INTERES', 'CAPITAL')),
    orden INTEGER NOT NULL CHECK (orden >= 0),
    PRIMARY KEY (producto_id, canal_id, componente),
    FOREIGN KEY (producto_id) REFERENCES cre_producto_credito (producto_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (canal_id) REFERENCES cre_canal_pago (canal_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT, WITHOUT ROWID;
CREATE TABLE cre_solicitud_credito (
    solicitud_id TEXT PRIMARY KEY CHECK (length(solicitud_id) = 36),
    socio_id TEXT NOT NULL CHECK (length(socio_id) = 36),
    producto_id TEXT NOT NULL CHECK (length(producto_id) = 36),
    version_manual_id TEXT NOT NULL CHECK (length(version_manual_id) = 36),
    monto INTEGER NOT NULL CHECK (monto >= 0 AND abs(monto) <= 999999999999999),
    plazo_meses INTEGER NOT NULL CHECK (plazo_meses >= 0),
    destino TEXT NOT NULL CHECK (length(trim(destino)) > 0 AND length(destino) <= 200),
    capacidad_pago INTEGER NOT NULL CHECK (capacidad_pago >= 0 AND abs(capacidad_pago) <= 999999999999999),
    pct_sobre_activos INTEGER NOT NULL CHECK (abs(pct_sobre_activos) <= 999999999),
    socio_es_dignatario INTEGER NOT NULL CHECK (socio_es_dignatario IN (0, 1)),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    estado TEXT NOT NULL DEFAULT 'INGRESADA' CHECK (estado IN ('INGRESADA', 'EN_ANALISIS', 'APROBADA', 'NEGADA', 'DESISTIDA')),
    FOREIGN KEY (socio_id) REFERENCES per_socio (socio_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (producto_id) REFERENCES cre_producto_credito (producto_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (version_manual_id) REFERENCES pla_version_manual (version_manual_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_credito (
    credito_id TEXT PRIMARY KEY CHECK (length(credito_id) = 36),
    numero_operacion TEXT NOT NULL UNIQUE CHECK (length(trim(numero_operacion)) > 0 AND length(numero_operacion) <= 32),
    solicitud_id TEXT NOT NULL CHECK (length(solicitud_id) = 36),
    socio_id TEXT NOT NULL CHECK (length(socio_id) = 36),
    producto_id TEXT NOT NULL CHECK (length(producto_id) = 36),
    monto INTEGER NOT NULL CHECK (monto >= 0 AND abs(monto) <= 999999999999999),
    numero_cuotas INTEGER NOT NULL CHECK (numero_cuotas >= 0),
    periodicidad_pago TEXT NOT NULL CHECK (length(periodicidad_pago) <= 30),
    tipo_origen TEXT NOT NULL CHECK (tipo_origen IN ('NUEVA', 'NOVACION', 'REFINANCIAMIENTO', 'REESTRUCTURACION')),
    financiamiento_id TEXT CHECK (length(financiamiento_id) = 36),
    origen_operacion TEXT NOT NULL CHECK (length(origen_operacion) <= 30),
    tipo_operacion TEXT NOT NULL CHECK (length(tipo_operacion) <= 30),
    condicion_mujer_emprendedora TEXT CHECK (condicion_mujer_emprendedora IN ('MEF', 'MEN', 'NA')),
    destino_financiero TEXT NOT NULL CHECK (length(destino_financiero) <= 30),
    actividad_destino TEXT NOT NULL CHECK (length(actividad_destino) <= 30),
    parroquia_destino_id TEXT NOT NULL CHECK (length(parroquia_destino_id) <= 30),
    causal_vinculacion TEXT CHECK (length(causal_vinculacion) <= 30),
    clase_garantia TEXT CHECK (clase_garantia IN ('GQ', 'GR')),
    fecha_concesion TEXT NOT NULL CHECK (date(fecha_concesion) IS fecha_concesion),
    fecha_vencimiento TEXT NOT NULL CHECK (date(fecha_vencimiento) IS fecha_vencimiento),
    tasa_nominal_anual INTEGER NOT NULL CHECK (tasa_nominal_anual >= 0 AND abs(tasa_nominal_anual) <= 999999999),
    tasa_efectiva_anual INTEGER NOT NULL CHECK (tasa_efectiva_anual >= 0 AND abs(tasa_efectiva_anual) <= 999999999),
    fecha_desembolso TEXT CHECK (date(fecha_desembolso) IS fecha_desembolso),
    tasa_maxima_aplicada INTEGER CHECK (tasa_maxima_aplicada >= 0 AND abs(tasa_maxima_aplicada) <= 999999999),
    interes_devengado INTEGER NOT NULL DEFAULT 0 CHECK (interes_devengado >= 0 AND abs(interes_devengado) <= 999999999999999),
    interes_en_suspenso INTEGER NOT NULL DEFAULT 0 CHECK (interes_en_suspenso >= 0 AND abs(interes_en_suspenso) <= 999999999999999),
    saldo_capital INTEGER NOT NULL DEFAULT 0 CHECK (saldo_capital >= 0 AND abs(saldo_capital) <= 999999999999999),
    capital_vencido INTEGER NOT NULL DEFAULT 0 CHECK (capital_vencido >= 0 AND abs(capital_vencido) <= 999999999999999),
    dias_mora INTEGER NOT NULL DEFAULT 0 CHECK (dias_mora >= 0),
    estado_cartera TEXT NOT NULL DEFAULT 'POR_VENCER' CHECK (estado_cartera IN ('POR_VENCER', 'NO_DEVENGA', 'VENCIDA', 'CASTIGADA')),
    estado TEXT NOT NULL DEFAULT 'VIGENTE' CHECK (estado IN ('CONCEDIDO', 'VIGENTE', 'CANCELADO', 'CASTIGADO')),
    CHECK (fecha_vencimiento > fecha_concesion),
    CHECK (fecha_vencimiento <= date(fecha_concesion, '+30 years')),
    CHECK (tasa_nominal_anual > 0),
    CHECK (monto > 0),
    CHECK (fecha_desembolso IS NULL OR tasa_maxima_aplicada IS NOT NULL),
    FOREIGN KEY (solicitud_id) REFERENCES cre_solicitud_credito (solicitud_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (socio_id) REFERENCES per_socio (socio_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (producto_id) REFERENCES cre_producto_credito (producto_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (financiamiento_id) REFERENCES tes_financiamiento (financiamiento_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (parroquia_destino_id) REFERENCES reg_parroquia (parroquia_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_titulo_credito (
    titulo_id TEXT PRIMARY KEY CHECK (length(titulo_id) = 36),
    credito_id TEXT NOT NULL UNIQUE CHECK (length(credito_id) = 36),
    tipo TEXT NOT NULL CHECK (tipo IN ('PAGARE', 'LETRA')),
    numero TEXT NOT NULL CHECK (length(trim(numero)) > 0 AND length(numero) <= 200),
    fecha_suscripcion TEXT NOT NULL CHECK (date(fecha_suscripcion) IS fecha_suscripcion),
    custodio TEXT NOT NULL CHECK (length(trim(custodio)) > 0 AND length(custodio) <= 200),
    archivo_id TEXT CHECK (length(archivo_id) = 36),
    fecha_devolucion TEXT CHECK (date(fecha_devolucion) IS fecha_devolucion),
    FOREIGN KEY (credito_id) REFERENCES cre_credito (credito_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_garante_credito (
    garante_id TEXT PRIMARY KEY CHECK (length(garante_id) = 36),
    credito_id TEXT NOT NULL CHECK (length(credito_id) = 36),
    socio_garante_id TEXT NOT NULL CHECK (length(socio_garante_id) = 36),
    pct_bloqueo INTEGER NOT NULL CHECK (abs(pct_bloqueo) <= 999999999),
    FOREIGN KEY (credito_id) REFERENCES cre_credito (credito_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (socio_garante_id) REFERENCES per_socio (socio_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_cuota_credito (
    cuota_id TEXT PRIMARY KEY CHECK (length(cuota_id) = 36),
    credito_id TEXT NOT NULL CHECK (length(credito_id) = 36),
    numero INTEGER NOT NULL CHECK (numero >= 0),
    vencimiento TEXT NOT NULL CHECK (date(vencimiento) IS vencimiento),
    capital INTEGER NOT NULL CHECK (capital >= 0 AND abs(capital) <= 999999999999999),
    interes INTEGER NOT NULL CHECK (interes >= 0 AND abs(interes) <= 999999999999999),
    capital_pagado INTEGER NOT NULL DEFAULT 0 CHECK (capital_pagado >= 0 AND abs(capital_pagado) <= 999999999999999),
    interes_pagado INTEGER NOT NULL DEFAULT 0 CHECK (interes_pagado >= 0 AND abs(interes_pagado) <= 999999999999999),
    estado TEXT NOT NULL CHECK (estado IN ('PENDIENTE', 'PARCIAL', 'PAGADA', 'VENCIDA')),
    UNIQUE (credito_id, numero),
    FOREIGN KEY (credito_id) REFERENCES cre_credito (credito_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_cargo_credito (
    cargo_id TEXT PRIMARY KEY CHECK (length(cargo_id) = 36),
    cuota_id TEXT NOT NULL CHECK (length(cuota_id) = 36),
    tipo TEXT NOT NULL CHECK (tipo IN ('MORA')),
    base_capital_vencido INTEGER NOT NULL CHECK (base_capital_vencido >= 0 AND abs(base_capital_vencido) <= 999999999999999),
    valor INTEGER NOT NULL CHECK (valor >= 0 AND abs(valor) <= 999999999999999),
    pagado INTEGER NOT NULL DEFAULT 0 CHECK (pagado >= 0 AND abs(pagado) <= 999999999999999),
    condonado INTEGER NOT NULL DEFAULT 0 CHECK (condonado >= 0 AND abs(condonado) <= 999999999999999),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    FOREIGN KEY (cuota_id) REFERENCES cre_cuota_credito (cuota_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_gestion_cobranza (
    gestion_id TEXT PRIMARY KEY CHECK (length(gestion_id) = 36),
    credito_id TEXT NOT NULL CHECK (length(credito_id) = 36),
    etapa TEXT NOT NULL CHECK (etapa IN ('PREVENTIVA', 'EXTRAJUDICIAL', 'JUDICIAL')),
    fecha TEXT NOT NULL CHECK (date(fecha) IS fecha),
    medio TEXT NOT NULL CHECK (medio IN ('RECORDATORIO_PREVIO', 'LLAMADA', 'VISITA', 'NOTIFICACION_GARANTE', 'DEMANDA')),
    resultado TEXT NOT NULL CHECK (resultado IN ('CONTACTADO', 'COMPROMISO_PAGO', 'PAGO', 'SIN_CONTACTO', 'NEGATIVA')),
    compromiso_pago TEXT CHECK (date(compromiso_pago) IS compromiso_pago),
    numero_juicio TEXT CHECK (length(numero_juicio) <= 30),
    gestor_id TEXT NOT NULL CHECK (length(gestor_id) = 36),
    FOREIGN KEY (credito_id) REFERENCES cre_credito (credito_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (gestor_id) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_limite_exposicion (
    limite_id TEXT PRIMARY KEY CHECK (length(limite_id) = 36),
    version_manual_id TEXT NOT NULL CHECK (length(version_manual_id) = 36),
    dimension TEXT NOT NULL CHECK (dimension IN ('DEUDOR', 'ACTIVIDAD', 'PRODUCTO', 'SEGMENTO', 'RENOVACIONES', 'PRECANCELACIONES', 'MORA_TOLERADA')),
    valor_dimension TEXT NOT NULL CHECK (length(trim(valor_dimension)) > 0 AND length(valor_dimension) <= 200),
    limite_pct INTEGER NOT NULL CHECK (abs(limite_pct) <= 999999999),
    limite_monto INTEGER NOT NULL CHECK (limite_monto >= 0 AND abs(limite_monto) <= 999999999999999),
    base TEXT NOT NULL CHECK (base IN ('ACTIVOS', 'CARTERA_TOTAL', 'PATRIMONIO')),
    articulo_id TEXT CHECK (length(articulo_id) = 36),
    registrado_en TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')) CHECK (strftime('%Y-%m-%dT%H:%M:%S', registrado_en) IS substr(registrado_en, 1, 19) AND registrado_en LIKE '%Z'),
    FOREIGN KEY (version_manual_id) REFERENCES pla_version_manual (version_manual_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (articulo_id) REFERENCES reg_articulo_norma (articulo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_criterio_tasa (
    criterio_id TEXT PRIMARY KEY CHECK (length(criterio_id) = 36),
    producto_id TEXT NOT NULL CHECK (length(producto_id) = 36),
    version_manual_id TEXT NOT NULL CHECK (length(version_manual_id) = 36),
    monto_desde INTEGER NOT NULL CHECK (monto_desde >= 0 AND abs(monto_desde) <= 999999999999999),
    monto_hasta INTEGER CHECK (monto_hasta >= 0 AND abs(monto_hasta) <= 999999999999999),
    plazo_desde INTEGER NOT NULL CHECK (plazo_desde >= 0),
    plazo_hasta INTEGER CHECK (plazo_hasta >= 0),
    tipo_garantia TEXT NOT NULL CHECK (tipo_garantia IN ('GQ', 'GR')),
    destino TEXT NOT NULL CHECK (length(trim(destino)) > 0 AND length(destino) <= 200),
    tasa_nominal_anual INTEGER NOT NULL CHECK (tasa_nominal_anual >= 0 AND abs(tasa_nominal_anual) <= 999999999),
    registrado_en TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')) CHECK (strftime('%Y-%m-%dT%H:%M:%S', registrado_en) IS substr(registrado_en, 1, 19) AND registrado_en LIKE '%Z'),
    CHECK (monto_hasta IS NULL OR monto_hasta >= monto_desde),
    CHECK (plazo_hasta IS NULL OR plazo_hasta >= plazo_desde),
    FOREIGN KEY (producto_id) REFERENCES cre_producto_credito (producto_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (version_manual_id) REFERENCES pla_version_manual (version_manual_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_perfil_sujeto_credito (
    perfil_sujeto_id TEXT PRIMARY KEY CHECK (length(perfil_sujeto_id) = 36),
    producto_id TEXT NOT NULL CHECK (length(producto_id) = 36),
    edad_min INTEGER NOT NULL CHECK (edad_min >= 0),
    edad_max INTEGER NOT NULL CHECK (edad_max >= 0),
    actividades TEXT NOT NULL CHECK (length(trim(actividades)) > 0 AND length(actividades) <= 2000),
    genero TEXT NOT NULL CHECK (length(genero) <= 30),
    ingreso_minimo INTEGER NOT NULL CHECK (ingreso_minimo >= 0 AND abs(ingreso_minimo) <= 999999999999999),
    CHECK (edad_max IS NULL OR edad_max >= edad_min),
    FOREIGN KEY (producto_id) REFERENCES cre_producto_credito (producto_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_requisito_documental (
    requisito_documental_id TEXT PRIMARY KEY CHECK (length(requisito_documental_id) = 36),
    producto_id TEXT NOT NULL CHECK (length(producto_id) = 36),
    documento TEXT NOT NULL CHECK (length(trim(documento)) > 0 AND length(documento) <= 200),
    obligatorio INTEGER NOT NULL CHECK (obligatorio IN (0, 1)),
    aplica_garante INTEGER NOT NULL CHECK (aplica_garante IN (0, 1)),
    FOREIGN KEY (producto_id) REFERENCES cre_producto_credito (producto_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_analisis_credito (
    analisis_id TEXT PRIMARY KEY CHECK (length(analisis_id) = 36),
    solicitud_id TEXT NOT NULL UNIQUE CHECK (length(solicitud_id) = 36),
    ingresos INTEGER NOT NULL CHECK (ingresos >= 0 AND abs(ingresos) <= 999999999999999),
    gastos INTEGER NOT NULL CHECK (gastos >= 0 AND abs(gastos) <= 999999999999999),
    capacidad_pago INTEGER NOT NULL CHECK (capacidad_pago >= 0 AND abs(capacidad_pago) <= 999999999999999),
    cuota_propuesta INTEGER NOT NULL CHECK (cuota_propuesta >= 0 AND abs(cuota_propuesta) <= 999999999999999),
    ratio_endeudamiento INTEGER NOT NULL CHECK (abs(ratio_endeudamiento) <= 999999999),
    sobreendeudado INTEGER NOT NULL CHECK (sobreendeudado IN (0, 1)),
    puntaje_caracter INTEGER NOT NULL CHECK (puntaje_caracter >= 0),
    puntaje_capacidad INTEGER NOT NULL CHECK (puntaje_capacidad >= 0),
    puntaje_capital INTEGER NOT NULL CHECK (puntaje_capital >= 0),
    puntaje_colateral INTEGER NOT NULL CHECK (puntaje_colateral >= 0),
    puntaje_condiciones INTEGER NOT NULL CHECK (puntaje_condiciones >= 0),
    recomendacion TEXT NOT NULL CHECK (recomendacion IN ('APROBAR', 'NEGAR', 'APROBAR_CON_CONDICIONES')),
    analista_id TEXT CHECK (length(analista_id) = 36),
    FOREIGN KEY (solicitud_id) REFERENCES cre_solicitud_credito (solicitud_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (analista_id) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_consulta_buro (
    consulta_buro_id TEXT PRIMARY KEY CHECK (length(consulta_buro_id) = 36),
    analisis_id TEXT NOT NULL CHECK (length(analisis_id) = 36),
    buro TEXT NOT NULL CHECK (length(trim(buro)) > 0 AND length(buro) <= 200),
    fecha TEXT NOT NULL CHECK (strftime('%Y-%m-%dT%H:%M:%S', fecha) IS substr(fecha, 1, 19) AND fecha LIKE '%Z'),
    puntaje INTEGER NOT NULL CHECK (puntaje >= 0),
    deuda_sistema INTEGER NOT NULL CHECK (deuda_sistema >= 0 AND abs(deuda_sistema) <= 999999999999999),
    max_dias_mora INTEGER NOT NULL CHECK (max_dias_mora >= 0),
    consentimiento_id TEXT NOT NULL CHECK (length(consentimiento_id) = 36),
    archivo_id TEXT CHECK (length(archivo_id) = 36),
    FOREIGN KEY (analisis_id) REFERENCES cre_analisis_credito (analisis_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (consentimiento_id) REFERENCES per_consentimiento_datos (consentimiento_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_nivel_aprobacion (
    nivel_id TEXT PRIMARY KEY CHECK (length(nivel_id) = 36),
    version_manual_id TEXT NOT NULL CHECK (length(version_manual_id) = 36),
    monto_desde INTEGER NOT NULL CHECK (monto_desde >= 0 AND abs(monto_desde) <= 999999999999999),
    monto_hasta INTEGER CHECK (monto_hasta >= 0 AND abs(monto_hasta) <= 999999999999999),
    riesgo_max TEXT NOT NULL CHECK (riesgo_max IN ('BAJO', 'MEDIO', 'ALTO')),
    organo_id TEXT NOT NULL CHECK (length(organo_id) = 36),
    firmas_requeridas INTEGER NOT NULL CHECK (firmas_requeridas >= 0),
    registrado_en TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')) CHECK (strftime('%Y-%m-%dT%H:%M:%S', registrado_en) IS substr(registrado_en, 1, 19) AND registrado_en LIKE '%Z'),
    CHECK (monto_hasta IS NULL OR monto_hasta >= monto_desde),
    FOREIGN KEY (version_manual_id) REFERENCES pla_version_manual (version_manual_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (organo_id) REFERENCES gob_organo (organo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_aprobacion_credito (
    aprobacion_credito_id TEXT PRIMARY KEY CHECK (length(aprobacion_credito_id) = 36),
    solicitud_id TEXT NOT NULL CHECK (length(solicitud_id) = 36),
    nivel_id TEXT NOT NULL CHECK (length(nivel_id) = 36),
    dignatario_id TEXT NOT NULL CHECK (length(dignatario_id) = 36),
    decision TEXT NOT NULL CHECK (decision IN ('APRUEBA', 'NIEGA', 'CONDICIONA')),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    fecha TEXT NOT NULL CHECK (strftime('%Y-%m-%dT%H:%M:%S', fecha) IS substr(fecha, 1, 19) AND fecha LIKE '%Z'),
    conflicto_interes INTEGER NOT NULL CHECK (conflicto_interes IN (0, 1)),
    FOREIGN KEY (solicitud_id) REFERENCES cre_solicitud_credito (solicitud_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (nivel_id) REFERENCES cre_nivel_aprobacion (nivel_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (dignatario_id) REFERENCES gob_dignatario (dignatario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_excepcion_credito (
    excepcion_id TEXT PRIMARY KEY CHECK (length(excepcion_id) = 36),
    solicitud_id TEXT NOT NULL CHECK (length(solicitud_id) = 36),
    politica_exceptuada TEXT NOT NULL CHECK (length(trim(politica_exceptuada)) > 0 AND length(politica_exceptuada) <= 2000),
    justificacion TEXT CHECK (length(justificacion) <= 2000),
    aprobado_por TEXT CHECK (length(aprobado_por) = 36),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    FOREIGN KEY (solicitud_id) REFERENCES cre_solicitud_credito (solicitud_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (aprobado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_expediente_credito (
    expediente_credito_id TEXT PRIMARY KEY CHECK (length(expediente_credito_id) = 36),
    solicitud_id TEXT NOT NULL UNIQUE CHECK (length(solicitud_id) = 36),
    ubicacion_fisica TEXT NOT NULL CHECK (length(trim(ubicacion_fisica)) > 0 AND length(ubicacion_fisica) <= 200),
    estado TEXT NOT NULL CHECK (estado IN ('COMPLETO', 'INCOMPLETO')),
    fecha_cierre TEXT CHECK (date(fecha_cierre) IS fecha_cierre),
    FOREIGN KEY (solicitud_id) REFERENCES cre_solicitud_credito (solicitud_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_documento_credito (
    documento_credito_id TEXT PRIMARY KEY CHECK (length(documento_credito_id) = 36),
    expediente_credito_id TEXT CHECK (length(expediente_credito_id) = 36),
    requisito_documental_id TEXT NOT NULL CHECK (length(requisito_documental_id) = 36),
    tipo TEXT NOT NULL CHECK (tipo IN ('SOLICITUD', 'CONTRATO', 'PAGARE', 'TABLA', 'AVALUO', 'BURO', 'ACTA')),
    archivo_id TEXT CHECK (length(archivo_id) = 36),
    fecha TEXT NOT NULL CHECK (date(fecha) IS fecha),
    FOREIGN KEY (expediente_credito_id) REFERENCES cre_expediente_credito (expediente_credito_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (requisito_documental_id) REFERENCES cre_requisito_documental (requisito_documental_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_garantia_real (
    garantia_id TEXT PRIMARY KEY CHECK (length(garantia_id) = 36),
    tipo TEXT NOT NULL CHECK (tipo IN ('A12', 'A13', 'A22')),
    numero_registro TEXT NOT NULL CHECK (length(trim(numero_registro)) > 0 AND length(numero_registro) <= 200),
    persona_propietaria_id TEXT NOT NULL CHECK (length(persona_propietaria_id) = 36),
    descripcion TEXT NOT NULL CHECK (length(trim(descripcion)) > 0 AND length(descripcion) <= 2000),
    valor_avaluo INTEGER NOT NULL CHECK (valor_avaluo >= 0 AND abs(valor_avaluo) <= 999999999999999),
    valor_realizacion INTEGER NOT NULL CHECK (valor_realizacion >= 0 AND abs(valor_realizacion) <= 999999999999999),
    fecha_avaluo TEXT NOT NULL CHECK (date(fecha_avaluo) IS fecha_avaluo),
    perito TEXT CHECK (length(perito) <= 200),
    FOREIGN KEY (persona_propietaria_id) REFERENCES per_persona (persona_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_credito_garantia (
    credito_id TEXT NOT NULL CHECK (length(credito_id) = 36),
    garantia_id TEXT NOT NULL CHECK (length(garantia_id) = 36),
    valor_cubierto INTEGER NOT NULL CHECK (valor_cubierto >= 0 AND abs(valor_cubierto) <= 999999999999999),
    desde TEXT NOT NULL CHECK (date(desde) IS desde),
    hasta TEXT CHECK (date(hasta) IS hasta),
    PRIMARY KEY (credito_id, garantia_id),
    CHECK (hasta IS NULL OR hasta >= desde),
    FOREIGN KEY (credito_id) REFERENCES cre_credito (credito_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (garantia_id) REFERENCES cre_garantia_real (garantia_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT, WITHOUT ROWID;
CREATE TABLE cre_credito_origen (
    credito_id TEXT NOT NULL CHECK (length(credito_id) = 36),
    credito_anterior_id TEXT NOT NULL CHECK (length(credito_anterior_id) = 36),
    saldo_cancelado INTEGER NOT NULL CHECK (saldo_cancelado >= 0 AND abs(saldo_cancelado) <= 999999999999999),
    fecha TEXT NOT NULL CHECK (date(fecha) IS fecha),
    PRIMARY KEY (credito_id, credito_anterior_id),
    CHECK (credito_id <> credito_anterior_id),
    FOREIGN KEY (credito_id) REFERENCES cre_credito (credito_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (credito_anterior_id) REFERENCES cre_credito (credito_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT, WITHOUT ROWID;
CREATE TABLE cre_desembolso (
    desembolso_id TEXT PRIMARY KEY CHECK (length(desembolso_id) = 36),
    credito_id TEXT NOT NULL UNIQUE CHECK (length(credito_id) = 36),
    transaccion_id TEXT NOT NULL CHECK (length(transaccion_id) = 36),
    cuenta_ahorro_id TEXT NOT NULL CHECK (length(cuenta_ahorro_id) = 36),
    valor_bruto INTEGER NOT NULL CHECK (valor_bruto >= 0 AND abs(valor_bruto) <= 999999999999999),
    pct_retencion_reserva INTEGER CHECK (abs(pct_retencion_reserva) <= 999999999),
    valor_retenido_reserva INTEGER NOT NULL CHECK (valor_retenido_reserva >= 0 AND abs(valor_retenido_reserva) <= 999999999999999),
    monto_adicional_novacion INTEGER NOT NULL DEFAULT 0 CHECK (monto_adicional_novacion >= 0 AND abs(monto_adicional_novacion) <= 999999999999999),
    otros_descuentos INTEGER NOT NULL CHECK (otros_descuentos >= 0 AND abs(otros_descuentos) <= 999999999999999),
    valor_neto INTEGER NOT NULL DEFAULT 0 CHECK (valor_neto >= 0 AND abs(valor_neto) <= 999999999999999),
    fecha TEXT NOT NULL CHECK (date(fecha) IS fecha),
    FOREIGN KEY (credito_id) REFERENCES cre_credito (credito_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (transaccion_id) REFERENCES tes_transaccion (transaccion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (cuenta_ahorro_id) REFERENCES aho_cuenta_ahorro (cuenta_ahorro_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_medida_alivio (
    medida_id TEXT PRIMARY KEY CHECK (length(medida_id) = 36),
    norma_id TEXT NOT NULL CHECK (length(norma_id) = 36),
    codigo_reporte TEXT NOT NULL CHECK (length(trim(codigo_reporte)) > 0 AND length(codigo_reporte) <= 200),
    aplicable_desde TEXT NOT NULL CHECK (date(aplicable_desde) IS aplicable_desde),
    aplicable_hasta TEXT CHECK (date(aplicable_hasta) IS aplicable_hasta),
    reportar_hasta TEXT CHECK (date(reportar_hasta) IS reportar_hasta),
    FOREIGN KEY (norma_id) REFERENCES reg_norma (norma_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_medida_alivio_territorio (
    territorio_alivio_id INTEGER PRIMARY KEY AUTOINCREMENT,
    medida_id TEXT NOT NULL CHECK (length(medida_id) = 36),
    provincia_id TEXT NOT NULL CHECK (length(provincia_id) <= 30),
    canton_id TEXT CHECK (length(canton_id) <= 30),
    parroquia_id TEXT CHECK (length(parroquia_id) <= 30),
    CHECK (parroquia_id IS NULL OR canton_id IS NOT NULL),
    FOREIGN KEY (medida_id) REFERENCES cre_medida_alivio (medida_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (provincia_id) REFERENCES reg_provincia (provincia_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (canton_id) REFERENCES reg_canton (canton_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (parroquia_id) REFERENCES reg_parroquia (parroquia_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_credito_alivio (
    credito_id TEXT NOT NULL CHECK (length(credito_id) = 36),
    medida_id TEXT NOT NULL CHECK (length(medida_id) = 36),
    periodo_gracia TEXT NOT NULL CHECK (periodo_gracia IN ('K', 'I', 'KI', 'N')),
    numero_periodos_gracia INTEGER NOT NULL CHECK (numero_periodos_gracia >= 0),
    condonacion_interes INTEGER NOT NULL CHECK (condonacion_interes >= 0 AND abs(condonacion_interes) <= 999999999999999),
    condonacion_mora INTEGER NOT NULL CHECK (condonacion_mora >= 0 AND abs(condonacion_mora) <= 999999999999999),
    condonacion_gastos_legales INTEGER NOT NULL CHECK (condonacion_gastos_legales >= 0 AND abs(condonacion_gastos_legales) <= 999999999999999),
    condonacion_demanda_judicial INTEGER NOT NULL CHECK (condonacion_demanda_judicial >= 0 AND abs(condonacion_demanda_judicial) <= 999999999999999),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    archivo_id TEXT CHECK (length(archivo_id) = 36),
    PRIMARY KEY (credito_id, medida_id),
    FOREIGN KEY (credito_id) REFERENCES cre_credito (credito_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (medida_id) REFERENCES cre_medida_alivio (medida_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT, WITHOUT ROWID;
CREATE TABLE cre_cancelacion_anticipada (
    precancelacion_id TEXT PRIMARY KEY CHECK (length(precancelacion_id) = 36),
    credito_id TEXT NOT NULL CHECK (length(credito_id) = 36),
    fecha TEXT NOT NULL CHECK (date(fecha) IS fecha),
    capital_pagado INTEGER NOT NULL CHECK (capital_pagado >= 0 AND abs(capital_pagado) <= 999999999999999),
    total INTEGER NOT NULL CHECK (total IN (0, 1)),
    recalculo TEXT NOT NULL CHECK (recalculo IN ('REDUCE_PLAZO', 'REDUCE_CUOTA')),
    FOREIGN KEY (credito_id) REFERENCES cre_credito (credito_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_revision_cartera (
    revision_cartera_id TEXT PRIMARY KEY CHECK (length(revision_cartera_id) = 36),
    periodicidad TEXT NOT NULL CHECK (periodicidad IN ('MENSUAL', 'TRIMESTRAL')),
    fecha_corte TEXT NOT NULL CHECK (date(fecha_corte) IS fecha_corte),
    morosidad_ampliada INTEGER NOT NULL CHECK (abs(morosidad_ampliada) <= 999999999),
    cobertura_provisiones INTEGER NOT NULL CHECK (abs(cobertura_provisiones) <= 999999999),
    conclusiones TEXT NOT NULL CHECK (length(trim(conclusiones)) > 0 AND length(conclusiones) <= 2000),
    revisado_por TEXT CHECK (length(revisado_por) = 36),
    FOREIGN KEY (revisado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_revision_expediente (
    revision_cartera_id TEXT NOT NULL CHECK (length(revision_cartera_id) = 36),
    expediente_credito_id TEXT NOT NULL CHECK (length(expediente_credito_id) = 36),
    resultado TEXT NOT NULL CHECK (resultado IN ('CONFORME', 'OBSERVADO')),
    observaciones TEXT CHECK (length(observaciones) <= 2000),
    PRIMARY KEY (revision_cartera_id, expediente_credito_id),
    FOREIGN KEY (revision_cartera_id) REFERENCES cre_revision_cartera (revision_cartera_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (expediente_credito_id) REFERENCES cre_expediente_credito (expediente_credito_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT, WITHOUT ROWID;
CREATE TABLE cre_dacion_pago (
    dacion_id TEXT PRIMARY KEY CHECK (length(dacion_id) = 36),
    credito_id TEXT NOT NULL CHECK (length(credito_id) = 36),
    bien TEXT NOT NULL CHECK (length(trim(bien)) > 0 AND length(bien) <= 2000),
    fecha_recepcion TEXT NOT NULL CHECK (date(fecha_recepcion) IS fecha_recepcion),
    valor_avaluo INTEGER NOT NULL CHECK (valor_avaluo >= 0 AND abs(valor_avaluo) <= 999999999999999),
    deuda_extinguida INTEGER NOT NULL CHECK (deuda_extinguida >= 0 AND abs(deuda_extinguida) <= 999999999999999),
    valor_libros INTEGER NOT NULL CHECK (valor_libros >= 0 AND abs(valor_libros) <= 999999999999999),
    fecha_limite_tenencia TEXT CHECK (date(fecha_limite_tenencia) IS fecha_limite_tenencia),
    fecha_enajenacion TEXT CHECK (date(fecha_enajenacion) IS fecha_enajenacion),
    valor_enajenacion INTEGER CHECK (valor_enajenacion >= 0 AND abs(valor_enajenacion) <= 999999999999999),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    asiento_id TEXT NOT NULL CHECK (length(asiento_id) = 36),
    CHECK (fecha_limite_tenencia IS NULL OR fecha_limite_tenencia = date(fecha_recepcion, '+1 year')),
    CHECK ((fecha_enajenacion IS NULL) = (valor_enajenacion IS NULL)),
    CHECK (fecha_enajenacion IS NULL OR fecha_enajenacion >= fecha_recepcion),
    FOREIGN KEY (credito_id) REFERENCES cre_credito (credito_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (asiento_id) REFERENCES con_asiento_contable (asiento_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_remate_garantia (
    remate_id TEXT PRIMARY KEY CHECK (length(remate_id) = 36),
    garantia_id TEXT NOT NULL CHECK (length(garantia_id) = 36),
    fecha TEXT NOT NULL CHECK (date(fecha) IS fecha),
    valor_adjudicado INTEGER NOT NULL CHECK (valor_adjudicado >= 0 AND abs(valor_adjudicado) <= 999999999999999),
    juicio TEXT NOT NULL CHECK (length(trim(juicio)) > 0 AND length(juicio) <= 200),
    asiento_id TEXT NOT NULL CHECK (length(asiento_id) = 36),
    FOREIGN KEY (garantia_id) REFERENCES cre_garantia_real (garantia_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (asiento_id) REFERENCES con_asiento_contable (asiento_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_castigo_credito (
    castigo_id TEXT PRIMARY KEY CHECK (length(castigo_id) = 36),
    credito_id TEXT NOT NULL CHECK (length(credito_id) = 36),
    fecha TEXT NOT NULL CHECK (date(fecha) IS fecha),
    capital INTEGER NOT NULL CHECK (capital >= 0 AND abs(capital) <= 999999999999999),
    intereses INTEGER NOT NULL CHECK (intereses >= 0 AND abs(intereses) <= 999999999999999),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    asiento_id TEXT NOT NULL CHECK (length(asiento_id) = 36),
    FOREIGN KEY (credito_id) REFERENCES cre_credito (credito_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (asiento_id) REFERENCES con_asiento_contable (asiento_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_pago_credito (
    pago_id TEXT PRIMARY KEY CHECK (length(pago_id) = 36),
    transaccion_id TEXT NOT NULL CHECK (length(transaccion_id) = 36),
    credito_id TEXT NOT NULL CHECK (length(credito_id) = 36),
    canal_id TEXT NOT NULL CHECK (length(canal_id) = 36),
    valor INTEGER NOT NULL CHECK (valor >= 0 AND abs(valor) <= 999999999999999),
    FOREIGN KEY (transaccion_id) REFERENCES tes_transaccion (transaccion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (credito_id) REFERENCES cre_credito (credito_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (canal_id) REFERENCES cre_canal_pago (canal_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_pago_detalle (
    pago_detalle_id TEXT PRIMARY KEY CHECK (length(pago_detalle_id) = 36),
    pago_id TEXT NOT NULL CHECK (length(pago_id) = 36),
    cuota_id TEXT NOT NULL CHECK (length(cuota_id) = 36),
    cargo_id TEXT CHECK (length(cargo_id) = 36),
    componente TEXT NOT NULL CHECK (componente IN ('CAPITAL', 'INTERES', 'MORA')),
    valor INTEGER NOT NULL CHECK (valor >= 0 AND abs(valor) <= 999999999999999),
    FOREIGN KEY (pago_id) REFERENCES cre_pago_credito (pago_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (cuota_id) REFERENCES cre_cuota_credito (cuota_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (cargo_id) REFERENCES cre_cargo_credito (cargo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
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
CREATE TABLE cre_matriz_calificacion (
    matriz_calificacion_id TEXT PRIMARY KEY CHECK (length(matriz_calificacion_id) = 36),
    articulo_id TEXT NOT NULL CHECK (length(articulo_id) = 36),
    tipo_activo TEXT NOT NULL CHECK (tipo_activo IN ('CARTERA', 'CUENTA_POR_COBRAR', 'OTRO_ACTIVO', 'INVERSION', 'BIEN_ADJUDICADO')),
    segmento_id TEXT CHECK (length(segmento_id) = 36),
    categoria TEXT NOT NULL CHECK (categoria IN ('A1', 'A2', 'A3', 'B1', 'B2', 'C1', 'C2', 'D', 'E', 'A', 'B', 'C')),
    metodo TEXT NOT NULL CHECK (metodo IN ('DIAS_MORA', 'CUALITATIVO', 'DOCEAVOS')),
    dias_desde INTEGER CHECK (dias_desde >= 0),
    dias_hasta INTEGER CHECK (dias_hasta >= 0),
    pct_minimo INTEGER NOT NULL CHECK (abs(pct_minimo) <= 999999999),
    pct_maximo INTEGER NOT NULL CHECK (abs(pct_maximo) <= 999999999),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    vigente_hasta TEXT CHECK (date(vigente_hasta) IS vigente_hasta),
    registrado_en TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')) CHECK (strftime('%Y-%m-%dT%H:%M:%S', registrado_en) IS substr(registrado_en, 1, 19) AND registrado_en LIKE '%Z'),
    CHECK (vigente_hasta IS NULL OR vigente_hasta >= vigente_desde),
    CHECK (dias_hasta IS NULL OR dias_hasta >= dias_desde),
    CHECK ((tipo_activo = 'CARTERA') = (segmento_id IS NOT NULL)),
    CHECK (tipo_activo <> 'CARTERA' OR categoria IN ('A1', 'A2', 'A3', 'B1', 'B2', 'C1', 'C2', 'D', 'E')),
    CHECK (tipo_activo = 'CARTERA' OR categoria IN ('A', 'B', 'C', 'D', 'E')),
    CHECK ((metodo = 'DIAS_MORA') = (dias_desde IS NOT NULL)),
    CHECK (metodo = 'DIAS_MORA' OR dias_hasta IS NULL),
    CHECK (metodo <> 'CUALITATIVO' OR tipo_activo = 'INVERSION'),
    CHECK (metodo <> 'DOCEAVOS' OR tipo_activo = 'BIEN_ADJUDICADO'),
    CHECK (pct_minimo <= pct_maximo),
    CHECK (pct_maximo <= 100000000),
    FOREIGN KEY (articulo_id) REFERENCES reg_articulo_norma (articulo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (segmento_id) REFERENCES cre_segmento_credito (segmento_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_politica_provision (
    politica_provision_id TEXT PRIMARY KEY CHECK (length(politica_provision_id) = 36),
    matriz_calificacion_id TEXT NOT NULL CHECK (length(matriz_calificacion_id) = 36),
    pct_provision INTEGER NOT NULL CHECK (abs(pct_provision) <= 999999999),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    vigente_hasta TEXT CHECK (date(vigente_hasta) IS vigente_hasta),
    registrado_en TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')) CHECK (strftime('%Y-%m-%dT%H:%M:%S', registrado_en) IS substr(registrado_en, 1, 19) AND registrado_en LIKE '%Z'),
    CHECK (vigente_hasta IS NULL OR vigente_hasta >= vigente_desde),
    CHECK (pct_provision <= 100000000),
    FOREIGN KEY (matriz_calificacion_id) REFERENCES cre_matriz_calificacion (matriz_calificacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_corte_credito (
    credito_id TEXT NOT NULL CHECK (length(credito_id) = 36),
    fecha_corte TEXT NOT NULL CHECK (date(fecha_corte) IS fecha_corte),
    periodo_contable_id TEXT NOT NULL CHECK (length(periodo_contable_id) = 36),
    dias_mora INTEGER NOT NULL CHECK (dias_mora >= 0),
    categoria TEXT NOT NULL CHECK (categoria IN ('A1', 'A2', 'A3', 'B1', 'B2', 'C1', 'C2', 'D', 'E')),
    politica_provision_id TEXT NOT NULL CHECK (length(politica_provision_id) = 36),
    por_vencer INTEGER NOT NULL CHECK (por_vencer >= 0 AND abs(por_vencer) <= 999999999999999),
    no_devenga INTEGER NOT NULL CHECK (no_devenga >= 0 AND abs(no_devenga) <= 999999999999999),
    vencido INTEGER NOT NULL CHECK (vencido >= 0 AND abs(vencido) <= 999999999999999),
    saldo_total INTEGER NOT NULL CHECK (saldo_total >= 0 AND abs(saldo_total) <= 999999999999999),
    cuota_periodo INTEGER NOT NULL CHECK (cuota_periodo >= 0 AND abs(cuota_periodo) <= 999999999999999),
    tipo_operacion TEXT NOT NULL CHECK (length(tipo_operacion) <= 30),
    forma_cancelacion TEXT CHECK (length(forma_cancelacion) <= 30),
    valor_demanda_judicial INTEGER NOT NULL DEFAULT 0 CHECK (valor_demanda_judicial >= 0 AND abs(valor_demanda_judicial) <= 999999999999999),
    valor_castigado INTEGER NOT NULL DEFAULT 0 CHECK (valor_castigado >= 0 AND abs(valor_castigado) <= 999999999999999),
    fecha_castigo TEXT CHECK (date(fecha_castigo) IS fecha_castigo),
    cobertura_autoliquidable INTEGER NOT NULL DEFAULT 0 CHECK (cobertura_autoliquidable >= 0 AND abs(cobertura_autoliquidable) <= 999999999999999),
    base_provision INTEGER NOT NULL DEFAULT 0 CHECK (base_provision >= 0 AND abs(base_provision) <= 999999999999999),
    provision_requerida INTEGER NOT NULL DEFAULT 0 CHECK (provision_requerida >= 0 AND abs(provision_requerida) <= 999999999999999),
    provision_constituida INTEGER NOT NULL CHECK (provision_constituida >= 0 AND abs(provision_constituida) <= 999999999999999),
    interes_devengado INTEGER NOT NULL DEFAULT 0 CHECK (interes_devengado >= 0 AND abs(interes_devengado) <= 999999999999999),
    interes_en_suspenso INTEGER NOT NULL DEFAULT 0 CHECK (interes_en_suspenso >= 0 AND abs(interes_en_suspenso) <= 999999999999999),
    cobertura_hipotecaria INTEGER NOT NULL DEFAULT 0 CHECK (cobertura_hipotecaria >= 0 AND abs(cobertura_hipotecaria) <= 999999999999999),
    gastos_cobranza_extrajudicial INTEGER NOT NULL DEFAULT 0 CHECK (gastos_cobranza_extrajudicial >= 0 AND abs(gastos_cobranza_extrajudicial) <= 999999999999999),
    gastos_cobranza_judicial INTEGER NOT NULL DEFAULT 0 CHECK (gastos_cobranza_judicial >= 0 AND abs(gastos_cobranza_judicial) <= 999999999999999),
    PRIMARY KEY (credito_id, fecha_corte),
    CHECK (saldo_total = por_vencer + no_devenga + vencido),
    CHECK (provision_constituida <= saldo_total),
    CHECK (cobertura_autoliquidable <= saldo_total),
    CHECK (base_provision <= saldo_total - cobertura_autoliquidable),
    CHECK (provision_requerida <= base_provision),
    CHECK (valor_demanda_judicial = 0 OR valor_demanda_judicial >= saldo_total),
    CHECK ((valor_castigado = 0 AND fecha_castigo IS NULL) OR (valor_castigado > 0 AND fecha_castigo IS NOT NULL AND categoria = 'E')),
    FOREIGN KEY (credito_id) REFERENCES cre_credito (credito_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (periodo_contable_id) REFERENCES con_periodo_contable (periodo_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (politica_provision_id) REFERENCES cre_politica_provision (politica_provision_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT, WITHOUT ROWID;
CREATE TABLE cre_calificacion_activo (
    calificacion_activo_id TEXT PRIMARY KEY CHECK (length(calificacion_activo_id) = 36),
    periodo_contable_id TEXT NOT NULL CHECK (length(periodo_contable_id) = 36),
    fecha_corte TEXT NOT NULL CHECK (date(fecha_corte) IS fecha_corte),
    tipo_activo TEXT NOT NULL CHECK (tipo_activo IN ('CUENTA_POR_COBRAR', 'OTRO_ACTIVO', 'INVERSION', 'BIEN_ADJUDICADO')),
    cuenta_contable_id TEXT NOT NULL CHECK (length(cuenta_contable_id) = 36),
    inversion_id TEXT CHECK (length(inversion_id) = 36),
    dacion_id TEXT CHECK (length(dacion_id) = 36),
    referencia TEXT CHECK (length(referencia) <= 200),
    fecha_exigibilidad TEXT CHECK (date(fecha_exigibilidad) IS fecha_exigibilidad),
    dias_mora INTEGER NOT NULL DEFAULT 0 CHECK (dias_mora >= 0),
    categoria TEXT NOT NULL CHECK (categoria IN ('A', 'B', 'C', 'D', 'E')),
    politica_provision_id TEXT NOT NULL CHECK (length(politica_provision_id) = 36),
    exento INTEGER NOT NULL DEFAULT 0 CHECK (exento IN (0, 1)),
    fundamento TEXT CHECK (length(fundamento) <= 2000),
    saldo INTEGER NOT NULL CHECK (saldo >= 0 AND abs(saldo) <= 999999999999999),
    provision_requerida INTEGER NOT NULL DEFAULT 0 CHECK (provision_requerida >= 0 AND abs(provision_requerida) <= 999999999999999),
    provision_constituida INTEGER NOT NULL CHECK (provision_constituida >= 0 AND abs(provision_constituida) <= 999999999999999),
    CHECK (provision_constituida <= saldo),
    CHECK (provision_requerida <= saldo),
    CHECK ((tipo_activo = 'INVERSION') = (inversion_id IS NOT NULL)),
    CHECK ((tipo_activo = 'BIEN_ADJUDICADO') = (dacion_id IS NOT NULL)),
    CHECK (tipo_activo NOT IN ('CUENTA_POR_COBRAR', 'OTRO_ACTIVO') OR fecha_exigibilidad IS NOT NULL OR (categoria = 'E' AND provision_constituida = saldo)),
    CHECK (tipo_activo <> 'INVERSION' OR fundamento IS NOT NULL),
    CHECK (exento = 0 OR (tipo_activo = 'INVERSION' AND categoria = 'A' AND provision_requerida = 0)),
    CHECK (strftime('%m-%d', fecha_corte) IN ('03-31', '06-30', '09-30', '12-31')),
    FOREIGN KEY (periodo_contable_id) REFERENCES con_periodo_contable (periodo_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (cuenta_contable_id) REFERENCES con_plan_cuenta (cuenta_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (inversion_id) REFERENCES tes_inversion (inversion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (dacion_id) REFERENCES cre_dacion_pago (dacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (politica_provision_id) REFERENCES cre_politica_provision (politica_provision_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_informe_calificacion (
    informe_calificacion_id TEXT PRIMARY KEY CHECK (length(informe_calificacion_id) = 36),
    periodo_contable_id TEXT NOT NULL CHECK (length(periodo_contable_id) = 36),
    fecha_corte TEXT NOT NULL CHECK (date(fecha_corte) IS fecha_corte),
    elaborado_por TEXT NOT NULL CHECK (length(elaborado_por) = 36),
    firmado_representante TEXT CHECK (length(firmado_representante) = 36),
    resolucion_directivo_id TEXT CHECK (length(resolucion_directivo_id) = 36),
    resolucion_control_id TEXT CHECK (length(resolucion_control_id) = 36),
    archivo_id TEXT CHECK (length(archivo_id) = 36),
    asiento_id TEXT CHECK (length(asiento_id) = 36),
    estado TEXT NOT NULL DEFAULT 'BORRADOR' CHECK (estado IN ('BORRADOR', 'APROBADO', 'PRESENTADO')),
    fecha_presentacion TEXT CHECK (date(fecha_presentacion) IS fecha_presentacion),
    recomendaciones TEXT CHECK (length(recomendaciones) <= 2000),
    UNIQUE (fecha_corte),
    CHECK (strftime('%m-%d', fecha_corte) IN ('03-31', '06-30', '09-30', '12-31')),
    CHECK (estado = 'BORRADOR' OR (firmado_representante IS NOT NULL AND resolucion_directivo_id IS NOT NULL AND resolucion_control_id IS NOT NULL AND archivo_id IS NOT NULL AND recomendaciones IS NOT NULL)),
    CHECK (resolucion_directivo_id IS NULL OR resolucion_directivo_id IS NOT resolucion_control_id),
    CHECK (estado <> 'PRESENTADO' OR fecha_presentacion IS NOT NULL),
    FOREIGN KEY (periodo_contable_id) REFERENCES con_periodo_contable (periodo_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (elaborado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (firmado_representante) REFERENCES gob_dignatario (dignatario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_directivo_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_control_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (asiento_id) REFERENCES con_asiento_contable (asiento_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE cre_informe_calificacion_linea (
    informe_calificacion_id TEXT NOT NULL CHECK (length(informe_calificacion_id) = 36),
    renglon INTEGER NOT NULL CHECK (renglon >= 0),
    tipo_activo TEXT NOT NULL CHECK (tipo_activo IN ('CARTERA', 'CUENTA_POR_COBRAR', 'OTRO_ACTIVO', 'INVERSION', 'BIEN_ADJUDICADO')),
    segmento_id TEXT CHECK (length(segmento_id) = 36),
    categoria TEXT CHECK (categoria IN ('A1', 'A2', 'A3', 'B1', 'B2', 'C1', 'C2', 'D', 'E', 'A', 'B', 'C')),
    agrupacion TEXT NOT NULL CHECK (agrupacion IN ('CATEGORIA', 'GARANTIA_AUTOLIQUIDABLE', 'GARANTIA_HIPOTECARIA', 'MAS_DE_1080_DIAS')),
    saldo INTEGER NOT NULL CHECK (saldo >= 0 AND abs(saldo) <= 999999999999999),
    provision_requerida INTEGER NOT NULL CHECK (provision_requerida >= 0 AND abs(provision_requerida) <= 999999999999999),
    provision_minima INTEGER NOT NULL DEFAULT 0 CHECK (provision_minima >= 0 AND abs(provision_minima) <= 999999999999999),
    provision_constituida INTEGER NOT NULL CHECK (provision_constituida >= 0 AND abs(provision_constituida) <= 999999999999999),
    ajuste_requerido INTEGER NOT NULL DEFAULT 0 CHECK (ajuste_requerido >= 0 AND abs(ajuste_requerido) <= 999999999999999),
    diferencia INTEGER NOT NULL DEFAULT 0 CHECK (abs(diferencia) <= 999999999999999),
    PRIMARY KEY (informe_calificacion_id, renglon),
    CHECK (diferencia = provision_constituida - provision_requerida),
    CHECK (tipo_activo = 'CARTERA' OR segmento_id IS NULL),
    CHECK (provision_minima <= provision_requerida),
    CHECK (ajuste_requerido = max(0, provision_minima - provision_constituida)),
    CHECK (agrupacion <> 'CATEGORIA' OR categoria IS NOT NULL),
    FOREIGN KEY (informe_calificacion_id) REFERENCES cre_informe_calificacion (informe_calificacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (segmento_id) REFERENCES cre_segmento_credito (segmento_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT, WITHOUT ROWID;
CREATE TABLE tes_tipo_transaccion (
    tipo_id TEXT PRIMARY KEY CHECK (length(tipo_id) = 36),
    codigo TEXT NOT NULL UNIQUE CHECK (length(trim(codigo)) > 0 AND length(codigo) <= 200),
    modulo TEXT NOT NULL CHECK (modulo IN ('AHO', 'CRE', 'PER', 'TES', 'CON')),
    naturaleza TEXT NOT NULL CHECK (naturaleza IN ('I', 'E')),
    afecta_efectivo INTEGER NOT NULL CHECK (afecta_efectivo IN (0, 1)),
    permitida_norma INTEGER NOT NULL CHECK (permitida_norma IN (0, 1)),
    requiere_doble_firma INTEGER NOT NULL CHECK (requiere_doble_firma IN (0, 1)),
    monto_doble_firma INTEGER NOT NULL DEFAULT 0 CHECK (monto_doble_firma >= 0 AND abs(monto_doble_firma) <= 999999999999999)
) STRICT;
CREATE TABLE tes_transaccion (
    transaccion_id TEXT PRIMARY KEY CHECK (length(transaccion_id) = 36),
    comprobante TEXT NOT NULL UNIQUE CHECK (length(trim(comprobante)) > 0 AND length(comprobante) <= 200),
    turno_id TEXT CHECK (length(turno_id) = 36),
    tipo_id TEXT NOT NULL CHECK (length(tipo_id) = 36),
    socio_id TEXT CHECK (length(socio_id) = 36),
    proveedor_id TEXT CHECK (length(proveedor_id) = 36),
    documento_soporte TEXT CHECK (length(documento_soporte) <= 200),
    fecha_contable TEXT NOT NULL CHECK (date(fecha_contable) IS fecha_contable),
    fecha_hora_real TEXT NOT NULL CHECK (strftime('%Y-%m-%dT%H:%M:%S', fecha_hora_real) IS substr(fecha_hora_real, 1, 19) AND fecha_hora_real LIKE '%Z'),
    valor INTEGER NOT NULL CHECK (valor >= 0 AND abs(valor) <= 999999999999999),
    estado TEXT NOT NULL DEFAULT 'V' CHECK (estado IN ('V', 'R')),
    reversa_de_id TEXT UNIQUE CHECK (length(reversa_de_id) = 36),
    motivo_reverso TEXT CHECK (length(motivo_reverso) <= 2000),
    registrado_por TEXT NOT NULL CHECK (length(registrado_por) = 36),
    aprobado_por TEXT CHECK (length(aprobado_por) = 36),
    asiento_id TEXT NOT NULL UNIQUE CHECK (length(asiento_id) = 36),
    hash_registro TEXT NOT NULL CHECK (length(hash_registro) = 64 AND hash_registro NOT GLOB '*[^0-9a-f]*'),
    solicitud_aprobacion_id TEXT CHECK (length(solicitud_aprobacion_id) = 36),
    CHECK (aprobado_por IS NULL OR aprobado_por <> registrado_por),
    CHECK ((reversa_de_id IS NULL) = (motivo_reverso IS NULL)),
    CHECK (reversa_de_id IS NOT transaccion_id),
    CHECK (valor > 0),
    CHECK (socio_id IS NULL OR proveedor_id IS NULL),
    FOREIGN KEY (turno_id) REFERENCES tes_turno_caja (turno_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (tipo_id) REFERENCES tes_tipo_transaccion (tipo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (socio_id) REFERENCES per_socio (socio_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (proveedor_id) REFERENCES per_proveedor (proveedor_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (reversa_de_id) REFERENCES tes_transaccion (transaccion_id) ON UPDATE RESTRICT ON DELETE RESTRICT DEFERRABLE INITIALLY DEFERRED,
    FOREIGN KEY (registrado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (aprobado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (asiento_id) REFERENCES con_asiento_contable (asiento_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (solicitud_aprobacion_id) REFERENCES aud_solicitud_aprobacion (solicitud_aprobacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE tes_caja (
    caja_id TEXT PRIMARY KEY CHECK (length(caja_id) = 36),
    oficina_id TEXT NOT NULL CHECK (length(oficina_id) = 36),
    tipo TEXT NOT NULL CHECK (tipo IN ('VENTANILLA', 'FONDO')),
    limite_efectivo INTEGER NOT NULL CHECK (limite_efectivo >= 0 AND abs(limite_efectivo) <= 999999999999999),
    FOREIGN KEY (oficina_id) REFERENCES reg_oficina (oficina_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE tes_turno_caja (
    turno_id TEXT PRIMARY KEY CHECK (length(turno_id) = 36),
    caja_id TEXT NOT NULL CHECK (length(caja_id) = 36),
    cajero_id TEXT NOT NULL CHECK (length(cajero_id) = 36),
    fecha TEXT NOT NULL CHECK (date(fecha) IS fecha),
    saldo_inicial INTEGER NOT NULL CHECK (abs(saldo_inicial) <= 999999999999999),
    saldo_sistema INTEGER NOT NULL CHECK (saldo_sistema >= 0 AND abs(saldo_sistema) <= 999999999999999),
    estado TEXT NOT NULL DEFAULT 'ABIERTO' CHECK (estado IN ('ABIERTO', 'CERRADO')),
    FOREIGN KEY (caja_id) REFERENCES tes_caja (caja_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (cajero_id) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE tes_arqueo_caja (
    arqueo_id TEXT PRIMARY KEY CHECK (length(arqueo_id) = 36),
    caja_id TEXT NOT NULL CHECK (length(caja_id) = 36),
    turno_id TEXT CHECK (length(turno_id) = 36),
    tipo TEXT NOT NULL CHECK (tipo IN ('CIERRE_DIARIO', 'SORPRESIVO')),
    fecha_hora TEXT NOT NULL CHECK (strftime('%Y-%m-%dT%H:%M:%S', fecha_hora) IS substr(fecha_hora, 1, 19) AND fecha_hora LIKE '%Z'),
    total_sistema INTEGER NOT NULL CHECK (total_sistema >= 0 AND abs(total_sistema) <= 999999999999999),
    total_fisico INTEGER NOT NULL CHECK (total_fisico >= 0 AND abs(total_fisico) <= 999999999999999),
    diferencia INTEGER NOT NULL DEFAULT 0 CHECK (abs(diferencia) <= 999999999999999),
    resultado TEXT NOT NULL CHECK (resultado IN ('CUADRA', 'FALTANTE', 'SOBRANTE')),
    realizado_por TEXT NOT NULL CHECK (length(realizado_por) = 36),
    testigo_id TEXT CHECK (length(testigo_id) = 36),
    archivo_id TEXT CHECK (length(archivo_id) = 36),
    asiento_id TEXT CHECK (length(asiento_id) = 36),
    justificacion TEXT CHECK (length(justificacion) <= 2000),
    CHECK (diferencia = total_fisico - total_sistema),
    CHECK (realizado_por <> testigo_id),
    CHECK ((resultado = 'CUADRA' AND diferencia = 0) OR (resultado = 'FALTANTE' AND diferencia < 0) OR (resultado = 'SOBRANTE' AND diferencia > 0)),
    CHECK (resultado = 'CUADRA' OR justificacion IS NOT NULL),
    CHECK (tipo <> 'CIERRE_DIARIO' OR turno_id IS NOT NULL),
    FOREIGN KEY (caja_id) REFERENCES tes_caja (caja_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (turno_id) REFERENCES tes_turno_caja (turno_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (realizado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (testigo_id) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (asiento_id) REFERENCES con_asiento_contable (asiento_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE tes_arqueo_detalle (
    arqueo_id TEXT NOT NULL CHECK (length(arqueo_id) = 36),
    denominacion INTEGER NOT NULL CHECK (denominacion >= 0 AND abs(denominacion) <= 999999999999999),
    cantidad INTEGER NOT NULL CHECK (cantidad >= 0),
    PRIMARY KEY (arqueo_id, denominacion),
    FOREIGN KEY (arqueo_id) REFERENCES tes_arqueo_caja (arqueo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT, WITHOUT ROWID;
CREATE TABLE tes_entidad_sfn (
    entidad_sfn_id TEXT PRIMARY KEY CHECK (length(entidad_sfn_id) = 36),
    persona_id TEXT NOT NULL CHECK (length(persona_id) = 36),
    tipo TEXT NOT NULL CHECK (tipo IN ('BANCO', 'COOPERATIVA', 'MUTUALISTA')),
    codigo_entidad TEXT NOT NULL CHECK (length(trim(codigo_entidad)) > 0 AND length(codigo_entidad) <= 10),
    FOREIGN KEY (persona_id) REFERENCES per_persona (persona_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE tes_cuenta_institucional (
    cuenta_inst_id TEXT PRIMARY KEY CHECK (length(cuenta_inst_id) = 36),
    entidad_sfn_id TEXT NOT NULL CHECK (length(entidad_sfn_id) = 36),
    numero TEXT NOT NULL CHECK (length(trim(numero)) > 0 AND length(numero) <= 200),
    tipo TEXT NOT NULL CHECK (tipo IN ('AHORROS')),
    firmas_autorizadas TEXT NOT NULL CHECK (length(trim(firmas_autorizadas)) > 0 AND length(firmas_autorizadas) <= 2000),
    cuenta_contable_id TEXT NOT NULL CHECK (length(cuenta_contable_id) = 36),
    FOREIGN KEY (entidad_sfn_id) REFERENCES tes_entidad_sfn (entidad_sfn_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (cuenta_contable_id) REFERENCES con_plan_cuenta (cuenta_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE tes_movimiento_bancario (
    mov_banco_id TEXT PRIMARY KEY CHECK (length(mov_banco_id) = 36),
    tipo TEXT NOT NULL CHECK (tipo IN ('TRANSFERENCIA_ENTRANTE', 'TRANSFERENCIA_SALIENTE', 'DEPOSITO', 'RETIRO', 'NOTA_DEBITO', 'NOTA_CREDITO')),
    cuenta_inst_id TEXT NOT NULL CHECK (length(cuenta_inst_id) = 36),
    transaccion_id TEXT CHECK (length(transaccion_id) = 36),
    fecha TEXT NOT NULL CHECK (date(fecha) IS fecha),
    valor INTEGER NOT NULL CHECK (valor >= 0 AND abs(valor) <= 999999999999999),
    referencia TEXT CHECK (length(referencia) <= 200),
    FOREIGN KEY (cuenta_inst_id) REFERENCES tes_cuenta_institucional (cuenta_inst_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (transaccion_id) REFERENCES tes_transaccion (transaccion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE tes_conciliacion_bancaria (
    conciliacion_id TEXT PRIMARY KEY CHECK (length(conciliacion_id) = 36),
    cuenta_inst_id TEXT NOT NULL CHECK (length(cuenta_inst_id) = 36),
    periodo TEXT NOT NULL CHECK (date(periodo || '-01') IS periodo || '-01' AND length(periodo) <= 30),
    saldo_estado_cuenta INTEGER NOT NULL CHECK (saldo_estado_cuenta >= 0 AND abs(saldo_estado_cuenta) <= 999999999999999),
    saldo_libros INTEGER NOT NULL CHECK (saldo_libros >= 0 AND abs(saldo_libros) <= 999999999999999),
    diferencia INTEGER NOT NULL CHECK (abs(diferencia) <= 999999999999999),
    elaborado_por TEXT NOT NULL CHECK (length(elaborado_por) = 36),
    revisado_por TEXT CHECK (length(revisado_por) = 36),
    FOREIGN KEY (cuenta_inst_id) REFERENCES tes_cuenta_institucional (cuenta_inst_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (elaborado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (revisado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE tes_inversion (
    inversion_id TEXT PRIMARY KEY CHECK (length(inversion_id) = 36),
    entidad_sfn_id TEXT NOT NULL CHECK (length(entidad_sfn_id) = 36),
    tipo TEXT NOT NULL CHECK (tipo IN ('CUENTA_AHORRO', 'PLAZO_FIJO')),
    monto INTEGER NOT NULL CHECK (monto >= 0 AND abs(monto) <= 999999999999999),
    tasa INTEGER NOT NULL CHECK (abs(tasa) <= 999999999),
    apertura TEXT NOT NULL CHECK (date(apertura) IS apertura),
    vencimiento TEXT NOT NULL CHECK (date(vencimiento) IS vencimiento),
    estado TEXT NOT NULL DEFAULT 'VIGENTE' CHECK (estado IN ('VIGENTE', 'VENCIDA', 'RENOVADA', 'CANCELADA')),
    base_dias INTEGER NOT NULL DEFAULT 360 CHECK (base_dias IN (360, 365)),
    periodicidad_pago_interes TEXT NOT NULL DEFAULT 'AL_VENCIMIENTO' CHECK (periodicidad_pago_interes IN ('MENSUAL', 'TRIMESTRAL', 'SEMESTRAL', 'ANUAL', 'AL_VENCIMIENTO')),
    interes_devengado INTEGER NOT NULL DEFAULT 0 CHECK (interes_devengado >= 0 AND abs(interes_devengado) <= 999999999999999),
    retencion_ir INTEGER NOT NULL DEFAULT 0 CHECK (retencion_ir >= 0 AND abs(retencion_ir) <= 999999999999999),
    cuenta_contable_id TEXT CHECK (length(cuenta_contable_id) = 36),
    asiento_id TEXT CHECK (length(asiento_id) = 36),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    FOREIGN KEY (entidad_sfn_id) REFERENCES tes_entidad_sfn (entidad_sfn_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (cuenta_contable_id) REFERENCES con_plan_cuenta (cuenta_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (asiento_id) REFERENCES con_asiento_contable (asiento_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE tes_financiamiento (
    financiamiento_id TEXT PRIMARY KEY CHECK (length(financiamiento_id) = 36),
    proveedor_id TEXT NOT NULL CHECK (length(proveedor_id) = 36),
    numero_operacion TEXT NOT NULL UNIQUE CHECK (length(trim(numero_operacion)) > 0 AND length(numero_operacion) <= 32),
    clase TEXT NOT NULL CHECK (length(clase) <= 30),
    fecha_concesion TEXT NOT NULL CHECK (date(fecha_concesion) IS fecha_concesion),
    fecha_vencimiento TEXT NOT NULL CHECK (date(fecha_vencimiento) IS fecha_vencimiento),
    monto INTEGER NOT NULL CHECK (monto >= 0 AND abs(monto) <= 999999999999999),
    tasa INTEGER NOT NULL CHECK (abs(tasa) <= 999999999),
    periodicidad_pago TEXT NOT NULL CHECK (length(periodicidad_pago) <= 30),
    saldo INTEGER NOT NULL DEFAULT 0 CHECK (saldo >= 0 AND abs(saldo) <= 999999999999999),
    estado TEXT NOT NULL CHECK (estado IN ('VIGENTE', 'CANCELADO')),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    FOREIGN KEY (proveedor_id) REFERENCES per_proveedor (proveedor_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE tes_activo_fijo (
    activo_id TEXT PRIMARY KEY CHECK (length(activo_id) = 36),
    descripcion TEXT NOT NULL CHECK (length(trim(descripcion)) > 0 AND length(descripcion) <= 2000),
    clase_activo TEXT NOT NULL DEFAULT 'MUEBLES_ENSERES' CHECK (clase_activo IN ('TERRENOS', 'EDIFICIOS', 'MUEBLES_ENSERES', 'EQUIPO_COMPUTO', 'EQUIPO_OFICINA', 'VEHICULOS', 'OTROS')),
    metodo_depreciacion TEXT NOT NULL DEFAULT 'LINEA_RECTA' CHECK (metodo_depreciacion IN ('LINEA_RECTA', 'SALDOS_DECRECIENTES', 'UNIDADES_PRODUCCION')),
    fecha_compra TEXT NOT NULL CHECK (date(fecha_compra) IS fecha_compra),
    fecha_disponible_uso TEXT CHECK (date(fecha_disponible_uso) IS fecha_disponible_uso),
    costo INTEGER NOT NULL CHECK (costo >= 0 AND abs(costo) <= 999999999999999),
    valor_residual INTEGER NOT NULL DEFAULT 0 CHECK (valor_residual >= 0 AND valor_residual <= costo),
    vida_util_meses INTEGER NOT NULL CHECK (vida_util_meses >= 0),
    pct_sobre_activos INTEGER NOT NULL CHECK (abs(pct_sobre_activos) <= 999999999),
    cuenta_activo_id TEXT CHECK (length(cuenta_activo_id) = 36),
    cuenta_gasto_dep_id TEXT CHECK (length(cuenta_gasto_dep_id) = 36),
    cuenta_dep_acum_id TEXT CHECK (length(cuenta_dep_acum_id) = 36),
    estado TEXT NOT NULL DEFAULT 'ACTIVO' CHECK (estado IN ('ACTIVO', 'DEPRECIADO', 'DADO_DE_BAJA')),
    fecha_baja TEXT CHECK (date(fecha_baja) IS fecha_baja),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    CHECK (fecha_baja IS NULL OR fecha_baja >= fecha_compra),
    FOREIGN KEY (cuenta_activo_id) REFERENCES con_plan_cuenta (cuenta_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (cuenta_gasto_dep_id) REFERENCES con_plan_cuenta (cuenta_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (cuenta_dep_acum_id) REFERENCES con_plan_cuenta (cuenta_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE tes_depreciacion (
    activo_id TEXT NOT NULL CHECK (length(activo_id) = 36),
    periodo TEXT NOT NULL CHECK (length(periodo) <= 30),
    valor INTEGER NOT NULL CHECK (valor >= 0 AND abs(valor) <= 999999999999999),
    asiento_id TEXT NOT NULL CHECK (length(asiento_id) = 36),
    PRIMARY KEY (activo_id, periodo),
    FOREIGN KEY (activo_id) REFERENCES tes_activo_fijo (activo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (asiento_id) REFERENCES con_asiento_contable (asiento_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT, WITHOUT ROWID;
CREATE TABLE con_plan_cuenta (
    cuenta_contable_id TEXT PRIMARY KEY CHECK (length(cuenta_contable_id) = 36),
    codigo TEXT NOT NULL CHECK (length(trim(codigo)) > 0 AND length(codigo) <= 200),
    nombre TEXT NOT NULL CHECK (length(trim(nombre)) > 0 AND length(nombre) <= 200),
    nivel INTEGER NOT NULL CHECK (nivel >= 0),
    padre_id TEXT CHECK (length(padre_id) = 36),
    naturaleza TEXT NOT NULL CHECK (naturaleza IN ('D', 'A')),
    movimiento INTEGER NOT NULL CHECK (movimiento IN (0, 1)),
    reportable_seps INTEGER NOT NULL CHECK (reportable_seps IN (0, 1)),
    usada_por_caja INTEGER NOT NULL CHECK (usada_por_caja IN (0, 1)),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    vigente_hasta TEXT CHECK (date(vigente_hasta) IS vigente_hasta),
    CHECK (vigente_hasta IS NULL OR vigente_hasta >= vigente_desde),
    CHECK ((nivel = 1 AND padre_id IS NULL) OR (nivel > 1 AND padre_id IS NOT NULL)),
    CHECK (nivel BETWEEN 1 AND 9),
    CHECK (codigo NOT GLOB '*[^0-9.]*' AND substr(codigo, 1, 1) BETWEEN '1' AND '9'),
    FOREIGN KEY (padre_id) REFERENCES con_plan_cuenta (cuenta_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT DEFERRABLE INITIALLY DEFERRED
) STRICT;
CREATE TABLE con_ejercicio (
    ejercicio_id TEXT PRIMARY KEY CHECK (length(ejercicio_id) = 36),
    anio INTEGER NOT NULL UNIQUE CHECK (anio >= 0),
    estado TEXT NOT NULL CHECK (estado IN ('ABIERTO', 'CERRADO'))
) STRICT;
CREATE TABLE con_periodo_contable (
    periodo_contable_id TEXT PRIMARY KEY CHECK (length(periodo_contable_id) = 36),
    ejercicio_id TEXT NOT NULL CHECK (length(ejercicio_id) = 36),
    mes INTEGER NOT NULL CHECK (mes >= 0),
    estado TEXT NOT NULL DEFAULT 'ABIERTO' CHECK (estado IN ('ABIERTO', 'CERRADO', 'B11_VALIDADO', 'REPORTES_ENVIADOS')),
    fecha_validacion_b11 TEXT CHECK (strftime('%Y-%m-%dT%H:%M:%S', fecha_validacion_b11) IS substr(fecha_validacion_b11, 1, 19) AND fecha_validacion_b11 LIKE '%Z'),
    cerrado_por TEXT CHECK (length(cerrado_por) = 36),
    fecha_cierre TEXT CHECK (strftime('%Y-%m-%dT%H:%M:%S', fecha_cierre) IS substr(fecha_cierre, 1, 19) AND fecha_cierre LIKE '%Z'),
    UNIQUE (ejercicio_id, mes),
    CHECK (mes BETWEEN 1 AND 12),
    FOREIGN KEY (ejercicio_id) REFERENCES con_ejercicio (ejercicio_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (cerrado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE con_asiento_contable (
    asiento_id TEXT PRIMARY KEY CHECK (length(asiento_id) = 36),
    numero TEXT NOT NULL UNIQUE CHECK (length(trim(numero)) > 0 AND length(numero) <= 200),
    periodo_contable_id TEXT NOT NULL CHECK (length(periodo_contable_id) = 36),
    fecha TEXT NOT NULL CHECK (date(fecha) IS fecha),
    tipo TEXT NOT NULL CHECK (tipo IN ('DIARIO', 'AJUSTE', 'PROVISION', 'DEPRECIACION', 'CIERRE', 'REVERSO')),
    origen TEXT NOT NULL DEFAULT 'MANUAL' CHECK (origen IN ('AUTOMATICO', 'MANUAL')),
    glosa TEXT NOT NULL CHECK (length(trim(glosa)) > 0 AND length(glosa) <= 2000),
    total_debe INTEGER NOT NULL CHECK (total_debe >= 0 AND abs(total_debe) <= 999999999999999),
    total_haber INTEGER NOT NULL CHECK (total_haber >= 0 AND abs(total_haber) <= 999999999999999),
    estado TEXT NOT NULL DEFAULT 'BORRADOR' CHECK (estado IN ('BORRADOR', 'APROBADO', 'ANULADO')),
    revierte_asiento_id TEXT UNIQUE CHECK (length(revierte_asiento_id) = 36),
    motivo_reverso TEXT CHECK (length(motivo_reverso) <= 2000),
    elaborado_por TEXT NOT NULL CHECK (length(elaborado_por) = 36),
    aprobado_por TEXT CHECK (length(aprobado_por) = 36),
    hash_registro TEXT NOT NULL CHECK (length(hash_registro) = 64 AND hash_registro NOT GLOB '*[^0-9a-f]*'),
    CHECK (estado <> 'APROBADO' OR total_debe = total_haber),
    CHECK ((revierte_asiento_id IS NULL) = (motivo_reverso IS NULL)),
    CHECK ((revierte_asiento_id IS NULL) = (tipo <> 'REVERSO')),
    CHECK (revierte_asiento_id IS NOT asiento_id),
    FOREIGN KEY (periodo_contable_id) REFERENCES con_periodo_contable (periodo_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (revierte_asiento_id) REFERENCES con_asiento_contable (asiento_id) ON UPDATE RESTRICT ON DELETE RESTRICT DEFERRABLE INITIALLY DEFERRED,
    FOREIGN KEY (elaborado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (aprobado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE con_asiento_detalle (
    detalle_id TEXT PRIMARY KEY CHECK (length(detalle_id) = 36),
    asiento_id TEXT NOT NULL CHECK (length(asiento_id) = 36),
    cuenta_contable_id TEXT NOT NULL CHECK (length(cuenta_contable_id) = 36),
    socio_id TEXT CHECK (length(socio_id) = 36),
    debe INTEGER NOT NULL CHECK (debe >= 0 AND abs(debe) <= 999999999999999),
    haber INTEGER NOT NULL CHECK (haber >= 0 AND abs(haber) <= 999999999999999),
    referencia TEXT CHECK (length(referencia) <= 200),
    CHECK ((debe > 0 AND haber = 0) OR (haber > 0 AND debe = 0)),
    FOREIGN KEY (asiento_id) REFERENCES con_asiento_contable (asiento_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (cuenta_contable_id) REFERENCES con_plan_cuenta (cuenta_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (socio_id) REFERENCES per_socio (socio_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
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
CREATE TABLE con_saldo_contable (
    cuenta_contable_id TEXT NOT NULL CHECK (length(cuenta_contable_id) = 36),
    periodo_contable_id TEXT NOT NULL CHECK (length(periodo_contable_id) = 36),
    saldo_inicial INTEGER NOT NULL CHECK (abs(saldo_inicial) <= 999999999999999),
    debitos INTEGER NOT NULL CHECK (abs(debitos) <= 999999999999999),
    creditos INTEGER NOT NULL CHECK (abs(creditos) <= 999999999999999),
    saldo_final INTEGER NOT NULL CHECK (abs(saldo_final) <= 999999999999999),
    PRIMARY KEY (cuenta_contable_id, periodo_contable_id),
    FOREIGN KEY (cuenta_contable_id) REFERENCES con_plan_cuenta (cuenta_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (periodo_contable_id) REFERENCES con_periodo_contable (periodo_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT, WITHOUT ROWID;
CREATE TABLE con_cierre_ejercicio (
    cierre_id TEXT PRIMARY KEY CHECK (length(cierre_id) = 36),
    ejercicio_id TEXT NOT NULL CHECK (length(ejercicio_id) = 36),
    resultado INTEGER NOT NULL CHECK (abs(resultado) <= 999999999999999),
    excedente_socios INTEGER NOT NULL DEFAULT 0 CHECK (abs(excedente_socios) <= 999999999999999),
    utilidad_terceros INTEGER NOT NULL DEFAULT 0 CHECK (abs(utilidad_terceros) <= 999999999999999),
    es_excedente INTEGER NOT NULL CHECK (es_excedente IN (0, 1)),
    resolucion_asamblea_id TEXT CHECK (length(resolucion_asamblea_id) = 36),
    auditoria_control_id TEXT CHECK (length(auditoria_control_id) = 36),
    CHECK (resultado = excedente_socios + utilidad_terceros),
    FOREIGN KEY (ejercicio_id) REFERENCES con_ejercicio (ejercicio_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_asamblea_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (auditoria_control_id) REFERENCES aud_auditoria (auditoria_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE con_reserva_legal (
    reserva_id TEXT PRIMARY KEY CHECK (length(reserva_id) = 36),
    cierre_id TEXT CHECK (length(cierre_id) = 36),
    pct_excedente INTEGER NOT NULL CHECK (abs(pct_excedente) <= 999999999),
    valor INTEGER NOT NULL CHECK (valor >= 0 AND abs(valor) <= 999999999999999),
    origen TEXT NOT NULL CHECK (origen IN ('EXCEDENTE', 'DONACION', 'LEGADO')),
    asiento_id TEXT NOT NULL CHECK (length(asiento_id) = 36),
    FOREIGN KEY (cierre_id) REFERENCES con_cierre_ejercicio (cierre_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (asiento_id) REFERENCES con_asiento_contable (asiento_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE con_distribucion_excedente (
    distribucion_id TEXT PRIMARY KEY CHECK (length(distribucion_id) = 36),
    cierre_id TEXT CHECK (length(cierre_id) = 36),
    monto INTEGER NOT NULL CHECK (monto >= 0 AND abs(monto) <= 999999999999999),
    base TEXT NOT NULL CHECK (base IN ('AHORRO_PROMEDIO', 'INTERESES_PAGADOS')),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    FOREIGN KEY (cierre_id) REFERENCES con_cierre_ejercicio (cierre_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE con_excedente_socio (
    distribucion_id TEXT NOT NULL CHECK (length(distribucion_id) = 36),
    socio_id TEXT NOT NULL CHECK (length(socio_id) = 36),
    base_socio INTEGER NOT NULL CHECK (base_socio >= 0 AND abs(base_socio) <= 999999999999999),
    valor INTEGER NOT NULL CHECK (valor >= 0 AND abs(valor) <= 999999999999999),
    transaccion_id TEXT CHECK (length(transaccion_id) = 36),
    PRIMARY KEY (distribucion_id, socio_id),
    FOREIGN KEY (distribucion_id) REFERENCES con_distribucion_excedente (distribucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (socio_id) REFERENCES per_socio (socio_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (transaccion_id) REFERENCES tes_transaccion (transaccion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT, WITHOUT ROWID;
CREATE TABLE con_presupuesto (
    presupuesto_id TEXT PRIMARY KEY CHECK (length(presupuesto_id) = 36),
    ejercicio_id TEXT NOT NULL CHECK (length(ejercicio_id) = 36),
    cuenta_contable_id TEXT NOT NULL CHECK (length(cuenta_contable_id) = 36),
    mes INTEGER NOT NULL CHECK (mes >= 0),
    valor INTEGER NOT NULL CHECK (abs(valor) <= 999999999999999),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    FOREIGN KEY (ejercicio_id) REFERENCES con_ejercicio (ejercicio_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (cuenta_contable_id) REFERENCES con_plan_cuenta (cuenta_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE con_concepto_nomina (
    concepto_nomina_id TEXT PRIMARY KEY CHECK (length(concepto_nomina_id) = 36),
    codigo TEXT NOT NULL CHECK (length(trim(codigo)) > 0 AND length(codigo) <= 200),
    nombre TEXT NOT NULL CHECK (length(trim(nombre)) > 0 AND length(nombre) <= 200),
    tipo TEXT NOT NULL CHECK (tipo IN ('INGRESO', 'DESCUENTO', 'APORTE_PATRONAL', 'PROVISION')),
    calculo TEXT NOT NULL CHECK (calculo IN ('FIJO', 'PORCENTAJE', 'MANUAL')),
    porcentaje INTEGER CHECK (abs(porcentaje) <= 999999999),
    cuenta_debe_id TEXT NOT NULL CHECK (length(cuenta_debe_id) = 36),
    cuenta_haber_id TEXT NOT NULL CHECK (length(cuenta_haber_id) = 36),
    articulo_id TEXT CHECK (length(articulo_id) = 36),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    vigente_hasta TEXT CHECK (date(vigente_hasta) IS vigente_hasta),
    registrado_en TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')) CHECK (strftime('%Y-%m-%dT%H:%M:%S', registrado_en) IS substr(registrado_en, 1, 19) AND registrado_en LIKE '%Z'),
    CHECK (vigente_hasta IS NULL OR vigente_hasta >= vigente_desde),
    CHECK ((calculo = 'PORCENTAJE') = (porcentaje IS NOT NULL)),
    CHECK (cuenta_debe_id <> cuenta_haber_id),
    FOREIGN KEY (cuenta_debe_id) REFERENCES con_plan_cuenta (cuenta_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (cuenta_haber_id) REFERENCES con_plan_cuenta (cuenta_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (articulo_id) REFERENCES reg_articulo_norma (articulo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE con_rol_pagos (
    rol_pagos_id TEXT PRIMARY KEY CHECK (length(rol_pagos_id) = 36),
    periodo_contable_id TEXT NOT NULL CHECK (length(periodo_contable_id) = 36),
    periodo TEXT NOT NULL CHECK (date(periodo || '-01') IS periodo || '-01' AND length(periodo) <= 30),
    estado TEXT NOT NULL DEFAULT 'BORRADOR' CHECK (estado IN ('BORRADOR', 'APROBADO', 'PAGADO')),
    elaborado_por TEXT NOT NULL CHECK (length(elaborado_por) = 36),
    aprobado_por TEXT CHECK (length(aprobado_por) = 36),
    asiento_id TEXT CHECK (length(asiento_id) = 36),
    transaccion_id TEXT CHECK (length(transaccion_id) = 36),
    UNIQUE (periodo),
    CHECK (aprobado_por IS NULL OR aprobado_por <> elaborado_por),
    CHECK (estado NOT IN ('APROBADO', 'PAGADO') OR aprobado_por IS NOT NULL),
    CHECK (estado <> 'PAGADO' OR (asiento_id IS NOT NULL AND transaccion_id IS NOT NULL)),
    CHECK (date(periodo || '-01') IS periodo || '-01'),
    FOREIGN KEY (periodo_contable_id) REFERENCES con_periodo_contable (periodo_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (elaborado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (aprobado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (asiento_id) REFERENCES con_asiento_contable (asiento_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (transaccion_id) REFERENCES tes_transaccion (transaccion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE con_rol_pagos_detalle (
    rol_pagos_id TEXT NOT NULL CHECK (length(rol_pagos_id) = 36),
    empleado_id TEXT NOT NULL CHECK (length(empleado_id) = 36),
    concepto_nomina_id TEXT NOT NULL CHECK (length(concepto_nomina_id) = 36),
    base INTEGER NOT NULL DEFAULT 0 CHECK (base >= 0 AND abs(base) <= 999999999999999),
    valor INTEGER NOT NULL CHECK (valor >= 0 AND abs(valor) <= 999999999999999),
    PRIMARY KEY (rol_pagos_id, empleado_id, concepto_nomina_id),
    CHECK (valor > 0),
    FOREIGN KEY (rol_pagos_id) REFERENCES con_rol_pagos (rol_pagos_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (empleado_id) REFERENCES per_empleado (empleado_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (concepto_nomina_id) REFERENCES con_concepto_nomina (concepto_nomina_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT, WITHOUT ROWID;
CREATE TABLE aud_incidente_seguridad (
    incidente_id TEXT PRIMARY KEY CHECK (length(incidente_id) = 36),
    detectado TEXT NOT NULL CHECK (strftime('%Y-%m-%dT%H:%M:%S', detectado) IS substr(detectado, 1, 19) AND detectado LIKE '%Z'),
    fecha_conocimiento TEXT CHECK (fecha_conocimiento IS NULL OR (strftime('%Y-%m-%dT%H:%M:%S', fecha_conocimiento) IS substr(fecha_conocimiento, 1, 19) AND fecha_conocimiento LIKE '%Z')),
    tipo TEXT NOT NULL CHECK (tipo IN ('ACCESO_INDEBIDO', 'FUGA', 'ALTERACION', 'PERDIDA')),
    afecta_datos_personales INTEGER NOT NULL CHECK (afecta_datos_personales IN (0, 1)),
    titulares_afectados INTEGER NOT NULL CHECK (titulares_afectados >= 0),
    notificado_autoridad TEXT CHECK (strftime('%Y-%m-%dT%H:%M:%S', notificado_autoridad) IS substr(notificado_autoridad, 1, 19) AND notificado_autoridad LIKE '%Z'),
    notificado_seps TEXT CHECK (notificado_seps IS NULL OR (strftime('%Y-%m-%dT%H:%M:%S', notificado_seps) IS substr(notificado_seps, 1, 19) AND notificado_seps LIKE '%Z')),
    notificado_csirt TEXT CHECK (notificado_csirt IS NULL OR (strftime('%Y-%m-%dT%H:%M:%S', notificado_csirt) IS substr(notificado_csirt, 1, 19) AND notificado_csirt LIKE '%Z')),
    notificado_titulares TEXT CHECK (strftime('%Y-%m-%dT%H:%M:%S', notificado_titulares) IS substr(notificado_titulares, 1, 19) AND notificado_titulares LIKE '%Z'),
    notificado_desde_encargado TEXT CHECK (notificado_desde_encargado IS NULL OR (strftime('%Y-%m-%dT%H:%M:%S', notificado_desde_encargado) IS substr(notificado_desde_encargado, 1, 19) AND notificado_desde_encargado LIKE '%Z')),
    riesgo_improbable INTEGER NOT NULL DEFAULT 0 CHECK (riesgo_improbable IN (0, 1)),
    justificacion_riesgo TEXT CHECK (justificacion_riesgo IS NULL OR (length(trim(justificacion_riesgo)) > 0 AND length(justificacion_riesgo) <= 2000)),
    medidas TEXT NOT NULL CHECK (length(trim(medidas)) > 0 AND length(medidas) <= 2000),
    CHECK (riesgo_improbable = 0 OR justificacion_riesgo IS NOT NULL)
) STRICT;
CREATE TABLE aud_evidencia_incidente (
    incidente_id TEXT NOT NULL CHECK (length(incidente_id) = 36),
    evidencia_id TEXT NOT NULL CHECK (length(evidencia_id) = 36),
    archivo_id TEXT CHECK (length(archivo_id) = 36),
    PRIMARY KEY (incidente_id, evidencia_id),
    FOREIGN KEY (incidente_id) REFERENCES aud_incidente_seguridad (incidente_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT, WITHOUT ROWID;
CREATE TABLE aud_solicitud_derecho_datos (
    solicitud_derecho_id TEXT PRIMARY KEY CHECK (length(solicitud_derecho_id) = 36),
    socio_id TEXT NOT NULL CHECK (length(socio_id) = 36),
    derecho TEXT NOT NULL CHECK (derecho IN ('ACCESO', 'RECTIFICACION', 'ELIMINACION', 'OPOSICION', 'PORTABILIDAD', 'SUSPENSION', 'NO_DECISION_AUTOMATIZADA')),
    recibida TEXT NOT NULL CHECK (strftime('%Y-%m-%dT%H:%M:%S', recibida) IS substr(recibida, 1, 19) AND recibida LIKE '%Z'),
    fecha_limite TEXT NOT NULL CHECK (date(fecha_limite) IS fecha_limite),
    respondida TEXT CHECK (strftime('%Y-%m-%dT%H:%M:%S', respondida) IS substr(respondida, 1, 19) AND respondida LIKE '%Z'),
    resultado TEXT NOT NULL CHECK (resultado IN ('ATENDIDA', 'NEGADA')),
    FOREIGN KEY (socio_id) REFERENCES per_socio (socio_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE aud_verificacion_independiente_pla (
    verificacion_pla_id TEXT PRIMARY KEY CHECK (length(verificacion_pla_id) = 36),
    auditoria_id TEXT NOT NULL CHECK (length(auditoria_id) = 36),
    anio INTEGER NOT NULL CHECK (anio >= 0),
    conclusion TEXT NOT NULL CHECK (length(trim(conclusion)) > 0 AND length(conclusion) <= 2000),
    FOREIGN KEY (auditoria_id) REFERENCES aud_auditoria (auditoria_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE aud_usuario (
    usuario_id TEXT PRIMARY KEY CHECK (length(usuario_id) = 36),
    persona_id TEXT NOT NULL UNIQUE CHECK (length(persona_id) = 36),
    nombre_usuario TEXT NOT NULL UNIQUE CHECK (length(trim(nombre_usuario)) > 0 AND length(nombre_usuario) <= 50),
    hash_clave TEXT NOT NULL CHECK (hash_clave GLOB '$argon2id$v=19$m=*,t=*,p=*$*$*' AND length(trim(hash_clave)) > 0 AND length(hash_clave) <= 255),
    segundo_factor_activo INTEGER NOT NULL CHECK (segundo_factor_activo IN (0, 1)),
    estado TEXT NOT NULL CHECK (estado IN ('ACTIVO', 'BLOQUEADO', 'BAJA')),
    fecha_alta TEXT NOT NULL CHECK (date(fecha_alta) IS fecha_alta),
    fecha_baja TEXT CHECK (date(fecha_baja) IS fecha_baja),
    FOREIGN KEY (persona_id) REFERENCES per_persona (persona_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE aud_rol (
    rol_id TEXT PRIMARY KEY CHECK (length(rol_id) = 36),
    nombre TEXT NOT NULL CHECK (length(trim(nombre)) > 0 AND length(nombre) <= 200)
) STRICT;
CREATE TABLE aud_usuario_rol (
    usuario_id TEXT NOT NULL CHECK (length(usuario_id) = 36),
    rol_id TEXT NOT NULL CHECK (length(rol_id) = 36),
    desde TEXT NOT NULL CHECK (date(desde) IS desde),
    hasta TEXT CHECK (date(hasta) IS hasta),
    asignado_por TEXT NOT NULL CHECK (length(asignado_por) = 36),
    PRIMARY KEY (usuario_id, rol_id),
    CHECK (hasta IS NULL OR hasta >= desde),
    FOREIGN KEY (usuario_id) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (rol_id) REFERENCES aud_rol (rol_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (asignado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT, WITHOUT ROWID;
CREATE TABLE aud_rol_permiso (
    rol_id TEXT NOT NULL CHECK (length(rol_id) = 36),
    permiso TEXT NOT NULL CHECK (length(permiso) <= 200),
    monto_limite INTEGER NOT NULL CHECK (monto_limite >= 0 AND abs(monto_limite) <= 999999999999999),
    PRIMARY KEY (rol_id, permiso),
    FOREIGN KEY (rol_id) REFERENCES aud_rol (rol_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT, WITHOUT ROWID;
CREATE TABLE aud_incompatibilidad_rol (
    rol_id TEXT NOT NULL CHECK (length(rol_id) = 36),
    rol_incompatible_id TEXT NOT NULL CHECK (length(rol_incompatible_id) = 36),
    motivo TEXT CHECK (length(motivo) <= 2000),
    PRIMARY KEY (rol_id, rol_incompatible_id),
    CHECK (rol_id <> rol_incompatible_id),
    FOREIGN KEY (rol_id) REFERENCES aud_rol (rol_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (rol_incompatible_id) REFERENCES aud_rol (rol_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT, WITHOUT ROWID;
CREATE TABLE aud_suplencia_rol (
    suplencia_rol_id TEXT PRIMARY KEY CHECK (length(suplencia_rol_id) = 36),
    usuario_suplente_id TEXT NOT NULL CHECK (length(usuario_suplente_id) = 36),
    rol_titular_id TEXT NOT NULL CHECK (length(rol_titular_id) = 36),
    rol_suplido_id TEXT NOT NULL CHECK (length(rol_suplido_id) = 36),
    resolucion_organo_control_id TEXT CHECK (length(resolucion_organo_control_id) = 36),
    desde TEXT NOT NULL CHECK (date(desde) IS desde),
    hasta TEXT NOT NULL CHECK (date(hasta) IS hasta),
    motivo TEXT NOT NULL CHECK (length(trim(motivo)) > 0 AND length(motivo) <= 2000),
    estado TEXT NOT NULL CHECK (estado IN ('VIGENTE', 'FINALIZADA', 'REVOCADA')),
    registrado_por TEXT NOT NULL CHECK (length(registrado_por) = 36),
    cerrado_por TEXT CHECK (length(cerrado_por) = 36),
    fecha_cierre TEXT CHECK (date(fecha_cierre) IS fecha_cierre),
    CHECK (rol_titular_id <> rol_suplido_id),
    CHECK (hasta >= desde),
    CHECK (fecha_cierre IS NULL OR fecha_cierre >= desde),
    CHECK ((estado = 'VIGENTE' AND cerrado_por IS NULL AND fecha_cierre IS NULL)
        OR (estado IN ('FINALIZADA', 'REVOCADA') AND cerrado_por IS NOT NULL AND fecha_cierre IS NOT NULL)),
    FOREIGN KEY (usuario_suplente_id) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (rol_titular_id) REFERENCES aud_rol (rol_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (rol_suplido_id) REFERENCES aud_rol (rol_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_organo_control_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (registrado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (cerrado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE aud_sesion_usuario (
    sesion_usuario_id TEXT PRIMARY KEY CHECK (length(sesion_usuario_id) = 36),
    usuario_id TEXT NOT NULL CHECK (length(usuario_id) = 36),
    inicio TEXT NOT NULL CHECK (strftime('%Y-%m-%dT%H:%M:%S', inicio) IS substr(inicio, 1, 19) AND inicio LIKE '%Z'),
    fin TEXT CHECK (strftime('%Y-%m-%dT%H:%M:%S', fin) IS substr(fin, 1, 19) AND fin LIKE '%Z'),
    ip TEXT NOT NULL CHECK (length(trim(ip)) > 0 AND length(ip) <= 45),
    dispositivo TEXT NOT NULL CHECK (length(trim(dispositivo)) > 0 AND length(dispositivo) <= 2000),
    resultado TEXT NOT NULL CHECK (resultado IN ('EXITO', 'FALLO', 'BLOQUEO')),
    huella_token TEXT UNIQUE CHECK (huella_token IS NULL OR (length(huella_token) = 64 AND huella_token NOT GLOB '*[^0-9a-f]*')),
    CHECK (fin IS NULL OR fin >= inicio),
    CHECK (
        (resultado = 'EXITO' AND usuario_id <> '4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1' AND huella_token IS NOT NULL)
        OR (resultado <> 'EXITO' AND huella_token IS NULL)
        OR (usuario_id = '4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1' AND huella_token IS NULL)
    ),
    FOREIGN KEY (usuario_id) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE aud_bitacora_auditoria (
    evento_id INTEGER PRIMARY KEY AUTOINCREMENT,
    sesion_usuario_id TEXT NOT NULL CHECK (length(sesion_usuario_id) = 36),
    politica_retencion_id TEXT NOT NULL CHECK (length(politica_retencion_id) = 36),
    fecha_hora_utc TEXT NOT NULL CHECK (strftime('%Y-%m-%dT%H:%M:%S', fecha_hora_utc) IS substr(fecha_hora_utc, 1, 19) AND fecha_hora_utc LIKE '%Z'),
    tabla TEXT NOT NULL CHECK (length(trim(tabla)) > 0 AND length(tabla) <= 200),
    registro_id TEXT NOT NULL,
    accion TEXT NOT NULL CHECK (accion IN ('INSERT', 'UPDATE', 'DELETE', 'ANULACION', 'CONSULTA_SENSIBLE', 'EXPORTACION')),
    valor_anterior TEXT,
    valor_nuevo TEXT,
    motivo TEXT CHECK (length(motivo) <= 2000),
    hash_anterior TEXT CHECK (length(hash_anterior) = 64 AND hash_anterior NOT GLOB '*[^0-9a-f]*'),
    hash_actual TEXT NOT NULL CHECK (length(hash_actual) = 64 AND hash_actual NOT GLOB '*[^0-9a-f]*'),
    sello_id TEXT CHECK (length(sello_id) = 36),
    FOREIGN KEY (sesion_usuario_id) REFERENCES aud_sesion_usuario (sesion_usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT DEFERRABLE INITIALLY DEFERRED,
    FOREIGN KEY (politica_retencion_id) REFERENCES aud_politica_retencion (politica_retencion_id) ON UPDATE RESTRICT ON DELETE RESTRICT DEFERRABLE INITIALLY DEFERRED,
    FOREIGN KEY (sello_id) REFERENCES aud_sello_bitacora (sello_id) ON UPDATE RESTRICT ON DELETE RESTRICT DEFERRABLE INITIALLY DEFERRED
) STRICT;
CREATE TABLE aud_sello_bitacora (
    sello_id TEXT PRIMARY KEY CHECK (length(sello_id) = 36),
    fecha TEXT NOT NULL CHECK (date(fecha) IS fecha),
    evento_desde INTEGER NOT NULL,
    evento_hasta INTEGER,
    hash_raiz TEXT NOT NULL CHECK (length(hash_raiz) = 64 AND hash_raiz NOT GLOB '*[^0-9a-f]*'),
    archivo_id TEXT CHECK (length(archivo_id) = 36),
    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE aud_comando_procesado (
    comando_id TEXT PRIMARY KEY CHECK (length(comando_id) = 36),
    operacion TEXT NOT NULL CHECK (length(trim(operacion)) > 0 AND length(operacion) <= 200),
    entidad_tabla TEXT NOT NULL CHECK (length(trim(entidad_tabla)) > 0 AND length(entidad_tabla) <= 200),
    registro_id TEXT NOT NULL CHECK (length(trim(registro_id)) > 0 AND length(registro_id) <= 200),
    resultado_json TEXT NOT NULL CHECK (length(trim(resultado_json)) > 0),
    sesion_usuario_id TEXT NOT NULL CHECK (length(sesion_usuario_id) = 36),
    procesado_en TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')) CHECK (strftime('%Y-%m-%dT%H:%M:%S', procesado_en) IS substr(procesado_en, 1, 19) AND procesado_en LIKE '%Z'),
    huella_intencion TEXT CHECK (huella_intencion IS NULL OR (length(huella_intencion) = 64 AND huella_intencion NOT GLOB '*[^0-9a-f]*')),
    FOREIGN KEY (sesion_usuario_id) REFERENCES aud_sesion_usuario (sesion_usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE aud_ejecucion_proceso (
    ejecucion_id TEXT PRIMARY KEY CHECK (length(ejecucion_id) = 36),
    proceso_codigo TEXT NOT NULL CHECK (length(trim(proceso_codigo)) > 0 AND length(proceso_codigo) <= 100),
    fecha_negocio TEXT NOT NULL CHECK (date(fecha_negocio) IS fecha_negocio),
    usuario_sistema_id TEXT NOT NULL CHECK (length(usuario_sistema_id) = 36),
    estado TEXT NOT NULL DEFAULT 'INICIADO' CHECK (estado IN ('INICIADO', 'EN_PROGRESO', 'COMPLETADO', 'COMPLETADO_CON_ERRORES', 'FALLIDO')),
    reintentos INTEGER NOT NULL DEFAULT 0 CHECK (reintentos >= 0),
    punto_reanudacion TEXT CHECK (length(punto_reanudacion) <= 500),
    registros_procesados INTEGER NOT NULL DEFAULT 0 CHECK (registros_procesados >= 0),
    registros_fallidos INTEGER NOT NULL DEFAULT 0 CHECK (registros_fallidos >= 0),
    respaldo_verificado INTEGER NOT NULL DEFAULT 0 CHECK (respaldo_verificado IN (0, 1)),
    iniciado_en TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')) CHECK (strftime('%Y-%m-%dT%H:%M:%S', iniciado_en) IS substr(iniciado_en, 1, 19) AND iniciado_en LIKE '%Z'),
    finalizado_en TEXT CHECK (strftime('%Y-%m-%dT%H:%M:%S', finalizado_en) IS substr(finalizado_en, 1, 19) AND finalizado_en LIKE '%Z'),
    resumen TEXT CHECK (length(resumen) <= 2000),
    UNIQUE (proceso_codigo, fecha_negocio),
    FOREIGN KEY (usuario_sistema_id) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE aud_log_acceso_dato (
    acceso_id TEXT PRIMARY KEY CHECK (length(acceso_id) = 36),
    sesion_usuario_id TEXT NOT NULL CHECK (length(sesion_usuario_id) = 36),
    socio_id TEXT NOT NULL CHECK (length(socio_id) = 36),
    dato TEXT NOT NULL CHECK (length(trim(dato)) > 0 AND length(dato) <= 200),
    finalidad TEXT NOT NULL CHECK (length(trim(finalidad)) > 0 AND length(finalidad) <= 2000),
    fecha TEXT NOT NULL CHECK (strftime('%Y-%m-%dT%H:%M:%S', fecha) IS substr(fecha, 1, 19) AND fecha LIKE '%Z'),
    FOREIGN KEY (sesion_usuario_id) REFERENCES aud_sesion_usuario (sesion_usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (socio_id) REFERENCES per_socio (socio_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE aud_solicitud_aprobacion (
    solicitud_aprobacion_id TEXT PRIMARY KEY CHECK (length(solicitud_aprobacion_id) = 36),
    operacion TEXT NOT NULL CHECK (length(trim(operacion)) > 0 AND length(operacion) <= 200),
    tabla TEXT NOT NULL CHECK (length(trim(tabla)) > 0 AND length(tabla) <= 200),
    registro_id TEXT NOT NULL,
    solicitante_id TEXT NOT NULL CHECK (length(solicitante_id) = 36),
    aprobador_id TEXT CHECK (length(aprobador_id) = 36),
    estado TEXT NOT NULL DEFAULT 'PENDIENTE' CHECK (estado IN ('PENDIENTE', 'APROBADA', 'RECHAZADA')),
    fecha_solicitud TEXT NOT NULL CHECK (strftime('%Y-%m-%dT%H:%M:%S', fecha_solicitud) IS substr(fecha_solicitud, 1, 19) AND fecha_solicitud LIKE '%Z'),
    fecha_resolucion TEXT CHECK (strftime('%Y-%m-%dT%H:%M:%S', fecha_resolucion) IS substr(fecha_resolucion, 1, 19) AND fecha_resolucion LIKE '%Z'),
    intencion_financiera_id TEXT CHECK (length(intencion_financiera_id) = 36),
    CHECK (aprobador_id IS NULL OR aprobador_id <> solicitante_id),
    FOREIGN KEY (solicitante_id) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (aprobador_id) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (intencion_financiera_id) REFERENCES aud_intencion_financiera (intencion_financiera_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE aud_auditor (
    auditor_id TEXT PRIMARY KEY CHECK (length(auditor_id) = 36),
    persona_id TEXT NOT NULL CHECK (length(persona_id) = 36),
    tipo TEXT NOT NULL CHECK (tipo IN ('EXTERNO', 'INTERNO', 'ORGANO_DE_CONTROL', 'SEPS')),
    registro_calificacion_seps TEXT NOT NULL CHECK (length(trim(registro_calificacion_seps)) > 0 AND length(registro_calificacion_seps) <= 200),
    FOREIGN KEY (persona_id) REFERENCES per_persona (persona_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE aud_plan_trabajo_control (
    plan_control_id TEXT PRIMARY KEY CHECK (length(plan_control_id) = 36),
    anio INTEGER NOT NULL CHECK (anio >= 0),
    actividades TEXT NOT NULL CHECK (length(trim(actividades)) > 0 AND length(actividades) <= 2000),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE aud_auditoria (
    auditoria_id TEXT PRIMARY KEY CHECK (length(auditoria_id) = 36),
    auditor_id TEXT NOT NULL CHECK (length(auditor_id) = 36),
    plan_control_id TEXT CHECK (length(plan_control_id) = 36),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    tipo TEXT NOT NULL CHECK (tipo IN ('EXTERNA_ANUAL', 'INTERNA', 'ARQUEO', 'REVISION_CARTERA', 'INSPECCION_SEPS')),
    periodo_desde TEXT NOT NULL CHECK (date(periodo_desde) IS periodo_desde),
    periodo_hasta TEXT CHECK (date(periodo_hasta) IS periodo_hasta),
    opinion TEXT CHECK (opinion IN ('SIN_SALVEDADES', 'CON_SALVEDADES', 'ADVERSA', 'ABSTENCION')),
    archivo_informe_id TEXT CHECK (length(archivo_informe_id) = 36),
    CHECK (periodo_hasta IS NULL OR periodo_hasta >= periodo_desde),
    FOREIGN KEY (auditor_id) REFERENCES aud_auditor (auditor_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (plan_control_id) REFERENCES aud_plan_trabajo_control (plan_control_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (archivo_informe_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE aud_hallazgo (
    hallazgo_id TEXT PRIMARY KEY CHECK (length(hallazgo_id) = 36),
    auditoria_id TEXT NOT NULL CHECK (length(auditoria_id) = 36),
    titulo TEXT NOT NULL CHECK (length(trim(titulo)) > 0 AND length(titulo) <= 2000),
    condicion TEXT NOT NULL CHECK (length(trim(condicion)) > 0 AND length(condicion) <= 2000),
    criterio TEXT NOT NULL CHECK (length(trim(criterio)) > 0 AND length(criterio) <= 200),
    articulo_id TEXT NOT NULL CHECK (length(articulo_id) = 36),
    riesgo TEXT NOT NULL CHECK (riesgo IN ('BAJO', 'MEDIO', 'ALTO')),
    recomendacion TEXT NOT NULL CHECK (length(trim(recomendacion)) > 0 AND length(recomendacion) <= 2000),
    FOREIGN KEY (auditoria_id) REFERENCES aud_auditoria (auditoria_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (articulo_id) REFERENCES reg_articulo_norma (articulo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE aud_plan_accion (
    plan_accion_id TEXT PRIMARY KEY CHECK (length(plan_accion_id) = 36),
    hallazgo_id TEXT NOT NULL CHECK (length(hallazgo_id) = 36),
    accion TEXT NOT NULL CHECK (length(trim(accion)) > 0 AND length(accion) <= 2000),
    responsable_id TEXT NOT NULL CHECK (length(responsable_id) = 36),
    fecha_compromiso TEXT CHECK (date(fecha_compromiso) IS fecha_compromiso),
    estado TEXT NOT NULL CHECK (estado IN ('PENDIENTE', 'EN_CURSO', 'CUMPLIDO')),
    FOREIGN KEY (hallazgo_id) REFERENCES aud_hallazgo (hallazgo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (responsable_id) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE aud_seguimiento (
    seguimiento_id TEXT PRIMARY KEY CHECK (length(seguimiento_id) = 36),
    plan_accion_id TEXT NOT NULL CHECK (length(plan_accion_id) = 36),
    fecha TEXT NOT NULL CHECK (date(fecha) IS fecha),
    avance TEXT NOT NULL CHECK (avance IN ('SIN_AVANCE', 'PARCIAL', 'CUMPLIDO')),
    verificado_por TEXT CHECK (length(verificado_por) = 36),
    FOREIGN KEY (plan_accion_id) REFERENCES aud_plan_accion (plan_accion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (verificado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE aud_evidencia (
    evidencia_id TEXT PRIMARY KEY CHECK (length(evidencia_id) = 36),
    hallazgo_id TEXT NOT NULL CHECK (length(hallazgo_id) = 36),
    archivo_id TEXT CHECK (length(archivo_id) = 36),
    FOREIGN KEY (hallazgo_id) REFERENCES aud_hallazgo (hallazgo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE aud_politica_retencion (
    politica_retencion_id TEXT PRIMARY KEY CHECK (length(politica_retencion_id) = 36),
    tipo_registro TEXT NOT NULL CHECK (length(trim(tipo_registro)) > 0 AND length(tipo_registro) <= 200),
    soporte TEXT NOT NULL CHECK (soporte IN ('FISICO', 'DIGITAL')),
    evento_inicio TEXT NOT NULL CHECK (length(trim(evento_inicio)) > 0 AND length(evento_inicio) <= 200),
    anios INTEGER NOT NULL CHECK (anios >= 0),
    articulo_id TEXT NOT NULL CHECK (length(articulo_id) = 36),
    FOREIGN KEY (articulo_id) REFERENCES reg_articulo_norma (articulo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE pla_evaluacion_riesgo_producto (
    evaluacion_riesgo_id TEXT PRIMARY KEY CHECK (length(evaluacion_riesgo_id) = 36),
    producto_id TEXT NOT NULL CHECK (length(producto_id) = 36),
    riesgos_identificados TEXT NOT NULL CHECK (length(trim(riesgos_identificados)) > 0 AND length(riesgos_identificados) <= 2000),
    nivel_riesgo TEXT NOT NULL CHECK (nivel_riesgo IN ('BAJO', 'MEDIO', 'ALTO')),
    controles TEXT NOT NULL CHECK (length(trim(controles)) > 0 AND length(controles) <= 2000),
    resolucion_id TEXT CHECK (length(resolucion_id) = 36),
    fecha TEXT NOT NULL CHECK (date(fecha) IS fecha),
    FOREIGN KEY (producto_id) REFERENCES cmp_producto_financiero (producto_id) ON UPDATE RESTRICT ON DELETE RESTRICT DEFERRABLE INITIALLY DEFERRED,
    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE pla_retencion_fondos (
    retencion_id TEXT PRIMARY KEY CHECK (length(retencion_id) = 36),
    alerta_lavado_id TEXT NOT NULL CHECK (length(alerta_lavado_id) = 36),
    cuenta_ahorro_id TEXT NOT NULL CHECK (length(cuenta_ahorro_id) = 36),
    monto INTEGER NOT NULL CHECK (monto >= 0 AND abs(monto) <= 999999999999999),
    fecha_retencion TEXT NOT NULL CHECK (date(fecha_retencion) IS fecha_retencion),
    fecha_limite_transferencia TEXT NOT NULL CHECK (date(fecha_limite_transferencia) IS fecha_limite_transferencia),
    comprobante_bce TEXT CHECK (length(comprobante_bce) <= 200),
    FOREIGN KEY (alerta_lavado_id) REFERENCES pla_alerta_lavado (alerta_lavado_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (cuenta_ahorro_id) REFERENCES aho_cuenta_ahorro (cuenta_ahorro_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE pla_datos_transferencia (
    mov_banco_id TEXT PRIMARY KEY CHECK (length(mov_banco_id) = 36),
    originador_nombre TEXT NOT NULL CHECK (length(trim(originador_nombre)) > 0 AND length(originador_nombre) <= 200),
    originador_identificacion TEXT NOT NULL CHECK (length(trim(originador_identificacion)) > 0 AND length(originador_identificacion) <= 15),
    originador_cuenta TEXT NOT NULL CHECK (length(trim(originador_cuenta)) > 0 AND length(originador_cuenta) <= 32),
    beneficiario_nombre TEXT NOT NULL CHECK (length(trim(beneficiario_nombre)) > 0 AND length(beneficiario_nombre) <= 200),
    beneficiario_cuenta TEXT NOT NULL CHECK (length(trim(beneficiario_cuenta)) > 0 AND length(beneficiario_cuenta) <= 32),
    referencia_unica TEXT NOT NULL CHECK (length(trim(referencia_unica)) > 0 AND length(referencia_unica) <= 200),
    FOREIGN KEY (mov_banco_id) REFERENCES tes_movimiento_bancario (mov_banco_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE pla_contraparte (
    contraparte_id TEXT PRIMARY KEY CHECK (length(contraparte_id) = 36),
    persona_id TEXT NOT NULL CHECK (length(persona_id) = 36),
    tipo_rol TEXT NOT NULL CHECK (tipo_rol IN ('SOCIO', 'DIGNATARIO', 'EMPLEADO', 'PROVEEDOR')),
    nivel_riesgo_actual TEXT CHECK (nivel_riesgo_actual IN ('BAJO', 'MEDIO', 'ALTO')),
    frecuencia_actualizacion_meses INTEGER NOT NULL CHECK (frecuencia_actualizacion_meses BETWEEN 1 AND 12),
    ultima_actualizacion TEXT NOT NULL CHECK (date(ultima_actualizacion) IS ultima_actualizacion),
    desde TEXT NOT NULL CHECK (date(desde) IS desde),
    hasta TEXT CHECK (date(hasta) IS hasta),
    CHECK (hasta IS NULL OR hasta >= desde),
    FOREIGN KEY (persona_id) REFERENCES per_persona (persona_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE pla_formulario_conozca (
    formulario_id TEXT PRIMARY KEY CHECK (length(formulario_id) = 36),
    contraparte_id TEXT NOT NULL CHECK (length(contraparte_id) = 36),
    tipo TEXT NOT NULL CHECK (tipo IN ('PERSONA_NATURAL', 'PROVEEDOR', 'PEP', 'DIGNATARIO', 'EMPLEADO')),
    version_formato TEXT NOT NULL CHECK (length(trim(version_formato)) > 0 AND length(version_formato) <= 200),
    datos TEXT NOT NULL CHECK (length(trim(datos)) > 0),
    declara_conflicto_interes INTEGER NOT NULL CHECK (declara_conflicto_interes IN (0, 1)),
    firmado TEXT NOT NULL CHECK (strftime('%Y-%m-%dT%H:%M:%S', firmado) IS substr(firmado, 1, 19) AND firmado LIKE '%Z'),
    archivo_id TEXT CHECK (length(archivo_id) = 36),
    FOREIGN KEY (contraparte_id) REFERENCES pla_contraparte (contraparte_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE pla_declaracion_pep (
    pep_id TEXT PRIMARY KEY CHECK (length(pep_id) = 36),
    persona_id TEXT NOT NULL CHECK (length(persona_id) = 36),
    categoria TEXT NOT NULL CHECK (categoria IN ('PEP_NACIONAL', 'PEP_EXTRANJERO', 'INTENSIFICADA')),
    cargo TEXT NOT NULL CHECK (length(trim(cargo)) > 0 AND length(cargo) <= 200),
    institucion TEXT NOT NULL CHECK (length(trim(institucion)) > 0 AND length(institucion) <= 200),
    aprobado_por TEXT CHECK (length(aprobado_por) = 36),
    origen_patrimonio TEXT NOT NULL CHECK (length(trim(origen_patrimonio)) > 0 AND length(origen_patrimonio) <= 2000),
    desde TEXT NOT NULL CHECK (date(desde) IS desde),
    hasta TEXT CHECK (date(hasta) IS hasta),
    relacionados TEXT NOT NULL CHECK (length(trim(relacionados)) > 0 AND length(relacionados) <= 200),
    CHECK (hasta IS NULL OR hasta >= desde),
    FOREIGN KEY (persona_id) REFERENCES per_persona (persona_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (aprobado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE pla_lista_control (
    lista_id TEXT PRIMARY KEY CHECK (length(lista_id) = 36),
    fuente TEXT NOT NULL CHECK (length(trim(fuente)) > 0 AND length(fuente) <= 200),
    fecha_version TEXT NOT NULL CHECK (date(fecha_version) IS fecha_version)
) STRICT;
CREATE TABLE pla_consulta_lista (
    consulta_lista_id TEXT PRIMARY KEY CHECK (length(consulta_lista_id) = 36),
    persona_id TEXT NOT NULL CHECK (length(persona_id) = 36),
    lista_id TEXT CHECK (length(lista_id) = 36),
    fecha_lista TEXT NOT NULL CHECK (date(fecha_lista) IS fecha_lista),
    fecha_consulta TEXT NOT NULL CHECK (strftime('%Y-%m-%dT%H:%M:%S', fecha_consulta) IS substr(fecha_consulta, 1, 19) AND fecha_consulta LIKE '%Z'),
    coincidencia INTEGER NOT NULL CHECK (coincidencia IN (0, 1)),
    responsable_id TEXT NOT NULL CHECK (length(responsable_id) = 36),
    archivo_id TEXT CHECK (length(archivo_id) = 36),
    FOREIGN KEY (persona_id) REFERENCES per_persona (persona_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (lista_id) REFERENCES pla_lista_control (lista_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (responsable_id) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE pla_factor_riesgo (
    factor_id TEXT PRIMARY KEY CHECK (length(factor_id) = 36),
    dimension TEXT NOT NULL CHECK (dimension IN ('CONTRAPARTE', 'PRODUCTO', 'CANAL', 'GEOGRAFIA')),
    descripcion TEXT NOT NULL CHECK (length(trim(descripcion)) > 0 AND length(descripcion) <= 2000),
    peso INTEGER NOT NULL CHECK (abs(peso) <= 999999999),
    metodologia_version INTEGER NOT NULL CHECK (metodologia_version >= 0)
) STRICT;
CREATE TABLE pla_perfil_riesgo (
    perfil_riesgo_id TEXT PRIMARY KEY CHECK (length(perfil_riesgo_id) = 36),
    contraparte_id TEXT NOT NULL CHECK (length(contraparte_id) = 36),
    fecha TEXT NOT NULL CHECK (date(fecha) IS fecha),
    puntaje_total INTEGER NOT NULL CHECK (abs(puntaje_total) <= 999999999),
    nivel TEXT NOT NULL CHECK (nivel IN ('BAJO', 'MEDIO', 'ALTO')),
    metodologia_version INTEGER NOT NULL CHECK (metodologia_version >= 0),
    FOREIGN KEY (contraparte_id) REFERENCES pla_contraparte (contraparte_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE pla_perfil_riesgo_detalle (
    perfil_riesgo_id TEXT NOT NULL CHECK (length(perfil_riesgo_id) = 36),
    factor_id TEXT NOT NULL CHECK (length(factor_id) = 36),
    probabilidad INTEGER NOT NULL CHECK (abs(probabilidad) <= 999999999),
    impacto INTEGER NOT NULL CHECK (abs(impacto) <= 999999999),
    valor_ponderado INTEGER NOT NULL CHECK (abs(valor_ponderado) <= 999999999),
    PRIMARY KEY (perfil_riesgo_id, factor_id),
    FOREIGN KEY (perfil_riesgo_id) REFERENCES pla_perfil_riesgo (perfil_riesgo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (factor_id) REFERENCES pla_factor_riesgo (factor_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT, WITHOUT ROWID;
CREATE TABLE pla_perfil_transaccional (
    contraparte_id TEXT NOT NULL CHECK (length(contraparte_id) = 36),
    periodo TEXT NOT NULL CHECK (length(periodo) <= 30),
    monto_promedio INTEGER NOT NULL CHECK (monto_promedio >= 0 AND abs(monto_promedio) <= 999999999999999),
    numero_transacciones INTEGER NOT NULL CHECK (numero_transacciones >= 0),
    monto_maximo_esperado INTEGER NOT NULL CHECK (monto_maximo_esperado >= 0 AND abs(monto_maximo_esperado) <= 999999999999999),
    desviacion INTEGER NOT NULL CHECK (abs(desviacion) <= 999999999),
    PRIMARY KEY (contraparte_id, periodo),
    FOREIGN KEY (contraparte_id) REFERENCES pla_contraparte (contraparte_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT, WITHOUT ROWID;
CREATE TABLE pla_debida_diligencia (
    dd_id TEXT PRIMARY KEY CHECK (length(dd_id) = 36),
    contraparte_id TEXT NOT NULL CHECK (length(contraparte_id) = 36),
    tipo TEXT NOT NULL CHECK (tipo IN ('SIMPLIFICADA', 'REFORZADA')),
    etapa TEXT NOT NULL CHECK (etapa IN ('IDENTIFICACION', 'ACREDITACION', 'VERIFICACION', 'MONITOREO')),
    fecha_limite_verificacion TEXT NOT NULL CHECK (date(fecha_limite_verificacion) IS fecha_limite_verificacion),
    bloquea_operaciones INTEGER NOT NULL CHECK (bloquea_operaciones IN (0, 1)),
    disparador TEXT NOT NULL CHECK (length(trim(disparador)) > 0 AND length(disparador) <= 200),
    medidas TEXT NOT NULL CHECK (length(trim(medidas)) > 0 AND length(medidas) <= 2000),
    fecha TEXT NOT NULL CHECK (date(fecha) IS fecha),
    resultado TEXT CHECK (resultado IN ('CONFORME', 'CON_OBSERVACIONES', 'NO_CONFORME')),
    analista_id TEXT CHECK (length(analista_id) = 36),
    FOREIGN KEY (contraparte_id) REFERENCES pla_contraparte (contraparte_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (analista_id) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE pla_formulario_licitud (
    licitud_id TEXT PRIMARY KEY CHECK (length(licitud_id) = 36),
    transaccion_id TEXT NOT NULL UNIQUE CHECK (length(transaccion_id) = 36),
    contraparte_id TEXT NOT NULL CHECK (length(contraparte_id) = 36),
    periodo TEXT NOT NULL CHECK (date(periodo || '-01') IS periodo || '-01' AND length(periodo) <= 30),
    efectivo_acumulado_mes INTEGER NOT NULL CHECK (efectivo_acumulado_mes >= 0 AND abs(efectivo_acumulado_mes) <= 999999999999999),
    beneficiario_final TEXT NOT NULL CHECK (length(trim(beneficiario_final)) > 0 AND length(beneficiario_final) <= 200),
    origen_fondos TEXT NOT NULL CHECK (length(trim(origen_fondos)) > 0 AND length(origen_fondos) <= 2000),
    destino_fondos TEXT NOT NULL CHECK (length(trim(destino_fondos)) > 0 AND length(destino_fondos) <= 2000),
    forma TEXT NOT NULL CHECK (forma IN ('EFECTIVO', 'TRANSFERENCIA')),
    firmado TEXT NOT NULL CHECK (strftime('%Y-%m-%dT%H:%M:%S', firmado) IS substr(firmado, 1, 19) AND firmado LIKE '%Z'),
    archivo_id TEXT CHECK (length(archivo_id) = 36),
    FOREIGN KEY (transaccion_id) REFERENCES tes_transaccion (transaccion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (contraparte_id) REFERENCES pla_contraparte (contraparte_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE pla_senal_alerta (
    senal_id TEXT PRIMARY KEY CHECK (length(senal_id) = 36),
    codigo TEXT NOT NULL CHECK (length(trim(codigo)) > 0 AND length(codigo) <= 200),
    descripcion TEXT NOT NULL CHECK (length(trim(descripcion)) > 0 AND length(descripcion) <= 2000),
    tipologia TEXT NOT NULL CHECK (length(trim(tipologia)) > 0 AND length(tipologia) <= 2000)
) STRICT;
CREATE TABLE pla_alerta_lavado (
    alerta_lavado_id TEXT PRIMARY KEY CHECK (length(alerta_lavado_id) = 36),
    contraparte_id TEXT CHECK (length(contraparte_id) = 36),
    senal_id TEXT NOT NULL CHECK (length(senal_id) = 36),
    transaccion_id TEXT CHECK (length(transaccion_id) = 36),
    fecha TEXT NOT NULL CHECK (date(fecha) IS fecha),
    monto INTEGER NOT NULL CHECK (monto >= 0 AND abs(monto) <= 999999999999999),
    motivo TEXT CHECK (length(motivo) <= 2000),
    estado TEXT NOT NULL DEFAULT 'PENDIENTE' CHECK (estado IN ('PENDIENTE', 'REVISADA', 'CERRADA')),
    analisis TEXT CHECK (length(analisis) <= 2000),
    fecha_revision TEXT CHECK (date(fecha_revision) IS fecha_revision),
    decision TEXT CHECK (decision IN ('DESCARTAR', 'SEGUIMIENTO', 'REPORTAR')),
    oficial_id TEXT NOT NULL CHECK (length(oficial_id) = 36),
    FOREIGN KEY (contraparte_id) REFERENCES pla_contraparte (contraparte_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (senal_id) REFERENCES pla_senal_alerta (senal_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (transaccion_id) REFERENCES tes_transaccion (transaccion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (oficial_id) REFERENCES pla_oficial_cumplimiento (oficial_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE pla_reporte_ros (
    ros_id TEXT PRIMARY KEY CHECK (length(ros_id) = 36),
    alerta_lavado_id TEXT NOT NULL CHECK (length(alerta_lavado_id) = 36),
    fecha_conocimiento TEXT NOT NULL CHECK (date(fecha_conocimiento) IS fecha_conocimiento),
    fecha_envio TEXT CHECK (date(fecha_envio) IS fecha_envio),
    numero_uafe TEXT CHECK (length(numero_uafe) <= 200),
    oficial_id TEXT NOT NULL CHECK (length(oficial_id) = 36),
    sesion_comite_id TEXT CHECK (length(sesion_comite_id) = 36),
    reporte_emitido_id TEXT CHECK (length(reporte_emitido_id) = 36),
    FOREIGN KEY (alerta_lavado_id) REFERENCES pla_alerta_lavado (alerta_lavado_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (oficial_id) REFERENCES pla_oficial_cumplimiento (oficial_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (sesion_comite_id) REFERENCES gob_sesion (sesion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (reporte_emitido_id) REFERENCES rep_reporte_emitido (reporte_emitido_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE pla_oficial_cumplimiento (
    oficial_id TEXT PRIMARY KEY CHECK (length(oficial_id) = 36),
    contraparte_id TEXT NOT NULL CHECK (length(contraparte_id) = 36),
    modalidad TEXT NOT NULL CHECK (modalidad IN ('INTERNO', 'TERCERIZADO')),
    calidad TEXT NOT NULL CHECK (calidad IN ('TITULAR', 'TEMPORAL')),
    resolucion_designacion_id TEXT NOT NULL CHECK (length(resolucion_designacion_id) = 36),
    numero_calificacion_seps TEXT NOT NULL CHECK (length(trim(numero_calificacion_seps)) > 0 AND length(numero_calificacion_seps) <= 200),
    fecha_calificacion TEXT NOT NULL CHECK (date(fecha_calificacion) IS fecha_calificacion),
    vigencia_hasta TEXT CHECK (date(vigencia_hasta) IS vigencia_hasta),
    codigo_uafe TEXT NOT NULL CHECK (length(trim(codigo_uafe)) > 0 AND length(codigo_uafe) <= 20),
    horas_capacitacion_pla INTEGER NOT NULL CHECK (horas_capacitacion_pla >= 0),
    fecha_verificacion_impedimentos TEXT CHECK (date(fecha_verificacion_impedimentos) IS fecha_verificacion_impedimentos),
    fecha_separacion TEXT CHECK (date(fecha_separacion) IS fecha_separacion),
    archivo_informe_fin_id TEXT CHECK (length(archivo_informe_fin_id) = 36),
    fecha_aviso_salida_seps TEXT CHECK (date(fecha_aviso_salida_seps) IS fecha_aviso_salida_seps),
    archivo_aviso_salida_seps_id TEXT CHECK (length(archivo_aviso_salida_seps_id) = 36),
    fecha_aviso_salida_uafe TEXT CHECK (date(fecha_aviso_salida_uafe) IS fecha_aviso_salida_uafe),
    archivo_aviso_salida_uafe_id TEXT CHECK (length(archivo_aviso_salida_uafe_id) = 36),
    FOREIGN KEY (contraparte_id) REFERENCES pla_contraparte (contraparte_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_designacion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (archivo_informe_fin_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (archivo_aviso_salida_seps_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (archivo_aviso_salida_uafe_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE pla_plan_anual_pla (
    plan_pla_id TEXT PRIMARY KEY CHECK (length(plan_pla_id) = 36),
    anio INTEGER NOT NULL CHECK (anio >= 0),
    oficial_id TEXT NOT NULL CHECK (length(oficial_id) = 36),
    resolucion_aprobacion_id TEXT CHECK (length(resolucion_aprobacion_id) = 36),
    archivo_informe_anual_id TEXT CHECK (length(archivo_informe_anual_id) = 36),
    FOREIGN KEY (oficial_id) REFERENCES pla_oficial_cumplimiento (oficial_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_aprobacion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (archivo_informe_anual_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE pla_capacitacion_pla (
    capacitacion_id TEXT PRIMARY KEY CHECK (length(capacitacion_id) = 36),
    plan_pla_id TEXT NOT NULL CHECK (length(plan_pla_id) = 36),
    tema TEXT NOT NULL CHECK (length(trim(tema)) > 0 AND length(tema) <= 200),
    fecha TEXT NOT NULL CHECK (date(fecha) IS fecha),
    horas INTEGER NOT NULL CHECK (horas >= 0),
    FOREIGN KEY (plan_pla_id) REFERENCES pla_plan_anual_pla (plan_pla_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE pla_asistencia_capacitacion (
    capacitacion_id TEXT NOT NULL CHECK (length(capacitacion_id) = 36),
    contraparte_id TEXT NOT NULL CHECK (length(contraparte_id) = 36),
    aprobada INTEGER NOT NULL CHECK (aprobada IN (0, 1)),
    PRIMARY KEY (capacitacion_id, contraparte_id),
    FOREIGN KEY (capacitacion_id) REFERENCES pla_capacitacion_pla (capacitacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (contraparte_id) REFERENCES pla_contraparte (contraparte_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT, WITHOUT ROWID;
CREATE TABLE pla_manual_interno (
    manual_id TEXT PRIMARY KEY CHECK (length(manual_id) = 36),
    tipo TEXT NOT NULL CHECK (tipo IN ('PLA', 'CAPTACIONES', 'CREDITO', 'CODIGO_ETICA'))
) STRICT;
CREATE TABLE pla_version_manual (
    version_manual_id TEXT PRIMARY KEY CHECK (length(version_manual_id) = 36),
    manual_id TEXT NOT NULL CHECK (length(manual_id) = 36),
    version INTEGER NOT NULL CHECK (version >= 0),
    resolucion_aprobacion_id TEXT NOT NULL CHECK (length(resolucion_aprobacion_id) = 36),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    fecha_ultima_revision TEXT CHECK (date(fecha_ultima_revision) IS fecha_ultima_revision),
    fecha_envio_seps TEXT CHECK (date(fecha_envio_seps) IS fecha_envio_seps),
    archivo_id TEXT CHECK (length(archivo_id) = 36),
    UNIQUE (manual_id, version),
    FOREIGN KEY (manual_id) REFERENCES pla_manual_interno (manual_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (resolucion_aprobacion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE rep_estructura_reporte (
    estructura_id TEXT PRIMARY KEY CHECK (length(estructura_id) = 36),
    ente_id TEXT NOT NULL CHECK (length(ente_id) = 36),
    codigo TEXT NOT NULL CHECK (length(trim(codigo)) > 0 AND length(codigo) <= 200),
    version_manual TEXT NOT NULL CHECK (length(trim(version_manual)) > 0 AND length(version_manual) <= 200),
    formato TEXT NOT NULL CHECK (formato IN ('ZIP', 'ZIP_XML_MD5', 'XML_UAFE')),
    patron_nombre TEXT NOT NULL CHECK (length(trim(patron_nombre)) > 0 AND length(patron_nombre) <= 200),
    aplicabilidad TEXT NOT NULL CHECK (aplicabilidad IN ('CONFIRMADA', 'INTEGRACION', 'NO_APLICA')),
    requiere_estructura_id TEXT CHECK (length(requiere_estructura_id) = 36),
    vigente_desde TEXT NOT NULL CHECK (date(vigente_desde) IS vigente_desde),
    vigente_hasta TEXT CHECK (date(vigente_hasta) IS vigente_hasta),
    UNIQUE (codigo, version_manual),
    CHECK (vigente_hasta IS NULL OR vigente_hasta >= vigente_desde),
    CHECK (requiere_estructura_id IS NOT estructura_id),
    FOREIGN KEY (ente_id) REFERENCES reg_ente_regulador (ente_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (requiere_estructura_id) REFERENCES rep_estructura_reporte (estructura_id) ON UPDATE RESTRICT ON DELETE RESTRICT DEFERRABLE INITIALLY DEFERRED
) STRICT;
CREATE TABLE rep_campo_estructura (
    campo_id TEXT PRIMARY KEY CHECK (length(campo_id) = 36),
    estructura_id TEXT NOT NULL CHECK (length(estructura_id) = 36),
    orden INTEGER NOT NULL CHECK (orden >= 0),
    nombre TEXT NOT NULL CHECK (length(trim(nombre)) > 0 AND length(nombre) <= 200),
    dominio TEXT NOT NULL CHECK (dominio IN ('CARACTER', 'NUMERICO', 'FECHA')),
    longitud INTEGER NOT NULL CHECK (longitud >= 0),
    obligatorio INTEGER NOT NULL CHECK (obligatorio IN (0, 1)),
    origen TEXT NOT NULL CHECK (length(trim(origen)) > 0 AND length(origen) <= 2000),
    catalogo_id TEXT CHECK (length(catalogo_id) = 36),
    UNIQUE (estructura_id, orden),
    FOREIGN KEY (estructura_id) REFERENCES rep_estructura_reporte (estructura_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (catalogo_id) REFERENCES cmp_catalogo_externo (catalogo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE rep_regla_cuadre (
    regla_cuadre_id TEXT PRIMARY KEY CHECK (length(regla_cuadre_id) = 36),
    estructura_id TEXT NOT NULL CHECK (length(estructura_id) = 36),
    descripcion TEXT NOT NULL CHECK (length(trim(descripcion)) > 0 AND length(descripcion) <= 2000),
    cuenta_contable_id TEXT NOT NULL CHECK (length(cuenta_contable_id) = 36),
    filtro TEXT NOT NULL CHECK (length(trim(filtro)) > 0 AND length(filtro) <= 2000),
    tolerancia INTEGER NOT NULL CHECK (abs(tolerancia) <= 999999999999999),
    FOREIGN KEY (estructura_id) REFERENCES rep_estructura_reporte (estructura_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (cuenta_contable_id) REFERENCES con_plan_cuenta (cuenta_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE rep_obligacion_reporte (
    obligacion_id TEXT PRIMARY KEY CHECK (length(obligacion_id) = 36),
    ente_id TEXT NOT NULL CHECK (length(ente_id) = 36),
    norma_id TEXT NOT NULL CHECK (length(norma_id) = 36),
    estructura_id TEXT CHECK (length(estructura_id) = 36),
    codigo TEXT NOT NULL CHECK (length(trim(codigo)) > 0 AND length(codigo) <= 200),
    periodicidad TEXT NOT NULL CHECK (periodicidad IN ('MENSUAL', 'TRIMESTRAL', 'ANUAL', 'POR_EVENTO')),
    dia_limite INTEGER CHECK (dia_limite >= 0),
    plazo_dias_evento INTEGER NOT NULL CHECK (plazo_dias_evento >= 0),
    formato TEXT NOT NULL CHECK (formato IN ('XML', 'TXT', 'ZIP', 'PDF', 'ZIP_XML_MD5', 'XML_UAFE')),
    FOREIGN KEY (ente_id) REFERENCES reg_ente_regulador (ente_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (norma_id) REFERENCES reg_norma (norma_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (estructura_id) REFERENCES rep_estructura_reporte (estructura_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE rep_reporte_emitido (
    reporte_emitido_id TEXT PRIMARY KEY CHECK (length(reporte_emitido_id) = 36),
    clase TEXT NOT NULL CHECK (clase IN ('NORMATIVO', 'GERENCIAL')),
    tipo TEXT NOT NULL CHECK (tipo IN ('ESTRUCTURA', 'ESTADO_FINANCIERO', 'INDICADORES', 'PRESUPUESTO')),
    estructura_id TEXT CHECK (length(estructura_id) = 36),
    tipo_estado TEXT CHECK (tipo_estado IN ('SITUACION_FINANCIERA', 'RESULTADOS', 'CAMBIOS_PATRIMONIO', 'FLUJO_EFECTIVO', 'NOTAS')),
    obligacion_id TEXT CHECK (length(obligacion_id) = 36),
    periodo_contable_id TEXT NOT NULL CHECK (length(periodo_contable_id) = 36),
    fecha_corte TEXT NOT NULL CHECK (date(fecha_corte) IS fecha_corte),
    version INTEGER NOT NULL DEFAULT 1 CHECK (version >= 0),
    reemplaza_emision_id TEXT CHECK (length(reemplaza_emision_id) = 36),
    generado TEXT NOT NULL CHECK (strftime('%Y-%m-%dT%H:%M:%S', generado) IS substr(generado, 1, 19) AND generado LIKE '%Z'),
    elaborado_por TEXT NOT NULL CHECK (length(elaborado_por) = 36),
    registros INTEGER NOT NULL CHECK (registros >= 0),
    es_carga_inicial INTEGER NOT NULL CHECK (es_carga_inicial IN (0, 1)),
    archivo_id TEXT CHECK (length(archivo_id) = 36),
    firmado_contador TEXT CHECK (length(firmado_contador) = 36),
    firmado_representante TEXT CHECK (length(firmado_representante) = 36),
    sesion_id TEXT CHECK (length(sesion_id) = 36),
    estado TEXT NOT NULL DEFAULT 'GENERADO' CHECK (estado IN ('GENERADO', 'VALIDADO', 'FIRMADO', 'ENVIADO', 'ACEPTADO', 'RECHAZADO', 'REEMPLAZADO')),
    enviado TEXT CHECK (strftime('%Y-%m-%dT%H:%M:%S', enviado) IS substr(enviado, 1, 19) AND enviado LIKE '%Z'),
    acuse_recibo TEXT CHECK (length(acuse_recibo) <= 200),
    acuse_archivo_id TEXT CHECK (length(acuse_archivo_id) = 36),
    UNIQUE (reemplaza_emision_id),
    CHECK ((tipo = 'ESTRUCTURA') = (estructura_id IS NOT NULL)),
    CHECK ((tipo = 'ESTADO_FINANCIERO') = (tipo_estado IS NOT NULL)),
    CHECK ((reemplaza_emision_id IS NULL) = (version = 1)),
    CHECK (reemplaza_emision_id IS NOT reporte_emitido_id),
    CHECK (clase = 'NORMATIVO' OR (obligacion_id IS NULL AND sesion_id IS NOT NULL)),
    CHECK (tipo <> 'ESTADO_FINANCIERO' OR estado NOT IN ('FIRMADO', 'ENVIADO', 'ACEPTADO') OR (firmado_contador IS NOT NULL AND firmado_representante IS NOT NULL)),
    CHECK (estado NOT IN ('ENVIADO', 'ACEPTADO', 'RECHAZADO') OR enviado IS NOT NULL),
    CHECK (estado NOT IN ('ACEPTADO', 'RECHAZADO') OR acuse_recibo IS NOT NULL),
    FOREIGN KEY (estructura_id) REFERENCES rep_estructura_reporte (estructura_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (obligacion_id) REFERENCES rep_obligacion_reporte (obligacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (periodo_contable_id) REFERENCES con_periodo_contable (periodo_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (reemplaza_emision_id) REFERENCES rep_reporte_emitido (reporte_emitido_id) ON UPDATE RESTRICT ON DELETE RESTRICT DEFERRABLE INITIALLY DEFERRED,
    FOREIGN KEY (elaborado_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (firmado_contador) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (firmado_representante) REFERENCES gob_dignatario (dignatario_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (sesion_id) REFERENCES gob_sesion (sesion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (acuse_archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
CREATE TABLE rep_reporte_emitido_linea (
    reporte_emitido_id TEXT NOT NULL CHECK (length(reporte_emitido_id) = 36),
    linea INTEGER NOT NULL CHECK (linea >= 0),
    tipo TEXT NOT NULL CHECK (tipo IN ('CUENTA', 'INDICADOR', 'OPERACION', 'CUADRE')),
    cuenta_contable_id TEXT CHECK (length(cuenta_contable_id) = 36),
    indicador_id TEXT CHECK (length(indicador_id) = 36),
    regla_cuadre_id TEXT CHECK (length(regla_cuadre_id) = 36),
    transaccion_id TEXT CHECK (length(transaccion_id) = 36),
    socio_id TEXT CHECK (length(socio_id) = 36),
    valor INTEGER NOT NULL CHECK (abs(valor) <= 999999999999999),
    numerador INTEGER CHECK (abs(numerador) <= 999999999999999),
    denominador INTEGER CHECK (abs(denominador) <= 999999999999999),
    tasa INTEGER CHECK (abs(tasa) <= 999999999),
    valor_contable INTEGER CHECK (abs(valor_contable) <= 999999999999999),
    diferencia INTEGER NOT NULL DEFAULT 0 CHECK (abs(diferencia) <= 999999999999999),
    umbral_aplicado INTEGER CHECK (abs(umbral_aplicado) <= 999999999999999),
    resultado TEXT CHECK (resultado IN ('CUADRA', 'NO_CUADRA')),
    PRIMARY KEY (reporte_emitido_id, linea),
    CHECK ((tipo = 'CUENTA') = (cuenta_contable_id IS NOT NULL)),
    CHECK ((tipo = 'INDICADOR') = (indicador_id IS NOT NULL AND numerador IS NOT NULL AND denominador IS NOT NULL AND tasa IS NOT NULL)),
    CHECK ((tipo = 'CUADRE') = (regla_cuadre_id IS NOT NULL AND valor_contable IS NOT NULL AND resultado IS NOT NULL)),
    CHECK ((tipo = 'OPERACION') = (transaccion_id IS NOT NULL AND socio_id IS NOT NULL AND umbral_aplicado IS NOT NULL)),
    CHECK (diferencia = CASE WHEN tipo = 'CUADRE' THEN valor - valor_contable ELSE 0 END),
    FOREIGN KEY (reporte_emitido_id) REFERENCES rep_reporte_emitido (reporte_emitido_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (cuenta_contable_id) REFERENCES con_plan_cuenta (cuenta_contable_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (indicador_id) REFERENCES rep_indicador (indicador_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (regla_cuadre_id) REFERENCES rep_regla_cuadre (regla_cuadre_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (transaccion_id) REFERENCES tes_transaccion (transaccion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (socio_id) REFERENCES per_socio (socio_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT, WITHOUT ROWID;
CREATE TABLE rep_indicador (
    indicador_id TEXT PRIMARY KEY CHECK (length(indicador_id) = 36),
    codigo TEXT NOT NULL CHECK (length(trim(codigo)) > 0 AND length(codigo) <= 200),
    formula TEXT NOT NULL CHECK (length(trim(formula)) > 0 AND length(formula) <= 2000),
    umbral_alerta INTEGER CHECK (abs(umbral_alerta) <= 999999999)
) STRICT;
CREATE TABLE reg_fecha_operativa (
    fecha_operativa_id TEXT PRIMARY KEY CHECK (length(fecha_operativa_id) = 36),
    fecha_negocio TEXT NOT NULL UNIQUE CHECK (date(fecha_negocio) IS fecha_negocio),
    estado TEXT NOT NULL DEFAULT 'ABIERTA' CHECK (estado IN ('ABIERTA', 'EN_CIERRE', 'CERRADA')),
    abierta_en TEXT NOT NULL CHECK (strftime('%Y-%m-%dT%H:%M:%S', abierta_en) IS substr(abierta_en, 1, 19) AND abierta_en LIKE '%Z'),
    cerrada_en TEXT CHECK (strftime('%Y-%m-%dT%H:%M:%S', cerrada_en) IS substr(cerrada_en, 1, 19) AND cerrada_en LIKE '%Z'),
    ejecucion_cierre_id TEXT CHECK (length(ejecucion_cierre_id) = 36),
    abierta_por TEXT NOT NULL CHECK (length(abierta_por) = 36),
    CHECK (cerrada_en IS NULL OR estado = 'CERRADA'),
    FOREIGN KEY (ejecucion_cierre_id) REFERENCES aud_ejecucion_proceso (ejecucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,
    FOREIGN KEY (abierta_por) REFERENCES aud_usuario (usuario_id) ON UPDATE RESTRICT ON DELETE RESTRICT
) STRICT;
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
