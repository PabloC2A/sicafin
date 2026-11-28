using System.Globalization;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D13;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Captura de un rol institucional y sus permisos.</summary>
public sealed partial class PantallaCrearRolViewModel : ObservableObject, IPantalla, IDisposable
{
    private readonly CanalServicio _canal;
    private Guid? _comandoEnCurso;
    private int _liberado;

    /// <summary>Inicializa la captura con el canal compartido.</summary>
    public PantallaCrearRolViewModel(CanalServicio canal)
    {
        ArgumentNullException.ThrowIfNull(canal);
        _canal = canal;
        _canal.EstadoCambiado += ActualizarEstado;
        ActualizarEstado();
    }

    /// <inheritdoc />
    public string Titulo => "Crear rol";
    /// <inheritdoc />
    public string Modulo => "Seguridad y administración";
    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = ["d13.administrar_usuarios_y_roles", "d13.administrar_usuarios"];
    /// <summary>Nombre del rol.</summary>
    [ObservableProperty]
    public partial string Nombre { get; set; } = string.Empty;
    /// <summary>Permisos y topes, uno por línea.</summary>
    [ObservableProperty]
    public partial string PermisosTexto { get; set; } = string.Empty;
    /// <summary>Identificadores de roles incompatibles, uno por línea.</summary>
    [ObservableProperty]
    public partial string IncompatiblesTexto { get; set; } = string.Empty;
    /// <summary>Resultado de la operación.</summary>
    [ObservableProperty]
    public partial string? Mensaje { get; set; }
    /// <summary>Indica que se está enviando o consultando.</summary>
    [ObservableProperty]
    public partial bool Ocupado { get; set; }
    /// <summary>Indica que se puede capturar una operación.</summary>
    [ObservableProperty]
    public partial bool CapturaHabilitada { get; set; }
    /// <summary>Indica que existe una operación por verificar.</summary>
    [ObservableProperty]
    public partial bool VerificacionPendiente { get; set; }
    /// <summary>Notifica un error de sesión al modelo principal.</summary>
    public event Action<string?>? ErrorSesion;

    [RelayCommand]
    private async Task CrearAsync()
    {
        if (Ocupado || !_canal.ObtenerEstadoActual().PuedeIniciarNuevaCaptura)
        {
            return;
        }

        var solicitud = new CrearRolSolicitud { Nombre = Nombre.Trim() };
        if (solicitud.Nombre.Length is 0 or > 200)
        {
            Mensaje = "Ingrese un nombre de hasta 200 caracteres.";
            return;
        }

        var codigos = new HashSet<string>(StringComparer.Ordinal);
        foreach (var linea in Lineas(PermisosTexto))
        {
            var partes = linea.Split(';');
            if (partes.Length != 2 || string.IsNullOrWhiteSpace(partes[0]) || partes[0].Trim().Length > 200
                || !long.TryParse(partes[1].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var centavos)
                || centavos > 999_999_999_999_999L || !codigos.Add(partes[0].Trim()))
            {
                Mensaje = "Ingrese cada permiso una sola vez como código;centavos, con un tope entero entre 0 y 999999999999999.";
                return;
            }
            solicitud.Permisos.Add(new PermisoRolContrato { Permiso = partes[0].Trim(), MontoLimite = new Dinero { Centavos = centavos } });
        }
        if (solicitud.Permisos.Count == 0)
        {
            Mensaje = "Ingrese al menos un permiso con su tope en centavos.";
            return;
        }
        var ids = new HashSet<Guid>();
        foreach (var linea in Lineas(IncompatiblesTexto))
        {
            if (!Guid.TryParseExact(linea, "D", out var id) || id == Guid.Empty || !ids.Add(id))
            {
                Mensaje = "Ingrese cada identificador de rol incompatible una sola vez en formato UUID.";
                return;
            }
            solicitud.RolesIncompatiblesId.Add(id.ToString("D"));
        }

        Ocupado = true;
        Mensaje = null;
        var comandoId = Guid.CreateVersion7();
        _comandoEnCurso = comandoId;
        try
        {
            var resultado = await _canal.EjecutarComandoEscritura(comandoId, async (id, ct) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                return await _canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                    .CrearRolAsync(solicitud, deadline: TimeProvider.System.GetUtcNow().UtcDateTime.AddSeconds(15), cancellationToken: ct);
            }, ConsultarAsync);
            AplicarResultado(resultado);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task VerificarAsync()
    {
        if (Ocupado || !VerificacionPendiente)
        {
            return;
        }

        Ocupado = true;
        try
        {
            AplicarResultado(await _canal.VerificarComandoPendiente(ConsultarAsync));
        }
        finally
        {
            Ocupado = false;
        }
    }

    private async Task<CrearRolRespuesta?> ConsultarAsync(Guid id, CancellationToken ct)
    {
        var respuesta = await _canal.Cliente<ServicioComun.ServicioComunClient>().ConsultarEstadoComandoAsync(
            new ConsultaEstadoComandoSolicitud { ComandoId = new ComandoId { Valor = id.ToString("D") } },
            deadline: TimeProvider.System.GetUtcNow().UtcDateTime.AddSeconds(15), cancellationToken: ct);
        if (respuesta.Error is not null && !string.IsNullOrWhiteSpace(respuesta.Error.Codigo))
        {
            ErrorSesion?.Invoke(respuesta.Error.Codigo);
            return null;
        }
        return respuesta.Encontrado && respuesta.Operacion == "D13.CrearRol" && !string.IsNullOrWhiteSpace(respuesta.RegistroId)
            ? new CrearRolRespuesta { Exito = true, RolId = respuesta.RegistroId } : null;
    }

    private void AplicarResultado(ResultadoComandoEscritura<CrearRolRespuesta> resultado)
    {
        var respuesta = resultado.Valor;
        var codigo = respuesta?.Error?.Codigo ?? resultado.CodigoError;
        ErrorSesion?.Invoke(codigo);
        if (respuesta?.Exito == true)
        {
            Mensaje = $"Rol creado. Identificador: {respuesta.RolId}";
            Nombre = PermisosTexto = IncompatiblesTexto = string.Empty;
        }
        else
        {
            Mensaje = respuesta?.Error?.Mensaje ?? resultado.Mensaje ?? "No se pudo crear el rol.";
        }
    }

    private static string[] Lineas(string texto) => texto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    private void ActualizarEstado()
    {
        void Aplicar()
        {
            if (Volatile.Read(ref _liberado) == 0)
            {
                CapturaHabilitada = _canal.ObtenerEstadoActual().PuedeIniciarNuevaCaptura;
                VerificacionPendiente = _comandoEnCurso is { } id && id == _canal.ComandoPendienteId;
            }
        }

        if (Dispatcher.UIThread.CheckAccess())
        {
            Aplicar();
        }
        else
        {
            Dispatcher.UIThread.Post(Aplicar);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _liberado, 1) == 0)
        {
            _canal.EstadoCambiado -= ActualizarEstado;
        }
    }
}
