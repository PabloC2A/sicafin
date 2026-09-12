using FluentValidation;
using SICAFIN.Application.Productos.Comandos;

namespace SICAFIN.Application.Productos.Validadores;

internal sealed class CrearProductoAporteValidator : AbstractValidator<CrearProductoAporte>
{
    public CrearProductoAporteValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre del producto de aporte es obligatorio.")
            .MaximumLength(100).WithMessage("El nombre no puede superar 100 caracteres.");

        RuleFor(x => x.ValorNominal)
            .GreaterThan(0).WithMessage("El valor nominal del certificado debe ser mayor a cero.");

        RuleFor(x => x.MinimoCertificados)
            .GreaterThan(0).WithMessage("El mínimo de certificados debe ser al menos uno.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
