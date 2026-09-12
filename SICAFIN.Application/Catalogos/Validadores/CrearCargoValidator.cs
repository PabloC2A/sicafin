using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class CrearCargoValidator : AbstractValidator<CrearCargo>
{
    public CrearCargoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre del cargo es obligatorio.")
            .MaximumLength(100).WithMessage("El nombre no puede superar 100 caracteres.");

        RuleFor(x => x.Monto)
            .GreaterThan(0).WithMessage("El monto del cargo debe ser mayor a cero.");

        RuleFor(x => x.AplicaA)
            .NotEmpty().WithMessage("El destino de aplicación del cargo es obligatorio.");

        RuleFor(x => x.Momento)
            .NotEmpty().WithMessage("El momento de aplicación del cargo es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
