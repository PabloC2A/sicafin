using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Consultas;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Inicio;
using SeguridadPermisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Desktop.ViewModels.Seguridad;

/// <summary>Opción marcable del catálogo de permisos para crear un rol.</summary>
public sealed partial class PermisoOpcion : ObservableObject
{
    private static readonly HashSet<string> PermisosSensibles =
    [
        SeguridadPermisos.ClientesAprobar,
        SeguridadPermisos.ClientesCerrar,
        SeguridadPermisos.AhorrosAprobar,
        SeguridadPermisos.AhorrosCorregir,
        SeguridadPermisos.AhorrosBloquear,
        SeguridadPermisos.CreditosAprobar,
        SeguridadPermisos.CreditosDesembolsar,
        SeguridadPermisos.ContabilidadRegistrar,
        SeguridadPermisos.ContabilidadCerrar,
        SeguridadPermisos.InicioInstitucional,
        SeguridadPermisos.InicioMayoresAhorros,
        SeguridadPermisos.AdminUsuarios,
        SeguridadPermisos.AdminRoles,
        SeguridadPermisos.CatalogosGestionar,
    ];

    public string Nombre { get; }
    public string Etiqueta => Describir(Nombre);
    public bool EsSensible => PermisosSensibles.Contains(Nombre);
    public string Ayuda => EsSensible
        ? $"{Nombre} · permiso de alto impacto; asígnelo solo a personal autorizado."
        : Nombre;
    public static string Describir(string nombre) => nombre.Split('.').Last() switch
    {
        "crear" => "Crear", "editar" => "Editar", "aprobar" => "Aprobar",
        "cerrar" => "Cerrar", "consultar" => "Consultar", "solicitar" => "Solicitar crédito",
        "desembolsar" => "Entregar crédito", "operar" => "Realizar operaciones",
        "corregir" => "Corregir movimientos", "bloquear" => "Bloquear cuentas",
        "registrar" => "Registrar asientos",
        "ver" => "Ver reportes", "usuarios" => "Gestionar usuarios", "roles" => "Gestionar roles",
        "institucional" => "Ver indicadores institucionales y flujo global",
        "mayores-ahorros" => "Ver nombres y saldos del ranking de ahorros",
        "supervision-caja" => "Consultar turnos abiertos de su agencia",
        "gestionar" => "Gestionar catálogos", _ => nombre
    };

    [ObservableProperty]
    private bool _seleccionado;

    public PermisoOpcion(string nombre) => Nombre = nombre;
}

/// <summary>Permisos de un módulo (clientes, caja, ...) con conteo y colapso.</summary>
public sealed partial class GrupoPermisos : ObservableObject
{
    public string Nombre { get; }

    public ObservableCollection<PermisoOpcion> Opciones { get; } = [];

    [ObservableProperty]
    private bool _expandido;

    private string _filtro = string.Empty;
    private bool _soloInicio;
    public IEnumerable<PermisoOpcion> OpcionesVisibles => Opciones.Where(p =>
        (!_soloInicio || CatalogoInicio.AfectaInicio(p.Nombre))
        && (_filtro.Length == 0 || Nombre.Contains(_filtro, StringComparison.OrdinalIgnoreCase)
            || p.Nombre.Contains(_filtro, StringComparison.OrdinalIgnoreCase)
            || p.Etiqueta.Contains(_filtro, StringComparison.OrdinalIgnoreCase)));
    public bool TieneOpciones => OpcionesVisibles.Any();
    public void Filtrar(string texto, bool soloInicio)
    {
        _filtro = texto.Trim();
        _soloInicio = soloInicio;
        OnPropertyChanged(nameof(OpcionesVisibles));
        OnPropertyChanged(nameof(TieneOpciones));
        NotificarResumen();
        if (TieneOpciones && (_filtro.Length > 0 || _soloInicio)) Expandido = true;
    }
    public string Resumen
    {
        get
        {
            var visibles = OpcionesVisibles.ToArray();
            return $"{visibles.Count(o => o.Seleccionado)} de {visibles.Length}";
        }
    }

    public GrupoPermisos(string nombre) => Nombre = nombre;

    public void NotificarResumen() => OnPropertyChanged(nameof(Resumen));
}

/// <summary>Permisos concedidos de un módulo, para la ficha del rol.</summary>
public sealed record GrupoPermisosVista(string Nombre, IReadOnlyList<string> Items)
{
    public IEnumerable<PermisoOpcion> Opciones => Items.Select(p => new PermisoOpcion(p));
}

/// <summary>
/// Roles y matriz de permisos: creación con permisos y desactivación.
/// </summary>
public sealed partial class RolesViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly ObservadorSesion _observadorSesion;
    public bool PuedeGestionar => _sesion.Tiene(SeguridadPermisos.AdminRoles);
    public bool PuedeDesactivarSeleccionado => PuedeGestionar && RolSeleccionado is { Activo: true };

    [ObservableProperty]
    private RolDto? _rolSeleccionado;

    [ObservableProperty]
    private bool _mostrarFormulario;

    [ObservableProperty]
    private string _nombreRol = string.Empty;

    [ObservableProperty]
    private string? _descripcionRol;

    [ObservableProperty] private string _busquedaRoles = string.Empty;
    [ObservableProperty] private string _busquedaPermisos = string.Empty;
    public IEnumerable<RolDto> RolesVisibles => Roles.Where(r => string.IsNullOrWhiteSpace(BusquedaRoles)
        || r.Nombre.Contains(BusquedaRoles.Trim(), StringComparison.OrdinalIgnoreCase)
        || (r.Descripcion?.Contains(BusquedaRoles.Trim(), StringComparison.OrdinalIgnoreCase) ?? false));
    public string ResumenSeleccion => Permisos.Count(p => p.Seleccionado) == 1
        ? "1 permiso seleccionado" : $"{Permisos.Count(p => p.Seleccionado)} permisos seleccionados";
    public IReadOnlyList<string> AdvertenciasRiesgo => ObtenerAdvertenciasRiesgo();
    public bool TieneAdvertenciaRiesgo => AdvertenciasRiesgo.Count > 0;
    public string AdvertenciaSegregacion => string.Join(Environment.NewLine, AdvertenciasRiesgo.Select(a => $"• {a}"));
    public bool HayRolesVisibles => RolesVisibles.Any();
    public bool SinResultadosPermisos => (MostrarFormulario || RolSeleccionado is not null)
        && (MostrarFormulario ? !GruposPermisos.Any(g => g.TieneOpciones) : GruposDelSeleccionado.Count == 0);
    partial void OnMostrarFormularioChanged(bool value)
    {
        if (!value) SoloPermisosInicio = false;
        OnPropertyChanged(nameof(SinResultadosPermisos));
        ActualizarVistaInicio();
    }
    partial void OnBusquedaRolesChanged(string value)
    {
        OnPropertyChanged(nameof(RolesVisibles));
        OnPropertyChanged(nameof(HayRolesVisibles));
    }
    partial void OnBusquedaPermisosChanged(string value)
    {
        FiltrarGruposDePermisos();
        RefrescarPermisosDelRol(RolSeleccionado);
    }

    public ObservableCollection<RolDto> Roles { get; } = [];
    public ObservableCollection<PermisoOpcion> Permisos { get; } =
        [.. SeguridadPermisos.Todos().Select(p => new PermisoOpcion(p))];

    public ObservableCollection<GrupoPermisos> GruposPermisos { get; } = [];

    public ObservableCollection<string> PermisosDelSeleccionado { get; } = [];

    public ObservableCollection<GrupoPermisosVista> GruposDelSeleccionado { get; } = [];

    /// <summary>Texto inline bajo la lista de permisos (validación de colección).</summary>
    public string? ErrorPermisos => ObtenerError("Permisos");

    public RolesViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Cargando roles...";
        Roles.CollectionChanged += (_, _) => OnBusquedaRolesChanged(BusquedaRoles);
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _observadorSesion = new ObservadorSesion(sesion, AlCambiarSesion);
        foreach (var permiso in Permisos)
        {
            permiso.PropertyChanged += AlCambiarPermiso;
        }

        foreach (var grupo in Permisos
                     .GroupBy(p => p.Nombre.Split('.')[0])
                     .OrderBy(g => NombreModulo(g.Key)))
        {
            var vista = new GrupoPermisos(NombreModulo(grupo.Key));
            foreach (var permiso in grupo.OrderBy(p => p.Nombre))
            {
                vista.Opciones.Add(permiso);
                permiso.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(PermisoOpcion.Seleccionado))
                    {
                        vista.NotificarResumen();
                    }
                };
            }

            GruposPermisos.Add(vista);
        }

        IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);
    }

    private static string NombreModulo(string prefijo) => prefijo.ToLowerInvariant() switch
    {
        "clientes" => "Socios",
        "ahorros" => "Ahorros",
        "aportes" => "Aportes",
        "creditos" => "Créditos",
        "caja" => "Caja",
        "contabilidad" => "Contabilidad",
        "reportes" => "Reportes",
        "inicio" => "Inicio",
        "admin" => "Administración",
        "catalogos" => "Catálogos",
        _ => prefijo,
    };

    protected override void AlCambiarError(string propiedad)
    {
        OnPropertyChanged(nameof(ErrorPermisos));
    }

    private void AlCambiarPermiso(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PermisoOpcion.Seleccionado))
        {
            OnPropertyChanged(nameof(ResumenSeleccion));
            OnPropertyChanged(nameof(AdvertenciasRiesgo));
            OnPropertyChanged(nameof(TieneAdvertenciaRiesgo));
            OnPropertyChanged(nameof(AdvertenciaSegregacion));
            if (MostrarFormulario && sender is PermisoOpcion permiso && CatalogoInicio.AfectaInicio(permiso.Nombre))
                ActualizarVistaInicio();
            RevalidarSiTieneError("Permisos", ValidarPermisos);
            CrearRolCommand.NotifyCanExecuteChanged();
        }
    }

    partial void OnNombreRolChanged(string value)
    {
        RevalidarSiTieneError(nameof(NombreRol), ValidarNombre);
        CrearRolCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeCrearRol() =>
        ObtenerError(nameof(NombreRol)) is null && ObtenerError("Permisos") is null;

    private bool ValidarNombre()
    {
        bool valido = !string.IsNullOrWhiteSpace(NombreRol);
        AsignarError(nameof(NombreRol), valido ? null : "Escriba el nombre del rol.");
        return valido;
    }

    private bool ValidarPermisos()
    {
        bool valido = Permisos.Any(p => p.Seleccionado);
        AsignarError("Permisos", valido ? null : "Marque al menos un permiso.");
        return valido;
    }

    private List<string> ObtenerAdvertenciasRiesgo()
    {
        var seleccionados = Permisos.Where(p => p.Seleccionado).Select(p => p.Nombre).ToHashSet();
        var advertencias = new List<string>();
        AgregarSiCoinciden(SeguridadPermisos.CreditosSolicitar, SeguridadPermisos.CreditosAprobar,
            "El mismo perfil podrá solicitar y aprobar créditos.");
        AgregarSiCoinciden(SeguridadPermisos.CreditosAprobar, SeguridadPermisos.CreditosDesembolsar,
            "El mismo perfil podrá aprobar y desembolsar créditos.");
        AgregarSiCoinciden(SeguridadPermisos.ContabilidadRegistrar, SeguridadPermisos.ContabilidadCerrar,
            "El mismo perfil podrá registrar asientos y cerrar contabilidad.");
        AgregarSiCoinciden(SeguridadPermisos.AdminUsuarios, SeguridadPermisos.AdminRoles,
            "El mismo perfil podrá administrar usuarios y definir sus permisos.");
        return advertencias;

        void AgregarSiCoinciden(string primero, string segundo, string mensaje)
        {
            if (seleccionados.Contains(primero) && seleccionados.Contains(segundo))
            {
                advertencias.Add(mensaje);
            }
        }
    }

    partial void OnRolSeleccionadoChanged(RolDto? value)
    {
        OnPropertyChanged(nameof(PuedeDesactivarSeleccionado));
        RefrescarPermisosDelRol(value);
        if (!MostrarFormulario) ActualizarVistaInicio();
    }

    private void RefrescarPermisosDelRol(RolDto? value)
    {
        PermisosDelSeleccionado.Clear();
        GruposDelSeleccionado.Clear();
        if (value != null)
        {
            foreach (var p in value.Permisos)
            {
                PermisosDelSeleccionado.Add(p);
            }

            foreach (var grupo in value.Permisos
                         .Where(p => string.IsNullOrWhiteSpace(BusquedaPermisos) || p.Contains(BusquedaPermisos.Trim(), StringComparison.OrdinalIgnoreCase)
                             || PermisoOpcion.Describir(p).Contains(BusquedaPermisos.Trim(), StringComparison.OrdinalIgnoreCase)
                             || NombreModulo(p.Split('.')[0]).Contains(BusquedaPermisos.Trim(), StringComparison.OrdinalIgnoreCase))
                         .GroupBy(p => p.Split('.')[0])
                         .OrderBy(g => NombreModulo(g.Key)))
            {
                GruposDelSeleccionado.Add(new GrupoPermisosVista(
                    NombreModulo(grupo.Key),
                    grupo.OrderBy(p => p).ToList()));
            }
        }
        OnPropertyChanged(nameof(SinResultadosPermisos));
    }

    [RelayCommand]
    private void AlternarFormulario()
    {
        if (!_sesion.Tiene(SeguridadPermisos.AdminRoles) || Ocupado || TokenVida.IsCancellationRequested) return;
        MostrarFormulario = !MostrarFormulario;
        if (!MostrarFormulario)
        {
            NombreRol = string.Empty;
            DescripcionRol = null;
            foreach (var p in Permisos)
            {
                p.Seleccionado = false;
            }
        }
    }

    [RelayCommand(CanExecute = nameof(PuedeCrearRol))]
    private async Task CrearRolAsync(CancellationToken ct)
    {
        if (!_sesion.Tiene(SeguridadPermisos.AdminRoles) || Ocupado || TokenVida.IsCancellationRequested) return;
        var elegidos = Permisos.Where(p => p.Seleccionado).Select(p => p.Nombre).ToList();

        bool valido = ValidarNombre();
        valido &= ValidarPermisos();
        if (!valido)
        {
            CrearRolCommand.NotifyCanExecuteChanged();
            return;
        }

        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        var sesion = new SesionDeOperacion(_sesion, ligada.Token);
        var nombre = NombreRol.Trim();
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new CrearRol(
                nombre,
                string.IsNullOrWhiteSpace(DescripcionRol) ? null : DescripcionRol.Trim(),
                elegidos, sesion.UsuarioId), ligada.Token);
            if (!sesion.SigueVigente(SeguridadPermisos.AdminRoles)) return;
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito($"Rol {nombre} creado correctamente.");
            MostrarFormulario = false;
            NombreRol = string.Empty;
            DescripcionRol = null;
            foreach (var p in Permisos)
            {
                p.Seleccionado = false;
            }

            await CargarAsync(ligada.Token);
            if (sesion.SigueVigente(SeguridadPermisos.AdminRoles) && Roles.FirstOrDefault(rol => rol.Id == r.Valor) is { } creado)
            {
                BusquedaRoles = string.Empty;
                RolSeleccionado = creado;
            }
        }, ex =>
        {
            if (sesion.SigueVigente(SeguridadPermisos.AdminRoles)) _navigationStore.MostrarErrorInesperado(ex);
        }, mensaje: "Creando rol...");
    }

    [RelayCommand]
    private async Task DesactivarRolAsync(CancellationToken ct)
    {
        if (!_sesion.Tiene(SeguridadPermisos.AdminRoles) || Ocupado || TokenVida.IsCancellationRequested) return;
        if (RolSeleccionado is null)
        {
            _navigationStore.MostrarError("Elija un rol.");
            return;
        }

        var id = RolSeleccionado.Id;
        var nombre = RolSeleccionado.Nombre;
        var vida = TokenVida;
        var sesion = new SesionDeOperacion(_sesion, vida);
        var consumida = false;
        _navigationStore.ConfirmarDesactivar(title: "Desactivar rol", message: $"¿Confirma desactivar el rol {nombre}? Primero debe reasignar a todos los usuarios que lo tengan.", confirmCommand: new AsyncRelayCommand(async token =>
        {
            if (consumida || Ocupado || !sesion.SigueVigente(SeguridadPermisos.AdminRoles)) return;
            consumida = true;
            using var ligada = CancellationTokenSource.CreateLinkedTokenSource(token, vida);
            await EjecutarDesactivarAsync(id, nombre, ligada.Token);
        }), details: [("Rol:", nombre)]);
        await Task.CompletedTask;
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        if (!PuedeGestionar)
        {
            Roles.Clear(); RolSeleccionado = null;
            ErrorConsulta = "No tiene permiso para consultar roles.";
            return;
        }
        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        var sesion = new SesionDeOperacion(_sesion, ligada.Token);
        bool Vigente() => sesion.SigueVigente(SeguridadPermisos.AdminRoles);
        ErrorConsulta = null;
        await EjecutarOperacionAsync(async () =>
        {
            var seleccionado = RolSeleccionado?.Id;
            if (!await CargaAdministracion.CargarAsync(Roles, token => _mediador.Send(new ListarRoles(), token), _navigationStore, mensaje => ErrorConsulta = mensaje, ligada.Token, Vigente))
            {
                if (Vigente()) RolSeleccionado = null;
                return;
            }
            RolSeleccionado = Roles.FirstOrDefault(rol => rol.Id == seleccionado);
        }, ex => { if (Vigente()) _navigationStore.MostrarErrorInesperado(ex); });
    }

    private async Task EjecutarDesactivarAsync(Guid id, string nombre, CancellationToken ct)
    {
        _navigationStore.CloseModal();
        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        var sesion = new SesionDeOperacion(_sesion, ligada.Token);

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new DesactivarRol(id, sesion.UsuarioId), ligada.Token);
            if (!sesion.SigueVigente(SeguridadPermisos.AdminRoles)) return;
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito($"Rol {nombre} desactivado.");
            await CargarAsync(ligada.Token);
        }, ex => { if (sesion.SigueVigente(SeguridadPermisos.AdminRoles)) _navigationStore.MostrarErrorInesperado(ex); });
    }

    protected override void AlDesactivar()
    {
        _observadorSesion.Detener();
        LimpiarFormulario();
    }

    protected override void AlActivar() => _observadorSesion.Iniciar();

    private void AlCambiarSesion()
    {
        RolSeleccionado = null;
        Roles.Clear();
        LimpiarFormulario();
        ErrorConsulta = "La sesión cambió. Actualice la consulta para continuar.";
        OnPropertyChanged(nameof(PuedeGestionar));
        OnPropertyChanged(nameof(PuedeDesactivarSeleccionado));
        ActualizarVistaInicio();
    }

    private void LimpiarFormulario()
    {
        MostrarFormulario = false;
        NombreRol = string.Empty;
        DescripcionRol = null;
        foreach (var permiso in Permisos) permiso.Seleccionado = false;
        LimpiarErrores();
    }
}
