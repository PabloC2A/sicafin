using FluentValidation;
using SICAFIN.Application.Common.Validaciones;
using SICAFIN.Application.Creditos.Comandos;

namespace SICAFIN.Application.Creditos.Validadores;

internal sealed class SolicitarCreditoValidator : AbstractValidator<SolicitarCredito>
{
    public SolicitarCreditoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ClienteId)
            .NotEmpty().WithMessage("El cliente es obligatorio.");

        RuleFor(x => x.ProductoCreditoId)
            .NotEmpty().WithMessage("El producto de crédito es obligatorio.");

        RuleFor(x => x.Monto)
            .MontoPositivoMoneda("El monto solicitado debe ser mayor a cero.");

        RuleFor(x => x.PlazoMeses)
            .GreaterThan(0).WithMessage("El plazo en meses debe ser mayor a cero.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
