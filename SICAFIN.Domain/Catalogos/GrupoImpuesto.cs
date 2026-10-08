using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Domain.Catalogos;

/// <summary>
/// Traducción de m_tax_group: impuesto del SRI con historia por tramos.
/// Si el SRI cambia la tarifa no se borra: se cierra el tramo y se abre otro,
/// para no dañar operaciones viejas. La mora nunca lleva impuesto.
/// </summary>
public sealed class GrupoImpuesto : AgregadoRaiz
{
    public string Nombre { get; private set; } = null!;
    public string? Descripcion { get; private set; }
    public bool Activo { get; private set; } = true;

    private readonly List<TramoImpuesto> _tramos = [];
    public IReadOnlyList<TramoImpuesto> Tramos => _tramos.AsReadOnly();

    private GrupoImpuesto() { }

    public static GrupoImpuesto Crear(string nombre, string? descripcion = null)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre del grupo de impuesto es obligatorio.");

        return new GrupoImpuesto
        {
            Nombre = nombre.Trim(),
            Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim(),
            Activo = true
        };
    }

    public void AgregarTramo(
        string nombre,
        decimal porcentaje,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        string cuentaDebeCodigo,
        string cuentaHaberCodigo)
    {
        var tramo = TramoImpuesto.Crear(nombre, porcentaje, vigenteDesde, vigenteHasta, cuentaDebeCodigo, cuentaHaberCodigo);

        foreach (var existente in _tramos)
        {
            if (RangosSeTraslapan(existente.VigenteDesde, existente.VigenteHasta, tramo.VigenteDesde, tramo.VigenteHasta))
                throw new DomainException($"El tramo se traslapa con '{existente.Nombre}' vigente.");
        }

        _tramos.Add(tramo);
        ModificadoEn = DateTime.UtcNow;
    }

    public void CerrarTramo(string nombre, DateOnly vigenteHasta)
    {
        var tramo = _tramos.FirstOrDefault(t => string.Equals(t.Nombre, nombre, StringComparison.OrdinalIgnoreCase))
            ?? throw new DomainException($"No se encontró el tramo '{nombre}'.");

        tramo.Cerrar(vigenteHasta);
        ModificadoEn = DateTime.UtcNow;
    }

    public decimal? TasaEn(DateOnly fecha)
    {
        return TramoEn(fecha)?.Porcentaje;
    }

    /// <summary>
    /// Tramo vigente (m_tax_group_mappings): el start&lt;=hoy&lt;=end que decide
    /// qué se cobra hoy, con sus cuentas débito/crédito. Sin tramo vigente,
    /// el cargo sale sin impuesto.
    /// </summary>
    public TramoImpuesto? TramoEn(DateOnly fecha)
    {
        return _tramos.FirstOrDefault(t => t.VigenteEn(fecha));
    }

    public void Desactivar()
    {
        Activo = false;
        ModificadoEn = DateTime.UtcNow;
    }

    public void Reactivar()
    {
        Activo = true;
        ModificadoEn = DateTime.UtcNow;
    }

    private static bool RangosSeTraslapan(DateOnly aDesde, DateOnly? aHasta, DateOnly bDesde, DateOnly? bHasta)
    {
        var finA = aHasta ?? DateOnly.MaxValue;
        var finB = bHasta ?? DateOnly.MaxValue;
        return aDesde <= finB && bDesde <= finA;
    }
}

/// <summary>
/// Tramo de tarifa con vigencia (hijo del grupo, OwnsMany).
/// Traducción de m_tax_component + m_tax_group_mappings + TaxComponentHistory:
/// cada impuesto suelto trae su % con historia y sus cuentas débito/crédito
/// (ej. IVA 15%: debe caja / haber 2.5.05.05 IVA por pagar).
/// </summary>
public sealed class TramoImpuesto
{
    public string Nombre { get; private set; } = null!;
    public decimal Porcentaje { get; private set; }
    public DateOnly VigenteDesde { get; private set; }
    public DateOnly? VigenteHasta { get; private set; }
    public string CuentaDebeCodigo { get; private set; } = null!;
    public string CuentaHaberCodigo { get; private set; } = null!;

    private TramoImpuesto() { }

    internal static TramoImpuesto Crear(
        string nombre,
        decimal porcentaje,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        string cuentaDebeCodigo,
        string cuentaHaberCodigo)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre del tramo es obligatorio.");
        if (porcentaje < 0 || porcentaje > 100)
            throw new DomainException("El porcentaje debe estar entre 0 y 100.");
        if (Math.Round(porcentaje, 2) != porcentaje)
            throw new DomainException("El porcentaje admite máximo 2 decimales.");
        if (vigenteHasta.HasValue && vigenteHasta.Value < vigenteDesde)
            throw new DomainException("El fin de vigencia no puede ser anterior al inicio.");
        if (!CuentaContable.EsCodigoValido(cuentaDebeCodigo))
            throw new DomainException("La cuenta débito del tramo no es un código SEPS válido.");
        if (!CuentaContable.EsCodigoValido(cuentaHaberCodigo))
            throw new DomainException("La cuenta haber del tramo no es un código SEPS válido.");

        return new TramoImpuesto
        {
            Nombre = nombre.Trim(),
            Porcentaje = porcentaje,
            VigenteDesde = vigenteDesde,
            VigenteHasta = vigenteHasta,
            CuentaDebeCodigo = CuentaContable.Normalizar(cuentaDebeCodigo),
            CuentaHaberCodigo = CuentaContable.Normalizar(cuentaHaberCodigo)
        };
    }

    internal void Cerrar(DateOnly vigenteHasta)
    {
        if (vigenteHasta < VigenteDesde)
            throw new DomainException("El fin de vigencia no puede ser anterior al inicio.");

        VigenteHasta = vigenteHasta;
    }

    public bool VigenteEn(DateOnly fecha)
    {
        return fecha >= VigenteDesde && (!VigenteHasta.HasValue || fecha <= VigenteHasta.Value);
    }
}
