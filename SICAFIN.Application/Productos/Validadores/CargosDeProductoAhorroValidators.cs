using FluentValidation;
using SICAFIN.Application.Productos.Comandos;

namespace SICAFIN.Application.Productos.Validadores;

internal sealed class AsociarCargoAProductoAhorroValidator : AbstractValidator<AsociarCargoAProductoAhorro>
{
    public AsociarCargoAProductoAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ProductoId).NotEmpty().WithMessage("El producto es obligatorio.");
        RuleFor(x => x.CargoId).NotEmpty().WithMessage("El cargo es obligatorio.");
        RuleFor(x => x.UsuarioId).NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}

internal sealed class QuitarCargoDeProductoAhorroValidator : AbstractValidator<QuitarCargoDeProductoAhorro>
{
    public QuitarCargoDeProductoAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ProductoId).NotEmpty().WithMessage("El producto es obligatorio.");
        RuleFor(x => x.CargoId).NotEmpty().WithMessage("El cargo es obligatorio.");
        RuleFor(x => x.UsuarioId).NotEmpty().WithMessage("El usuario que registra es obligatorio.");
    }
}
