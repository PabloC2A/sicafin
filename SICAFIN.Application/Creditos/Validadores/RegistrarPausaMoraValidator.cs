using FluentValidation;
using SICAFIN.Application.Creditos.Comandos;

namespace SICAFIN.Application.Creditos.Validadores;

internal sealed class RegistrarPausaMoraValidator : AbstractValidator<RegistrarPausaMora>
{
    public RegistrarPausaMoraValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CreditoId)
            .NotEmpty().WithMessage("El crédito es obligatorio.");

        RuleFor(x => x.Hasta)
            .GreaterThanOrEqualTo(x => x.Desde)
            .WithMessage("La fecha final de pausa no puede ser anterior a la inicial.");

        RuleFor(x => x.Motivo)
            .NotEmpty().WithMessage("El motivo de la pausa de mora es obligatorio.")
            .MaximumLength(500).WithMessage("El motivo no puede superar 500 caracteres.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra la pausa es obligatorio.");
    }
}
