namespace SICAFIN.Domain.Productos;

/// <summary>
/// En qué punto está un producto. Un producto nace <see cref="SinHabilitar"/>: opera cuando tiene sus roles contables y
/// alguien lo habilita. Uno <see cref="Desactivado"/> lo retiró una persona a propósito; el sistema, al arrancar, deja
/// <see cref="SinHabilitar"/> al que opera sin los roles que exige, y por eso vuelve a estar pendiente de habilitar.
/// </summary>
public enum EstadoProducto
{
    /// <summary>No opera todavía (o el sistema lo retiró por falta de roles): queda pendiente de habilitar.</summary>
    SinHabilitar = 1,

    /// <summary>Opera.</summary>
    Activo = 2,

    /// <summary>Una persona lo retiró; no está pendiente de nada.</summary>
    Desactivado = 3
}
