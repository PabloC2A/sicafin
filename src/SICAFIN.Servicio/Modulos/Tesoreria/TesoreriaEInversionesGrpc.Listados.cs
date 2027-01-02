using Grpc.Core;
using SICAFIN.Aplicacion.Puertos.Tesoreria;
using SICAFIN.Contratos.Tesoreria;

namespace SICAFIN.Servicio.Modulos.Tesoreria;

public sealed partial class TesoreriaEInversionesGrpc
{
    /// <inheritdoc />
    public override Task<ListadoTesoreriaRespuesta> ListarEntidadesSfn(
        ListarEntidadesSfnSolicitud request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        return ListarAsync(RecursoListadoTesoreria.Entidades,
            new FiltroListadoTesoreria(request.Busqueda, request.Estado, request.Pagina, request.TamanoPagina,
                request.Tipo, request.EntidadSfnId, request.CuentaInstId, request.Periodo),
            context.CancellationToken);
    }

    /// <inheritdoc />
    public override Task<ListadoTesoreriaRespuesta> ListarCuentasInstitucionales(
        ListarCuentasInstitucionalesSolicitud request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        return ListarAsync(RecursoListadoTesoreria.Cuentas,
            new FiltroListadoTesoreria(request.Busqueda, request.Estado, request.Pagina, request.TamanoPagina,
                request.Tipo, request.EntidadSfnId, request.CuentaInstId, request.Periodo),
            context.CancellationToken);
    }

    /// <inheritdoc />
    public override Task<ListadoTesoreriaRespuesta> ListarOrdenesTesoreria(
        ListarOrdenesTesoreriaSolicitud request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        return ListarAsync(RecursoListadoTesoreria.Ordenes,
            new FiltroListadoTesoreria(request.Busqueda, request.Estado, request.Pagina, request.TamanoPagina,
                request.Tipo, request.EntidadSfnId, request.CuentaInstId, request.Periodo),
            context.CancellationToken);
    }

    /// <inheritdoc />
    public override Task<ListadoTesoreriaRespuesta> ListarConciliacionesBancarias(
        ListarConciliacionesBancariasSolicitud request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        return ListarAsync(RecursoListadoTesoreria.Conciliaciones,
            new FiltroListadoTesoreria(request.Busqueda, request.Estado, request.Pagina, request.TamanoPagina,
                request.Tipo, request.EntidadSfnId, request.CuentaInstId, request.Periodo),
            context.CancellationToken);
    }

    /// <inheritdoc />
    public override Task<ListadoTesoreriaRespuesta> ListarInversiones(
        ListarInversionesSolicitud request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        return ListarAsync(RecursoListadoTesoreria.Inversiones,
            new FiltroListadoTesoreria(request.Busqueda, request.Estado, request.Pagina, request.TamanoPagina,
                request.Tipo, request.EntidadSfnId, request.CuentaInstId, request.Periodo),
            context.CancellationToken);
    }

    private async Task<ListadoTesoreriaRespuesta> ListarAsync(
        RecursoListadoTesoreria recurso, FiltroListadoTesoreria filtro, CancellationToken cancellationToken)
    {
        if (_servicioListado is null)
        {
            return new ListadoTesoreriaRespuesta
            {
                Error = CrearError("E-TES-SERVICIO-NO-DISPONIBLE", "El listado de tesorería no está disponible.", true),
            };
        }

        var resultado = await _servicioListado.ListarAsync(recurso, filtro, cancellationToken).ConfigureAwait(false);
        if (resultado.EsFallo || resultado.Datos is not { } pagina)
        {
            return new ListadoTesoreriaRespuesta
            {
                Error = CrearError(
                    resultado.Error?.Codigo ?? "E-TES-SERVICIO-NO-DISPONIBLE",
                    resultado.Error?.Mensaje ?? "El listado de tesorería no está disponible.",
                    resultado.Error?.EsTecnico ?? true),
            };
        }

        var respuesta = new ListadoTesoreriaRespuesta
        {
            Exito = true,
            TotalRegistros = pagina.TotalRegistros,
            Pagina = pagina.Pagina,
        };
        respuesta.Filas.AddRange(pagina.Filas.Select(static fila => new FilaListadoTesoreriaContrato
        {
            Id = fila.Id,
            Referencia = fila.Referencia,
            Nombre = fila.Nombre,
            Tipo = fila.Tipo,
            Estado = fila.Estado,
            Periodo = fila.Periodo,
            Fecha = fila.Fecha,
            MontoCentavos = fila.MontoCentavos,
            EntidadSfnId = fila.EntidadSfnId,
            CuentaInstId = fila.CuentaInstId,
            PersonaId = fila.PersonaId,
        }));
        return respuesta;
    }
}
