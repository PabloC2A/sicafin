using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Escritorio.Presentacion;

namespace SICAFIN.Escritorio.Pantallas;

public partial class PantallaNormasYAlertasViewModel
{
    [RelayCommand]
    private Task ConsultarAlertasAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseUuidOpcional(FiltroResponsableAlertaId, out var resp)
            || !FormatosOperativos.TryParseUuidOpcional(FiltroReglaAlertaId, out var regla)
            || !FormatosOperativos.TryParseEntero(LimiteAlertasTexto, 1, 500, out var limite))
        {
            AvisarError("Verifique identificador opcionales de responsable/regla y el límite (1-500).");
            return Task.CompletedTask;
        }

        return LeerAsync(
            token => Cliente.ConsultarAlertasCumplimientoAsync(
                new ConsultarAlertasCumplimientoSolicitud
                {
                    Estado = FiltroEstadoAlerta,
                    ResponsableId = resp,
                    ReglaId = regla,
                    Limite = limite,
                },
                deadline: Plazo(),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                foreach (var a in r.Alertas)
                {
                    _etiquetas[a.AlertaCumplimientoId] = $"{a.CodigoRegla} · {FechaVisible.Formatear(a.FechaCorteEvaluacion)}";
                    _responsablesAlerta[a.AlertaCumplimientoId] = a.ResponsableId;
                }

                TablaAlertas.Cargar(r.Alertas.Select(a => new FilaTexto(
                    a.CodigoRegla,
                    FechaVisible.Formatear(a.FechaCorteEvaluacion),
                    $"{a.ValorMedido} / {a.ValorLimite}",
                    EtiquetasRegulacion.Visible(a.Estado),
                    EtiquetasRegulacion.Visible(a.ResultadoUltimaEvaluacion),
                    a.AlertaCumplimientoId)));
                if (r.Alertas.FirstOrDefault() is { } primera && string.IsNullOrWhiteSpace(AlertaCumplimientoId))
                {
                    AlertaCumplimientoId = primera.AlertaCumplimientoId;
                    Canal.Operativo.UltimaAlertaCumplimientoId = primera.AlertaCumplimientoId;
                }

                AvisarExito($"Se encontraron {r.Alertas.Count} alerta(s) de cumplimiento.");
            },
            "No se pudieron consultar las alertas de cumplimiento.",
            ct,
            TablaAlertas.Limpiar);
    }

    [RelayCommand]
    private void AbrirGestionAlerta(FilaTexto? fila)
    {
        if (!PuedeEditar || fila?.Id is not { Length: > 0 } id)
        {
            return;
        }

        TablaAlertas.Seleccionada = fila;
        AlertaCumplimientoId = id;
        Canal.Operativo.UltimaAlertaCumplimientoId = id;
        if (_responsablesAlerta.TryGetValue(id, out var responsable) && !string.IsNullOrWhiteSpace(responsable))
        {
            ResponsableId = responsable;
            ResponsableSeleccionado = SeleccionarUsuario(responsable);
        }
        else
        {
            ResponsableId = string.Empty;
            ResponsableSeleccionado = UsuariosDisponibles.FirstOrDefault();
        }

        AccionCorrectiva = string.Empty;
        JustificacionCierre = string.Empty;
        EvidenciaArchivoId = string.Empty;
        OnPropertyChanged(nameof(ResumenAlertaCumplimiento));
        OnPropertyChanged(nameof(ResumenEvidenciaArchivo));
        AbrirModalFlotante(new FormularioGestionAlertaCumplimiento(this), 660);
    }

    [RelayCommand]
    private async Task GestionarAlertaAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(AlertaCumplimientoId, out var alerta)
            || !FormatosOperativos.TryParseUuid(ResponsableId, out var responsable)
            || ResponsableSeleccionado is null
            || !string.Equals(ResponsableSeleccionado.UsuarioId, ResponsableId, StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(AccionCorrectiva)
            || !FormatosOperativos.TryParseUuidOpcional(EvidenciaArchivoId, out var evidencia))
        {
            AvisarError("Verifique identificador de alerta, identificador de responsable y acción correctiva.");
            return;
        }

        var solicitud = new GestionarAlertaCumplimientoSolicitud
        {
            AlertaCumplimientoId = alerta.ToString("D"),
            ResponsableId = responsable.ToString("D"),
            AccionCorrectiva = AccionCorrectiva.Trim(),
            EvidenciaArchivoId = evidencia,
        };

        await EscribirAsync(
            "D12.GestionarAlertaCumplimiento",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.GestionarAlertaCumplimientoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Alerta is not null ? null : ErrorPorDefecto(r.Error, "No se pudo gestionar la alerta."),
            r =>
            {
                Canal.Operativo.UltimaAlertaCumplimientoId = r.Alerta.AlertaCumplimientoId;
                ResumenNormasAlertas = $"Alerta {r.Alerta.CodigoRegla} en estado {EtiquetasRegulacion.Visible(r.Alerta.Estado)}.";
                AvisarExito("Gestión de alerta registrada.");
                CerrarFormularioFlotanteAlExito();
                _ = ConsultarAlertasAsync(CancellationToken.None);
            },
            ct);
    }

    [RelayCommand]
    private void SolicitarCierreAlerta()
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(AlertaCumplimientoId, out var alerta)
            || string.IsNullOrWhiteSpace(JustificacionCierre)
            || !FormatosOperativos.TryParseUuidOpcional(EvidenciaArchivoId, out var evidencia))
        {
            AvisarError("Verifique identificador de alerta y justificación de cierre.");
            return;
        }

        var solicitud = new CerrarAlertaCumplimientoSolicitud
        {
            AlertaCumplimientoId = alerta.ToString("D"),
            JustificacionCierre = JustificacionCierre.Trim(),
            EvidenciaArchivoId = evidencia,
        };

        Confirmar(
            "Cerrar alerta de cumplimiento",
            $"Se cerrará {ResumenAlertaCumplimiento} verificando el cumplimiento normativo.",
            "Cerrar alerta",
            ct => !string.Equals(AlertaCumplimientoId, solicitud.AlertaCumplimientoId, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(EvidenciaArchivoId.Trim(), solicitud.EvidenciaArchivoId, StringComparison.OrdinalIgnoreCase)
                ? RechazarSeleccionCambiada()
                : EscribirAsync(
                "D12.CerrarAlertaCumplimiento",
                (id, token) =>
                {
                    solicitud.ComandoId = id;
                    return Cliente.CerrarAlertaCumplimientoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                },
                static r => r.Exito && r.Alerta is not null ? null : ErrorPorDefecto(r.Error, "No se pudo cerrar la alerta."),
                r =>
                {
                    ResumenNormasAlertas = $"Alerta {r.Alerta.CodigoRegla} cerrada ({EtiquetasRegulacion.Visible(r.Alerta.Estado)}).";
                    AvisarExito("Alerta de cumplimiento cerrada.");
                    CerrarFormularioFlotanteAlExito();
                    _ = ConsultarAlertasAsync(CancellationToken.None);
                },
                ct));
    }

}
