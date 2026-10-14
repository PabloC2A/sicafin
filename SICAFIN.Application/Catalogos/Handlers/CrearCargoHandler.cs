using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Contabilidad;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class CrearCargoHandler(
    ICargoRepositorio cargos,
    ICuentaContableRepositorio cuentas,
    IUnitOfWork unitOfWork)
    : IManejadorComando<CrearCargo, Guid>
{
    public async Task<Resultado<Guid>> Handle(CrearCargo comando, CancellationToken ct)
    {
        var aplicaA = Enum.Parse<AplicaCargoA>(comando.AplicaA, true);
        var momento = Enum.Parse<MomentoCargo>(comando.Momento, true);
        var tipoCalculo = string.IsNullOrWhiteSpace(comando.TipoCalculo)
            ? TipoCalculoCargo.Fijo
            : Enum.Parse<TipoCalculoCargo>(comando.TipoCalculo, true);

        var existente = await cargos.ObtenerPorNombreAsync(comando.Nombre.Trim(), ct);
        if (existente is not null)
            return DomainError.Conflict($"Ya existe un cargo '{comando.Nombre}'.");

        var errorCuenta = await CuentaIngresoDelCargo.ValidarAsync(
            cuentas, comando.CuentaIngresoCodigo, ct, soloIngresos: comando.EsMulta);
        if (errorCuenta is not null)
            return errorCuenta;

        try
        {
            var cargo = Cargo.Crear(
                comando.Nombre, comando.Monto, aplicaA, momento, comando.EsMulta, comando.Descripcion,
                tipoCalculo, comando.MesCobro, comando.DiaCobro, comando.Intervalo, comando.CuentaIngresoCodigo);
            cargo.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await cargos.AgregarAsync(cargo, ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return cargo.Id;
        }
        catch (DomainException ex)
        {
            // Mismo código que ActualizarCargo y los cargos de cuenta y producto para la misma regla del dominio.
            return DomainError.BusinessRule(ex.Message);
        }
    }
}

/// <summary>
/// La cuenta de ingreso propia de un cargo debe ser una cuenta de detalle activa del plan, de ingresos (o de pasivo,
/// para los cargos que se cobran por cuenta de terceros, como el impuesto): es donde se acredita cada cobro. Una multa es
/// ingreso de la institución, nunca un pasivo: su cuenta es de ingresos.
/// </summary>
internal static class CuentaIngresoDelCargo
{
    private static readonly IReadOnlySet<TipoCuenta> TiposAdmitidos =
        new HashSet<TipoCuenta> { TipoCuenta.Ingresos, TipoCuenta.Pasivo };

    private static readonly IReadOnlySet<TipoCuenta> SoloIngresos =
        new HashSet<TipoCuenta> { TipoCuenta.Ingresos };

    public static Task<DomainError?> ValidarAsync(
        ICuentaContableRepositorio cuentas, string? codigo, CancellationToken ct, bool soloIngresos = false)
    {
        // Sin cuenta, o texto vacío para borrarla: no hay nada que validar.
        if (string.IsNullOrWhiteSpace(codigo))
            return Task.FromResult<DomainError?>(null);

        return ValidacionCuentaMapeo.ValidarAsync(
            cuentas, codigo.Trim(), soloIngresos ? SoloIngresos : TiposAdmitidos, ct);
    }
}
