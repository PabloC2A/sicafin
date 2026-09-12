using FluentValidation;
using SICAFIN.Application.Seguridad.Comandos;

namespace SICAFIN.Application.Seguridad.Validadores;

public sealed class AsignarRolValidator : AbstractValidator<AsignarRol>
{
    public AsignarRolValidator()
    {
        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario es obligatorio.");

        RuleFor(x => x.RolId)
            .NotEmpty().WithMessage("El rol es obligatorio.");

        RuleFor(x => x.EjecutadoPor)
            .NotEmpty().WithMessage("El operador que registra es obligatorio.");
    }
}
