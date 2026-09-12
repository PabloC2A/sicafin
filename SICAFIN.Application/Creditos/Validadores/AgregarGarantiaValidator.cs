using FluentValidation;
using SICAFIN.Application.Creditos.Comandos;

namespace SICAFIN.Application.Creditos.Validadores;

internal sealed class AgregarGarantiaValidator : AbstractValidator<AgregarGarantia>
{
    public AgregarGarantiaValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CreditoId)
            .NotEmpty().WithMessage("El crédito es obligatorio.");

        RuleFor(x => x.Descripcion)
            .NotEmpty().WithMessage("La descripción de la garantía es obligatoria.")
            .MaximumLength(200).WithMessage("La descripción no puede superar 200 caracteres.");

        RuleFor(x => x.ValorDeclarado)
            .GreaterThan(0).WithMessage("El valor declarado de la garantía debe ser mayor a cero.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
