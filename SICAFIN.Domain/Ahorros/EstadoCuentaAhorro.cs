namespace SICAFIN.Domain.Ahorros;

/// <summary>
/// Estado de una cuenta de ahorro (<c>SavingsAccountStatusType</c> de Fineract). Una solicitud nace pendiente, pasa a
/// aprobada y de ahí a activa; solo la cuenta activa admite operaciones. Rechazada, retirada por el solicitante y
/// cerrada son finales: no vuelven a abrirse.
/// </summary>
/// <remarks>
/// Los valores 1 y 2 son los que la base ya guarda (la columna es texto con el nombre), de modo que las cuentas
/// existentes conservan su estado sin migrar datos.
/// </remarks>
public enum EstadoCuentaAhorro
{
    /// <summary>Opera: admite depósitos, retiros y cargos.</summary>
    Activa = 1,

    /// <summary>Terminó: sin saldo, sin retenciones ni bloqueos.</summary>
    Cerrada = 2,

    /// <summary>Solicitada y a la espera de la decisión de quien aprueba.</summary>
    PendienteAprobacion = 3,

    /// <summary>Aprobada y a la espera de activarse (con su depósito de apertura, si el producto lo pide).</summary>
    Aprobada = 4,

    /// <summary>La solicitud no fue aprobada.</summary>
    Rechazada = 5,

    /// <summary>El socio desistió antes de que la solicitud se aprobara.</summary>
    Desistida = 6
}
