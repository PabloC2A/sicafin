using FluentValidation;
using SICAFIN.Application.Common.Validaciones;
using SICAFIN.Application.Creditos.Comandos;

namespace SICAFIN.Application.Creditos.Validadores;

internal sealed class EjecutarGaranteValidator : AbstractValidator<EjecutarGarante>
{
    public EjecutarGaranteValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CreditoId)
            .NotEmpty().WithMessage("El crédito es obligatorio.");

        RuleFor(x => x.IndiceGarante)
            .GreaterThanOrEqualTo(0).WithMessage("El índice del garante no puede ser negativo.");

        RuleFor(x => x.Monto)
            .MontoPositivoMoneda();

        RuleFor(x => x.MedioPagoId)
            .NotEmpty().WithMessage("El medio de pago es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que ejecuta la garantía es obligatorio.");
    }
}
