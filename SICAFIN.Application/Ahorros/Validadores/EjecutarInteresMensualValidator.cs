using FluentValidation;
using SICAFIN.Application.Ahorros.Comandos;

namespace SICAFIN.Application.Ahorros.Validadores;

internal sealed class EjecutarInteresMensualValidator : AbstractValidator<EjecutarInteresMensual>
{
    public EjecutarInteresMensualValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que ejecuta el cálculo es obligatorio.");
    }
}
