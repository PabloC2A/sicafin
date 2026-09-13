using FluentValidation;
using SICAFIN.Application.Common.Validaciones;
using SICAFIN.Application.Creditos.Comandos;

namespace SICAFIN.Application.Creditos.Validadores;

internal sealed class SolicitarReestructuraValidator : AbstractValidator<SolicitarReestructura>
{
    public SolicitarReestructuraValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CreditoId)
            .NotEmpty().WithMessage("El crédito es obligatorio.");

        RuleFor(x => x.Tipo)
            .IsInEnum().WithMessage("Tipo de reestructura no válido.");

        RuleFor(x => x.MesesExtra)
            .GreaterThanOrEqualTo(0).WithMessage("Los meses extra no pueden ser negativos.");

        RuleFor(x => x.MesesGracia)
            .GreaterThanOrEqualTo(0).WithMessage("Los meses de gracia no pueden ser negativos.");

        RuleFor(x => x.Motivo)
            .NotEmpty().WithMessage("El motivo de la reestructura es obligatorio.")
            .MaximumLength(500).WithMessage("El motivo no puede superar 500 caracteres.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que solicita la reestructura es obligatorio.");

        When(x => x.NuevaTasaAnual.HasValue, () =>
        {
            RuleFor(x => x.NuevaTasaAnual!.Value)
                .PorcentajeTasa(0, 100);
        });
    }
}
