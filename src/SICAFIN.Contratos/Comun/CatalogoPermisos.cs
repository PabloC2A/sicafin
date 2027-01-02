namespace SICAFIN.Contratos.Comun;

/// <summary>
/// Catálogo contractual único de códigos de permiso y capacidades de sesión compartidos
/// entre el servicio y el cliente de escritorio para evitar literales sueltos.
/// </summary>
public static class CatalogoPermisos
{
    /// <summary>Permite abrir un turno de caja operativa.</summary>
    public const string AbrirTurno = "d1.abrir_turno";

    /// <summary>Permite configurar las capacidades institucionales habilitadas para la caja.</summary>
    public const string ConfigurarCapacidadesInstitucionales = "institucion.configurar_capacidades";

    /// <summary>Permite consultar el historial funcional de auditoría (Audit Trail).</summary>
    public const string AuditoriaConsultar = "auditoria.consultar";

    /// <summary>Permite consultar el detalle de eventos de auditoría.</summary>
    public const string AuditoriaVerDetalle = "auditoria.ver_detalle";

    /// <summary>Permite exportar el historial funcional de auditoría.</summary>
    public const string AuditoriaExportar = "auditoria.exportar";

    /// <summary>Permite verificar la integridad criptográfica de la bitácora y documentos.</summary>
    public const string AuditoriaVerificarIntegridad = "auditoria.verificar_integridad";

    /// <summary>Permite cerrar un turno de caja con arqueo.</summary>
    public const string CerrarTurnoConArqueo = "d1.cerrar_turno_con_arqueo";

    /// <summary>Permite cobrar cargos a un socio en ventanilla.</summary>
    public const string CobrarCargoDelSocio = "d1.cobrar_cargo_del_socio";

    /// <summary>Permite cobrar cuotas de crédito en ventanilla.</summary>
    public const string CobrarCuotaDeCredito = "d1.cobrar_cuota_de_credito";

    /// <summary>Permite registrar depósitos en cuentas de ahorro.</summary>
    public const string DepositarAhorro = "d1.depositar_ahorro";

    /// <summary>Permite registrar movimientos de efectivo con la bóveda.</summary>
    public const string MoverEfectivoConLaBoveda = "d1.mover_efectivo_con_la_boveda";

    /// <summary>Permite registrar retiros en cuentas de ahorro.</summary>
    public const string RetirarAhorro = "d1.retirar_ahorro";

    /// <summary>Permite transferir fondos entre cuentas de ahorro.</summary>
    public const string TransferirEntreCuentas = "d1.transferir_entre_cuentas";

    /// <summary>Permite anular un desembolso de crédito en supervisión.</summary>
    public const string AnularDesembolso = "d2.anular_desembolso";

    /// <summary>Permite aprobar operaciones sujetas a doble firma.</summary>
    public const string AprobarOperacionConDobleFirma = "d2.aprobar_operacion_con_doble_firma";

    /// <summary>Permite ejecutar arqueos sorpresivos de caja.</summary>
    public const string HacerArqueoSorpresivo = "d2.hacer_arqueo_sorpresivo";

    /// <summary>Permite revertir transacciones en supervisión.</summary>
    public const string RevertirTransaccion = "d2.revertir_transaccion";

    /// <summary>Permite abrir cuentas de ahorro para socios.</summary>
    public const string AbrirCuentaDeAhorro = "d3.abrir_cuenta_de_ahorro";

    /// <summary>Permite admitir a una persona como socia de la caja.</summary>
    public const string AdmitirSocio = "d3.admitir_socio";

    /// <summary>Permite aplicar órdenes judiciales sobre cuentas de ahorro.</summary>
    public const string AplicarOrdenJudicialAUnaCuenta = "d3.aplicar_orden_judicial_a_una_cuenta";

    /// <summary>Permite registrar la baja o exclusión de un socio.</summary>
    public const string DarDeBajaSocio = "d3.dar_de_baja_socio";

    /// <summary>Permite gestionar liquidación de haberes de socios.</summary>
    public const string LiquidarHaberes = "d3.liquidar_haberes";

    /// <summary>Capacidad para calcular la liquidación de haberes.</summary>
    public const string LiquidarHaberesCalcular = "d3.liquidar_haberes.calcular";

    /// <summary>Capacidad para registrar el pago de liquidación de haberes.</summary>
    public const string LiquidarHaberesPagar = "d3.liquidar_haberes.pagar";

    /// <summary>Permite registrar consentimientos de protección de datos.</summary>
    public const string RegistrarConsentimientoDeDatos = "d3.registrar_consentimiento_de_datos";

    /// <summary>Permite registrar empleados o proveedores y sus vínculos.</summary>
    public const string RegistrarEmpleadoOProveedor = "d3.registrar_empleado_o_proveedor";

    /// <summary>Permite registrar y actualizar personas en el padrón.</summary>
    public const string RegistrarPersona = "d3.registrar_persona";

    /// <summary>Permite registrar multas aplicables a socios.</summary>
    public const string MultarSocio = "d4.multar_socio";

    /// <summary>Permite posesionar dignatarios de órganos de gobierno.</summary>
    public const string PosesionarDignatario = "d4.posesionar_dignatario";

    /// <summary>Permite registrar órganos, sesiones y resoluciones de gobierno.</summary>
    public const string RegistrarSesionYResoluciones = "d4.registrar_sesion_y_resoluciones";

    /// <summary>Permite verificar requisitos reglamentarios de un cargo.</summary>
    public const string VerificarRequisitosDelCargo = "d4.verificar_requisitos_del_cargo";

    /// <summary>Permite analizar la capacidad de pago de solicitudes de crédito.</summary>
    public const string AnalizarCapacidadDePago = "d5.analizar_capacidad_de_pago";

    /// <summary>Permite completar el expediente documental de crédito.</summary>
    public const string CompletarExpedienteDeCredito = "d5.completar_expediente_de_credito";

    /// <summary>Permite conceder un crédito aprobado.</summary>
    public const string ConcederCredito = "d5.conceder_credito";

    /// <summary>Permite desembolsar un crédito concedido.</summary>
    public const string DesembolsarCredito = "d5.desembolsar_credito";

    /// <summary>Permite recibir nuevas solicitudes de crédito.</summary>
    public const string RecibirSolicitudDeCredito = "d5.recibir_solicitud_de_credito";

    /// <summary>Permite resolver solicitudes de crédito en comité.</summary>
    public const string ResolverSolicitudEnComite = "d5.resolver_solicitud_en_comite";

    /// <summary>Capacidad de solo lectura para cobranza y precancelación.</summary>
    public const string CobranzaLectura = "d6.cobranza:lectura";

    /// <summary>Permite gestionar acciones de cobranza y diferimientos.</summary>
    public const string GestionarCobranza = "d6.gestionar_cobranza";

    /// <summary>Permite simular y ejecutar precancelaciones de crédito.</summary>
    public const string PrecancelarCredito = "d6.precancelar_credito";

    /// <summary>Permite registrar garantías y garantes de crédito.</summary>
    public const string RegistrarGarantia = "d6.registrar_garantia";

    /// <summary>Permite calificar otros activos sujetos a riesgo.</summary>
    public const string CalificarOtrosActivosDeRiesgo = "d7.calificar_otros_activos_de_riesgo";

    /// <summary>Permite calificar y provisionar la cartera de crédito.</summary>
    public const string CalificarYProvisionarCartera = "d7.calificar_y_provisionar_cartera";

    /// <summary>Permite registrar castigos de cartera irrecuperable.</summary>
    public const string CastigarCredito = "d7.castigar_credito";

    /// <summary>Permite elaborar informes periódicos de calificación de cartera.</summary>
    public const string ElaborarInformeDeCalificacion = "d7.elaborar_informe_de_calificacion";

    /// <summary>Permite ejecutar el cierre anual y apertura del siguiente ejercicio.</summary>
    public const string CerrarEjercicioYAbrirElSiguiente = "d8.cerrar_ejercicio_y_abrir_el_siguiente";

    /// <summary>Permite cerrar un período contable mensual.</summary>
    public const string CerrarPeriodoContable = "d8.cerrar_periodo_contable";

    /// <summary>Permite registrar correcciones o reversos de asientos contables.</summary>
    public const string CorregirAsiento = "d8.corregir_asiento";

    /// <summary>Permite cuadrar auxiliares con la contabilidad general.</summary>
    public const string CuadrarAuxiliaresConLaContabilidad = "d8.cuadrar_auxiliares_con_la_contabilidad";

    /// <summary>Permite elaborar y dar seguimiento al presupuesto institucional.</summary>
    public const string ElaborarPresupuestoYSeguirSuEjecucion = "d8.elaborar_presupuesto_y_seguir_su_ejecucion";

    /// <summary>Permite liquidar roles de pagos de nómina.</summary>
    public const string LiquidarRolDePagos = "d8.liquidar_rol_de_pagos";

    /// <summary>Permite mantener el plan de cuentas y la matriz contable.</summary>
    public const string MantenerPlanDeCuentasYMatrizContable = "d8.mantener_plan_de_cuentas_y_matriz_contable";

    /// <summary>Permite registrar asientos contables manuales.</summary>
    public const string RegistrarAsientoManual = "d8.registrar_asiento_manual";

    /// <summary>Permite registrar notas contables de débito y crédito.</summary>
    public const string RegistrarNotaDeDebitoODeCredito = "d8.registrar_nota_de_debito_o_de_credito";

    /// <summary>Permite administrar entidades financieras y conciliar cuentas bancarias.</summary>
    public const string ConciliarCuentaBancaria = "d9.conciliar_cuenta_bancaria";

    /// <summary>Permite registrar inversiones institucionales.</summary>
    public const string RegistrarInversion = "d9.registrar_inversion";

    /// <summary>Permite registrar órdenes de ingreso de tesorería.</summary>
    public const string RegistrarOrdenDeIngreso = "d9.registrar_orden_de_ingreso";

    /// <summary>Permite registrar órdenes de pago de tesorería.</summary>
    public const string RegistrarOrdenDePago = "d9.registrar_orden_de_pago";

    /// <summary>Permite configurar estructuras regulatorias de reporte.</summary>
    public const string ConfigurarEstructurasDeReporte = "d10.configurar_estructuras_de_reporte";

    /// <summary>Permite consultar reportes contables complementarios.</summary>
    public const string ConsultarOtrosReportesContables = "d10.consultar_otros_reportes_contables";

    /// <summary>Permite consultar reportes contables básicos.</summary>
    public const string ConsultarReportesContablesBasicos = "d10.consultar_reportes_contables_basicos";

    /// <summary>Permite emitir estados financieros institucionales.</summary>
    public const string EmitirEstadosFinancieros = "d10.emitir_estados_financieros";

    /// <summary>Capacidad de solo lectura en estructuras de reporte.</summary>
    public const string EstructurasReporteLectura = "d10.estructuras_reporte:lectura";

    /// <summary>Permite generar estructuras y registrar su envío manual.</summary>
    public const string GenerarEstructuraYRegistrarSuEnvioManual = "d10.generar_estructura_y_registrar_su_envio_manual";

    /// <summary>Permite analizar alertas de prevención de lavado.</summary>
    public const string AnalizarAlerta = "d11.analizar_alerta";

    /// <summary>Permite aplicar debida diligencia y formularios de licitud.</summary>
    public const string AplicarDebidaDiligencia = "d11.aplicar_debida_diligencia";

    /// <summary>Permite generar reportes RESU y registrar su envío manual.</summary>
    public const string GenerarResuYRegistrarSuEnvioManual = "d11.generar_resu_y_registrar_su_envio_manual";

    /// <summary>Permite generar reportes ROS y registrar su envío manual.</summary>
    public const string GenerarRosYRegistrarSuEnvioManual = "d11.generar_ros_y_registrar_su_envio_manual";

    /// <summary>Permite mantener listas de control, factores y señales de alerta.</summary>
    public const string MantenerListasFactoresYSenalesDeAlerta = "d11.mantener_listas_factores_y_senales_de_alerta";

    /// <summary>Permite registrar plan anual y capacitaciones en prevención.</summary>
    public const string PlanificarYCapacitarEnPrevencion = "d11.planificar_y_capacitar_en_prevencion";

    /// <summary>Permite atender alertas de cumplimiento regulatorio.</summary>
    public const string AtenderAlertasDeCumplimiento = "d12.atender_alertas_de_cumplimiento";

    /// <summary>Permite configurar canales de pago habilitados.</summary>
    public const string ConfigurarCanalesDePago = "d12.configurar_canales_de_pago";

    /// <summary>Permite definir y gestionar productos de ahorro.</summary>
    public const string DefinirProductoDeAhorro = "d12.definir_producto_de_ahorro";

    /// <summary>Permite definir y gestionar productos de crédito.</summary>
    public const string DefinirProductoDeCredito = "d12.definir_producto_de_credito";

    /// <summary>Permite fijar políticas de riesgo y cumplimiento.</summary>
    public const string FijarPoliticasDeRiesgoYCumplimiento = "d12.fijar_politicas_de_riesgo_y_cumplimiento";

    /// <summary>Permite mantener el manual de crédito institucional.</summary>
    public const string MantenerManualDeCredito = "d12.mantener_manual_de_credito";

    /// <summary>Permite registrar normas y obligaciones aplicables.</summary>
    public const string RegistrarNormaYObligaciones = "d12.registrar_norma_y_obligaciones";

    /// <summary>Permite versionar parámetros normativos y feriados.</summary>
    public const string VersionarParametroNormativo = "d12.versionar_parametro_normativo";

    /// <summary>Permite administrar usuarios, roles y asignaciones.</summary>
    public const string AdministrarUsuariosYRoles = "d13.administrar_usuarios_y_roles";

    /// <summary>Permite atender solicitudes de derechos de titulares de datos.</summary>
    public const string AtenderDerechosDelTitular = "d13.atender_derechos_del_titular";

    /// <summary>Permite configurar cajas y tipos de transacción.</summary>
    public const string ConfigurarCajasYTiposDeTransaccion = "d13.configurar_cajas_y_tipos_de_transaccion";

    /// <summary>Permite configurar la institución y sus oficinas.</summary>
    public const string ConfigurarInstitucionYOficinas = "d13.configurar_institucion_y_oficinas";

    /// <summary>Permite desbloquear o dar de baja cuentas de usuario.</summary>
    public const string DesbloquearODarDeBajaAUsuario = "d13.desbloquear_o_dar_de_baja_a_un_usuario";

    /// <summary>Permite gestionar incidentes de seguridad de la información.</summary>
    public const string GestionarIncidenteDeSeguridad = "d13.gestionar_incidente_de_seguridad";

    /// <summary>Permiso base del flujo de inicio de sesión.</summary>
    public const string IniciarSesion = "d13.iniciar_sesion";

    /// <summary>Capacidad de acceso a la pantalla de configuración institucional.</summary>
    public const string InstitucionVer = "d13.institucion.ver";

    /// <summary>Permite mantener catálogos externos y tablas de traducción.</summary>
    public const string MantenerCatalogosExternos = "d13.mantener_catalogos_externos";

    /// <summary>Permite mantener división territorial y tipos de relación.</summary>
    public const string MantenerDivisionTerritorialYTiposDeRelacion = "d13.mantener_division_territorial_y_tipos_de_relacion";

    /// <summary>Capacidad de acceso a la consulta de roles del sistema.</summary>
    public const string RolesVer = "d13.roles.ver";

    /// <summary>Capacidad para cerrar suplencias temporales registradas.</summary>
    public const string SuplenciaCerrar = "d13.suplencia.cerrar";

    /// <summary>Capacidad para registrar nuevas suplencias temporales.</summary>
    public const string SuplenciaRegistrar = "d13.suplencia.registrar";

    /// <summary>Capacidad de acceso a la consulta de usuarios del sistema.</summary>
    public const string UsuariosVer = "d13.usuarios.ver";

    /// <summary>Capacidad de acceso a la pantalla principal de auditorías y hallazgos.</summary>
    public const string AuditoriaInterna = "d14.auditoria_interna";

    /// <summary>Permite planificar y ejecutar auditorías internas.</summary>
    public const string PlanificarYEjecutarAuditoria = "d14.planificar_y_ejecutar_auditoria";

    /// <summary>Permite revisar cartera desde auditoría interna.</summary>
    public const string RevisarCartera = "d14.revisar_cartera";

    /// <summary>Permite dar seguimiento a planes de acción de auditoría.</summary>
    public const string SeguirPlanDeAccion = "d14.seguir_plan_de_accion";

    /// <summary>Permite verificar integridad de bitácora y documentos.</summary>
    public const string VerificarBitacoraYDocumentos = "d14.verificar_bitacora_y_documentos";

    /// <summary>Permite ejecutar capitalización periódica de intereses.</summary>
    public const string CapitalizarIntereses = "d15.capitalizar_intereses";

    /// <summary>Permite ejecutar el devengo diario de intereses.</summary>
    public const string DevengarInteresDiario = "d15.devengar_interes_diario";

    /// <summary>Permite evaluar reglas automáticas de cumplimiento.</summary>
    public const string EvaluarReglasDeCumplimiento = "d15.evaluar_reglas_de_cumplimiento";

    /// <summary>Permite generar mora y debitar cuotas vencidas.</summary>
    public const string GenerarMoraYDebitarCuotasVencidas = "d15.generar_mora_y_debitar_cuotas_vencidas";

    /// <summary>Permite definir productos, abrir cuentas, registrar y liquidar aportaciones patrimoniales.</summary>
    public const string GestionarAportaciones = "d15.gestionar_aportaciones";

    /// <summary>Permite crear fondos institucionales, registrar ingresos y pagar beneficios.</summary>
    public const string GestionarFondos = "d15.gestionar_fondos";

    /// <summary>Permite definir políticas y ejecutar recaudaciones compuestas multi-destino.</summary>
    public const string GestionarRecaudacionCompuesta = "d15.gestionar_recaudacion_compuesta";

    /// <summary>Permite marcar cuentas inactivas conforme a la normativa.</summary>
    public const string MarcarCuentasInactivas = "d15.marcar_cuentas_inactivas";

    /// <summary>Permite reclasificar el grupo institucional de la caja.</summary>
    public const string ReclasificarGrupoDeLaCaja = "d15.reclasificar_grupo_de_la_caja";

    /// <summary>Permite sellar criptográficamente la bitácora de auditoría.</summary>
    public const string SellarBitacora = "d15.sellar_bitacora";

    /// <summary>Permite actualizar versión y migrar la base de datos.</summary>
    public const string ActualizarVersionYMigrarLaBase = "d16.actualizar_version_y_migrar_la_base";

    /// <summary>Permite adjuntar y registrar documentos financieros y versiones firmadas.</summary>
    public const string DocumentosAdjuntar = "documentos.adjuntar";

    /// <summary>Permite consultar expedientes documentales financieros.</summary>
    public const string DocumentosConsultar = "documentos.consultar";

    /// <summary>Construye la capacidad de solo lectura asociada a un permiso funcional.</summary>
    public static string ParaLectura(string permiso) => $"{permiso}:lectura";
}
