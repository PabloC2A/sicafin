using System.Data.Common;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Gobierno;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Institucion;


namespace SICAFIN.Aplicacion.D4;

/// <summary>Puerto de lectura del grupo y su catálogo de requisitos (<c>reg_grupo_caja</c>, <c>reg_requisito_cargo</c>).</summary>
public interface IGrupoCajaRepositorio
{
    /// <summary>Obtiene un grupo por identificador.</summary>
    Task<Resultado<GrupoCaja?>> Obtener(Guid grupoId, CancellationToken ct = default);

    /// <summary>Obtiene el grupo vigente actual de la caja según el último corte o el grupo inicial <c>G1</c>.</summary>
    Task<Resultado<GrupoCaja?>> ObtenerVigente(ITransaccionUnidadDeTrabajo transaccion, CancellationToken ct = default);

    /// <summary>Obtiene un requisito de cargo por identificador dentro de la transacción activa.</summary>
    Task<Resultado<RequisitoCargo?>> ObtenerRequisitoPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid requisitoId,
        CancellationToken ct = default);
}

/// <summary>Proyección de un requisito normativo de cargo para fronteras de transporte.</summary>
public sealed record RequisitoCargoDto(
    Guid RequisitoId,
    string CargoNormativo,
    string Requisito,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta);

/// <summary>Estado de composición de vocales principales y suplentes frente al grupo vigente.</summary>
public sealed record ComposicionOrganoDto(
    bool Evaluable,
    bool Cumple,
    int Exigidos,
    int Principales,
    int Suplentes);

/// <summary>Consulta integral de requisitos vigentes, pendientes y composición del órgano para un dignatario.</summary>
public sealed record RequisitosDignatarioDto(
    Guid DignatarioId,
    Guid OrganoId,
    string TipoOrgano,
    string CargoDignatario,
    Guid GrupoId,
    string CodigoGrupo,
    DateOnly FechaOperativa,
    IReadOnlyList<RequisitoCargoDto> RequisitosVigentes,
    IReadOnlyList<RequisitoCargoDto> RequisitosPendientes,
    ComposicionOrganoDto ComposicionOrgano);

/// <summary>Datos del respaldo documental digital que sustenta la verificación de un requisito.</summary>
public sealed record RespaldoRequisitoEntrada(
    string NombreArchivo,
    string Clasificacion,
    ReadOnlyMemory<byte> Contenido,
    Guid PoliticaRetencionId,
    string? HuellaSha256Esperada = null,
    long? TamanoBytesDeclarado = null,
    DateOnly? ConservarHasta = null);

/// <summary>Comando para registrar la verificación de un requisito de cargo con su respaldo (<c>CU-D4.2</c>).</summary>
public sealed record VerificarRequisitoComando(
    Guid ComandoId,
    Guid DignatarioId,
    Guid RequisitoId,
    bool Cumple,
    string? Observacion,
    RespaldoRequisitoEntrada Respaldo);

/// <summary>Resultado persistido de la verificación junto con pendientes y composición actualizados.</summary>
public sealed record VerificacionRequisitoDto(
    Guid VerificacionId,
    Guid DignatarioId,
    Guid RequisitoId,
    Guid GrupoId,
    string CodigoGrupo,
    DateOnly Fecha,
    bool Cumple,
    Guid ArchivoId,
    string NombreArchivoRespaldo,
    string ClasificacionRespaldo,
    Guid PoliticaRetencionId,
    DateOnly? ConservarHastaRespaldo,
    string HuellaRespaldoSha256,
    long TamanoRespaldoBytes,
    Guid ResponsableId,
    string? Observacion,
    IReadOnlyList<RequisitoCargoDto> RequisitosPendientes,
    ComposicionOrganoDto ComposicionOrgano);

/// <summary>
/// Caso de uso <c>CU-D4.2 Verificar requisitos del cargo</c> (<c>SCRUM-107</c>):
/// consulta requisitos vigentes y pendientes por grupo actual, archiva respaldos de evidencia,
/// registra verificaciones exigiendo observación en <c>NO_CUMPLE</c> y evalúa la composición del órgano.
/// </summary>
public sealed class ServicioVerificarRequisitosDelCargo
{
    /// <summary>Permiso RBAC requerido en <c>aud_rol_permiso</c> para ejecutar <c>CU-D4.2</c>.</summary>
    public const string PermisoVerificarRequisitosDelCargo = "d4.verificar_requisitos_del_cargo";

    private const string OperacionVerificarRequisito = "D4.VerificarRequisito";
    private const string TablaVerificacion = "gob_verificacion_requisito";
    private const string RolSecretario = "SECRETARIO";
    private const string RolAuditor = "AUDITOR";

    private readonly EjecutorComandoIdempotente? _ejecutor;
    private readonly IUnidadDeTrabajo? _unidadDeTrabajo;
    private readonly ITraductorErrores? _traductorErrores;
    private readonly IVerificacionRequisitoRepositorio? _verificaciones;
    private readonly IGrupoCajaRepositorio _grupos;
    private readonly IArchivoDigitalRepositorio? _archivos;
    private readonly IAlmacenArchivoDigital? _almacen;
    private readonly IUsuarioAccesoRepositorio? _usuarios;
    private readonly ISesionUsuarioRepositorio? _sesiones;
    private readonly ISesion? _sesion;
    private readonly TimeProvider _reloj;

    /// <summary>Inicializa el servicio completo de verificación de requisitos del cargo (<c>SCRUM-107</c>).</summary>
    public ServicioVerificarRequisitosDelCargo(
        EjecutorComandoIdempotente ejecutor,
        IUnidadDeTrabajo unidadDeTrabajo,
        ITraductorErrores traductorErrores,
        IVerificacionRequisitoRepositorio verificaciones,
        IGrupoCajaRepositorio grupos,
        IArchivoDigitalRepositorio archivos,
        IAlmacenArchivoDigital? almacen,
        IUsuarioAccesoRepositorio usuarios,
        ISesionUsuarioRepositorio sesiones,
        ISesion sesion,
        TimeProvider reloj)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(traductorErrores);
        ArgumentNullException.ThrowIfNull(verificaciones);
        ArgumentNullException.ThrowIfNull(grupos);
        ArgumentNullException.ThrowIfNull(archivos);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(reloj);

        _ejecutor = ejecutor;
        _unidadDeTrabajo = unidadDeTrabajo;
        _traductorErrores = traductorErrores;
        _verificaciones = verificaciones;
        _grupos = grupos;
        _archivos = archivos;
        _almacen = almacen;
        _usuarios = usuarios;
        _sesiones = sesiones;
        _sesion = sesion;
        _reloj = reloj;
    }

    /// <summary>Constructor acotado para pruebas unitarias de consulta de catálogo por grupo.</summary>
    internal ServicioVerificarRequisitosDelCargo(IGrupoCajaRepositorio repositorio)
    {
        ArgumentNullException.ThrowIfNull(repositorio);
        _grupos = repositorio;
        _reloj = TimeProvider.System;
    }

    /// <summary>Consulta los requisitos aplicables en la fecha indicada para un grupo y cargo normativo.</summary>
    public async Task<Resultado<IReadOnlyList<RequisitoCargo>>> ConsultarRequisitos(
        Guid grupoId,
        string cargo,
        DateOnly fecha,
        CancellationToken ct = default)
    {
        if (grupoId == Guid.Empty || cargo is not ("VOCAL" or "REPRESENTANTE_LEGAL") || fecha == default)
        {
            return Error.Funcional("E-GOB-CONSULTA", "Los datos de consulta no son válidos.");
        }

        var resultado = await _grupos.Obtener(grupoId, ct).ConfigureAwait(false);
        if (resultado.EsFallo)
        {
            return resultado.Error;
        }

        return resultado.Valor is { } grupo
            ? Resultado<IReadOnlyList<RequisitoCargo>>.Exito(grupo.Requisitos(cargo, fecha))
            : Error.Funcional("E-GOB-GRUPO", "El grupo de caja no existe.");
    }

    /// <summary>Consulta requisitos vigentes, pendientes y composición del órgano para el dignatario indicado.</summary>
    public async Task<RespuestaAplicacion<RequisitosDignatarioDto>> ConsultarRequisitosDignatarioParaServicio(
        Guid dignatarioId,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await ConsultarRequisitosDignatario(dignatarioId, ct).ConfigureAwait(false));

    /// <summary>Consulta requisitos vigentes, pendientes y composición del órgano para el dignatario indicado.</summary>
    public async Task<Resultado<RequisitosDignatarioDto>> ConsultarRequisitosDignatario(
        Guid dignatarioId,
        CancellationToken ct = default)
    {
        var actor = ValidarSesionActiva();
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (dignatarioId == Guid.Empty)
        {
            return Error.Funcional("E-GOB-DIGNATARIO", "El identificador del dignatario es obligatorio.");
        }

        var verificaciones = _verificaciones ?? throw new InvalidOperationException("El repositorio de verificaciones no está configurado.");
        var unidadDeTrabajo = _unidadDeTrabajo ?? throw new InvalidOperationException("La unidad de trabajo no está configurada.");
        var traductor = _traductorErrores ?? throw new InvalidOperationException("El traductor de errores no está configurado.");

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);

            var permiso = await AutorizarActorEnTransaccionAsync(tx, actor.Valor, ct).ConfigureAwait(false);
            if (permiso.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return permiso.Error;
            }

            var fechaOperativa = await verificaciones.ObtenerFechaOperativa(tx, soloAbierta: false, ct).ConfigureAwait(false);
            if (!fechaOperativa.HasValue)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(
                    "E-OP-FECHA-NO-ABIERTA",
                    "No existe una fecha operativa vigente para consultar requisitos del cargo.");
            }

            var dignatarioCtx = await verificaciones.ObtenerDignatario(tx, dignatarioId, ct).ConfigureAwait(false);
            if (dignatarioCtx is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-GOB-DIGNATARIO-NO-ENCONTRADO", "El dignatario indicado no existe.");
            }

            if (!dignatarioCtx.EnFunciones)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(
                    "E-GOB-DIGNATARIO-CESADO",
                    "El dignatario ya cesó en sus funciones y no tiene requisitos activos por verificar.");
            }

            var grupoRes = await _grupos.ObtenerVigente(tx, ct).ConfigureAwait(false);
            if (grupoRes.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return grupoRes.Error;
            }

            if (grupoRes.Valor is not { } grupo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-GOB-GRUPO", "No existe un grupo de caja vigente configurado.");
            }

            var dignatario = dignatarioCtx.Dignatario;
            var cargoNormativo = dignatario.CargoRequisitoAplicable();
            var vigentes = cargoNormativo is null
                ? []
                : grupo.Requisitos(cargoNormativo, fechaOperativa.Value);

            var historial = await verificaciones.ListarPorDignatario(tx, dignatarioId, ct).ConfigureAwait(false);
            var pendientes = VerificadorRequisitosCargo.Pendientes(dignatario, grupo, fechaOperativa.Value, historial);
            var conteo = await verificaciones.ContarComposicionOrgano(tx, dignatario.Organo.OrganoId, ct).ConfigureAwait(false);
            var composicion = VerificadorRequisitosCargo.EvaluarComposicion(
                dignatario.Organo,
                grupo,
                conteo.Principales,
                conteo.Suplentes);

            await tx.Deshacer(ct).ConfigureAwait(false);

            return new RequisitosDignatarioDto(
                dignatario.DignatarioId,
                dignatario.Organo.OrganoId,
                dignatario.Organo.TipoComoTexto(),
                dignatario.Cargo,
                grupo.GrupoId,
                grupo.Codigo,
                fechaOperativa.Value,
                MapearRequisitos(vigentes),
                MapearRequisitos(pendientes),
                MapearComposicion(composicion));
        }
        catch (DbException ex)
        {
            return traductor.Traducir(ex);
        }
    }

    /// <summary>
    /// Registra de forma transaccional e idempotente la verificación de un requisito de cargo con
    /// respaldo documental y evaluación de composición del órgano (<c>CU-D4.2</c>).
    /// </summary>
    public async Task<RespuestaAplicacion<VerificacionRequisitoDto>> VerificarRequisitoParaServicio(
        VerificarRequisitoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionActiva();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<VerificacionRequisitoDto>(
                actor.Error.Codigo,
                actor.Error.Mensaje,
                actor.Error.Tipo == TipoError.Tecnico);
        }

        var ejecutor = _ejecutor ?? throw new InvalidOperationException("El ejecutor de comandos idempotentes no está configurado.");
        var estrategia = new EstrategiaVerificacionRequisito(this, comando, actor.Valor);

        RespuestaAplicacion<VerificacionRequisitoDto> respuesta;
        try
        {
            respuesta = await ejecutor.EjecutarParaServicio(estrategia, ct).ConfigureAwait(false);
        }
        catch (Exception)
        {
            await LimpiarArchivoHuerfanoAsync(estrategia.ArchivoGuardadoId).ConfigureAwait(false);
            throw;
        }

        if (respuesta.EsFallo && estrategia.ArchivoGuardadoId is { } archivoHuerfanoId)
        {
            await LimpiarArchivoHuerfanoAsync(archivoHuerfanoId).ConfigureAwait(false);
        }

        return respuesta;
    }

    /// <summary>Registra la verificación de un requisito de cargo devolviendo <see cref="Resultado{T}"/>.</summary>
    public async Task<Resultado<VerificacionRequisitoDto>> VerificarRequisito(
        VerificarRequisitoComando comando,
        CancellationToken ct = default)
    {
        var respuesta = await VerificarRequisitoParaServicio(comando, ct).ConfigureAwait(false);
        if (respuesta.Exito)
        {
            return respuesta.Datos!;
        }

        return respuesta.Error.EsTecnico
            ? Error.Tecnico(respuesta.Error.Codigo, respuesta.Error.Mensaje)
            : Error.Funcional(respuesta.Error.Codigo, respuesta.Error.Mensaje);
    }

    private Resultado<Guid> ValidarSesionActiva() =>
        _sesion is null || !_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { } actorId || actorId == Guid.Empty
            ? Error.Funcional(
                "E-SEG-SESION",
                "Debe iniciar sesión con un usuario válido para verificar requisitos del cargo.")
            : actorId;

    private async Task<Resultado> AutorizarActorEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var usuarios = _usuarios ?? throw new InvalidOperationException("El repositorio de usuarios no está configurado.");
        var sesiones = _sesiones ?? throw new InvalidOperationException("El repositorio de sesiones no está configurado.");

        var usuario = await usuarios.ObtenerPorId(tx, actorId, ct).ConfigureAwait(false);
        if (usuario is null || usuario.Estado != EstadoUsuario.Activo)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "El usuario de la sesión no se encuentra activo para verificar requisitos del cargo.");
        }

        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (rolesYPermisos.Roles.Contains(RolAuditor, StringComparer.Ordinal)
            && !rolesYPermisos.Roles.Contains(RolSecretario, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-AUDITOR-SOLO-LECTURA",
                "El rol Auditor tiene acceso de solo lectura y no puede registrar verificaciones de requisitos.");
        }

        if (!rolesYPermisos.Roles.Contains(RolSecretario, StringComparer.Ordinal)
            || !rolesYPermisos.Permisos.Contains(PermisoVerificarRequisitosDelCargo, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un Secretario vigente con el permiso d4.verificar_requisitos_del_cargo puede ejecutar esta acción.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<VerificacionRequisitoDto>>> PersistirVerificacionAsync(
        ITransaccionUnidadDeTrabajo tx,
        VerificarRequisitoComando comando,
        Guid actorId,
        Action<Guid> registrarArchivoGuardado,
        CancellationToken ct)
    {
        if (comando.DignatarioId == Guid.Empty || comando.RequisitoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-GOB-VERIFICACION",
                "El identificador del dignatario y del requisito son obligatorios.");
        }

        var observacion = NormalizarObservacion(comando.Observacion);
        var validacionObs = VerificadorRequisitosCargo.ValidarObservacion(comando.Cumple, observacion);
        if (validacionObs.EsFallo)
        {
            return validacionObs.Error;
        }

        if (comando.Respaldo is null)
        {
            return Error.Funcional(
                "E-GOB-RESPALDO-REQUERIDO",
                "Debe adjuntar el respaldo documental de la verificación del requisito.");
        }

        var ahoraUtc = _reloj.GetUtcNow().ToUniversalTime();
        var archivoRes = ConstruirRespaldo(Guid.CreateVersion7(), comando.Respaldo, ahoraUtc, actorId);
        if (archivoRes.EsFallo)
        {
            return archivoRes.Error;
        }

        if (_almacen is null)
        {
            return Error.Tecnico(
                "E-CMP-ALMACEN-NO-CONFIGURADO",
                "El almacén binario de archivos digitales no está configurado en el servicio.");
        }

        var verificaciones = _verificaciones ?? throw new InvalidOperationException("El repositorio de verificaciones no está configurado.");
        var archivos = _archivos ?? throw new InvalidOperationException("El repositorio de archivos digitales no está configurado.");

        var fechaOperativa = await verificaciones.ObtenerFechaOperativa(tx, soloAbierta: true, ct).ConfigureAwait(false);
        if (!fechaOperativa.HasValue)
        {
            return Error.Funcional(
                "E-OP-FECHA-NO-ABIERTA",
                "No existe una fecha operativa abierta para registrar verificaciones de requisitos.");
        }

        if (!await verificaciones.PoliticaRetencionExiste(tx, comando.Respaldo.PoliticaRetencionId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-CMP-POLITICA-NO-ENCONTRADA",
                "La política de retención documental indicada no existe.");
        }

        var dignatarioCtx = await verificaciones.ObtenerDignatario(tx, comando.DignatarioId, ct).ConfigureAwait(false);
        if (dignatarioCtx is null)
        {
            return Error.Funcional("E-GOB-DIGNATARIO-NO-ENCONTRADO", "El dignatario indicado no existe.");
        }

        if (!dignatarioCtx.EnFunciones)
        {
            return Error.Funcional(
                "E-GOB-DIGNATARIO-CESADO",
                "El dignatario ya cesó en sus funciones y no admite verificación de requisitos.");
        }

        var grupoRes = await _grupos.ObtenerVigente(tx, ct).ConfigureAwait(false);
        if (grupoRes.EsFallo)
        {
            return grupoRes.Error;
        }

        if (grupoRes.Valor is not { } grupoVigente)
        {
            return Error.Funcional("E-GOB-GRUPO", "No existe un grupo de caja vigente configurado.");
        }

        var requisitoRes = await _grupos.ObtenerRequisitoPorId(tx, comando.RequisitoId, ct).ConfigureAwait(false);
        if (requisitoRes.EsFallo)
        {
            return requisitoRes.Error;
        }

        if (requisitoRes.Valor is not { } requisito)
        {
            return Error.Funcional("E-GOB-REQUISITO-NO-ENCONTRADO", "El requisito de cargo indicado no existe.");
        }

        if (requisito.GrupoId != grupoVigente.GrupoId)
        {
            return Error.Funcional(
                "E-GOB-001",
                "El requisito no corresponde al grupo vigente de la caja.");
        }

        var archivo = archivoRes.Valor;
        var verificacionRes = dignatarioCtx.Dignatario.VerificarRequisito(
            requisito,
            comando.Cumple,
            archivo,
            fechaOperativa.Value,
            actorId,
            observacion);
        if (verificacionRes.EsFallo)
        {
            return verificacionRes.Error;
        }

        await archivos.Insertar(tx, archivo, ct).ConfigureAwait(false);

        var verificacionId = Guid.CreateVersion7();
        await verificaciones.Insertar(tx, verificacionId, verificacionRes.Valor, ct).ConfigureAwait(false);

        var historial = await verificaciones.ListarPorDignatario(tx, dignatarioCtx.Dignatario.DignatarioId, ct).ConfigureAwait(false);
        var pendientes = VerificadorRequisitosCargo.Pendientes(dignatarioCtx.Dignatario, grupoVigente, fechaOperativa.Value, historial);
        var conteo = await verificaciones.ContarComposicionOrgano(tx, dignatarioCtx.Dignatario.Organo.OrganoId, ct).ConfigureAwait(false);
        var composicion = VerificadorRequisitosCargo.EvaluarComposicion(
            dignatarioCtx.Dignatario.Organo,
            grupoVigente,
            conteo.Principales,
            conteo.Suplentes);

        await _almacen.Guardar(archivo.ArchivoId, comando.Respaldo.Contenido, ct).ConfigureAwait(false);
        registrarArchivoGuardado(archivo.ArchivoId);

        var dto = new VerificacionRequisitoDto(
            verificacionId,
            dignatarioCtx.Dignatario.DignatarioId,
            requisito.RequisitoId,
            grupoVigente.GrupoId,
            grupoVigente.Codigo,
            fechaOperativa.Value,
            comando.Cumple,
            archivo.ArchivoId,
            archivo.Nombre,
            archivo.ClasificacionComoTexto(),
            archivo.PoliticaRetencionId,
            archivo.ConservarHasta,
            archivo.Huella,
            archivo.TamanoBytes,
            actorId,
            observacion,
            MapearRequisitos(pendientes),
            MapearComposicion(composicion));

        return new SalidaComando<VerificacionRequisitoDto>(verificacionId.ToString("D"), dto);
    }

    private static Resultado<ArchivoDigital> ConstruirRespaldo(
        Guid archivoId,
        RespaldoRequisitoEntrada respaldo,
        DateTimeOffset ahoraUtc,
        Guid actorId)
    {
        var clasificacion = ArchivoDigital.ParsearClasificacion(respaldo.Clasificacion);
        if (clasificacion.EsFallo)
        {
            return clasificacion.Error;
        }

        return ArchivoDigital.RegistrarEvidencia(
            archivoId,
            respaldo.NombreArchivo,
            clasificacion.Valor,
            respaldo.Contenido.Span,
            ahoraUtc,
            actorId,
            respaldo.PoliticaRetencionId,
            respaldo.ConservarHasta,
            respaldo.HuellaSha256Esperada,
            respaldo.TamanoBytesDeclarado);
    }

    private Resultado<VerificacionRequisitoDto> ResolverIdempotenciaVerificacion(
        ComandoProcesado existente,
        VerificarRequisitoComando comando,
        Guid actorId)
    {
        var previo = existente.Como<VerificacionRequisitoDto>();
        var observacionNormalizada = NormalizarObservacion(comando.Observacion);

        if (previo.DignatarioId != comando.DignatarioId
            || previo.RequisitoId != comando.RequisitoId
            || previo.Cumple != comando.Cumple
            || !string.Equals(previo.Observacion, observacionNormalizada, StringComparison.Ordinal)
            || comando.Respaldo is null)
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado con parámetros de verificación distintos.");
        }

        var archivoSolicitado = ConstruirRespaldo(
            Guid.CreateVersion7(),
            comando.Respaldo,
            _reloj.GetUtcNow().ToUniversalTime(),
            actorId);
        if (archivoSolicitado.EsFallo)
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado con un respaldo distinto.");
        }

        var actual = archivoSolicitado.Valor;
        if (!string.Equals(previo.NombreArchivoRespaldo, actual.Nombre, StringComparison.Ordinal)
            || !string.Equals(previo.ClasificacionRespaldo, actual.ClasificacionComoTexto(), StringComparison.Ordinal)
            || previo.PoliticaRetencionId != actual.PoliticaRetencionId
            || previo.ConservarHastaRespaldo != actual.ConservarHasta
            || !string.Equals(previo.HuellaRespaldoSha256, actual.Huella, StringComparison.Ordinal)
            || previo.TamanoRespaldoBytes != actual.TamanoBytes)
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado con un respaldo documental distinto.");
        }

        return previo;
    }

    private async Task LimpiarArchivoHuerfanoAsync(Guid? archivoId)
    {
        if (archivoId is not { } id || _almacen is null)
        {
            return;
        }

        try
        {
            await _almacen.EliminarSiExiste(id, CancellationToken.None).ConfigureAwait(false);
        }
        catch (IOException)
        {
            // No ocultar el error previo de persistencia si falla la limpieza del temporal en disco.
        }
    }

    private static string? NormalizarObservacion(string? observacion) =>
        string.IsNullOrWhiteSpace(observacion) ? null : observacion.Trim();

    private static RequisitoCargoDto[] MapearRequisitos(IReadOnlyList<RequisitoCargo> requisitos) =>
        requisitos.Select(r => new RequisitoCargoDto(r.RequisitoId, r.Cargo, r.Requisito, r.VigenteDesde, r.VigenteHasta)).ToArray();

    private static ComposicionOrganoDto MapearComposicion(ComposicionOrganoResultado composicion) =>
        new(composicion.Evaluable, composicion.Cumple, composicion.Exigidos, composicion.Principales, composicion.Suplentes);

    private sealed class EstrategiaVerificacionRequisito(
        ServicioVerificarRequisitosDelCargo servicio,
        VerificarRequisitoComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<VerificacionRequisitoDto>
    {
        public Guid? ArchivoGuardadoId { get; private set; }

        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionVerificarRequisito;

        public string EntidadTabla => TablaVerificacion;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorEnTransaccionAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<VerificacionRequisitoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.PersistirVerificacionAsync(
                transaccion,
                comando,
                actorId,
                id => ArchivoGuardadoId = id,
                ct);

        public Resultado<VerificacionRequisitoDto> ResolverIdempotencia(ComandoProcesado existente) =>
            servicio.ResolverIdempotenciaVerificacion(existente, comando, actorId);
    }
}
