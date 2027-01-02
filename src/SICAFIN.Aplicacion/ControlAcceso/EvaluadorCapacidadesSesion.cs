using System.Collections.Frozen;

using SICAFIN.Dominio.ControlAcceso;

namespace SICAFIN.Aplicacion.ControlAcceso;

/// <summary>
/// Fuente única de verdad en aplicación para proyectar capacidades efectivas del escritorio
/// a partir de los roles y permisos vigentes del usuario autenticado.
/// </summary>
public static class EvaluadorCapacidadesSesion
{
    private const string RolAdministrador = "ADMINISTRADOR_SISTEMA";
    private const string RolAuditor = "AUDITOR";
    private const string RolRepresentante = "REPRESENTANTE_LEGAL";
    private const string RolSecretario = "SECRETARIO";
    private const string RolCajero = "CAJERO";
    private const string RolSupervisor = "SUPERVISOR";
    private const string RolOficialCredito = "OFICIAL_CREDITO";
    private const string RolContador = "CONTADOR";
    private const string RolOficialCumplimiento = "OFICIAL_CUMPLIMIENTO";

    /// <summary>Capacidad de acceso a la pantalla principal de auditorías y hallazgos.</summary>
    public const string AuditoriaInterna = "d14.auditoria_interna";

    /// <summary>Capacidad de acceso a la configuración institucional de la caja y oficinas.</summary>
    public const string InstitucionVer = "d13.institucion.ver";

    /// <summary>Capacidad de acceso de consulta a la gestión de usuarios.</summary>
    public const string UsuariosVer = "d13.usuarios.ver";

    /// <summary>Capacidad de acceso de consulta al catálogo de roles y permisos.</summary>
    public const string RolesVer = "d13.roles.ver";

    /// <summary>Capacidad para registrar nuevas suplencias temporales.</summary>
    public const string SuplenciaRegistrar = "d13.suplencia.registrar";

    /// <summary>Capacidad para cerrar o consultar el cierre de suplencias vigentes.</summary>
    public const string SuplenciaCerrar = "d13.suplencia.cerrar";

    /// <summary>Capacidad para calcular liquidación de haberes de un socio.</summary>
    public const string LiquidarHaberesCalcular = "d3.liquidar_haberes.calcular";

    /// <summary>Capacidad para registrar el pago de una liquidación de haberes.</summary>
    public const string LiquidarHaberesPagar = "d3.liquidar_haberes.pagar";

    /// <summary>Capacidad de solo lectura en cobranza y precancelación.</summary>
    public const string CobranzaLectura = "d6.cobranza:lectura";

    /// <summary>Capacidad de solo lectura en estructuras de reporte.</summary>
    public const string EstructurasReporteLectura = "d10.estructuras_reporte:lectura";

    private static readonly FrozenSet<string> RolesInstitucionales =
        FrozenSet.ToFrozenSet(
            [
                RolAdministrador,
                RolAuditor,
                RolRepresentante,
                RolSecretario,
                RolCajero,
                RolSupervisor,
                RolOficialCredito,
                RolContador,
                RolOficialCumplimiento,
            ],
            StringComparer.Ordinal);

    private static readonly FrozenSet<string> PermisosAuditablesSoloLectura =
        FrozenSet.ToFrozenSet(
            [
                "d11.analizar_alerta",
                "d11.generar_ros_y_registrar_su_envio_manual",
                "d11.generar_resu_y_registrar_su_envio_manual",
                "d11.planificar_y_capacitar_en_prevencion",
                "d13.gestionar_incidente_de_seguridad",
                "d12.configurar_canales_de_pago",
                "d12.versionar_parametro_normativo",
            ],
            StringComparer.Ordinal);

    private static readonly FrozenSet<string> PermisosOperacionCualquierNoAuditor =
        FrozenSet.ToFrozenSet(
            [
                "d2.revertir_transaccion",
                "d2.anular_desembolso",
                "d10.consultar_reportes_contables_basicos",
                "d10.consultar_otros_reportes_contables",
                "d10.emitir_estados_financieros",
                "d10.configurar_estructuras_de_reporte",
                "d10.generar_estructura_y_registrar_su_envio_manual",
            ],
            StringComparer.Ordinal);

    private static readonly FrozenDictionary<string, FrozenSet<string>> PermisosPorRolFijo =
        new Dictionary<string, FrozenSet<string>>(StringComparer.Ordinal)
        {
            [RolCajero] = FrozenSet.ToFrozenSet(
                [
                    "d1.abrir_turno",
                    "d1.cerrar_turno_con_arqueo",
                    "d1.depositar_ahorro",
                    "d1.retirar_ahorro",
                    "d1.transferir_entre_cuentas",
                    "d1.cobrar_cuota_de_credito",
                    "d1.cobrar_cargo_del_socio",
                    "d1.mover_efectivo_con_la_boveda",
                    "d3.liquidar_haberes",
                    "d6.precancelar_credito",
                    "d9.registrar_orden_de_pago",
                    "d9.registrar_orden_de_ingreso",
                    "d15.gestionar_aportaciones",
                    "d15.gestionar_fondos",
                    "d15.gestionar_recaudacion_compuesta",
                ],
                StringComparer.Ordinal),
            [RolSupervisor] = FrozenSet.ToFrozenSet(
                [
                    "d2.aprobar_operacion_con_doble_firma",
                    "d2.hacer_arqueo_sorpresivo",
                ],
                StringComparer.Ordinal),
            [RolSecretario] = FrozenSet.ToFrozenSet(
                [
                    "d3.registrar_persona",
                    "d3.admitir_socio",
                    "d3.dar_de_baja_socio",
                    "d3.liquidar_haberes",
                    "d3.registrar_consentimiento_de_datos",
                    "d3.registrar_empleado_o_proveedor",
                    "d3.abrir_cuenta_de_ahorro",
                    "d4.registrar_sesion_y_resoluciones",
                    "d4.posesionar_dignatario",
                    "d4.verificar_requisitos_del_cargo",
                    "d4.multar_socio",
                ],
                StringComparer.Ordinal),
            [RolRepresentante] = FrozenSet.ToFrozenSet(
                [
                    "d3.aplicar_orden_judicial_a_una_cuenta",
                    "d12.definir_producto_de_ahorro",
                    "d12.definir_producto_de_credito",
                    "d12.configurar_canales_de_pago",
                    "d12.mantener_manual_de_credito",
                    "d12.versionar_parametro_normativo",
                    "d12.fijar_politicas_de_riesgo_y_cumplimiento",
                    "d12.registrar_norma_y_obligaciones",
                    "d12.atender_alertas_de_cumplimiento",
                ],
                StringComparer.Ordinal),
            [RolOficialCredito] = FrozenSet.ToFrozenSet(
                [
                    "d5.recibir_solicitud_de_credito",
                    "d5.completar_expediente_de_credito",
                    "d5.analizar_capacidad_de_pago",
                    "d5.resolver_solicitud_en_comite",
                    "d5.conceder_credito",
                    "d5.desembolsar_credito",
                    "d6.registrar_garantia",
                    "d6.gestionar_cobranza",
                    "d6.precancelar_credito",
                ],
                StringComparer.Ordinal),
            [RolContador] = FrozenSet.ToFrozenSet(
                [
                    "d7.calificar_y_provisionar_cartera",
                    "d7.calificar_otros_activos_de_riesgo",
                    "d7.elaborar_informe_de_calificacion",
                    "d7.castigar_credito",
                    "d8.mantener_plan_de_cuentas_y_matriz_contable",
                    "d8.registrar_asiento_manual",
                    "d8.corregir_asiento",
                    "d8.cuadrar_auxiliares_con_la_contabilidad",
                    "d8.cerrar_periodo_contable",
                    "d8.cerrar_ejercicio_y_abrir_el_siguiente",
                    "d8.liquidar_rol_de_pagos",
                    "d8.elaborar_presupuesto_y_seguir_su_ejecucion",
                    "d8.registrar_nota_de_debito_o_de_credito",
                    "d9.conciliar_cuenta_bancaria",
                    "d9.registrar_inversion",
                    "d15.gestionar_aportaciones",
                    "d15.gestionar_fondos",
                    "d15.gestionar_recaudacion_compuesta",
                ],
                StringComparer.Ordinal),
            [RolOficialCumplimiento] = FrozenSet.ToFrozenSet(
                [
                    "d11.aplicar_debida_diligencia",
                    "d11.analizar_alerta",
                    "d11.generar_ros_y_registrar_su_envio_manual",
                    "d11.generar_resu_y_registrar_su_envio_manual",
                    "d11.planificar_y_capacitar_en_prevencion",
                    "d11.mantener_listas_factores_y_senales_de_alerta",
                ],
                StringComparer.Ordinal),
            [RolAdministrador] = FrozenSet.ToFrozenSet(
                [
                    "d13.atender_derechos_del_titular",
                    "d13.gestionar_incidente_de_seguridad",
                    "d13.administrar_usuarios_y_roles",
                    "d13.desbloquear_o_dar_de_baja_a_un_usuario",
                    "d13.configurar_institucion_y_oficinas",
                    "d13.configurar_cajas_y_tipos_de_transaccion",
                    "d13.mantener_division_territorial_y_tipos_de_relacion",
                    "d13.mantener_catalogos_externos",
                    "institucion.configurar_capacidades",
                    "auditoria.consultar",
                    "auditoria.ver_detalle",
                    "auditoria.exportar",
                    "auditoria.verificar_integridad",
                    "d15.sellar_bitacora",
                    "d15.marcar_cuentas_inactivas",
                    "d15.reclasificar_grupo_de_la_caja",
                    "d15.evaluar_reglas_de_cumplimiento",
                    "d15.devengar_interes_diario",
                    "d15.capitalizar_intereses",
                    "d15.generar_mora_y_debitar_cuotas_vencidas",
                    "d16.actualizar_version_y_migrar_la_base",
                ],
                StringComparer.Ordinal),
        }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Construye la capacidad de solo lectura asociada a un permiso funcional.</summary>
    public static string ParaLectura(string permiso) => $"{permiso}:lectura";

    /// <summary>Calcula el conjunto ordenado y sin duplicados de capacidades de interfaz.</summary>
    public static IReadOnlyList<string> Calcular(
        IReadOnlyCollection<string> roles,
        IReadOnlyCollection<string> permisos)
    {
        ArgumentNullException.ThrowIfNull(roles);
        ArgumentNullException.ThrowIfNull(permisos);

        var capacidades = new HashSet<string>(StringComparer.Ordinal);
        var esAuditor = roles.Contains(RolAuditor, StringComparer.Ordinal);

        if (esAuditor)
        {
            AgregarCapacidadesAuditor(roles, permisos, capacidades);
        }
        else
        {
            AgregarCapacidadesOperativas(roles, permisos, capacidades);
        }

        return [.. capacidades.OrderBy(static c => c, StringComparer.Ordinal)];
    }

    private static void AgregarCapacidadesAuditor(
        IReadOnlyCollection<string> roles,
        IReadOnlyCollection<string> permisos,
        HashSet<string> capacidades)
    {
        if (roles.Count == 1)
        {
            capacidades.Add(AuditoriaInterna);
            foreach (var permiso in permisos)
            {
                if (permiso.StartsWith("d14.", StringComparison.Ordinal))
                {
                    capacidades.Add(permiso);
                }
            }
        }

        capacidades.Add(CobranzaLectura);
        capacidades.Add(EstructurasReporteLectura);

        foreach (var permiso in permisos)
        {
            if (permiso is "d10.consultar_reportes_contables_basicos"
                or "d10.consultar_otros_reportes_contables"
                or PermisosSistema.AuditoriaConsultar
                or PermisosSistema.AuditoriaVerDetalle
                or PermisosSistema.AuditoriaExportar
                or PermisosSistema.AuditoriaVerificarIntegridad)
            {
                capacidades.Add(permiso);
            }

            if (PermisosAuditablesSoloLectura.Contains(permiso))
            {
                capacidades.Add(ParaLectura(permiso));
            }
        }
    }

    private static void AgregarCapacidadesOperativas(
        IReadOnlyCollection<string> roles,
        IReadOnlyCollection<string> permisos,
        HashSet<string> capacidades)
    {
        var tieneSoloRolesFijos = roles.Count > 0 && roles.All(RolesInstitucionales.Contains);

        foreach (var permiso in permisos)
        {
            if (permiso.StartsWith("d14.", StringComparison.Ordinal))
            {
                continue;
            }

            var autorizado = !tieneSoloRolesFijos
                || PermisosOperacionCualquierNoAuditor.Contains(permiso)
                || roles.Any(rol => PermisosPorRolFijo.TryGetValue(rol, out var permitidos) && permitidos.Contains(permiso));

            if (!autorizado)
            {
                continue;
            }

            capacidades.Add(permiso);

            if (string.Equals(permiso, "d3.liquidar_haberes", StringComparison.Ordinal))
            {
                capacidades.Add(LiquidarHaberesPagar);
                if (!tieneSoloRolesFijos || roles.Contains(RolSecretario, StringComparer.Ordinal))
                {
                    capacidades.Add(LiquidarHaberesCalcular);
                }
            }
        }

        if (roles.Contains(RolAdministrador, StringComparer.Ordinal))
        {
            capacidades.Add(InstitucionVer);
            capacidades.Add(UsuariosVer);
            capacidades.Add(RolesVer);
            capacidades.Add(SuplenciaCerrar);
        }

        if (roles.Contains(RolRepresentante, StringComparer.Ordinal))
        {
            capacidades.Add(SuplenciaRegistrar);
            capacidades.Add(SuplenciaCerrar);
        }

        if (roles.Contains(RolContador, StringComparer.Ordinal))
        {
            capacidades.Add(EstructurasReporteLectura);
        }

        if (!tieneSoloRolesFijos && permisos.Contains("d13.administrar_usuarios_y_roles", StringComparer.Ordinal))
        {
            capacidades.Add(UsuariosVer);
            capacidades.Add(RolesVer);
            capacidades.Add(SuplenciaRegistrar);
            capacidades.Add(SuplenciaCerrar);
        }

        if (!tieneSoloRolesFijos && permisos.Contains("d13.configurar_institucion_y_oficinas", StringComparer.Ordinal))
        {
            capacidades.Add(InstitucionVer);
        }
    }
}
