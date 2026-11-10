using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class CambiarTarifaImpuestoValidator : AbstractValidator<CambiarTarifaImpuesto>
{
    public CambiarTarifaImpuestoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.GrupoId)
            .NotEmpty().WithMessage("El grupo de impuestos es obligatorio.");

        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre de la tarifa es obligatorio.")
            .MaximumLength(100).WithMessage("El nombre no puede superar 100 caracteres.");

        RuleFor(x => x.Porcentaje)
            .InclusiveBetween(0, 100).WithMessage("El porcentaje debe estar entre 0 y 100.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");

        When(x => !string.IsNullOrWhiteSpace(x.CuentaDebeCodigo), () =>
        {
            RuleFor(x => x.CuentaDebeCodigo)
                .MaximumLength(30).WithMessage("El código de cuenta deudora no puede superar 30 caracteres.");
        });

        When(x => !string.IsNullOrWhiteSpace(x.CuentaHaberCodigo), () =>
        {
            RuleFor(x => x.CuentaHaberCodigo)
                .MaximumLength(30).WithMessage("El código de cuenta acreedora no puede superar 30 caracteres.");
        });
    }
}
