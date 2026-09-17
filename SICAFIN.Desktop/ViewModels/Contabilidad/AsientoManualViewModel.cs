using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Desktop.Controls.Accounting;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Contabilidad;

/// <summary>
/// Asiento manual con partida doble sobre el editor de asientos.
/// </summary>
public sealed partial class AsientoManualViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Registrando asiento...";

    [ObservableProperty]
    private string _tipoAsiento = "Diario";

    [ObservableProperty]
    private DateTime? _fecha = DateTime.Now;

    [ObservableProperty]
    private string _detalle = string.Empty;

    [ObservableProperty]
    private string? _beneficiario;

    public string[] TiposAsiento { get; } = ["Diario", "Ingresos", "Egresos"];

    public ObservableCollection<JournalEntryLine> Lineas { get; } =
    [
        new() { AccountCode = "1.1.01.05.05" },
        new() { AccountCode = "2.1.01.35.05" },
    ];

    public AsientoManualViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
    }

    public AsientoManualViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    [RelayCommand]
    private async Task RegistrarAsync(CancellationToken ct)
    {
        if (Fecha is null)
        {
            _navigationStore?.ShowError("Seleccione la fecha del asiento.");
            return;
        }

        if (string.IsNullOrWhiteSpace(Detalle))
        {
            _navigationStore?.ShowError("El detalle es obligatorio.");
            return;
        }

        var partidas = Lineas
            .Where(l => !string.IsNullOrWhiteSpace(l.AccountCode)
                && ((l.Debit ?? 0m) > 0 || (l.Credit ?? 0m) > 0))
            .Select(l => new PartidaDto(l.AccountCode.Trim(), l.Debit ?? 0m, l.Credit ?? 0m))
            .ToList();
        if (partidas.Count < 2)
        {
            _navigationStore?.ShowError("Mínimo dos partidas (una al debe y una al haber).");
            return;
        }

        var debe = partidas.Sum(p => p.Debe);
        var haber = partidas.Sum(p => p.Haber);
        if (debe <= 0 || debe != haber)
        {
            _navigationStore?.ShowError($"El asiento no balancea: debe {debe:N2} vs haber {haber:N2}.");
            return;
        }

        try
        {
            Ocupado = true;
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new RegistrarAsientoManual(
                TipoAsiento, DateOnly.FromDateTime(Fecha.Value.Date), Detalle.Trim(),
                string.IsNullOrWhiteSpace(Beneficiario) ? null : Beneficiario.Trim(),
                usuarioId, partidas), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Asiento {r.Valor} publicado.");
            _navigationStore?.SolicitarNavegacion("LibroDiario");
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
    private void Volver()
    {
        _navigationStore?.SolicitarNavegacion("LibroDiario");
    }
}
