using FluentValidation;
using SICAFIN.Application.Creditos.Comandos;

namespace SICAFIN.Application.Creditos.Validadores;

internal sealed class GenerarDevengoMensualValidator : AbstractValidator<GenerarDevengoMensual>
{
    public GenerarDevengoMensualValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Anio)
            .InclusiveBetween(2000, 2100).WithMessage("El año no es válido.");

        RuleFor(x => x.Mes)
            .InclusiveBetween(1, 12).WithMessage("El mes no es válido.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario es obligatorio.");
    }
}
