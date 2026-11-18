using SICAFIN.Application.Common;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Personal;

namespace SICAFIN.Application.Caja.Handlers;

internal sealed class AbrirTurnoHandler(
    ICajaRepositorio cajas,
    IPersonalRepositorio personal,
    ITurnoCajaRepositorio turnos,
    IFechaOperativa fecha,
    IUnitOfWork unitOfWork,
    SICAFIN.Domain.Seguridad.IUsuarioRepositorio usuarios,
    SICAFIN.Domain.Seguridad.IRolRepositorio roles)
    : IManejadorComando<AbrirTurno, Guid>
{
    public async Task<Resultado<Guid>> Handle(AbrirTurno comando, CancellationToken ct)
    {
        var caja = await cajas.ObtenerPorIdAsync(comando.CajaId, ct);
        if (caja is null)
            return DomainError.NotFound("Caja", comando.CajaId);
        if (!caja.Activa)
            return DomainError.BusinessRule("La caja no está activa.");
        if (!caja.EstaVigenteEn(fecha.Hoy))
            return DomainError.BusinessRule(FormattableString.Invariant($"La caja no está vigente el {fecha.Hoy:dd-MM-yyyy}."));

        var cajero = await personal.ObtenerPorIdAsync(comando.PersonalId, ct);
        if (cajero is null)
            return DomainError.NotFound("Personal", comando.PersonalId);
        if (!cajero.Activo)
            return DomainError.BusinessRule("El cajero no está activo.");

        // Invariante de ventanilla: una caja, un solo turno abierto.
        var abierto = await turnos.ObtenerAbiertoPorCajaAsync(caja.Id, ct);
        if (abierto is not null)
            return DomainError.BusinessRule($"La caja '{caja.Nombre}' ya tiene un turno abierto del operador '{abierto.OperadorUsuario}'. El turno debe cerrarlo su operador antes de abrir otro.");

        // El operador es el cajero asignado (por su usuario enlazado), no
        // quien abre: así un supervisor puede abrir sin bloquear al cajero.
        // Sin usuario enlazado el cajero no puede iniciar sesión: opera quien abre.
        // Con usuario enlazado, el operador es el cajero (aunque abra un supervisor).
        string operadorCodigo;
        if (!cajero.UsuarioId.HasValue)
        {
            operadorCodigo = comando.UsuarioId.Trim();
        }
        else
        {
            var cuenta = await usuarios.ObtenerPorIdAsync(cajero.UsuarioId.Value, ct);
            if (cuenta is null)
                return DomainError.NotFound("Usuario", cajero.UsuarioId.Value);
            if (!cuenta.PuedeAcceder)
                return DomainError.BusinessRule("El usuario vinculado al cajero no puede acceder al sistema. Revise su estado antes de abrir el turno.");
            var rol = await roles.ObtenerPorIdAsync(cuenta.RolId, ct);
            if (rol is null || !rol.TienePermiso(SICAFIN.Domain.Seguridad.Permisos.AhorrosOperar))
                return DomainError.BusinessRule("El usuario vinculado al cajero no tiene permiso para operar efectivo. Revise su rol antes de abrir el turno.");
            operadorCodigo = cuenta.Codigo;
        }

        var abiertos = await turnos.ListarAsync(soloAbiertos: true, ct: ct);
        if (abiertos.Any(t => t.PerteneceA(operadorCodigo)))
            return DomainError.BusinessRule($"El operador '{operadorCodigo}' ya tiene un turno abierto. Use su turno actual o ciérrelo antes de abrir otro.");

        try
        {
            var turno = TurnoCaja.Abrir(caja.Id, cajero.Id, comando.SaldoInicial,
                comando.UsuarioId.Trim(), aperturaEn: fecha.Ahora.ToUniversalTime(),
                operadorUsuario: operadorCodigo, fechaOperativa: fecha.Hoy);
            turno.EstablecerCreadoPor(comando.UsuarioId.Trim());
            await turnos.AgregarAsync(turno, ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return turno.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
