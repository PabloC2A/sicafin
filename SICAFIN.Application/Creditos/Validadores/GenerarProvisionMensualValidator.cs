using FluentValidation;
using SICAFIN.Application.Creditos.Comandos;

namespace SICAFIN.Application.Creditos.Validadores;

internal sealed class GenerarProvisionMensualValidator : AbstractValidator<GenerarProvisionMensual>
{
    public GenerarProvisionMensualValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Anio)
            .InclusiveBetween(1900, 2100).WithMessage("El año debe ser válido.");

        RuleFor(x => x.Mes)
            .InclusiveBetween(1, 12).WithMessage("El mes debe estar entre 1 y 12.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que genera la provisión es obligatorio.");
    }
}
