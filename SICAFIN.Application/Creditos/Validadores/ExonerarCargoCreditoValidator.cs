using FluentValidation;
using SICAFIN.Application.Creditos.Comandos;

namespace SICAFIN.Application.Creditos.Validadores;

internal sealed class ExonerarCargoCreditoValidator : AbstractValidator<ExonerarCargoCredito>
{
    public ExonerarCargoCreditoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CreditoId)
            .NotEmpty().WithMessage("El crédito es obligatorio.");

        RuleFor(x => x.Indice)
            .GreaterThanOrEqualTo(0).WithMessage("El índice del cargo debe ser mayor o igual a cero.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que exonera el cargo es obligatorio.");

        When(x => !string.IsNullOrWhiteSpace(x.Motivo), () =>
        {
            RuleFor(x => x.Motivo)
                .MaximumLength(500).WithMessage("El motivo no puede superar 500 caracteres.");
        });
    }
}
