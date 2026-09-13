using FluentValidation;
using SICAFIN.Application.Common.Validaciones;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Validadores;

internal sealed class RegistrarAsientoManualValidator : AbstractValidator<RegistrarAsientoManual>
{
    public RegistrarAsientoManualValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Tipo)
            .NotEmpty().WithMessage("El tipo de asiento es obligatorio.")
            .IsEnumName(typeof(TipoAsiento), caseSensitive: false)
            .WithMessage("Tipo de asiento no válido.");

        RuleFor(x => x.Detalle)
            .NotEmpty().WithMessage("El detalle o glosa del asiento es obligatorio.")
            .MaximumLength(250).WithMessage("El detalle no puede superar 250 caracteres.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");

        RuleFor(x => x.Partidas)
            .NotNull().WithMessage("Las partidas contables son obligatorias.")
            .Must(p => p is not null && p.Count >= 2)
            .WithMessage("El asiento debe tener al menos dos partidas contables.");

        When(x => x.Partidas is not null && x.Partidas.Count >= 2, () =>
        {
            RuleForEach(x => x.Partidas).ChildRules(partida =>
            {
                partida.RuleFor(p => p.CuentaCodigo)
                    .NotEmpty().WithMessage("El código de cuenta es obligatorio en todas las partidas.");

                partida.RuleFor(p => p.Debe)
                    .MontoNoNegativoMoneda();

                partida.RuleFor(p => p.Haber)
                    .MontoNoNegativoMoneda();

                partida.RuleFor(p => p)
                    .Must(p => (p.Debe > 0 && p.Haber == 0) || (p.Haber > 0 && p.Debe == 0))
                    .WithMessage("Cada partida debe ser exclusivamente débito o crédito.");
            });

            RuleFor(x => x.Partidas)
                .Must(partidas =>
                {
                    var totalDebe = partidas.Sum(p => p.Debe);
                    var totalHaber = partidas.Sum(p => p.Haber);
                    return totalDebe == totalHaber;
                })
                .WithMessage("El asiento contable no está cuadrado. La suma de débitos debe ser igual a la suma de créditos.");
        });
    }
}
