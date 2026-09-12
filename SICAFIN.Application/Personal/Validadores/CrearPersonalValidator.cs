using FluentValidation;
using SICAFIN.Application.Personal.Comandos;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Personal.Validadores;

internal sealed class CrearPersonalValidator : AbstractValidator<CrearPersonal>
{
    public CrearPersonalValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Nombres)
            .NotEmpty().WithMessage("Los nombres son obligatorios.")
            .MaximumLength(100).WithMessage("Los nombres no pueden superar 100 caracteres.");

        RuleFor(x => x.Apellidos)
            .NotEmpty().WithMessage("Los apellidos son obligatorios.")
            .MaximumLength(100).WithMessage("Los apellidos no pueden superar 100 caracteres.");

        RuleFor(x => x.Cedula)
            .NotEmpty().WithMessage("La cédula es obligatoria.");

        When(x => !string.IsNullOrWhiteSpace(x.Cedula), () =>
        {
            RuleFor(x => x.Cedula)
                .Must(ValidadorCedula.EsValida)
                .WithMessage("La cédula ecuatoriana no es válida.");
        });

        RuleFor(x => x.SucursalId)
            .NotEmpty().WithMessage("La sucursal es obligatoria.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");

        When(x => !string.IsNullOrWhiteSpace(x.Email), () =>
        {
            RuleFor(x => x.Email)
                .EmailAddress().WithMessage("El formato del correo electrónico no es válido.");
        });

        When(x => !string.IsNullOrWhiteSpace(x.Celular), () =>
        {
            RuleFor(x => x.Celular)
                .MaximumLength(20).WithMessage("El celular no puede superar 20 caracteres.");
        });
    }
}
