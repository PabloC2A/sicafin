using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class EjecutarProcesoProgramadoHandler(ISender sender, IProcesoProgramadoRepositorio procesos,
    IEjecucionProcesoRepositorio ejecuciones, IUnitOfWork uow, IFechaOperativa fecha)
    : IManejadorComando<EjecutarProcesoProgramado, bool>
{
    public async Task<Resultado<bool>> Handle(EjecutarProcesoProgramado command, CancellationToken ct)
    {
        var process = await procesos.ObtenerPorIdAsync(command.ProcesoId, ct);
        if (process is null || !process.Activo) return DomainError.BusinessRule("El proceso no existe o está inactivo.");
        async Task<Resultado<bool>> Run<T>(IRequest<Resultado<T>> request)
        {
            var result = await sender.Send(request, ct);
            return result.EsExitoso ? true : DomainError.BusinessRule(string.Join(" ", result.Errores.Select(e => e.Mensaje)));
        }
        switch (process.Nombre)
        {
            case "MORA-DIARIA": return await Run(new CalificarMoraDiaria(command.UsuarioId));
            case "INTERES-AHORRO-MENSUAL": return await Run(new EjecutarInteresMensual(command.UsuarioId));
            case "PROVISION-MENSUAL": return await Run(new GenerarProvisionDiaria(command.UsuarioId));
            case "CIERRE-DIARIO": return await Run(new ProcesarCierreDiarioSistema(command.UsuarioId));
            case "BALANCE-DIARIO":
                var opening = await BitacoraProceso.IniciarAsync(procesos, ejecuciones, process.Nombre, command.UsuarioId, null, ct, uow);
                var balance = await sender.Send(new ConsultarBalanceComprobacion(fecha.Hoy.Year, fecha.Hoy.Month), ct);
                var ok = balance.EsExitoso && balance.Valor.Sum(p => p.Debe) == balance.Valor.Sum(p => p.Haber);
                if (opening is not null)
                {
                    if (ok) BitacoraProceso.CerrarOk(opening, command.UsuarioId);
                    else BitacoraProceso.CerrarFallo(opening, command.UsuarioId, "No se pudo verificar el balance del período.");
                    ejecuciones.Actualizar(opening.Ejecucion); procesos.Actualizar(opening.Proceso); await uow.GuardarCambiosAsync(ct);
                }
                return ok ? true : DomainError.BusinessRule("No se pudo verificar el balance del período.");
            default: return DomainError.BusinessRule("El proceso no tiene un ejecutor conectado.");
        }
    }
}
