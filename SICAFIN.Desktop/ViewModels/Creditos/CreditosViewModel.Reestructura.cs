using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Desktop.ViewModels.Creditos;

public sealed partial class CreditosViewModel
{
    // --- Modo 4: Cartera Vencida, Reestructuración y Garantes ---
    [ObservableProperty]
    private int _mesesExtra = 3;

    [ObservableProperty]
    private int _mesesGracia = 0;

    [ObservableProperty]
    private string _motivoReestructura = string.Empty;

    [ObservableProperty]
    private decimal _montoEjecucionGarante;

    [ObservableProperty]
    private int _indiceGaranteAEjecutar = 0;

    public ObservableCollection<FilaCarteraDto> CarteraVencida { get; } = [];
    public ObservableCollection<SolicitudReestructuraDto> SolicitudesReestructura { get; } = [];

    [RelayCommand]
    public async Task CargarCarteraVencidaAsync(CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            MensajeCarga = "Listando cartera vencida por mora...";
            var r = await _mediador.Send(new ListarCarteraVencida(), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            CarteraVencida.Clear();
            foreach (var fila in r.Valor) CarteraVencida.Add(fila);

            if (Credito != null)
            {
                var s = await _mediador.Send(new ListarSolicitudesReestructura(Credito.Id), ct);
                SolicitudesReestructura.Clear();
                if (s.EsExitoso)
                {
                    foreach (var sol in s.Valor) SolicitudesReestructura.Add(sol);
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task ExportarCarteraPdfAsync(CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            MensajeCarga = "Generando reporte de cartera en mora...";
            if (CarteraVencida.Count == 0) await CargarCarteraVencidaAsync(ct);

            var pdf = _reportes.CarteraVencidaPdf([.. CarteraVencida], "Reporte de Cartera Vencida al Corte");
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sicafin", "reportes");
            Directory.CreateDirectory(dir);
            var ruta = Path.Combine(dir, $"cartera-vencida-{DateTime.Now:yyyyMMdd-HHmmss}.pdf");
            await File.WriteAllBytesAsync(ruta, pdf, ct);
            _navigationStore?.ShowSuccess($"Reporte de cartera vencida exportado en:\n{ruta}", "Reporte Generado");
        }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al generar reporte: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task SolicitarReestructuraAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore?.ShowError("Consulte un crédito activo primero.");
            return;
        }

        if (Credito.Estado != "Activo")
        {
            _navigationStore?.ShowError($"El crédito está en estado '{Credito.Estado}'. Solo se reestructuran créditos activos con saldo.");
            return;
        }

        if (string.IsNullOrWhiteSpace(MotivoReestructura))
        {
            _navigationStore?.ShowError("Debe ingresar la justificación técnica de la reestructuración.");
            return;
        }

        try
        {
            Ocupado = true;
            MensajeCarga = "Enviando solicitud de reestructura a gerencia...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";

            var r = await _mediador.Send(new SolicitarReestructura(
                Credito.Id,
                TipoReestructura.ExtensionPlazo,
                MesesExtra,
                MesesGracia,
                null,
                MotivoReestructura.Trim(),
                usuarioId), ct);

            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("Solicitud de reestructuración registrada y enviada a revisión (principio de cuatro ojos).");
            MotivoReestructura = string.Empty;
            await CargarCarteraVencidaAsync(ct);
        }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task AprobarReestructuraAsync(Guid solicitudId)
    {
        try
        {
            Ocupado = true;
            MensajeCarga = "Aprobando solicitud de reestructura...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";

            var r = await _mediador.Send(new AprobarReestructura(solicitudId, usuarioId), CancellationToken.None);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("Solicitud aprobada. Ahora puede presionar 'Aplicar' para recalcular las cuotas sobre el saldo.");
            await CargarCarteraVencidaAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task AplicarReestructuraAsync(Guid solicitudId)
    {
        try
        {
            Ocupado = true;
            MensajeCarga = "Regenerando tabla de amortización sobre el saldo de capital...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";

            var r = await _mediador.Send(new AplicarReestructura(solicitudId, usuarioId), CancellationToken.None);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("¡Reestructuración aplicada exitosamente! Se generaron las nuevas cuotas y se preservó el histórico.");
            if (Credito != null) await CargarDatosCompletosCreditoAsync(Credito.Id, CancellationToken.None);
            await CargarCarteraVencidaAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task EjecutarGaranteAsync(CancellationToken ct)
    {
        if (Credito is null || Credito.Garantes.Count == 0)
        {
            _navigationStore?.ShowError("El crédito no posee garantes solidarios para ejecutar.");
            return;
        }

        if (MontoEjecucionGarante <= 0)
        {
            _navigationStore?.ShowError("El monto a ejecutar debe ser mayor a $ 0.00.");
            return;
        }

        await CargarMediosYTurnosAsync(ct);
        var medio = MedioPagoCobro ?? MediosPagoCredito.FirstOrDefault(m => m.EsEfectivo) ?? MediosPagoCredito.FirstOrDefault();
        if (medio is null) return;

        try
        {
            Ocupado = true;
            MensajeCarga = "Ejecutando cobro al garante solidario...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var turnoId = medio.EsEfectivo ? TurnoActivoCobro?.Id : null;

            var r = await _mediador.Send(new EjecutarGarante(
                Credito.Id,
                IndiceGaranteAEjecutar,
                MontoEjecucionGarante,
                medio.Id,
                usuarioId,
                turnoId), ct);

            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Garante ejecutado por $ {MontoEjecucionGarante:N2} y aplicado a la deuda del crédito.");
            MontoEjecucionGarante = 0;
            await CargarDatosCompletosCreditoAsync(Credito.Id, ct);
        }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }
}
