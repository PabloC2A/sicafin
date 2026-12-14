using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Catalogos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Dominio.Bitacora;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Socios;


namespace SICAFIN.Aplicacion.Socios;

/// <summary>
/// Archivo digital adjunto en la solicitud de admisión de socio (<c>cmp_archivo_digital</c>;
/// solicitud firmada o evidencia del vínculo común).
/// </summary>
public sealed record ArchivoAdmisionEntrada(
    string NombreArchivo,
    string Clasificacion,
    ReadOnlyMemory<byte> Contenido,
    Guid PoliticaRetencionId,
    string? HuellaSha256Esperada = null,
    long? TamanoBytesDeclarado = null,
    DateOnly? ConservarHasta = null,
    string? TipoDocumental = null);

/// <summary>Comando idempotente para admitir una persona como socio activo.</summary>
public sealed record AdmitirSocioComando(
    Guid ComandoId,
    Guid PersonaId,
    ArchivoAdmisionEntrada? Solicitud,
    ArchivoAdmisionEntrada? Evidencia,
    Guid ResolucionId,
    Guid? VinculoId = null,
    Guid? CertificadoPorDignatarioId = null,
    string? DescripcionEvidencia = null,
    DateOnly? FechaSolicitud = null,
    bool EsFundador = false,
    Guid? AutorizacionExternaId = null);

/// <summary>Proyección DTO de la verificación de vínculo común registrada.</summary>
public sealed record VerificacionVinculoDto(
    Guid VerificacionVinculoId,
    Guid VinculoId,
    string TipoVinculo,
    string Evidencia,
    Guid ArchivoEvidenciaId,
    Guid ArchivoSolicitudId,
    Guid CertificadoPor,
    DateOnly Fecha,
    DateOnly ProximaRevision);

/// <summary>Proyección DTO del socio admitido, su primer historial y su verificación de vínculo.</summary>
public sealed record SocioAdmitidoDto(
    Guid SocioId,
    Guid PersonaId,
    string NumeroSocio,
    DateOnly FechaIngreso,
    string Estado,
    bool EsFundador,
    Guid HistId,
    Guid ResolucionId,
    VerificacionVinculoDto VerificacionVinculo,
    string HuellaSolicitud,
    Guid? AutorizacionExternaId = null);

/// <summary>
/// Caso de uso Admitir socio:
/// verifica debida diligencia conforme y ausencia de coincidencias en listas de control,
/// verifica vínculo común vigente y compatible con el tipo de caja, archiva la solicitud
/// firmada y la evidencia con su huella SHA-256, y admite al socio en estado <c>ACTIVO</c> con su
/// verificación de vínculo e historial vinculados a la resolución del órgano directivo.
/// </summary>
public sealed class ServicioAdmitirSocio
{
    /// <summary>Permiso funcional requerido en <c>aud_rol_permiso</c> para admitir socios.</summary>
    public const string PermisoAdmitirSocio = "d3.admitir_socio";

    /// <summary>Código del parámetro normativo de periodicidad máxima de actualización de contrapartes.</summary>
    public const string CodigoMaxMesesActualizacion = "MAX_MESES_ACTUALIZACION_CONTRAPARTE";

    private const string OperacionAdmitirSocio = "D3.AdmitirSocio";
    private const string TablaSocio = "per_socio";
    private const string UnidadMeses = "MESES";

    private readonly EjecutorComandoIdempotente _ejecutor;
    private readonly ISesion _sesion;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly IUsuarioAccesoRepositorio _usuarios;
    private readonly IPersonaRepositorio _personas;
    private readonly ISocioRepositorio _socios;
    private readonly IArchivoDigitalRepositorio _archivos;
    private readonly IAlmacenArchivoDigital? _almacen;
    private readonly IParametrosVigentes _parametrosVigentes;
    private readonly TimeProvider _reloj;
    private readonly IReferenciaAutorizacionRepositorio? _autorizacionesExternas;
    private readonly IEventoOperacionRepositorio? _historialAuditoria;

    /// <summary>Inicializa el servicio transaccional de admisión de socios.</summary>
    public ServicioAdmitirSocio(
        EjecutorComandoIdempotente ejecutor,
        ISesion sesion,
        ISesionUsuarioRepositorio sesiones,
        IUsuarioAccesoRepositorio usuarios,
        IPersonaRepositorio personas,
        ISocioRepositorio socios,
        IArchivoDigitalRepositorio archivos,
        IAlmacenArchivoDigital? almacen,
        IParametrosVigentes parametrosVigentes,
        TimeProvider reloj,
        IReferenciaAutorizacionRepositorio? autorizacionesExternas = null,
        IEventoOperacionRepositorio? historialAuditoria = null)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(personas);
        ArgumentNullException.ThrowIfNull(socios);
        ArgumentNullException.ThrowIfNull(archivos);
        ArgumentNullException.ThrowIfNull(parametrosVigentes);
        ArgumentNullException.ThrowIfNull(reloj);

        _ejecutor = ejecutor;
        _sesion = sesion;
        _sesiones = sesiones;
        _usuarios = usuarios;
        _personas = personas;
        _socios = socios;
        _archivos = archivos;
        _almacen = almacen;
        _parametrosVigentes = parametrosVigentes;
        _reloj = reloj;
        _autorizacionesExternas = autorizacionesExternas;
        _historialAuditoria = historialAuditoria;
    }

    /// <summary>
    /// Devuelve el aviso tipado dirigido al Oficial de Cumplimiento cuando la admisión se rechaza
    /// por diligencia no conforme o coincidencia en listas de control.
    /// </summary>
    public static string? ObtenerAvisoOficialCumplimiento(string? codigoError) =>
        codigoError switch
        {
            "E-PER-COINCIDENCIA-LISTAS" =>
                "Aviso al Oficial de Cumplimiento: la persona presenta una coincidencia vigente en listas de control; gestionar la debida diligencia reforzada antes de su admisión.",
            "E-PER-DILIGENCIA-NO-CONFORME" =>
                "Aviso al Oficial de Cumplimiento: la persona no cuenta con debida diligencia y consulta de listas en estado CONFORME; completar la debida diligencia antes de su admisión.",
            _ => null,
        };

    /// <summary>Ejecuta la admisión del socio devolviendo <see cref="RespuestaAplicacion{T}"/> libre de tipos de dominio.</summary>
    public async Task<RespuestaAplicacion<SocioAdmitidoDto>> AdmitirParaServicio(
        AdmitirSocioComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<SocioAdmitidoDto>(
                actor.Error.Codigo,
                actor.Error.Mensaje,
                actor.Error.Tipo == TipoError.Tecnico);
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<SocioAdmitidoDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio.");
        }

        var huellaSolicitud = CalcularHuellaSolicitud(comando);
        var estrategia = new EstrategiaAdmitirSocio(this, comando, actor.Valor, huellaSolicitud);

        RespuestaAplicacion<SocioAdmitidoDto> respuesta;
        try
        {
            respuesta = await _ejecutor.EjecutarParaServicio(estrategia, ct).ConfigureAwait(false);
        }
        catch (Exception)
        {
            await LimpiarArchivosHuerfanosAsync(estrategia.ArchivosGuardados).ConfigureAwait(false);
            throw;
        }

        if (respuesta.EsFallo && estrategia.ArchivosGuardados.Count > 0)
        {
            await LimpiarArchivosHuerfanosAsync(estrategia.ArchivosGuardados).ConfigureAwait(false);
        }

        return respuesta;
    }

    /// <summary>Ejecuta la admisión del socio devolviendo <see cref="Resultado{T}"/>.</summary>
    public async Task<Resultado<SocioAdmitidoDto>> Admitir(
        AdmitirSocioComando comando,
        CancellationToken ct = default)
    {
        var respuesta = await AdmitirParaServicio(comando, ct).ConfigureAwait(false);
        if (respuesta.Exito)
        {
            return respuesta.Datos!;
        }

        return respuesta.Error.EsTecnico
            ? Error.Tecnico(respuesta.Error.Codigo, respuesta.Error.Mensaje)
            : Error.Funcional(respuesta.Error.Codigo, respuesta.Error.Mensaje);
    }

    private Resultado<Guid> ValidarSesionBasica() =>
        !_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { Version: 7 } actorId
            ? Error.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión de usuario autenticada para admitir socios.")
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
                "El usuario de la sesión no se encuentra activo para admitir socios.");
        }

        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        return PoliticaAutorizacion
            .PermisoEfectivo(
                PermisosSistema.SociosAdmitir,
                "Se requiere el permiso vigente para admitir socios.")
            .Evaluar(rolesYPermisos);
    }

    private async Task<Resultado<SalidaComando<SocioAdmitidoDto>>> EjecutarAdmisionEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        AdmitirSocioComando comando,
        Guid actorId,
        string huellaSolicitud,
        Action<Guid> registrarArchivoGuardado,
        CancellationToken ct)
    {
        var validacionEntrada = ValidarEntradasBasicas(comando);
        if (validacionEntrada.EsFallo)
        {
            return validacionEntrada.Error;
        }

        var ahoraUtc = _reloj.GetUtcNow().ToUniversalTime();
        var archivosPreparados = PrepararArchivosAdmision(comando, ahoraUtc, actorId);
        if (archivosPreparados.EsFallo)
        {
            return archivosPreparados.Error;
        }

        var (solicitudArchivo, evidenciaArchivo) = archivosPreparados.Valor;

        if (_almacen is null)
        {
            return Error.Tecnico(
                "E-CMP-ALMACEN-NO-CONFIGURADO",
                "El almacén binario de archivos digitales no está configurado en el servicio.");
        }

        var persona = await _personas.ObtenerPorId(tx, comando.PersonaId, ct).ConfigureAwait(false);
        if (persona is null)
        {
            return Error.Funcional("E-PER-NO-ENCONTRADA", "La persona indicada no existe en el registro institucional.");
        }

        if (!string.Equals(persona.TipoPersona, "N", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigosError.Per001,
                "Solo una persona natural puede ser socia. Revise el tipo de persona seleccionada.");
        }

        if (await _socios.ObtenerPorPersonaId(tx, persona.PersonaId, ct).ConfigureAwait(false) is not null)
        {
            return Error.Funcional(
                "E-PER-SOCIO-DUPLICADO",
                "La persona indicada ya consta registrada como socia de la institución.");
        }

        // Paso 2: validar debida diligencia CONFORME y ausencia de coincidencias en listas de control.
        // Este rechazo nunca persiste fila alguna en pla_alerta_lavado ni modifica per_socio.
        var cumplimiento = await _socios.ObtenerEstadoCumplimientoPersona(tx, persona.PersonaId, ct).ConfigureAwait(false);
        if (cumplimiento.TieneCoincidenciaListas)
        {
            return Error.Funcional(
                "E-PER-COINCIDENCIA-LISTAS",
                "La persona registra una coincidencia vigente en listas de control. "
                + ObtenerAvisoOficialCumplimiento("E-PER-COINCIDENCIA-LISTAS"));
        }

        if (!cumplimiento.TieneConsultasListas || !cumplimiento.DiligenciaConforme)
        {
            return Error.Funcional(
                "E-PER-DILIGENCIA-NO-CONFORME",
                "La persona no registra debida diligencia conforme y consulta de listas sin coincidencias. "
                + ObtenerAvisoOficialCumplimiento("E-PER-DILIGENCIA-NO-CONFORME"));
        }

        var fechaOperativa = await _socios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (!fechaOperativa.HasValue)
        {
            return Error.Funcional(
                "E-OP-FECHA-NO-ABIERTA",
                "No existe una fecha operativa abierta para admitir socios.");
        }

        if (!await _socios.PoliticaRetencionExiste(tx, solicitudArchivo.PoliticaRetencionId, ct).ConfigureAwait(false)
            || !await _socios.PoliticaRetencionExiste(tx, evidenciaArchivo.PoliticaRetencionId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-CMP-POLITICA-NO-ENCONTRADA",
                "La política de retención documental indicada no existe.");
        }

        var contextoVinculo = await _socios
            .ObtenerContextoVinculoAdmision(tx, fechaOperativa.Value, comando.VinculoId, ct)
            .ConfigureAwait(false);
        if (!contextoVinculo.InstitucionConfigurada || !contextoVinculo.TipoEntidad.HasValue)
        {
            return Error.Funcional(
                "E-REG-INSTITUCION-NO-CONFIGURADA",
                "Debe configurar la institución antes de admitir socios.");
        }

        if (contextoVinculo.Vinculo is null)
        {
            return Error.Funcional(
                "E-PER-VINCULO-NO-VIGENTE",
                "No existe un vínculo común vigente configurado para la institución.");
        }

        Guid? resolucionAplicadaId = null;
        Guid? dignatarioCertificadorId = null;
        Guid? autorizacionExternaId = null;
        Guid? usuarioCertificadorId = null;

        if (comando.AutorizacionExternaId is { } autId)
        {
            if (_autorizacionesExternas is not null)
            {
                var aut = await _autorizacionesExternas.ObtenerPorId(tx, autId, ct).ConfigureAwait(false);
                if (aut is null)
                {
                    return Error.Funcional(
                        "E-AUT-NO-ENCONTRADA",
                        "La referencia de autorización institucional externa indicada no existe.");
                }
            }

            autorizacionExternaId = autId;
            usuarioCertificadorId = actorId;
        }
        else
        {
            var resolucion = await _socios.ObtenerResolucionAdmision(tx, comando.ResolucionId, ct).ConfigureAwait(false);
            if (resolucion is null)
            {
                return Error.Funcional(
                    "E-PER-RESOLUCION-NO-ENCONTRADA",
                    "La resolución del órgano directivo indicada no existe.");
            }

            if (!string.Equals(resolucion.TipoOrgano, "DIRECTIVO", StringComparison.Ordinal) || !resolucion.SesionConQuorum)
            {
                return Error.Funcional(
                    "E-PER-RESOLUCION-ORGANO",
                    "La admisión de socios requiere una resolución adoptada por el órgano directivo con quórum válido.");
            }

            var dignatario = await _socios
                .ObtenerDignatarioCertificador(tx, comando.CertificadoPorDignatarioId, actorId, fechaOperativa.Value, ct)
                .ConfigureAwait(false);
            if (dignatario is null)
            {
                return Error.Funcional(
                    "E-PER-DIGNATARIO-CERTIFICADOR",
                    "No existe un dignatario vigente que certifique la verificación del vínculo común.");
            }

            if (!dignatario.EnFunciones)
            {
                return Error.Funcional(
                    "E-PER-DIGNATARIO-CESADO",
                    "El dignatario certificador ya cesó en sus funciones o aún no inicia su período.");
            }

            resolucionAplicadaId = resolucion.ResolucionId;
            dignatarioCertificadorId = dignatario.DignatarioId;
        }

        var parametroMeses = await _parametrosVigentes
            .ObtenerVigente(CodigoMaxMesesActualizacion, fechaOperativa.Value, ct)
            .ConfigureAwait(false);
        if (parametroMeses is null)
        {
            return Error.Funcional(
                "E-REG-PARAMETRO-NO-VIGENTE",
                $"No existe el parámetro normativo vigente {CodigoMaxMesesActualizacion}.");
        }

        if (!string.Equals(parametroMeses.Unidad, UnidadMeses, StringComparison.Ordinal) || parametroMeses.Valor < 1)
        {
            return Error.Tecnico(
                "E-REG-UNIDAD-PARAMETRO",
                $"El parámetro normativo {CodigoMaxMesesActualizacion} registra una unidad o valor incompatible ({parametroMeses.Unidad}).");
        }

        var proximaRevision = fechaOperativa.Value.AddMonths(checked((int)parametroMeses.Valor));
        var correlativo = await _socios.CalcularSiguienteCorrelativo(tx, ct).ConfigureAwait(false);
        var numeroSocioRes = Socio.FormatearNumeroSocio(correlativo);
        if (numeroSocioRes.EsFallo)
        {
            return numeroSocioRes.Error;
        }

        var fechaSolicitud = comando.FechaSolicitud ?? fechaOperativa.Value;
        var socioRes = Socio.Admitir(
            Guid.CreateVersion7(),
            persona,
            numeroSocioRes.Valor,
            fechaOperativa.Value,
            fechaSolicitud,
            proximaRevision,
            contextoVinculo.TipoEntidad.Value,
            contextoVinculo.Vinculo,
            solicitudArchivo,
            evidenciaArchivo,
            comando.DescripcionEvidencia,
            dignatarioCertificadorId,
            resolucionAplicadaId,
            comando.EsFundador,
            autorizacionExternaId,
            usuarioCertificadorId);
        if (socioRes.EsFallo)
        {
            return socioRes.Error;
        }

        var socio = socioRes.Valor;

        // Paso 3: archivar solicitud y evidencia con su huella SHA-256.
        await _archivos.Insertar(tx, solicitudArchivo, ct).ConfigureAwait(false);
        await _almacen.Guardar(solicitudArchivo.ArchivoId, comando.Solicitud!.Contenido, ct).ConfigureAwait(false);
        registrarArchivoGuardado(solicitudArchivo.ArchivoId);

        await _archivos.Insertar(tx, evidenciaArchivo, ct).ConfigureAwait(false);
        await _almacen.Guardar(evidenciaArchivo.ArchivoId, comando.Evidencia!.Contenido, ct).ConfigureAwait(false);
        registrarArchivoGuardado(evidenciaArchivo.ArchivoId);

        // Paso 4: admitir socio, registrar verificación del vínculo y abrir su historial en ACTIVO.
        await _socios.Insertar(tx, socio, ct).ConfigureAwait(false);

        if (_historialAuditoria is not null && _sesion.SesionId is { } sesionActualId)
        {
            var ev = EventoOperacionAuditoria.Crear(
                Guid.CreateVersion7(),
                sesionActualId,
                actorId,
                comando.ComandoId,
                ahoraUtc,
                "SOCIOS",
                PermisosSistema.SociosAdmitir,
                TablaSocio,
                socio.SocioId.ToString("D"),
                ResultadoEventoOperacion.Exito,
                autorizacionId: autorizacionExternaId,
                detalleResumen: $"Socio admitido {socio.NumeroSocio}");
            if (ev.EsExito)
            {
                await _historialAuditoria.Insertar(tx, ev.Valor, ct).ConfigureAwait(false);
            }
        }

        var verificacion = socio.VerificacionVinculos[0];
        var historial = socio.HistorialEstados[0];

        var dto = new SocioAdmitidoDto(
            socio.SocioId,
            socio.PersonaId,
            socio.NumeroSocio,
            socio.FechaIngreso,
            socio.EstadoComoTexto(),
            socio.EsFundador,
            historial.HistId,
            historial.ResolucionId ?? Guid.Empty,
            new VerificacionVinculoDto(
                verificacion.VerificacionVinculoId,
                verificacion.VinculoId,
                contextoVinculo.Vinculo.TipoComoTexto(),
                verificacion.Evidencia,
                evidenciaArchivo.ArchivoId,
                solicitudArchivo.ArchivoId,
                verificacion.CertificadoPor ?? verificacion.CertificadoPorUsuarioId!.Value,
                verificacion.Fecha,
                verificacion.ProximaRevision),
            huellaSolicitud,
            autorizacionExternaId);

        return new SalidaComando<SocioAdmitidoDto>(socio.SocioId.ToString("D"), dto);
    }

    private static Resultado ValidarEntradasBasicas(AdmitirSocioComando comando)
    {
        if (comando.PersonaId == Guid.Empty)
        {
            return Error.Funcional("E-PER-PERSONA-REQUERIDA", "El identificador de la persona es obligatorio.");
        }

        if (comando.AutorizacionExternaId is { } autId && autId == Guid.Empty)
        {
            return Error.Funcional(
                "E-AUT-ID-INVALIDO",
                "El identificador de la autorización institucional externa no puede ser vacío.");
        }

        if (comando.AutorizacionExternaId is null && comando.ResolucionId == Guid.Empty)
        {
            return Error.Funcional(
                "E-PER-RESOLUCION-REQUERIDA",
                "Debe indicar una referencia de autorización externa o la resolución del órgano directivo que aprueba la admisión.");
        }

        if (comando.VinculoId is { } vinculoId && vinculoId == Guid.Empty)
        {
            return Error.Funcional("E-PER-VINCULO-REQUERIDO", "El identificador del vínculo común no puede ser vacío.");
        }

        if (comando.CertificadoPorDignatarioId is { } certId && certId == Guid.Empty)
        {
            return Error.Funcional(
                "E-PER-DIGNATARIO-CERTIFICADOR",
                "El identificador del dignatario certificador no puede ser vacío.");
        }

        if (comando.Solicitud is null)
        {
            return Error.Funcional(
                "E-PER-SOLICITUD-REQUERIDA",
                "Debe adjuntar la solicitud de ingreso firmada del aspirante a socio.");
        }

        if (comando.Evidencia is null)
        {
            return Error.Funcional(
                "E-PER-EVIDENCIA-REQUERIDA",
                "Debe adjuntar la evidencia del vínculo común del aspirante a socio.");
        }

        return Resultado.Exito();
    }

    private static Resultado<(ArchivoDigital Solicitud, ArchivoDigital Evidencia)> PrepararArchivosAdmision(
        AdmitirSocioComando comando,
        DateTimeOffset ahoraUtc,
        Guid actorId)
    {
        var solicitudEntrada = comando.Solicitud!;
        if (!string.IsNullOrWhiteSpace(solicitudEntrada.TipoDocumental)
            && !string.Equals(solicitudEntrada.TipoDocumental.Trim(), "FORMULARIO", StringComparison.OrdinalIgnoreCase))
        {
            return Error.Funcional(
                "E-CMP-TIPO-DOCUMENTAL",
                "La solicitud firmada de admisión debe registrarse con tipo documental FORMULARIO.");
        }

        var clasifSolicitud = ArchivoDigital.ParsearClasificacion(solicitudEntrada.Clasificacion);
        if (clasifSolicitud.EsFallo)
        {
            return clasifSolicitud.Error;
        }

        var solicitudRes = ArchivoDigital.RegistrarDocumento(
            Guid.CreateVersion7(),
            solicitudEntrada.NombreArchivo,
            TipoDocumental.Formulario,
            clasifSolicitud.Valor,
            solicitudEntrada.Contenido.Span,
            ahoraUtc,
            actorId,
            solicitudEntrada.PoliticaRetencionId,
            solicitudEntrada.ConservarHasta,
            solicitudEntrada.HuellaSha256Esperada,
            solicitudEntrada.TamanoBytesDeclarado);
        if (solicitudRes.EsFallo)
        {
            return solicitudRes.Error;
        }

        var evidenciaEntrada = comando.Evidencia!;
        if (!string.IsNullOrWhiteSpace(evidenciaEntrada.TipoDocumental)
            && !string.Equals(evidenciaEntrada.TipoDocumental.Trim(), "EVIDENCIA", StringComparison.OrdinalIgnoreCase))
        {
            return Error.Funcional(
                "E-CMP-TIPO-DOCUMENTAL",
                "La evidencia del vínculo común debe registrarse con tipo documental EVIDENCIA.");
        }

        var clasifEvidencia = ArchivoDigital.ParsearClasificacion(evidenciaEntrada.Clasificacion);
        if (clasifEvidencia.EsFallo)
        {
            return clasifEvidencia.Error;
        }

        var evidenciaRes = ArchivoDigital.RegistrarEvidencia(
            Guid.CreateVersion7(),
            evidenciaEntrada.NombreArchivo,
            clasifEvidencia.Valor,
            evidenciaEntrada.Contenido.Span,
            ahoraUtc,
            actorId,
            evidenciaEntrada.PoliticaRetencionId,
            evidenciaEntrada.ConservarHasta,
            evidenciaEntrada.HuellaSha256Esperada,
            evidenciaEntrada.TamanoBytesDeclarado);
        if (evidenciaRes.EsFallo)
        {
            return evidenciaRes.Error;
        }

        return (solicitudRes.Valor, evidenciaRes.Valor);
    }

    private async Task LimpiarArchivosHuerfanosAsync(List<Guid> archivoIds)
    {
        if (_almacen is null || archivoIds.Count == 0)
        {
            return;
        }

        foreach (var id in archivoIds)
        {
            await _almacen.EliminarSiExiste(id, CancellationToken.None).ConfigureAwait(false);
        }
    }

    private static string CalcularHuellaSolicitud(AdmitirSocioComando comando)
    {
        var carga = new
        {
            comando.PersonaId,
            comando.ResolucionId,
            comando.VinculoId,
            comando.CertificadoPorDignatarioId,
            DescripcionEvidencia = comando.DescripcionEvidencia?.Trim(),
            FechaSolicitud = comando.FechaSolicitud?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            comando.EsFundador,
            Solicitud = ResumirArchivoParaHuella(comando.Solicitud),
            Evidencia = ResumirArchivoParaHuella(comando.Evidencia),
        };

        var json = JsonSerializer.Serialize(carga);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    private static object? ResumirArchivoParaHuella(ArchivoAdmisionEntrada? entrada)
    {
        if (entrada is null)
        {
            return null;
        }

        var huellaBytes = Convert.ToHexStringLower(SHA256.HashData(entrada.Contenido.Span));
        return new
        {
            Nombre = entrada.NombreArchivo?.Trim(),
            Clasificacion = entrada.Clasificacion?.Trim().ToUpperInvariant(),
            TipoDocumental = entrada.TipoDocumental?.Trim().ToUpperInvariant(),
            entrada.PoliticaRetencionId,
            ConservarHasta = entrada.ConservarHasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            HuellaInformada = entrada.HuellaSha256Esperada?.Trim().ToLowerInvariant(),
            entrada.TamanoBytesDeclarado,
            TamanoReal = entrada.Contenido.Length,
            HuellaContenido = huellaBytes,
        };
    }

    private sealed class EstrategiaAdmitirSocio(
        ServicioAdmitirSocio propietario,
        AdmitirSocioComando comando,
        Guid actorId,
        string huellaSolicitud) : IEstrategiaComandoIdempotente<SocioAdmitidoDto>
    {
        public List<Guid> ArchivosGuardados { get; } = [];

        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionAdmitirSocio;

        public string EntidadTabla => TablaSocio;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => propietario.AutorizarActorEnTransaccionAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<SocioAdmitidoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            propietario.EjecutarAdmisionEnTransaccionAsync(
                transaccion,
                comando,
                actorId,
                huellaSolicitud,
                ArchivosGuardados.Add,
                ct);

        public Resultado<SocioAdmitidoDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var previo = existente.Como<SocioAdmitidoDto>();
            return string.Equals(previo.HuellaSolicitud, huellaSolicitud, StringComparison.Ordinal)
                ? previo
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con una solicitud de admisión distinta.");
        }
    }
}
