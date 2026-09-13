using FluentValidation;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Validadores;

internal sealed class RegistrarClienteValidator : AbstractValidator<RegistrarCliente>
{
    public RegistrarClienteValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.NumeroDocumento)
            .NotEmpty().WithMessage("El número de documento es obligatorio.")
            .MaximumLength(20).WithMessage("El número de documento no puede superar 20 caracteres.");

        RuleFor(x => x.TipoDocumento)
            .NotEmpty().WithMessage("El tipo de documento es obligatorio.")
            .IsEnumName(typeof(TipoDocumento), caseSensitive: false)
            .WithMessage("Tipo de documento no válido.");

        When(x => !string.IsNullOrWhiteSpace(x.NumeroDocumento) &&
                  x.TipoDocumento.Equals("Cedula", StringComparison.OrdinalIgnoreCase), () =>
        {
            RuleFor(x => x.NumeroDocumento)
                .Must(ValidadorCedula.EsValida)
                .WithMessage("La cédula ecuatoriana no es válida.");
        });

        When(x => !string.IsNullOrWhiteSpace(x.NumeroDocumento) &&
                  x.TipoDocumento.Equals("Ruc", StringComparison.OrdinalIgnoreCase), () =>
        {
            RuleFor(x => x.NumeroDocumento)
                .Must(ValidadorCedula.EsRucValido)
                .WithMessage("El RUC ecuatoriano no es válido.");
        });

        RuleFor(x => x.Nombres)
            .NotEmpty().WithMessage("Los nombres son obligatorios.")
            .MaximumLength(100).WithMessage("Los nombres no pueden superar 100 caracteres.");

        RuleFor(x => x.Apellidos)
            .NotEmpty().WithMessage("Los apellidos son obligatorios.")
            .MaximumLength(100).WithMessage("Los apellidos no pueden superar 100 caracteres.");

        RuleFor(x => x.SucursalId)
            .NotEmpty().WithMessage("La sucursal es obligatoria.");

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
                .IsEnumName(typeof(Genero), caseSensitive: false)
                .WithMessage("Género no válido.");
        });
    }
}
