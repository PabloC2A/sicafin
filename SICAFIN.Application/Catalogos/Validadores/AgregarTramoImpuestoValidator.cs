using FluentValidation;
using SICAFIN.Application.Catalogos.Comandos;

namespace SICAFIN.Application.Catalogos.Validadores;

internal sealed class AgregarTramoImpuestoValidator : AbstractValidator<AgregarTramoImpuesto>
{
    public AgregarTramoImpuestoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.GrupoId)
            .NotEmpty().WithMessage("El grupo de impuestos es obligatorio.");

        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre del tramo es obligatorio.")
            .MaximumLength(100).WithMessage("El nombre no puede superar 100 caracteres.");

        RuleFor(x => x.Porcentaje)
            .InclusiveBetween(0, 100).WithMessage("El porcentaje debe estar entre 0 y 100.");

        RuleFor(x => x.CuentaDebeCodigo)
            .NotEmpty().WithMessage("La cuenta contable deudora es obligatoria.")
            .MaximumLength(30).WithMessage("El código de cuenta deudora no puede superar 30 caracteres.");

        RuleFor(x => x.CuentaHaberCodigo)
            .NotEmpty().WithMessage("La cuenta contable acreedora es obligatoria.")
            .MaximumLength(30).WithMessage("El código de cuenta acreedora no puede superar 30 caracteres.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario que registra es obligatorio.");

        When(x => x.VigenteHasta.HasValue, () =>
        {
            RuleFor(x => x.VigenteHasta!.Value)
                .GreaterThanOrEqualTo(x => x.VigenteDesde)
                .WithMessage("La fecha de vigencia final debe ser posterior o igual a la inicial.");
        });
    }
}
