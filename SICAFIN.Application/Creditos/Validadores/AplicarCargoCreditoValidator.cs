using FluentValidation;
using SICAFIN.Application.Common.Validaciones;
using SICAFIN.Application.Creditos.Comandos;

namespace SICAFIN.Application.Creditos.Validadores;

internal sealed class AplicarCargoCreditoValidator : AbstractValidator<AplicarCargoCredito>
{
    public AplicarCargoCreditoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CreditoId)
            .NotEmpty().WithMessage("El crédito es obligatorio.");

        RuleFor(x => x.CargoId)
            .NotEmpty().WithMessage("El cargo es obligatorio.");

        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre del cargo es obligatorio.")
            .MaximumLength(100).WithMessage("El nombre no puede superar 100 caracteres.");

        RuleFor(x => x.Tipo)
            .IsInEnum().WithMessage("Tipo de cargo de crédito no válido.");

        RuleFor(x => x.Momento)
            .IsInEnum().WithMessage("Momento de cargo de crédito no válido.");

        RuleFor(x => x.Monto)
            .MontoPositivoMoneda("El monto del cargo debe ser mayor a cero.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que aplica el cargo es obligatorio.");

        When(x => x.CuotaNumero.HasValue, () =>
        {
            RuleFor(x => x.CuotaNumero!.Value)
                .GreaterThan(0).WithMessage("El número de cuota debe ser mayor a cero.");
        });
    }
}
