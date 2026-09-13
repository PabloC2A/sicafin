using FluentValidation;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Common.Validaciones;

namespace SICAFIN.Application.Aportes.Validadores;

internal sealed class DistribuirExcedentesValidator : AbstractValidator<DistribuirExcedentes>
{
    public DistribuirExcedentesValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Ejercicio)
            .GreaterThan(2000).WithMessage("El ejercicio contable debe ser un año válido posterior al 2000.");

        RuleFor(x => x.MontoTotal)
            .MontoPositivoMoneda();

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
