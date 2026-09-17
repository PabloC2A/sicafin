using FluentValidation;
using SICAFIN.Application.Ahorros.Comandos;

namespace SICAFIN.Application.Ahorros.Validadores;

internal sealed class ConstituirDpfValidator : AbstractValidator<ConstituirDpf>
{
    public ConstituirDpfValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ClienteId)
            .NotEmpty().WithMessage("El socio es obligatorio.");

        RuleFor(x => x.ProductoAhorroId)
            .NotEmpty().WithMessage("El producto es obligatorio.");

        RuleFor(x => x.Monto)
            .GreaterThan(0).WithMessage("El monto debe ser mayor a cero.");

        RuleFor(x => x.PlazoDias)
            .GreaterThan(0).WithMessage("El plazo en días es obligatorio.");

        RuleFor(x => x.MedioPagoId)
            .NotEmpty().WithMessage("El medio de pago es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que constituye es obligatorio.");
    }
}

internal sealed class LiquidarDpfValidator : AbstractValidator<LiquidarDpf>
{
    public LiquidarDpfValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CuentaId)
            .NotEmpty().WithMessage("La cuenta es obligatoria.");

        RuleFor(x => x.MedioPagoId)
            .NotEmpty().WithMessage("El medio de pago es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que liquida es obligatorio.");
    }
}
