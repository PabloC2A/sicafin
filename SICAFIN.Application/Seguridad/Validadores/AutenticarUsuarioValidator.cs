using FluentValidation;
using SICAFIN.Application.Seguridad.Comandos;

namespace SICAFIN.Application.Seguridad.Validadores;

internal sealed class AutenticarUsuarioValidator : AbstractValidator<AutenticarUsuario>
{
    public AutenticarUsuarioValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Codigo)
            .NotEmpty().WithMessage("El código de usuario es obligatorio.");

        RuleFor(x => x.ClavePlana)
            .NotEmpty().WithMessage("La clave es obligatoria.");
    }
}
