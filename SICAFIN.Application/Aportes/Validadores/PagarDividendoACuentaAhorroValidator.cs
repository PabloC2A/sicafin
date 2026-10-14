using FluentValidation;
using SICAFIN.Application.Aportes.Comandos;

namespace SICAFIN.Application.Aportes.Validadores;

internal sealed class PagarDividendoACuentaAhorroValidator : AbstractValidator<PagarDividendoACuentaAhorro>
{
    public PagarDividendoACuentaAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CuentaAporteId).NotEmpty().WithMessage("La cuenta de aportes es obligatoria.");
        RuleFor(x => x.CuentaAhorroId).NotEmpty().WithMessage("La cuenta de ahorro es obligatoria.");
        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que realiza el pago de dividendo es obligatorio.");
    }
}
