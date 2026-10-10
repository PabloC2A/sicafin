using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Productos;

/// <summary>
/// Traducción mínima de m_savings_product (SavingsProduct): catálogo de
/// productos de ahorro. Tasa anual nominal en % (base 365, capitalización
/// mensual: lo aplicará el módulo de Cuentas). La retención de impuesto sobre el
/// interés es withHoldTax + taxGroup, sin cargos por defecto (se ligan al operar).
/// </summary>
public sealed class ProductoAhorro : AgregadoRaiz
{
    public string Nombre { get; private set; } = null!;
    public string? Descripcion { get; private set; }
    public TipoProductoAhorro Tipo { get; private set; }
    public decimal TasaInteresAnual { get; private set; }
    public decimal SaldoMinimoApertura { get; private set; }
    public int? PlazoMeses { get; private set; }
    public TipoContabilidadAhorro TipoContabilidad { get; private set; } = TipoContabilidadAhorro.Caja;

    /// <summary>
    /// ¿Las cuentas del producto retienen impuesto sobre el interés? (equiv. withHoldTax de SavingsProduct).
    /// Cada cuenta copia este valor y su grupo al abrirse; cambiarlo aquí no toca las cuentas existentes.
    /// </summary>
    public bool RetieneImpuesto { get; private set; }

    /// <summary>Grupo de impuesto de la retención (equiv. taxGroup). Obligatorio si retiene; nulo si no.</summary>
    public Guid? GrupoImpuestoId { get; private set; }

    public bool Activo { get; private set; } = true;

    /// <summary>Bandas de tasa por saldo (equiv. TASA_AHO del legacy).
    /// Vacío = tasa única.</summary>
    private readonly List<TramoTasaAhorro> _tramosTasa = [];
    public IReadOnlyList<TramoTasaAhorro> TramosTasa => _tramosTasa.AsReadOnly();

    /// <summary>
    /// Cargos que el producto cobra a sus cuentas (equiv. m_savings_product_charge). Cada cuenta toma una foto de ellos
    /// al abrirse; asociar o quitar un cargo aquí no toca las cuentas que ya existen.
    /// </summary>
    private readonly List<CargoDeProducto> _cargos = [];
    public IReadOnlyList<CargoDeProducto> Cargos => _cargos.AsReadOnly();

    private ProductoAhorro() { }

    public static ProductoAhorro Crear(
        string nombre,
        TipoProductoAhorro tipo,
        decimal tasaInteresAnual,
        decimal saldoMinimoApertura = 0,
        int? plazoMeses = null,
        string? descripcion = null,
        TipoContabilidadAhorro tipoContabilidad = TipoContabilidadAhorro.Caja,
        bool retieneImpuesto = false,
        Guid? grupoImpuestoId = null)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre del producto es obligatorio.");
        ValidarTasa(tasaInteresAnual);
        if (saldoMinimoApertura < 0)
            throw new DomainException("El saldo mínimo no puede ser negativo.");
        if (Math.Round(saldoMinimoApertura, 2) != saldoMinimoApertura)
            throw new DomainException("El saldo mínimo admite máximo 2 decimales (USD).");
        ValidarPlazo(tipo, plazoMeses);
        ValidarContabilidad(tipoContabilidad);
        var grupo = NormalizarRetencion(retieneImpuesto, grupoImpuestoId);

        var producto = new ProductoAhorro
        {
            Nombre = nombre.Trim(),
            Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim(),
            Tipo = tipo,
            TasaInteresAnual = tasaInteresAnual,
            SaldoMinimoApertura = saldoMinimoApertura,
            PlazoMeses = plazoMeses,
            TipoContabilidad = tipoContabilidad,
            RetieneImpuesto = retieneImpuesto,
            GrupoImpuestoId = grupo,
            Activo = true
        };

        producto.AgregarEvento(new Eventos.ProductoAhorroCreado(producto.Id, producto.Nombre, producto.Tipo));
        return producto;
    }

    /// <summary>
    /// La tasa puede cambiar por política de la caja; aplica solo a
    /// operaciones futuras (las cuentas vigentes conservan su tasa pactada).
    /// </summary>
    public void ActualizarTasa(decimal nuevaTasa)
    {
        ValidarTasa(nuevaTasa);
        TasaInteresAnual = nuevaTasa;
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>
    /// Cambia la retención de impuesto del producto. Aplica solo a las cuentas que se abran desde ahora: las vigentes
    /// conservan la que copiaron al abrirse (igual que la tasa pactada). Sin retención no se guarda grupo.
    /// </summary>
    public void ConfigurarRetencion(bool retieneImpuesto, Guid? grupoImpuestoId)
    {
        var grupo = NormalizarRetencion(retieneImpuesto, grupoImpuestoId);
        RetieneImpuesto = retieneImpuesto;
        GrupoImpuestoId = grupo;
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>
    /// Asocia un cargo de ahorros al producto. El cargo debe estar activo y ser de ahorros; un producto no admite el
    /// mismo cargo dos veces ni más de un cargo anual (Fineract lo rechaza al abrir la cuenta; aquí se rechaza antes,
    /// para no dejar un producto con el que ninguna cuenta se pueda abrir).
    /// </summary>
    /// <param name="cargo">El cargo a asociar.</param>
    /// <param name="yaAsociados">Las definiciones de los cargos que el producto ya tiene.</param>
    public void AsociarCargo(Cargo cargo, IReadOnlyCollection<Cargo> yaAsociados)
    {
        ArgumentNullException.ThrowIfNull(cargo);
        ArgumentNullException.ThrowIfNull(yaAsociados);
        cargo.ExigirAplicableAAhorro();

        if (_cargos.Any(c => c.CargoId == cargo.Id))
            throw new DomainException($"El cargo '{cargo.Nombre}' ya está asociado al producto.");

        if (cargo.Momento == MomentoCargo.Anual && yaAsociados.Any(c => c.Momento == MomentoCargo.Anual))
            throw new DomainException("Un producto admite un solo cargo anual.");

        _cargos.Add(CargoDeProducto.Crear(cargo.Id));
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>Quita el cargo del producto: las cuentas ya abiertas lo conservan.</summary>
    public void QuitarCargo(Guid cargoId)
    {
        var asociado = _cargos.FirstOrDefault(c => c.CargoId == cargoId)
            ?? throw new DomainException("El cargo no está asociado al producto.");

        _cargos.Remove(asociado);
        ModificadoEn = DateTime.UtcNow;
    }

    public void Desactivar(string? motivo = null)
    {
        if (!Activo)
            return;

        Activo = false;
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.ProductoAhorroDesactivado(Id, Nombre, motivo?.Trim()));
    }

    public void Reactivar()
    {
        Activo = true;
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>
    /// Agrega una banda de tasa por saldo. Los rangos son cerrados en ambos
    /// extremos (como BETWEEN del legacy): las bandas adyacentes no deben
    /// tocarse (ej. [0, 999.99] y [1000, ...]).
    /// </summary>
    public void AgregarTramoTasa(decimal desde, decimal? hasta, decimal tasa)
    {
        var tramo = TramoTasaAhorro.Crear(desde, hasta, tasa);

        foreach (var existente in _tramosTasa)
        {
            var finExistente = existente.Hasta ?? decimal.MaxValue;
            var finNuevo = tramo.Hasta ?? decimal.MaxValue;
            if (tramo.Desde <= finExistente && existente.Desde <= finNuevo)
                throw new DomainException(string.Create(
                    System.Globalization.CultureInfo.InvariantCulture,
                    $"El tramo se traslapa con el rango [{existente.Desde:N2}, {(existente.Hasta.HasValue ? existente.Hasta.Value.ToString("N2", System.Globalization.CultureInfo.InvariantCulture) : "∞")}] vigente."));
        }

        _tramosTasa.Add(tramo);
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>Tasa aplicable al saldo: la de su banda, o la base si no hay
    /// tramos o el saldo cae en un hueco.</summary>
    public decimal TasaPara(decimal saldo) =>
        _tramosTasa.FirstOrDefault(t => t.Cubre(saldo))?.Tasa ?? TasaInteresAnual;

    private static void ValidarTasa(decimal tasa)
    {
        if (tasa < 0 || tasa > 100)
            throw new DomainException("La tasa anual debe estar entre 0 y 100%.");
        if (Math.Round(tasa, 3) != tasa)
            throw new DomainException("La tasa admite máximo 3 decimales.");
    }

    /// <summary>
    /// Fineract: si retiene, el grupo es obligatorio; si no retiene, el producto no guarda grupo.
    /// </summary>
    private static Guid? NormalizarRetencion(bool retieneImpuesto, Guid? grupoImpuestoId)
    {
        if (!retieneImpuesto)
            return null;

        if (grupoImpuestoId is null || grupoImpuestoId == Guid.Empty)
            throw new DomainException("Un producto que retiene impuesto exige su grupo de impuesto.");

        return grupoImpuestoId;
    }

    /// <summary>Solo Caja: todo movimiento asienta al ocurrir. Ninguna dejaría dinero sin asiento.</summary>
    private static void ValidarContabilidad(TipoContabilidadAhorro contabilidad)
    {
        if (contabilidad == TipoContabilidadAhorro.Caja)
            return;

        throw new DomainException(contabilidad switch
        {
            TipoContabilidadAhorro.Ninguna =>
                "Un producto de ahorro no puede operar sin contabilidad: cada movimiento debe asentarse.",
            TipoContabilidadAhorro.DevengoPeriodico =>
                "El devengo de intereses aún no está habilitado; use contabilidad de caja.",
            _ => "Tipo de contabilidad no válido."
        });
    }

    private static void ValidarPlazo(TipoProductoAhorro tipo, int? plazoMeses)
    {
        if (tipo == TipoProductoAhorro.PlazoFijo)
        {
            if (!plazoMeses.HasValue || plazoMeses.Value <= 0)
                throw new DomainException("El plazo fijo exige un plazo en meses mayor a cero.");
        }
        else if (plazoMeses.HasValue)
        {
            throw new DomainException($"El producto {tipo} no lleva plazo en meses.");
        }
    }
}

/// <summary>
/// Banda de tasa por saldo (hija del producto, OwnsMany).
/// Traducción de TASA_AHO del legacy (VALOR_IN/VALOR_FI → TASA de 3 decimales).
/// </summary>
public sealed class TramoTasaAhorro
{
    public decimal Desde { get; private set; }
    public decimal? Hasta { get; private set; }
    public decimal Tasa { get; private set; }

    private TramoTasaAhorro() { }

    internal static TramoTasaAhorro Crear(decimal desde, decimal? hasta, decimal tasa)
    {
        if (desde < 0)
            throw new DomainException("El saldo desde no puede ser negativo.");
        if (Math.Round(desde, 2) != desde || (hasta.HasValue && Math.Round(hasta.Value, 2) != hasta.Value))
            throw new DomainException("Los saldos de la banda admiten máximo 2 decimales (USD).");
        if (hasta.HasValue && hasta.Value <= desde)
            throw new DomainException("El saldo hasta debe ser mayor al saldo desde.");
        if (tasa < 0 || tasa > 100)
            throw new DomainException("La tasa anual debe estar entre 0 y 100%.");
        if (Math.Round(tasa, 3) != tasa)
            throw new DomainException("La tasa admite máximo 3 decimales.");

        return new TramoTasaAhorro { Desde = desde, Hasta = hasta, Tasa = tasa };
    }

    public bool Cubre(decimal saldo) =>
        saldo >= Desde && (!Hasta.HasValue || saldo <= Hasta.Value);
}

/// <summary>Referencia a un cargo del catálogo asociado a un producto (hijo del producto, OwnsMany).</summary>
public sealed class CargoDeProducto
{
    public Guid CargoId { get; private set; }

    private CargoDeProducto() { }

    internal static CargoDeProducto Crear(Guid cargoId)
    {
        if (cargoId == Guid.Empty)
            throw new DomainException("El cargo es obligatorio.");

        return new CargoDeProducto { CargoId = cargoId };
    }
}
