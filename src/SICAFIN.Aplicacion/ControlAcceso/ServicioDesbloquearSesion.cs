using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;

namespace SICAFIN.Aplicacion.ControlAcceso;

/// <summary>Resultado de revalidación de sesión con token rotado opcional.</summary>
public sealed record RespuestaDesbloquearSesion(bool Exito, ErrorDesbloqueoSesion? Error, string? NuevoToken = null);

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
        new(false, ProyectarError(Error.Funcional("E-SEG-SESION-VENCIDA", "La sesión no está vigente; inicie sesión nuevamente.")));

    private static RespuestaDesbloquearSesion SesionRevocada() =>
        new(false, ProyectarError(Error.Funcional("E-SEG-SESION", "La sesión ya no está habilitada; inicie sesión nuevamente.")));

    /// <summary>Marca en el servidor la sesión autenticada actual como bloqueada por inactividad.</summary>
    public RespuestaDesbloquearSesion Bloquear()
    {
        if (!_sesion.Autenticada || _sesion.EsSistema ||
            _sesion.UsuarioId is not { } usuarioId || usuarioId == Guid.Empty ||
            _sesion.SesionId is not { } sesionId || sesionId == Guid.Empty)
        {
            return SesionInvalida();
        }

        return _actividad.MarcarBloqueada(sesionId)
            ? new(true, null)
            : SesionInvalida();
    }

    /// <summary>Verifica la contraseña, rota el token y renueva la actividad de la sesión vigente.</summary>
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
            _actividad.RevocarSesiones([sesionId]);
            return SesionRevocada();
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
            var ahora = _reloj.GetUtcNow();
            if (usuario is null || usuario.UsuarioId != usuarioId || usuario.EsCuentaTecnica ||
                usuario.Estado != EstadoUsuario.Activo || usuario.FechaBaja is not null ||
                sesion is null || sesion.UsuarioId != usuarioId || !_actividad.EsActividadVigente(sesionId) ||
                sesion.InicioUtc > ahora)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                _actividad.RevocarSesiones([sesionId]);
                return SesionRevocada();
            }

            if (ahora - sesion.InicioUtc > _expiracionAbsoluta)
            {
                await _repositorio.CerrarSesion(tx, sesionId, ahora, ct).ConfigureAwait(false);
                await tx.Confirmar(ct).ConfigureAwait(false);
                _actividad.RevocarSesiones([sesionId]);
                return SesionInvalida();
            }

            if (!string.Equals(usuario.HashClave, previo.HashClave, StringComparison.Ordinal))
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return new(false, ProyectarError(CredencialesInvalidas()));
            }

            if (!claveValida)
            {
                IReadOnlyList<Guid> sesionesCerradas = [];
                transferida = true;
                var fallo = await _unidad.EjecutarSecuencialTrasRechazo<RespuestaDesbloquearSesion>(
                    tx, (secuencial, token) => IntentosSesion.RegistrarFalloOBloqueo<RespuestaDesbloquearSesion>(
                        _usuarios, _sesiones, _reloj, _maxIntentos, nombre, sesion.Ip, sesion.Dispositivo,
                        CredencialesInvalidas(), secuencial, token,
                        informarRestantes: null,
                        repositorioSesiones: _repositorio,
                        informarSesionesCerradas: ids => sesionesCerradas = ids), ct).ConfigureAwait(false);
                if (sesionesCerradas.Count > 0)
                {
                    _actividad.RevocarSesiones(sesionesCerradas);
                }

                if (fallo.Error.Codigo == "E-SEG-USUARIO-BLOQUEADO")
                {
                    _actividad.RevocarSesiones([sesionId]);
                    return SesionRevocada();
                }

                var error = fallo.Error.Tipo == TipoError.Tecnico ? fallo.Error : CredencialesInvalidas();
                return new(false, ProyectarError(error));
            }

            var momentoRotacion = _reloj.GetUtcNow();
            if (momentoRotacion - sesion.InicioUtc > _expiracionAbsoluta)
            {
                await _repositorio.CerrarSesion(tx, sesionId, momentoRotacion, ct).ConfigureAwait(false);
                await tx.Confirmar(ct).ConfigureAwait(false);
                _actividad.RevocarSesiones([sesionId]);
                return SesionInvalida();
            }

            var nuevaSesionId = Guid.CreateVersion7();
            var nuevoToken = ServicioIniciarSesion.GenerarTokenOpaco(nuevaSesionId);
            var nuevaHuella = ServicioIniciarSesion.CalcularSha256Hex(nuevoToken);
            var creacion = SesionUsuario.CrearExitosa(
                nuevaSesionId, usuarioId, sesion.InicioUtc, sesion.Ip, sesion.Dispositivo, nuevaHuella);
            if (creacion.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return new(false, ProyectarError(creacion.Error));
            }

            await _repositorio.CerrarSesion(tx, sesionId, momentoRotacion, ct).ConfigureAwait(false);
            await _sesiones.Insertar(tx, creacion.Valor, ct).ConfigureAwait(false);
            var confirmado = await tx.Confirmar(ct).ConfigureAwait(false);
            if (confirmado.EsFallo)
            {
                return new(false, ProyectarError(confirmado.Error));
            }

            if (!_actividad.RotarActividad(sesionId, nuevaSesionId))
            {
                await using var txCompensacion = await _unidad.Iniciar(ct).ConfigureAwait(false);
                await _repositorio.CerrarSesion(txCompensacion, nuevaSesionId, _reloj.GetUtcNow(), ct).ConfigureAwait(false);
                _ = await txCompensacion.Confirmar(ct).ConfigureAwait(false);
                return SesionInvalida();
            }

            return new(true, null, nuevoToken);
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
