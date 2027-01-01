using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;

namespace SICAFIN.Aplicacion.ControlAcceso;

/// <summary>Resultado de revalidación sin token ni credenciales.</summary>
public sealed record RespuestaDesbloquearSesion(bool Exito, ErrorDesbloqueoSesion? Error, int IntentosRestantes);

/// <summary>Error de revalidación independiente del dominio.</summary>
public sealed record ErrorDesbloqueoSesion(string Codigo, string Mensaje, bool EsTecnico);

/// <summary>Revalida la credencial de la sesión vigente sin crear otra sesión.</summary>
public sealed class ServicioDesbloquearSesion
{
    private const int LongitudMaximaClave = 256;
    private readonly IUnidadDeTrabajo _unidad;
    private readonly IUsuarioRepositorio _usuarios;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly IRepositorioDesbloqueoSesion _repositorio;
    private readonly IActividadDesbloqueoSesion _actividad;
    private readonly IDerivadorClaves _derivador;
    private readonly ISesion _sesion;
    private readonly TimeProvider _reloj;
    private readonly int _maxIntentos;
    private readonly TimeSpan _expiracionAbsoluta;

    /// <summary>Inicializa la revalidación con las políticas vigentes.</summary>
    public ServicioDesbloquearSesion(
        IUnidadDeTrabajo unidad, IUsuarioRepositorio usuarios, ISesionUsuarioRepositorio sesiones,
        IRepositorioDesbloqueoSesion repositorio, IActividadDesbloqueoSesion actividad,
        IDerivadorClaves derivador, ISesion sesion, TimeProvider reloj,
        int maxIntentosFallidos, int minutosExpiracionAbsoluta)
    {
        ArgumentNullException.ThrowIfNull(unidad);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(repositorio);
        ArgumentNullException.ThrowIfNull(actividad);
        ArgumentNullException.ThrowIfNull(derivador);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(reloj);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxIntentosFallidos, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(minutosExpiracionAbsoluta, 1);
        _unidad = unidad;
        _usuarios = usuarios;
        _sesiones = sesiones;
        _repositorio = repositorio;
        _actividad = actividad;
        _derivador = derivador;
        _sesion = sesion;
        _reloj = reloj;
        _maxIntentos = maxIntentosFallidos;
        _expiracionAbsoluta = TimeSpan.FromMinutes(minutosExpiracionAbsoluta);
    }

    private static ErrorDesbloqueoSesion ProyectarError(Error error) =>
        new(error.Codigo, error.Mensaje, error.Tipo == TipoError.Tecnico);

    private static Error CredencialesInvalidas() =>
        Error.Funcional("E-SEG-CREDENCIALES", "No se pudo desbloquear la sesión. Verifique sus credenciales.");

    private static RespuestaDesbloquearSesion SesionInvalida() =>
        new(false, ProyectarError(Error.Funcional("E-SEG-SESION-VENCIDA", "La sesión no está vigente; inicie sesión nuevamente.")), 0);

    /// <summary>Verifica la contraseña y renueva solo la actividad de la sesión vigente.</summary>
    public async Task<RespuestaDesbloquearSesion> Desbloquear(string clave, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(clave);
        if (!_sesion.Autenticada || _sesion.EsSistema ||
            _sesion.UsuarioId is not { } usuarioId || usuarioId == Guid.Empty ||
            _sesion.SesionId is not { } sesionId || sesionId == Guid.Empty ||
            string.IsNullOrWhiteSpace(_sesion.NombreUsuario))
        {
            return SesionInvalida();
        }

        var nombre = _sesion.NombreUsuario;
        using var ambitoSistema = _sesion.AmbitoSistema();
        var previo = await _usuarios.ObtenerPorNombreUsuario(nombre, ct).ConfigureAwait(false);
        if (previo is null || previo.UsuarioId != usuarioId || previo.EsCuentaTecnica ||
            previo.Estado != EstadoUsuario.Activo || previo.FechaBaja is not null)
        {
            return new(false, ProyectarError(CredencialesInvalidas()), 0);
        }

        // La derivación costosa ocurre fuera de BEGIN IMMEDIATE.
        var claveValida = clave.Length is > 0 and <= LongitudMaximaClave &&
            _derivador.Verificar(clave, previo.HashClave);

        var tx = await _unidad.Iniciar(ct).ConfigureAwait(false);
        var transferida = false;
        try
        {
            var usuario = await _usuarios.ObtenerPorNombreUsuario(tx, nombre, ct).ConfigureAwait(false);
            var sesion = await _repositorio.ObtenerSesionAbierta(tx, sesionId, ct).ConfigureAwait(false);
            if (usuario is null || usuario.UsuarioId != usuarioId || usuario.EsCuentaTecnica ||
                usuario.Estado != EstadoUsuario.Activo || usuario.FechaBaja is not null ||
                sesion is null || sesion.UsuarioId != usuarioId || !_actividad.EsActividadVigente(sesionId) ||
                sesion.InicioUtc > _reloj.GetUtcNow() ||
                _reloj.GetUtcNow() - sesion.InicioUtc >= _expiracionAbsoluta)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return SesionInvalida();
            }

            if (!string.Equals(usuario.HashClave, previo.HashClave, StringComparison.Ordinal))
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return new(false, ProyectarError(CredencialesInvalidas()), 0);
            }

            if (!claveValida)
            {
                var restantes = 0;
                transferida = true;
                var fallo = await _unidad.EjecutarSecuencialTrasRechazo<RespuestaDesbloquearSesion>(
                    tx, (secuencial, token) => IntentosSesion.RegistrarFalloOBloqueo<RespuestaDesbloquearSesion>(
                        _usuarios, _sesiones, _reloj, _maxIntentos, nombre, sesion.Ip, sesion.Dispositivo,
                        CredencialesInvalidas(), secuencial, token, n => restantes = n), ct).ConfigureAwait(false);
                var error = fallo.Error.Tipo == TipoError.Tecnico ? fallo.Error : CredencialesInvalidas();
                return new(false, ProyectarError(error), restantes);
            }

            // El desbloqueo no inserta EXITO: los fallos previos siguen contando.
            var fallos = await _sesiones.ContarIntentosFallidosRecientes(tx, usuarioId, ct).ConfigureAwait(false);
            if (_reloj.GetUtcNow() - sesion.InicioUtc >= _expiracionAbsoluta || !_actividad.RenovarActividad(sesionId))
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return SesionInvalida();
            }

            await tx.Deshacer(ct).ConfigureAwait(false);
            return new(true, null, Math.Max(0, _maxIntentos - fallos));
        }
        finally
        {
            if (!transferida)
            {
                await tx.DisposeAsync().ConfigureAwait(false);
            }
        }
    }
}
