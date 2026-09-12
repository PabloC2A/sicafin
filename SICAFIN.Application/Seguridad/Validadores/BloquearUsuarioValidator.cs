using FluentValidation;
using SICAFIN.Application.Seguridad.Comandos;

namespace SICAFIN.Application.Seguridad.Validadores;

internal sealed class BloquearUsuarioValidator : AbstractValidator<BloquearUsuario>
{
    public BloquearUsuarioValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario a bloquear es obligatorio.");

        RuleFor(x => x.EjecutadoPor)
            .NotEmpty().WithMessage("El usuario ejecutor es obligatorio.");

        RuleFor(x => x.Motivo)
            .NotEmpty().WithMessage("El motivo del bloqueo es obligatorio.")
            .MaximumLength(500).WithMessage("El motivo no puede superar 500 caracteres.");
    }
}
