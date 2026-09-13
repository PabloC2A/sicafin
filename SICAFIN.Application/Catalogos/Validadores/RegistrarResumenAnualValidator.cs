using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Common.Validaciones;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class RegistrarResumenAnualValidator : AbstractValidator<RegistrarResumenAnual>
{
    public RegistrarResumenAnualValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Anio)
            .InclusiveBetween(1900, 2100).WithMessage("El año debe ser válido.");

        RuleFor(x => x.CuentaCodigo)
            .NotEmpty().WithMessage("El código de cuenta es obligatorio.")
            .MaximumLength(30).WithMessage("El código de cuenta no puede superar 30 caracteres.");

        RuleFor(x => x.OficinaCodigo)
            .NotEmpty().WithMessage("El código de oficina es obligatorio.")
            .MaximumLength(30).WithMessage("El código de oficina no puede superar 30 caracteres.");

        RuleFor(x => x.MonedaCodigo)
            .NotEmpty().WithMessage("El código de moneda es obligatorio.")
            .MaximumLength(10).WithMessage("El código de moneda no puede superar 10 caracteres.");

        RuleFor(x => x.Debe)
            .MontoNoNegativoMoneda();

        RuleFor(x => x.Haber)
            .MontoNoNegativoMoneda();

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
