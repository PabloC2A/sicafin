using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Gobierno;


namespace SICAFIN.Aplicacion.ControlAcceso;

/// <summary>Comando de inicio de sesión interactivo.</summary>
public sealed record IniciarSesionComando(
    Guid ComandoId,
    string NombreUsuario,
    string Contrasenia,
    string Ip,
    string Dispositivo);

/// <summary>
/// Resultado de autenticación entregando el token opaco una sola vez sobre TLS cuando se abre la
/// sesión (<see cref="TokenSesion"/> es <c>null</c> al recuperar una respuesta idempotente previa).
/// </summary>
public sealed record SesionIniciada(
    Guid SesionUsuarioId,
    Guid UsuarioId,
    string NombreUsuario,
    string? TokenSesion,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permisos,
    DateTimeOffset InicioUtc,
    IReadOnlyList<string> Capacidades);

/// <summary>Respuesta libre de tipos de dominio para adaptadores externos de transporte.</summary>
public sealed record RespuestaIniciarSesion(
    bool Exito,
    SesionIniciada? Sesion,
    string? CodigoError,
    string? MensajeError,
    bool EsErrorTecnico);

/// <summary>
/// Carga serializada en <c>aud_comando_procesado</c>; omite intencionalmente el token en claro para
/// cumplir e idempotencia.
/// </summary>
internal sealed record SesionIniciadaPersistida(
    Guid SesionUsuarioId,
    Guid UsuarioId,
    string NombreUsuario,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permisos,
    DateTimeOffset InicioUtc,
    IReadOnlyList<string>? Capacidades = null);

/// <summary>
/// Caso de uso Iniciar sesión: valida usuario
/// humano activo con Argon2id, registra fallos y bloqueos secuencialmente tras rechazo, emite token
/// opaco de 256 bits y devuelve roles y permisos vigentes para el menú.
/// </summary>
public sealed class ServicioIniciarSesion
{
    private const string OperacionIdempotencia = "D13.IniciarSesion";
    private const string EntidadTablaIdempotencia = "aud_sesion_usuario";
    private const int LongitudMaximaNombreUsuario = 50;
    private const int LongitudMaximaContrasenia = 256;
    private const string HashFicticioPhc =
        "$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IUsuarioRepositorio _usuarios;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly IDerivadorClaves _derivadorClaves;
    private readonly ISesion _sesion;
    private readonly TimeProvider _reloj;
    private readonly int _maxIntentosFallidos;
    private readonly ICapacidadInstitucionalRepositorio? _capacidadesInstitucionales;

    /// <summary>Inicializa el servicio de inicio de sesión.</summary>
    public ServicioIniciarSesion(
        IUnidadDeTrabajo unidadDeTrabajo,
        IUsuarioRepositorio usuarios,
        ISesionUsuarioRepositorio sesiones,
        IDerivadorClaves derivadorClaves,
        ISesion sesion,
        TimeProvider reloj,
        int maxIntentosFallidos = 5,
        ICapacidadInstitucionalRepositorio? capacidadesInstitucionales = null)
    {
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(derivadorClaves);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(reloj);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxIntentosFallidos, 1);

        _unidadDeTrabajo = unidadDeTrabajo;
        _usuarios = usuarios;
        _sesiones = sesiones;
        _derivadorClaves = derivadorClaves;
        _sesion = sesion;
        _reloj = reloj;
        _maxIntentosFallidos = maxIntentosFallidos;
        _capacidadesInstitucionales = capacidadesInstitucionales;
    }

    /// <summary>
    /// Ejecuta el caso de uso devolviendo una respuesta libre de tipos de dominio para adaptadores
    /// de transporte sin acoplar <c>SICAFIN.Servicio</c> con <c>SICAFIN.Dominio</c>.
    /// </summary>
    public async Task<RespuestaIniciarSesion> IniciarSesionParaServicio(
        IniciarSesionComando comando,
        CancellationToken ct = default)
    {
        var resultado = await IniciarSesion(comando, ct).ConfigureAwait(false);
        return resultado.EsExito
            ? new RespuestaIniciarSesion(true, resultado.Valor, null, null, false)
            : new RespuestaIniciarSesion(
                false,
                null,
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.Tipo == TipoError.Tecnico);
    }

    /// <summary>
    /// Ejecuta el flujo principal de autenticación (<c>ServicioIniciarSesion.iniciarSesion</c>).
    /// </summary>
    public async Task<Resultado<SesionIniciada>> IniciarSesion(
        IniciarSesionComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (comando.ComandoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(comando.NombreUsuario)
            || string.IsNullOrEmpty(comando.Contrasenia)
            || comando.NombreUsuario.Trim().Length > LongitudMaximaNombreUsuario
            || comando.Contrasenia.Length > LongitudMaximaContrasenia)
        {
            return Error.Funcional(
                "E-SEG-CREDENCIALES",
                "Debe ingresar el nombre de usuario y la contraseña.");
        }

        if (string.IsNullOrWhiteSpace(comando.Ip) || comando.Ip.Trim().Length > 45
            || string.IsNullOrWhiteSpace(comando.Dispositivo) || comando.Dispositivo.Trim().Length > 2000)
        {
            return Error.Funcional(
                "E-SEG-DATOS-SESION",
                "La dirección IP y la identificación del dispositivo de origen son obligatorias.");
        }

        using var ambitoSistema = _sesion.AmbitoSistema();

        // Lectura previa y verificación Argon2id fuera de BEGIN IMMEDIATE para no retener el
        // bloqueo global de escritor único durante el cálculo KDF (~50-100 ms).
        var previoSinBloqueo = await _unidadDeTrabajo.YaProcesado(
            comando.ComandoId,
            OperacionIdempotencia,
            ct).ConfigureAwait(false);
        if (previoSinBloqueo.EsFallo)
        {
            return previoSinBloqueo.Error;
        }

        if (previoSinBloqueo.Valor is { } existenteSinBloqueo)
        {
            return ResolverIdempotencia(existenteSinBloqueo, comando.NombreUsuario);
        }

        for (var intento = 0; intento < 2; intento++)
        {
            var usuarioPrevio = await _usuarios.ObtenerPorNombreUsuario(comando.NombreUsuario, ct).ConfigureAwait(false);
            if (usuarioPrevio is null)
            {
                _ = _derivadorClaves.Verificar(comando.Contrasenia, HashFicticioPhc);
                return Error.Funcional(
                    "E-SEG-CREDENCIALES",
                    "El usuario o la contraseña ingresados no son válidos.");
            }

            if (usuarioPrevio.EsCuentaTecnica || usuarioPrevio.Estado != EstadoUsuario.Activo || usuarioPrevio.FechaBaja is not null)
            {
                return usuarioPrevio.IniciarSesion(claveValida: false).Error;
            }

            var claveValidaPrevia = _derivadorClaves.Verificar(comando.Contrasenia, usuarioPrevio.HashClave);

            var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var propiedadTransferida = false;
            try
            {
                var previo = await tx.YaProcesado(
                    comando.ComandoId,
                    OperacionIdempotencia,
                    EntidadTablaIdempotencia,
                    ct).ConfigureAwait(false);
                if (previo.EsFallo)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return previo.Error;
                }

                if (previo.Valor is { } existente)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return ResolverIdempotencia(existente, comando.NombreUsuario);
                }

                var usuario = await _usuarios.ObtenerPorNombreUsuario(tx, comando.NombreUsuario, ct).ConfigureAwait(false);
                if (usuario is null)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return Error.Funcional(
                        "E-SEG-CREDENCIALES",
                        "El usuario o la contraseña ingresados no son válidos.");
                }

                var puedeVerificarClave = !usuario.EsCuentaTecnica
                    && usuario.Estado == EstadoUsuario.Activo
                    && usuario.FechaBaja is null;

                // Si el hash cambió entre la lectura previa y BEGIN IMMEDIATE, revertir y reintentar
                // fuera del bloqueo de escritura para no ejecutar Argon2id dentro de la transacción.
                if (puedeVerificarClave && !string.Equals(usuario.HashClave, usuarioPrevio.HashClave, StringComparison.Ordinal))
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    continue;
                }

                var validacion = usuario.IniciarSesion(puedeVerificarClave && claveValidaPrevia);
                if (validacion.EsFallo)
                {
                    if (!string.Equals(validacion.Error.Codigo, "E-SEG-CREDENCIALES", StringComparison.Ordinal))
                    {
                        await tx.Deshacer(ct).ConfigureAwait(false);
                        return validacion.Error;
                    }

                    propiedadTransferida = true;
                    return await _unidadDeTrabajo.EjecutarSecuencialTrasRechazo(
                        tx,
                        (txSecuencial, ctSecuencial) => RegistrarFalloOBloqueo(comando, validacion.Error, txSecuencial, ctSecuencial),
                        ct).ConfigureAwait(false);
                }

                var sesionId = Guid.CreateVersion7();
                var tokenOpaco = GenerarTokenOpaco(sesionId);
                var huellaToken = CalcularSha256Hex(tokenOpaco);
                var inicioUtc = _reloj.GetUtcNow();

                var creacion = SesionUsuario.CrearExitosa(
                    sesionId,
                    usuario.UsuarioId,
                    inicioUtc,
                    comando.Ip,
                    comando.Dispositivo,
                    huellaToken);
                if (creacion.EsFallo)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return creacion.Error;
                }

                await _sesiones.Insertar(tx, creacion.Valor, ct).ConfigureAwait(false);
                var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, usuario.UsuarioId, ct).ConfigureAwait(false);
                var capacidadesBase = EvaluadorCapacidadesSesion.Calcular(rolesYPermisos.Roles, rolesYPermisos.Permisos);
                var fechaInstitucional = DateOnly.FromDateTime(inicioUtc.ToOffset(TimeSpan.FromHours(-5)).DateTime);
                var capacidades = _capacidadesInstitucionales is null
                    ? capacidadesBase
                    : EvaluadorCapacidadInstitucional.FiltrarCapacidadesSesion(
                        capacidadesBase,
                        await _capacidadesInstitucionales.ListarTodas(ct).ConfigureAwait(false),
                        fechaInstitucional);

                var persistida = new SesionIniciadaPersistida(
                    sesionId,
                    usuario.UsuarioId,
                    usuario.NombreUsuario,
                    rolesYPermisos.Roles,
                    rolesYPermisos.Permisos,
                    inicioUtc,
                    capacidades);

                var confirmacion = await tx.Confirmar(
                    comando.ComandoId,
                    OperacionIdempotencia,
                    EntidadTablaIdempotencia,
                    sesionId.ToString("D"),
                    persistida,
                    ct).ConfigureAwait(false);

                if (confirmacion.EsFallo)
                {
                    return confirmacion.Error;
                }

                var emitidaOriginalmente = confirmacion.Valor.SesionUsuarioId == sesionId;
                return new SesionIniciada(
                    confirmacion.Valor.SesionUsuarioId,
                    confirmacion.Valor.UsuarioId,
                    confirmacion.Valor.NombreUsuario,
                    emitidaOriginalmente ? tokenOpaco : null,
                    confirmacion.Valor.Roles,
                    confirmacion.Valor.Permisos,
                    confirmacion.Valor.InicioUtc,
                    confirmacion.Valor.Capacidades ?? capacidades);
            }
            finally
            {
                if (!propiedadTransferida)
                {
                    await tx.DisposeAsync().ConfigureAwait(false);
                }
            }
        }

        return Error.Tecnico(
            "E-SEG-CONCURRENCIA-CLAVE",
            "La credencial cambió de forma concurrente; intente iniciar sesión nuevamente.");
    }

    private static Resultado<SesionIniciada> ResolverIdempotencia(
        ComandoProcesado existente,
        string nombreUsuarioSolicitado)
    {
        var recuperado = existente.Como<SesionIniciadaPersistida>();
        if (!string.Equals(recuperado.NombreUsuario, nombreUsuarioSolicitado.Trim(), StringComparison.Ordinal))
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado para un usuario distinto.");
        }

        var capacidades = recuperado.Capacidades
            ?? EvaluadorCapacidadesSesion.Calcular(recuperado.Roles, recuperado.Permisos);

        return new SesionIniciada(
            recuperado.SesionUsuarioId,
            recuperado.UsuarioId,
            recuperado.NombreUsuario,
            TokenSesion: null,
            recuperado.Roles,
            recuperado.Permisos,
            recuperado.InicioUtc,
            capacidades);
    }

    private async Task<Resultado<SesionIniciada>> RegistrarFalloOBloqueo(
        IniciarSesionComando comando,
        Error errorCredenciales,
        ITransaccionUnidadDeTrabajo txSecuencial,
        CancellationToken ctSecuencial)
    {
        var usuarioActual = await _usuarios.ObtenerPorNombreUsuario(
            txSecuencial,
            comando.NombreUsuario,
            ctSecuencial).ConfigureAwait(false);
        if (usuarioActual is null)
        {
            await txSecuencial.Deshacer(ctSecuencial).ConfigureAwait(false);
            return errorCredenciales;
        }

        if (usuarioActual.EsCuentaTecnica || usuarioActual.Estado != EstadoUsuario.Activo || usuarioActual.FechaBaja is not null)
        {
            await txSecuencial.Deshacer(ctSecuencial).ConfigureAwait(false);
            return usuarioActual.IniciarSesion(claveValida: false).Error;
        }

        var fallosPrevios = await _sesiones.ContarIntentosFallidosRecientes(
            txSecuencial,
            usuarioActual.UsuarioId,
            ctSecuencial).ConfigureAwait(false);

        var ahora = _reloj.GetUtcNow();
        var eventoId = Guid.CreateVersion7();

        if (fallosPrevios + 1 >= _maxIntentosFallidos)
        {
            var bloqueo = usuarioActual.Bloquear();
            if (bloqueo.EsFallo)
            {
                await txSecuencial.Deshacer(ctSecuencial).ConfigureAwait(false);
                return bloqueo.Error;
            }

            await _usuarios.ActualizarEstado(txSecuencial, usuarioActual, ctSecuencial).ConfigureAwait(false);
            var sesionBloqueo = SesionUsuario.CrearBloqueo(eventoId, usuarioActual.UsuarioId, ahora, comando.Ip, comando.Dispositivo);
            if (sesionBloqueo.EsFallo)
            {
                await txSecuencial.Deshacer(ctSecuencial).ConfigureAwait(false);
                return sesionBloqueo.Error;
            }

            await _sesiones.Insertar(txSecuencial, sesionBloqueo.Valor, ctSecuencial).ConfigureAwait(false);
            var confirmadoBloqueo = await txSecuencial.Confirmar(ctSecuencial).ConfigureAwait(false);
            if (confirmadoBloqueo.EsFallo)
            {
                return confirmadoBloqueo.Error;
            }

            return Error.Funcional(
                "E-SEG-USUARIO-BLOQUEADO",
                "El usuario fue bloqueado tras superar el número máximo de intentos fallidos.");
        }

        var sesionFallo = SesionUsuario.CrearFallida(eventoId, usuarioActual.UsuarioId, ahora, comando.Ip, comando.Dispositivo);
        if (sesionFallo.EsFallo)
        {
            await txSecuencial.Deshacer(ctSecuencial).ConfigureAwait(false);
            return sesionFallo.Error;
        }

        await _sesiones.Insertar(txSecuencial, sesionFallo.Valor, ctSecuencial).ConfigureAwait(false);
        var confirmadoFallo = await txSecuencial.Confirmar(ctSecuencial).ConfigureAwait(false);
        return confirmadoFallo.EsFallo ? confirmadoFallo.Error : errorCredenciales;
    }

    private static string GenerarTokenOpaco(Guid sesionId)
    {
        string token;
        var sesionTexto = sesionId.ToString("D");
        do
        {
            token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        }
        while (string.Equals(token, sesionTexto, StringComparison.OrdinalIgnoreCase));

        return token;
    }

    private static string CalcularSha256Hex(string token) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
