using FluentValidation;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Common.Validaciones;

namespace SICAFIN.Application.Ahorros.Validadores;

internal sealed class AbrirCuentaAhorroValidator : AbstractValidator<AbrirCuentaAhorro>
{
    public AbrirCuentaAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ClienteId)
            .NotEmpty().WithMessage("El cliente es obligatorio.");

        RuleFor(x => x.ProductoAhorroId)
            .NotEmpty().WithMessage("El producto de ahorro es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");

        When(x => x.DepositoInicial.HasValue, () =>
        {
            RuleFor(x => x.DepositoInicial!.Value)
                .MontoPositivoMoneda("El depósito inicial debe ser mayor a cero.")
                .OverridePropertyName(nameof(AbrirCuentaAhorro.DepositoInicial));

            RuleFor(x => x.MedioPagoId)
                .NotEmpty().WithMessage("El medio de pago del depósito inicial es obligatorio.");
        });
    }
}
