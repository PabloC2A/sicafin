using System.Collections.ObjectModel;
using System.Globalization;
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

/// <summary>Consulta de perfiles y captura de un rol institucional con sus permisos.</summary>
public sealed partial class PantallaCrearRolViewModel(CanalServicio canal) : PantallaEscrituraViewModel(canal), IPantalla
{
    private readonly List<FilaRolTabla> _rolesEnTabla = [];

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
        foreach (var linea in Lineas(PermisosTexto))
        {
            var partes = linea.Split(';');
            if (partes.Length != 2 || string.IsNullOrWhiteSpace(partes[0]) || partes[0].Trim().Length > 200
                || !long.TryParse(partes[1].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var centavos)
                || centavos > 999_999_999_999_999L || !codigos.Add(partes[0].Trim()))
            {
                PublicarAviso(TipoNotificacion.Error, "Ingrese cada permiso una sola vez como código;centavos, con un tope entero entre 0 y 999999999999999.");
                return Task.CompletedTask;
            }

            var codigoLimpio = partes[0].Trim();
            solicitud.Permisos.Add(new PermisoRolContrato { Permiso = codigoLimpio, MontoLimite = new Dinero { Centavos = centavos } });
        }

        if (solicitud.Permisos.Count == 0)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese al menos un permiso con su tope en centavos.");
            return Task.CompletedTask;
        }

        var ids = new HashSet<Guid>();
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
                PublicarAviso(TipoNotificacion.Exito, $"Rol creado. Identificador: {respuesta.RolId}");
            },
            ct);
    }

    /// <inheritdoc />
    protected override void AlCambiarUsuario()
    {
        base.AlCambiarUsuario();
        CancelarConsultaRoles();
        _filtroRolesAplicado = string.Empty;
        MostrarFormulario = false;
        BusquedaRoles = string.Empty;
        RolSeleccionado = null;
        _rolesEnTabla.Clear();
        ActualizarListaRoles();
    }

    /// <inheritdoc />
    protected override void LimpiarFormulario() => Nombre = PermisosTexto = IncompatiblesTexto = string.Empty;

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
        OnPropertyChanged(nameof(HayRolesVisibles));
        OnPropertyChanged(nameof(SinRolesVisibles));
    }

    private static string[] Lineas(string texto) =>
        texto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
