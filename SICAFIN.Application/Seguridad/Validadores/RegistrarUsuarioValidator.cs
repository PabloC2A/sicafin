using FluentValidation;
using SICAFIN.Application.Seguridad.Comandos;

namespace SICAFIN.Application.Seguridad.Validadores;

internal sealed class RegistrarUsuarioValidator : AbstractValidator<RegistrarUsuario>
{
    public RegistrarUsuarioValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Codigo)
            .NotEmpty().WithMessage("El código de usuario es obligatorio.")
            .MinimumLength(3).WithMessage("El código debe tener al menos 3 caracteres.")
            .MaximumLength(50).WithMessage("El código no puede superar 50 caracteres.");

        RuleFor(x => x.Nombres)
            .NotEmpty().WithMessage("Los nombres del usuario son obligatorios.")
            .MaximumLength(100).WithMessage("Los nombres no pueden superar 100 caracteres.");

        RuleFor(x => x.ClavePlana)
            .NotEmpty().WithMessage("La clave es obligatoria.")
            .MinimumLength(6).WithMessage("La clave debe tener al menos 6 caracteres.");

        RuleFor(x => x.RolId)
            .NotEmpty().WithMessage("El rol es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
