using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.CreditoYCobranza;

/// <summary>Canal por el que se reciben pagos de crédito.</summary>
public sealed class CanalPago
{
    private CanalPago(Guid canalId, string codigo)
    {
        CanalId = canalId;
        Codigo = codigo;
    }

    /// <summary>Identificador persistente del canal.</summary>
    public Guid CanalId { get; }

    /// <summary>Código identificador del canal.</summary>
    public string Codigo { get; }

    /// <summary>Crea un canal con identificador y código válidos.</summary>
    public static Resultado<CanalPago> Crear(Guid canalId, string codigo)
    {
        if (canalId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-CANAL-001", "El identificador del canal de pago es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(codigo) || codigo.Length > 200)
        {
            return Error.Funcional(
                "E-CRE-CANAL-001",
                "El código del canal de pago es obligatorio y no puede superar 200 caracteres.");
        }

        return new CanalPago(canalId, codigo);
    }
}

/// <summary>Componente de crédito que participa en una orden de imputación.</summary>
public enum ComponentePago
{
    /// <summary>Mora pendiente del crédito.</summary>
    Mora,

    /// <summary>Interés pendiente del crédito.</summary>
    Interes,

    /// <summary>Capital pendiente del crédito.</summary>
    Capital,
}

/// <summary>Posición de un componente para un producto y un canal de pago.</summary>
public sealed class OrdenImputacion
{
    private OrdenImputacion(Guid productoId, Guid canalId, ComponentePago componente, int orden)
    {
        ProductoId = productoId;
        CanalId = canalId;
        Componente = componente;
        Orden = orden;
    }

    /// <summary>Identificador del producto de crédito.</summary>
    public Guid ProductoId { get; }

    /// <summary>Identificador del canal de pago.</summary>
    public Guid CanalId { get; }

    /// <summary>Componente ubicado en esta posición.</summary>
    public ComponentePago Componente { get; }

    /// <summary>Posición no negativa del componente.</summary>
    public int Orden { get; }

    /// <summary>Crea una posición de imputación para el par producto y canal.</summary>
    public static Resultado<OrdenImputacion> Crear(
        Guid productoId,
        Guid canalId,
        ComponentePago componente,
        int orden)
    {
        if (productoId == Guid.Empty || canalId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-CANAL-002",
                "El producto y el canal de pago son obligatorios para definir la imputación.");
        }

        if (!Enum.IsDefined(componente) || orden < 0)
        {
            return Error.Funcional(
                "E-CRE-CANAL-002",
                "El componente debe ser válido y la posición de imputación no puede ser negativa.");
        }

        return new OrdenImputacion(productoId, canalId, componente, orden);
    }
}
