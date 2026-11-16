using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Controls.Dialogs;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Productos;

public enum TipoProductoContable { Ahorro, Credito, Aporte }

public sealed record RolContableOpcion(
    string Codigo, string Nombre, string ClaseCuenta, bool AdmiteCanal, bool Requerido);

public sealed record MapeoRolFila(
    Guid Id, string Rol, string NombreRol, string CuentaCodigo, string Canal, Guid? MedioPagoId, bool Requerido);

public sealed record EstadoRolFila(string Nombre, string ClaseCuenta, string Estado, string Kind);

/// <summary>Un rol con su selector de cuenta (estilo Mifos: un campo por rol).</summary>
public sealed partial class RolCuentaFila : ObservableObject
{
    public RolCuentaFila(RolContableOpcion rol, IReadOnlyList<CuentaDto> compatibles, MapeoRolFila? mapeo)
    {
        Rol = rol;
        Compatibles = compatibles;
        MapeoId = mapeo?.Id;
        CuentaGuardada = mapeo?.CuentaCodigo;
        _cuenta = compatibles.FirstOrDefault(c => c.Codigo == mapeo?.CuentaCodigo);
    }

    public RolContableOpcion Rol { get; }
    public IReadOnlyList<CuentaDto> Compatibles { get; }
    public Guid? MapeoId { get; }
    public string? CuentaGuardada { get; }
    public string Etiqueta => Rol.Nombre.Length == 0 ? "" : char.ToUpperInvariant(Rol.Nombre[0]) + Rol.Nombre[1..];
    public bool Configurada => CuentaGuardada is not null;
    public bool Pendiente => CuentaGuardada is null && Rol.Requerido;
    public string Ayuda => Rol.Requerido ? $"Obligatorio · Cuenta de {Rol.ClaseCuenta.ToLowerInvariant()}" : $"Opcional · Cuenta de {Rol.ClaseCuenta.ToLowerInvariant()}";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Modificada))]
    private CuentaDto? _cuenta;

    public bool Modificada => Cuenta is not null && Cuenta.Codigo != CuentaGuardada;
}

public sealed record GrupoClaseCuenta(string Titulo, IReadOnlyList<RolCuentaFila> Filas);

/// <summary>Editor contable común para productos de ahorro, crédito y aporte.</summary>
public sealed partial class RolesProductoViewModel : ViewModelBase, IDrawerDialog
{

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
    {
        var modal = _navigationStore.CurrentModalViewModel;
        var vigilarModal = ReferenceEquals(modal, this);
        return SolicitudVigente.EnviarAsync(
            _mediador, solicitud, _sesion,
            () => !vigilarModal || ReferenceEquals(modal, _navigationStore.CurrentModalViewModel), TokenVida, ct);
    }

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly Func<CancellationToken, Task> _alCambiar;
    private readonly TipoProductoContable _tipo;
    private readonly Guid _productoId;

    public bool UseDrawer => true;
    public string Titulo => $"Cuentas contables · {NombreProducto}";
    public string Subtitulo => $"Producto de {_tipo.ToString().ToLowerInvariant()}. Las modificaciones solo afectan operaciones futuras.";
    public string NombreProducto { get; }
    public string EstadoProducto { get; private set; }
    public bool EstaActivo => EstadoProducto == "Activo";

    public ObservableCollection<RolContableOpcion> Roles { get; } = [];
    public ObservableCollection<CuentaDto> Cuentas { get; } = [];
    public ObservableCollection<CuentaDto> CuentasCompatibles { get; } = [];
    public ObservableCollection<MedioPagoDto> MediosPago { get; } = [];
    public ObservableCollection<MapeoRolFila> Mapeos { get; } = [];
    public ObservableCollection<EstadoRolFila> EstadoRoles { get; } = [];
    public ObservableCollection<GrupoClaseCuenta> Grupos { get; } = [];
    public ObservableCollection<MapeoRolFila> MapeosPorCanal { get; } = [];
    public bool HayMapeosPorCanal => MapeosPorCanal.Count != 0;
    public bool HayRolesConCanal => Roles.Any(r => r.AdmiteCanal);

    [ObservableProperty] private RolContableOpcion? _rolSeleccionado;
    [ObservableProperty] private CuentaDto? _cuentaSeleccionada;
    [ObservableProperty] private MedioPagoDto? _medioPagoSeleccionado;

    public bool AdmiteCanal => RolSeleccionado?.AdmiteCanal == true;
    public bool HayMapeos => Mapeos.Count != 0;
    private bool _mapeosCargados;
    public bool MapeosCargados => _mapeosCargados;
    public bool PuedeConfigurarCuentas => _mapeosCargados && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.ContabilidadRegistrar);
    public bool PuedeGestionarProducto => _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.CatalogosGestionar);
    public bool PuedeHabilitar => _mapeosCargados && PuedeGestionarProducto && !EstaActivo && Roles.Where(r => r.Requerido)
        .All(r => Mapeos.Any(m => m.Rol == r.Codigo && m.MedioPagoId is null));
    public string ResumenConfiguracion => $"{Roles.Count(r => r.Requerido && Mapeos.Any(m => m.Rol == r.Codigo && m.MedioPagoId is null))}/{Roles.Count(r => r.Requerido)} roles obligatorios configurados";
    public double ProgresoConfiguracion
    {
        get
        {
            int requeridos = Roles.Count(r => r.Requerido);
            if (requeridos == 0) return 100;
            int listos = Roles.Count(r => r.Requerido && Mapeos.Any(m => m.Rol == r.Codigo && m.MedioPagoId is null));
            return 100.0 * listos / requeridos;
        }
    }

    public RolesProductoViewModel(
        IMediator mediador, SesionActual sesion, NavigationStore navigationStore,
        TipoProductoContable tipo, Guid productoId, string nombreProducto, string estadoProducto,
        bool permiteSobregiro, bool sigueInactividad, Func<CancellationToken, Task> alCambiar)
    {
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _tipo = tipo;
        _productoId = productoId;
        _alCambiar = alCambiar;
        NombreProducto = nombreProducto;
        EstadoProducto = estadoProducto;
        CrearOpcionesRoles(permiteSobregiro, sigueInactividad);
        IniciarCarga(CargarAsync, ex => navigationStore.MostrarErrorInesperado(ex, "Error al cargar la configuración contable"));
    }

    partial void OnRolSeleccionadoChanged(RolContableOpcion? value)
    {
        MedioPagoSeleccionado = null;
        CuentaSeleccionada = null;
        CuentasCompatibles.Clear();
        if (value is not null)
            foreach (var cuenta in Cuentas.Where(c => c.Activa && c.Posteable && c.Tipo == value.ClaseCuenta))
                CuentasCompatibles.Add(cuenta);
        OnPropertyChanged(nameof(AdmiteCanal));
        GuardarMapeoCommand.NotifyCanExecuteChanged();
    }

    partial void OnCuentaSeleccionadaChanged(CuentaDto? value) => GuardarMapeoCommand.NotifyCanExecuteChanged();

    private bool PuedeGuardarMapeo() => PuedeConfigurarCuentas
        && RolSeleccionado is not null
        && CuentaSeleccionada is not null
        && MedioPagoSeleccionado is not null;

    partial void OnMedioPagoSeleccionadoChanged(MedioPagoDto? value) => GuardarMapeoCommand.NotifyCanExecuteChanged();

    [RelayCommand]
    private void EditarMapeo(MapeoRolFila fila)
    {
        RolSeleccionado = Roles.FirstOrDefault(r => r.Codigo == fila.Rol);
        MedioPagoSeleccionado = MediosPago.FirstOrDefault(m => m.Id == fila.MedioPagoId);
        CuentaSeleccionada = CuentasCompatibles.FirstOrDefault(c => c.Codigo == fila.CuentaCodigo);
    }

    [RelayCommand(CanExecute = nameof(PuedeGuardarMapeo))]
    private async Task GuardarMapeoAsync(CancellationToken ct)
    {
        if (RolSeleccionado is null || CuentaSeleccionada is null) return;
        Guid? medioId = AdmiteCanal ? MedioPagoSeleccionado?.Id : null;
        MapeoRolFila? existente = Mapeos.FirstOrDefault(m => m.Rol == RolSeleccionado.Codigo && m.MedioPagoId == medioId);

        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await EnviarMapeoAsync(existente?.Id, RolSeleccionado.Codigo, CuentaSeleccionada.Codigo, medioId, ct);
            if (!resultado.EsExitoso)
            {
                _navigationStore.MostrarErrores(resultado.Errores);
                return;
            }

            if (!await CargarMapeosAsync(ct))
            {
                _navigationStore.MostrarError("La cuenta se guardó, pero no se pudo actualizar la configuración. Cierre y vuelva a abrir esta pantalla.");
                return;
            }
            await _alCambiar(ct);
            _navigationStore.MostrarExito(existente is null ? "Cuenta contable asignada." : "Cuenta contable actualizada.");
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Guardando cuenta contable...");
    }

    [RelayCommand(CanExecute = nameof(PuedeHabilitar))]
    private async Task HabilitarAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = _tipo switch
            {
                TipoProductoContable.Ahorro => await EnviarAsync(new HabilitarProductoAhorro(_productoId, _sesion.UsuarioId), ct),
                TipoProductoContable.Credito => await EnviarAsync(new HabilitarProductoCredito(_productoId, _sesion.UsuarioId), ct),
                _ => await EnviarAsync(new HabilitarProductoAporte(_productoId, _sesion.UsuarioId), ct),
            };
            if (!resultado.EsExitoso)
            {
                _navigationStore.MostrarErrores(resultado.Errores);
                return;
            }

            EstadoProducto = "Activo";
            OnPropertyChanged(nameof(EstaActivo));
            OnPropertyChanged(nameof(PuedeHabilitar));
            HabilitarCommand.NotifyCanExecuteChanged();
            _navigationStore.MostrarExito($"{NombreProducto} quedó habilitado para operar.");
            await _alCambiar(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Habilitando producto...");
    }

    private bool PuedeGuardarTodo() => PuedeConfigurarCuentas;

    [RelayCommand(CanExecute = nameof(PuedeGuardarTodo))]
    private async Task GuardarTodoAsync(CancellationToken ct)
    {
        var pendientes = Grupos.SelectMany(g => g.Filas).Where(f => f.Modificada).ToList();
        if (pendientes.Count == 0)
        {
            _navigationStore.MostrarExito("No hay cambios por guardar.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var cuentas = pendientes.Select(f => new CuentaRolContable(f.Rol.Codigo, f.Cuenta!.Codigo)).ToArray();
            var resultado = await EnviarAsync(
                new GuardarMapeosContablesProducto(_productoId, _tipo.ToString(), cuentas, _sesion.UsuarioId), ct);
            if (!resultado.EsExitoso)
            {
                _navigationStore.MostrarErrores(resultado.Errores);
                return;
            }

            if (!await CargarMapeosAsync(ct))
            {
                _navigationStore.MostrarError("Las cuentas se guardaron, pero no se pudo actualizar la configuración. Cierre y vuelva a abrir esta pantalla.");
                return;
            }
            await _alCambiar(ct);
            _navigationStore.MostrarExito(pendientes.Count == 1
                ? "Cuenta contable guardada."
                : $"{pendientes.Count} cuentas contables guardadas.");
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Guardando cuentas contables...");
    }

    [RelayCommand]
    private void Cerrar() => _navigationStore.CloseModal();

    private static readonly (string Clase, string Titulo)[] OrdenClases =
    [
        ("Activo", "Activos"),
        ("Pasivo", "Pasivos"),
        ("Patrimonio", "Patrimonio"),
        ("Ingreso", "Ingresos"),
        ("Gasto", "Gastos"),
    ];

    private void ConstruirGrupos()
    {
        Grupos.Clear();
        var clases = Roles.Select(r => r.ClaseCuenta).Distinct().ToList();
        var orden = OrdenClases.Where(o => clases.Contains(o.Clase))
            .Concat(clases.Where(c => OrdenClases.All(o => o.Clase != c)).Select(c => (c, c)));
        foreach (var (clase, titulo) in orden)
        {
            var compatibles = Cuentas.Where(c => c.Activa && c.Posteable && c.Tipo == clase).ToList();
            var filas = Roles.Where(r => r.ClaseCuenta == clase)
                .Select(r => new RolCuentaFila(r, compatibles,
                    Mapeos.FirstOrDefault(m => m.Rol == r.Codigo && m.MedioPagoId is null)))
                .ToList();
            Grupos.Add(new GrupoClaseCuenta(titulo, filas));
        }

        MapeosPorCanal.Clear();
        foreach (var m in Mapeos.Where(m => m.MedioPagoId is not null)) MapeosPorCanal.Add(m);
        OnPropertyChanged(nameof(HayMapeosPorCanal));
        OnPropertyChanged(nameof(HayRolesConCanal));
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var cuentas = await EnviarAsync(new ListarPlanCuentas(false), ct);
            if (!cuentas.EsExitoso) { _navigationStore.MostrarErrores(cuentas.Errores); return; }
            Cuentas.Clear();
            foreach (var cuenta in cuentas.Valor) Cuentas.Add(cuenta);

            var medios = await EnviarAsync(new ListarMediosPago(SoloActivos: true), ct);
            if (!medios.EsExitoso) { _navigationStore.MostrarErrores(medios.Errores); return; }
            MediosPago.Clear();
            foreach (var medio in medios.Valor) MediosPago.Add(medio);
            await CargarMapeosAsync(ct);
            RolSeleccionado = Roles.FirstOrDefault(r => r.AdmiteCanal);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Cargando roles y cuentas...");
    }

    private async Task<bool> CargarMapeosAsync(CancellationToken ct)
    {
        _mapeosCargados = false;
        Mapeos.Clear();
        NotificarResumen();
        NotificarPermisosEdicion();
        if (_tipo == TipoProductoContable.Ahorro)
        {
            var r = await EnviarAsync(new ListarMapeosRolProducto(_productoId), ct);
            if (!r.EsExitoso) { _navigationStore.MostrarErrores(r.Errores); return false; }
            foreach (var m in r.Valor) AgregarFila(m.Id, m.Rol, m.MedioPagoId, m.CuentaCodigo);
        }
        else if (_tipo == TipoProductoContable.Credito)
        {
            var r = await EnviarAsync(new ListarMapeosRolCredito(_productoId), ct);
            if (!r.EsExitoso) { _navigationStore.MostrarErrores(r.Errores); return false; }
            foreach (var m in r.Valor) AgregarFila(m.Id, m.Rol, m.MedioPagoId, m.CuentaCodigo);
        }
        else
        {
            var r = await EnviarAsync(new ListarMapeosRolAporte(_productoId), ct);
            if (!r.EsExitoso) { _navigationStore.MostrarErrores(r.Errores); return false; }
            foreach (var m in r.Valor) AgregarFila(m.Id, m.Rol, m.MedioPagoId, m.CuentaCodigo);
        }
        _mapeosCargados = true;
        NotificarResumen();
        NotificarPermisosEdicion();
        return true;
    }

    private void NotificarPermisosEdicion()
    {
        OnPropertyChanged(nameof(MapeosCargados));
        OnPropertyChanged(nameof(PuedeConfigurarCuentas));
        GuardarMapeoCommand.NotifyCanExecuteChanged();
        GuardarTodoCommand.NotifyCanExecuteChanged();
    }

    private void AgregarFila(Guid id, string rol, Guid? medioId, string cuenta)
    {
        RolContableOpcion? opcion = Roles.FirstOrDefault(r => r.Codigo == rol);
        string canal = medioId is null ? "Por defecto" : MediosPago.FirstOrDefault(m => m.Id == medioId)?.Nombre ?? "Canal no disponible";
        Mapeos.Add(new(id, rol, opcion?.Nombre ?? rol, cuenta, canal, medioId, opcion?.Requerido == true));
    }

    private void NotificarResumen()
    {
        ConstruirGrupos();
        EstadoRoles.Clear();
        foreach (var rol in Roles.Where(r => r.Requerido))
        {
            bool configurado = Mapeos.Any(m => m.Rol == rol.Codigo && m.MedioPagoId is null);
            EstadoRoles.Add(new(rol.Nombre, rol.ClaseCuenta, configurado ? "Configurado" : "Falta cuenta", configurado ? "success" : "warning"));
        }
        OnPropertyChanged(nameof(HayMapeos));
        OnPropertyChanged(nameof(ResumenConfiguracion));
        OnPropertyChanged(nameof(ProgresoConfiguracion));
        OnPropertyChanged(nameof(PuedeHabilitar));
        HabilitarCommand.NotifyCanExecuteChanged();
    }

    private async Task<SICAFIN.Domain.Common.Resultado<Guid>> EnviarMapeoAsync(
        Guid? existenteId, string rol, string cuenta, Guid? medioId, CancellationToken ct)
    {
        if (_tipo == TipoProductoContable.Ahorro)
            return existenteId is { } id
                ? await EnviarAsync(new ActualizarMapeoRolProducto(id, cuenta, _sesion.UsuarioId), ct)
                : await EnviarAsync(new CrearMapeoRolProducto(_productoId, Enum.Parse<RolContableAhorro>(rol), cuenta, medioId, _sesion.UsuarioId), ct);
        if (_tipo == TipoProductoContable.Credito)
            return existenteId is { } id
                ? await EnviarAsync(new ActualizarMapeoRolCredito(id, cuenta, _sesion.UsuarioId), ct)
                : await EnviarAsync(new CrearMapeoRolCredito(_productoId, Enum.Parse<RolContableCredito>(rol), cuenta, medioId, _sesion.UsuarioId), ct);
        return existenteId is { } aporteId
            ? await EnviarAsync(new ActualizarMapeoRolAporte(aporteId, cuenta, _sesion.UsuarioId), ct)
            : await EnviarAsync(new CrearMapeoRolAporte(_productoId, Enum.Parse<RolContableAporte>(rol), cuenta, medioId, _sesion.UsuarioId), ct);
    }

    private void CrearOpcionesRoles(bool permiteSobregiro, bool sigueInactividad)
    {
        if (_tipo == TipoProductoContable.Ahorro)
        {
            var requeridos = RolContableAhorroExtensiones.Requeridos(permiteSobregiro, sigueInactividad).ToHashSet();
            foreach (var rol in Enum.GetValues<RolContableAhorro>())
                Roles.Add(new(rol.ToString(), rol.Nombre(), rol.TiposPermitidos().Single().ToString(),
                    rol == RolContableAhorro.ReferenciaFondos, requeridos.Contains(rol)));
        }
        else if (_tipo == TipoProductoContable.Credito)
        {
            foreach (var rol in RolContableCreditoExtensiones.Requeridos)
                Roles.Add(new(rol.ToString(), rol.Nombre(), rol.TiposPermitidos().Single().ToString(),
                    rol == RolContableCredito.ReferenciaFondos, true));
        }
        else
        {
            foreach (var rol in RolContableAporteExtensiones.Requeridos)
                Roles.Add(new(rol.ToString(), rol.Nombre(), rol.TiposPermitidos().Single().ToString(),
                    rol == RolContableAporte.ReferenciaFondos, true));
        }
    }
}
