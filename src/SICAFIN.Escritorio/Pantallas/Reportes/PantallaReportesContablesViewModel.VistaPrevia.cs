using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Reportes;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaReportesContablesViewModel
{
    [RelayCommand]
    private async Task ConsultarVistaPreviaAsync(CancellationToken ct)
    {
        if (_liberada || UsuarioActualId is null || Ocupado)
        {
            return;
        }

        var version = _versionFiltros[2];
        using var vinculada = CancellationTokenSource.CreateLinkedTokenSource(ct, _cancelaciones[2].Token);
        ct = vinculada.Token;
        if (!TryConstruirConsultaComun(out var consulta))
        {
            return;
        }

        if (UsuarioActualId is null || Ocupado || !PuedeVistaPrevia)
        {
            return;
        }

        LimpiarVistaPrevia();
        EstadoVistaPreviaReporte = EstadoVistaPrevia.Consultando;
        await EjecutarConsultaAsync(
            () => UsuarioActualId is not null && !Ocupado && PuedeVistaPrevia,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioReportes.ServicioReportesClient>()
                    .ConsultarReporteContableAsync(consulta, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Error is null,
            static r => r.Error,
            r =>
            {
                _filasVistaPrevia.Clear();
                var tabla = TablaVisualReporte.Crear(
                    r.Columnas.Select(c => (c.Nombre, c.Etiqueta)),
                    r.Filas.Select(f => f.Celdas.Select(c => (c.Columna, c.Valor))));
                CabeceraVistaPrevia = tabla.Cabecera;
                _filasVistaPrevia.AddRange(tabla.Filas);

                PaginadorVistaPrevia.RefrescarFuente(_filasVistaPrevia);
                ResumenVistaPrevia = $"{r.Titulo} · Corte {FechaVisible.Formatear(r.FechaCorte)}{(r.EsPreliminar ? " · Preliminar" : string.Empty)}";
                EstadoVistaPreviaReporte = _filasVistaPrevia.Count > 0
                    ? EstadoVistaPrevia.ConResultados
                    : EstadoVistaPrevia.SinResultados;

            },
            LimpiarVistaPrevia,
            () => _filasVistaPrevia.Count > 0,
            "No se pudo consultar la vista previa del reporte.",
            ct);
        if (version == _versionFiltros[2] && EstadoVistaPreviaReporte == EstadoVistaPrevia.Consultando)
        {
            EstadoVistaPreviaReporte = ct.IsCancellationRequested ? EstadoVistaPrevia.SinConsultar : EstadoVistaPrevia.Error;
        }
    }

    [RelayCommand]
    private Task ExportarVistaPreviaPdfAsync(CancellationToken ct) => ExportarVistaPreviaAsync(FormatoSalidaProto.Pdf, ct);

    [RelayCommand]
    private Task ExportarVistaPreviaExcelAsync(CancellationToken ct) => ExportarVistaPreviaAsync(FormatoSalidaProto.Excel, ct);

    [RelayCommand]
    private void AbrirVistaPrevia()
    {
        if (!TieneArchivoVistaPrevia || _ultimaVistaPrevia is null)
        {
            PublicarAviso(TipoNotificacion.Advertencia, "Primero exporte un reporte para poder abrirlo.");
            return;
        }

        _ultimaVistaPrevia.AbrirCommand.Execute(null);
        if (!string.IsNullOrWhiteSpace(_ultimaVistaPrevia.Mensaje))
        {
            PublicarAviso(TipoNotificacion.Error, _ultimaVistaPrevia.Mensaje);
        }
    }

    [RelayCommand]
    private async Task ImprimirVistaPreviaAsync(CancellationToken ct)
    {
        if (_liberada || UsuarioActualId is null || Ocupado)
        {
            return;
        }

        var version = _versionFiltros[2];
        using var vinculada = CancellationTokenSource.CreateLinkedTokenSource(ct, _cancelaciones[2].Token);
        ct = vinculada.Token;
        if (!PuedeVistaPrevia || !TryConstruirConsultaComun(out var consulta))
        {
            return;
        }

        if (_seleccionarRuta is null)
        {
            PublicarAviso(TipoNotificacion.Error, "El selector de destino de archivo no está disponible.");
            return;
        }

        var tipoNombre = consulta.Tipo.ToString().ToLowerInvariant();
        var propietarioOcupado = AdquirirOcupado();
        try
        {
            var destino = await _seleccionarRuta($"reporte-{tipoNombre}.pdf");
            if (string.IsNullOrWhiteSpace(destino) || ct.IsCancellationRequested)
            {
                return;
            }

            var vista = new VistaPreviaReporteViewModel(Canal, consulta, _ => Task.FromResult<string?>(destino));
            await vista.ImprimirConCancelacionAsync(ct);
            if (version != _versionFiltros[2] || ct.IsCancellationRequested)
            {
                return;
            }

            _ultimaVistaPrevia = vista;
            TieneArchivoVistaPrevia = File.Exists(destino);
            if (!string.IsNullOrWhiteSpace(vista.Mensaje))
            {
                PublicarAviso(TipoNotificacion.Advertencia, vista.Mensaje);
            }
            else
            {
                PublicarAviso(TipoNotificacion.Exito, $"Reporte enviado a imprimir desde {Path.GetFileName(destino)}.");
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        finally
        {
            LiberarOcupado(propietarioOcupado);
        }
    }

    private async Task ExportarVistaPreviaAsync(FormatoSalidaProto formato, CancellationToken ct)
    {
        ConfirmacionExportacion = string.Empty;
        if (_liberada || UsuarioActualId is null || Ocupado)
        {
            return;
        }

        var version = _versionFiltros[2];
        using var vinculada = CancellationTokenSource.CreateLinkedTokenSource(ct, _cancelaciones[2].Token);
        ct = vinculada.Token;
        if (!PuedeVistaPrevia || !TryConstruirConsultaComun(out var consulta))
        {
            return;
        }

        if (_seleccionarRuta is null)
        {
            PublicarAviso(TipoNotificacion.Error, "El selector de destino de archivo no está disponible.");
            return;
        }

        var tipoNombre = consulta.Tipo.ToString().ToLowerInvariant();
        var ext = formato == FormatoSalidaProto.Pdf ? "pdf" : "xlsx";
        string? destino;
        var propietarioOcupado = AdquirirOcupado();
        try
        {
            destino = await _seleccionarRuta($"reporte-{tipoNombre}.{ext}");
            if (string.IsNullOrWhiteSpace(destino) || ct.IsCancellationRequested)
            {
                return;
            }

            var vista = new VistaPreviaReporteViewModel(Canal, consulta, _ => Task.FromResult<string?>(destino));
            await vista.ExportarAsync(formato, destino, ct);
            if (version != _versionFiltros[2] || ct.IsCancellationRequested)
            {
                return;
            }

            _ultimaVistaPrevia = vista;
            TieneArchivoVistaPrevia = true;
            ConfirmacionExportacion = formato == FormatoSalidaProto.Pdf ? "vista-previa-pdf" : "vista-previa-excel";
            PublicarAviso(TipoNotificacion.Exito, $"Reporte exportado con verificación SHA-256 en {Path.GetFileName(destino)}.");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (InvalidDataException)
        {
            PublicarAviso(TipoNotificacion.Error, "El archivo exportado no superó la verificación de integridad.");
        }
        catch (Exception ex) when (ex is RpcException or IOException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            PublicarAviso(TipoNotificacion.Error, "No se pudo exportar el reporte en la ubicación seleccionada.");
        }
        finally
        {
            LiberarOcupado(propietarioOcupado);
        }
    }

    private bool TryConstruirConsultaComun(out ConsultaReporteContableSolicitud consulta)
    {
        consulta = new ConsultaReporteContableSolicitud();
        if (!FormatosOperativos.TryParseFechaIsoOpcional(FechaCorteVistaPrevia, out var fechaCorte)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FechaDesdeVistaPrevia, out var fechaDesde)
            || !FormatosOperativos.TryParseUuidOpcional(CuentaVistaPreviaId, out var cuentaId))
        {
            PublicarAviso(TipoNotificacion.Error, "Verifique fechas opcionales (DD/MM/AAAA) y identificador de cuenta.");
            return false;
        }

        var opcion = TipoVistaPrevia ?? TiposVistaPrevia[0];
        consulta.Tipo = opcion.Valor;
        consulta.FechaCorte = fechaCorte;
        consulta.FechaDesde = fechaDesde;
        consulta.CuentaContableId = cuentaId;

        if (!string.IsNullOrWhiteSpace(NivelVistaPreviaTexto))
        {
            if (!FormatosOperativos.TryParseEntero(NivelVistaPreviaTexto, 1, 9, out var n))
            {
                PublicarAviso(TipoNotificacion.Error, "El nivel del reporte debe estar entre 1 y 9.");
                return false;
            }

            consulta.Nivel = n;
        }

        return true;
    }

    private void LimpiarVistaPrevia()
    {
        _filasVistaPrevia.Clear();
        CabeceraVistaPrevia = [];
        _ultimaVistaPrevia = null;
        TieneArchivoVistaPrevia = false;
        ResumenVistaPrevia = string.Empty;
        EstadoVistaPreviaReporte = EstadoVistaPrevia.SinConsultar;
        PaginadorVistaPrevia.RefrescarFuente(_filasVistaPrevia);
    }

}
