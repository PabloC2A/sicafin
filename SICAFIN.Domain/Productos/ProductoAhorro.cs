using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Productos;

/// <summary>
/// Catálogo de productos de ahorro. Tasa anual nominal en %; los demás términos (capitalización, abono, saldos
/// mínimos, bloqueo, sobregiro, gravamen) viven en <see cref="Terminos"/> y son los que cada cuenta copia al abrirse.
/// La retención de impuesto sobre el interés es una bandera más su grupo de impuesto, sin cargos por defecto (se ligan
/// al operar).
/// </summary>
public sealed class ProductoAhorro : AgregadoRaiz
{
    public const int LongitudMaximaNombre = 100;
    public const int LongitudMaximaNombreCorto = 4;
    public const int LongitudMaximaDescripcion = 500;

    public string Nombre { get; private set; } = null!;

    /// <summary>Hasta 4 caracteres, único y en mayúsculas.</summary>
    public string NombreCorto { get; private set; } = null!;

    public string? Descripcion { get; private set; }
    public TipoProductoAhorro Tipo { get; private set; }
    public decimal TasaInteresAnual { get; private set; }
    public int? PlazoMeses { get; private set; }
    public TipoContabilidadAhorro TipoContabilidad { get; private set; } = TipoContabilidadAhorro.Caja;

    /// <summary>
    /// Términos vigentes del producto. Cambiarlos aplica a las cuentas que se abran desde ahora; las que ya existen
    /// conservan la foto que tomaron al abrirse.
    /// </summary>
    public TerminosAhorro Terminos { get; private set; } = TerminosAhorro.PorDefecto;

    /// <summary>Seguimiento de inactividad; se lee del producto en cada uso y no se copia a las cuentas.</summary>
    public InactividadAhorro Inactividad { get; private set; } = InactividadAhorro.Ninguna;

    /// <summary>Depósito mínimo para abrir una cuenta; es un término del producto (<see cref="Terminos"/>).</summary>
    public decimal SaldoMinimoApertura => Terminos.SaldoMinimoApertura;

    /// <summary>
    /// ¿Las cuentas del producto retienen impuesto sobre el interés? (equiv. withHoldTax de SavingsProduct).
    /// Cada cuenta copia este valor y su grupo al abrirse; cambiarlo aquí no toca las cuentas existentes.
    /// </summary>
    public bool RetieneImpuesto { get; private set; }

    /// <summary>Grupo de impuesto de la retención (equiv. taxGroup). Obligatorio si retiene; nulo si no.</summary>
    public Guid? GrupoImpuestoId { get; private set; }

    public bool Activo { get; private set; } = true;

    /// <summary>
    /// Verdadero si una persona retiró el producto (<c>Desactivar</c>); falso si nunca se habilitó o si el sistema lo dejó sin
    /// habilitar por falta de roles. Distingue «pendiente de habilitar» de «retirado a propósito».
    /// </summary>
    public bool DesactivadoPorUsuario { get; private set; }

    /// <summary>Estado derivado: sin habilitar, activo o desactivado.</summary>
    public EstadoProducto Estado =>
        Activo ? EstadoProducto.Activo
        : DesactivadoPorUsuario ? EstadoProducto.Desactivado
        : EstadoProducto.SinHabilitar;

    /// <summary>
    /// Cargos que el producto cobra a sus cuentas. Cada cuenta toma una foto de ellos
    /// al abrirse; asociar o quitar un cargo aquí no toca las cuentas que ya existen.
    /// </summary>
    private readonly List<CargoDeProducto> _cargos = [];
    public IReadOnlyList<CargoDeProducto> Cargos => _cargos.AsReadOnly();

    private ProductoAhorro() { }

    public static ProductoAhorro Crear(
        string nombre,
        string nombreCorto,
        TipoProductoAhorro tipo,
        decimal tasaInteresAnual,
        int? plazoMeses = null,
        string? descripcion = null,
        TipoContabilidadAhorro tipoContabilidad = TipoContabilidadAhorro.Caja,
        bool retieneImpuesto = false,
        Guid? grupoImpuestoId = null,
        TerminosAhorro? terminos = null,
        InactividadAhorro? inactividad = null)
    {
        var nombreNormalizado = NormalizarNombre(nombre);
        var cortoNormalizado = NormalizarNombreCorto(nombreCorto);
        var descripcionNormalizada = NormalizarDescripcion(descripcion);
        ValidarTasa(tasaInteresAnual);
        ValidarPlazo(tipo, plazoMeses);
        ValidarContabilidad(tipoContabilidad);
        var grupo = NormalizarRetencion(retieneImpuesto, grupoImpuestoId);
        var terminosDelProducto = terminos?.Copia() ?? TerminosAhorro.PorDefecto;
        var inactividadDelProducto = inactividad?.Copia() ?? InactividadAhorro.Ninguna;
        ValidarDeposito(tipo, tasaInteresAnual, terminosDelProducto, inactividadDelProducto);

        var producto = new ProductoAhorro
        {
            Nombre = nombreNormalizado,
            NombreCorto = cortoNormalizado,
            Descripcion = descripcionNormalizada,
            Tipo = tipo,
            TasaInteresAnual = tasaInteresAnual,
            PlazoMeses = plazoMeses,
            TipoContabilidad = tipoContabilidad,
            Terminos = terminosDelProducto,
            Inactividad = inactividadDelProducto,
            RetieneImpuesto = retieneImpuesto,
            GrupoImpuestoId = grupo,
            // Nace sin habilitar: opera solo cuando tiene los roles contables que exige (HabilitarProductoAhorro).
            Activo = false
        };

        producto.AgregarEvento(new Eventos.ProductoAhorroCreado(producto.Id, producto.Nombre, producto.Tipo));
        return producto;
    }

    /// <summary>
    /// Actualiza los datos y términos del producto (<c>update</c> de <c>SavingsProduct</c>). Aplica solo a las cuentas
    /// que se abran desde ahora: las existentes conservan la foto de sus términos. Valida todo antes de asignar nada,
    /// de modo que un dato inválido no deja el producto a medio cambiar. Que el nombre y el nombre corto no choquen con
    /// los de otro producto lo comprueba quien llama, que es quien ve los demás productos.
    /// </summary>
    public void Actualizar(
        string nombre,
        string nombreCorto,
        string? descripcion,
        decimal tasaInteresAnual,
        TerminosAhorro terminos,
        InactividadAhorro inactividad)
    {
        ArgumentNullException.ThrowIfNull(terminos);
        ArgumentNullException.ThrowIfNull(inactividad);
        var nombreNormalizado = NormalizarNombre(nombre);
        var cortoNormalizado = NormalizarNombreCorto(nombreCorto);
        var descripcionNormalizada = NormalizarDescripcion(descripcion);
        ValidarTasa(tasaInteresAnual);
        ValidarDeposito(Tipo, tasaInteresAnual, terminos, inactividad);

        Nombre = nombreNormalizado;
        NombreCorto = cortoNormalizado;
        Descripcion = descripcionNormalizada;
        TasaInteresAnual = tasaInteresAnual;
        Terminos = terminos.Copia();
        Inactividad = inactividad.Copia();
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>
    /// La tasa puede cambiar por política de la caja; aplica solo a
    /// operaciones futuras (las cuentas vigentes conservan su tasa pactada).
    /// </summary>
    public void ActualizarTasa(decimal nuevaTasa)
    {
        ValidarTasa(nuevaTasa);
        ExigirTasaDeDeposito(Tipo, nuevaTasa);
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
    /// mismo cargo dos veces ni más de un cargo anual (se rechaza aquí, y no al abrir la cuenta, para no dejar un
    /// producto con el que ninguna cuenta se pueda abrir).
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

    /// <summary>
    /// Retira el producto. Lo hace una persona (queda <see cref="EstadoProducto.Desactivado"/>, también si aún no estaba
    /// habilitado, para descartarlo) o el sistema por falta de roles (<paramref name="porFaltaDeRoles"/>: queda sin
    /// habilitar, pendiente).
    /// </summary>
    public void Desactivar(string? motivo = null, bool porFaltaDeRoles = false)
    {
        if (!Activo && (porFaltaDeRoles || DesactivadoPorUsuario))
            return;

        Activo = false;
        DesactivadoPorUsuario = !porFaltaDeRoles;
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.ProductoAhorroDesactivado(Id, Nombre, motivo?.Trim()));
    }

    /// <summary>
    /// Habilita el producto para abrir cuentas. Quien llama comprueba antes que tenga todos los roles contables requeridos
    /// (<see cref="SICAFIN.Domain.Contabilidad.RolContableAhorroExtensiones.Requeridos"/>): el dominio no los conoce.
    /// </summary>
    public void Habilitar()
    {
        if (Activo)
            return;

        Activo = true;
        DesactivadoPorUsuario = false;
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.ProductoAhorroHabilitado(Id, Nombre));
    }

    private static string NormalizarNombre(string nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre del producto es obligatorio.");

        var limpio = nombre.Trim();
        if (limpio.Length > LongitudMaximaNombre)
            throw new DomainException($"El nombre del producto no puede superar {LongitudMaximaNombre} caracteres.");

        return limpio;
    }

    private static string NormalizarNombreCorto(string nombreCorto)
    {
        if (string.IsNullOrWhiteSpace(nombreCorto))
            throw new DomainException("El nombre corto del producto es obligatorio.");

        var limpio = nombreCorto.Trim();
        if (limpio.Length > LongitudMaximaNombreCorto)
            throw new DomainException(
                $"El nombre corto del producto no puede superar {LongitudMaximaNombreCorto} caracteres.");

        return limpio.ToUpperInvariant();
    }

    private static string? NormalizarDescripcion(string? descripcion)
    {
        if (string.IsNullOrWhiteSpace(descripcion))
            return null;

        var limpia = descripcion.Trim();
        if (limpia.Length > LongitudMaximaDescripcion)
            throw new DomainException($"La descripción no puede superar {LongitudMaximaDescripcion} caracteres.");

        return limpia;
    }

    private static void ValidarTasa(decimal tasa)
    {
        if (tasa < 0 || tasa > 100)
            throw new DomainException("La tasa anual debe estar entre 0 y 100%.");
        if (Math.Round(tasa, 3) != tasa)
            throw new DomainException("La tasa admite máximo 3 decimales.");
    }

    /// <summary>
    /// Si retiene, el grupo es obligatorio; si no retiene, el producto no guarda grupo.
    /// </summary>
    private static Guid? NormalizarRetencion(bool retieneImpuesto, Guid? grupoImpuestoId)
    {
        if (!retieneImpuesto)
            return null;

        if (grupoImpuestoId is null || grupoImpuestoId == Guid.Empty)
            throw new DomainException("Un producto que retiene impuesto exige su grupo de impuesto.");

        return grupoImpuestoId;
    }

    /// <summary>
    /// Un depósito (todo producto que no es de ahorro a la vista) exige: tasa mayor a cero, sin los términos propios de la libreta y sin seguimiento de inactividad.
    /// </summary>
    private static void ValidarDeposito(
        TipoProductoAhorro tipo, decimal tasa, TerminosAhorro terminos, InactividadAhorro inactividad)
    {
        if (tipo == TipoProductoAhorro.Vista)
            return;

        ExigirTasaDeDeposito(tipo, tasa);
        terminos.ExigirAptoParaDeposito(tipo);
        if (inactividad.SeguimientoActivo)
            throw new DomainException($"Un producto {tipo} no admite seguimiento de inactividad.");
    }

    /// <summary>
    /// Sin tabla de tasas (fase 7) la tasa nominal es la única fuente de interés de un depósito: en cero, la cuenta no
    /// ganaría nada (<c>FixedDepositProduct.validateDomainRules</c>: interest.chart.or.nominal.interest.rate.required).
    /// </summary>
    private static void ExigirTasaDeDeposito(TipoProductoAhorro tipo, decimal tasa)
    {
        if (tipo != TipoProductoAhorro.Vista && tasa == 0)
            throw new DomainException($"Un producto {tipo} exige una tasa de interés mayor a cero.");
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
