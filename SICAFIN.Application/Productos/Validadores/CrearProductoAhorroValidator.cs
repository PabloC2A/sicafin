using FluentValidation;
using SICAFIN.Application.Common.Validaciones;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Productos.Validadores;

internal sealed class CrearProductoAhorroValidator : AbstractValidator<CrearProductoAhorro>
{
    public CrearProductoAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre del producto de ahorro es obligatorio.")
            .MaximumLength(100).WithMessage("El nombre no puede superar 100 caracteres.");

        RuleFor(x => x.Tipo)
            .NotEmpty().WithMessage("El tipo de producto de ahorro es obligatorio.")
            .IsEnumName(typeof(TipoProductoAhorro), caseSensitive: false)
            .WithMessage("Tipo de producto no válido.");

        When(x => !string.IsNullOrWhiteSpace(x.TipoContabilidad), () =>
        {
            RuleFor(x => x.TipoContabilidad)
                .IsEnumName(typeof(TipoContabilidadAhorro), caseSensitive: false)
                .WithMessage("Tipo de contabilidad no válido.");
        });

        RuleFor(x => x.TasaInteresAnual)
            .PorcentajeTasa(0, 100);

        RuleFor(x => x.SaldoMinimoApertura)
            .MontoNoNegativoMoneda();

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
