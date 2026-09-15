using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.ViewModels.Captaciones;

public sealed partial class AportesViewModel
{
    // --- Modo 1: Apertura de Cuenta de Aportaciones ---
    [ObservableProperty]
    private ClienteDto? _clienteApertura;

    [ObservableProperty]
    private ProductoAporteDto? _productoAporteSeleccionado;

    public ObservableCollection<ProductoAporteDto> ProductosAporte { get; } = [];

    // --- Modo 2: Compra de Certificados en Ventanilla ---
    [ObservableProperty]
    private int _certificadosAComprar = 1;

    [ObservableProperty]
    private MedioPagoDto? _medioPagoSeleccionado;

    [ObservableProperty]
    private string? _referenciaCompra;

    [ObservableProperty]
    private string? _bancoCompra;

    [ObservableProperty]
    private Guid? _turnoId;

    public ObservableCollection<MedioPagoDto> MediosPago { get; } = [];

    public decimal TotalCompraCalculado =>
        Cuenta != null ? CertificadosAComprar * Cuenta.ValorNominal : 0m;

    partial void OnCertificadosAComprarChanged(int value)
    {
        OnPropertyChanged(nameof(TotalCompraCalculado));
    }

    // --- Modo 3: Liquidación y Cierre de Cuenta ---
    [ObservableProperty]
    private MedioPagoDto? _medioPagoLiquidacion;

    public async Task CargarProductosAporteAsync(CancellationToken ct)
    {
        try
        {
            var r = await _mediador.Send(new ListarProductosAporte(true), ct);
            if (r.EsExitoso)
            {
                ProductosAporte.Clear();
                foreach (var p in r.Valor) ProductosAporte.Add(p);
                if (ProductoAporteSeleccionado is null && ProductosAporte.Count > 0)
                {
                    ProductoAporteSeleccionado = ProductosAporte[0];
                }
            }
        }
        catch { }
    }

    public async Task CargarMediosYTurnoAsync(CancellationToken ct)
    {
        try
        {
            var rMedios = await _mediador.Send(new ListarMediosPago(true), ct);
            if (rMedios.EsExitoso)
            {
                MediosPago.Clear();
                foreach (var m in rMedios.Valor) MediosPago.Add(m);

                var ef = MediosPago.FirstOrDefault(m => m.EsEfectivo) ?? MediosPago.FirstOrDefault();
                if (MedioPagoSeleccionado is null && ef != null) MedioPagoSeleccionado = ef;
                if (MedioPagoLiquidacion is null && ef != null) MedioPagoLiquidacion = ef;
            }

            var rTurnos = await _mediador.Send(new ListarTurnos(null, true), ct);
            if (rTurnos.EsExitoso)
            {
                TurnoId = rTurnos.Valor.FirstOrDefault(t => t.Estado == "Abierto")?.Id;
            }
        }
        catch { }
    }

    [RelayCommand]
    private void AbrirSelectorClienteAperturaModal()
    {
        if (_navigationStore is null || _mediador is null) return;

        _navigationStore.ShowModal(new ClienteSelectorDialogViewModel(
            _mediador,
            _navigationStore,
            cliente =>
            {
                ClienteApertura = cliente;
            }));
    }

    [RelayCommand]
    private async Task EjecutarAperturaCuentaAsync(CancellationToken ct)
    {
        if (ClienteApertura is null)
        {
            _navigationStore?.ShowError("Debe seleccionar un socio titular del padrón.");
            return;
        }

        if (ProductoAporteSeleccionado is null)
        {
            _navigationStore?.ShowError("Debe seleccionar un producto de aportación financiero.");
            return;
        }

        try
        {
            Ocupado = true;
            MensajeCarga = "Aperturando cuenta de aportaciones...";

            var comando = new AbrirCuentaAporte(
                ClienteApertura.Id,
                ProductoAporteSeleccionado.Id,
                _sesion.UsuarioId);

            var resultado = await _mediador.Send(comando, ct);
            if (!resultado.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", resultado.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("¡Cuenta de aportaciones aperturada exitosamente!");

            var clienteId = ClienteApertura.Id;
            ClienteApertura = null;
            await CargarCuentasClienteAsync(clienteId, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al aperturar cuenta: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task EjecutarCompraCertificadosAsync(CancellationToken ct)
    {
        if (Cuenta is null)
        {
            _navigationStore?.ShowError("Seleccione primero una cuenta de aportaciones activa.");
            return;
        }

        if (CertificadosAComprar <= 0)
        {
            _navigationStore?.ShowError("La cantidad de certificados a comprar debe ser mayor a 0.");
            return;
        }

        if (MedioPagoSeleccionado is null)
        {
            _navigationStore?.ShowError("Seleccione un medio de pago de ventanilla.");
            return;
        }

        try
        {
            Ocupado = true;
            MensajeCarga = "Procesando compra de certificados en ventanilla...";

            var comando = new ComprarCertificados(
                Cuenta.Id,
                CertificadosAComprar,
                MedioPagoSeleccionado.Id,
                _sesion.UsuarioId,
                TurnoId,
                ReferenciaCompra,
                BancoCompra);

            var resultado = await _mediador.Send(comando, ct);
            if (!resultado.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", resultado.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"¡Compra de {CertificadosAComprar} certificado(s) registrada con éxito! Total: ${TotalCompraCalculado:N2}");

            CertificadosAComprar = 1;
            ReferenciaCompra = null;
            BancoCompra = null;

            await CargarCuentasClienteAsync(Cuenta.ClienteId, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error en compra de certificados: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task EjecutarLiquidacionCuentaAsync(CancellationToken ct)
    {
        if (Cuenta is null)
        {
            _navigationStore?.ShowError("Seleccione una cuenta de aportaciones activa.");
            return;
        }

        if (MedioPagoLiquidacion is null)
        {
            _navigationStore?.ShowError("Seleccione el medio de pago para liquidar y devolver los haberes.");
            return;
        }

        try
        {
            Ocupado = true;
            MensajeCarga = "Liquidando y cerrando cuenta de aportes...";

            var comando = new CerrarCuentaAporte(
                Cuenta.Id,
                MedioPagoLiquidacion.Id,
                _sesion.UsuarioId,
                TurnoId);

            var resultado = await _mediador.Send(comando, ct);
            if (!resultado.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", resultado.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("La cuenta de aportaciones ha sido cerrada y liquidada formalmente.");

            await CargarCuentasClienteAsync(Cuenta.ClienteId, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al cerrar cuenta: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }
}
