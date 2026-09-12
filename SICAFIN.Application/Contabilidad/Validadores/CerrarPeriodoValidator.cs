using FluentValidation;
using SICAFIN.Application.Contabilidad.Comandos;

namespace SICAFIN.Application.Contabilidad.Validadores;

internal sealed class CerrarPeriodoValidator : AbstractValidator<CerrarPeriodo>
{
    public CerrarPeriodoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Anio)
            .InclusiveBetween(2000, 2100).WithMessage("El año debe ser válido entre 2000 y 2100.");

        RuleFor(x => x.Mes)
            .InclusiveBetween(1, 12).WithMessage("El mes debe ser válido entre 1 y 12.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
