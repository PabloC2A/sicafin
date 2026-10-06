using FluentValidation;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Validadores;

internal sealed class ActualizarFamiliarValidator : AbstractValidator<ActualizarFamiliar>
{
    public ActualizarFamiliarValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(x => x.FamiliarId).NotEmpty();

        RuleFor(x => x.ClienteId)
            .NotEmpty().WithMessage("El cliente es obligatorio.");

        RuleFor(x => x.Nombres)
            .NotEmpty().WithMessage("Los nombres del familiar son obligatorios.")
            .MaximumLength(100).WithMessage("Los nombres no pueden superar 100 caracteres.");

        RuleFor(x => x.Parentesco)
            .NotEmpty().WithMessage("El parentesco es obligatorio.")
            .IsEnumName(typeof(Parentesco), caseSensitive: false)
            .WithMessage("Parentesco no válido.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");

        When(x => !string.IsNullOrWhiteSpace(x.Apellidos), () =>
        {
            RuleFor(x => x.Apellidos)
                .MaximumLength(100).WithMessage("Los apellidos no pueden superar 100 caracteres.");
        });

        When(x => !string.IsNullOrWhiteSpace(x.Telefono), () =>
        {
            RuleFor(x => x.Telefono)
                .MaximumLength(20).WithMessage("El teléfono no puede superar 20 caracteres.");
        });

        When(x => !string.IsNullOrWhiteSpace(x.Genero), () =>
        {
            RuleFor(x => x.Genero!)
                .IsEnumName(typeof(Genero), caseSensitive: false)
                .WithMessage("Género no válido.");
        });

        When(x => !string.IsNullOrWhiteSpace(x.Ocupacion), () =>
        {
            RuleFor(x => x.Ocupacion)
                .MaximumLength(100).WithMessage("La ocupación no puede superar 100 caracteres.");
        });

        When(x => !string.IsNullOrWhiteSpace(x.Observacion), () =>
        {
            RuleFor(x => x.Observacion)
                .MaximumLength(500).WithMessage("La observación no puede superar 500 caracteres.");
        });
    }
}
