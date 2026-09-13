using FluentValidation;
using SICAFIN.Application.Common.Validaciones;
using SICAFIN.Application.Creditos.Comandos;

namespace SICAFIN.Application.Creditos.Validadores;

internal sealed class AgregarGaranteValidator : AbstractValidator<AgregarGarante>
{
    public AgregarGaranteValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CreditoId)
            .NotEmpty().WithMessage("El crédito es obligatorio.");

        RuleFor(x => x.ClienteGaranteId)
            .NotEmpty().WithMessage("El cliente garante es obligatorio.");

        RuleFor(x => x.MontoGarantia)
            .MontoPositivoMoneda("El monto de la garantía debe ser mayor a cero.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
