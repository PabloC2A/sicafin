using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Common;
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
public sealed partial class AsientoManualViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty]
    private string _tipoAsiento = "Diario";

    [ObservableProperty]
    private DateTime? _fecha;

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

    /// <summary>
    /// Balance en vivo para la barra superior y el bloqueo del Guardar:
    /// solo cuentan las partidas con cuenta y monto (la misma regla del Registrar).
    /// </summary>
    public decimal TotalDebe => Lineas.Where(EsPartidaValida).Sum(l => l.Debit ?? 0m);

    public decimal TotalHaber => Lineas.Where(EsPartidaValida).Sum(l => l.Credit ?? 0m);

    public decimal DiferenciaAsiento => TotalDebe - TotalHaber;

    public bool EstaBalanceado =>
        TotalDebe > 0 && DiferenciaAsiento == 0 && Lineas.Count(EsPartidaValida) >= 2;

    public string BalanceDetalle
    {
        get
        {
            if (Lineas.Count(EsPartidaValida) < 2)
            {
                return "Agregue al menos dos partidas (una al debe y una al haber).";
            }

            return DiferenciaAsiento == 0m
                ? "El registro cuadra: ya puede guardar."
                : $"Diferencia de $ {Math.Abs(DiferenciaAsiento):N2}: ajuste las partidas.";
        }
    }

    public AsientoManualViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IFechaOperativa fecha)
    {
        BusyMessage = "Guardando registro...";
        Fecha = fecha.Ahora.Date;
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        Lineas.CollectionChanged += (_, _) =>
        {
            SuscribirLineas();
            NotificarBalance();
        };
        SuscribirLineas();
    }

    private void SuscribirLineas()
    {
        foreach (var linea in Lineas)
        {
            linea.PropertyChanged -= AlCambiarLinea;
            linea.PropertyChanged += AlCambiarLinea;
        }
    }

    private void AlCambiarLinea(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(JournalEntryLine.AccountCode)
            or nameof(JournalEntryLine.Debit)
            or nameof(JournalEntryLine.Credit))
        {
            NotificarBalance();
        }
    }

    private void NotificarBalance()
    {
        OnPropertyChanged(nameof(TotalDebe));
        OnPropertyChanged(nameof(TotalHaber));
        OnPropertyChanged(nameof(DiferenciaAsiento));
        OnPropertyChanged(nameof(EstaBalanceado));
        OnPropertyChanged(nameof(BalanceDetalle));
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    private static bool EsPartidaValida(JournalEntryLine l) =>
        !string.IsNullOrWhiteSpace(l.AccountCode) && ((l.Debit ?? 0m) > 0 || (l.Credit ?? 0m) > 0);

    partial void OnFechaChanged(DateTime? value)
    {
        RevalidarSiTieneError(nameof(Fecha), ValidarFecha);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    partial void OnDetalleChanged(string value)
    {
        RevalidarSiTieneError(nameof(Detalle), ValidarDetalle);
        RegistrarCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeRegistrar() => !HasErrors && EstaBalanceado;

    private bool ValidarFecha()
    {
        bool valido = Fecha is not null;
        AsignarError(nameof(Fecha), valido ? null : "Elija la fecha del registro.");
        return valido;
    }

    private bool ValidarDetalle()
    {
        bool valido = !string.IsNullOrWhiteSpace(Detalle);
        AsignarError(nameof(Detalle), valido ? null : "Escriba el detalle.");
        return valido;
    }

    [RelayCommand(CanExecute = nameof(PuedeRegistrar))]
    private async Task RegistrarAsync(CancellationToken ct)
    {
        LimpiarErrores();

        bool valido = ValidarFecha();
        valido &= ValidarDetalle();
        if (!valido)
        {
            RegistrarCommand.NotifyCanExecuteChanged();
            return;
        }

        var partidas = Lineas
            .Where(EsPartidaValida)
            .Select(l => new PartidaDto(l.AccountCode.Trim(), l.Debit ?? 0m, l.Credit ?? 0m))
            .ToList();
        if (partidas.Count < 2)
        {
            _navigationStore.ShowError("Mínimo dos partidas (una al debe y una al haber).");
            return;
        }

        var debe = partidas.Sum(p => p.Debe);
        var haber = partidas.Sum(p => p.Haber);
        if (debe <= 0 || debe != haber)
        {
            _navigationStore.ShowError($"El registro no cuadra: débito {debe:N2} vs crédito {haber:N2}.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var fecha = Fecha;
            if (fecha is null)
            {
                return;
            }

            var r = await _mediador.Send(new RegistrarAsientoManual(
                TipoAsiento, DateOnly.FromDateTime(fecha.Value.Date), Detalle.Trim(),
                string.IsNullOrWhiteSpace(Beneficiario) ? null : Beneficiario.Trim(),
                usuarioId, partidas), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess($"Asiento {r.Valor} publicado.");
            _navigationStore.SolicitarNavegacion(Rutas.LibroDiario);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void Volver()
    {
        _navigationStore.SolicitarNavegacion(Rutas.LibroDiario);
    }
}
