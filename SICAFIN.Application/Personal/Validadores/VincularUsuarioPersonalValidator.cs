using FluentValidation;
using SICAFIN.Application.Personal.Comandos;

namespace SICAFIN.Application.Personal.Validadores;

internal sealed class VincularUsuarioPersonalValidator : AbstractValidator<VincularUsuarioPersonal>
{
    public VincularUsuarioPersonalValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.PersonalId)
            .NotEmpty().WithMessage("El empleado es obligatorio.");

        RuleFor(x => x.UsuarioVinculadoId)
            .NotEmpty().WithMessage("El usuario a vincular es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario ejecutor es obligatorio.")
            .MaximumLength(100).WithMessage("El usuario no puede superar 100 caracteres.");
    }
}
