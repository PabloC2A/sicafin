using FluentValidation;
using SICAFIN.Application.Seguridad.Comandos;

namespace SICAFIN.Application.Seguridad.Validadores;

internal sealed class DesactivarUsuarioValidator : AbstractValidator<DesactivarUsuario>
{
    public DesactivarUsuarioValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario a desactivar es obligatorio.");

        RuleFor(x => x.EjecutadoPor)
            .NotEmpty().WithMessage("El usuario ejecutor es obligatorio.");
    }
}
