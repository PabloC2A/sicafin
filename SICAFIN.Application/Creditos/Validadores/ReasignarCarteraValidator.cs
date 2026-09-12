using FluentValidation;
using SICAFIN.Application.Creditos.Comandos;

namespace SICAFIN.Application.Creditos.Validadores;

internal sealed class ReasignarCarteraValidator : AbstractValidator<ReasignarCartera>
{
    public ReasignarCarteraValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.OficialOrigenId)
            .NotEmpty().WithMessage("El oficial de origen es obligatorio.");

        RuleFor(x => x.OficialDestinoId)
            .NotEmpty().WithMessage("El oficial de destino es obligatorio.")
            .NotEqual(x => x.OficialOrigenId).WithMessage("El oficial de destino debe ser diferente al de origen.");

        RuleFor(x => x.Motivo)
            .NotEmpty().WithMessage("El motivo del traspaso de cartera es obligatorio.")
            .MaximumLength(500).WithMessage("El motivo no puede superar 500 caracteres.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que realiza la reasignación es obligatorio.");
    }
}
