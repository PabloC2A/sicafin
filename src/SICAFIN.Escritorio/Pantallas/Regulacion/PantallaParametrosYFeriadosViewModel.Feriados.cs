using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;

namespace SICAFIN.Escritorio.Pantallas;

public partial class PantallaParametrosYFeriadosViewModel
{
    [RelayCommand]
    private Task ConsultarFeriadosAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseFechaIsoOpcional(FechaReferenciaFeriados, out var refFecha))
        {
            AvisarError("La fecha de referencia debe usar formato DD/MM/AAAA.");
            return Task.CompletedTask;
        }

        var solicitud = new ConsultarCalendarioFeriadosSolicitud
        {
            SoloVigentes = SoloVigentesFeriados,
            FechaReferencia = refFecha,
        };
        if (!string.IsNullOrWhiteSpace(FiltroAnioFeriados))
        {
            if (!FormatosOperativos.TryParseEntero(FiltroAnioFeriados, 2000, 2100, out var anio))
            {
                AvisarError("El año del calendario debe estar entre 2000 y 2100.");
                return Task.CompletedTask;
            }

            solicitud.Anio = anio;
        }

        return LeerAsync(
            token => Cliente.ConsultarCalendarioFeriadosAsync(solicitud, deadline: Plazo(), cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                _normasPorFeriado.Clear();
                foreach (var f in r.Feriados)
                {
                    _normasPorFeriado[f.FeriadoId] = f.NormaId;
                }
                TablaFeriados.Cargar(r.Feriados.Select(f => new FilaTexto(
                    FechaVisible.Formatear(f.Fecha),
                    f.Nombre,
                    string.Equals(f.Ambito, "LOCAL", StringComparison.OrdinalIgnoreCase) ? "Local" : "Nacional",
                    FechaVisible.Formatear(f.VigenteDesde),
                    string.IsNullOrEmpty(f.VigenteHasta) ? "Sin término" : FechaVisible.Formatear(f.VigenteHasta),
                    f.FeriadoId)));
                FeriadoAnteriorId = BajaFeriadoId = string.Empty;
                OnPropertyChanged(nameof(CantidadFeriados));
                OnPropertyChanged(nameof(ResumenFeriadoAnterior));
                OnPropertyChanged(nameof(ResumenBajaFeriado));
                AvisoFeriados = r.RequiereAvisoAnioSiguiente ? r.MensajeAvisoAnioSiguiente : string.Empty;
                AvisarExito($"Se encontraron {r.Feriados.Count} feriado(s).");
            },
            "No se pudo consultar el calendario de feriados.",
            ct,
            TablaFeriados.Limpiar);
    }

    [RelayCommand]
    private async Task RegistrarFeriadoAsync(CancellationToken ct)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (!FormatosOperativos.TryParseFechaIso(FeriadoFecha, out var fecha)
            || string.IsNullOrWhiteSpace(FeriadoNombre)
            || !FormatosOperativos.TryParseFechaIso(FeriadoDesde, out var desde)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FeriadoHasta, out var hasta)
            || !FormatosOperativos.TryParseUuidOpcional(FeriadoNormaId, out var norma))
        {
            AvisarError("Verifique fecha del feriado, nombre, vigencia (DD/MM/AAAA) y norma opcional.");
            return;
        }

        var solicitud = new RegistrarFeriadoSolicitud
        {
            Fecha = fecha,
            Nombre = FeriadoNombre.Trim(),
            Ambito = FeriadoAmbito.ToUpperInvariant(),
            VigenteDesde = desde,
            VigenteHasta = hasta,
            NormaId = norma,
        };

        await EscribirAsync(
            "D12.RegistrarFeriado",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.RegistrarFeriadoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Feriado is not null ? null : ErrorPorDefecto(r.Error, "No se pudo registrar el feriado."),
            r =>
            {
                FeriadoAnteriorId = BajaFeriadoId = r.Feriado.FeriadoId;
                ResumenOperacion = $"Feriado {r.Feriado.Nombre} ({FechaVisible.Formatear(r.Feriado.Fecha)}) registrado.";
                AvisarExito("Feriado registrado.");
                CerrarFormularioFlotanteAlExito();
            },
            ct);

        if (TipoMensaje == TipoNotificacion.Exito && !ct.IsCancellationRequested)
        {
            await ConsultarFeriadosAsync(ct);
        }
    }

    [RelayCommand]
    private async Task CorregirFeriadoAsync(CancellationToken ct)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (TablaFeriados.Seleccionada?.Id != FeriadoAnteriorId || string.IsNullOrWhiteSpace(FeriadoAnteriorId)
            || !FormatosOperativos.TryParseUuid(FeriadoAnteriorId, out var anterior)
            || !FormatosOperativos.TryParseFechaIso(FeriadoFecha, out var fecha)
            || string.IsNullOrWhiteSpace(FeriadoNombre)
            || !FormatosOperativos.TryParseFechaIso(FeriadoDesde, out var desde)
            || !FormatosOperativos.TryParseFechaIsoOpcional(FeriadoHasta, out var hasta)
            || !FormatosOperativos.TryParseUuidOpcional(FeriadoNormaId, out var norma)
            || !FormatosOperativos.TryParseFechaIso(FechaCierreAnterior, out var cierre))
        {
            AvisarError("Verifique identificador del feriado anterior, fecha de cierre anterior y nuevos datos (DD/MM/AAAA).");
            return;
        }

        var solicitud = new CorregirFeriadoSolicitud
        {
            FeriadoAnteriorId = anterior.ToString("D"),
            NuevaFecha = fecha,
            NuevoNombre = FeriadoNombre.Trim(),
            NuevoAmbito = FeriadoAmbito.ToUpperInvariant(),
            NuevoVigenteDesde = desde,
            NuevoVigenteHasta = hasta,
            NuevaNormaId = norma,
            FechaCierreAnterior = cierre,
        };

        string? idActualizado = null;
        await EscribirAsync(
            "D12.CorregirFeriado",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.CorregirFeriadoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Feriado is not null ? null : ErrorPorDefecto(r.Error, "No se pudo corregir el feriado."),
            r =>
            {
                idActualizado = FeriadoAnteriorId = BajaFeriadoId = r.Feriado.FeriadoId;
                ResumenOperacion = $"Feriado corregido: {r.Feriado.Nombre} ({FechaVisible.Formatear(r.Feriado.Fecha)}).";
                AvisarExito("Feriado corregido.");
                CerrarFormularioFlotanteAlExito();
            },
            ct);

        if (TipoMensaje == TipoNotificacion.Exito && !ct.IsCancellationRequested)
        {
            await ConsultarFeriadosAsync(ct);
            if (!string.IsNullOrEmpty(idActualizado))
            {
                var filaActualizada = TablaFeriados.Paginador.Elementos.FirstOrDefault(f => f.Id == idActualizado);
                if (filaActualizada is not null)
                {
                    TablaFeriados.Seleccionada = filaActualizada;
                }
            }
        }
    }

    [RelayCommand]
    private void SolicitarBajaFeriado()
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (TablaFeriados.Seleccionada?.Id != BajaFeriadoId || string.IsNullOrWhiteSpace(BajaFeriadoId)
            || !FormatosOperativos.TryParseUuid(BajaFeriadoId, out var feriado)
            || !FormatosOperativos.TryParseFechaIso(BajaFeriadoHasta, out var hasta))
        {
            AvisarError("Verifique identificador del feriado y fecha de baja (DD/MM/AAAA).");
            return;
        }

        var solicitud = new DarDeBajaFeriadoSolicitud
        {
            FeriadoId = feriado.ToString("D"),
            VigenteHasta = hasta,
        };

        var sesion = VersionSesion;
        CerrarFormularioFlotanteAlExito();
        Confirmar(
            "Dar de baja feriado",
            $"Se cerrará la vigencia del feriado {ResumenBajaFeriado} al {FechaVisible.Formatear(hasta)}.",
            "Dar de baja",
            async ct =>
            {
                if (!EsSesionVigente(sesion) || !PuedeEscribir || TablaFeriados.Seleccionada?.Id != solicitud.FeriadoId)
                {
                    return;
                }

                await EscribirAsync(
                    "D12.DarDeBajaFeriado",
                    (id, token) =>
                    {
                        solicitud.ComandoId = id;
                        return Cliente.DarDeBajaFeriadoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                    },
                    static r => r.Exito && r.Feriado is not null ? null : ErrorPorDefecto(r.Error, "No se pudo dar de baja el feriado."),
                    r =>
                    {
                        ResumenOperacion = $"Feriado {r.Feriado.Nombre} cerrado hasta {FechaVisible.Formatear(r.Feriado.VigenteHasta)}.";
                        AvisarExito("Feriado dado de baja.");
                    },
                    ct);

                if (TipoMensaje == TipoNotificacion.Exito && !ct.IsCancellationRequested)
                {
                    await ConsultarFeriadosAsync(ct);
                }
            });
    }
}
