using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Desktop.Controls.Dialogs;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Messages;
using SICAFIN.Desktop.Services;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Productos;

public sealed record OpcionGrupoImpuesto(Guid? Id, string Nombre);

/// <summary>Configuraciones independientes del editor general; cada guardado envía un único comando.</summary>
public sealed partial class ConfiguracionProductoViewModel : ViewModelBase, IDrawerDialog
{

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
    {
        var modal = _navigation.CurrentModalViewModel;
        var vigilarModal = ReferenceEquals(modal, this);
        return SolicitudVigente.EnviarAsync(
            _mediador, solicitud, _sesion,
            () => !vigilarModal || ReferenceEquals(modal, _navigation.CurrentModalViewModel), TokenVida, ct);
    }

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigation;
    private readonly Guid _productoId;
    private Guid? _grupoOriginal;
    private readonly Func<CancellationToken, Task> _alGuardar;
    public bool UseDrawer => true;
    public bool EsCredito { get; }
    public bool EsAhorro => !EsCredito;
    public string Producto { get; }
    public string Titulo => EsCredito ? "Canasta de mora" : "Retención tributaria";
    public string Ayuda => EsCredito
        ? "Seleccione la clasificación de mora del producto. La canasta se asigna una sola vez."
        : "Esta configuración se copia a las cuentas nuevas. Las cuentas existentes conservan su retención y grupo tributario.";
    public ObservableCollection<CanastaMoraDto> Canastas { get; } = [];
    public ObservableCollection<OpcionGrupoImpuesto> Grupos { get; } = [];
    [ObservableProperty] private bool _retieneImpuesto;
    [ObservableProperty] private CanastaMoraDto? _canastaSeleccionada;
    [ObservableProperty] private OpcionGrupoImpuesto? _grupoSeleccionado;
    [ObservableProperty] private CanastaMoraDto? _canastaActual;
    [ObservableProperty] private bool _cargado;
    [ObservableProperty] private string? _errorConfiguracion;
    public bool HayError => !string.IsNullOrWhiteSpace(ErrorConfiguracion);
    public bool TieneCanasta => CanastaActual is not null;
    public bool SinCanastas => Cargado && EsCredito && !TieneCanasta && Canastas.Count == 0;
    public bool PuedeElegirCanasta => Cargado && !TieneCanasta;

    public ConfiguracionProductoViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigation,
        Guid productoId, string producto, bool esCredito, bool retieneImpuesto, Guid? grupoOriginal,
        Func<CancellationToken, Task> alGuardar)
    {
        _mediador = mediador; _sesion = sesion; _navigation = navigation;
        _productoId = productoId; Producto = producto; EsCredito = esCredito;
        _retieneImpuesto = retieneImpuesto; _grupoOriginal = grupoOriginal; _alGuardar = alGuardar;
        IniciarCarga(CargarAsync, navigation.MostrarErrorInesperado);
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(ErrorConfiguracion)) OnPropertyChanged(nameof(HayError));
        if (e.PropertyName == nameof(CanastaActual)) OnPropertyChanged(nameof(TieneCanasta));
        if (e.PropertyName is nameof(Cargado) or nameof(CanastaActual))
        {
            OnPropertyChanged(nameof(PuedeElegirCanasta)); OnPropertyChanged(nameof(SinCanastas));
        }
        if (e.PropertyName is nameof(Cargado) or nameof(CanastaActual) or nameof(CanastaSeleccionada)
            or nameof(GrupoSeleccionado) or nameof(RetieneImpuesto) or nameof(IsBusy))
            GuardarCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private async Task CargarAsync(CancellationToken ct)
    {
        Cargado = false;
        ErrorConfiguracion = null;
        await EjecutarOperacionAsync(async () =>
        {
            if (EsCredito)
            {
                var actual = await EnviarAsync(new ObtenerCanastaProductoCredito(_productoId), ct);
                if (!actual.EsExitoso) { ErrorConfiguracion = MensajesError.Unir(actual.Errores); return; }
                CanastaActual = actual.Valor;
                var opciones = await EnviarAsync(new ListarCanastasMora(), ct);
                if (!opciones.EsExitoso) { ErrorConfiguracion = MensajesError.Unir(opciones.Errores); return; }
                Canastas.Clear(); foreach (var item in opciones.Valor) Canastas.Add(item);
                CanastaSeleccionada = CanastaActual;
            }
            else
            {
                var opciones = await EnviarAsync(new ListarGruposImpuestos(), ct);
                if (!opciones.EsExitoso) { ErrorConfiguracion = MensajesError.Unir(opciones.Errores); return; }
                Grupos.Clear();
                Grupos.Add(new(null, "Usar grupo de renta predeterminado"));
                foreach (var item in opciones.Valor.Where(g => g.Activo || g.Id == _grupoOriginal))
                    Grupos.Add(new(item.Id, item.Activo ? item.Nombre : item.Nombre + " (inactivo)"));
                GrupoSeleccionado = Grupos.FirstOrDefault(g => g.Id == _grupoOriginal);
                if (GrupoSeleccionado is null)
                {
                    ErrorConfiguracion = "No se encontró el grupo actual del producto. Revise el catálogo antes de guardar.";
                    return;
                }
            }
            Cargado = true;
        }, ex => { ErrorConfiguracion = "No se pudo cargar la configuración. Vuelva a intentar."; _navigation.MostrarErrorInesperado(ex); },
            mensaje: "Consultando configuración del producto...");
    }

    private bool PuedeGuardar() => !IsBusy && Cargado && _sesion.Tiene(Permisos.CatalogosGestionar)
        && (EsCredito ? !TieneCanasta && CanastaSeleccionada is not null : !RetieneImpuesto || GrupoSeleccionado is not null);

    [RelayCommand(CanExecute = nameof(PuedeGuardar))]
    private async Task GuardarAsync(CancellationToken ct)
    {
        if (!PuedeGuardar()) return;
        ErrorConfiguracion = null;
        bool guardado = false;
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = EsCredito
                ? await EnviarAsync(new MapearProductoCanasta(_productoId, CanastaSeleccionada!.Id, _sesion.UsuarioId), ct)
                : await EnviarAsync(new ActualizarRetencionProductoAhorro(_productoId, RetieneImpuesto,
                    RetieneImpuesto ? GrupoSeleccionado?.Id : null, _sesion.UsuarioId), ct);
            if (!resultado.EsExitoso)
            {
                ErrorConfiguracion = MensajesError.Unir(resultado.Errores);
                return;
            }
            // La escritura terminó: impedir reenviarla si la recarga posterior falla.
            guardado = true;
            if (EsAhorro) _grupoOriginal = RetieneImpuesto ? GrupoSeleccionado?.Id : null;
            Cargado = false;
            if (EsCredito) CanastaActual = CanastaSeleccionada;
            await _alGuardar(ct);
            _navigation.CloseModal();
            _navigation.MostrarExito("Configuración del producto guardada.");
        }, ex => { ErrorConfiguracion = guardado
                ? "La configuración se guardó, pero no se pudo actualizar el catálogo. Actualice para comprobar el resultado."
                : "No se pudo completar la operación. Actualice la configuración antes de reintentar.";
            Cargado = false; _navigation.MostrarErrorInesperado(ex); }, mensaje: "Guardando configuración...");
    }

    [RelayCommand]
    private void Cerrar() => _navigation.CloseModal();
}
