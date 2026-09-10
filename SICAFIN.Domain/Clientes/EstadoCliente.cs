namespace SICAFIN.Domain.Clientes;

public enum EstadoCliente
{
    Pendiente = 0,      // Esperando aprobación
    Activo = 1,         // Aprobado y activo
    Rechazado = 2,      // Rechazado en aprobación
    Cerrado = 3,        // Cerrado voluntariamente
    Suspendido = 4,     // Suspensión temporal
    Retirado = 5        // Retirado por su solicitud
}
