using FluentValidation;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Validadores;

internal sealed class ActualizarIdentificadorValidator : AbstractValidator<ActualizarIdentificador>
{
    public ActualizarIdentificadorValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(x => x.IdentificadorId).NotEmpty();

        RuleFor(x => x.ClienteId)
            .NotEmpty().WithMessage("El cliente es obligatorio.");

        RuleFor(x => x.TipoDocumento)
            .NotEmpty().WithMessage("El tipo de documento es obligatorio.")
            .IsEnumName(typeof(TipoDocumento), caseSensitive: false)
            .WithMessage("Tipo de documento no válido.");

        RuleFor(x => x.Numero)
            .NotEmpty().WithMessage("El número de documento es obligatorio.")
            .MaximumLength(50).WithMessage("El número de documento no puede superar 50 caracteres.");

        When(x => !string.IsNullOrWhiteSpace(x.Numero) &&
                  x.TipoDocumento.Equals("Cedula", StringComparison.OrdinalIgnoreCase), () =>
        {
            RuleFor(x => x.Numero)
                .Must(ValidadorCedula.EsValida)
                .WithMessage("La cédula ecuatoriana no es válida.");
        });

        When(x => !string.IsNullOrWhiteSpace(x.Numero) &&
                  x.TipoDocumento.Equals("Ruc", StringComparison.OrdinalIgnoreCase), () =>
        {
            RuleFor(x => x.Numero)
                .Must(ValidadorCedula.EsRucValido)
                .WithMessage("El RUC ecuatoriano no es válido.");
        });

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");

        When(x => !string.IsNullOrWhiteSpace(x.Descripcion), () =>
        {
            RuleFor(x => x.Descripcion)
                .MaximumLength(200).WithMessage("La descripción no puede superar 200 caracteres.");
        });

        When(x => x.FechaEmision.HasValue && x.FechaVencimiento.HasValue, () =>
        {
            RuleFor(x => x.FechaVencimiento!.Value)
                .GreaterThanOrEqualTo(x => x.FechaEmision!.Value)
                .WithMessage("La fecha de vencimiento debe ser posterior o igual a la fecha de emisión.");
        });
    }
}
