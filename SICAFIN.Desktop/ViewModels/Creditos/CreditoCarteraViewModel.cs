using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Creditos;

/// <summary>
/// Cartera vencida, reestructuración con cuatro ojos y ejecución de garantes.
/// Dividido en partials por sub-dominio: Reestructura, Gestion (pausas,
/// cargos, buró, reasignación) y Garantes (ver archivos adjuntos).
/// </summary>
public sealed partial class CreditoCarteraViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private readonly IServicioReportes _reportes = null!;
    private readonly NavigationStore _navigationStore = null!;

    [ObservableProperty]
    private CreditoDto? _credito;

    [ObservableProperty]
    private TurnoCajaDto? _turnoActivo;

    public ObservableCollection<MedioPagoDto> MediosPago { get; } = [];
    public ObservableCollection<FilaCarteraDto> CarteraVencida { get; } = [];

    public bool PuedeReestructurar => Credito != null && Credito.Estado == "Activo";
    public bool TieneGarantes => Credito != null && Credito.Garantes.Count > 0;

    public CreditoCarteraViewModel(IMediator mediador, SesionActual sesion, IServicioReportes reportes, NavigationStore navigationStore)
    {
        BusyMessage = "Cargando cartera...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _reportes = reportes;
        _ = CargarAsync(null, CancellationToken.None);
    }

    public CreditoCarteraViewModel() : this(
        null!,
        null!,
        null!,
        null!) { }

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
            _navigationStore.SolicitarNavegacion("Prestamos");
            return;
        }

        _navigationStore.SolicitarNavegacion("Prestamos", new CreditoParams(Credito.Id));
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
            var ruta = await GuardadorReportes.GuardarYAbrirAsync(
                pdf, $"cartera-vencida-{DateTime.Now:yyyyMMdd-HHmmss}.pdf", ct);
            _navigationStore.ShowSuccess($"Reporte de cartera vencida exportado en:\n{ruta}", "Reporte Generado");
        }
        catch (Exception ex)
        {
            _navigationStore.ShowError($"Error al generar reporte: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    private string UsuarioActual() => _sesion?.UsuarioId ?? "admin";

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
            await CargarGestionAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore.ShowError(ex.Message);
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
            _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
            return;
        }

        CarteraVencida.Clear();
        foreach (var fila in r.Valor)
        {
            CarteraVencida.Add(fila);
        }
    }
}
