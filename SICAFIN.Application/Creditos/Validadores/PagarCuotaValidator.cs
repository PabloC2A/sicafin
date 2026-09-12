using FluentValidation;
using SICAFIN.Application.Creditos.Comandos;

namespace SICAFIN.Application.Creditos.Validadores;

public sealed class PagarCuotaValidator : AbstractValidator<PagarCuota>
{
    public PagarCuotaValidator()
    {
        RuleFor(x => x.CreditoId)
            .NotEmpty().WithMessage("El crédito es obligatorio.");

        RuleFor(x => x.Monto)
            .GreaterThan(0).WithMessage("El monto a pagar debe ser mayor a cero.");

        RuleFor(x => x.MedioPagoId)
            .NotEmpty().WithMessage("El medio de pago es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra el pago es obligatorio.");
    }
}
