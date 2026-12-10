using System.Text.Json;
using SICAFIN.Contratos.Comun;

namespace SICAFIN.Escritorio.Servicios;

/// <summary>Entidad de dominio verificable mediante consulta de comprobante de comando.</summary>
public enum EntidadComando
{
    /// <summary>Caja operativa o fondo de oficina.</summary>
    Caja,

    /// <summary>Tipo de transacción del catálogo institucional.</summary>
    TipoTransaccion,

    /// <summary>Nivel de jerarquía normativa de referencia.</summary>
    JerarquiaNormativa,

    /// <summary>Política de retención documental.</summary>
    PoliticaRetencion,

    /// <summary>Lista de control de prevención de lavado.</summary>
    ListaControl,

    /// <summary>Factor de riesgo de prevención de lavado.</summary>
    FactorRiesgo,

    /// <summary>Señal de alerta de prevención de lavado.</summary>
    SenalAlerta,

    /// <summary>Producto financiero de ahorro.</summary>
    ProductoAhorro,

    /// <summary>Tasa nominal de un producto de ahorro.</summary>
    TasaAhorro,

    /// <summary>Cuenta del plan contable institucional.</summary>
    PlanCuentas,

    /// <summary>Regla de la matriz contable institucional.</summary>
    MatrizContable,

    /// <summary>Concepto del catálogo de nómina.</summary>
    ConceptoNomina,

    /// <summary>Sesión de un órgano de gobierno institucional.</summary>
    SesionOrgano,

    /// <summary>Resolución adoptada por un órgano de gobierno institucional.</summary>
    ResolucionOrgano,
}

/// <summary>
/// Capa anticorrupción que consulta el estado de un comando idempotente en el servidor y
/// deserializa su comprobante persistido, aislando a los ViewModels de los detalles internos del protocolo.
///</summary>
public static class VerificadorComprobanteComando
{
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Consulta el estado de un comando y, si corresponde a la operación y entidad esperadas,
    /// deserializa el comprobante JSON devuelto por el servidor.
    ///</summary>
    public static async Task<(ConsultaEstadoComandoRespuesta Estado, TRecibo? Recibo)?> ConsultarComprobanteAsync<TRecibo>(
        CanalServicio canal,
        Guid comandoId,
        string operacionEsperada,
        EntidadComando entidadEsperada,
        TimeSpan plazo,
        CancellationToken ct)
        where TRecibo : class
    {
        ArgumentNullException.ThrowIfNull(canal);

        using var llamada = canal.Cliente<ServicioComun.ServicioComunClient>().ConsultarEstadoComandoAsync(
            new ConsultaEstadoComandoSolicitud { ComandoId = new ComandoId { Valor = comandoId.ToString("D") } },
            deadline: canal.CalcularPlazoUtc(plazo),
            cancellationToken: ct);
        var estado = await llamada.ResponseAsync.ConfigureAwait(false);
        if (!estado.Encontrado
            || estado.Error is not null
            || !string.Equals(estado.Operacion, operacionEsperada, StringComparison.Ordinal)
            || !string.Equals(estado.EntidadTabla, CodigoProtocoloEntidad(entidadEsperada), StringComparison.Ordinal))
        {
            return null;
        }

        return (estado, IntentarDeserializar<TRecibo>(estado.ResultadoJson));
    }

    /// <summary>
    /// Consulta el estado crudo de un comando verificando coincidencia de operación y entidad cuando fue encontrado.
    ///</summary>
    public static async Task<(ConsultaEstadoComandoRespuesta Estado, bool CoincideEntidad)> ConsultarEstadoAsync(
        CanalServicio canal,
        Guid comandoId,
        string operacionEsperada,
        EntidadComando entidadEsperada,
        TimeSpan plazo,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(canal);

        using var llamada = canal.Cliente<ServicioComun.ServicioComunClient>().ConsultarEstadoComandoAsync(
            new ConsultaEstadoComandoSolicitud { ComandoId = new ComandoId { Valor = comandoId.ToString("D") } },
            deadline: canal.CalcularPlazoUtc(plazo),
            cancellationToken: ct);
        var estado = await llamada.ResponseAsync.ConfigureAwait(false);
        var coincide = estado.Error is null
            && (!estado.Encontrado
                || (string.Equals(estado.Operacion, operacionEsperada, StringComparison.Ordinal)
                    && string.Equals(estado.EntidadTabla, CodigoProtocoloEntidad(entidadEsperada), StringComparison.Ordinal)));
        return (estado, coincide);
    }

    /// <summary>Deserializa de forma segura el cuerpo JSON de un comprobante de comando.</summary>
    public static TRecibo? IntentarDeserializar<TRecibo>(string? json)
        where TRecibo : class
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<TRecibo>(json, OpcionesJson);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string CodigoProtocoloEntidad(EntidadComando entidad) => entidad switch
    {
        EntidadComando.Caja => "tes_caja",
        EntidadComando.TipoTransaccion => "tes_tipo_transaccion",
        EntidadComando.JerarquiaNormativa => "reg_jerarquia_normativa",
        EntidadComando.PoliticaRetencion => "aud_politica_retencion",
        EntidadComando.ListaControl => "pla_lista_control",
        EntidadComando.FactorRiesgo => "pla_factor_riesgo",
        EntidadComando.SenalAlerta => "pla_senal_alerta",
        EntidadComando.ProductoAhorro => "cmp_producto_financiero",
        EntidadComando.TasaAhorro => "aho_tasa_ahorro",
        EntidadComando.PlanCuentas => "con_plan_cuenta",
        EntidadComando.MatrizContable => "con_matriz_contable",
        EntidadComando.ConceptoNomina => "con_concepto_nomina",
        EntidadComando.SesionOrgano => "gob_sesion",
        EntidadComando.ResolucionOrgano => "gob_resolucion_organo",
        _ => throw new ArgumentOutOfRangeException(nameof(entidad)),
    };
}
