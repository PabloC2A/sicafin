using FluentValidation;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Common.Validaciones;
using SICAFIN.Application.Productos.Validadores;

namespace SICAFIN.Application.Ahorros.Validadores;

internal sealed class SolicitarCuentaAhorroValidator : AbstractValidator<SolicitarCuentaAhorro>
{
    public SolicitarCuentaAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.ClienteId).NotEmpty().WithMessage("El cliente es obligatorio.");
        RuleFor(x => x.ProductoAhorroId).NotEmpty().WithMessage("El producto de ahorro es obligatorio.");
        RuleFor(x => x.UsuarioId).NotEmpty().WithMessage("El usuario que registra es obligatorio.");

        When(x => x.SaldoMinimoApertura is not null, () =>
            RuleFor(x => x.SaldoMinimoApertura!.Value)
                .MontoNoNegativoMoneda("El saldo mínimo de apertura no puede ser negativo.")
                .OverridePropertyName(nameof(SolicitarCuentaAhorro.SaldoMinimoApertura)));

        When(x => x.TasaInteresAnual is not null, () =>
            RuleFor(x => x.TasaInteresAnual!.Value)
                .PorcentajeTasa(0, 100)
                .OverridePropertyName(nameof(SolicitarCuentaAhorro.TasaInteresAnual)));

        RuleFor(x => x.Ajustes!).SetValidator(new TerminosAhorroDtoValidator()).When(x => x.Ajustes is not null);
    }
}

internal sealed class AprobarCuentaAhorroValidator : AbstractValidator<AprobarCuentaAhorro>
{
    public AprobarCuentaAhorroValidator()
    {
        RuleFor(x => x.CuentaId).NotEmpty().WithMessage("La cuenta de ahorro es obligatoria.");
        RuleFor(x => x.UsuarioId).NotEmpty().WithMessage("El usuario que aprueba es obligatorio.");
    }
}

internal sealed class DeshacerAprobacionCuentaAhorroValidator : AbstractValidator<DeshacerAprobacionCuentaAhorro>
{
    public DeshacerAprobacionCuentaAhorroValidator()
    {
        RuleFor(x => x.CuentaId).NotEmpty().WithMessage("La cuenta de ahorro es obligatoria.");
        RuleFor(x => x.UsuarioId).NotEmpty().WithMessage("El usuario es obligatorio.");
    }
}

internal sealed class RechazarCuentaAhorroValidator : AbstractValidator<RechazarCuentaAhorro>
{
    public RechazarCuentaAhorroValidator()
    {
        RuleFor(x => x.CuentaId).NotEmpty().WithMessage("La cuenta de ahorro es obligatoria.");
        RuleFor(x => x.UsuarioId).NotEmpty().WithMessage("El usuario que rechaza es obligatorio.");
        RuleFor(x => x.Motivo).NotEmpty().WithMessage("El motivo del rechazo es obligatorio.")
            .MaximumLength(500).WithMessage("El motivo no puede superar 500 caracteres.");
    }
}

internal sealed class RetirarSolicitudCuentaAhorroValidator : AbstractValidator<RetirarSolicitudCuentaAhorro>
{
    public RetirarSolicitudCuentaAhorroValidator()
    {
        RuleFor(x => x.CuentaId).NotEmpty().WithMessage("La cuenta de ahorro es obligatoria.");
        RuleFor(x => x.UsuarioId).NotEmpty().WithMessage("El usuario es obligatorio.");
        RuleFor(x => x.Motivo).NotEmpty().WithMessage("El motivo del retiro de la solicitud es obligatorio.")
            .MaximumLength(500).WithMessage("El motivo no puede superar 500 caracteres.");
    }
}

internal sealed class ActivarCuentaAhorroValidator : AbstractValidator<ActivarCuentaAhorro>
{
    public ActivarCuentaAhorroValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CuentaId).NotEmpty().WithMessage("La cuenta de ahorro es obligatoria.");
        RuleFor(x => x.UsuarioId).NotEmpty().WithMessage("El usuario que activa es obligatorio.");

        When(x => x.DepositoInicial.HasValue, () =>
        {
            RuleFor(x => x.DepositoInicial!.Value)
                .MontoPositivoMoneda("El depósito inicial debe ser mayor a cero.")
                .OverridePropertyName(nameof(ActivarCuentaAhorro.DepositoInicial));

            RuleFor(x => x.MedioPagoId)
                .NotEmpty().WithMessage("El medio de pago del depósito inicial es obligatorio.");
        });
    }
}
