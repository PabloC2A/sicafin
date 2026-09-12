using FluentValidation;
using SICAFIN.Application.Contabilidad.Comandos;

namespace SICAFIN.Application.Contabilidad.Validadores;

internal sealed class ReversarAsientoValidator : AbstractValidator<ReversarAsiento>
{
    public ReversarAsientoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.AsientoId)
            .NotEmpty().WithMessage("El asiento contable es obligatorio.");

        RuleFor(x => x.Motivo)
            .NotEmpty().WithMessage("El motivo de reversión es obligatorio.")
            .MaximumLength(200).WithMessage("El motivo no puede superar 200 caracteres.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
