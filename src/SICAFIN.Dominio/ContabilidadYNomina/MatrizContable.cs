using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.ContabilidadYNomina;

/// <summary>Regla de imputación por contexto y vigencia.</summary>
public sealed record MatrizContable(
    Guid TipoId, string? Componente, Guid? ProductoId, Guid? SegmentoId, string? EstadoCartera,
    Guid CuentaDebeId, Guid CuentaHaberId, DateOnly VigenteDesde)
{
    /// <summary>Valida la coherencia con el tipo de transacción y el producto registrados.</summary>
    public Resultado Validar(string? modulo, string? tipoProducto, Guid? segmentoProducto)
    {
        if (modulo is null ||
            CuentaDebeId == Guid.Empty || CuentaHaberId == Guid.Empty || CuentaDebeId == CuentaHaberId ||
            Componente is not (null or "CAPITAL" or "INTERES" or "MORA") ||
            EstadoCartera is not (null or "POR_VENCER" or "NO_DEVENGA" or "VENCIDA" or "CASTIGADA") ||
            (modulo != "CRE" && (SegmentoId is not null || EstadoCartera is not null || Componente == "MORA")) ||
            (ProductoId is not null && (tipoProducto, modulo) is not (("AHORRO", "AHO") or ("CREDITO", "CRE"))) ||
            (SegmentoId is not null && segmentoProducto is not null && SegmentoId != segmentoProducto))
        {
            return Error.Funcional("E-CON-021", "Revise el tipo de transacción, el producto, el segmento y las cuentas de la regla.");
        }

        return Resultado.Exito();
    }
}
