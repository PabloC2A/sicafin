using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Credito;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaSolicitudCreditoViewModel
{
    [RelayCommand]
    private Task ConsultarExpedienteAsync(CancellationToken ct)
    {
        var texto = string.IsNullOrWhiteSpace(SolicitudExpedienteId)
            ? Canal.Operativo.UltimaSolicitudCreditoId
            : SolicitudExpedienteId;
        if (!FormatosOperativos.TryParseUuid(texto, out var solId))
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un identificador válido de solicitud de crédito para consultar el expediente.");
            return Task.CompletedTask;
        }

        var idTexto = solId.ToString("D");
        SolicitudExpedienteId = idTexto;
        return ConsultarExpedienteInternoAsync(idTexto, null, ct);
    }

    [RelayCommand]
    private Task LimpiarExpedienteAsync(CancellationToken ct)
    {
        CancelarConsultaActiva(ConsultarExpedienteCommand);
        SolicitudExpedienteId = ResumenExpediente = string.Empty;
        RequisitoSeleccionado = null;
        _expedienteConsultado = false;
        _solicitudExpedienteConsultada = string.Empty;
        _adjuntos.Clear();
        _faltantes.Clear();
        PaginadorAdjuntos.RefrescarFuente(_adjuntos);
        PaginadorFaltantes.RefrescarFuente(_faltantes);
        return Task.CompletedTask;
    }

    private Task ConsultarExpedienteInternoAsync(string solicitudId, string? mensajeConfirmacionPrevio, CancellationToken ct) =>
        EjecutarConsultaAsync(
            () => UsuarioActualId is not null && PuedeEditar && PuedeCompletarExpediente,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioCredito.ServicioCreditoClient>()
                    .ConsultarExpedienteAsync(
                        new ConsultarExpedienteSolicitud { SolicitudId = solicitudId },
                        deadline: Plazo(),
                        cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                _expedienteConsultado = true;
                _solicitudExpedienteConsultada = r.SolicitudId;
                Canal.Operativo.UltimaSolicitudCreditoId = r.SolicitudId;
                ResumenExpediente = $"Expediente {FormatosOperativos.ReferenciaCortaUuid(r.ExpedienteCreditoId)} ({EstadoListadoCredito.EtiquetaExpediente(r.Estado)}) · Faltantes: {r.DocumentosFaltantes.Count}"
                    + (string.IsNullOrWhiteSpace(r.FechaCierre) ? string.Empty : $" · Cierre {FechaVisible.Formatear(r.FechaCierre)}");

                _adjuntos.Clear();
                _adjuntos.AddRange(r.DocumentosAdjuntos.Select(static d => new FilaDocumentoAdjuntoTabla(
                    d.DocumentoCreditoId,
                    d.RequisitoDocumentalId,
                    d.TipoDocumento.ToString(),
                    d.NombreArchivo,
                    d.Fecha,
                    $"{d.TamanoBytes} B")));
                PaginadorAdjuntos.RefrescarFuente(_adjuntos);

                RequisitoSeleccionado = null;
                _faltantes.Clear();
                _faltantes.AddRange(r.DocumentosFaltantes.Select(static f => new FilaRequisitoFaltanteTabla(
                    f.RequisitoDocumentalId,
                    f.Documento,
                    f.Obligatorio ? "Sí" : "No",
                    f.AplicaGarante ? "Sí" : "No")));
                PaginadorFaltantes.RefrescarFuente(_faltantes);
            },
            () =>
            {
                _expedienteConsultado = false;
                RequisitoSeleccionado = null;
                ResumenExpediente = string.Empty;
                _adjuntos.Clear();
                _faltantes.Clear();
                PaginadorAdjuntos.RefrescarFuente(_adjuntos);
                PaginadorFaltantes.RefrescarFuente(_faltantes);
            },
            () => _adjuntos.Count > 0 || _faltantes.Count > 0,
            "No se pudo consultar el expediente documental.",
            ct,
            mensajeConfirmacionPrevio);

    [RelayCommand]
    private async Task AdjuntarDocumentoAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !PuedeCompletarExpediente)
        {
            return;
        }

        var solTexto = string.IsNullOrWhiteSpace(SolicitudExpedienteId)
            ? Canal.Operativo.UltimaSolicitudCreditoId
            : SolicitudExpedienteId;
        if (!FormatosOperativos.TryParseUuid(solTexto, out var solicitudId)
            || !FormatosOperativos.TryParseUuid(RequisitoDocumentalId, out var requisitoId)
            || TipoDocumento is not { } tipo
            || ClasificacionDocumento is not { } clasificacion
            || !FormatosOperativos.TryParseUuid(PoliticaRetencionId, out var politicaId))
        {
            PublicarAviso(TipoNotificacion.Error, "Indique identificador de solicitud, requisito, tipo, clasificación y política de retención.");
            return;
        }

        var conservar = string.Empty;
        if (!string.IsNullOrWhiteSpace(ConservarHasta))
        {
            if (!DateOnly.TryParseExact(ConservarHasta.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha))
            {
                PublicarAviso(TipoNotificacion.Error, "La fecha de conservación debe usar formato DD/MM/AAAA.");
                return;
            }

            conservar = fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        if (_archivoAdjunto is not { } archivo)
        {
            PublicarAviso(TipoNotificacion.Error, "Adjunte el archivo del documento antes de enviar.");
            return;
        }

        var solicitud = new AdjuntarDocumentoSolicitud
        {
            SolicitudId = solicitudId.ToString("D"),
            RequisitoDocumentalId = requisitoId.ToString("D"),
            TipoDocumento = tipo.Valor,
            Archivo = FormatosOperativos.CrearArchivoDocumentoCredito(archivo, clasificacion.Valor, politicaId.ToString("D"), conservar),
        };

        var generacion = GeneracionConsultaActual;
        await EjecutarEscrituraAsync(
            "D5.AdjuntarDocumentoExpediente",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioCredito.ServicioCreditoClient>()
                    .AdjuntarDocumentoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito && r.Documento is not null ? null : r.Error ?? new Error { Mensaje = "No se pudo adjuntar el documento al expediente." },
            r => PublicarAviso(TipoNotificacion.Exito, $"Documento adjuntado · Expediente {EstadoListadoCredito.EtiquetaExpediente(r.Documento!.EstadoExpediente)}."),
            ct);

        if (_expedienteConsultado && TipoMensaje == TipoNotificacion.Exito
            && generacion == GeneracionConsultaActual && !ct.IsCancellationRequested)
        {
            await ConsultarExpedienteInternoAsync(_solicitudExpedienteConsultada, Mensaje, ct);
        }
    }

}
