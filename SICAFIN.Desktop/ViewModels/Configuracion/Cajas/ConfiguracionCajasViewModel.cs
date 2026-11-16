using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Messages;
using SICAFIN.Desktop.Presentation.Pagination;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Cajas;

public sealed partial class ConfiguracionCajasViewModel : ViewModelBase
{

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
    {
        var modal = _navigationStore.CurrentModalViewModel;
        var vigilarModal = modal is null || modal is EquipoRegistroViewModel d && ReferenceEquals(d.Padre, this);
        return SolicitudVigente.EnviarAsync(
            _mediador, solicitud, _sesion,
            () => !vigilarModal || ReferenceEquals(modal, _navigationStore.CurrentModalViewModel), TokenVida, ct);
    }

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly IDialogService _dialogos;

    [ObservableProperty] private string? _error;
    [ObservableProperty] private string? _aviso;
    [ObservableProperty] private bool _mostrarFormulario;

    public ObservableCollection<CajaDto> Cajas { get; } = [];
    public ObservableCollection<SucursalDto> Sucursales { get; } = [];
    [ObservableProperty] private CajaDto? _cajaSeleccionada;
    [ObservableProperty] private string _nombreNuevaCaja = string.Empty;
    [ObservableProperty] private string? _descripcionNuevaCaja;
    [ObservableProperty] private Guid _sucursalId;
    [ObservableProperty] private string _searchText = string.Empty;

    public PaginadorLista<CajaDto> PaginadorCajas { get; } = new(8);

    public IEnumerable<CajaDto> CajasVisibles => string.IsNullOrWhiteSpace(SearchText)
        ? Cajas
        : Cajas.Where(c =>
            c.Nombre.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase) ||
            (c.Descripcion ?? string.Empty).Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase));

    public bool SinResultados => PaginadorCajas.Vacio;

    public bool HayResultados => PaginadorCajas.HayResultados;

    public string MensajeVacio => Cajas.Count == 0
        ? "No hay equipos de caja registrados."
        : "Sin equipos con los filtros actuales.";

    public ConfiguracionCajasViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IDialogService? dialogos = null)
    {
        BusyMessage = "Cargando equipos de caja...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _dialogos = dialogos ?? new DialogService(mediador, navigationStore);
        Cajas.CollectionChanged += (_, _) => NotificarFiltro();
        IniciarCarga(CargarTodoAsync, _navigationStore.MostrarErrorInesperado);
    }

    partial void OnSearchTextChanged(string value) => NotificarFiltro();

    private void NotificarFiltro()
    {
        PaginadorCajas.RefrescarFuente(CajasVisibles);
        OnPropertyChanged(nameof(CajasVisibles));
        OnPropertyChanged(nameof(SinResultados));
        OnPropertyChanged(nameof(HayResultados));
        OnPropertyChanged(nameof(MensajeVacio));
    }

    [RelayCommand]
    private void AplicarFiltro() => NotificarFiltro();

    [RelayCommand]
    private void LimpiarFiltros()
    {
        SearchText = string.Empty;
    }

    private async Task CargarTodoAsync(CancellationToken ct)
    {
        var vida = TokenVida;
        var version = _sesion.Version;
        ErrorConsulta = null;
        await CargarCajasAsync(ct);
        if (vida.IsCancellationRequested || version != _sesion.Version || ct.IsCancellationRequested) return;
        try { await CargarSucursalesAsync(ct); }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ErrorConsulta = "No se pudieron actualizar las sucursales. Intente de nuevo."; _navigationStore.MostrarErrorInesperado(ex); }
    }

    private async Task CargarSucursalesAsync(CancellationToken ct)
    {
        var r = await EnviarAsync(new ListarSucursales(), ct);
        if (!r.EsExitoso)
        {
            ErrorConsulta = "No se pudieron actualizar las sucursales. Intente de nuevo.";
            Error = MensajesError.Unir(r.Errores);
            return;
        }

        Sucursales.Clear();
        foreach (var s in r.Valor)
        {
            Sucursales.Add(s);
        }

        if (SucursalId == Guid.Empty && Sucursales.Count > 0)
        {
            SucursalId = Sucursales.FirstOrDefault(x => x.EsMatriz)?.Id
                ?? Sucursales[0].Id;
        }
    }

    [RelayCommand]
    private async Task CargarCajasAsync(CancellationToken ct)
    {
        var vida = TokenVida;
        var version = _sesion.Version;
        var pagina = PaginadorCajas.CurrentPage;
        var seleccion = CajaSeleccionada?.Id;
        Error = null;
        ErrorConsulta = null;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new ListarCajas(), ct);
            if (!r.EsExitoso) { ErrorConsulta = "No se pudieron actualizar los equipos. Intente de nuevo."; Error = MensajesError.Unir(r.Errores); return; }
            Cajas.Clear();
            foreach (var c in r.Valor) Cajas.Add(c);
            CajaSeleccionada = Cajas.FirstOrDefault(c => c.Id == seleccion);
            Aviso = Cajas.Count == 0 ? "No hay equipos registrados." : null;
        }, ex => { ErrorConsulta = "No se pudieron actualizar los equipos. Intente de nuevo."; Error = _navigationStore.RegistrarErrorInesperado(ex); });
        if (!vida.IsCancellationRequested && !ct.IsCancellationRequested && version == _sesion.Version)
            PaginadorCajas.GoToPageCommand.Execute(Math.Min(pagina, PaginadorCajas.TotalPaginas));
    }

    [RelayCommand]
    private void AbrirFormulario() { NombreNuevaCaja = string.Empty; DescripcionNuevaCaja = null; SucursalId = Sucursales.FirstOrDefault(x => x.EsMatriz)?.Id ?? Sucursales.FirstOrDefault()?.Id ?? Guid.Empty; Error = null; Aviso = null; MostrarFormulario = true; _dialogos.MostrarRegistroEquipo(this); }

    [RelayCommand]
    private void CerrarFormulario() { MostrarFormulario = false; _navigationStore.CloseModal(); Error = null; }

    [RelayCommand]
    private async Task CrearCajaAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (string.IsNullOrWhiteSpace(NombreNuevaCaja)) { Error = "Escriba el nombre del equipo."; return; }
        if (SucursalId == Guid.Empty) { Error = "Elija la sucursal del equipo."; return; }
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new CrearCaja(
                NombreNuevaCaja.Trim(),
                SucursalId,
                _sesion.UsuarioId,
                string.IsNullOrWhiteSpace(DescripcionNuevaCaja) ? null : DescripcionNuevaCaja.Trim()), ct);
            if (!r.EsExitoso) { Error = MensajesError.Unir(r.Errores); return; }
            Aviso = $"Equipo registrado correctamente.";
            MostrarFormulario = false;
            _navigationStore.CloseModal();
            await CargarCajasAsync(ct);
        }, ex => Error = _navigationStore.RegistrarErrorInesperado(ex), mensaje: "Registrando equipo de caja...");
    }

    [RelayCommand]
    private async Task DesactivarCajaAsync(CajaDto? caja, CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (caja is not null) CajaSeleccionada = caja;
        if (CajaSeleccionada is null) { Error = "Elija un equipo para desactivar."; return; }
        var id = CajaSeleccionada.Id;
        var nombre = CajaSeleccionada.Nombre;
        _navigationStore.ConfirmarDesactivar(
            "Desactivar equipo",
            $"¿Desactivar el equipo {nombre}? Ya no podrá usarse en ventanilla.",
            ConfirmacionVigente.Crear(_sesion, token => EjecutarDesactivarCajaAsync(id, token), () => !Ocupado, TokenVida),
            details: [("Equipo:", nombre)]);
        await Task.CompletedTask;
    }

    private async Task EjecutarDesactivarCajaAsync(Guid id, CancellationToken ct)
    {
        Error = null; Aviso = null;
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new DesactivarCaja(id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = MensajesError.Unir(r.Errores); return; }
            Aviso = "Equipo desactivado correctamente.";
            CajaSeleccionada = null;
            await CargarCajasAsync(ct);
        }, ex => Error = _navigationStore.RegistrarErrorInesperado(ex), mensaje: "Desactivando equipo...");
    }
}
