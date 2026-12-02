using System.Data.Common;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

namespace SICAFIN.Aplicacion.D13;

/// <summary>
/// Acción administrativa permitida en <c>CU-D13.9 Desbloquear o dar de baja a un usuario</c>
/// (<c>SD-D13.9</c>, <c>ES-10</c>, <c>SCRUM-142</c>).
/// </summary>
public enum AccionAccesoUsuario
{
    /// <summary>Restablece un usuario bloqueado a estado <c>ACTIVO</c> (<c>CA-1</c>).</summary>
    Desbloquear = 1,

    /// <summary>Registra la baja definitiva de un usuario activo o bloqueado (<c>CA-1</c>, <c>CA-2</c>).</summary>
    DarDeBaja = 2,
}

/// <summary>Autorización viva del actor verificada dentro de la unidad de trabajo (ASVS 5.0 V8 / NIST AC-3).</summary>
public sealed record AutorizacionActorAcceso(
    bool UsuarioActivo,
    IReadOnlySet<string> Roles,
    IReadOnlySet<string> Permisos);

/// <summary>Puerto de persistencia específico para <c>CU-D13.9</c> dentro de <c>BEGIN IMMEDIATE</c>.</summary>
public interface IUsuarioAccesoRepositorio
{
    /// <summary>Obtiene la fecha operativa abierta actual (<c>ADR-036</c>).</summary>
    Task<DateOnly?> ObtenerFechaOperativaAbierta(ITransaccionUnidadDeTrabajo transaccion, CancellationToken ct = default);

    /// <summary>Consulta estado activo, roles y permisos vigentes del actor en <paramref name="fechaOperativa"/>.</summary>
    Task<AutorizacionActorAcceso> ObtenerAutorizacionActorEnFecha(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioId,
        DateOnly fechaOperativa,
        CancellationToken ct = default);

    /// <summary>Carga el agregado <see cref="Usuario"/> completo con sus asignaciones de rol.</summary>
    Task<Usuario?> ObtenerPorId(ITransaccionUnidadDeTrabajo transaccion, Guid usuarioId, CancellationToken ct = default);

    /// <summary>Verifica si el usuario objetivo mantiene vigente <paramref name="nombreRol"/> en <paramref name="fechaOperativa"/>.</summary>
    Task<bool> TieneRolVigenteEnFecha(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioId,
        string nombreRol,
        DateOnly fechaOperativa,
        CancellationToken ct = default);

    /// <summary>Cuenta cuántos otros usuarios activos distintos mantienen vigente <c>ADMINISTRADOR_SISTEMA</c>.</summary>
    Task<int> ContarOtrosAdministradoresActivos(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid excluirUsuarioId,
        DateOnly fechaOperativa,
        CancellationToken ct = default);

    /// <summary>Actualiza atómicamente <c>estado</c> y <c>fecha_baja</c> en <c>aud_usuario</c>.</summary>
    Task ActualizarEstadoYFechaBaja(
        ITransaccionUnidadDeTrabajo transaccion,
        Usuario usuario,
        CancellationToken ct = default);

    /// <summary>Persiste el cierre de vigencia de un rol asignado sin eliminar su historial.</summary>
    Task GuardarAsignacionRol(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioId,
        AsignacionRolUsuario asignacion,
        CancellationToken ct = default);

    /// <summary>Revoca las suplencias vigentes del usuario dado de baja respetando <c>fecha_cierre &gt;= desde</c>.</summary>
    Task<int> CerrarSuplenciasVigentes(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioId,
        Guid cerradoPor,
        DateOnly fechaCierre,
        CancellationToken ct = default);

    /// <summary>Cierra todas las sesiones exitosas abiertas del usuario al desbloquearlo o darlo de baja (ASVS 5.0 V7.4.2 / ADR-032).</summary>
    Task<int> CerrarSesionesActivas(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioId,
        DateTimeOffset finUtc,
        CancellationToken ct = default);

    /// <summary>Cuenta los intentos fallidos tras el último éxito o bloqueo en <c>aud_sesion_usuario</c>.</summary>
    Task<int> ContarIntentosFallidosRecientes(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioId,
        CancellationToken ct = default);
}

/// <summary>Comando para desbloquear o dar de baja a un usuario sin aceptar ni exponer contraseñas (<c>SCRUM-142</c>).</summary>
public sealed record GestionarAccesoUsuarioComando(
    Guid ComandoId,
    Guid UsuarioId,
    AccionAccesoUsuario Accion,
    DateOnly? FechaBaja = null);

/// <summary>
/// Proyección libre de dominio del resultado de <c>CU-D13.9</c> (ADR-034).
/// Por decisión de alcance del PO, el cambio obligatorio de clave en el siguiente ingreso
/// (Issue #60: columna <c>debe_cambiar_clave</c> y RPC <c>CambiarClave</c>) queda diferido a V2
/// sin alterar <c>database/**</c> en V1; <see cref="RequiereCambioClave"/> retorna <c>false</c>
/// en V1 conservando el campo del contrato para V2, y el desbloqueo revoca sesiones activas
/// para exigir una nueva autenticación.
/// </summary>
public sealed record AccesoUsuarioGestionadoDto(
    Guid UsuarioId,
    string NombreUsuario,
    string Accion,
    string Estado,
    DateOnly? FechaBaja,
    bool RequiereCambioClave,
    int IntentosFallidosActuales,
    int RolesCerrados,
    int SesionesCerradas,
    string HuellaComando);

/// <summary>
/// Caso de uso <c>CU-D13.9 Desbloquear o dar de baja a un usuario</c> (<c>SD-D13.9</c>, <c>ES-10</c>, <c>SCRUM-142</c>):
/// restablece a <c>ACTIVO</c> usuarios bloqueados reiniciando el contador de fallos y revocando sus sesiones activas
/// para exigir nueva autenticación (el cambio obligatorio de clave en el siguiente ingreso —Issue #60— fue diferido a V2
/// por decisión del PO sin alterar <c>database/**</c> en V1), o registra la baja definitiva cerrando roles vigentes,
/// suplencias y sesiones activas sin eliminar historial ni dejar el sistema sin administrador.
/// </summary>
public sealed class ServicioDesbloquearODarDeBajaAUnUsuario(
    IUnidadDeTrabajo unidadDeTrabajo,
    IUsuarioAccesoRepositorio usuarios,
    ISesion sesion,
    ITraductorErrores traductorErrores,
    TimeProvider reloj)
{
    private const string OperacionGestionarAcceso = "D13.GestionarAccesoUsuario";
    private const string TablaUsuario = "aud_usuario";

    private readonly IUnidadDeTrabajo _unidadDeTrabajo =
        unidadDeTrabajo ?? throw new ArgumentNullException(nameof(unidadDeTrabajo));
    private readonly IUsuarioAccesoRepositorio _usuarios =
        usuarios ?? throw new ArgumentNullException(nameof(usuarios));
    private readonly ISesion _sesion =
        sesion ?? throw new ArgumentNullException(nameof(sesion));
    private readonly ITraductorErrores _traductorErrores =
        traductorErrores ?? throw new ArgumentNullException(nameof(traductorErrores));
    private readonly TimeProvider _reloj =
        reloj ?? throw new ArgumentNullException(nameof(reloj));

    /// <summary>Ejecuta <c>CU-D13.9</c> bajo <c>BEGIN IMMEDIATE</c> con autorización viva, idempotencia y bitácora.</summary>
    public async Task<Resultado<AccesoUsuarioGestionadoDto>> GestionarAcceso(
        GestionarAccesoUsuarioComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarComandoYSesion(comando) is { EsFallo: true } entradaInvalida)
        {
            return entradaInvalida.Error;
        }

        var actorId = _sesion.UsuarioId!.Value;
        var huellaComando = CalcularHuellaComando(comando);
        var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
        try
        {
            var fechaOperativa = await _usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
            if (fechaOperativa is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(
                    CodigosError.Reg013,
                    "No existe una fecha operativa abierta para gestionar el acceso de usuarios.");
            }

            var autorizacion = await _usuarios.ObtenerAutorizacionActorEnFecha(
                tx,
                actorId,
                fechaOperativa.Value,
                ct).ConfigureAwait(false);
            if (!EsAdministradorAutorizado(autorizacion))
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(
                    "E-SEG-PERMISO-DENEGADO",
                    "Solo un administrador del sistema con permiso vigente puede desbloquear o dar de baja a un usuario.");
            }

            var previo = await tx.YaProcesado(
                comando.ComandoId,
                OperacionGestionarAcceso,
                TablaUsuario,
                ct).ConfigureAwait(false);
            if (previo.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return previo.Error;
            }

            if (previo.Valor is { } existente)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return ResolverIdempotencia(existente, comando, huellaComando);
            }

            var usuario = await _usuarios.ObtenerPorId(tx, comando.UsuarioId, ct).ConfigureAwait(false);
            if (usuario is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-SEG-USUARIO-NO-ENCONTRADO", "El usuario indicado no existe.");
            }

            var ejecucion = comando.Accion switch
            {
                AccionAccesoUsuario.Desbloquear => await EjecutarDesbloqueoAsync(
                    tx,
                    usuario,
                    autorizacion.Permisos,
                    huellaComando,
                    ct).ConfigureAwait(false),
                AccionAccesoUsuario.DarDeBaja => await EjecutarBajaAsync(
                    tx,
                    usuario,
                    actorId,
                    comando.FechaBaja ?? fechaOperativa.Value,
                    fechaOperativa.Value,
                    huellaComando,
                    ct).ConfigureAwait(false),
                _ => Error.Funcional("E-SEG-ACCION-INVALIDA", "La acción de acceso indicada no es válida."),
            };

            if (ejecucion.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return ejecucion.Error;
            }

            return await tx.Confirmar(
                comando.ComandoId,
                OperacionGestionarAcceso,
                TablaUsuario,
                usuario.UsuarioId.ToString("D"),
                ejecucion.Valor,
                ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
            return _traductorErrores.Traducir(ex);
        }
        finally
        {
            await tx.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Proyecta <see cref="GestionarAcceso"/> sin tipos de dominio para el adaptador gRPC (<c>ADR-034</c>).</summary>
    public async Task<RespuestaServicioD13<AccesoUsuarioGestionadoDto>> GestionarAccesoParaServicio(
        GestionarAccesoUsuarioComando comando,
        CancellationToken ct = default)
    {
        var resultado = await GestionarAcceso(comando, ct).ConfigureAwait(false);
        return resultado.EsExito
            ? new RespuestaServicioD13<AccesoUsuarioGestionadoDto>(true, resultado.Valor, null, null, false)
            : new RespuestaServicioD13<AccesoUsuarioGestionadoDto>(
                false,
                null,
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.Tipo == TipoError.Tecnico);
    }

    private async Task<Resultado<AccesoUsuarioGestionadoDto>> EjecutarDesbloqueoAsync(
        ITransaccionUnidadDeTrabajo tx,
        Usuario usuario,
        IReadOnlyCollection<string> permisosActor,
        string huellaComando,
        CancellationToken ct)
    {
        var desbloqueo = usuario.Desbloquear(permisosActor);
        if (desbloqueo.EsFallo)
        {
            return desbloqueo.Error;
        }

        await _usuarios.ActualizarEstadoYFechaBaja(tx, usuario, ct).ConfigureAwait(false);
        var sesionesCerradas = await _usuarios.CerrarSesionesActivas(
            tx,
            usuario.UsuarioId,
            _reloj.GetUtcNow(),
            ct).ConfigureAwait(false);
        var intentosFallidos = await _usuarios.ContarIntentosFallidosRecientes(tx, usuario.UsuarioId, ct).ConfigureAwait(false);

        return new AccesoUsuarioGestionadoDto(
            usuario.UsuarioId,
            usuario.NombreUsuario,
            "DESBLOQUEAR",
            usuario.EstadoComoTexto(),
            usuario.FechaBaja,
            // Decisión de alcance del PO (Issue #60 diferido a V2: columna debe_cambiar_clave + RPC CambiarClave):
            // en V1 retorna false conservando el campo del contrato para V2, y el usuario debe autenticarse de nuevo
            // al quedar revocadas sus sesiones activas.
            RequiereCambioClave: false,
            IntentosFallidosActuales: intentosFallidos,
            RolesCerrados: 0,
            SesionesCerradas: sesionesCerradas,
            HuellaComando: huellaComando);
    }

    private async Task<Resultado<AccesoUsuarioGestionadoDto>> EjecutarBajaAsync(
        ITransaccionUnidadDeTrabajo tx,
        Usuario usuario,
        Guid actorId,
        DateOnly fechaBajaEfectiva,
        DateOnly fechaOperativa,
        string huellaComando,
        CancellationToken ct)
    {
        var esAdminObjetivo = await _usuarios.TieneRolVigenteEnFecha(
            tx,
            usuario.UsuarioId,
            Rol.NombreAdministradorSistema,
            fechaOperativa,
            ct).ConfigureAwait(false);

        var esUnicoAdminActivo = false;
        if (esAdminObjetivo)
        {
            var otrosAdmins = await _usuarios.ContarOtrosAdministradoresActivos(
                tx,
                usuario.UsuarioId,
                fechaOperativa,
                ct).ConfigureAwait(false);
            esUnicoAdminActivo = otrosAdmins == 0;
        }

        var baja = usuario.DarDeBaja(fechaBajaEfectiva, fechaOperativa, esUnicoAdminActivo);
        if (baja.EsFallo)
        {
            return baja.Error;
        }

        await _usuarios.ActualizarEstadoYFechaBaja(tx, usuario, ct).ConfigureAwait(false);

        foreach (var asignacionCerrada in baja.Valor)
        {
            await _usuarios.GuardarAsignacionRol(tx, usuario.UsuarioId, asignacionCerrada, ct).ConfigureAwait(false);
        }

        // Revoca suplencias después de actualizar aud_usuario_rol para que trg_aud_usuario_rol__incompatible_update
        // conserve sr.estado = 'VIGENTE' al cerrar roles y trg_aud_suplencia_rol__cierre_atomico_rol no interfiera.
        await _usuarios.CerrarSuplenciasVigentes(tx, usuario.UsuarioId, actorId, fechaBajaEfectiva, ct).ConfigureAwait(false);

        var sesionesCerradas = await _usuarios.CerrarSesionesActivas(
            tx,
            usuario.UsuarioId,
            _reloj.GetUtcNow(),
            ct).ConfigureAwait(false);

        return new AccesoUsuarioGestionadoDto(
            usuario.UsuarioId,
            usuario.NombreUsuario,
            "DAR_DE_BAJA",
            usuario.EstadoComoTexto(),
            usuario.FechaBaja,
            RequiereCambioClave: false,
            IntentosFallidosActuales: 0,
            RolesCerrados: baja.Valor.Count,
            SesionesCerradas: sesionesCerradas,
            HuellaComando: huellaComando);
    }

    private Resultado ValidarComandoYSesion(GestionarAccesoUsuarioComando comando)
    {
        if (comando.ComandoId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
        }

        if (comando.UsuarioId == Guid.Empty)
        {
            return Error.Funcional("E-SEG-USUARIO-OBLIGATORIO", "El identificador del usuario objetivo es obligatorio.");
        }

        if (!Enum.IsDefined(comando.Accion))
        {
            return Error.Funcional("E-SEG-ACCION-INVALIDA", "La acción de acceso indicada no es válida.");
        }

        if (comando.Accion == AccionAccesoUsuario.Desbloquear && comando.FechaBaja is not null)
        {
            return Error.Funcional(
                "E-SEG-FECHA-BAJA-INVALIDA",
                "La fecha de baja no aplica cuando la acción es desbloquear usuario.");
        }

        if (!_sesion.Autenticada
            || _sesion.EsSistema
            || _sesion.UsuarioId is null
            || _sesion.UsuarioId.Value == Usuario.UsuarioSistemaId)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "Debe mantener una sesión humana autenticada y activa para ejecutar esta operación.");
        }

        return Resultado.Exito();
    }

    private static bool EsAdministradorAutorizado(AutorizacionActorAcceso autorizacion) =>
        autorizacion.UsuarioActivo
        && autorizacion.Roles.Contains(Rol.NombreAdministradorSistema)
        && !autorizacion.Roles.Contains(Rol.NombreAuditor)
        && autorizacion.Permisos.Contains(Usuario.PermisoDesbloquearODarDeBaja);

    private static string CalcularHuellaComando(GestionarAccesoUsuarioComando comando)
    {
        var carga = JsonSerializer.Serialize(new
        {
            usuarioId = comando.UsuarioId.ToString("D"),
            accion = comando.Accion.ToString(),
            fechaBaja = comando.FechaBaja?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        });
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(carga)));
    }

    private static Resultado<AccesoUsuarioGestionadoDto> ResolverIdempotencia(
        ComandoProcesado existente,
        GestionarAccesoUsuarioComando comando,
        string huellaComando)
    {
        var recuperado = existente.Como<AccesoUsuarioGestionadoDto>();
        if (recuperado.UsuarioId != comando.UsuarioId
            || !string.Equals(recuperado.HuellaComando, huellaComando, StringComparison.Ordinal))
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado para una gestión de acceso distinta.");
        }

        return recuperado;
    }
}
