using FluentValidation;
using SICAFIN.Application.Ahorros.Comandos;

namespace SICAFIN.Application.Ahorros.Validadores;

internal sealed class EjecutarInteresMensualValidator : AbstractValidator<EjecutarInteresMensual>
{
    public EjecutarInteresMensualValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Dias)
            .InclusiveBetween(1, 31).WithMessage("Los días deben estar entre 1 y 31.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que ejecuta el cálculo es obligatorio.");
    }
}
