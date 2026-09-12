using FluentValidation;
using SICAFIN.Application.Clientes.Comandos;

namespace SICAFIN.Application.Clientes.Validadores;

internal sealed class ReactivarClienteValidator : AbstractValidator<ReactivarCliente>
{
    public ReactivarClienteValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ClienteId)
            .NotEmpty().WithMessage("El cliente es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que reactiva es obligatorio.");

        When(x => !string.IsNullOrWhiteSpace(x.Motivo), () =>
        {
            RuleFor(x => x.Motivo)
                .MaximumLength(500).WithMessage("El motivo no puede superar 500 caracteres.");
        });
    }
}
