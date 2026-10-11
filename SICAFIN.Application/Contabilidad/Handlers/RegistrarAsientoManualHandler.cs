using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

/// <summary>
/// Asiento manual con las validaciones de <c>createJournalEntry</c> de Fineract, en su orden: fecha no futura, fecha
/// posterior al último cierre de la agencia y, por cuenta, que no esté desactivada y admita asientos manuales. El
/// período abierto y las cuentas de detalle son controles propios de SICAFIN, que también rigen a los automáticos.
/// </summary>
internal sealed class RegistrarAsientoManualHandler(
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio cuentas,
    IPeriodoRepositorio periodos,
    ICierreContableRepositorio cierres,
    ISucursalRepositorio sucursales,
    IFechaOperativa fechaOperativa,
    IUnitOfWork unitOfWork)
    : IManejadorComando<RegistrarAsientoManual, int>
{
    public async Task<Resultado<int>> Handle(RegistrarAsientoManual comando, CancellationToken ct)
    {
        var tipo = Enum.Parse<TipoAsiento>(comando.Tipo, true);

        if (comando.Fecha > fechaOperativa.Hoy)
            return DomainError.BusinessRule(
                $"La fecha del asiento no puede ser futura (hoy es {fechaOperativa.Hoy:yyyy-MM-dd}).");

        var agencia = await AgenciaDelAsiento.ResolverAsync(sucursales, comando.SucursalId, ct);
        if (!agencia.EsExitoso)
            return Resultado<int>.Fallido(agencia.Errores);

        if (await CandadoDeCierre.VerificarAsync(cierres, agencia.Valor, comando.Fecha, ct) is { } cerrada)
            return Resultado<int>.Fallido(cerrada);

        var periodo = await periodos.ObtenerAsync(comando.Fecha.Year, comando.Fecha.Month, ct);
        if (periodo is null || !periodo.Abierto)
            return DomainError.BusinessRule(
                $"El período {comando.Fecha.Year}-{comando.Fecha.Month:D2} no está abierto.");

        try
        {
            var numero = await asientos.SiguienteNumeroAsync(ct);
            var asiento = AsientoContable.Crear(
                numero, tipo, comando.Fecha, comando.Detalle, comando.Beneficiario, sucursalId: agencia.Valor);

            foreach (var p in comando.Partidas)
            {
                var cuenta = await cuentas.ObtenerPorCodigoAsync(p.CuentaCodigo, ct);
                if (cuenta is null)
                    return DomainError.Invalid($"La cuenta '{p.CuentaCodigo}' no existe.");

                if (!cuenta.Posteable)
                    return DomainError.BusinessRule($"La cuenta '{cuenta.Codigo}' es agrupadora; use una cuenta posteable.");

                if (!cuenta.Activa)
                    return DomainError.BusinessRule($"La cuenta '{cuenta.Codigo}' no está activa.");

                if (!cuenta.PermiteAsientoManual)
                    return DomainError.BusinessRule(
                        $"La cuenta '{cuenta.Codigo}' no admite asientos manuales: la mueven las operaciones.");

                asiento.AgregarPartida(cuenta.Codigo, p.Debe, p.Haber, p.Descripcion);
            }

            asiento.Publicar();
            asiento.EstablecerCreadoPor(comando.UsuarioId.Trim());

            await asientos.AgregarAsync(asiento, ct);
            await unitOfWork.GuardarCambiosAsync(ct);
            return asiento.Numero;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
