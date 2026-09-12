using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class MapearProductoCanastaValidator : AbstractValidator<MapearProductoCanasta>
{
    public MapearProductoCanastaValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ProductoCreditoId)
            .NotEmpty().WithMessage("El producto de crédito es obligatorio.");

        RuleFor(x => x.CanastaId)
            .NotEmpty().WithMessage("La canasta de mora es obligatoria.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que realiza el mapeo es obligatorio.");
    }
}
