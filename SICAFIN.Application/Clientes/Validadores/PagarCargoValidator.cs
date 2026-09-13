using FluentValidation;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common.Validaciones;

namespace SICAFIN.Application.Clientes.Validadores;

internal sealed class PagarCargoValidator : AbstractValidator<PagarCargo>
{
    public PagarCargoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CargoClienteId)
            .NotEmpty().WithMessage("El cargo del cliente es obligatorio.");

        RuleFor(x => x.Monto)
            .MontoPositivoMoneda("El monto del pago debe ser mayor a cero.");

        RuleFor(x => x.MedioPagoId)
            .NotEmpty().WithMessage("El medio de pago es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
