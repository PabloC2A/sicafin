using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Common.Validaciones;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class CrearCargoValidator : AbstractValidator<CrearCargo>
{
    public CrearCargoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre del cargo es obligatorio.")
            .MaximumLength(100).WithMessage("El nombre no puede superar 100 caracteres.");

        RuleFor(x => x.Monto)
            .MontoPositivoMoneda("El monto del cargo debe ser mayor a cero.");

        RuleFor(x => x.AplicaA)
            .NotEmpty().WithMessage("El destino de aplicación del cargo es obligatorio.")
            .IsEnumName(typeof(AplicaCargoA), caseSensitive: false)
            .WithMessage("Tipo de aplicación no válido.");

        RuleFor(x => x.Momento)
            .NotEmpty().WithMessage("El momento de aplicación del cargo es obligatorio.")
            .IsEnumName(typeof(MomentoCargo), caseSensitive: false)
            .WithMessage("Momento de cargo no válido.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");

        When(x => !string.IsNullOrWhiteSpace(x.TipoCalculo), () =>
        {
            RuleFor(x => x.TipoCalculo)
                .IsEnumName(typeof(TipoCalculoCargo), caseSensitive: false)
                .WithMessage("Tipo de cálculo no válido.");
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
