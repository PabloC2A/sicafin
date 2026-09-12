using FluentValidation;
using SICAFIN.Application.Clientes.Comandos;

namespace SICAFIN.Application.Clientes.Validadores;

internal sealed class DesactivarDireccionValidator : AbstractValidator<DesactivarDireccion>
{
    public DesactivarDireccionValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ClienteId)
            .NotEmpty().WithMessage("El cliente es obligatorio.");

        RuleFor(x => x.DireccionId)
            .NotEmpty().WithMessage("La dirección es obligatoria.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que desactiva es obligatorio.");
    }
}
