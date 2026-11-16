using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Pagination;
using SICAFIN.Desktop.Services;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Desktop.ViewModels.Contabilidad;

public sealed partial class CierresContablesViewModel : ViewModelBase
{
    private Func<bool> CapturarContexto()
    {
        var vida = TokenVida; var version = _sesion.Version; var revision = _revision; var agencia = SucursalId;
        return () => !vida.IsCancellationRequested && version == _sesion.Version && revision == _revision && agencia == SucursalId;
    }

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
        => SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion, CapturarContexto(), TokenVida, ct);

    private IAsyncRelayCommand CrearConfirmacionVigente(Func<CancellationToken, Task> ejecutar)
    {
        var vigente = CapturarContexto();
        return ConfirmacionVigente.Crear(_sesion, ejecutar, () => vigente() && !IsBusy, TokenVida);
    }

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigation;
    private long _revision;
    private Guid _agenciaConsultada;
    private bool _cargandoSucursales;
    [ObservableProperty] private Guid _sucursalId;
    [ObservableProperty] private string? _errorConsulta;
    [ObservableProperty] private string? _errorSucursales;
    public ObservableCollection<SucursalDto> Sucursales { get; } = [];
    public ObservableCollection<CierreContableDto> Cierres { get; } = [];
    public PaginadorLista<CierreContableDto> Paginador { get; } = new(8);
    public bool PuedeConsultar => _sesion.Tiene(Permisos.ContabilidadConsultar);
    public bool MostrarRegistro => _sesion.Tiene(Permisos.ContabilidadCerrar);
    public bool PuedeRegistrar => _sesion.Tiene(Permisos.ContabilidadCerrar) && !IsBusy;
    public bool HayErrorConsulta => !string.IsNullOrWhiteSpace(ErrorConsulta);
    public bool HayErrorSucursales => !string.IsNullOrWhiteSpace(ErrorSucursales);
    public bool MostrarSinSucursales => !IsBusy && !HayErrorSucursales && Sucursales.Count == 0;
    public bool HayConsulta => _agenciaConsultada == SucursalId && SucursalId != Guid.Empty && !HayErrorConsulta;
    public bool MostrarVacio => !IsBusy && HayConsulta && Cierres.Count == 0;
    public bool MostrarResultados => HayConsulta && Cierres.Count > 0;
    public CierreContableDto? UltimoCierre => HayConsulta ? Cierres.FirstOrDefault() : null;
    public string AgenciaTexto => Sucursales.FirstOrDefault(s => s.Id == SucursalId)?.Nombre ?? "Seleccione una agencia";
    public string EstadoCierre => UltimoCierre is { } ultimo
        ? $"Cierre vigente al {ultimo.FechaCierre:dd/MM/yyyy} · {AgenciaTexto}"
        : HayConsulta ? $"Sin cierre contable registrado · {AgenciaTexto}" : "Consulte los cierres de la agencia seleccionada.";
    public string EfectoCierre => UltimoCierre is { } ultimo
        ? $"Bloquea las operaciones con fecha valor hasta el {ultimo.FechaCierre:dd/MM/yyyy}, inclusive. El período mensual mantiene su propio estado."
        : "El cierre contable por agencia y el período mensual son controles independientes del cierre operativo diario.";

    public CierresContablesViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigation)
    {
        _mediador = mediador; _sesion = sesion; _navigation = navigation;
        BusyMessage = "Consultando cierres contables…";
        IniciarCarga(CargarSucursalesAsync, _navigation.MostrarErrorInesperado);
    }

    partial void OnSucursalIdChanged(Guid value)
    {
        ++_revision; _agenciaConsultada = Guid.Empty;
        Cierres.Clear(); Paginador.RefrescarFuente(Cierres); ErrorConsulta = null;
        NotificarEstado();
        if (!_cargandoSucursales) IniciarCarga(ConsultarAsync, _navigation.MostrarErrorInesperado);
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(IsBusy) or nameof(ErrorConsulta) or nameof(ErrorSucursales)) NotificarEstado();
    }

    private void NotificarEstado()
    {
        foreach (var name in new[] { nameof(PuedeRegistrar), nameof(HayErrorConsulta), nameof(HayErrorSucursales), nameof(MostrarSinSucursales), nameof(HayConsulta), nameof(MostrarVacio), nameof(MostrarResultados), nameof(UltimoCierre), nameof(AgenciaTexto), nameof(EstadoCierre), nameof(EfectoCierre) }) OnPropertyChanged(name);
        EliminarCommand.NotifyCanExecuteChanged(); RegistrarCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private async Task ActualizarSucursalesAsync(CancellationToken ct) => await CargarSucursalesAsync(ct);

    private async Task CargarSucursalesAsync(CancellationToken ct)
    {
        if (!PuedeConsultar || IsBusy) return;
        using var vida = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        var token = vida.Token;
        ErrorSucursales = null;
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await EnviarAsync(new ListarSucursales(), token);
            token.ThrowIfCancellationRequested();
            if (!resultado.EsExitoso)
            {
                ErrorSucursales = "No se pudieron consultar las agencias. Actualice para reintentar.";
                _navigation.MostrarErrores(resultado.Errores); return;
            }
            Sucursales.Clear(); foreach (var sucursal in resultado.Valor) Sucursales.Add(sucursal);
            var seleccion = Sucursales.Any(s => s.Id == SucursalId) ? SucursalId
                : Sucursales.FirstOrDefault(s => s.EsMatriz)?.Id ?? (Sucursales.Count > 0 ? Sucursales[0].Id : Guid.Empty);
            _cargandoSucursales = true;
            try { SucursalId = seleccion; }
            finally { _cargandoSucursales = false; }
            await ConsultarAsync(token);
            NotificarEstado();
        }, ex => { if (token.IsCancellationRequested) return; ErrorSucursales = "No se pudieron consultar las agencias. Actualice para reintentar."; _navigation.MostrarErrorInesperado(ex); });
    }

    [RelayCommand]
    private async Task ConsultarAsync(CancellationToken ct)
    {
        if (!PuedeConsultar || !Sucursales.Any(s => s.Id == SucursalId)) return;
        var agencia = SucursalId; var revision = ++_revision;
        using var vida = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        var token = vida.Token;
        bool Vigente() => revision == _revision && agencia == SucursalId && !token.IsCancellationRequested;
        ErrorConsulta = null; _agenciaConsultada = Guid.Empty; NotificarEstado();
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await EnviarAsync(new ListarCierresContables(agencia), token);
            if (!Vigente()) return;
            if (!resultado.EsExitoso)
            {
                ErrorConsulta = "No se pudo actualizar el historial. Vuelva a consultar antes de operar.";
                _navigation.MostrarErrores(resultado.Errores); return;
            }
            Cierres.Clear();
            foreach (var cierre in resultado.Valor.Where(c => c.SucursalId == agencia).OrderByDescending(c => c.FechaCierre)) Cierres.Add(cierre);
            _agenciaConsultada = agencia; Paginador.EstablecerFuente(Cierres); NotificarEstado();
        }, ex =>
        {
            if (!Vigente()) return;
            ErrorConsulta = "No se pudo actualizar el historial. Vuelva a consultar antes de operar.";
            _navigation.MostrarErrorInesperado(ex);
        }, sigueVigente: Vigente);
    }

    private bool PuedeEliminar(CierreContableDto? cierre) => cierre is not null && !TokenVida.IsCancellationRequested && !IsBusy && !HayErrorSucursales
        && _sesion.Tiene(Permisos.ContabilidadCerrar) && PuedeConsultar && HayConsulta && UltimoCierre?.Id == cierre.Id
        && cierre.SucursalId == SucursalId && Cierres.Contains(cierre);

    [RelayCommand(CanExecute = nameof(PuedeEliminar))]
    private void Eliminar(CierreContableDto? cierre)
    {
        if (!PuedeEliminar(cierre) || cierre is null) return;
        var usuario = _sesion.UsuarioId; var registrado = false;
        _navigation.ShowConfirmation("Eliminar último cierre contable",
            "Se quitará el último bloqueo por fecha de esta agencia. El cierre anterior, si existe, seguirá vigente. Esta acción no reabre el período mensual ni revierte el cierre operativo diario.",
            "Eliminar cierre", CrearConfirmacionVigente(async token =>
            {
                if (registrado || usuario != _sesion.UsuarioId || !PuedeEliminar(cierre)) return;
                _navigation.CloseModal();
                await EjecutarOperacionAsync(async () =>
                {
                    var resultado = await EnviarAsync(new EliminarCierreContable(cierre.Id, usuario), token);
                    if (!resultado.EsExitoso) { _navigation.MostrarErrores(resultado.Errores); return; }
                    registrado = true;
                    _navigation.MostrarExito($"Cierre del {cierre.FechaCierre:dd/MM/yyyy} eliminado.");
                    await ConsultarAsync(token);
                }, _navigation.MostrarErrorInesperado, mensaje: "Eliminando cierre contable…");
            }), true,
            [("Agencia:", AgenciaTexto), ("Fecha del cierre:", cierre.FechaCierre.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.CurrentCulture)), ("Cerrado por:", cierre.CerradoPor)]);
    }

    [RelayCommand(CanExecute = nameof(PuedeRegistrar))]
    private void Registrar()
    {
        if (PuedeRegistrar) _navigation.SolicitarNavegacion(Rutas.PeriodoContable, SucursalId);
    }
}
