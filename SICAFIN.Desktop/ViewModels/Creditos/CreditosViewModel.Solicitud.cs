using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.ViewModels.Creditos;

public sealed partial class CreditosViewModel
{
    // --- Modo 1: Solicitud de Crédito ---
    [ObservableProperty]
    private ClienteDto? _clienteSolicitante;

    [ObservableProperty]
    private ProductoCreditoDto? _productoSolicitud;

    [ObservableProperty]
    private decimal _montoSolicitado = 1000m;

    [ObservableProperty]
    private int _plazoMesesSolicitado = 12;

    [ObservableProperty]
    private string _descripcionGarantia = string.Empty;

    [ObservableProperty]
    private decimal _valorDeclaradoGarantia = 0m;

    public ObservableCollection<ProductoCreditoDto> ProductosCredito { get; } = [];
    public ObservableCollection<GaranteSolicitudItem> GarantesSolicitud { get; } = [];
    public ObservableCollection<GarantiaSolicitudItem> GarantiasSolicitud { get; } = [];

    public async Task CargarProductosCreditoAsync(CancellationToken ct)
    {
        if (ProductosCredito.Count > 0) return;

        try
        {
            var r = await _mediador.Send(new ListarProductosCredito(SoloActivos: true), ct);
            if (r.EsExitoso)
            {
                ProductosCredito.Clear();
                foreach (var p in r.Valor) ProductosCredito.Add(p);
                ProductoSolicitud = ProductosCredito.FirstOrDefault();
            }
        }
        catch { }
    }

    [RelayCommand]
    private void AbrirSelectorClienteSolicitudModal()
    {
        if (_navigationStore is null || _mediador is null) return;

        _navigationStore.ShowModal(new ClienteSelectorDialogViewModel(
            _mediador,
            _navigationStore,
            cliente =>
            {
                if (cliente.Estado != "Aprobado" && cliente.Estado != "Activo")
                {
                    _navigationStore.ShowError($"El socio '{cliente.NombreCompleto}' se encuentra en estado '{cliente.Estado}'. Solo se admiten socios activos o aprobados.");
                    return;
                }
                ClienteSolicitante = cliente;
            },
            string.Empty));
    }

    [RelayCommand]
    private void AbrirSelectorGaranteModal()
    {
        if (_navigationStore is null || _mediador is null) return;

        _navigationStore.ShowModal(new ClienteSelectorDialogViewModel(
            _mediador,
            _navigationStore,
            garante =>
            {
                if (garante.Id == ClienteSolicitante?.Id)
                {
                    _navigationStore.ShowError("El solicitante no puede ser su propio garante solidario.");
                    return;
                }
                if (GarantesSolicitud.Any(g => g.ClienteId == garante.Id))
                {
                    _navigationStore.ShowError("Este socio ya está agregado como garante a la solicitud.");
                    return;
                }

                GarantesSolicitud.Add(new GaranteSolicitudItem(
                    garante.Id,
                    garante.NombreCompleto,
                    garante.NumeroDocumento,
                    MontoSolicitado));
            },
            string.Empty));
    }

    [RelayCommand]
    private void QuitarGarante(GaranteSolicitudItem item)
    {
        if (item != null) GarantesSolicitud.Remove(item);
    }

    [RelayCommand]
    private void AgregarGarantiaALista()
    {
        if (string.IsNullOrWhiteSpace(DescripcionGarantia))
        {
            _navigationStore?.ShowError("Ingrese la descripción de la garantía (ej: Pagaré, Hipoteca, Vehículo).");
            return;
        }
        if (ValorDeclaradoGarantia <= 0)
        {
            _navigationStore?.ShowError("El valor declarado de la garantía debe ser mayor a $ 0.00.");
            return;
        }

        GarantiasSolicitud.Add(new GarantiaSolicitudItem(DescripcionGarantia.Trim(), ValorDeclaradoGarantia));
        DescripcionGarantia = string.Empty;
        ValorDeclaradoGarantia = 0m;
    }

    [RelayCommand]
    private void QuitarGarantia(GarantiaSolicitudItem item)
    {
        if (item != null) GarantiasSolicitud.Remove(item);
    }

    [RelayCommand]
    private async Task RegistrarSolicitudCreditoAsync(CancellationToken ct)
    {
        if (ClienteSolicitante is null)
        {
            _navigationStore?.ShowError("Debe seleccionar un socio solicitante.");
            return;
        }

        if (ProductoSolicitud is null)
        {
            _navigationStore?.ShowError("Debe seleccionar una línea de crédito regulada por la SEPS.");
            return;
        }

        if (MontoSolicitado < ProductoSolicitud.MontoMinimo || MontoSolicitado > ProductoSolicitud.MontoMaximo)
        {
            _navigationStore?.ShowError($"El monto debe estar entre $ {ProductoSolicitud.MontoMinimo:N2} y $ {ProductoSolicitud.MontoMaximo:N2} para el producto '{ProductoSolicitud.Nombre}'.");
            return;
        }

        if (PlazoMesesSolicitado <= 0 || PlazoMesesSolicitado > ProductoSolicitud.PlazoMaximoMeses)
        {
            _navigationStore?.ShowError($"El plazo debe ser de 1 a {ProductoSolicitud.PlazoMaximoMeses} meses.");
            return;
        }

        if (ProductoSolicitud.RequiereGarante && GarantesSolicitud.Count == 0)
        {
            _navigationStore?.ShowError($"El producto '{ProductoSolicitud.Nombre}' exige al menos un garante solidario registrado.");
            return;
        }

        try
        {
            Ocupado = true;
            MensajeCarga = "Registrando solicitud de crédito formal...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";

            var r = await _mediador.Send(new SolicitarCredito(
                ClienteSolicitante.Id,
                ProductoSolicitud.Id,
                MontoSolicitado,
                PlazoMesesSolicitado,
                usuarioId), ct);

            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            var nuevoCreditoId = r.Valor;

            // Asociar garantes registrados
            foreach (var g in GarantesSolicitud)
            {
                await _mediador.Send(new AgregarGarante(nuevoCreditoId, g.ClienteId, g.Monto, usuarioId), ct);
            }

            // Asociar garantías registradas
            foreach (var gar in GarantiasSolicitud)
            {
                await _mediador.Send(new AgregarGarantia(nuevoCreditoId, gar.Descripcion, gar.Valor, usuarioId), ct);
            }

            _navigationStore?.ShowSuccess("¡Solicitud de crédito ingresada exitosamente! Lista para revisión gerencial.", "Solicitud Registrada");

            // Limpiar formulario y consultar la operación creada
            GarantesSolicitud.Clear();
            GarantiasSolicitud.Clear();
            await CargarDatosCompletosCreditoAsync(nuevoCreditoId, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al solicitar crédito: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }
}

public sealed record GaranteSolicitudItem(Guid ClienteId, string Nombres, string Cedula, decimal Monto);
public sealed record GarantiaSolicitudItem(string Descripcion, decimal Valor);
