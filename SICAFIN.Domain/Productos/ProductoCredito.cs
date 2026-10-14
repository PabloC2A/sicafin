using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Productos;

/// <summary>
/// Traducción mínima de m_product_loan (LoanProduct): catálogo de productos
/// de crédito. Tasa anual nominal en %; la tabla francesa con tasa mensual
/// la generará el módulo de Créditos. Sin fund (caja única), sin
/// delinquency_bucket (Fase Créditos), sin garantías parametrizadas
/// (RequiereGarante como bandera simple).
/// </summary>
public sealed class ProductoCredito : AgregadoRaiz
{
    public string Nombre { get; private set; } = null!;
    public string? Descripcion { get; private set; }
    public decimal TasaInteresAnual { get; private set; }
    public decimal TasaMoraAnual { get; private set; }
    public decimal MontoMinimo { get; private set; }
    public decimal MontoMaximo { get; private set; }
    public int PlazoMaximoMeses { get; private set; }
    public bool RequiereGarante { get; private set; }
    /// <summary>Base anual para la mora: 360 comercial o 365 exacta.</summary>
    public int BaseMoraAnualDias { get; private set; } = 365;
    /// <summary>Cobertura mínima de prenda (% sobre el monto) exigible al aprobar.</summary>
    public decimal CoberturaMinimaPorcentaje { get; private set; }
    /// <summary>Si es verdadero, el interés se devenga mensualmente
    /// (ver el proceso DEVENGO-MENSUAL).</summary>
    public bool DevengaInteres { get; private set; }
    /// <summary>
    /// Un producto nuevo no opera hasta que se habilita, lo que exige que tenga los roles contables requeridos.
    /// </summary>
    public bool Activo { get; private set; }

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

    private ProductoCredito() { }

    public static ProductoCredito Crear(
        string nombre,
        decimal tasaInteresAnual,
        decimal montoMinimo,
        decimal montoMaximo,
        int plazoMaximoMeses,
        decimal tasaMoraAnual = 0,
        bool requiereGarante = false,
        string? descripcion = null,
        decimal coberturaMinimaPorcentaje = 0,
        int baseMoraAnualDias = 365,
        bool devengaInteres = false)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre del producto es obligatorio.");
        ValidarTasa(tasaInteresAnual, "interés");
        ValidarTasa(tasaMoraAnual, "mora");
        ValidarMontos(montoMinimo, montoMaximo);
        ValidarBaseMora(baseMoraAnualDias);
        if (plazoMaximoMeses <= 0)
            throw new DomainException("El plazo máximo debe ser mayor a cero meses.");
        if (coberturaMinimaPorcentaje < 0 || coberturaMinimaPorcentaje > 500)
            throw new DomainException("La cobertura debe estar entre 0 y 500%.");
        if (Math.Round(coberturaMinimaPorcentaje, 2) != coberturaMinimaPorcentaje)
            throw new DomainException("La cobertura admite máximo 2 decimales.");

        var producto = new ProductoCredito
        {
            Nombre = nombre.Trim(),
            Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim(),
            TasaInteresAnual = tasaInteresAnual,
            TasaMoraAnual = tasaMoraAnual,
            MontoMinimo = montoMinimo,
            MontoMaximo = montoMaximo,
            PlazoMaximoMeses = plazoMaximoMeses,
            RequiereGarante = requiereGarante,
            CoberturaMinimaPorcentaje = coberturaMinimaPorcentaje,
            BaseMoraAnualDias = baseMoraAnualDias,
            DevengaInteres = devengaInteres,
            Activo = false
        };

        producto.AgregarEvento(new Eventos.ProductoCreditoCreado(producto.Id, producto.Nombre));
        return producto;
    }

    /// <summary>
    /// Ajusta condiciones por política de la caja; aplica solo a créditos
    /// futuros (los desembolsados conservan lo pactado).
    /// </summary>
    public void Actualizar(
        decimal tasaInteresAnual,
        decimal montoMinimo,
        decimal montoMaximo,
        int plazoMaximoMeses,
        decimal tasaMoraAnual = 0,
        int baseMoraAnualDias = 365)
    {
        ValidarTasa(tasaInteresAnual, "interés");
        ValidarTasa(tasaMoraAnual, "mora");
        ValidarMontos(montoMinimo, montoMaximo);
        ValidarBaseMora(baseMoraAnualDias);
        if (plazoMaximoMeses <= 0)
            throw new DomainException("El plazo máximo debe ser mayor a cero meses.");

        TasaInteresAnual = tasaInteresAnual;
        TasaMoraAnual = tasaMoraAnual;
        BaseMoraAnualDias = baseMoraAnualDias;
        MontoMinimo = montoMinimo;
        MontoMaximo = montoMaximo;
        PlazoMaximoMeses = plazoMaximoMeses;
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
        AgregarEvento(new Eventos.ProductoCreditoDesactivado(Id, Nombre, motivo?.Trim()));
    }

    /// <summary>
    /// Habilita el producto para solicitar y desembolsar créditos. Quien lo invoca verifica antes que el producto tenga
    /// los roles contables requeridos.
    /// </summary>
    public void Habilitar()
    {
        if (Activo)
            return;

        Activo = true;
        DesactivadoPorUsuario = false;
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.ProductoCreditoHabilitado(Id, Nombre));
    }

    private static void ValidarTasa(decimal tasa, string cual)
    {
        if (tasa < 0 || tasa > 100)
            throw new DomainException($"La tasa de {cual} debe estar entre 0 y 100%.");
        if (Math.Round(tasa, 2) != tasa)
            throw new DomainException($"La tasa de {cual} admite máximo 2 decimales.");
    }

    private static void ValidarBaseMora(int baseMoraAnualDias)
    {
        if (baseMoraAnualDias is not (360 or 365))
            throw new DomainException("La base anual de mora es 360 o 365 días.");
    }

    private static void ValidarMontos(decimal minimo, decimal maximo)
    {
        if (minimo <= 0)
            throw new DomainException("El monto mínimo debe ser mayor a cero.");
        if (Math.Round(minimo, 2) != minimo || Math.Round(maximo, 2) != maximo)
            throw new DomainException("Los montos admiten máximo 2 decimales (USD).");
        if (maximo < minimo)
            throw new DomainException("El monto máximo no puede ser menor al mínimo.");
    }
}
