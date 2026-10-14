using FluentValidation;
using SICAFIN.Application.Ahorros.Comandos;

namespace SICAFIN.Application.Ahorros.Validadores;

internal sealed class CerrarCuentaAhorroValidator : AbstractValidator<CerrarCuentaAhorro>
{
    public CerrarCuentaAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CuentaId)
            .NotEmpty().WithMessage("La cuenta de ahorro es obligatoria.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");

        RuleFor(x => x.MedioPagoId)
            .NotNull().WithMessage("El medio de pago es obligatorio para entregar el saldo al cerrar la cuenta.")
            .When(x => x.RetirarSaldo);
    }
}
