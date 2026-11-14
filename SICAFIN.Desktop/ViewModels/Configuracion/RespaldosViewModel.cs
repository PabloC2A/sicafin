using System;
using System.Collections.ObjectModel;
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
    public RespaldosViewModel(GestorRespaldosLocales service, SesionActual session, NavigationStore navigation)
    {
        _service = service; _session = session; _navigation = navigation;
        Actualizar(); Mensaje = _service.UltimoResultado;
    }
    [RelayCommand]
    private void Actualizar()
    {
        if (!PuedeGestionar) return;
        Respaldos.Clear(); foreach (var item in _service.Listar()) Respaldos.Add(item);
        RecuperacionPendiente = _service.HayRecuperacionPendiente;
    }
    [RelayCommand]
    private async Task CrearAsync(CancellationToken ct)
    {
        if (!PuedeGestionar || Ocupado) return;
        Error = null;
        await EjecutarOperacionAsync(async () => { var path = await _service.CrearAsync(ct); Mensaje = "Respaldo creado y verificado: " + path; Actualizar(); },
            ex => Error = "No se pudo crear el respaldo: " + ex.Message, mensaje: "Creando respaldo cifrado...");
    }
    [RelayCommand]
    private void Seleccionar(RespaldoLocal? item) { if (item is not null && !Ocupado) ArchivoRecuperar = item.Ruta; }
    [RelayCommand]
    private void Recuperar()
    {
        if (!PuedeGestionar || Ocupado) return;
        if (string.IsNullOrWhiteSpace(ArchivoRecuperar)) { Error = "Seleccione un archivo de respaldo."; return; }
        var path = ArchivoRecuperar; var actor = _session.Id; var used = false;
        _navigation.ShowConfirmation("Recuperar respaldo al reiniciar",
            "Se reemplazará la base actual al volver a abrir SICAFIN, incluidos usuarios y contraseñas del respaldo. Los cambios posteriores a ese respaldo dejarán de estar en la base activa. Se conservará una copia previa. Cierre las demás ventanas de SICAFIN antes de reiniciar.",
            "Preparar recuperación", new AsyncRelayCommand(async ct =>
            {
                if (used || actor != _session.Id || !PuedeGestionar || Ocupado) return;
                used = true; _navigation.CloseModal(); Error = null;
                await EjecutarOperacionAsync(async () => { await _service.ProgramarRecuperacionAsync(path, ct); Actualizar(); Mensaje = "Recuperación preparada. Cierre SICAFIN y ábralo de nuevo para aplicarla. Puede cancelarla antes de salir."; },
                    ex => Error = "No se pudo preparar la recuperación: " + ex.Message, mensaje: "Verificando respaldo...");
            }), isDanger: true);
    }
    [RelayCommand]
    private void CancelarRecuperacion()
    {
        if (!PuedeGestionar || Ocupado) return;
        _service.CancelarRecuperacion(); Actualizar(); Mensaje = "Recuperación cancelada; se conserva la base actual.";
    }
}
