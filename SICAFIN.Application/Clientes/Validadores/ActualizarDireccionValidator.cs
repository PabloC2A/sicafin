using FluentValidation;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Validadores;

internal sealed class ActualizarDireccionValidator : AbstractValidator<ActualizarDireccion>
{
    public ActualizarDireccionValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(x => x.DireccionId).NotEmpty();

        RuleFor(x => x.ClienteId)
            .NotEmpty().WithMessage("El cliente es obligatorio.");

        RuleFor(x => x.Tipo)
            .NotEmpty().WithMessage("El tipo de dirección es obligatorio.")
            .IsEnumName(typeof(TipoDireccion), caseSensitive: false)
            .WithMessage("Tipo de dirección no válido.");

        RuleFor(x => x.Ciudad)
            .NotEmpty().WithMessage("La ciudad es obligatoria.");

        RuleFor(x => x.Provincia)
            .NotEmpty().WithMessage("La provincia es obligatoria.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
