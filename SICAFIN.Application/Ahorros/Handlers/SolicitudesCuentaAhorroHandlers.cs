using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Ahorros.Handlers;

internal sealed class SolicitarCuentaAhorroHandler(
    SolicitudDeCuentaAhorro solicitudes,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<SolicitarCuentaAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(SolicitarCuentaAhorro comando, CancellationToken ct)
    {
        var preparada = await solicitudes.PrepararAsync(
            new DatosSolicitudCuenta(
                comando.ClienteId, comando.ProductoAhorroId, comando.Ajustes, comando.SaldoMinimoApertura,
                comando.TasaInteresAnual, comando.RetieneImpuesto),
            ct);
        if (!preparada.EsExitoso)
            return Resultado<Guid>.Fallido(preparada.Errores);

        try
        {
            var cuenta = await solicitudes.RegistrarAsync(preparada.Valor, comando.UsuarioId.Trim(), fecha.Hoy, ct);
            if (!cuenta.EsExitoso)
                return Resultado<Guid>.Fallido(cuenta.Errores);

            await unitOfWork.GuardarCambiosAsync(ct);
            return cuenta.Valor.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}

/// <summary>
/// Las transiciones de la solicitud que solo cambian el estado de la cuenta (aprobar, deshacer la aprobación, rechazar,
/// retirar la solicitud): cargan la cuenta, aplican la transición del dominio y guardan.
/// </summary>
internal static class TransicionDeCuentaAhorro
{
    public static async Task<Resultado<Guid>> AplicarAsync(
        ICuentaAhorroRepositorio cuentas,
        IUnitOfWork unitOfWork,
        Guid cuentaId,
        string usuarioId,
        Action<CuentaAhorro> transicion,
        CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorIdAsync(cuentaId, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta de ahorro", cuentaId);

        try
        {
            transicion(cuenta);
            cuenta.EstablecerModificadoPor(usuarioId);
            cuentas.Actualizar(cuenta);
            await unitOfWork.GuardarCambiosAsync(ct);
            return cuenta.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}

internal sealed class AprobarCuentaAhorroHandler(
    ICuentaAhorroRepositorio cuentas, IUnitOfWork unitOfWork, IFechaOperativa fecha)
    : IManejadorComando<AprobarCuentaAhorro, Guid>
{
    public Task<Resultado<Guid>> Handle(AprobarCuentaAhorro comando, CancellationToken ct)
    {
        var usuario = comando.UsuarioId.Trim();
        return TransicionDeCuentaAhorro.AplicarAsync(
            cuentas, unitOfWork, comando.CuentaId, usuario, c => c.Aprobar(fecha.Hoy, usuario), ct);
    }
}

internal sealed class DeshacerAprobacionCuentaAhorroHandler(ICuentaAhorroRepositorio cuentas, IUnitOfWork unitOfWork)
    : IManejadorComando<DeshacerAprobacionCuentaAhorro, Guid>
{
    public Task<Resultado<Guid>> Handle(DeshacerAprobacionCuentaAhorro comando, CancellationToken ct)
    {
        var usuario = comando.UsuarioId.Trim();
        return TransicionDeCuentaAhorro.AplicarAsync(
            cuentas, unitOfWork, comando.CuentaId, usuario, c => c.DeshacerAprobacion(usuario), ct);
    }
}

internal sealed class RechazarCuentaAhorroHandler(
    ICuentaAhorroRepositorio cuentas, IUnitOfWork unitOfWork, IFechaOperativa fecha)
    : IManejadorComando<RechazarCuentaAhorro, Guid>
{
    public Task<Resultado<Guid>> Handle(RechazarCuentaAhorro comando, CancellationToken ct)
    {
        var usuario = comando.UsuarioId.Trim();
        return TransicionDeCuentaAhorro.AplicarAsync(
            cuentas, unitOfWork, comando.CuentaId, usuario, c => c.Rechazar(fecha.Hoy, usuario, comando.Motivo), ct);
    }
}

internal sealed class RetirarSolicitudCuentaAhorroHandler(
    ICuentaAhorroRepositorio cuentas, IUnitOfWork unitOfWork, IFechaOperativa fecha)
    : IManejadorComando<RetirarSolicitudCuentaAhorro, Guid>
{
    public Task<Resultado<Guid>> Handle(RetirarSolicitudCuentaAhorro comando, CancellationToken ct)
    {
        var usuario = comando.UsuarioId.Trim();
        return TransicionDeCuentaAhorro.AplicarAsync(
            cuentas, unitOfWork, comando.CuentaId, usuario,
            c => c.RetirarSolicitud(fecha.Hoy, usuario, comando.Motivo), ct);
    }
}

internal sealed class ActivarCuentaAhorroHandler(
    ICuentaAhorroRepositorio cuentas,
    IProductoAhorroRepositorio productos,
    IClienteRepositorio clientes,
    IMedioPagoRepositorio medios,
    ITurnoCajaRepositorio turnos,
    ActivacionDeCuentaAhorro activacion,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<ActivarCuentaAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(ActivarCuentaAhorro comando, CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorIdAsync(comando.CuentaId, ct);
        if (cuenta is null)
            return DomainError.NotFound("Cuenta de ahorro", comando.CuentaId);

        var cliente = await clientes.ObtenerPorIdAsync(cuenta.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", cuenta.ClienteId);
        if (!cliente.EstaActivo)
            return DomainError.BusinessRule("Solo se activan cuentas de clientes activos.");

        var producto = await productos.ObtenerPorIdAsync(cuenta.ProductoAhorroId, ct);
        if (producto is null)
            return DomainError.NotFound("Producto de ahorro", cuenta.ProductoAhorroId);

        var usuario = comando.UsuarioId.Trim();
        DepositoDeApertura? deposito = null;
        if (comando.DepositoInicial is > 0)
        {
            var ventanilla = await Ventanilla.ResolverAsync(
                medios, turnos, comando.MedioPagoId.GetValueOrDefault(), comando.TurnoId, usuario, ct,
                comando.Referencia, comando.Banco);
            if (!ventanilla.EsExitoso)
                return Resultado<Guid>.Fallido(ventanilla.Errores);

            var (medio, turno) = ventanilla.Valor;
            deposito = new DepositoDeApertura(
                comando.DepositoInicial.Value, medio, turno, comando.Referencia, comando.Banco);
        }

        try
        {
            var activada = await activacion.ActivarAsync(cuenta, producto, deposito, usuario, fecha.Hoy, ct);
            if (!activada.EsExitoso)
                return Resultado<Guid>.Fallido(activada.Errores);

            cuentas.Actualizar(cuenta);
            await unitOfWork.GuardarCambiosAsync(ct);
            return cuenta.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
