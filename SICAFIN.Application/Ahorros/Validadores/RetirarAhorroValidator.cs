using FluentValidation;
using SICAFIN.Application.Ahorros.Comandos;

namespace SICAFIN.Application.Ahorros.Validadores;

internal sealed class RetirarAhorroValidator : AbstractValidator<RetirarAhorro>
{
    public RetirarAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CuentaId)
            .NotEmpty().WithMessage("La cuenta de ahorro es obligatoria.");

        RuleFor(x => x.Monto)
            .GreaterThan(0).WithMessage("El monto del retiro debe ser mayor a cero.");

        RuleFor(x => x.MedioPagoId)
            .NotEmpty().WithMessage("El medio de pago es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra el retiro es obligatorio.");
    }
}
