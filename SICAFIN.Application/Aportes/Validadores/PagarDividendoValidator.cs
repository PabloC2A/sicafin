using FluentValidation;
using SICAFIN.Application.Aportes.Comandos;

namespace SICAFIN.Application.Aportes.Validadores;

internal sealed class PagarDividendoValidator : AbstractValidator<PagarDividendo>
{
    public PagarDividendoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CuentaId)
            .NotEmpty().WithMessage("La cuenta de aportes es obligatoria.");

        RuleFor(x => x.MedioPagoId)
            .NotEmpty().WithMessage("El medio de pago es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que realiza el pago de dividendo es obligatorio.");
    }
}
