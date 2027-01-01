using Grpc.Core;
using SICAFIN.Aplicacion.Puertos.Tesoreria;
using SICAFIN.Contratos.Tesoreria;

namespace SICAFIN.Servicio.Modulos.Tesoreria;

public sealed partial class TesoreriaEInversionesGrpc
{
    /// <inheritdoc />
    public override Task<ListadoTesoreriaRespuesta> ListarEntidadesSfn(
        ListadoTesoreriaSolicitud request, ServerCallContext context) =>
        ListarAsync(RecursoListadoTesoreria.Entidades, request, context.CancellationToken);

    /// <inheritdoc />
    public override Task<ListadoTesoreriaRespuesta> ListarCuentasInstitucionales(
        ListadoTesoreriaSolicitud request, ServerCallContext context) =>
        ListarAsync(RecursoListadoTesoreria.Cuentas, request, context.CancellationToken);

    /// <inheritdoc />
    public override Task<ListadoTesoreriaRespuesta> ListarOrdenesTesoreria(
        ListadoTesoreriaSolicitud request, ServerCallContext context) =>
        ListarAsync(RecursoListadoTesoreria.Ordenes, request, context.CancellationToken);

    /// <inheritdoc />
    public override Task<ListadoTesoreriaRespuesta> ListarConciliacionesBancarias(
        ListadoTesoreriaSolicitud request, ServerCallContext context) =>
        ListarAsync(RecursoListadoTesoreria.Conciliaciones, request, context.CancellationToken);

    /// <inheritdoc />
    public override Task<ListadoTesoreriaRespuesta> ListarInversiones(
        ListadoTesoreriaSolicitud request, ServerCallContext context) =>
        ListarAsync(RecursoListadoTesoreria.Inversiones, request, context.CancellationToken);

    private async Task<ListadoTesoreriaRespuesta> ListarAsync(
        RecursoListadoTesoreria recurso, ListadoTesoreriaSolicitud request, CancellationToken cancellationToken)
    {
        if (_servicioListado is null)
        {
            return new ListadoTesoreriaRespuesta
            {
                Error = CrearError("E-TES-SERVICIO-NO-DISPONIBLE", "El listado de tesorería no está disponible.", true),
            };
        }

        var filtro = new FiltroListadoTesoreria(request.Busqueda, request.Estado, request.Pagina, request.TamanoPagina,
            request.Tipo, request.EntidadSfnId, request.CuentaInstId, request.Periodo);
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
