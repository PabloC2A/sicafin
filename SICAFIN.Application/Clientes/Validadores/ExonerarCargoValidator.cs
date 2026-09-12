using FluentValidation;
using SICAFIN.Application.Clientes.Comandos;

namespace SICAFIN.Application.Clientes.Validadores;

internal sealed class ExonerarCargoValidator : AbstractValidator<ExonerarCargo>
{
    public ExonerarCargoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CargoClienteId)
            .NotEmpty().WithMessage("El cargo del cliente es obligatorio.");

        RuleFor(x => x.Monto)
            .GreaterThan(0).WithMessage("El monto a exonerar debe ser mayor a cero.");

        RuleFor(x => x.Motivo)
            .NotEmpty().WithMessage("El motivo de exoneración es obligatorio.")
            .MaximumLength(500).WithMessage("El motivo no puede superar 500 caracteres.");

        RuleFor(x => x.MedioPagoId)
            .NotEmpty().WithMessage("El medio de pago es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que exonera es obligatorio.");
    }
}
