using FluentValidation;
using SICAFIN.Application.Aportes.Comandos;

namespace SICAFIN.Application.Aportes.Validadores;

public sealed class CerrarCuentaAporteValidator : AbstractValidator<CerrarCuentaAporte>
{
    public CerrarCuentaAporteValidator()
    {
        RuleFor(x => x.CuentaId)
            .NotEmpty().WithMessage("La cuenta de aportes es obligatoria.");

        RuleFor(x => x.MedioPagoId)
            .NotEmpty().WithMessage("El medio de pago es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
