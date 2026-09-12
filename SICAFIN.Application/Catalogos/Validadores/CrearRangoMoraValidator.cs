using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class CrearRangoMoraValidator : AbstractValidator<CrearRangoMora>
{
    public CrearRangoMoraValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CanastaId)
            .NotEmpty().WithMessage("La canasta de mora es obligatoria.");

        RuleFor(x => x.Codigo)
            .NotEmpty().WithMessage("El código del rango es obligatorio.")
            .MaximumLength(20).WithMessage("El código no puede superar 20 caracteres.");

        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre del rango es obligatorio.")
            .MaximumLength(100).WithMessage("El nombre no puede superar 100 caracteres.");

        RuleFor(x => x.ProvisionPorcentaje)
            .InclusiveBetween(0, 100).WithMessage("El porcentaje de provisión debe estar entre 0 y 100.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");

        When(x => x.DiasDesde.HasValue && x.DiasHasta.HasValue, () =>
        {
            RuleFor(x => x.DiasHasta!.Value)
                .GreaterThanOrEqualTo(x => x.DiasDesde!.Value)
                .WithMessage("Los días hasta no pueden ser menores a los días desde.");
        });
    }
}
