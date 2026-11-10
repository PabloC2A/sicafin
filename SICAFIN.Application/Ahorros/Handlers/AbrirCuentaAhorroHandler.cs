using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Ahorros.Handlers;

/// <summary>
/// Abre la libreta en un solo paso: solicitud, aprobación y activación el mismo día, con el depósito inicial en la
/// misma unidad de trabajo (<c>approveAndActivateApplication</c>). Es el camino de la ventanilla; quien necesite
/// separar funciones usa los comandos de solicitud, aprobación y activación.
/// </summary>
internal sealed class AbrirCuentaAhorroHandler(
    SolicitudDeCuentaAhorro solicitudes,
    ActivacionDeCuentaAhorro activacion,
    IMedioPagoRepositorio medios,
    ITurnoCajaRepositorio turnos,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<AbrirCuentaAhorro, Guid>
{
    public async Task<Resultado<Guid>> Handle(AbrirCuentaAhorro comando, CancellationToken ct)
    {
        var preparada = await solicitudes.PrepararAsync(
            new DatosSolicitudCuenta(comando.ClienteId, comando.ProductoAhorroId), ct);
        if (!preparada.EsExitoso)
            return Resultado<Guid>.Fallido(preparada.Errores);

        if (ActivacionDeCuentaAhorro.ValidarDepositoMinimo(preparada.Valor.Terminos, comando.DepositoInicial)
            is { } rechazo)
            return rechazo;

        // El medio y el turno del depósito inicial se resuelven ANTES de consumir el secuencial: un depósito inválido
        // no debe dejar números de cuenta huérfanos.
        var usuario = comando.UsuarioId.Trim();
        DepositoDeApertura? deposito = null;
        if (comando.DepositoInicial is > 0)
        {
            var ventanilla = await Ventanilla.ResolverAsync(
                medios, turnos, comando.MedioPagoId.GetValueOrDefault(), comando.TurnoId, usuario, ct);
            if (!ventanilla.EsExitoso)
                return Resultado<Guid>.Fallido(ventanilla.Errores);

            var (medio, turno) = ventanilla.Valor;
            deposito = new DepositoDeApertura(comando.DepositoInicial.Value, medio, turno, null, null);
        }

        try
        {
            var solicitada = await solicitudes.RegistrarAsync(preparada.Valor, usuario, fecha.Hoy, ct);
            if (!solicitada.EsExitoso)
                return Resultado<Guid>.Fallido(solicitada.Errores);

            var cuenta = solicitada.Valor;
            cuenta.Aprobar(fecha.Hoy, usuario);

            var activada = await activacion.ActivarAsync(
                cuenta, preparada.Valor.Producto, deposito, usuario, fecha.Hoy, ct);
            if (!activada.EsExitoso)
                return Resultado<Guid>.Fallido(activada.Errores);

            await unitOfWork.GuardarCambiosAsync(ct);
            return cuenta.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
