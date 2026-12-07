using System.Data.Common;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Gobierno;
using SICAFIN.Aplicacion.Puertos.PrevencionDeLavado;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PersonasSociosYOrganos;
using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;
using SICAFIN.Dominio.RegulacionYLimites;
using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Aplicacion.D4;

/// <summary>Evidencia de verificación de un requisito presentada durante la posesión (<c>CU-D4.1</c> / <c>CU-D4.2</c>).</summary>
public sealed record VerificacionRequisitoPosesionEntrada(
    Guid RequisitoId,
    bool Cumple,
    string? Observacion,
    RespaldoRequisitoEntrada Respaldo);

/// <summary>Datos regulatorios requeridos para designar al oficial de cumplimiento (<c>CU-D4.1</c> Flujo 3a).</summary>
public sealed record DesignacionOficialCumplimientoEntrada(
    Guid ResolucionDesignacionId,
    string Modalidad,
    string Calidad,
    string NumeroCalificacionSeps,
    DateOnly FechaCalificacionSeps,
    string CodigoUafe,
    Guid? ContraparteId = null,
    Guid? PersonaId = null,
    int HorasCapacitacionPla = 0,
    DateOnly? FechaVerificacionImpedimentos = null,
    DateOnly? FechaSeparacionAnterior = null,
    Guid? ArchivoInformeFinAnteriorId = null,
    DateOnly? FechaAvisoSalidaSepsAnterior = null,
    Guid? ArchivoAvisoSalidaSepsAnteriorId = null,
    DateOnly? FechaAvisoSalidaUafeAnterior = null,
    Guid? ArchivoAvisoSalidaUafeAnteriorId = null);

/// <summary>Comando para posesionar un dignatario o designar al oficial de cumplimiento (<c>CU-D4.1</c>).</summary>
public sealed record PosesionarDignatarioComando(
    Guid ComandoId,
    Guid OrganoId,
    Guid? SocioId,
    string Cargo,
    string Calidad,
    DateOnly FechaPosesion,
    DateOnly? FechaEleccion = null,
    long? CaucionCentavos = null,
    Guid? ResolucionEleccionId = null,
    IReadOnlyList<VerificacionRequisitoPosesionEntrada>? Verificaciones = null,
    DesignacionOficialCumplimientoEntrada? OficialCumplimiento = null);

/// <summary>Comando para registrar el cese de un dignatario en funciones (<c>CU-D4.1</c> Flujo 1a).</summary>
public sealed record CesarDignatarioComando(
    Guid ComandoId,
    Guid OrganoId,
    Guid DignatarioId,
    DateOnly FechaCese,
    string MotivoCese,
    Guid? ArchivoInformeFinId = null,
    DateOnly? FechaAvisoSalidaSeps = null,
    Guid? ArchivoAvisoSalidaSepsId = null,
    DateOnly? FechaAvisoSalidaUafe = null,
    Guid? ArchivoAvisoSalidaUafeId = null);

/// <summary>Acta de posesión emitida al concluir la posesión del dignatario (<c>CU-D4.1</c> paso 5).</summary>
public sealed record ActaPosesionDto(
    string NumeroActa,
    DateOnly FechaPosesion,
    DateOnly FechaLimiteRegistroSeps,
    string Cargo,
    string Calidad,
    string CodigoGrupo,
    string TextoActa);

/// <summary>Resultado persistido de la posesión de un dignatario o designación del oficial de cumplimiento.</summary>
public sealed record PosesionDignatarioDto(
    Guid? DignatarioId,
    Guid? OrganoId,
    Guid? SocioId,
    string Cargo,
    string Calidad,
    DateOnly FechaPosesion,
    DateOnly FechaLimiteRegistroSeps,
    long? CaucionCentavos,
    Guid? OficialCumplimientoId,
    Guid? ContraparteId,
    Guid? OficialAnteriorSeparadoId,
    DateOnly? VigenciaCalificacionHasta,
    DateOnly? FechaLimiteAvisoSalidaOc,
    ActaPosesionDto ActaPosesion,
    string HuellaSolicitud);

/// <summary>Resultado persistido del cese de funciones de un dignatario.</summary>
public sealed record CeseDignatarioDto(
    Guid DignatarioId,
    Guid OrganoId,
    string Cargo,
    DateOnly FechaPosesion,
    DateOnly FechaCese,
    string MotivoCese,
    Guid? OficialCumplimientoSeparadoId,
    DateOnly? FechaLimiteAvisoSalidaOc,
    DateOnly? FechaLimiteDesignacionReemplazoOc,
    string HuellaSolicitud);

/// <summary>
/// Caso de uso <c>CU-D4.1 Posesionar dignatario</c> (<c>SCRUM-106</c>):
/// verifica los requisitos del cargo según el grupo vigente, posesiona dignatarios en órganos institucionales,
/// registra caución cuando aplica, designa al oficial de cumplimiento separando al anterior vigente,
/// calcula los plazos normativos mediante <see cref="IParametrosVigentes"/> y registra ceses de funciones.
/// </summary>
public sealed class ServicioPosesionarDignatario
{
    /// <summary>Permiso RBAC requerido en <c>aud_rol_permiso</c> para ejecutar <c>CU-D4.1</c>.</summary>
    public const string PermisoPosesionarDignatario = "d4.posesionar_dignatario";

    private const string OperacionPosesionar = "D4.PosesionarDignatario";
    private const string OperacionCesar = "D4.CesarDignatario";
    private const string TablaDignatario = "gob_dignatario";
    private const string TablaOficialCumplimiento = "pla_oficial_cumplimiento";
    private const string RolSecretario = "SECRETARIO";
    private const string RolAuditor = "AUDITOR";

    private const string CodigoPlazoRegistroSeps = "PLAZO_REGISTRO_DIGNATARIO_SEPS";
    private const string CodigoVigenciaCalificacionOc = "VIGENCIA_CALIFICACION_OC";
    private const string CodigoPlazoAvisoSalidaOc = "PLAZO_AVISO_SALIDA_OC";
    private const string CodigoPlazoDesignacionOc = "PLAZO_DESIGNACION_OC";
    private const string CodigoMaxMesesContraparte = "MAX_MESES_ACTUALIZACION_CONTRAPARTE";
    private const string UnidadDiasTermino = "DIAS_TERMINO";
    private const string UnidadMeses = "MESES";

    private readonly EjecutorComandoIdempotente _ejecutor;
    private readonly IOrganoRepositorio _organos;
    private readonly IDignatarioRepositorio _dignatarios;
    private readonly IOficialCumplimientoRepositorio _oficiales;
    private readonly IContraparteRepositorio _contrapartes;
    private readonly IGrupoCajaRepositorio _grupos;
    private readonly IVerificacionRequisitoRepositorio _verificaciones;
    private readonly IArchivoDigitalRepositorio _archivos;
    private readonly IAlmacenArchivoDigital? _almacen;
    private readonly IParametrosVigentes _parametrosVigentes;
    private readonly IUsuarioAccesoRepositorio _usuarios;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly ISesion _sesion;
    private readonly TimeProvider _reloj;

    /// <summary>Inicializa el servicio de posesión y cese de dignatarios (<c>SCRUM-106</c>).</summary>
    public ServicioPosesionarDignatario(
        EjecutorComandoIdempotente ejecutor,
        IOrganoRepositorio organos,
        IDignatarioRepositorio dignatarios,
        IOficialCumplimientoRepositorio oficiales,
        IContraparteRepositorio contrapartes,
        IGrupoCajaRepositorio grupos,
        IVerificacionRequisitoRepositorio verificaciones,
        IArchivoDigitalRepositorio archivos,
        IAlmacenArchivoDigital? almacen,
        IParametrosVigentes parametrosVigentes,
        IUsuarioAccesoRepositorio usuarios,
        ISesionUsuarioRepositorio sesiones,
        ISesion sesion,
        TimeProvider reloj)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(organos);
        ArgumentNullException.ThrowIfNull(dignatarios);
        ArgumentNullException.ThrowIfNull(oficiales);
        ArgumentNullException.ThrowIfNull(contrapartes);
        ArgumentNullException.ThrowIfNull(grupos);
        ArgumentNullException.ThrowIfNull(verificaciones);
        ArgumentNullException.ThrowIfNull(archivos);
        ArgumentNullException.ThrowIfNull(parametrosVigentes);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(reloj);

        _ejecutor = ejecutor;
        _organos = organos;
        _dignatarios = dignatarios;
        _oficiales = oficiales;
        _contrapartes = contrapartes;
        _grupos = grupos;
        _verificaciones = verificaciones;
        _archivos = archivos;
        _almacen = almacen;
        _parametrosVigentes = parametrosVigentes;
        _usuarios = usuarios;
        _sesiones = sesiones;
        _sesion = sesion;
        _reloj = reloj;
    }

    /// <summary>Posesiona a un dignatario o designa al oficial de cumplimiento devolviendo <see cref="RespuestaAplicacion{T}"/>.</summary>
    public async Task<RespuestaAplicacion<PosesionDignatarioDto>> PosesionarParaServicio(
        PosesionarDignatarioComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionActiva();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<PosesionDignatarioDto>(
                actor.Error.Codigo,
                actor.Error.Mensaje,
                actor.Error.Tipo == TipoError.Tecnico);
        }

        var huella = CalcularHuellaPosesion(comando);
        var cargoNorm = Dignatario.NormalizarCargo(comando.Cargo);
        var tablaPrincipal = cargoNorm == "OFICIAL_CUMPLIMIENTO" && (!comando.SocioId.HasValue || comando.SocioId == Guid.Empty)
            ? TablaOficialCumplimiento
            : TablaDignatario;
        var estrategia = new EstrategiaPosesion(this, comando, actor.Valor, huella, tablaPrincipal);

        RespuestaAplicacion<PosesionDignatarioDto> respuesta;
        try
        {
            respuesta = await _ejecutor.EjecutarParaServicio(estrategia, ct).ConfigureAwait(false);
        }
        catch (Exception)
        {
            await LimpiarArchivosHuerfanosAsync(estrategia.ArchivosGuardadosIds).ConfigureAwait(false);
            throw;
        }

        if (respuesta.EsFallo && estrategia.ArchivosGuardadosIds.Count > 0)
        {
            await LimpiarArchivosHuerfanosAsync(estrategia.ArchivosGuardadosIds).ConfigureAwait(false);
        }

        return respuesta;
    }

    /// <summary>Posesiona a un dignatario o designa al oficial de cumplimiento devolviendo <see cref="Resultado{T}"/>.</summary>
    public async Task<Resultado<PosesionDignatarioDto>> Posesionar(
        PosesionarDignatarioComando comando,
        CancellationToken ct = default) =>
        ConvertirAResultado(await PosesionarParaServicio(comando, ct).ConfigureAwait(false));

    /// <summary>Registra el cese de funciones de un dignatario devolviendo <see cref="RespuestaAplicacion{T}"/>.</summary>
    public Task<RespuestaAplicacion<CeseDignatarioDto>> CesarParaServicio(
        CesarDignatarioComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionActiva();
        if (actor.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<CeseDignatarioDto>(
                actor.Error.Codigo,
                actor.Error.Mensaje,
                actor.Error.Tipo == TipoError.Tecnico));
        }

        var huella = CalcularHuellaCese(comando);
        var estrategia = new EstrategiaCese(this, comando, actor.Valor, huella);
        return _ejecutor.EjecutarParaServicio(estrategia, ct);
    }

    /// <summary>Registra el cese de funciones de un dignatario devolviendo <see cref="Resultado{T}"/>.</summary>
    public async Task<Resultado<CeseDignatarioDto>> Cesar(
        CesarDignatarioComando comando,
        CancellationToken ct = default) =>
        ConvertirAResultado(await CesarParaServicio(comando, ct).ConfigureAwait(false));

    private Resultado<Guid> ValidarSesionActiva() =>
        !_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { } actorId || actorId == Guid.Empty
            ? Error.Funcional(
                "E-SEG-SESION",
                "Debe iniciar sesión con un usuario válido para posesionar o cesar dignatarios.")
            : actorId;

    private async Task<Resultado> AutorizarActorEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var usuario = await _usuarios.ObtenerPorId(tx, actorId, ct).ConfigureAwait(false);
        if (usuario is null || usuario.Estado != EstadoUsuario.Activo)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "El usuario de la sesión no se encuentra activo para posesionar o cesar dignatarios.");
        }

        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (rolesYPermisos.Roles.Contains(RolAuditor, StringComparer.Ordinal)
            && !rolesYPermisos.Roles.Contains(RolSecretario, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-AUDITOR-SOLO-LECTURA",
                "El rol Auditor tiene acceso de solo lectura y no puede posesionar ni cesar dignatarios.");
        }

        if (!rolesYPermisos.Roles.Contains(RolSecretario, StringComparer.Ordinal)
            || !rolesYPermisos.Permisos.Contains(PermisoPosesionarDignatario, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un Secretario vigente con el permiso d4.posesionar_dignatario puede ejecutar esta acción.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<PosesionDignatarioDto>>> PersistirPosesionAsync(
        ITransaccionUnidadDeTrabajo tx,
        PosesionarDignatarioComando comando,
        Guid actorId,
        string huellaSolicitud,
        Action<Guid> registrarArchivoGuardado,
        CancellationToken ct)
    {
        var cargo = Dignatario.NormalizarCargo(comando.Cargo);
        if (cargo is null)
        {
            return Error.Funcional("E-GOB-CARGO-INVALIDO", "El cargo del dignatario no corresponde al catálogo permitido.");
        }

        var calidad = Dignatario.NormalizarCalidad(comando.Calidad);
        if (calidad is null)
        {
            return Error.Funcional("E-GOB-CALIDAD-INVALIDA", "La calidad del dignatario debe ser PRINCIPAL o SUPLENTE.");
        }

        if (comando.FechaPosesion == default)
        {
            return Error.Funcional("E-GOB-FECHA-INVALIDA", "La fecha de posesión es obligatoria.");
        }

        if (comando.FechaEleccion is { } fEleccion && fEleccion > comando.FechaPosesion)
        {
            return Error.Funcional(
                "E-GOB-FECHA-INVALIDA",
                "La fecha de elección no puede ser posterior a la fecha de posesión.");
        }

        if (cargo == "OFICIAL_CUMPLIMIENTO")
        {
            if (comando.OficialCumplimiento is null)
            {
                return Error.Funcional(
                    "E-PLA-OC-DATOS-REQUERIDOS",
                    "Debe ingresar los datos regulatorios de designación del oficial de cumplimiento.");
            }
        }
        else if (comando.OficialCumplimiento is not null)
        {
            return Error.Funcional(
                "E-GOB-DESIGNACION-INCONSISTENTE",
                "Los datos de designación de oficial de cumplimiento solo aplican al cargo OFICIAL_CUMPLIMIENTO.");
        }

        var fechaOperativa = await _dignatarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (!fechaOperativa.HasValue)
        {
            return Error.Funcional(
                "E-OP-FECHA-NO-ABIERTA",
                "No existe una fecha operativa abierta para posesionar dignatarios.");
        }

        var plazoRegistroRes = await ObtenerParametroEnteroVigenteAsync(
            CodigoPlazoRegistroSeps,
            UnidadDiasTermino,
            fechaOperativa.Value,
            ct).ConfigureAwait(false);
        if (plazoRegistroRes.EsFallo)
        {
            return plazoRegistroRes.Error;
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

        if (comando.ResolucionEleccionId is { } resolucionEleccionId)
        {
            var validacionRes = await ValidarResolucionOrganoAsync(tx, resolucionEleccionId, ct).ConfigureAwait(false);
            if (validacionRes.EsFallo)
            {
                return validacionRes.Error;
            }
        }

        var feriados = await _dignatarios.ListarFeriadosVigentes(
            tx,
            comando.FechaEleccion ?? comando.FechaPosesion,
            (comando.FechaEleccion ?? comando.FechaPosesion).AddDays(plazoRegistroRes.Valor * 4 + 30),
            ct).ConfigureAwait(false);

        var fechaLimiteSepsRes = VerificadorRequisitosCargo.CalcularFechaLimiteDiasTermino(
            comando.FechaEleccion ?? comando.FechaPosesion,
            plazoRegistroRes.Valor,
            feriados);
        if (fechaLimiteSepsRes.EsFallo)
        {
            return fechaLimiteSepsRes.Error;
        }

        var tieneSocio = comando.SocioId is { } socioIdValor && socioIdValor != Guid.Empty;
        if (!tieneSocio && cargo != "OFICIAL_CUMPLIMIENTO")
        {
            return Error.Funcional("E-GOB-SOCIO-REQUERIDO", "Debe seleccionar un socio activo para posesionar el cargo.");
        }

        if (tieneSocio && comando.OrganoId == Guid.Empty)
        {
            return Error.Funcional("E-GOB-ORGANO-REQUERIDO", "Debe seleccionar el órgano institucional para posesionar al dignatario.");
        }

        Organo? organo = null;
        if (comando.OrganoId != Guid.Empty)
        {
            organo = await _organos.ObtenerPorId(tx, comando.OrganoId, ct).ConfigureAwait(false);
            if (organo is null)
            {
                return Error.Funcional("E-GOB-ORGANO-NO-ENCONTRADO", "El órgano institucional indicado no existe.");
            }
        }

        Dignatario? dignatario = null;
        SocioEleccionInfo? socioInfo = null;
        var archivosYVerificaciones = new List<(ArchivoDigital Archivo, ReadOnlyMemory<byte> Contenido, VerificacionRequisito Verificacion)>();

        if (tieneSocio)
        {
            socioInfo = await _dignatarios.ObtenerSocio(tx, comando.SocioId!.Value, ct).ConfigureAwait(false);
            if (socioInfo is null)
            {
                return Error.Funcional("E-GOB-SOCIO-NO-ENCONTRADO", "El socio indicado no existe.");
            }

            if (!string.Equals(socioInfo.Estado, "ACTIVO", StringComparison.Ordinal))
            {
                return Error.Funcional("E-GOB-SOCIO-INACTIVO", "Solo un socio en estado ACTIVO puede ser posesionado como dignatario.");
            }

            if (await _dignatarios.ExistePosesionDuplicada(tx, organo!.OrganoId, socioInfo.SocioId, cargo, comando.FechaPosesion, ct).ConfigureAwait(false))
            {
                return Error.Funcional(
                    "E-GOB-POSESION-DUPLICADA",
                    "El socio ya registra una posesión con el mismo cargo y fecha en este órgano.");
            }

            Dinero? caucion = comando.CaucionCentavos is { } centavos
                ? Dinero.DeCentavos(centavos)
                : null;

            var dignatarioRes = organo.Posesionar(
                Guid.CreateVersion7(),
                socioInfo.SocioId,
                cargo,
                calidad,
                comando.FechaPosesion,
                caucion);
            if (dignatarioRes.EsFallo)
            {
                return dignatarioRes.Error;
            }

            dignatario = dignatarioRes.Valor;

            var prepVerif = await PrepararYValidarRequisitosAsync(
                tx,
                dignatario,
                grupoVigente,
                comando.FechaPosesion,
                comando.Verificaciones,
                actorId,
                archivosYVerificaciones,
                ct).ConfigureAwait(false);
            if (prepVerif.EsFallo)
            {
                return prepVerif.Error;
            }
        }
        else if (comando.Verificaciones is { Count: > 0 })
        {
            return Error.Funcional(
                "E-GOB-001",
                "El cargo de oficial de cumplimiento tercerizado no admite verificaciones de requisitos de dignatario.");
        }

        Guid? oficialId = null;
        Guid? contraparteId = null;
        Guid? oficialAnteriorSeparadoId = null;
        DateOnly? vigenciaCalificacionHasta = null;
        DateOnly? fechaLimiteAvisoSalidaOc = null;
        OficialCumplimiento? oficialNuevo = null;
        OficialCumplimiento? oficialAnterior = null;

        if (cargo == "OFICIAL_CUMPLIMIENTO")
        {
            var datosOc = comando.OficialCumplimiento!;
            var designacionRes = await PrepararDesignacionOficialAsync(
                tx,
                datosOc,
                socioInfo,
                comando.FechaPosesion,
                fechaOperativa.Value,
                ct).ConfigureAwait(false);
            if (designacionRes.EsFallo)
            {
                return designacionRes.Error;
            }

            oficialNuevo = designacionRes.Valor.Nuevo;
            oficialAnterior = designacionRes.Valor.Anterior;
            oficialId = oficialNuevo.OficialId;
            contraparteId = oficialNuevo.ContraparteId;
            oficialAnteriorSeparadoId = oficialAnterior?.OficialId;
            vigenciaCalificacionHasta = oficialNuevo.VigenciaHasta;
            fechaLimiteAvisoSalidaOc = designacionRes.Valor.FechaLimiteAvisoSalida;
        }

        if (dignatario is not null)
        {
            await _dignatarios.Insertar(tx, dignatario, ct).ConfigureAwait(false);

            if (archivosYVerificaciones.Count > 0)
            {
                if (_almacen is null)
                {
                    return Error.Tecnico(
                        "E-CMP-ALMACEN-NO-CONFIGURADO",
                        "El almacén binario de archivos digitales no está configurado en el servicio.");
                }

                foreach (var (archivo, contenido, verif) in archivosYVerificaciones)
                {
                    await _archivos.Insertar(tx, archivo, ct).ConfigureAwait(false);
                    var verifId = Guid.CreateVersion7();
                    await _verificaciones.Insertar(tx, verifId, verif, ct).ConfigureAwait(false);
                    await _almacen.Guardar(archivo.ArchivoId, contenido, ct).ConfigureAwait(false);
                    registrarArchivoGuardado(archivo.ArchivoId);
                }
            }
        }

        if (oficialAnterior is not null)
        {
            await _oficiales.ActualizarSeparacion(tx, oficialAnterior, ct).ConfigureAwait(false);
        }

        if (oficialNuevo is not null)
        {
            await _oficiales.Insertar(tx, oficialNuevo, ct).ConfigureAwait(false);
        }

        var registroId = (dignatario?.DignatarioId ?? oficialId ?? throw new InvalidOperationException("No se generó identificador de posesión.")).ToString("D");
        var numeroActa = $"ACTA-POS-{comando.FechaPosesion:yyyyMMdd}-{registroId[..8].ToUpperInvariant()}";
        var nombreDesignado = socioInfo?.NombreCompleto ?? (await ResolverNombreParaActaAsync(tx, contraparteId, ct).ConfigureAwait(false));
        var textoActa = ConstruirTextoActa(
            numeroActa,
            nombreDesignado,
            cargo,
            calidad,
            organo?.TipoComoTexto() ?? "CUMPLIMIENTO",
            comando.FechaPosesion,
            fechaLimiteSepsRes.Valor,
            grupoVigente.Codigo,
            dignatario?.Caucion);

        var dto = new PosesionDignatarioDto(
            dignatario?.DignatarioId,
            organo?.OrganoId,
            dignatario?.SocioId,
            cargo,
            calidad,
            comando.FechaPosesion,
            fechaLimiteSepsRes.Valor,
            dignatario?.Caucion?.Centavos,
            oficialId,
            contraparteId,
            oficialAnteriorSeparadoId,
            vigenciaCalificacionHasta,
            fechaLimiteAvisoSalidaOc,
            new ActaPosesionDto(
                numeroActa,
                comando.FechaPosesion,
                fechaLimiteSepsRes.Valor,
                cargo,
                calidad,
                grupoVigente.Codigo,
                textoActa),
            huellaSolicitud);

        return new SalidaComando<PosesionDignatarioDto>(registroId, dto);
    }

    private async Task<Resultado> PrepararYValidarRequisitosAsync(
        ITransaccionUnidadDeTrabajo tx,
        Dignatario dignatario,
        GrupoCaja grupoVigente,
        DateOnly fechaPosesion,
        IReadOnlyList<VerificacionRequisitoPosesionEntrada>? entradas,
        Guid actorId,
        List<(ArchivoDigital Archivo, ReadOnlyMemory<byte> Contenido, VerificacionRequisito Verificacion)> destino,
        CancellationToken ct)
    {
        var ahoraUtc = _reloj.GetUtcNow().ToUniversalTime();
        var verificacionesValidadas = new List<VerificacionRequisito>();

        if (entradas is not null)
        {
            foreach (var entrada in entradas)
            {
                if (entrada.RequisitoId == Guid.Empty)
                {
                    return Error.Funcional("E-GOB-VERIFICACION", "El identificador del requisito es obligatorio.");
                }

                if (entrada.Respaldo is null)
                {
                    return Error.Funcional("E-GOB-RESPALDO-REQUERIDO", "Debe adjuntar el respaldo documental de cada requisito verificado.");
                }

                if (!await _verificaciones.PoliticaRetencionExiste(tx, entrada.Respaldo.PoliticaRetencionId, ct).ConfigureAwait(false))
                {
                    return Error.Funcional("E-CMP-POLITICA-NO-ENCONTRADA", "La política de retención documental indicada no existe.");
                }

                var requisitoRes = await _grupos.ObtenerRequisitoPorId(tx, entrada.RequisitoId, ct).ConfigureAwait(false);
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
                    return Error.Funcional("E-GOB-001", "El requisito no corresponde al grupo vigente de la caja.");
                }

                var clasificacion = ArchivoDigital.ParsearClasificacion(entrada.Respaldo.Clasificacion);
                if (clasificacion.EsFallo)
                {
                    return clasificacion.Error;
                }

                var archivoRes = ArchivoDigital.RegistrarEvidencia(
                    Guid.CreateVersion7(),
                    entrada.Respaldo.NombreArchivo,
                    clasificacion.Valor,
                    entrada.Respaldo.Contenido.Span,
                    ahoraUtc,
                    actorId,
                    entrada.Respaldo.PoliticaRetencionId,
                    entrada.Respaldo.ConservarHasta,
                    entrada.Respaldo.HuellaSha256Esperada,
                    entrada.Respaldo.TamanoBytesDeclarado);
                if (archivoRes.EsFallo)
                {
                    return archivoRes.Error;
                }

                var obs = string.IsNullOrWhiteSpace(entrada.Observacion) ? null : entrada.Observacion.Trim();
                var verifRes = dignatario.VerificarRequisito(
                    requisito,
                    entrada.Cumple,
                    archivoRes.Valor,
                    fechaPosesion,
                    actorId,
                    obs);
                if (verifRes.EsFallo)
                {
                    return verifRes.Error;
                }

                verificacionesValidadas.Add(verifRes.Valor);
                destino.Add((archivoRes.Valor, entrada.Respaldo.Contenido, verifRes.Valor));
            }
        }

        var pendientes = VerificadorRequisitosCargo.Pendientes(dignatario, grupoVigente, fechaPosesion, verificacionesValidadas);
        if (pendientes.Count > 0)
        {
            var listado = string.Join(", ", pendientes.Select(r => r.Requisito));
            return Error.Funcional(
                "E-GOB-REQUISITOS-PENDIENTES",
                $"No se puede posesionar al dignatario porque faltan requisitos del cargo ({grupoVigente.Codigo}): {listado}.");
        }

        var cargoNormativo = dignatario.CargoRequisitoAplicable();
        if (grupoVigente.ExigeCaucion(cargoNormativo, fechaPosesion)
            && (dignatario.Caucion is null || dignatario.Caucion.Value.Centavos <= 0))
        {
            return Error.Funcional(
                "E-GOB-CAUCION-REQUERIDA",
                "El cargo exige registrar un valor de caución mayor a cero para el grupo vigente.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<(OficialCumplimiento Nuevo, OficialCumplimiento? Anterior, DateOnly? FechaLimiteAvisoSalida)>> PrepararDesignacionOficialAsync(
        ITransaccionUnidadDeTrabajo tx,
        DesignacionOficialCumplimientoEntrada datos,
        SocioEleccionInfo? socioInfo,
        DateOnly fechaPosesion,
        DateOnly fechaOperativa,
        CancellationToken ct)
    {
        if (datos.ResolucionDesignacionId == Guid.Empty)
        {
            return Error.Funcional(
                "E-PLA-OC-RESOLUCION",
                "La resolución del órgano que designa al oficial de cumplimiento es obligatoria.");
        }

        var resolucionRes = await ValidarResolucionOrganoAsync(tx, datos.ResolucionDesignacionId, ct).ConfigureAwait(false);
        if (resolucionRes.EsFallo)
        {
            return resolucionRes.Error;
        }

        var modalidadRes = OficialCumplimiento.ValidarModalidad(datos.Modalidad);
        if (modalidadRes.EsFallo)
        {
            return modalidadRes.Error;
        }

        var vigenciaParamRes = await ObtenerParametroEnteroVigenteAsync(
            CodigoVigenciaCalificacionOc,
            UnidadMeses,
            fechaOperativa,
            ct).ConfigureAwait(false);
        if (vigenciaParamRes.EsFallo)
        {
            return vigenciaParamRes.Error;
        }

        var contraparteRes = await ResolverContraparteOficialAsync(
            tx,
            datos,
            socioInfo,
            modalidadRes.Valor,
            fechaOperativa,
            ct).ConfigureAwait(false);
        if (contraparteRes.EsFallo)
        {
            return contraparteRes.Error;
        }

        var oficialAnterior = await _oficiales.ObtenerVigente(tx, ct).ConfigureAwait(false);
        DateOnly? fechaLimiteAvisoSalida = null;

        if (oficialAnterior is not null)
        {
            if (!await ValidarArchivosOpcionalesAsync(
                tx,
                datos.ArchivoInformeFinAnteriorId,
                datos.ArchivoAvisoSalidaSepsAnteriorId,
                datos.ArchivoAvisoSalidaUafeAnteriorId,
                ct).ConfigureAwait(false))
            {
                return Error.Funcional(
                    "E-CMP-ARCHIVO-NO-ENCONTRADO",
                    "Alguno de los archivos digitales de salida del oficial anterior no existe.");
            }

            var plazoAvisoRes = await ObtenerParametroEnteroVigenteAsync(
                CodigoPlazoAvisoSalidaOc,
                UnidadDiasTermino,
                fechaOperativa,
                ct).ConfigureAwait(false);
            if (plazoAvisoRes.EsFallo)
            {
                return plazoAvisoRes.Error;
            }

            var fechaSeparacion = datos.FechaSeparacionAnterior ?? fechaPosesion;
            var separacionRes = oficialAnterior.Separar(
                fechaSeparacion,
                datos.ArchivoInformeFinAnteriorId,
                datos.FechaAvisoSalidaSepsAnterior,
                datos.ArchivoAvisoSalidaSepsAnteriorId,
                datos.FechaAvisoSalidaUafeAnterior,
                datos.ArchivoAvisoSalidaUafeAnteriorId);
            if (separacionRes.EsFallo)
            {
                return separacionRes.Error;
            }

            var feriadosAviso = await _dignatarios.ListarFeriadosVigentes(
                tx,
                fechaSeparacion,
                fechaSeparacion.AddDays(plazoAvisoRes.Valor * 4 + 30),
                ct).ConfigureAwait(false);
            var limiteAviso = VerificadorRequisitosCargo.CalcularFechaLimiteDiasTermino(
                fechaSeparacion,
                plazoAvisoRes.Valor,
                feriadosAviso);
            if (limiteAviso.EsFallo)
            {
                return limiteAviso.Error;
            }

            fechaLimiteAvisoSalida = limiteAviso.Valor;
        }

        var nuevoRes = OficialCumplimiento.Designar(
            Guid.CreateVersion7(),
            contraparteRes.Valor,
            modalidadRes.Valor,
            datos.Calidad,
            datos.ResolucionDesignacionId,
            datos.NumeroCalificacionSeps,
            datos.FechaCalificacionSeps,
            vigenciaParamRes.Valor,
            datos.CodigoUafe,
            datos.HorasCapacitacionPla,
            datos.FechaVerificacionImpedimentos);
        if (nuevoRes.EsFallo)
        {
            return nuevoRes.Error;
        }

        return (nuevoRes.Valor, oficialAnterior, fechaLimiteAvisoSalida);
    }

    private async Task<Resultado<Guid>> ResolverContraparteOficialAsync(
        ITransaccionUnidadDeTrabajo tx,
        DesignacionOficialCumplimientoEntrada datos,
        SocioEleccionInfo? socioInfo,
        string modalidad,
        DateOnly fechaOperativa,
        CancellationToken ct)
    {
        if (datos.ContraparteId is { } contraparteId && contraparteId != Guid.Empty)
        {
            var existente = await _contrapartes.ObtenerPorId(tx, contraparteId, ct).ConfigureAwait(false);
            if (existente is null || existente.Hasta is not null)
            {
                return Error.Funcional(
                    "E-PLA-CONTRAPARTE-NO-ENCONTRADA",
                    "La contraparte indicada para el oficial de cumplimiento no existe o no está vigente.");
            }

            if (socioInfo is not null && existente.PersonaId != socioInfo.PersonaId)
            {
                return Error.Funcional(
                    "E-PLA-CONTRAPARTE-INCONSISTENTE",
                    "La contraparte indicada no corresponde a la persona del socio seleccionado.");
            }

            return existente.ContraparteId;
        }

        var personaId = socioInfo?.PersonaId ?? datos.PersonaId;
        if (personaId is not { } personaValida || personaValida == Guid.Empty)
        {
            return Error.Funcional(
                "E-PLA-CONTRAPARTE-DATOS",
                "Debe indicar un socio, persona o contraparte vigente para designar al oficial de cumplimiento.");
        }

        var activa = await _oficiales.ObtenerContraparteActivaPorPersona(tx, personaValida, ct).ConfigureAwait(false);
        if (activa is { } contraparteActivaId)
        {
            return contraparteActivaId;
        }

        var persona = await _dignatarios.ObtenerPersona(tx, personaValida, ct).ConfigureAwait(false);
        if (persona is null)
        {
            return Error.Funcional("E-PER-NO-ENCONTRADA", "La persona designada como oficial de cumplimiento no existe.");
        }

        var maxMesesRes = await ObtenerParametroEnteroVigenteAsync(
            CodigoMaxMesesContraparte,
            UnidadMeses,
            fechaOperativa,
            ct).ConfigureAwait(false);
        if (maxMesesRes.EsFallo)
        {
            return maxMesesRes.Error;
        }

        var rolContraparte = socioInfo is not null
            ? "DIGNATARIO"
            : modalidad == "TERCERIZADO" ? "PROVEEDOR" : "EMPLEADO";

        var nuevaContraparteRes = Contraparte.Crear(
            Guid.CreateVersion7(),
            personaValida,
            rolContraparte,
            maxMesesRes.Valor,
            maxMesesRes.Valor,
            fechaOperativa);
        if (nuevaContraparteRes.EsFallo)
        {
            return nuevaContraparteRes.Error;
        }

        await _contrapartes.InsertarContraparte(tx, nuevaContraparteRes.Valor, ct).ConfigureAwait(false);
        return nuevaContraparteRes.Valor.ContraparteId;
    }

    private async Task<Resultado<SalidaComando<CeseDignatarioDto>>> PersistirCeseAsync(
        ITransaccionUnidadDeTrabajo tx,
        CesarDignatarioComando comando,
        string huellaSolicitud,
        CancellationToken ct)
    {
        if (comando.OrganoId == Guid.Empty || comando.DignatarioId == Guid.Empty)
        {
            return Error.Funcional(
                "E-GOB-DIGNATARIO",
                "Los identificadores del órgano y del dignatario son obligatorios para registrar el cese.");
        }

        var fechaOperativa = await _dignatarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (!fechaOperativa.HasValue)
        {
            return Error.Funcional(
                "E-OP-FECHA-NO-ABIERTA",
                "No existe una fecha operativa abierta para registrar el cese de dignatarios.");
        }

        var organo = await _organos.ObtenerPorId(tx, comando.OrganoId, ct).ConfigureAwait(false);
        if (organo is null)
        {
            return Error.Funcional("E-GOB-ORGANO-NO-ENCONTRADO", "El órgano institucional indicado no existe.");
        }

        var dignatario = await _dignatarios.ObtenerPorId(tx, comando.DignatarioId, ct).ConfigureAwait(false);
        if (dignatario is null)
        {
            return Error.Funcional("E-GOB-DIGNATARIO-NO-ENCONTRADO", "El dignatario indicado no existe.");
        }

        var ceseRes = organo.Cesar(dignatario, comando.FechaCese, comando.MotivoCese);
        if (ceseRes.EsFallo)
        {
            return ceseRes.Error;
        }

        Guid? oficialSeparadoId = null;
        DateOnly? fechaLimiteAvisoSalida = null;
        DateOnly? fechaLimiteDesignacionReemplazo = null;
        OficialCumplimiento? oficial = null;

        if (dignatario.Cargo == "OFICIAL_CUMPLIMIENTO")
        {
            var socio = await _dignatarios.ObtenerSocio(tx, dignatario.SocioId, ct).ConfigureAwait(false);
            if (socio is not null)
            {
                oficial = await _oficiales.ObtenerVigentePorPersona(tx, socio.PersonaId, ct).ConfigureAwait(false);
            }

            if (oficial is not null)
            {
                if (!await ValidarArchivosOpcionalesAsync(
                    tx,
                    comando.ArchivoInformeFinId,
                    comando.ArchivoAvisoSalidaSepsId,
                    comando.ArchivoAvisoSalidaUafeId,
                    ct).ConfigureAwait(false))
                {
                    return Error.Funcional(
                        "E-CMP-ARCHIVO-NO-ENCONTRADO",
                        "Alguno de los archivos digitales de salida del oficial de cumplimiento no existe.");
                }

                var plazoAvisoRes = await ObtenerParametroEnteroVigenteAsync(
                    CodigoPlazoAvisoSalidaOc,
                    UnidadDiasTermino,
                    fechaOperativa.Value,
                    ct).ConfigureAwait(false);
                if (plazoAvisoRes.EsFallo)
                {
                    return plazoAvisoRes.Error;
                }

                var plazoDesignacionRes = await ObtenerParametroEnteroVigenteAsync(
                    CodigoPlazoDesignacionOc,
                    UnidadDiasTermino,
                    fechaOperativa.Value,
                    ct).ConfigureAwait(false);
                if (plazoDesignacionRes.EsFallo)
                {
                    return plazoDesignacionRes.Error;
                }

                var separacionRes = oficial.Separar(
                    comando.FechaCese,
                    comando.ArchivoInformeFinId,
                    comando.FechaAvisoSalidaSeps,
                    comando.ArchivoAvisoSalidaSepsId,
                    comando.FechaAvisoSalidaUafe,
                    comando.ArchivoAvisoSalidaUafeId);
                if (separacionRes.EsFallo)
                {
                    return separacionRes.Error;
                }

                var maxPlazo = Math.Max(plazoAvisoRes.Valor, plazoDesignacionRes.Valor);
                var feriados = await _dignatarios.ListarFeriadosVigentes(
                    tx,
                    comando.FechaCese,
                    comando.FechaCese.AddDays(maxPlazo * 4 + 30),
                    ct).ConfigureAwait(false);

                var limAvisoRes = VerificadorRequisitosCargo.CalcularFechaLimiteDiasTermino(
                    comando.FechaCese,
                    plazoAvisoRes.Valor,
                    feriados);
                if (limAvisoRes.EsFallo)
                {
                    return limAvisoRes.Error;
                }

                var limDesigRes = VerificadorRequisitosCargo.CalcularFechaLimiteDiasTermino(
                    comando.FechaCese,
                    plazoDesignacionRes.Valor,
                    feriados);
                if (limDesigRes.EsFallo)
                {
                    return limDesigRes.Error;
                }

                oficialSeparadoId = oficial.OficialId;
                fechaLimiteAvisoSalida = limAvisoRes.Valor;
                fechaLimiteDesignacionReemplazo = limDesigRes.Valor;
            }
        }

        await _dignatarios.ActualizarCese(tx, dignatario, ct).ConfigureAwait(false);
        if (oficial is not null)
        {
            await _oficiales.ActualizarSeparacion(tx, oficial, ct).ConfigureAwait(false);
        }

        var dto = new CeseDignatarioDto(
            dignatario.DignatarioId,
            dignatario.Organo.OrganoId,
            dignatario.Cargo,
            dignatario.Posesion,
            dignatario.Cese!.Value,
            dignatario.MotivoCese!,
            oficialSeparadoId,
            fechaLimiteAvisoSalida,
            fechaLimiteDesignacionReemplazo,
            huellaSolicitud);

        return new SalidaComando<CeseDignatarioDto>(dignatario.DignatarioId.ToString("D"), dto);
    }

    private async Task<Resultado> ValidarResolucionOrganoAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid resolucionId,
        CancellationToken ct)
    {
        var resolucion = await _dignatarios.ObtenerResolucionPorId(tx, resolucionId, ct).ConfigureAwait(false);
        if (resolucion is null)
        {
            return Error.Funcional("E-GOB-RESOLUCION-NO-ENCONTRADA", "La resolución de órgano indicada no existe.");
        }

        if (string.Equals(resolucion.ClaseSesion, "INFORMATIVA", StringComparison.Ordinal))
        {
            return Error.Funcional(
                "E-GOB-SESION-INFORMATIVA",
                "Una sesión informativa no adopta resoluciones válidas para designación o elección.");
        }

        if (!resolucion.Quorum)
        {
            return Error.Funcional(
                "E-GOB-SIN-QUORUM",
                "La sesión de la resolución indicada no alcanzó el quórum requerido.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<int>> ObtenerParametroEnteroVigenteAsync(
        string codigo,
        string unidadEsperada,
        DateOnly fecha,
        CancellationToken ct)
    {
        var parametro = await _parametrosVigentes.ObtenerVigente(codigo, fecha, ct).ConfigureAwait(false);
        if (parametro is null)
        {
            return Error.Funcional(
                "E-REG-PARAMETRO-NO-VIGENTE",
                $"No existe un parámetro normativo vigente para {codigo} en la fecha operativa {fecha:yyyy-MM-dd}.");
        }

        if (!string.Equals(parametro.Unidad, unidadEsperada, StringComparison.Ordinal))
        {
            return Error.Tecnico(
                "E-REG-UNIDAD-PARAMETRO",
                $"El parámetro normativo «{codigo}» registra la unidad «{parametro.Unidad}», incompatible con ({unidadEsperada}).");
        }

        if (parametro.Valor <= 0 || parametro.Valor > int.MaxValue)
        {
            return Error.Funcional(
                "E-REG-PARAMETRO-INVALIDO",
                $"El parámetro normativo «{codigo}» registra un valor fuera de rango.");
        }

        return (int)parametro.Valor;
    }

    private async Task<bool> ValidarArchivosOpcionalesAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid? archivoInformeFinId,
        Guid? archivoAvisoSepsId,
        Guid? archivoAvisoUafeId,
        CancellationToken ct)
    {
        if (archivoInformeFinId is { } a1 && (a1 == Guid.Empty || !await _oficiales.ExisteArchivoDigital(tx, a1, ct).ConfigureAwait(false)))
        {
            return false;
        }

        if (archivoAvisoSepsId is { } a2 && (a2 == Guid.Empty || !await _oficiales.ExisteArchivoDigital(tx, a2, ct).ConfigureAwait(false)))
        {
            return false;
        }

        if (archivoAvisoUafeId is { } a3 && (a3 == Guid.Empty || !await _oficiales.ExisteArchivoDigital(tx, a3, ct).ConfigureAwait(false)))
        {
            return false;
        }

        return true;
    }

    private async Task<string> ResolverNombreParaActaAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid? contraparteId,
        CancellationToken ct)
    {
        if (contraparteId is not { } id)
        {
            return "Oficial de Cumplimiento";
        }

        var contraparte = await _contrapartes.ObtenerPorId(tx, id, ct).ConfigureAwait(false);
        if (contraparte is null)
        {
            return "Oficial de Cumplimiento";
        }

        var persona = await _dignatarios.ObtenerPersona(tx, contraparte.PersonaId, ct).ConfigureAwait(false);
        return persona?.NombreCompleto ?? "Oficial de Cumplimiento";
    }

    private static string ConstruirTextoActa(
        string numeroActa,
        string nombreDesignado,
        string cargo,
        string calidad,
        string tipoOrgano,
        DateOnly fechaPosesion,
        DateOnly fechaLimiteSeps,
        string codigoGrupo,
        Dinero? caucion)
    {
        var detalleCaucion = caucion is { } c
            ? $" Caución registrada: USD {(c.Centavos / 100.0m).ToString("N2", CultureInfo.InvariantCulture)}."
            : string.Empty;

        return $"Acta {numeroActa}: En la fecha {fechaPosesion:yyyy-MM-dd}, habiendo cumplido los requisitos del grupo {codigoGrupo}, se posesiona a {nombreDesignado} en el cargo de {cargo} ({calidad}) del órgano {tipoOrgano}.{detalleCaucion} El registro ante la SEPS vence el {fechaLimiteSeps:yyyy-MM-dd}.";
    }

    private async Task LimpiarArchivosHuerfanosAsync(List<Guid> archivoIds)
    {
        if (_almacen is null || archivoIds.Count == 0)
        {
            return;
        }

        foreach (var id in archivoIds)
        {
            try
            {
                await _almacen.EliminarSiExiste(id, CancellationToken.None).ConfigureAwait(false);
            }
            catch (IOException)
            {
                // No ocultar el error principal si falla la limpieza del temporal en disco.
            }
        }
    }

    private static string CalcularHuellaPosesion(PosesionarDignatarioComando comando)
    {
        var sb = new StringBuilder();
        sb.Append(comando.OrganoId.ToString("D")).Append('|')
            .Append(comando.SocioId?.ToString("D") ?? string.Empty).Append('|')
            .Append(Dignatario.NormalizarCargo(comando.Cargo) ?? comando.Cargo ?? string.Empty).Append('|')
            .Append(Dignatario.NormalizarCalidad(comando.Calidad) ?? comando.Calidad ?? string.Empty).Append('|')
            .Append(comando.FechaPosesion.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append('|')
            .Append(comando.FechaEleccion?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty).Append('|')
            .Append(comando.CaucionCentavos?.ToString(CultureInfo.InvariantCulture) ?? string.Empty).Append('|')
            .Append(comando.ResolucionEleccionId?.ToString("D") ?? string.Empty);

        if (comando.Verificaciones is not null)
        {
            foreach (var v in comando.Verificaciones)
            {
                sb.Append("|V:")
                    .Append(v.RequisitoId.ToString("D")).Append(':')
                    .Append(v.Cumple ? '1' : '0').Append(':')
                    .Append(v.Observacion?.Trim() ?? string.Empty).Append(':');
                if (v.Respaldo is not null)
                {
                    sb.Append(v.Respaldo.NombreArchivo.Trim()).Append(':')
                        .Append(v.Respaldo.Clasificacion.Trim().ToUpperInvariant()).Append(':')
                        .Append(v.Respaldo.PoliticaRetencionId.ToString("D")).Append(':')
                        .Append(Convert.ToHexStringLower(SHA256.HashData(v.Respaldo.Contenido.Span)));
                }
            }
        }

        if (comando.OficialCumplimiento is { } oc)
        {
            sb.Append("|OC:")
                .Append(oc.ResolucionDesignacionId.ToString("D")).Append(':')
                .Append(oc.Modalidad.Trim().ToUpperInvariant()).Append(':')
                .Append(oc.Calidad.Trim().ToUpperInvariant()).Append(':')
                .Append(oc.NumeroCalificacionSeps.Trim()).Append(':')
                .Append(oc.FechaCalificacionSeps.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(':')
                .Append(oc.CodigoUafe.Trim()).Append(':')
                .Append(oc.ContraparteId?.ToString("D") ?? string.Empty).Append(':')
                .Append(oc.PersonaId?.ToString("D") ?? string.Empty).Append(':')
                .Append(oc.HorasCapacitacionPla.ToString(CultureInfo.InvariantCulture)).Append(':')
                .Append(oc.FechaVerificacionImpedimentos?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty).Append(':')
                .Append(oc.FechaSeparacionAnterior?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty).Append(':')
                .Append(oc.ArchivoInformeFinAnteriorId?.ToString("D") ?? string.Empty).Append(':')
                .Append(oc.FechaAvisoSalidaSepsAnterior?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty).Append(':')
                .Append(oc.ArchivoAvisoSalidaSepsAnteriorId?.ToString("D") ?? string.Empty).Append(':')
                .Append(oc.FechaAvisoSalidaUafeAnterior?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty).Append(':')
                .Append(oc.ArchivoAvisoSalidaUafeAnteriorId?.ToString("D") ?? string.Empty);
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
    }

    private static string CalcularHuellaCese(CesarDignatarioComando comando)
    {
        var texto = string.Join('|',
            comando.OrganoId.ToString("D"),
            comando.DignatarioId.ToString("D"),
            comando.FechaCese.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Dignatario.NormalizarMotivoCese(comando.MotivoCese) ?? comando.MotivoCese ?? string.Empty,
            comando.ArchivoInformeFinId?.ToString("D") ?? string.Empty,
            comando.FechaAvisoSalidaSeps?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            comando.ArchivoAvisoSalidaSepsId?.ToString("D") ?? string.Empty,
            comando.FechaAvisoSalidaUafe?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            comando.ArchivoAvisoSalidaUafeId?.ToString("D") ?? string.Empty);

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(texto)));
    }

    private static Resultado<T> ConvertirAResultado<T>(RespuestaAplicacion<T> respuesta)
    {
        if (respuesta.Exito)
        {
            return respuesta.Datos!;
        }

        return respuesta.Error.EsTecnico
            ? Error.Tecnico(respuesta.Error.Codigo, respuesta.Error.Mensaje)
            : Error.Funcional(respuesta.Error.Codigo, respuesta.Error.Mensaje);
    }

    private sealed class EstrategiaPosesion(
        ServicioPosesionarDignatario servicio,
        PosesionarDignatarioComando comando,
        Guid actorId,
        string huellaSolicitud,
        string entidadTabla) : IEstrategiaComandoIdempotente<PosesionDignatarioDto>
    {
        public List<Guid> ArchivosGuardadosIds { get; } = [];

        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionPosesionar;

        public string EntidadTabla => entidadTabla;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorEnTransaccionAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<PosesionDignatarioDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.PersistirPosesionAsync(
                transaccion,
                comando,
                actorId,
                huellaSolicitud,
                id => ArchivosGuardadosIds.Add(id),
                ct);

        public Resultado<PosesionDignatarioDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            var previo = existente.Como<PosesionDignatarioDto>();
            return string.Equals(previo.HuellaSolicitud, huellaSolicitud, StringComparison.Ordinal)
                ? previo
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con parámetros de posesión distintos.");
        }
    }

    private sealed class EstrategiaCese(
        ServicioPosesionarDignatario servicio,
        CesarDignatarioComando comando,
        Guid actorId,
        string huellaSolicitud) : IEstrategiaComandoIdempotente<CeseDignatarioDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionCesar;

        public string EntidadTabla => TablaDignatario;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorEnTransaccionAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<CeseDignatarioDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.PersistirCeseAsync(transaccion, comando, huellaSolicitud, ct);

        public Resultado<CeseDignatarioDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            var previo = existente.Como<CeseDignatarioDto>();
            return string.Equals(previo.HuellaSolicitud, huellaSolicitud, StringComparison.Ordinal)
                ? previo
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con parámetros de cese distintos.");
        }
    }
}
