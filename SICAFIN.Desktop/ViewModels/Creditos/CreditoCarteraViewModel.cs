using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Desktop.ViewModels.Creditos;

/// <summary>
/// Cartera vencida, reestructuración con cuatro ojos y ejecución de garantes.
/// </summary>
public sealed partial class CreditoCarteraViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private readonly IServicioReportes _reportes = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Cargando cartera...";

    [ObservableProperty]
    private CreditoDto? _credito;

    [ObservableProperty]
    private int _mesesExtra = 3;

    [ObservableProperty]
    private int _mesesGracia;

    [ObservableProperty]
    private string _motivoReestructura = string.Empty;

    [ObservableProperty]
    private string _motivoRechazo = string.Empty;

    [ObservableProperty]
    private decimal? _montoEjecucionGarante;

    [ObservableProperty]
    private int _indiceGarante;

    [ObservableProperty]
    private TurnoCajaDto? _turnoActivo;

    public ObservableCollection<MedioPagoDto> MediosPago { get; } = [];
    public ObservableCollection<FilaCarteraDto> CarteraVencida { get; } = [];
    public ObservableCollection<SolicitudReestructuraDto> Solicitudes { get; } = [];

    public bool PuedeReestructurar => Credito != null && Credito.Estado == "Activo";
    public bool TieneGarantes => Credito != null && Credito.Garantes.Count > 0;

    public CreditoCarteraViewModel(IMediator mediador, SesionActual sesion, IServicioReportes reportes)
    {
        _mediador = mediador;
        _sesion = sesion;
        _reportes = reportes;
        _ = CargarAsync(null, CancellationToken.None);
    }

    public CreditoCarteraViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<IServicioReportes>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    partial void OnCreditoChanged(CreditoDto? value)
    {
        OnPropertyChanged(nameof(PuedeReestructurar));
        OnPropertyChanged(nameof(TieneGarantes));
    }

    public void Inicializar(CreditoParams? parametros)
    {
        _ = CargarAsync(parametros?.CreditoId, CancellationToken.None);
    }

    [RelayCommand]
    private void Volver()
    {
        if (Credito is null)
        {
            _navigationStore?.SolicitarNavegacion("Prestamos");
            return;
        }

        _navigationStore?.SolicitarNavegacion("Prestamos", new CreditoParams(Credito.Id));
    }

    [RelayCommand]
    private async Task ExportarCarteraPdfAsync(CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            BusyMessage = "Generando reporte de cartera en mora...";
            if (CarteraVencida.Count == 0)
            {
                await CargarCarteraVencidaAsync(ct);
            }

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
            BusyMessage = "Enviando solicitud de reestructura a gerencia...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new SolicitarReestructura(
                Credito.Id, TipoReestructura.ExtensionPlazo, MesesExtra, MesesGracia,
                null, MotivoReestructura.Trim(), usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("Solicitud de reestructuración registrada y enviada a revisión (principio de cuatro ojos).");
            MotivoReestructura = string.Empty;
            await CargarSolicitudesAsync(ct);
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
    private async Task AprobarSolicitudAsync(Guid solicitudId)
    {
        try
        {
            Ocupado = true;
            BusyMessage = "Aprobando solicitud de reestructura...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new AprobarReestructura(solicitudId, usuarioId), CancellationToken.None);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("Solicitud aprobada. Ahora puede presionar 'Aplicar' para recalcular las cuotas sobre el saldo.");
            await CargarSolicitudesAsync(CancellationToken.None);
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
    private async Task RechazarSolicitudAsync(Guid solicitudId)
    {
        if (string.IsNullOrWhiteSpace(MotivoRechazo))
        {
            _navigationStore?.ShowError("Escriba el motivo del rechazo antes de rechazar la solicitud.");
            return;
        }

        var motivo = MotivoRechazo.Trim();
        _navigationStore?.ShowConfirmation(
            title: "Rechazar reestructura",
            message: "¿Confirma rechazar la solicitud de reestructuración? Esta decisión es definitiva.",
            confirmText: "Rechazar",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarRechazoAsync(solicitudId, motivo, token)),
            isDanger: true,
            details:
            [
                ("Motivo:", motivo),
            ]);
        await Task.CompletedTask;
    }

    private async Task EjecutarRechazoAsync(Guid solicitudId, string motivo, CancellationToken ct)
    {
        _navigationStore?.CloseModal();

        try
        {
            Ocupado = true;
            BusyMessage = "Rechazando solicitud de reestructura...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new RechazarReestructura(solicitudId, motivo, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("Solicitud de reestructuración rechazada.");
            MotivoRechazo = string.Empty;
            await CargarSolicitudesAsync(ct);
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
    private async Task AplicarSolicitudAsync(Guid solicitudId)
    {
        try
        {
            Ocupado = true;
            BusyMessage = "Regenerando tabla de amortización sobre el saldo de capital...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new AplicarReestructura(solicitudId, usuarioId), CancellationToken.None);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("¡Reestructuración aplicada exitosamente! Se generaron las nuevas cuotas y se preservó el histórico.");
            if (Credito != null)
            {
                var recarga = await _mediador.Send(new ObtenerCredito(Credito.Id), CancellationToken.None);
                if (recarga.EsExitoso)
                {
                    Credito = recarga.Valor;
                }
            }

            await CargarSolicitudesAsync(CancellationToken.None);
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

        if (MontoEjecucionGarante is null or <= 0)
        {
            _navigationStore?.ShowError("El monto a ejecutar debe ser mayor a $ 0.00.");
            return;
        }

        if (IndiceGarante < 0 || IndiceGarante >= Credito.Garantes.Count)
        {
            _navigationStore?.ShowError("Seleccione un garante válido de la lista.");
            return;
        }

        var medio = MediosPago.FirstOrDefault(m => m.EsEfectivo) ?? MediosPago.FirstOrDefault();
        if (medio is null)
        {
            _navigationStore?.ShowError("No hay medios de pago disponibles.");
            return;
        }

        if (medio.EsEfectivo && TurnoActivo is null)
        {
            _navigationStore?.ShowError("La ejecución en efectivo exige turno de caja abierto.");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = "Ejecutando cobro al garante solidario...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var turnoId = medio.EsEfectivo ? TurnoActivo?.Id : null;
            var monto = MontoEjecucionGarante.Value;

            var r = await _mediador.Send(new EjecutarGarante(
                Credito.Id, IndiceGarante, monto, medio.Id, usuarioId, turnoId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Garante ejecutado por $ {monto:N2} y aplicado a la deuda del crédito.");
            MontoEjecucionGarante = null;
            var recarga = await _mediador.Send(new ObtenerCredito(Credito.Id), ct);
            if (recarga.EsExitoso)
            {
                Credito = recarga.Valor;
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

    private async Task CargarAsync(Guid? creditoId, CancellationToken ct)
    {
        try
        {
            Ocupado = true;

            var m = await _mediador.Send(new ListarMediosPago(SoloActivos: true), ct);
            if (m.EsExitoso)
            {
                MediosPago.Clear();
                foreach (var medio in m.Valor)
                {
                    MediosPago.Add(medio);
                }
            }

            var t = await _mediador.Send(new ListarTurnos(SoloAbiertos: true), ct);
            if (t.EsExitoso)
            {
                TurnoActivo = t.Valor.FirstOrDefault(x => x.Estado == "Abierto");
            }

            if (creditoId.HasValue)
            {
                var r = await _mediador.Send(new ObtenerCredito(creditoId.Value), ct);
                if (r.EsExitoso)
                {
                    Credito = r.Valor;
                }
            }

            await CargarCarteraVencidaAsync(ct);
            await CargarSolicitudesAsync(ct);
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

    private async Task CargarCarteraVencidaAsync(CancellationToken ct)
    {
        var r = await _mediador.Send(new ListarCarteraVencida(), ct);
        if (!r.EsExitoso)
        {
            _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
            return;
        }

        CarteraVencida.Clear();
        foreach (var fila in r.Valor)
        {
            CarteraVencida.Add(fila);
        }
    }

    private async Task CargarSolicitudesAsync(CancellationToken ct)
    {
        Solicitudes.Clear();
        if (Credito is null)
        {
            return;
        }

        var s = await _mediador.Send(new ListarSolicitudesReestructura(Credito.Id), ct);
        if (s.EsExitoso)
        {
            foreach (var sol in s.Valor)
            {
                Solicitudes.Add(sol);
            }
        }
    }
}
