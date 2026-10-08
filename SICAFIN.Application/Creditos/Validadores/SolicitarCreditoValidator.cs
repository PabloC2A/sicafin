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

        RuleForEach(x => x.Garantes).ChildRules(garante =>
        {
            garante.When(g => g.Tipo == SICAFIN.Domain.Creditos.TipoGarante.Socio, () =>
            {
                garante.RuleFor(g => g.ClienteGaranteId)
                    .NotEmpty().WithMessage("El cliente garante es obligatorio.");
            });
            garante.When(g => g.Tipo == SICAFIN.Domain.Creditos.TipoGarante.Externo, () =>
            {
                garante.RuleFor(g => g.Nombres)
                    .NotEmpty().WithMessage("Los nombres del garante externo son obligatorios.");
                garante.RuleFor(g => g.Cedula)
                    .NotEmpty().WithMessage("La cédula del garante externo es obligatoria.");
            });
            garante.RuleFor(g => g.MontoGarantia)
                .MontoPositivoMoneda("El monto de la garantía debe ser mayor a cero.");
        });

        RuleForEach(x => x.Garantias).ChildRules(garantia =>
        {
            garantia.RuleFor(g => g.Descripcion)
                .NotEmpty().WithMessage("La descripción de la garantía es obligatoria.")
                .MaximumLength(200).WithMessage("La descripción no puede superar 200 caracteres.");
            garantia.RuleFor(g => g.ValorDeclarado)
                .MontoPositivoMoneda();
        });
    }
}
