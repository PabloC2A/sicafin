using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad;

/// <summary>
/// Un lado de un asiento por rol: la cuenta sale de un rol del producto o de una actividad financiera de la
/// organización. Fineract resuelve ambas con el mismo método (getLinkedGLAccountForSavingsProduct): por ejemplo,
/// un depósito por transferencia entre cuentas debita <c>LIABILITY_TRANSFER</c> (actividad) contra
/// <c>SAVINGS_CONTROL</c> (rol del producto). Los operadores implícitos permiten pasar cualquiera de los dos.
/// </summary>
internal readonly record struct LadoContable
{
    public RolContableAhorro? Rol { get; private init; }

    public ActividadFinanciera? Actividad { get; private init; }

    public static implicit operator LadoContable(RolContableAhorro rol) => new() { Rol = rol };

    public static implicit operator LadoContable(ActividadFinanciera actividad) => new() { Actividad = actividad };

    public override string ToString() => Actividad?.ToString() ?? Rol?.ToString() ?? "(sin definir)";
}
