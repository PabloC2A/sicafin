using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Common.Validaciones;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class ActualizarCargoValidator : AbstractValidator<ActualizarCargo>
{
    public ActualizarCargoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CargoId)
            .NotEmpty().WithMessage("El cargo es obligatorio.");

        RuleFor(x => x.Monto)
            .MontoNoNegativoMoneda();

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que actualiza es obligatorio.");

        When(x => !string.IsNullOrWhiteSpace(x.Descripcion), () =>
        {
            RuleFor(x => x.Descripcion)
                .MaximumLength(200).WithMessage("La descripción no puede superar 200 caracteres.");
        });

        When(x => x.MesCobro.HasValue, () =>
            RuleFor(x => x.MesCobro!.Value).InclusiveBetween(1, 12).WithMessage("El mes de cobro debe estar entre 1 y 12."));

        When(x => x.DiaCobro.HasValue, () =>
            RuleFor(x => x.DiaCobro!.Value).InclusiveBetween(1, 31).WithMessage("El día de cobro debe estar entre 1 y 31."));

        When(x => x.Intervalo.HasValue, () =>
            RuleFor(x => x.Intervalo!.Value).GreaterThan(0).WithMessage("El intervalo debe ser mayor a cero."));

        When(x => !string.IsNullOrWhiteSpace(x.CuentaIngresoCodigo), () =>
            RuleFor(x => x.CuentaIngresoCodigo)
                .MaximumLength(30).WithMessage("El código de la cuenta de ingreso no puede superar 30 caracteres."));
    }
}
