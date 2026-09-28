using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Personal.Consultas;
using SICAFIN.Application.Personal.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Ventanilla;

/// <summary>
/// Apertura de turno de ventanilla con fondo inicial.
/// </summary>
public sealed partial class CajaAperturaViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty]
    private Guid _cajaId;

    [ObservableProperty]
    private Guid _cajeroId;

    [ObservableProperty]
    private decimal? _fondoInicial;

    public ObservableCollection<CajaDto> Cajas { get; } = [];
    public ObservableCollection<PersonalDto> Cajeros { get; } = [];

    public CajaAperturaViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Abriendo turno de ventanilla...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);
    }

    partial void OnCajaIdChanged(Guid value)
    {
        RevalidarSiTieneError(nameof(CajaId), ValidarCaja);
        AbrirCommand.NotifyCanExecuteChanged();
    }

    partial void OnCajeroIdChanged(Guid value)
    {
        RevalidarSiTieneError(nameof(CajeroId), ValidarCajero);
        AbrirCommand.NotifyCanExecuteChanged();
    }

    partial void OnFondoInicialChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(FondoInicial), ValidarFondo);
        AbrirCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeAbrir() => !HasErrors;

    private bool ValidarCaja()
    {
        bool valido = CajaId != Guid.Empty;
        AsignarError(nameof(CajaId), valido ? null : "Seleccione una terminal de caja para abrir el turno.");
        return valido;
    }

    private bool ValidarCajero()
    {
        bool valido = CajeroId != Guid.Empty;
        AsignarError(nameof(CajeroId), valido ? null : "Seleccione el cajero responsable del turno.");
        return valido;
    }

    private bool ValidarFondo()
    {
        bool valido = FondoInicial is >= 0;
        AsignarError(nameof(FondoInicial), valido ? null : "El fondo inicial no puede ser negativo.");
        return valido;
    }

    [RelayCommand(CanExecute = nameof(PuedeAbrir))]
    private async Task AbrirAsync(CancellationToken ct)
    {
        LimpiarErrores();

        bool valido = ValidarCaja();
        valido &= ValidarCajero();
        valido &= ValidarFondo();
        if (!valido)
        {
            AbrirCommand.NotifyCanExecuteChanged();
            return;
        }

        var fondo = FondoInicial;
        if (fondo is null)
        {
            return;
        }

        decimal fondoValor = fondo.Value;
        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await _mediador.Send(new AbrirTurno(CajaId, CajeroId, fondoValor, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess($"Turno abierto correctamente con fondo de $ {fondoValor:N2}.");
            _navigationStore.SolicitarNavegacion(Rutas.TurnoCaja);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void Volver()
    {
        _navigationStore.SolicitarNavegacion(Rutas.TurnoCaja);
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {

            var rCajas = await _mediador.Send(new ListarCajas(true), ct);
            if (rCajas.EsExitoso)
            {
                Cajas.Clear();
                foreach (var c in rCajas.Valor)
                {
                    Cajas.Add(c);
                }

                if (CajaId == Guid.Empty && Cajas.Count > 0)
                {
                    CajaId = Cajas[0].Id;
                }
            }

            var rPersonal = await _mediador.Send(new ListarPersonal(true), ct);
            if (rPersonal.EsExitoso)
            {
                Cajeros.Clear();
                foreach (var p in rPersonal.Valor)
                {
                    Cajeros.Add(p);
                }

                if (CajeroId == Guid.Empty && Cajeros.Count > 0)
                {
                    CajeroId = Cajeros[0].Id;
                }
            }
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Cargando terminales de caja y cajeros...");
    }
}
