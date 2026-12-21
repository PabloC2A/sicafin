using System.Collections.ObjectModel;
using System.Globalization;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Resumen de un rol confirmado o consultado en el servidor.</summary>
/// <param name="RolId">Identificador UUID del rol.</param>
/// <param name="Nombre">Nombre del perfil.</param>
/// <param name="CantidadPermisos">Cantidad de permisos configurados.</param>
/// <param name="Permisos">Resumen de los permisos y topes confirmados por el servicio.</param>
public sealed record FilaRolTabla(
    string RolId,
    string Nombre,
    int CantidadPermisos,
    IReadOnlyList<string> Permisos)
{
    /// <summary>Identificadores de los roles incompatibles confirmados por el servidor.</summary>
    public string Incompatibilidades { get; init; } = string.Empty;

    /// <summary>Indica que el perfil no declara permisos asignados.</summary>
    public bool SinPermisos => CantidadPermisos == 0;

    /// <summary>Indica que el perfil no declara roles incompatibles.</summary>
    public bool SinIncompatibilidades => string.IsNullOrWhiteSpace(Incompatibilidades);
}

/// <summary>Permiso disponible para asignar a un rol.</summary>
public sealed partial class PermisoRolOpcion(string codigo) : ObservableObject
{
    public event EventHandler? Cambiado;
    public string Codigo { get; } = codigo;
    public string Nombre => FormatosOperativos.HumanizarCodigo(Codigo.Replace('.', ' '));
    public string Modulo => Codigo.Split('.', 2)[0].ToUpperInvariant();
    [ObservableProperty] public partial bool Seleccionado { get; set; }
    [ObservableProperty] public partial string MontoLimiteTexto { get; set; } = string.Empty;
    partial void OnSeleccionadoChanged(bool value) => Cambiado?.Invoke(this, EventArgs.Empty);
}

/// <summary>Grupo de permisos de un módulo.</summary>
public sealed record GrupoPermisosRol(string Nombre, IReadOnlyList<PermisoRolOpcion> Permisos);

/// <summary>Rol existente seleccionable por nombre como incompatibilidad.</summary>
public sealed partial class RolIncompatibleOpcion(string rolId, string nombre) : ObservableObject
{
    public string RolId { get; } = rolId;
    public string Nombre { get; } = nombre;
    [ObservableProperty] public partial bool Seleccionado { get; set; }
}

/// <summary>Consulta de perfiles y captura de un rol institucional con sus permisos.</summary>
public sealed partial class PantallaCrearRolViewModel : PantallaEscrituraViewModel, IPantalla
{
    public PantallaCrearRolViewModel(CanalServicio canal) : base(canal)
    {
        foreach (var permiso in PermisosCatalogo)
        {
            permiso.Cambiado += AlCambiarSeleccionPermiso;
        }
    }

    private readonly List<FilaRolTabla> _rolesEnTabla = [];
    private readonly HashSet<string> _incompatiblesSeleccionados = new(StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc />
    public string Titulo => "Roles y permisos";

    /// <inheritdoc />
    public string Modulo => "Seguridad y administración";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.AdministrarUsuariosYRoles];

    /// <summary>Listado visible de roles filtrados.</summary>
    public ObservableCollection<FilaRolTabla> RolesVisibles { get; } = [];

    /// <summary>Paginación local de los perfiles que coinciden con la búsqueda.</summary>
    public PaginadorLista<FilaRolTabla> PaginadorRoles { get; } = new();

    /// <summary>Roles conocidos en la consulta, seleccionables por nombre.</summary>
    public ObservableCollection<RolIncompatibleOpcion> OpcionesRolesIncompatibles { get; } = [];

    public string MensajeRolesIncompatibles => OpcionesRolesIncompatibles.Count == 0
        ? "No hay roles disponibles; actualice la consulta de perfiles para seleccionarlos por nombre."
        : "Seleccione perfiles por nombre; la selección se conserva al cambiar el filtro.";

    /// <summary>Indica si hay perfiles visibles tras aplicar la búsqueda.</summary>
    public bool HayRolesVisibles => RolesVisibles.Count > 0;

    /// <summary>Indica que la lista de perfiles está vacía.</summary>
    public bool SinRolesVisibles => RolesVisibles.Count == 0;

    /// <summary>Texto de búsqueda sobre los perfiles registrados.</summary>
    [ObservableProperty]
    public partial string BusquedaRoles { get; set; } = string.Empty;

    /// <summary>Perfil seleccionado actualmente en la consulta.</summary>
    [ObservableProperty]
    public partial FilaRolTabla? RolSeleccionado { get; set; }

    /// <summary>Indica si la vista muestra el formulario de creación de un nuevo rol.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoAccionEncabezado))]
    public partial bool MostrarFormulario { get; set; }

    /// <summary>Etiqueta contextual del botón primario del encabezado.</summary>
    public string TextoAccionEncabezado => MostrarFormulario ? "Ver perfiles" : "Nuevo rol";

    /// <summary>Nombre del rol.</summary>
    [ObservableProperty]
    public partial string Nombre { get; set; } = string.Empty;

    /// <summary>Permisos y topes, uno por línea.</summary>
    [ObservableProperty]
    public partial string PermisosTexto { get; set; } = string.Empty;

    /// <summary>Permisos del catálogo contractual agrupados por módulo.</summary>
    public IReadOnlyList<PermisoRolOpcion> PermisosCatalogo { get; } = CrearCatalogoPermisos();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PermisosVisibles))]
    [NotifyPropertyChangedFor(nameof(GruposPermisos))]
    [NotifyPropertyChangedFor(nameof(SinPermisosFiltrados))]
    public partial string BusquedaPermisos { get; set; } = string.Empty;

    /// <summary>Permisos filtrados por el texto de búsqueda.</summary>
    public IEnumerable<PermisoRolOpcion> PermisosVisibles => PermisosCatalogo.Where(opcion =>
        string.IsNullOrWhiteSpace(BusquedaPermisos) || opcion.Codigo.Contains(BusquedaPermisos, StringComparison.OrdinalIgnoreCase)
        || opcion.Nombre.Contains(BusquedaPermisos, StringComparison.OrdinalIgnoreCase));

    /// <summary>Permisos agrupados por módulo.</summary>
    public IReadOnlyList<GrupoPermisosRol> GruposPermisos => PermisosVisibles.GroupBy(o => o.Modulo)
        .Select(g => new GrupoPermisosRol(g.Key, g.ToArray())).ToArray();

    /// <summary>Indica si el filtro actual no devuelve permisos.</summary>
    public bool SinPermisosFiltrados => GruposPermisos.Count == 0;

    /// <summary>Cantidad de permisos seleccionados.</summary>
    public int CantidadPermisosSeleccionados => PermisosCatalogo.Count(o => o.Seleccionado);

    /// <summary>Identificadores de roles incompatibles, uno por línea.</summary>
    [ObservableProperty]
    public partial string IncompatiblesTexto { get; set; } = string.Empty;

    [RelayCommand]
    private void AlternarFormulario()
    {
        if (!PuedeEditar)
        {
            return;
        }

        Mensaje = string.Empty;
        MostrarFormulario = !MostrarFormulario;
    }

    [RelayCommand]
    private Task CrearAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return Task.CompletedTask;
        }

        var solicitud = new CrearRolSolicitud { Nombre = Nombre.Trim() };
        if (solicitud.Nombre.Length is 0 or > 200)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese un nombre de hasta 200 caracteres.");
            return Task.CompletedTask;
        }

        var codigos = new HashSet<string>(StringComparer.Ordinal);
        var entradasPermisos = PermisosTexto.Length > 0
            ? Lineas(PermisosTexto).Select(linea =>
            {
                var partes = linea.Split(';');
                return (Codigo: partes.ElementAtOrDefault(0) ?? string.Empty,
                    Monto: partes.ElementAtOrDefault(1) ?? string.Empty, Legacy: true,
                    FormaValida: partes.Length == 2);
            })
            : PermisosCatalogo.Where(o => o.Seleccionado).Select(o =>
                (Codigo: o.Codigo, Monto: o.MontoLimiteTexto, Legacy: false, FormaValida: true));
        foreach (var entrada in entradasPermisos)
        {
            var montoVacio = string.IsNullOrWhiteSpace(entrada.Monto);
            long tope = 0;
            var montoValido = montoVacio
                || (long.TryParse(entrada.Monto.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out tope)
                    && tope <= 999_999_999_999_999L);
            if (!entrada.FormaValida || string.IsNullOrWhiteSpace(entrada.Codigo) || entrada.Codigo.Trim().Length > 200
                || (entrada.Legacy && montoVacio)
                || !montoValido
                || !codigos.Add(entrada.Codigo.Trim()))
            {
                PublicarAviso(
                    TipoNotificacion.Error,
                    entrada.Legacy
                        ? "Ingrese cada permiso una sola vez como código;centavos, con un tope entero entre 0 y 999999999999999."
                        : "Ingrese un tope entero en centavos entre 0 y 999999999999999 para los permisos con límite.");
                return Task.CompletedTask;
            }

            var codigoLimpio = entrada.Codigo.Trim();
            solicitud.Permisos.Add(new PermisoRolContrato
            {
                Permiso = codigoLimpio,
                MontoLimite = montoVacio ? null : new Dinero { Centavos = tope },
            });
        }

        if (solicitud.Permisos.Count == 0)
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione al menos un permiso.");
            return Task.CompletedTask;
        }

        var ids = new HashSet<Guid>();
        foreach (var texto in _incompatiblesSeleccionados)
        {
            if (Guid.TryParseExact(texto, "D", out var id) && id != Guid.Empty && ids.Add(id))
            {
                solicitud.RolesIncompatiblesId.Add(id.ToString("D"));
            }
        }
        foreach (var linea in Lineas(IncompatiblesTexto))
        {
            if (!Guid.TryParseExact(linea, "D", out var id) || id == Guid.Empty || !ids.Add(id))
            {
                PublicarAviso(TipoNotificacion.Error, "Ingrese cada identificador de rol incompatible una sola vez en formato identificador.");
                return Task.CompletedTask;
            }

            solicitud.RolesIncompatiblesId.Add(id.ToString("D"));
        }

        return EjecutarEscrituraAsync(
            "D13.CrearRol",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                    .CrearRolAsync(solicitud, deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            respuesta => respuesta.Exito ? null : respuesta.Error ?? new Error { Mensaje = "No se pudo crear el rol." },
            respuesta =>
            {
                RegistrarRolEnLista(respuesta);
                LimpiarFormulario();
                MostrarFormulario = false;
                PublicarAviso(TipoNotificacion.Exito, "Rol creado correctamente.");
            },
            ct);
    }

    /// <inheritdoc />
    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        LimpiarFormulario();
        CancelarConsultaRoles();
        _filtroRolesAplicado = string.Empty;
        MostrarFormulario = false;
        BusquedaRoles = string.Empty;
        RolSeleccionado = null;
        _rolesEnTabla.Clear();
        ActualizarListaRoles();
    }

    /// <inheritdoc />
    protected override void LimpiarFormulario()
    {
        Nombre = PermisosTexto = IncompatiblesTexto = string.Empty;
        _incompatiblesSeleccionados.Clear();
        foreach (var opcion in OpcionesRolesIncompatibles)
        {
            opcion.Seleccionado = false;
        }

        foreach (var permiso in PermisosCatalogo)
        {
            permiso.Seleccionado = false;
            permiso.MontoLimiteTexto = string.Empty;
        }
    }

    private void RegistrarRolEnLista(CrearRolRespuesta respuesta)
    {
        if (_filtroRolesAplicado.Length > 0
            && !respuesta.Nombre.Contains(_filtroRolesAplicado, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var permisos = respuesta.Permisos.Select(FormatearPermisoRol).ToArray();
        var fila = new FilaRolTabla(respuesta.RolId, respuesta.Nombre, permisos.Length, permisos);
        _rolesEnTabla.RemoveAll(r => string.Equals(r.RolId, respuesta.RolId, StringComparison.OrdinalIgnoreCase));
        _rolesEnTabla.Insert(0, fila);
        ActualizarListaRoles();
        RolSeleccionado = fila;
    }

    private void ActualizarListaRoles()
    {
        RolesVisibles.Clear();
        foreach (var fila in _rolesEnTabla)
        {
            RolesVisibles.Add(fila);
        }

        PaginadorRoles.RefrescarFuente(RolesVisibles);
        ActualizarOpcionesIncompatibles();
        OnPropertyChanged(nameof(HayRolesVisibles));
        OnPropertyChanged(nameof(SinRolesVisibles));
    }

    private static string[] Lineas(string texto) =>
        texto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static PermisoRolOpcion[] CrearCatalogoPermisos()
    {
        var opciones = typeof(CatalogoPermisos).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(campo => campo.IsLiteral && campo.FieldType == typeof(string))
            .Select(campo => new PermisoRolOpcion((string)campo.GetRawConstantValue()!))
            .OrderBy(opcion => opcion.Modulo, StringComparer.Ordinal)
            .ThenBy(opcion => opcion.Codigo, StringComparer.Ordinal).ToArray();
        return opciones;
    }

    private void ActualizarOpcionesIncompatibles()
    {
        OpcionesRolesIncompatibles.Clear();
        foreach (var rol in _rolesEnTabla)
        {
            if (!Guid.TryParseExact(rol.RolId, "D", out var id) || id == Guid.Empty)
            {
                continue;
            }

            var opcion = new RolIncompatibleOpcion(id.ToString("D"), rol.Nombre)
            {
                Seleccionado = _incompatiblesSeleccionados.Contains(id.ToString("D")),
            };
            opcion.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName != nameof(RolIncompatibleOpcion.Seleccionado))
                {
                    return;
                }

                if (opcion.Seleccionado)
                {
                    _incompatiblesSeleccionados.Add(opcion.RolId);
                }
                else
                {
                    _incompatiblesSeleccionados.Remove(opcion.RolId);
                }
            };
            OpcionesRolesIncompatibles.Add(opcion);
        }
        OnPropertyChanged(nameof(MensajeRolesIncompatibles));
    }

    private void AlCambiarSeleccionPermiso(object? sender, EventArgs args) =>
        OnPropertyChanged(nameof(CantidadPermisosSeleccionados));
}
