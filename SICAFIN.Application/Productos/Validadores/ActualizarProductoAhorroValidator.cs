using FluentValidation;
using SICAFIN.Application.Common.Validaciones;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Productos.Validadores;

internal sealed class ActualizarProductoAhorroValidator : AbstractValidator<ActualizarProductoAhorro>
{
    public ActualizarProductoAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ProductoId)
            .NotEmpty().WithMessage("El producto es obligatorio.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que actualiza es obligatorio.");

        // Un dato que llega no puede quedar vacío: solo se omite el que no se quiere cambiar.
        When(x => x.Nombre is not null, () =>
            RuleFor(x => x.Nombre)
                .NotEmpty().WithMessage("El nombre del producto de ahorro no puede quedar vacío.")
                .MaximumLength(ProductoAhorro.LongitudMaximaNombre)
                .WithMessage($"El nombre no puede superar {ProductoAhorro.LongitudMaximaNombre} caracteres."));

        When(x => x.NombreCorto is not null, () =>
            RuleFor(x => x.NombreCorto)
                .NotEmpty().WithMessage("El nombre corto del producto de ahorro no puede quedar vacío.")
                .MaximumLength(ProductoAhorro.LongitudMaximaNombreCorto)
                .WithMessage($"El nombre corto no puede superar {ProductoAhorro.LongitudMaximaNombreCorto} caracteres."));

        // Fineract: al actualizar, la descripción que llega no puede ser un texto en blanco.
        When(x => x.Descripcion is not null, () =>
            RuleFor(x => x.Descripcion)
                .NotEmpty().WithMessage("La descripción del producto de ahorro no puede quedar vacía.")
                .MaximumLength(ProductoAhorro.LongitudMaximaDescripcion)
                .WithMessage($"La descripción no puede superar {ProductoAhorro.LongitudMaximaDescripcion} caracteres."));

        When(x => x.TasaInteresAnual is not null, () =>
            RuleFor(x => x.TasaInteresAnual!.Value).PorcentajeTasa(0, 100));

        When(x => x.SaldoMinimoApertura is not null, () =>
            RuleFor(x => x.SaldoMinimoApertura!.Value).MontoNoNegativoMoneda());

        RuleFor(x => x.Terminos!).SetValidator(new TerminosAhorroDtoValidator()).When(x => x.Terminos is not null);
        RuleFor(x => x.Inactividad!).SetValidator(new InactividadAhorroDtoValidator()).When(x => x.Inactividad is not null);
    }
}
