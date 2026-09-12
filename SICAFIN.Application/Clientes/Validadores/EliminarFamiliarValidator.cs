using FluentValidation;
using SICAFIN.Application.Clientes.Comandos;

namespace SICAFIN.Application.Clientes.Validadores;

internal sealed class EliminarFamiliarValidator : AbstractValidator<EliminarFamiliar>
{
    public EliminarFamiliarValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ClienteId)
            .NotEmpty().WithMessage("El cliente es obligatorio.");

        RuleFor(x => x.FamiliarId)
            .NotEmpty().WithMessage("El familiar es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que elimina es obligatorio.");
    }
}
