using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Respaldo;

namespace SICAFIN.Desktop.ViewModels.Configuracion;

public sealed partial class RespaldosViewModel : ViewModelBase
{
    private readonly GestorRespaldosLocales _service;
    private readonly SesionActual _session;
    private readonly NavigationStore _navigation;

    [ObservableProperty] private string _archivoRecuperar = string.Empty;
    [ObservableProperty] private string? _mensaje;
    [ObservableProperty] private string? _error;
    [ObservableProperty] private bool _recuperacionPendiente;

    public ObservableCollection<RespaldoLocal> Respaldos { get; } = [];
    public string BaseActual => _service.BaseActual;
    public string Carpeta => _service.Carpeta;
    public bool PuedeGestionar => _session.Tiene(Permisos.AdminUsuarios);
    public bool MostrarVacio => Respaldos.Count == 0 && !Ocupado && string.IsNullOrWhiteSpace(Error);
    public bool HayRespaldos => Respaldos.Count > 0;

    public RespaldosViewModel(GestorRespaldosLocales service, SesionActual session, NavigationStore navigation)
    {
        _service = service;
        _session = session;
        _navigation = navigation;
        Respaldos.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(MostrarVacio));
            OnPropertyChanged(nameof(HayRespaldos));
        };
        Actualizar();
        if (PuedeGestionar)
        {
            try { Mensaje = _service.UltimoResultado; }
            catch (Exception ex) { InformarErrorInesperado(ex, "Consultar recuperación anterior"); }
        }
    }

    public void InformarErrorInesperado(Exception ex, string contexto)
        => Error = _navigation.RegistrarErrorInesperado(ex, contexto);

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(Error) or nameof(Ocupado)) OnPropertyChanged(nameof(MostrarVacio));
    }

    /// <summary>Descarta la respuesta del selector nativo si la pantalla o sesión cambian.</summary>
    public async Task SeleccionarArchivoAsync(Func<Task<string?>> seleccionar)
    {
        ArgumentNullException.ThrowIfNull(seleccionar);
        if (!PuedeGestionar || Ocupado) return;
        var sesion = new SesionDeOperacion(_session, TokenVida);
        Error = null;
        Mensaje = null;
        await EjecutarOperacionAsync(async () =>
        {
            var archivo = await seleccionar();
            if (sesion.SigueVigente(Permisos.AdminUsuarios) && archivo is not null)
            {
                ArchivoRecuperar = archivo;
                Mensaje = null;
            }
        }, ex =>
        {
            if (sesion.SigueVigente(Permisos.AdminUsuarios)) InformarErrorInesperado(ex, "Seleccionar archivo de respaldo");
        }, mensaje: "Seleccionando respaldo...");
    }

    [RelayCommand]
    private void Actualizar()
    {
        if (!PuedeGestionar) return;
        try
        {
            var respaldos = _service.Listar();
            Respaldos.Clear();
            foreach (var item in respaldos) Respaldos.Add(item);
            RecuperacionPendiente = _service.HayRecuperacionPendiente;
            Error = null;
        }
        catch (Exception ex)
        {
            InformarErrorInesperado(ex, "Consultar respaldos");
        }
    }

    [RelayCommand]
    private async Task CrearAsync(CancellationToken ct)
    {
        if (!PuedeGestionar || Ocupado) return;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        var sesion = new SesionDeOperacion(_session, linked.Token);
        Error = null;
        Mensaje = null;
        await EjecutarOperacionAsync(async () =>
        {
            var path = await _service.CrearAsync(linked.Token);
            if (!sesion.SigueVigente(Permisos.AdminUsuarios)) return;
            Mensaje = "Respaldo creado y verificado: " + path;
            Actualizar();
        }, ex =>
        {
            if (sesion.SigueVigente(Permisos.AdminUsuarios)) InformarErrorInesperado(ex, "Crear respaldo");
        }, mensaje: "Creando respaldo cifrado...");
    }

    [RelayCommand]
    private void Seleccionar(RespaldoLocal? item)
    {
        if (item is not null && PuedeGestionar && !Ocupado) ArchivoRecuperar = item.Ruta;
    }

    [RelayCommand]
    private void Recuperar()
    {
        if (!PuedeGestionar || Ocupado) return;
        if (string.IsNullOrWhiteSpace(ArchivoRecuperar))
        {
            Error = "Seleccione un archivo de respaldo.";
            return;
        }

        var path = ArchivoRecuperar;
        var vida = TokenVida;
        var sesion = new SesionDeOperacion(_session, vida);
        var used = false;
        _navigation.ShowConfirmation("Recuperar respaldo al reiniciar",
            "Se reemplazará la base actual al volver a abrir SICAFIN, incluidos usuarios y contraseñas del respaldo. Los cambios posteriores a ese respaldo dejarán de estar en la base activa. Se conservará una copia previa. Cierre las demás ventanas de SICAFIN antes de reiniciar.",
            "Preparar recuperación", new AsyncRelayCommand(async ct =>
            {
                if (used || !sesion.SigueVigente(Permisos.AdminUsuarios) || Ocupado) return;
                if (!string.Equals(path, ArchivoRecuperar, StringComparison.Ordinal))
                {
                    Error = "El respaldo seleccionado cambió. Revise el archivo y vuelva a preparar la recuperación.";
                    return;
                }
                used = true;
                _navigation.CloseModal();
                Error = null;
                Mensaje = null;
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, vida);
                await EjecutarOperacionAsync(async () =>
                {
                    await _service.ProgramarRecuperacionAsync(path, linked.Token);
                    if (!sesion.SigueVigente(Permisos.AdminUsuarios) || linked.IsCancellationRequested) return;
                    Actualizar();
                    Mensaje = "Recuperación preparada. Cierre SICAFIN y ábralo de nuevo para aplicarla. Puede cancelarla antes de salir.";
                }, ex =>
                {
                    if (sesion.SigueVigente(Permisos.AdminUsuarios) && !linked.IsCancellationRequested)
                        InformarErrorInesperado(ex, "Preparar recuperación");
                }, mensaje: "Verificando respaldo...");
            }), isDanger: true, details: [("Archivo", path)]);
    }

    [RelayCommand]
    private void CancelarRecuperacion()
    {
        if (!PuedeGestionar || Ocupado) return;
        Error = null;
        Mensaje = null;
        try
        {
            _service.CancelarRecuperacion();
            Actualizar();
            Mensaje = "Recuperación cancelada; se conserva la base actual.";
        }
        catch (Exception ex)
        {
            InformarErrorInesperado(ex, "Cancelar recuperación");
        }
    }
}
