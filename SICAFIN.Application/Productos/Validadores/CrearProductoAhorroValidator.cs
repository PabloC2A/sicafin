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
            .MaximumLength(ProductoAhorro.LongitudMaximaNombre)
            .WithMessage($"El nombre no puede superar {ProductoAhorro.LongitudMaximaNombre} caracteres.");

        // Fineract: shortName es obligatorio y de hasta 4 caracteres.
        RuleFor(x => x.NombreCorto)
            .NotEmpty().WithMessage("El nombre corto del producto de ahorro es obligatorio.")
            .MaximumLength(ProductoAhorro.LongitudMaximaNombreCorto)
            .WithMessage($"El nombre corto no puede superar {ProductoAhorro.LongitudMaximaNombreCorto} caracteres.");

        RuleFor(x => x.Descripcion)
            .MaximumLength(ProductoAhorro.LongitudMaximaDescripcion)
            .WithMessage($"La descripción no puede superar {ProductoAhorro.LongitudMaximaDescripcion} caracteres.");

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

        RuleFor(x => x.Terminos!).SetValidator(new TerminosAhorroDtoValidator()).When(x => x.Terminos is not null);
        RuleFor(x => x.Inactividad!).SetValidator(new InactividadAhorroDtoValidator()).When(x => x.Inactividad is not null);

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
