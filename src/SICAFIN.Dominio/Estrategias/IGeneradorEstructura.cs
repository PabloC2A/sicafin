using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Estrategias;

/// <summary>Solicitud de generación de una estructura regulatoria (B11, D01, C02, RESU, Registro Crediticio).</summary>
public sealed record SolicitudEstructura(string CodigoEstructura, DateOnly FechaCorte, int? Nivel = null);

/// <summary>Renglón individual o de cuadre perteneciente a una estructura generada.</summary>
public sealed record RenglonEstructura(string Codigo, string Descripcion, Dinero Monto, bool EsCuadre, bool Cuadra);

/// <summary>Resultado estructurado generado antes de su exportación o validación de cuadre.</summary>
public sealed record ResultadoEstructura(string CodigoEstructura, DateOnly FechaCorte, IReadOnlyList<RenglonEstructura> Renglones);

/// <summary>
/// Estrategia de dominio para generar y cuadrar estructuras regulatorias (U-01 CA-3, ADR-034).
/// </summary>
public interface IGeneradorEstructura
{
    /// <summary>Código oficial de la estructura que genera esta estrategia.</summary>
    string CodigoEstructura { get; }

    /// <summary>Construye la estructura regulatoria al corte solicitado.</summary>
    Resultado<ResultadoEstructura> Generar(SolicitudEstructura solicitud);

    /// <summary>Calcula los renglones de cuadre sobre una emisión generada.</summary>
    IReadOnlyList<RenglonEstructura> Cuadrar(ResultadoEstructura emision);
}
