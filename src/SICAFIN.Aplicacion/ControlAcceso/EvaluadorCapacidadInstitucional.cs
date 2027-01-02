using System.Collections.Frozen;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Institucion;

namespace SICAFIN.Aplicacion.ControlAcceso;

/// <summary>
/// Política centralizada de evaluación de capacidades institucionales habilitadas.
/// Evita condicionales dispersos en servicios o pantallas y filtra las capacidades de sesión
/// según el estado configurado de cada módulo.
/// </summary>
public sealed class EvaluadorCapacidadInstitucional
{
    private static readonly FrozenDictionary<string, string> CapacidadPorPermiso =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // Presupuesto (deshabilitado por defecto)
            ["d8.elaborar_presupuesto_y_seguir_su_ejecucion"] = CodigosCapacidad.Presupuesto,
            ["d8.elaborar_presupuesto_y_seguir_ejecucion"] = CodigosCapacidad.Presupuesto,
            ["contabilidad.presupuesto"] = CodigosCapacidad.Presupuesto,

            // Nómina (deshabilitada por defecto)
            ["d8.liquidar_rol_de_pagos"] = CodigosCapacidad.Nomina,
            ["contabilidad.nomina"] = CodigosCapacidad.Nomina,

            // Gobierno administrativo (externo/deshabilitado por defecto)
            ["d4.registrar_sesion_y_resoluciones"] = CodigosCapacidad.Gobierno,
            ["d4.posesionar_dignatario"] = CodigosCapacidad.Gobierno,
            ["d4.verificar_requisitos_del_cargo"] = CodigosCapacidad.Gobierno,
            ["d4.multar_socio"] = CodigosCapacidad.Gobierno,

            // Auditoría interna administrativa (externa/deshabilitada por defecto)
            ["d14.auditoria_interna"] = CodigosCapacidad.AuditoriaInterna,
            ["d14.planificar_y_ejecutar_auditoria"] = CodigosCapacidad.AuditoriaInterna,
            ["d14.seguir_plan_de_accion"] = CodigosCapacidad.AuditoriaInterna,
            ["d14.revisar_cartera"] = CodigosCapacidad.AuditoriaInterna,
            ["d14.verificar_bitacora_y_documentos"] = CodigosCapacidad.AuditoriaInterna,

            // Gestión normativa administrativa (externa/deshabilitada por defecto)
            ["d12.registrar_norma_y_obligaciones"] = CodigosCapacidad.GestionNormativa,
            ["d12.versionar_parametro_normativo"] = CodigosCapacidad.GestionNormativa,
            ["d12.atender_alertas_de_cumplimiento"] = CodigosCapacidad.GestionNormativa,

            // Prevención de lavado de activos (configurable)
            ["d11.analizar_alerta"] = CodigosCapacidad.PrevencionLavado,
            ["d11.aplicar_debida_diligencia"] = CodigosCapacidad.PrevencionLavado,
            ["d11.control_lavado_en_efectivo"] = CodigosCapacidad.PrevencionLavado,
            ["d11.generar_resu_y_registrar_su_envio_manual"] = CodigosCapacidad.PrevencionLavado,
            ["d11.generar_ros_y_registrar_su_envio_manual"] = CodigosCapacidad.PrevencionLavado,
            ["d11.mantener_listas_factores_y_senales_de_alerta"] = CodigosCapacidad.PrevencionLavado,
            ["d11.planificar_y_capacitar_en_prevencion"] = CodigosCapacidad.PrevencionLavado,

            // Capacidades financieras configurables
            ["d15.gestionar_aportaciones"] = CodigosCapacidad.Aportaciones,
            ["aportaciones.gestionar"] = CodigosCapacidad.Aportaciones,
            ["d15.gestionar_fondos"] = CodigosCapacidad.FondosInstitucionales,
            ["fondos.gestionar"] = CodigosCapacidad.FondosInstitucionales,
            ["d6.registrar_garantia"] = CodigosCapacidad.Garantias,
            ["d9.registrar_inversion"] = CodigosCapacidad.Inversiones,
            ["d6.gestionar_cobranza"] = CodigosCapacidad.Cobranza,
            ["d6.cobranza:lectura"] = CodigosCapacidad.Cobranza,
        }.ToFrozenDictionary(StringComparer.Ordinal);

    private readonly ICapacidadInstitucionalRepositorio _repositorio;
    private readonly TimeProvider _reloj;

    /// <summary>Crea el evaluador sobre el repositorio de capacidades institucionales.</summary>
    public EvaluadorCapacidadInstitucional(
        ICapacidadInstitucionalRepositorio repositorio,
        TimeProvider? reloj = null)
    {
        ArgumentNullException.ThrowIfNull(repositorio);
        _repositorio = repositorio;
        _reloj = reloj ?? TimeProvider.System;
    }

    /// <summary>
    /// Exige que la capacidad esté activa en modalidad interna y vigente en la fecha institucional actual.
    /// </summary>
    public Task<Resultado> ExigirOperacionPermitida(string codigoCapacidad, CancellationToken ct = default) =>
        ExigirOperacionPermitida(codigoCapacidad, FechaInstitucionalActual(), ct);

    /// <summary>
    /// Exige que la capacidad esté activa en modalidad interna y vigente para la <paramref name="fechaOperativa"/> indicada.
    /// </summary>
    public async Task<Resultado> ExigirOperacionPermitida(
        string codigoCapacidad,
        DateOnly? fechaOperativa,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigoCapacidad);
        var capacidad = await _repositorio.ObtenerPorCodigo(codigoCapacidad, ct).ConfigureAwait(false);
        if (capacidad is null)
        {
            return Error.Funcional(
                "E-INS-CAPACIDAD-DESCONOCIDA",
                $"La capacidad institucional '{codigoCapacidad}' no se encuentra registrada.");
        }

        var fechaEvaluacion = fechaOperativa ?? FechaInstitucionalActual();
        if (!capacidad.PermiteOperacionEscrituraEn(fechaEvaluacion))
        {
            return Error.Funcional(
                "E-INS-CAPACIDAD-DESHABILITADA",
                $"La capacidad '{capacidad.Nombre}' no está habilitada para operaciones en {fechaEvaluacion:yyyy-MM-dd} (estado: {capacidad.Estado}, modalidad: {capacidad.Modalidad}, vigencia desde: {capacidad.VigenteDesde:yyyy-MM-dd}).");
        }

        return Resultado.Exito();
    }

    /// <summary>
    /// Exige que la capacidad permita al menos consulta y esté vigente en la fecha institucional actual.
    /// </summary>
    public Task<Resultado> ExigirConsultaPermitida(string codigoCapacidad, CancellationToken ct = default) =>
        ExigirConsultaPermitida(codigoCapacidad, FechaInstitucionalActual(), ct);

    /// <summary>
    /// Exige que la capacidad permita al menos consulta y esté vigente para la <paramref name="fechaOperativa"/> indicada.
    /// </summary>
    public async Task<Resultado> ExigirConsultaPermitida(
        string codigoCapacidad,
        DateOnly? fechaOperativa,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigoCapacidad);
        var capacidad = await _repositorio.ObtenerPorCodigo(codigoCapacidad, ct).ConfigureAwait(false);
        if (capacidad is null)
        {
            return Error.Funcional(
                "E-INS-CAPACIDAD-DESCONOCIDA",
                $"La capacidad institucional '{codigoCapacidad}' no se encuentra registrada.");
        }

        var fechaEvaluacion = fechaOperativa ?? FechaInstitucionalActual();
        if (!capacidad.PermiteConsultaEn(fechaEvaluacion))
        {
            return Error.Funcional(
                "E-INS-CAPACIDAD-DESHABILITADA",
                $"La capacidad '{capacidad.Nombre}' se encuentra deshabilitada o fuera de vigencia en {fechaEvaluacion:yyyy-MM-dd}.");
        }

        return Resultado.Exito();
    }

    private DateOnly FechaInstitucionalActual() =>
        DateOnly.FromDateTime(_reloj.GetUtcNow().ToOffset(TimeSpan.FromHours(-5)).DateTime);

    /// <summary>
    /// Valida transversalmente si un permiso funcional pertenece a una capacidad institucional habilitada y vigente.
    /// Si el permiso pertenece al núcleo esencial (no mapeado a una capacidad deshabilitable), retorna éxito.
    /// </summary>
    public Task<Resultado> ExigirPermisoHabilitadoPorCapacidad(
        string permiso,
        DateOnly? fechaOperativa = null,
        bool soloLectura = false,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(permiso);
        if (!CapacidadPorPermiso.TryGetValue(permiso, out var codigoCapacidad))
        {
            return Task.FromResult(Resultado.Exito());
        }

        return soloLectura
            ? ExigirConsultaPermitida(codigoCapacidad, fechaOperativa, ct)
            : ExigirOperacionPermitida(codigoCapacidad, fechaOperativa, ct);
    }

    /// <summary>
    /// Filtra las capacidades de interfaz de una sesión eliminando las correspondientes a
    /// capacidades institucionales deshabilitadas o fuera de vigencia, o convirtiéndolas en solo lectura cuando aplica.
    /// </summary>
    public static IReadOnlyList<string> FiltrarCapacidadesSesion(
        IReadOnlyCollection<string> capacidadesSesion,
        IReadOnlyList<CapacidadInstitucional> capacidadesInstitucion,
        DateOnly? fechaOperativa = null)
    {
        ArgumentNullException.ThrowIfNull(capacidadesSesion);
        ArgumentNullException.ThrowIfNull(capacidadesInstitucion);

        if (capacidadesInstitucion.Count == 0)
        {
            return [.. capacidadesSesion];
        }

        var porCodigo = capacidadesInstitucion.ToDictionary(c => c.Codigo, StringComparer.OrdinalIgnoreCase);
        var resultado = new HashSet<string>(StringComparer.Ordinal);

        foreach (var cap in capacidadesSesion)
        {
            var esLectura = cap.EndsWith(":lectura", StringComparison.Ordinal);
            var basePermiso = esLectura ? cap[..^":lectura".Length] : cap;

            if (!CapacidadPorPermiso.TryGetValue(cap, out var codigoCapacidad)
                && !CapacidadPorPermiso.TryGetValue(basePermiso, out codigoCapacidad))
            {
                resultado.Add(cap);
                continue;
            }

            if (!porCodigo.TryGetValue(codigoCapacidad, out var estadoCapacidad))
            {
                resultado.Add(cap);
                continue;
            }

            var permiteEscritura = fechaOperativa is { } fecha
                ? estadoCapacidad.PermiteOperacionEscrituraEn(fecha)
                : estadoCapacidad.PermiteOperacionEscritura;
            var permiteConsulta = fechaOperativa is { } fechaConsulta
                ? estadoCapacidad.PermiteConsultaEn(fechaConsulta)
                : estadoCapacidad.PermiteConsulta;

            if (permiteEscritura)
            {
                resultado.Add(cap);
            }
            else if (permiteConsulta)
            {
                resultado.Add(esLectura ? cap : EvaluadorCapacidadesSesion.ParaLectura(basePermiso));
            }
            // Si está DESHABILITADA / NO_CONFIGURADA / CONFIGURACION o fuera de vigencia, se omite por completo de la sesión UI.
        }

        return [.. resultado.OrderBy(static c => c, StringComparer.Ordinal)];
    }
}
