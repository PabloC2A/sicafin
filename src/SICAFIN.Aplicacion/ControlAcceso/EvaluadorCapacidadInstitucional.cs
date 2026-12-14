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

            // Auditoría interna administrativa (externa/deshabilitada por defecto)
            ["d14.auditoria_interna"] = CodigosCapacidad.AuditoriaInterna,
            ["d14.planificar_y_ejecutar_auditoria"] = CodigosCapacidad.AuditoriaInterna,
            ["d14.seguir_plan_de_accion"] = CodigosCapacidad.AuditoriaInterna,
            ["d14.revisar_cartera"] = CodigosCapacidad.AuditoriaInterna,

            // Gestión normativa administrativa (externa/deshabilitada por defecto)
            ["d12.registrar_norma_y_obligaciones"] = CodigosCapacidad.GestionNormativa,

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

    /// <summary>Crea el evaluador sobre el repositorio de capacidades institucionales.</summary>
    public EvaluadorCapacidadInstitucional(ICapacidadInstitucionalRepositorio repositorio)
    {
        ArgumentNullException.ThrowIfNull(repositorio);
        _repositorio = repositorio;
    }

    /// <summary>Exige que la capacidad esté activa en modalidad interna para permitir operaciones de escritura.</summary>
    public async Task<Resultado> ExigirOperacionPermitida(string codigoCapacidad, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigoCapacidad);
        var capacidad = await _repositorio.ObtenerPorCodigo(codigoCapacidad, ct).ConfigureAwait(false);
        if (capacidad is null)
        {
            return Error.Funcional(
                "E-INS-CAPACIDAD-DESCONOCIDA",
                $"La capacidad institucional '{codigoCapacidad}' no se encuentra registrada.");
        }

        if (!capacidad.PermiteOperacionEscritura)
        {
            return Error.Funcional(
                "E-INS-CAPACIDAD-DESHABILITADA",
                $"La capacidad '{capacidad.Nombre}' no está habilitada para operaciones (estado: {capacidad.Estado}, modalidad: {capacidad.Modalidad}).");
        }

        return Resultado.Exito();
    }

    /// <summary>Exige que la capacidad permita al menos consulta (Activa, EnLiquidacion o SoloConsulta).</summary>
    public async Task<Resultado> ExigirConsultaPermitida(string codigoCapacidad, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigoCapacidad);
        var capacidad = await _repositorio.ObtenerPorCodigo(codigoCapacidad, ct).ConfigureAwait(false);
        if (capacidad is null)
        {
            return Error.Funcional(
                "E-INS-CAPACIDAD-DESCONOCIDA",
                $"La capacidad institucional '{codigoCapacidad}' no se encuentra registrada.");
        }

        if (!capacidad.PermiteConsulta)
        {
            return Error.Funcional(
                "E-INS-CAPACIDAD-DESHABILITADA",
                $"La capacidad '{capacidad.Nombre}' se encuentra deshabilitada para la institución.");
        }

        return Resultado.Exito();
    }

    /// <summary>
    /// Filtra las capacidades de interfaz de una sesión eliminando las correspondientes a
    /// capacidades institucionales deshabilitadas o convirtiéndolas en solo lectura cuando aplica.
    /// </summary>
    public static IReadOnlyList<string> FiltrarCapacidadesSesion(
        IReadOnlyCollection<string> capacidadesSesion,
        IReadOnlyList<CapacidadInstitucional> capacidadesInstitucion)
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

            if (estadoCapacidad.PermiteOperacionEscritura)
            {
                resultado.Add(cap);
            }
            else if (estadoCapacidad.PermiteConsulta)
            {
                resultado.Add(esLectura ? cap : EvaluadorCapacidadesSesion.ParaLectura(basePermiso));
            }
            // Si está DESHABILITADA / NO_CONFIGURADA / CONFIGURACION, se omite por completo de la sesión UI.
        }

        return [.. resultado.OrderBy(static c => c, StringComparer.Ordinal)];
    }
}
