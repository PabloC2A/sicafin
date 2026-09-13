using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Common.Validaciones;
using SICAFIN.Domain.Catalogos;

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
            .MontoPositivoMoneda("El monto del cargo debe ser mayor a cero.");

        RuleFor(x => x.AplicaA)
            .NotEmpty().WithMessage("El destino de aplicación del cargo es obligatorio.")
            .IsEnumName(typeof(AplicaCargoA), caseSensitive: false)
            .WithMessage("Tipo de aplicación no válido.");

        RuleFor(x => x.Momento)
            .NotEmpty().WithMessage("El momento de aplicación del cargo es obligatorio.")
            .IsEnumName(typeof(MomentoCargo), caseSensitive: false)
            .WithMessage("Momento de cargo no válido.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
