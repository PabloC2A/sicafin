using FluentValidation;
using SICAFIN.Application.Personal.Comandos;

namespace SICAFIN.Application.Personal.Validadores;

internal sealed class DesactivarPersonalValidator : AbstractValidator<DesactivarPersonal>
{
    public DesactivarPersonalValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.PersonalId)
            .NotEmpty().WithMessage("El miembro del personal es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que desactiva es obligatorio.");
    }
}
