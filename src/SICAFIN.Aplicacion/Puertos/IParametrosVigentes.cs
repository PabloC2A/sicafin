using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.Puertos;

/// <summary>Registro vigente de <c>reg_parametro_normativo</c> a una fecha operativa.</summary>
public sealed record ParametroVigente(
    Guid ParametroId,
    string Codigo,
    long Valor,
    string Unidad,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta);

/// <summary>
/// Puerto de consulta de parámetros regulatorios parametrizados en <c>reg_parametro_normativo</c>
/// según fecha de negocio (U-01 CA-8, DEC-44).
/// </summary>
public interface IParametrosVigentes
{
    /// <summary>Devuelve el parámetro vigente para <paramref name="codigo"/> y <paramref name="fecha"/>, o <c>null</c>.</summary>
    Task<ParametroVigente?> ObtenerVigente(string codigo, DateOnly fecha, CancellationToken ct = default);

    /// <summary>Tope de activos permitido para el grupo de la caja, o <c>null</c> si no hay vigencia.</summary>
    Task<Dinero?> TopeActivos(DateOnly fecha, CancellationToken ct = default);

    /// <summary>Porcentaje máximo de crédito por socio, o <c>null</c> si no hay vigencia.</summary>
    Task<Tasa?> PctMaxCreditoSocio(DateOnly fecha, CancellationToken ct = default);

    /// <summary>Porcentaje máximo de ahorro por socio, o <c>null</c> si no hay vigencia.</summary>
    Task<Tasa?> PctMaxAhorroSocio(DateOnly fecha, CancellationToken ct = default);

    /// <summary>Umbral monetario del reporte RESU, o <c>null</c> si no hay vigencia.</summary>
    Task<Dinero?> UmbralResu(DateOnly fecha, CancellationToken ct = default);

    /// <summary>Umbral de licitud de fondos en efectivo, o <c>null</c> si no hay vigencia.</summary>
    Task<Dinero?> UmbralLicitud(DateOnly fecha, CancellationToken ct = default);

    /// <summary>Monto máximo en efectivo permitido en ventanilla, o <c>null</c> si no hay vigencia.</summary>
    Task<Dinero?> EfectivoMaximo(DateOnly fecha, CancellationToken ct = default);

    /// <summary>Ventana en días para acumulados de umbrales PLA/RESU, o <c>null</c> si no hay vigencia.</summary>
    Task<int?> DiasAcumuladoUmbral(DateOnly fecha, CancellationToken ct = default);

    /// <summary>Indica si la comparación del tope RESU incluye la igualdad (<c>&gt;=</c>), o <c>null</c>.</summary>
    Task<bool?> TopeResuInclusivo(DateOnly fecha, CancellationToken ct = default);

    /// <summary>Base de días del año para devengamiento de intereses, o <c>null</c> si no hay vigencia.</summary>
    Task<int?> BaseDiasAnio(DateOnly fecha, CancellationToken ct = default);

    /// <summary>Meses sin movimiento para declarar inactividad de cuenta, o <c>null</c> si no hay vigencia.</summary>
    Task<int?> MesesInactividad(DateOnly fecha, CancellationToken ct = default);
}
