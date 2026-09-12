using FluentValidation;
using SICAFIN.Application.Seguridad.Comandos;

namespace SICAFIN.Application.Seguridad.Validadores;

internal sealed class DesactivarRolValidator : AbstractValidator<DesactivarRol>
{
    public DesactivarRolValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.RolId)
            .NotEmpty().WithMessage("El rol a desactivar es obligatorio.");

        RuleFor(x => x.EjecutadoPor)
            .NotEmpty().WithMessage("El usuario ejecutor es obligatorio.");
    }
}
