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
    /// <summary>
    /// Grupo de la retención en la fuente sobre el interés de ahorros. Es el que se propone a un producto nuevo que
    /// retiene y no indica otro; cada producto y cada cuenta guardan después el grupo que les corresponde.
    /// </summary>
    public const string NombreRetencionRenta = "RETENCION_RENTA";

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

    /// <summary>
    /// Cambia la tarifa del grupo (equiv. a actualizar un TaxComponent en Fineract: el porcentaje anterior queda en el
    /// historial y el nuevo rige desde la fecha indicada). Cierra el tramo abierto el día anterior y abre el nuevo con
    /// las mismas cuentas, salvo que se indiquen otras. Solo mira hacia adelante: no se retroactiva, igual que Fineract
    /// (la fecha de inicio debe ser posterior a hoy y al inicio del tramo vigente).
    /// Un cambio ya programado que todavía no rige no ha aplicado nunca, así que otro cambio lo reemplaza: sin esto una
    /// tarifa futura mal digitada no tendría corrección posible antes de empezar a aplicarse.
    /// </summary>
    public void CambiarTarifa(
        string nombre,
        decimal porcentaje,
        DateOnly vigenteDesde,
        DateOnly hoy,
        string? cuentaDebeCodigo = null,
        string? cuentaHaberCodigo = null)
    {
        if (vigenteDesde <= hoy)
            throw new DomainException(
                $"La nueva tarifa debe regir desde una fecha posterior a hoy ({hoy:yyyy-MM-dd}); no se retroactiva.");

        var abierto = _tramos
            .Where(t => !t.VigenteHasta.HasValue)
            .OrderByDescending(t => t.VigenteDesde)
            .FirstOrDefault()
            ?? throw new DomainException("El grupo no tiene un tramo abierto que cambiar; agregue primero su tarifa inicial.");

        // Si el tramo abierto todavía no rige es un cambio programado que nunca aplicó: se reemplaza, y quien se cierra
        // en la nueva fecha es el tramo anterior (el que lo cerró al programarlo), que vuelve a quedar abierto.
        var pendiente = abierto.VigenteDesde > hoy ? abierto : null;
        var vigente = pendiente is null
            ? abierto
            : _tramos.FirstOrDefault(t => t.VigenteHasta == pendiente.VigenteDesde.AddDays(-1));

        if (vigente is not null && vigenteDesde <= vigente.VigenteDesde)
            throw new DomainException(
                $"La nueva tarifa debe regir después del inicio de la vigente ({vigente.VigenteDesde:yyyy-MM-dd}).");

        var nuevo = TramoImpuesto.Crear(
            nombre, porcentaje, vigenteDesde, null,
            cuentaDebeCodigo ?? abierto.CuentaDebeCodigo,
            cuentaHaberCodigo ?? abierto.CuentaHaberCodigo);

        foreach (var otro in _tramos.Where(t => !ReferenceEquals(t, abierto) && !ReferenceEquals(t, vigente)))
        {
            if (RangosSeTraslapan(otro.VigenteDesde, otro.VigenteHasta, nuevo.VigenteDesde, nuevo.VigenteHasta))
                throw new DomainException($"El tramo se traslapa con '{otro.Nombre}' vigente.");
        }

        // Todo validado: recién ahora se modifica el grupo. El programado se descarta; la vigente (que él había
        // cerrado al programarse) se cierra de nuevo, esta vez en la fecha corregida.
        if (pendiente is not null)
            _tramos.Remove(pendiente);

        vigente?.Cerrar(vigenteDesde.AddDays(-1));
        _tramos.Add(nuevo);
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

    /// <summary>
    /// Un grupo solo sirve para una retención si está activo y tiene al menos un tramo: Fineract no admite un grupo
    /// sin componentes, y uno inactivo no debe seguir asignándose.
    /// </summary>
    public void ExigirUsable()
    {
        if (!Activo)
            throw new DomainException($"El grupo de impuesto '{Nombre}' está inactivo.");

        if (_tramos.Count == 0)
            throw new DomainException(
                $"El grupo de impuesto '{Nombre}' no tiene ningún tramo; agregue su tarifa antes de usarlo.");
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

    /// <summary>
    /// Impuesto de este tramo sobre una base, redondeado a centavos como en todo el sistema (AwayFromZero).
    /// Sin base positiva no hay impuesto: en Fineract un monto nulo o cero no genera retención.
    /// </summary>
    public decimal CalcularImpuesto(decimal baseImponible) =>
        baseImponible <= 0m
            ? 0m
            : Math.Round(baseImponible * Porcentaje / 100m, 2, MidpointRounding.AwayFromZero);
}
