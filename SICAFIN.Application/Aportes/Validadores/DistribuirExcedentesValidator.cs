using FluentValidation;
using SICAFIN.Application.Aportes.Comandos;

namespace SICAFIN.Application.Aportes.Validadores;

internal sealed class DistribuirExcedentesValidator : AbstractValidator<DistribuirExcedentes>
{
    public DistribuirExcedentesValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Ejercicio)
            .GreaterThan(2000).WithMessage("El ejercicio contable debe ser un año válido posterior al 2000.");

        RuleFor(x => x.MontoTotal)
            .GreaterThan(0).WithMessage("El monto total a distribuir debe ser mayor a cero.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
