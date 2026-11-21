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
    [ObservableProperty] private bool _revisandoRecuperacion;
    [ObservableProperty] private string _claveRecuperacion = string.Empty;
    private string? _archivoRevisado;
    private SesionDeOperacion? _sesionRevision;
    private bool _suscrito;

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
        AlActivar();
        Actualizar();
        if (PuedeGestionar)
        {
            try { Mensaje = _service.UltimoResultado; }
            catch (Exception ex) { InformarErrorInesperado(ex, "Consultar recuperación anterior"); }
        }
    }

    protected override void AlActivar()
    {
        if (_suscrito) return;
        _session.PropertyChanged += AlCambiarSesion;
        _suscrito = true;
    }

    protected override void AlDesactivar()
    {
        LimpiarRevision();
        if (!_suscrito) return;
        _session.PropertyChanged -= AlCambiarSesion;
        _suscrito = false;
    }

    private void AlCambiarSesion(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SesionActual.Version)) LimpiarRevision();
    }

    private void LimpiarRevision()
    {
        ClaveRecuperacion = string.Empty;
        RevisandoRecuperacion = false;
        _archivoRevisado = null;
        _sesionRevision = null;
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
        Error = null;
        if (RecuperacionPendiente)
        {
            Error = "Ya hay una recuperación pendiente. Cancélela antes de preparar otra.";
            return;
        }
        if (string.IsNullOrWhiteSpace(ArchivoRecuperar))
        {
            Error = "Seleccione un archivo de respaldo.";
            return;
        }
        _archivoRevisado = ArchivoRecuperar;
        _sesionRevision = new SesionDeOperacion(_session, TokenVida);
        ClaveRecuperacion = string.Empty;
        RevisandoRecuperacion = true;
    }

    [RelayCommand]
    private void CancelarRevision()
    {
        if (Ocupado) return;
        LimpiarRevision();
        Error = null;
    }

    [RelayCommand]
    private async Task ConfirmarRecuperacionAsync(CancellationToken ct)
    {
        if (Ocupado || !RevisandoRecuperacion || _sesionRevision is not { } sesion ||
            !sesion.SigueVigente(Permisos.AdminUsuarios)) { LimpiarRevision(); return; }
        if (!string.Equals(_archivoRevisado, ArchivoRecuperar, StringComparison.Ordinal))
        {
            LimpiarRevision();
            Error = "El respaldo seleccionado cambió. Revise el archivo y vuelva a preparar la recuperación.";
            return;
        }
        if (RecuperacionPendiente)
        {
            LimpiarRevision();
            Error = "Ya hay una recuperación pendiente. Cancélela antes de preparar otra.";
            return;
        }
        if (string.IsNullOrWhiteSpace(ClaveRecuperacion))
        {
            ClaveRecuperacion = string.Empty;
            Error = "Ingrese su contraseña actual.";
            return;
        }
        var path = _archivoRevisado!;
        var clave = ClaveRecuperacion;
        ClaveRecuperacion = string.Empty;
        Error = null;
        Mensaje = null;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        await EjecutarOperacionAsync(async () =>
        {
            await _service.ProgramarRecuperacionAsync(path, clave, linked.Token);
            if (!sesion.SigueVigente(Permisos.AdminUsuarios)) return;
            LimpiarRevision();
            Actualizar();
            Mensaje = "Recuperación preparada. Reinicie SICAFIN dentro de 15 minutos para aplicarla. Puede cancelarla antes de salir.";
        }, ex =>
        {
            if (!sesion.SigueVigente(Permisos.AdminUsuarios)) return;
            if (ex is UnauthorizedAccessException) Error = "No se pudo verificar su identidad. Compruebe su contraseña e inténtelo de nuevo.";
            else if (ex is InvalidOperationException)
            {
                LimpiarRevision();
                Actualizar();
                Error = "No se pudo preparar la recuperación. Verifique la versión del respaldo, los turnos de caja y las solicitudes pendientes.";
            }
            else InformarErrorInesperado(ex, "Preparar recuperación");
        }, mensaje: "Verificando respaldo y credenciales...");
    }

    [RelayCommand]
    private async Task CancelarRecuperacionAsync(CancellationToken ct)
    {
        if (!PuedeGestionar || Ocupado) return;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        var sesion = new SesionDeOperacion(_session, linked.Token);
        Error = null;
        Mensaje = null;
        await EjecutarOperacionAsync(async () =>
        {
            await _service.CancelarRecuperacionAsync(linked.Token);
            if (!sesion.SigueVigente(Permisos.AdminUsuarios)) return;
            Actualizar();
            Mensaje = "Recuperación cancelada; se conserva la base actual.";
        }, ex =>
        {
            if (sesion.SigueVigente(Permisos.AdminUsuarios)) InformarErrorInesperado(ex, "Cancelar recuperación");
        }, mensaje: "Cancelando recuperación...");
    }
}
