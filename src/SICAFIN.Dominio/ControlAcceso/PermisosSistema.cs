using System.Collections.Frozen;

namespace SICAFIN.Dominio.ControlAcceso;

/// <summary>
/// Catálogo ubicuo de permisos de negocio de SICAFIN, desacoplado de prefijos de planificación (<c>dN.*</c>),
/// con resolución bidireccional para compatibilidad con asignaciones históricas en <c>aud_rol_permiso</c>.
/// </summary>
public static class PermisosSistema
{
    // --- Institución y configuración ---
    public const string ConfigurarInstitucion = "institucion.configurar";
    public const string ConfigurarCapacidades = "institucion.configurar_capacidades";
    public const string ConfigurarCajasYTipos = "institucion.configurar_cajas";
    public const string AdministrarUsuariosYRoles = "seguridad.administrar_usuarios";
    public const string SeguridadDesbloquearODarDeBaja = "seguridad.desbloquear_o_dar_de_baja";

    // --- Historial de auditoría (Audit Trail) ---
    public const string AuditoriaConsultar = "auditoria.consultar";
    public const string AuditoriaVerDetalle = "auditoria.ver_detalle";
    public const string AuditoriaExportar = "auditoria.exportar";
    public const string AuditoriaVerificarIntegridad = "auditoria.verificar_integridad";

    // --- Ahorros y ventanilla ---
    public const string AhorrosDepositar = "ahorros.depositar";
    public const string AhorrosRetirar = "ahorros.retirar";
    public const string AhorrosTransferir = "ahorros.transferir";
    public const string CajaAbrirTurno = "caja.abrir_turno";
    public const string CajaCerrarTurno = "caja.cerrar_turno";

    // --- Créditos ---
    public const string CreditosRecibirSolicitud = "creditos.recibir_solicitud";
    public const string CreditosEvaluar = "creditos.evaluar";
    public const string CreditosAprobar = "creditos.aprobar";
    public const string CreditosDesembolsar = "creditos.desembolsar";
    public const string CreditosCobrarCuota = "creditos.cobrar_cuota";

    // --- Socios ---
    public const string SociosRegistrarPersona = "socios.registrar_persona";
    public const string SociosAdmitir = "socios.admitir";
    public const string SociosDarDeBaja = "socios.dar_de_baja";
    public const string SociosLiquidarHaberes = "socios.liquidar_haberes";

    // --- Contabilidad ---
    public const string ContabilidadRegistrarAsiento = "contabilidad.registrar_asiento";
    public const string ContabilidadCerrarPeriodo = "contabilidad.cerrar_periodo";
    public const string ContabilidadCerrarEjercicio = "contabilidad.cerrar_ejercicio";
    public const string ContabilidadPresupuesto = "contabilidad.presupuesto";
    public const string ContabilidadNomina = "contabilidad.nomina";

    // --- Aportaciones, Fondos y Recaudación ---
    public const string AportacionesGestionar = "aportaciones.gestionar";
    public const string FondosGestionar = "fondos.gestionar";
    public const string RecaudacionGestionar = "recaudacion.gestionar";

    // --- Documentos ---
    public const string DocumentosAdjuntar = "documentos.adjuntar";
    public const string DocumentosConsultar = "documentos.consultar";

    /// <summary>Rol semilla pensado para cajas de ahorro con operación unipersonal o integral.</summary>
    public const string RolOperadorIntegral = "OPERADOR_INTEGRAL";

    private static readonly FrozenDictionary<string, string> UbicuoALegado =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [ConfigurarInstitucion] = "d13.configurar_institucion_y_oficinas",
            [ConfigurarCajasYTipos] = "d13.configurar_cajas_y_tipos_de_transaccion",
            [AdministrarUsuariosYRoles] = "d13.administrar_usuarios_y_roles",
            [SeguridadDesbloquearODarDeBaja] = Usuario.PermisoDesbloquearODarDeBaja,
            [AuditoriaVerificarIntegridad] = "d14.verificar_bitacora_y_documentos",
            [AhorrosDepositar] = "d1.depositar_ahorro",
            [AhorrosRetirar] = "d1.retirar_ahorro",
            [AhorrosTransferir] = "d1.transferir_entre_cuentas",
            [CajaAbrirTurno] = "d1.abrir_turno",
            [CajaCerrarTurno] = "d1.cerrar_turno_con_arqueo",
            [CreditosRecibirSolicitud] = "d5.recibir_solicitud_de_credito",
            [CreditosEvaluar] = "d5.evaluar_capacidad_de_pago",
            [CreditosAprobar] = "d5.resolver_solicitud_en_comite",
            [CreditosDesembolsar] = "d5.desembolsar_credito",
            [CreditosCobrarCuota] = "d1.cobrar_cuota_de_credito",
            [SociosRegistrarPersona] = "d3.registrar_persona",
            [SociosAdmitir] = "d3.admitir_socio",
            [SociosDarDeBaja] = "d3.dar_de_baja_socio",
            [SociosLiquidarHaberes] = "d3.liquidar_haberes",
            [ContabilidadRegistrarAsiento] = "d8.registrar_asiento_manual",
            [ContabilidadCerrarPeriodo] = "d8.cerrar_periodo_contable",
            [ContabilidadCerrarEjercicio] = "d8.cerrar_ejercicio_y_abrir_el_siguiente",
            [ContabilidadPresupuesto] = "d8.elaborar_presupuesto_y_seguir_ejecucion",
            [ContabilidadNomina] = "d8.liquidar_rol_de_pagos",
            [AportacionesGestionar] = "d15.gestionar_aportaciones",
            [FondosGestionar] = "d15.gestionar_fondos",
            [RecaudacionGestionar] = "d15.gestionar_recaudacion_compuesta",
        }.ToFrozenDictionary(StringComparer.Ordinal);

    private static readonly FrozenDictionary<string, string> LegadoAUbicuo =
        UbicuoALegado.ToDictionary(par => par.Value, par => par.Key, StringComparer.Ordinal)
            .ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>
    /// Devuelve el permiso solicitado y, si existe, su equivalente legado/ubicuo para evaluación
    /// uniforme durante la transición de permisos sin romper bases migradas.
    /// </summary>
    public static IReadOnlyList<string> ExpandirEquivalentes(string permiso)
    {
        if (string.IsNullOrWhiteSpace(permiso))
        {
            return [];
        }

        if (UbicuoALegado.TryGetValue(permiso, out var legado))
        {
            return [permiso, legado];
        }

        if (LegadoAUbicuo.TryGetValue(permiso, out var ubicuo))
        {
            return [permiso, ubicuo];
        }

        return [permiso];
    }
}
