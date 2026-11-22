using System.Collections.ObjectModel;
using MediatR;
using SICAFIN.Desktop.Presentation.Lifecycle;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Notificaciones;
using SICAFIN.Desktop.Navigation.Routes;

namespace SICAFIN.Desktop.Shell;

/// <summary>
/// Buzón de avisos (mora y sistema) de la topbar: carga los pendientes de la
/// las sucursales al iniciar el shell y permite marcarlos como leídos.
/// </summary>
public sealed partial class MainShellViewModel
{
    private Task<T> EnviarSesionAsync<T>(IRequest<T> solicitud, CancellationToken ct)
        => SolicitudVigente.EnviarAsync(_mediator, solicitud, _sesion, () => !_disposed, ct, ct);

    internal Task<SICAFIN.Domain.Common.Resultado<HistorialNotificacionesDto>> ConsultarHistorialAsync(
        ListarHistorialNotificaciones consulta, CancellationToken ct) => EnviarSesionAsync(consulta, ct);

    public ObservableCollection<SICAFIN.Application.Notificaciones.NotificacionDto> Notificaciones { get; } = new();

    [ObservableProperty]
    private int _cantidadNoLeidas;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NotificacionesOcupadas))]
    private bool _cargandoNotificaciones;

    [ObservableProperty]
    private string _errorNotificaciones = string.Empty;

    [ObservableProperty]
    private bool _notificacionesAbiertas;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NotificacionesOcupadas))]
    private bool _abriendoNotificacion;

    public bool NotificacionesOcupadas => CargandoNotificaciones || AbriendoNotificacion || MarcandoNotificaciones;

    [RelayCommand]
    private void AbrirCentroNotificaciones() => MostrarCentroNotificaciones(null);

    [RelayCommand]
    private void VerDetalleNotificacion(NotificacionDto? aviso) => MostrarCentroNotificaciones(aviso?.Id);

    private void MostrarCentroNotificaciones(Guid? id)
    {
        if (_disposed || SesionBloqueada || IsModalOpen || !PuedeNavegarA(Rutas.CentroNotificaciones)) return;
        NotificacionesAbiertas = false;
        CerrarAvisoNuevo();
        if (CurrentViewModel is ViewModels.Notificaciones.CentroNotificacionesViewModel centro)
        {
            if (id.HasValue) centro.Mostrar(id.Value);
            return;
        }

        if (_navigator.NavegarA(Rutas.CentroNotificaciones, id, out var modulo))
            ModuloActual = modulo;
    }

    [RelayCommand]
    private async Task AbrirNotificacionAsync(SICAFIN.Application.Notificaciones.NotificacionDto aviso, CancellationToken ct)
    {
        if (aviso is null || AbriendoNotificacion || _disposed) return;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _vidaSesion.Token);
        var sesion = new SesionDeOperacion(_sesion, linked.Token);
        AbriendoNotificacion = true;
        ErrorNotificaciones = string.Empty;
        try
        {
            var resolver = new Services.ResolvedorDestinoNotificacion(_mediator, _sesion.Tiene, _sesion);
            var resultado = await resolver.ResolverAsync(aviso, linked.Token);
            if (!resultado.EsExitoso)
            {
                ErrorNotificaciones = resultado.Errores[0].Mensaje;
                return;
            }
            linked.Token.ThrowIfCancellationRequested();
            if (!sesion.SigueAutenticada()) return;
            var destino = resultado.Valor;
            if (!_navigator.NavegarA(destino.Ruta, destino.Parametro, out var modulo)) return;
            ModuloActual = modulo;
            NotificacionesAbiertas = false;
            var pantalla = CurrentViewModel;
            if (pantalla is SICAFIN.Desktop.Presentation.Lifecycle.ViewModelBase vm) await vm.CargaActual.WaitAsync(linked.Token);
            linked.Token.ThrowIfCancellationRequested();
            if (!sesion.SigueAutenticada() || !ReferenceEquals(CurrentViewModel, pantalla)) return;
            var cargada = (pantalla, destino.Parametro) switch
            {
                (ViewModels.Creditos.CreditoFichaViewModel ficha, ViewModels.Creditos.CreditoParams p) => ficha.Credito?.Id == p.CreditoId,
                (ViewModels.Creditos.CreditoAprobacionViewModel aprobacion, ViewModels.Creditos.CreditoParams p) => aprobacion.Credito?.Id == p.CreditoId,
                (ViewModels.Creditos.CreditoCarteraViewModel cartera, ViewModels.Creditos.CreditoParams p) => cartera.Credito?.Id == p.CreditoId && (!p.SolicitudId.HasValue || cartera.Reestructura.Solicitudes.Any(s => s.Id == p.SolicitudId)),
                (ViewModels.Ventanilla.CajaHistorialViewModel historial, ViewModels.Ventanilla.TurnoCajaParams p) => historial.TurnoSeleccionado?.Id == p.TurnoId,
                _ => false
            };
            if (cargada)
            {
                if (!aviso.Leida) await MarcarUnaLeidaAsync(aviso, linked.Token);
            }
            else navigationStore.MostrarAdvertencia("No se pudo abrir la operación vinculada.");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (!sesion.SigueAutenticada()) return;
            navigationStore.RegistrarErrorInesperado(ex, "Abrir operación desde notificación");
            if (!_disposed) ErrorNotificaciones = "No se pudo abrir la operación. Intente de nuevo.";
        }
        finally { AbriendoNotificacion = false; }
    }

    [RelayCommand]
    private async Task ActualizarNotificacionesAsync(CancellationToken ct)
    {
        if (_disposed || AbriendoNotificacion || MarcandoNotificaciones) return;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _vidaSesion.Token);
        await CargarNotificacionesAsync(linked.Token);
    }

    [RelayCommand]
    private void CerrarNotificacion()
    {
        navigationStore.LimpiarNotificacion();
    }

    private readonly System.Collections.Generic.HashSet<System.Guid> _avisosMarcando = [];
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NotificacionesOcupadas))]
    private bool _marcandoNotificaciones;

    [RelayCommand]
    private async Task MarcarUnaLeidaAsync(SICAFIN.Application.Notificaciones.NotificacionDto aviso, CancellationToken ct)
        => await MarcarLeidaAsync(aviso, ct);

    private async Task<bool> MarcarLeidaAsync(SICAFIN.Application.Notificaciones.NotificacionDto aviso, CancellationToken ct)
    {
        if (aviso is null || _disposed || _avisosLeidosSesion.Contains(aviso.Id) || !_avisosMarcando.Add(aviso.Id)) return false;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _vidaSesion.Token);
        var sesion = new SesionDeOperacion(_sesion, linked.Token);
        MarcandoNotificaciones = true;
        try
        {
            var resultado = await EnviarSesionAsync(new SICAFIN.Application.Notificaciones.MarcarNotificacionLeida(aviso.Id, sesion.UsuarioId), linked.Token);
            if (!resultado.EsExitoso)
            {
                navigationStore.MostrarAdvertencia("No se pudo marcar el aviso como leído. Intente de nuevo.");
                return false;
            }
            _avisosLeidosSesion.Add(aviso.Id);
            AvisosNuevos = AvisosNuevos.Where(n => n.Id != aviso.Id).ToArray();
            var actual = Notificaciones.FirstOrDefault(n => n.Id == aviso.Id);
            if (actual is not null) Notificaciones.Remove(actual);
            CantidadNoLeidas = Notificaciones.Count;
            OnPropertyChanged(nameof(Notificaciones));
            return true;
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex)
        {
            if (sesion.SigueAutenticada())
            {
                navigationStore.RegistrarErrorInesperado(ex, "Buzón de notificaciones (marcar leída)");
                navigationStore.MostrarAdvertencia("No se pudo marcar el aviso como leído. Intente de nuevo.");
            }
            return false;
        }
        finally
        {
            _avisosMarcando.Remove(aviso.Id);
            MarcandoNotificaciones = _avisosMarcando.Count > 0;
        }
    }

    [RelayCommand]
    private async Task MarcarTodasLeidasAsync(CancellationToken ct)
    {
        if (_disposed || MarcandoNotificaciones) return;
        foreach (var aviso in Notificaciones.ToArray())
            if (!await MarcarLeidaAsync(aviso, ct)) return;
    }

    /// <summary>
    /// Buzón de avisos (mora y sistema): carga los pendientes de todas las sucursales al iniciar el shell. Sin pendientes, la campanita queda vacía.
    /// Nunca lanza: los fallos se registran y la cancelación (fin de sesión) se ignora.
    /// </summary>
    private async Task CargarNotificacionesAsync(CancellationToken ct)
    {
        if (_disposed || !_sesion.Autenticado || Interlocked.CompareExchange(ref _consultaAvisosEnCurso, 1, 0) != 0) return;
        var sesion = new SesionDeOperacion(_sesion, ct);
        CargandoNotificaciones = true;
        ErrorNotificaciones = string.Empty;
        try
        {
            var sucs = await EnviarSesionAsync(new SICAFIN.Application.Clientes.Consultas.ListarSucursales(), ct);
            if (!sesion.SigueAutenticada()) return;
            if (!sucs.EsExitoso || sucs.Valor.Count == 0)
            {
                ErrorNotificaciones = "No se pudieron consultar las sucursales de los avisos. Intente actualizar.";
                return;
            }
            var recibidos = new System.Collections.Generic.List<SICAFIN.Application.Notificaciones.NotificacionDto>();
            foreach (var sucursal in sucs.Valor)
            {
                if (!sesion.SigueAutenticada()) return;
                var pendientes = await EnviarSesionAsync(new SICAFIN.Application.Notificaciones.ListarPendientes(sucursal.Id), ct);
                if (!sesion.SigueAutenticada()) return;
                if (!pendientes.EsExitoso)
                {
                    ErrorNotificaciones = $"No se pudieron consultar los avisos de {sucursal.Nombre}. La bandeja conserva la consulta anterior; intente actualizar.";
                    return;
                }
                recibidos.AddRange(pendientes.Valor.Select(n => n with { SucursalId = sucursal.Id, SucursalNombre = sucursal.Nombre }));
            }
            if (_disposed || !sesion.SigueAutenticada()) return;
            var lista = recibidos.Where(n => !_avisosLeidosSesion.Contains(n.Id)).DistinctBy(n => n.Id)
                .OrderByDescending(n => n.Fecha).ThenBy(n => n.Id).ToArray();
            var nuevos = _buzonInicializado ? lista.Where(n => !_avisosConocidos.Contains(n.Id)).ToArray() : [];
            foreach (var aviso in lista) _avisosConocidos.Add(aviso.Id);
            _buzonInicializado = true;
            // Una consulta sin cambios no reconstruye la lista ni mueve su scroll.
            if (!Notificaciones.SequenceEqual(lista))
            {
                Notificaciones.Clear();
                foreach (var n in lista) Notificaciones.Add(n);
                OnPropertyChanged(nameof(Notificaciones));
            }
            CantidadNoLeidas = Notificaciones.Count;
            AvisosNuevos = AvisosNuevos.Where(n => lista.Any(p => p.Id == n.Id)).ToArray();
            MostrarNuevosAvisos(nuevos);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            // Avisos best-effort: se registra el fallo sin interrumpir al operador.
            navigationStore.RegistrarErrorInesperado(ex, "Buzón de notificaciones (carga)");
            if (!_disposed && sesion.SigueAutenticada()) ErrorNotificaciones = "No se pudieron consultar los avisos. Intente actualizar.";
        }
        finally { CargandoNotificaciones = false; Interlocked.Exchange(ref _consultaAvisosEnCurso, 0); }
    }
}
