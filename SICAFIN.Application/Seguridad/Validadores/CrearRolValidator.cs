using FluentValidation;
using SICAFIN.Application.Seguridad.Comandos;

namespace SICAFIN.Application.Seguridad.Validadores;

internal sealed class CrearRolValidator : AbstractValidator<CrearRol>
{
    public CrearRolValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre del rol es obligatorio.")
            .MaximumLength(50).WithMessage("El nombre del rol no puede superar 50 caracteres.");

        RuleFor(x => x.EjecutadoPor)
            .NotEmpty().WithMessage("El operador que registra es obligatorio.");
    }
}
