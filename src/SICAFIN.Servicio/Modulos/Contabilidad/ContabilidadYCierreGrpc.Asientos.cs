using Grpc.Core;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Contratos.Contabilidad;
using ErrorContrato = SICAFIN.Contratos.Comun.Error;
using TipoErrorContrato = SICAFIN.Contratos.Comun.TipoError;

namespace SICAFIN.Servicio.Modulos.Contabilidad;

public sealed partial class ContabilidadYCierreGrpc
{
    /// <summary>Lista asientos contables en una página de solo lectura.</summary>
    public override async Task<ListarAsientosContablesRespuesta> ListarAsientosContables(
        ListarAsientosContablesSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        if (listadoAsientos is null)
        {
            return new ListarAsientosContablesRespuesta
            {
                Error = new ErrorContrato
                {
                    Codigo = "E-CON-LISTADO-NO-DISPONIBLE",
                    Mensaje = "La consulta de asientos contables no está disponible.",
                    Tipo = TipoErrorContrato.Tecnico,
                },
            };
        }

        var filtro = new FiltroAsientosContables(request.Busqueda, request.Periodo, request.Estado,
            request.FechaDesde, request.FechaHasta, request.Pagina, request.TamanoPagina);
        var resultado = await listadoAsientos.ListarAsync(filtro, context.CancellationToken).ConfigureAwait(false);
        if (resultado.EsFallo || resultado.Datos is not { } pagina)
        {
            return new ListarAsientosContablesRespuesta
            {
                Error = new ErrorContrato
                {
                    Codigo = resultado.Error?.Codigo ?? "E-CON-LISTADO-NO-DISPONIBLE",
                    Mensaje = resultado.Error?.Mensaje ?? "La consulta de asientos contables no está disponible.",
                    Tipo = resultado.Error is { EsTecnico: false } ? TipoErrorContrato.Funcional : TipoErrorContrato.Tecnico,
                },
            };
        }

        var respuesta = new ListarAsientosContablesRespuesta
        {
            Exito = true,
            TotalRegistros = pagina.TotalRegistros,
            Pagina = pagina.Pagina,
        };
        respuesta.Filas.AddRange(pagina.Filas.Select(static f => new AsientoContableResumen
        {
            AsientoId = f.AsientoId,
            Numero = f.Numero,
            Fecha = f.Fecha,
            Periodo = f.Periodo,
            Tipo = f.Tipo,
            Estado = f.Estado,
            Glosa = f.Glosa,
            Origen = f.Origen,
            TotalDebeCentavos = f.TotalDebeCentavos,
            TotalHaberCentavos = f.TotalHaberCentavos,
            PuedeAprobar = f.PuedeAprobar,
            PuedeRechazar = f.PuedeRechazar,
            PuedeRevertir = f.PuedeRevertir,
            PuedeAprobarReverso = f.PuedeAprobarReverso,
        }));
        return respuesta;
    }
}
