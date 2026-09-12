using FluentValidation;
using SICAFIN.Application.Contabilidad.Comandos;

namespace SICAFIN.Application.Contabilidad.Validadores;

internal sealed class CrearMapeoMedioPagoValidator : AbstractValidator<CrearMapeoMedioPago>
{
    public CrearMapeoMedioPagoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.MedioPagoId)
            .NotEmpty().WithMessage("El medio de pago es obligatorio.");

        RuleFor(x => x.CuentaCodigo)
            .NotEmpty().WithMessage("La cuenta contable es obligatoria.")
            .MaximumLength(30).WithMessage("El código de cuenta no puede superar 30 caracteres.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
