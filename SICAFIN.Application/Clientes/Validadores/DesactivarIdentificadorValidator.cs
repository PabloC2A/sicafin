using FluentValidation;
using SICAFIN.Application.Clientes.Comandos;

namespace SICAFIN.Application.Clientes.Validadores;

internal sealed class DesactivarIdentificadorValidator : AbstractValidator<DesactivarIdentificador>
{
    public DesactivarIdentificadorValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ClienteId)
            .NotEmpty().WithMessage("El cliente es obligatorio.");

        RuleFor(x => x.IdentificadorId)
            .NotEmpty().WithMessage("El identificador es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que desactiva es obligatorio.");
    }
}
