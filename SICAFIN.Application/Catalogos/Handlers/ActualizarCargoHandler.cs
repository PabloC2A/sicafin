using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class ActualizarCargoHandler(
    ICargoRepositorio cargos,
    ICuentaContableRepositorio cuentas,
    IUnitOfWork unitOfWork)
    : IManejadorComando<ActualizarCargo, Guid>
{
    public async Task<Resultado<Guid>> Handle(ActualizarCargo comando, CancellationToken ct)
    {
        var cargo = await cargos.ObtenerPorIdAsync(comando.CargoId, ct);
        if (cargo is null)
            return DomainError.NotFound("Cargo", comando.CargoId);

        var errorCuenta = await CuentaIngresoDelCargo.ValidarAsync(
            cuentas, comando.CuentaIngresoCodigo, ct, soloIngresos: cargo.EsMulta);
        if (errorCuenta is not null)
            return errorCuenta;

        try
        {
            cargo.Actualizar(
                comando.Monto, comando.Descripcion, comando.CuentaIngresoCodigo,
                comando.MesCobro, comando.DiaCobro, comando.Intervalo);
            cargo.EstablecerModificadoPor(comando.UsuarioId.Trim());
            cargos.Actualizar(cargo);
            await unitOfWork.GuardarCambiosAsync(ct);
            return cargo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
