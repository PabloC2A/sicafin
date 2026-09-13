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

        RuleFor(x => x.Permisos)
            .NotNull().WithMessage("Los permisos son obligatorios.")
            .NotEmpty().WithMessage("Debe asignar al menos un permiso al rol.");

        RuleForEach(x => x.Permisos)
            .NotEmpty().WithMessage("El permiso no puede estar vacío.")
            .MaximumLength(50).WithMessage("El permiso no puede superar 50 caracteres.");

        When(x => !string.IsNullOrWhiteSpace(x.Descripcion), () =>
        {
            RuleFor(x => x.Descripcion)
                .MaximumLength(200).WithMessage("La descripción no puede superar 200 caracteres.");
        });

        RuleFor(x => x.EjecutadoPor)
            .NotEmpty().WithMessage("El operador que registra es obligatorio.");
    }
}
