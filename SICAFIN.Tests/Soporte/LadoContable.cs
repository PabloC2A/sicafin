using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Soporte;

/// <summary>
/// Un lado de un asiento de prueba: la cuenta sale de un rol de ahorro del producto o de una actividad financiera de la
/// organización. Solo existe para que las pruebas con repositorios reales armen un asiento entre dos lados.
/// </summary>
internal readonly record struct LadoContable
{
    public RolContableAhorro? Rol { get; private init; }

    public ActividadFinanciera? Actividad { get; private init; }

    public static implicit operator LadoContable(RolContableAhorro rol) => new() { Rol = rol };

    public static implicit operator LadoContable(ActividadFinanciera actividad) => new() { Actividad = actividad };
}
