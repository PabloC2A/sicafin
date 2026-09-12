using FluentValidation;
using SICAFIN.Application.Creditos.Comandos;

namespace SICAFIN.Application.Creditos.Validadores;

internal sealed class AnularCargoCreditoValidator : AbstractValidator<AnularCargoCredito>
{
    public AnularCargoCreditoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CreditoId)
            .NotEmpty().WithMessage("El crédito es obligatorio.");

        RuleFor(x => x.Indice)
            .GreaterThanOrEqualTo(0).WithMessage("El índice del cargo debe ser mayor o igual a cero.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que anula el cargo es obligatorio.");

        When(x => !string.IsNullOrWhiteSpace(x.Motivo), () =>
        {
            RuleFor(x => x.Motivo)
                .MaximumLength(500).WithMessage("El motivo no puede superar 500 caracteres.");
        });
    }
}
