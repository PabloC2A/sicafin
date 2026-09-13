using FluentValidation;
using SICAFIN.Application.Clientes.Comandos;

namespace SICAFIN.Application.Clientes.Validadores;

internal sealed class ActualizarClienteValidator : AbstractValidator<ActualizarCliente>
{
    public ActualizarClienteValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ClienteId)
            .NotEmpty().WithMessage("El cliente es obligatorio.");

        RuleFor(x => x.Nombres)
            .NotEmpty().WithMessage("Los nombres son obligatorios.")
            .MaximumLength(100).WithMessage("Los nombres no pueden superar 100 caracteres.");

        RuleFor(x => x.Apellidos)
            .NotEmpty().WithMessage("Los apellidos son obligatorios.")
            .MaximumLength(100).WithMessage("Los apellidos no pueden superar 100 caracteres.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");

        When(x => !string.IsNullOrWhiteSpace(x.Email), () =>
        {
            RuleFor(x => x.Email)
                .EmailAddress().WithMessage("El formato del correo electrónico no es válido.");
        });

        When(x => !string.IsNullOrWhiteSpace(x.Telefono), () =>
        {
            RuleFor(x => x.Telefono)
                .MaximumLength(20).WithMessage("El teléfono no puede superar 20 caracteres.");
        });

        When(x => !string.IsNullOrWhiteSpace(x.Celular), () =>
        {
            RuleFor(x => x.Celular)
                .MaximumLength(20).WithMessage("El celular no puede superar 20 caracteres.");
        });

        When(x => !string.IsNullOrWhiteSpace(x.Genero), () =>
        {
            RuleFor(x => x.Genero!)
                .IsEnumName(typeof(SICAFIN.Domain.Clientes.Genero), caseSensitive: false)
                .WithMessage("Género no válido.");
        });
    }
}
