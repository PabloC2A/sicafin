using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Catalogos.Dtos;

namespace SICAFIN.Desktop.ViewModels.Captaciones;

public sealed partial class AportesViewModel
{
    // --- Modo 4: Excedentes y Dividendos de la Asamblea ---
    [ObservableProperty]
    private int _ejercicio = DateTime.Now.Year - 1;

    [ObservableProperty]
    private decimal _montoTotalExcedentes;

    [ObservableProperty]
    private FilaExcedenteDto? _cuentaExcedenteSeleccionada;

    [ObservableProperty]
    private MedioPagoDto? _medioPagoDividendo;

    public ObservableCollection<FilaExcedenteDto> CuentasConExcedente { get; } = [];

    public async Task CargarCuentasConExcedenteAsync(CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            MensajeCarga = "Cargando padrón de cuentas con excedentes pendientes...";

            await CargarMediosYTurnoAsync(ct);
            if (MedioPagoDividendo is null && MediosPago.Count > 0)
            {
                MedioPagoDividendo = MediosPago.FirstOrDefault(m => m.EsEfectivo) ?? MediosPago[0];
            }

            var r = await _mediador.Send(new ListarCuentasConExcedente(), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            CuentasConExcedente.Clear();
            foreach (var f in r.Valor)
            {
                CuentasConExcedente.Add(f);
            }

            Aviso = CuentasConExcedente.Count == 0
                ? "No existen dividendos pendientes de cobro."
                : $"{CuentasConExcedente.Count} cuenta(s) con dividendos disponibles.";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al listar excedentes: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task EjecutarDistribuirExcedentesAsync(CancellationToken ct)
    {
        if (MontoTotalExcedentes <= 0)
        {
            _navigationStore?.ShowError("El monto total a distribuir debe ser mayor a cero.");
            return;
        }

        try
        {
            Ocupado = true;
            MensajeCarga = $"Distribuyendo excedentes del ejercicio {Ejercicio}...";

            var comando = new DistribuirExcedentes(
                Ejercicio,
                MontoTotalExcedentes,
                _sesion.UsuarioId);

            var r = await _mediador.Send(comando, ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"¡Distribución completada! Se asignaron excedentes a {r.Valor} cuenta(s) de aportaciones activas.");

            MontoTotalExcedentes = 0;
            await CargarCuentasConExcedenteAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al distribuir excedentes: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task EjecutarPagarDividendoAsync(CancellationToken ct)
    {
        if (CuentaExcedenteSeleccionada is null)
        {
            _navigationStore?.ShowError("Seleccione una cuenta de la lista para proceder con el pago del dividendo.");
            return;
        }

        if (MedioPagoDividendo is null)
        {
            _navigationStore?.ShowError("Seleccione un medio de pago de ventanilla.");
            return;
        }

        try
        {
            Ocupado = true;
            MensajeCarga = "Efectuando pago de dividendo en ventanilla...";

            var comando = new PagarDividendo(
                CuentaExcedenteSeleccionada.CuentaId,
                MedioPagoDividendo.Id,
                _sesion.UsuarioId,
                TurnoId);

            var r = await _mediador.Send(comando, ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"¡Dividendo pagado exitosamente! Monto: ${r.Valor:N2}");

            CuentaExcedenteSeleccionada = null;
            await CargarCuentasConExcedenteAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al pagar dividendo: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }
}
