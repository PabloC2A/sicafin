using FluentValidation;
using SICAFIN.Application.Contabilidad.Comandos;

namespace SICAFIN.Application.Contabilidad.Validadores;

internal sealed class CrearMapeoContableValidator : AbstractValidator<CrearMapeoContable>
{
    public CrearMapeoContableValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ProductoId)
            .NotEmpty().WithMessage("El producto es obligatorio.");

        RuleFor(x => x.Operacion)
            .NotEmpty().WithMessage("La operación es obligatoria.")
            .MaximumLength(50).WithMessage("La operación no puede superar 50 caracteres.");

        RuleFor(x => x.CuentaDebeCodigo)
            .NotEmpty().WithMessage("La cuenta deudora es obligatoria.")
            .MaximumLength(30).WithMessage("El código de cuenta deudora no puede superar 30 caracteres.");

        RuleFor(x => x.CuentaHaberCodigo)
            .NotEmpty().WithMessage("La cuenta acreedora es obligatoria.")
            .MaximumLength(30).WithMessage("El código de cuenta acreedora no puede superar 30 caracteres.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");

        When(x => !string.IsNullOrWhiteSpace(x.Descripcion), () =>
        {
            RuleFor(x => x.Descripcion)
                .MaximumLength(200).WithMessage("La descripción no puede superar 200 caracteres.");
        });
    }
}
