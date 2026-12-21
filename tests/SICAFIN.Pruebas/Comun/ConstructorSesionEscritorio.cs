using System.Net.Http;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Pruebas.Comun;

/// <summary>
/// Constructor fluido para pruebas unitarias de ViewModels del escritorio sin depender de Avalonia Headless,
/// utilizando <see cref="DespachadorInmediato"/> y <see cref="FakeTimeProvider"/> deterministas.
/// </summary>
public sealed class ConstructorSesionEscritorio
{
    private readonly List<string> _roles = [];
    private readonly List<string> _permisos = [];
    private readonly List<string> _capacidades = [];
    private HttpMessageHandler? _manejador;
    private FakeTimeProvider? _reloj;
    private Guid _usuarioId = Guid.CreateVersion7();
    private string _nombreUsuario = "operador.prueba";
    private string _tokenSesion = "token-sesion-prueba";

    /// <summary>Asigna el transporte HTTP/2 gRPC simulado.</summary>
    public ConstructorSesionEscritorio ConServidor(HttpMessageHandler manejador)
    {
        _manejador = manejador;
        return this;
    }

    /// <summary>Asigna un reloj determinista para pruebas temporales y de notificaciones.</summary>
    public ConstructorSesionEscritorio ConReloj(FakeTimeProvider reloj)
    {
        _reloj = reloj;
        return this;
    }

    /// <summary>Configura identidad y roles de la sesión simulada.</summary>
    public ConstructorSesionEscritorio ConRoles(params string[] roles)
    {
        _roles.AddRange(roles);
        return this;
    }

    /// <summary>Agrega permisos efectivos a la sesión simulada.</summary>
    public ConstructorSesionEscritorio ConPermisos(params string[] permisos)
    {
        _permisos.AddRange(permisos);
        return this;
    }

    /// <summary>Agrega capacidades explícitas emitidas por el servidor para la sesión simulada.</summary>
    public ConstructorSesionEscritorio ConCapacidades(params string[] capacidades)
    {
        _capacidades.AddRange(capacidades);
        return this;
    }

    /// <summary>Asigna identificador y nombre de usuario de la sesión.</summary>
    public ConstructorSesionEscritorio ConUsuario(Guid usuarioId, string nombreUsuario)
    {
        _usuarioId = usuarioId;
        _nombreUsuario = nombreUsuario;
        return this;
    }

    /// <summary>Construye un <see cref="CanalServicio"/> autenticado listo para pruebas unitarias en paralelo.</summary>
    public CanalServicio ConstruirCanal()
    {
        var canal = new CanalServicio(
            _manejador ?? new ServidorGrpcSimulado(),
            opciones: null,
            reloj: _reloj ?? new FakeTimeProvider(new DateTimeOffset(2026, 12, 4, 15, 0, 0, TimeSpan.Zero)),
            despachadorUi: DespachadorInmediato.Instancia);
        canal.EstablecerSesion(_tokenSesion);
        return canal;
    }

    /// <summary>Construye un <see cref="ContextoSesionCliente"/> con los roles, permisos y capacidades configurados.</summary>
    public ContextoSesionCliente ConstruirContextoSesion()
    {
        IReadOnlyList<string> capacidades = _capacidades.Count > 0
            ? [.. _capacidades]
            : EvaluadorCapacidadesSesion.Calcular(_roles, _permisos);

        return new(new ResultadoInicioSesionCliente(
            Guid.CreateVersion7(),
            _usuarioId,
            _nombreUsuario,
            _tokenSesion,
            [.. _roles],
            [.. _permisos],
            capacidades));
    }

    /// <summary>Prepara una pantalla de escritura con usuario autenticado y permisos aplicados.</summary>
    public TPantalla PrepararPantalla<TPantalla>(TPantalla pantalla)
        where TPantalla : PantallaEscrituraViewModel
    {
        ArgumentNullException.ThrowIfNull(pantalla);
        var contexto = ConstruirContextoSesion();
        pantalla.CambiarUsuario(contexto.UsuarioId);
        pantalla.AplicarSesion(contexto);
        return pantalla;
    }
}
