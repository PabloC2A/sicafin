using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.Contabilidad;

/// <summary>Contexto contable usado para seleccionar una regla de imputación en <see cref="MatrizContable"/>.</summary>
public sealed record ContextoMatrizContable(
    Guid TipoId,
    DateOnly FechaContable,
    string? Componente = null,
    Guid? ProductoId = null,
    Guid? SegmentoId = null,
    string? EstadoCartera = null);

/// <summary>Regla de imputación por contexto y vigencia.</summary>
public sealed record MatrizContable(
    Guid TipoId, string? Componente, Guid? ProductoId, Guid? SegmentoId, string? EstadoCartera,
    Guid CuentaDebeId, Guid CuentaHaberId, DateOnly VigenteDesde)
{
    /// <summary>Valida la coherencia con el tipo de transacción y el producto registrados.</summary>
    public Resultado Validar(string? modulo, string? tipoProducto, Guid? segmentoProducto, string? codigoTipo = null)
    {
        var esTransferenciaInterna = string.Equals(codigoTipo, "TRANSF_AHO", StringComparison.Ordinal)
            && string.Equals(Componente, "CAPITAL", StringComparison.Ordinal);

        if (modulo is null ||
            CuentaDebeId == Guid.Empty || CuentaHaberId == Guid.Empty || (CuentaDebeId == CuentaHaberId && !esTransferenciaInterna) ||
            Componente is not (null or "CAPITAL" or "INTERES" or "MORA" or "FONDEO_EFECTIVO" or "FONDEO_AHORRO" or "FONDEO_BANCO" or "FONDEO_APORTACION" or "AHORRO" or "APORTACION_PATRIMONIAL" or "FONDO_INSTITUCIONAL" or "CARGO_SOCIO") ||
            EstadoCartera is not (null or "POR_VENCER" or "NO_DEVENGA" or "VENCIDA" or "CASTIGADA") ||
            (modulo != "CRE" && (SegmentoId is not null || EstadoCartera is not null || Componente == "MORA")) ||
            (ProductoId is not null && (tipoProducto, modulo) is not (("AHORRO", "AHO") or ("CREDITO", "CRE"))) ||
            (SegmentoId is not null && segmentoProducto is not null && SegmentoId != segmentoProducto))
        {
            return Error.Funcional("E-CON-021", "Revise el tipo de transacción, el producto, el segmento y las cuentas de la regla.");
        }

        return Resultado.Exito();
    }

    /// <summary>Determina si la regla vigente aplica al contexto de la operación.</summary>
    public bool Aplica(ContextoMatrizContable contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);

        if (TipoId != contexto.TipoId || VigenteDesde > contexto.FechaContable)
        {
            return false;
        }

        if (Componente is not null && !string.Equals(Componente, contexto.Componente, StringComparison.Ordinal))
        {
            return false;
        }

        if (ProductoId is not null && ProductoId != contexto.ProductoId)
        {
            return false;
        }

        if (SegmentoId is not null && SegmentoId != contexto.SegmentoId)
        {
            return false;
        }

        if (EstadoCartera is not null && !string.Equals(EstadoCartera, contexto.EstadoCartera, StringComparison.Ordinal))
        {
            return false;
        }

        return true;
    }

    /// <summary>Cantidad de criterios contextuales específicos definidos por la regla.</summary>
    public int Especificidad() =>
        (Componente is not null ? 1 : 0) +
        (ProductoId is not null ? 1 : 0) +
        (SegmentoId is not null ? 1 : 0) +
        (EstadoCartera is not null ? 1 : 0);
}
