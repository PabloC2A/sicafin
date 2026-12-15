using System.Data.Common;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ProteccionDatos;
using SICAFIN.Dominio.Socios;


namespace SICAFIN.Aplicacion.ControlAcceso;

/// <summary>Comando idempotente para registrar una solicitud de derechos LOPDP del titular.</summary>
public sealed record RegistrarSolicitudDerechoComando(
    Guid ComandoId,
    Guid SocioId,
    string Derecho,
    DateTimeOffset? RecibidaUtc = null);

/// <summary>Comando idempotente para registrar la respuesta motivada a una solicitud LOPDP.</summary>
public sealed record ResponderSolicitudDerechoComando(
    Guid ComandoId,
    Guid SolicitudDerechoId,
    string Resultado,
    string Motivo,
    string? SustentoConservacion = null,
    DateTimeOffset? RespondidaUtc = null);

/// <summary>Comando idempotente para exportar los datos del titular en formato estructurado.</summary>
public sealed record ExportarDatosPortabilidadComando(
    Guid ComandoId,
    Guid SolicitudDerechoId,
    string Formato,
    bool TitularAcreditado = true,
    bool TratamientoAutomatizado = true,
    bool ExisteExcepcionLegal = false,
    string? DetalleExcepcionLegal = null);

/// <summary>Proyección libre de dominio de una solicitud de derechos del titular.</summary>
public sealed record SolicitudDerechoDto(
    Guid SolicitudDerechoId,
    Guid SocioId,
    string Derecho,
    DateTimeOffset RecibidaUtc,
    DateOnly FechaLimite,
    DateTimeOffset? RespondidaUtc,
    string? Resultado,
    string CodigoParametroPlazo,
    bool SubsisteConservacionLegal,
    string? SustentoConservacion,
    Guid? AccesoDatoId,
    string Huella);

/// <summary>Resultado libre de dominio de la exportación estructurada de portabilidad.</summary>
public sealed record ExportacionPortabilidadDto(
    Guid SolicitudDerechoId,
    Guid SocioId,
    string Formato,
    string TipoContenido,
    string NombreArchivo,
    byte[] Contenido,
    string HuellaSha256,
    Guid AccesoDatoId,
    DateTimeOffset ExportadoEnUtc,
    string HuellaSolicitud);

/// <summary>
/// Caso de uso Atender derechos del titular:
/// registra solicitudes LOPDP calculando su fecha límite desde <c>reg_parametro_normativo</c>
/// (<c>PLAZO_SUSPENSION_DATOS</c> / <c>PLAZO_DERECHOS_TITULAR</c>), documenta respuestas motivadas
/// respetando la conservación documental sin borrado físico en V1 y genera exportaciones estructuradas
/// de portabilidad (<c>CSV</c>/<c>JSON</c>) dejando traza en <c>aud_log_acceso_dato</c> y bitácora.
/// </summary>
public sealed class ServicioAtenderDerechosDelTitular(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    ISolicitudDerechoDatosRepositorio solicitudes,
    IAccesoDatoPersonalRepositorio accesos,
    IParametrosVigentes parametrosVigentes,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    ITraductorErrores traductorErrores,
    TimeProvider reloj)
{
    /// <summary>Código del permiso funcional asignado al caso de uso.</summary>
    public const string PermisoAtenderDerechosDelTitular = "d13.atender_derechos_del_titular";

    private const string TablaSolicitudes = "aud_solicitud_derecho_datos";
    private const string OperacionRegistrar = "D13.RegistrarSolicitudDerecho";
    private const string OperacionResponder = "D13.ResponderSolicitudDerecho";
    private const string OperacionExportar = "D13.ExportarDatosPortabilidad";

    private static readonly JsonSerializerOptions OpcionesJsonPortabilidad = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };

    /// <summary>
    /// Registra una solicitud de derechos del titular calculando su fecha límite con
    /// <see cref="IParametrosVigentes.ObtenerVigente"/> y registrando el acceso en <c>aud_log_acceso_dato</c>
    /// (<c>ServicioAtenderDerechosDelTitular.registrarSolicitud</c>).
    /// </summary>
    public Task<RespuestaAplicacion<SolicitudDerechoDto>> RegistrarSolicitud(
        RegistrarSolicitudDerechoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!ValidarSesionActiva(out var actorId, out var sesionId, out var errorSesion))
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<SolicitudDerechoDto>(errorSesion!));
        }

        if (comando.ComandoId == Guid.Empty || comando.ComandoId.Version != 7)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<SolicitudDerechoDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando debe ser un UUID versión 7 válido."));
        }

        if (comando.SocioId == Guid.Empty)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<SolicitudDerechoDto>(
                "E-PER-SOCIO-ID",
                "El identificador del socio titular es obligatorio."));
        }

        var derechoRes = SolicitudDerechoDatos.ParsearDerecho(comando.Derecho);
        if (derechoRes.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<SolicitudDerechoDto>(
                derechoRes.Error.Codigo,
                derechoRes.Error.Mensaje));
        }

        var recibidaUtc = (comando.RecibidaUtc ?? reloj.GetUtcNow()).ToUniversalTime();
        var derechoTexto = SolicitudDerechoDatos.DerechoATexto(derechoRes.Valor);
        var huella = CalcularHuellaRegistro(comando.SocioId, derechoTexto, recibidaUtc);

        return ejecutor.EjecutarParaServicio(
            new EstrategiaRegistrarSolicitud(
                this,
                comando.ComandoId,
                actorId,
                sesionId,
                comando.SocioId,
                derechoRes.Valor,
                recibidaUtc,
                huella),
            ct);
    }

    /// <summary>
    /// Registra la respuesta motivada a una solicitud LOPDP verificando conservación documental
    /// sin borrado físico y trazando el evento en bitácora (<c>ServicioAtenderDerechosDelTitular.responder</c>;
    /// ).
    /// </summary>
    public Task<RespuestaAplicacion<SolicitudDerechoDto>> Responder(
        ResponderSolicitudDerechoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!ValidarSesionActiva(out var actorId, out var sesionId, out var errorSesion))
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<SolicitudDerechoDto>(errorSesion!));
        }

        if (comando.ComandoId == Guid.Empty || comando.ComandoId.Version != 7)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<SolicitudDerechoDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando debe ser un UUID versión 7 válido."));
        }

        if (comando.SolicitudDerechoId == Guid.Empty)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<SolicitudDerechoDto>(
                "E-AUD-SOLICITUD-ID",
                "El identificador de la solicitud de derechos es obligatorio."));
        }

        var resultadoRes = SolicitudDerechoDatos.ParsearResultado(comando.Resultado);
        if (resultadoRes.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<SolicitudDerechoDto>(
                resultadoRes.Error.Codigo,
                resultadoRes.Error.Mensaje));
        }

        var respondidaUtc = (comando.RespondidaUtc ?? reloj.GetUtcNow()).ToUniversalTime();
        var huella = CalcularHuellaRespuesta(
            comando.SolicitudDerechoId,
            SolicitudDerechoDatos.ResultadoATexto(resultadoRes.Valor),
            comando.Motivo,
            comando.SustentoConservacion);

        return ejecutor.EjecutarParaServicio(
            new EstrategiaResponderSolicitud(
                this,
                comando.ComandoId,
                actorId,
                sesionId,
                comando.SolicitudDerechoId,
                resultadoRes.Valor,
                comando.Motivo,
                comando.SustentoConservacion,
                respondidaUtc,
                huella),
            ct);
    }

    /// <summary>
    /// Genera la exportación estructurada (<c>CSV</c> o <c>JSON</c>) de los datos del propio titular
    /// verificando las condiciones de <c>LOPDP Arts. 17–18</c> y dejando traza en <c>aud_log_acceso_dato</c>
    /// y en bitácora (<c>ServicioAtenderDerechosDelTitular.exportarDatosPortabilidad</c>).
    /// </summary>
    public Task<RespuestaAplicacion<ExportacionPortabilidadDto>> ExportarDatosPortabilidad(
        ExportarDatosPortabilidadComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!ValidarSesionActiva(out var actorId, out var sesionId, out var errorSesion))
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<ExportacionPortabilidadDto>(errorSesion!));
        }

        if (comando.ComandoId == Guid.Empty || comando.ComandoId.Version != 7)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<ExportacionPortabilidadDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando debe ser un UUID versión 7 válido."));
        }

        if (comando.SolicitudDerechoId == Guid.Empty)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<ExportacionPortabilidadDto>(
                "E-AUD-SOLICITUD-ID",
                "El identificador de la solicitud de derechos es obligatorio."));
        }

        var formatoRes = SolicitudDerechoDatos.ParsearFormatoPortabilidad(comando.Formato);
        if (formatoRes.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<ExportacionPortabilidadDto>(
                formatoRes.Error.Codigo,
                formatoRes.Error.Mensaje));
        }

        var formatoTexto = SolicitudDerechoDatos.FormatoPortabilidadATexto(formatoRes.Valor);
        var huella = CalcularHuellaExportacion(
            comando.SolicitudDerechoId,
            formatoTexto,
            comando.TitularAcreditado,
            comando.TratamientoAutomatizado,
            comando.ExisteExcepcionLegal,
            comando.DetalleExcepcionLegal);

        return ejecutor.EjecutarParaServicio(
            new EstrategiaExportarPortabilidad(
                this,
                comando.ComandoId,
                actorId,
                sesionId,
                comando.SolicitudDerechoId,
                formatoRes.Valor,
                comando.TitularAcreditado,
                comando.TratamientoAutomatizado,
                comando.ExisteExcepcionLegal,
                comando.DetalleExcepcionLegal,
                huella),
            ct);
    }

    /// <summary>Consulta las solicitudes de derechos del titular registradas, opcionalmente filtradas por socio.</summary>
    public async Task<RespuestaAplicacion<IReadOnlyList<SolicitudDerechoDto>>> ListarSolicitudes(
        Guid? socioId = null,
        CancellationToken ct = default)
    {
        if (!ValidarSesionActiva(out var actorId, out _, out var errorSesion))
        {
            return RespuestaAplicacion.Fallo<IReadOnlyList<SolicitudDerechoDto>>(errorSesion!);
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await AutorizarActorAsync(tx, actorId, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Fallo<IReadOnlyList<SolicitudDerechoDto>>(
                    autorizado.Error.Codigo,
                    autorizado.Error.Mensaje,
                    autorizado.Error.Tipo == TipoError.Tecnico);
            }

            var lista = await solicitudes.Listar(tx, socioId, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);

            return RespuestaAplicacion.Exito<IReadOnlyList<SolicitudDerechoDto>>(
                [.. lista.Select(static s => MapearSolicitud(s, subsisteConservacion: false, sustento: null, accesoDatoId: null, huella: string.Empty))]);
        }
        catch (DbException ex)
        {
            var error = traductorErrores.Traducir(ex);
            return RespuestaAplicacion.Fallo<IReadOnlyList<SolicitudDerechoDto>>(
                error.Codigo,
                error.Mensaje,
                error.Tipo == TipoError.Tecnico);
        }
    }

    private async Task<Resultado<SalidaComando<SolicitudDerechoDto>>> EjecutarRegistroAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid sesionId,
        Guid socioId,
        DerechoTitular derecho,
        DateTimeOffset recibidaUtc,
        string huella,
        CancellationToken ct)
    {
        if (!await solicitudes.SocioExiste(tx, socioId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-PER-SOCIO-NO-ENCONTRADO",
                "El socio titular indicado no existe en el registro institucional.");
        }

        var fechaRecepcion = FechaInstitucional.DesdeUtc(recibidaUtc);
        var codigoParametro = SolicitudDerechoDatos.ObtenerCodigoParametroPlazo(derecho);
        var parametro = await parametrosVigentes.ObtenerVigente(codigoParametro, fechaRecepcion, ct).ConfigureAwait(false);
        if (parametro is null)
        {
            return Error.Funcional(
                "E-REG-PARAMETRO-NO-VIGENTE",
                $"No existe un parámetro normativo vigente '{codigoParametro}' para la fecha de recepción {fechaRecepcion:yyyy-MM-dd}.");
        }

        IReadOnlyList<DateOnly>? feriadosVigentes = null;
        if (string.Equals(parametro.Unidad, "DIAS_TERMINO", StringComparison.OrdinalIgnoreCase))
        {
            var limiteBusqueda = fechaRecepcion.AddDays(Math.Min(3650, (int)parametro.Valor * 3 + 30));
            feriadosVigentes = await solicitudes.ListarFeriadosVigentes(tx, fechaRecepcion, limiteBusqueda, ct).ConfigureAwait(false);
        }

        var fechaLimiteRes = SolicitudDerechoDatos.CalcularFechaLimite(
            fechaRecepcion,
            parametro.Valor,
            parametro.Unidad,
            feriadosVigentes);
        if (fechaLimiteRes.EsFallo)
        {
            return fechaLimiteRes.Error;
        }

        var solicitudId = Guid.CreateVersion7();
        var creacion = SolicitudDerechoDatos.Registrar(
            solicitudId,
            socioId,
            derecho,
            recibidaUtc,
            fechaLimiteRes.Valor);
        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        var entidad = creacion.Valor;
        await solicitudes.Insertar(tx, entidad, ct).ConfigureAwait(false);

        var accesoRes = AccesoDatoPersonal.Crear(
            Guid.CreateVersion7(),
            sesionId,
            socioId,
            $"DERECHO_TITULAR_{entidad.DerechoComoTexto()}",
            $"Recepción y verificación de solicitud LOPDP ({entidad.SolicitudDerechoId:D})",
            recibidaUtc);
        if (accesoRes.EsFallo)
        {
            return accesoRes.Error;
        }

        await accesos.Insertar(tx, accesoRes.Valor, ct).ConfigureAwait(false);

        var conservacion = await solicitudes.EvaluarConservacionDocumental(tx, socioId, fechaRecepcion, ct).ConfigureAwait(false);
        var dto = MapearSolicitud(
            entidad,
            conservacion.SubsisteConservacionLegal,
            conservacion.SubsisteConservacionLegal ? conservacion.ResumenSustento : null,
            accesoRes.Valor.AccesoId,
            huella);

        return new SalidaComando<SolicitudDerechoDto>(entidad.SolicitudDerechoId.ToString("D"), dto);
    }

    private async Task<Resultado<SalidaComando<SolicitudDerechoDto>>> EjecutarRespuestaAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid sesionId,
        Guid solicitudDerechoId,
        ResultadoSolicitudDerecho resultado,
        string motivo,
        string? sustentoConservacion,
        DateTimeOffset respondidaUtc,
        string huella,
        CancellationToken ct)
    {
        var entidad = await solicitudes.ObtenerPorId(tx, solicitudDerechoId, ct).ConfigureAwait(false);
        if (entidad is null)
        {
            return Error.Funcional(
                "E-AUD-SOLICITUD-NO-ENCONTRADA",
                "La solicitud de derechos del titular indicada no existe.");
        }

        var valorAnteriorJson = JsonSerializer.Serialize(new
        {
            solicitud_derecho_id = entidad.SolicitudDerechoId.ToString("D"),
            socio_id = entidad.SocioId.ToString("D"),
            derecho = entidad.DerechoComoTexto(),
            respondida = entidad.RespondidaUtc?.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            resultado = entidad.Resultado is { } rPrev ? SolicitudDerechoDatos.ResultadoATexto(rPrev) : null,
        });

        var fechaReferencia = FechaInstitucional.DesdeUtc(respondidaUtc);
        var conservacion = await solicitudes.EvaluarConservacionDocumental(tx, entidad.SocioId, fechaReferencia, ct).ConfigureAwait(false);
        var sustentoAplicado = string.IsNullOrWhiteSpace(sustentoConservacion)
            ? null
            : sustentoConservacion.Trim();

        var respuestaDominio = entidad.Responder(
            respondidaUtc,
            resultado,
            motivo,
            conservacion.SubsisteConservacionLegal,
            sustentoAplicado);
        if (respuestaDominio.EsFallo)
        {
            return respuestaDominio.Error;
        }

        await solicitudes.ActualizarRespuesta(tx, entidad, ct).ConfigureAwait(false);

        var motivoTrazado = sustentoAplicado is null
            ? motivo.Trim()
            : $"{motivo.Trim()} | Sustento conservación: {sustentoAplicado}";

        var accesoRes = AccesoDatoPersonal.Crear(
            Guid.CreateVersion7(),
            sesionId,
            entidad.SocioId,
            $"ATENCION_DERECHO_{entidad.DerechoComoTexto()}",
            $"Respuesta {SolicitudDerechoDatos.ResultadoATexto(resultado)} a solicitud {entidad.SolicitudDerechoId:D}: {motivoTrazado}",
            respondidaUtc);
        if (accesoRes.EsFallo)
        {
            return accesoRes.Error;
        }

        await accesos.Insertar(tx, accesoRes.Valor, ct).ConfigureAwait(false);

        var valorNuevoJson = JsonSerializer.Serialize(new
        {
            solicitud_derecho_id = entidad.SolicitudDerechoId.ToString("D"),
            socio_id = entidad.SocioId.ToString("D"),
            derecho = entidad.DerechoComoTexto(),
            respondida = entidad.RespondidaUtc!.Value.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            resultado = SolicitudDerechoDatos.ResultadoATexto(resultado),
            sustento_conservacion = sustentoAplicado,
            conservacion_legal_activa = conservacion.SubsisteConservacionLegal,
        });

        await solicitudes.RegistrarEventoBitacora(
            tx,
            TablaSolicitudes,
            entidad.SolicitudDerechoId.ToString("D"),
            "UPDATE",
            valorAnteriorJson,
            valorNuevoJson,
            motivoTrazado,
            respondidaUtc,
            ct).ConfigureAwait(false);

        var dto = MapearSolicitud(
            entidad,
            conservacion.SubsisteConservacionLegal,
            sustentoAplicado,
            accesoRes.Valor.AccesoId,
            huella);

        return new SalidaComando<SolicitudDerechoDto>(entidad.SolicitudDerechoId.ToString("D"), dto);
    }

    private async Task<Resultado<SalidaComando<ExportacionPortabilidadDto>>> EjecutarExportacionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid sesionId,
        Guid solicitudDerechoId,
        FormatoExportacionPortabilidad formato,
        bool titularAcreditado,
        bool tratamientoAutomatizado,
        bool existeExcepcionLegal,
        string? detalleExcepcionLegal,
        string huella,
        CancellationToken ct)
    {
        var entidad = await solicitudes.ObtenerPorId(tx, solicitudDerechoId, ct).ConfigureAwait(false);
        if (entidad is null)
        {
            return Error.Funcional(
                "E-AUD-SOLICITUD-NO-ENCONTRADA",
                "La solicitud de derechos del titular indicada no existe.");
        }

        var validacion = entidad.ValidarPortabilidad(
            titularAcreditado,
            tratamientoAutomatizado,
            existeExcepcionLegal,
            detalleExcepcionLegal);
        if (validacion.EsFallo)
        {
            return validacion.Error;
        }

        var datos = await solicitudes.ObtenerDatosPortabilidad(tx, entidad.SocioId, ct).ConfigureAwait(false);
        if (datos is null)
        {
            return Error.Funcional(
                "E-PER-SOCIO-NO-ENCONTRADO",
                "No se encontraron datos del titular para la exportación de portabilidad.");
        }

        if (string.IsNullOrWhiteSpace(datos.Identificacion) || string.IsNullOrWhiteSpace(datos.NumeroSocio))
        {
            return Error.Funcional(
                "E-AUD-SOLICITANTE-NO-ACREDITADO",
                "No es posible verificar la identidad persistida del titular para la exportación de portabilidad.");
        }

        var ahoraUtc = reloj.GetUtcNow().ToUniversalTime();
        var (contenido, tipoContenido, extension) = GenerarArchivoPortabilidad(datos, formato, ahoraUtc);
        var huellaArchivo = Convert.ToHexStringLower(SHA256.HashData(contenido));
        var formatoTexto = SolicitudDerechoDatos.FormatoPortabilidadATexto(formato);
        var nombreArchivo = string.Create(
            CultureInfo.InvariantCulture,
            $"portabilidad-lopdp-{datos.NumeroSocio}-{entidad.SolicitudDerechoId:D}.{extension}");

        var accesoRes = AccesoDatoPersonal.Crear(
            Guid.CreateVersion7(),
            sesionId,
            entidad.SocioId,
            $"PORTABILIDAD_{formatoTexto}",
            $"Exportación estructurada de datos personales LOPDP Art. 17 para solicitud {entidad.SolicitudDerechoId:D} (archivo {nombreArchivo})",
            ahoraUtc);
        if (accesoRes.EsFallo)
        {
            return accesoRes.Error;
        }

        await accesos.Insertar(tx, accesoRes.Valor, ct).ConfigureAwait(false);

        var valorNuevoJson = JsonSerializer.Serialize(new
        {
            solicitud_derecho_id = entidad.SolicitudDerechoId.ToString("D"),
            socio_id = entidad.SocioId.ToString("D"),
            formato = formatoTexto,
            nombre_archivo = nombreArchivo,
            huella_sha256 = huellaArchivo,
            tamano_bytes = contenido.Length,
            acceso_id = accesoRes.Valor.AccesoId.ToString("D"),
        });

        await solicitudes.RegistrarEventoBitacora(
            tx,
            TablaSolicitudes,
            entidad.SolicitudDerechoId.ToString("D"),
            "EXPORTACION",
            valorAnteriorJson: null,
            valorNuevoJson,
            $"Exportación estructurada LOPDP Art. 17 ({formatoTexto}) sin borrado físico ni datos de terceros.",
            ahoraUtc,
            ct).ConfigureAwait(false);

        var dto = new ExportacionPortabilidadDto(
            entidad.SolicitudDerechoId,
            entidad.SocioId,
            formatoTexto,
            tipoContenido,
            nombreArchivo,
            contenido,
            huellaArchivo,
            accesoRes.Valor.AccesoId,
            ahoraUtc,
            huella);

        return new SalidaComando<ExportacionPortabilidadDto>(entidad.SolicitudDerechoId.ToString("D"), dto);
    }

    private static (byte[] Contenido, string TipoContenido, string Extension) GenerarArchivoPortabilidad(
        DatosPortabilidadTitular datos,
        FormatoExportacionPortabilidad formato,
        DateTimeOffset exportadoEnUtc)
    {
        if (formato == FormatoExportacionPortabilidad.Json)
        {
            var payload = new
            {
                norma = "LOPDP Arts. 17-18; SPDP-SPD-2025-0030-R Art. 22",
                exportadoEnUtc = exportadoEnUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                titular = new
                {
                    socioId = datos.SocioId,
                    personaId = datos.PersonaId,
                    numeroSocio = datos.NumeroSocio,
                    fechaIngreso = datos.FechaIngreso.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    estadoSocio = datos.EstadoSocio,
                    tipoPersona = datos.TipoPersona,
                    tipoIdentificacion = datos.TipoIdentificacion,
                    identificacion = datos.Identificacion,
                    nombres = datos.Nombres,
                    apellidos = datos.Apellidos,
                    razonSocial = datos.RazonSocial,
                    fechaNacimiento = datos.FechaNacimiento.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    genero = datos.Genero,
                    estadoCivil = datos.EstadoCivil,
                    nacionalidad = datos.Nacionalidad,
                    ingresoMensualCentavos = datos.IngresoMensualCentavos,
                },
                direcciones = datos.Direcciones.Select(static d => new
                {
                    tipo = d.Tipo,
                    parroquiaId = d.ParroquiaId,
                    direccion = d.Direccion,
                    referencia = d.Referencia,
                    vigenteDesde = d.VigenteDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    vigenteHasta = d.VigenteHasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                }),
                contactos = datos.Contactos,
                consentimientos = datos.Consentimientos.Select(static c => new
                {
                    consentimientoId = c.ConsentimientoId,
                    finalidad = c.Finalidad,
                    otorgado = c.Otorgado,
                    fechaUtc = c.FechaUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                }),
                cuentasAhorro = datos.CuentasAhorro.Select(static a => new
                {
                    numeroCuenta = a.NumeroCuenta,
                    fechaApertura = a.FechaApertura.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    saldoContableCentavos = a.SaldoContableCentavos,
                    saldoBloqueadoCentavos = a.SaldoBloqueadoCentavos,
                    estado = a.Estado,
                }),
                creditos = datos.Creditos.Select(static c => new
                {
                    numeroOperacion = c.NumeroOperacion,
                    fechaConcesion = c.FechaConcesion.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    fechaVencimiento = c.FechaVencimiento.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    montoCentavos = c.MontoCentavos,
                    saldoCapitalCentavos = c.SaldoCapitalCentavos,
                    estado = c.Estado,
                }),
            };

            return (
                JsonSerializer.SerializeToUtf8Bytes(payload, OpcionesJsonPortabilidad),
                "application/json; charset=utf-8",
                "json");
        }

        var sb = new StringBuilder();
        sb.AppendLine("seccion,clave,campo,valor");
        AgregarCsv(sb, "TITULAR", datos.NumeroSocio, "socio_id", datos.SocioId.ToString("D"));
        AgregarCsv(sb, "TITULAR", datos.NumeroSocio, "persona_id", datos.PersonaId.ToString("D"));
        AgregarCsv(sb, "TITULAR", datos.NumeroSocio, "tipo_identificacion", datos.TipoIdentificacion);
        AgregarCsv(sb, "TITULAR", datos.NumeroSocio, "identificacion", datos.Identificacion);
        AgregarCsv(sb, "TITULAR", datos.NumeroSocio, "nombres", datos.Nombres);
        AgregarCsv(sb, "TITULAR", datos.NumeroSocio, "apellidos", datos.Apellidos ?? string.Empty);
        AgregarCsv(sb, "TITULAR", datos.NumeroSocio, "razon_social", datos.RazonSocial ?? string.Empty);
        AgregarCsv(sb, "TITULAR", datos.NumeroSocio, "fecha_nacimiento", datos.FechaNacimiento.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        AgregarCsv(sb, "TITULAR", datos.NumeroSocio, "estado_civil", datos.EstadoCivil);
        AgregarCsv(sb, "TITULAR", datos.NumeroSocio, "nacionalidad", datos.Nacionalidad);
        AgregarCsv(sb, "TITULAR", datos.NumeroSocio, "ingreso_mensual_centavos", datos.IngresoMensualCentavos.ToString(CultureInfo.InvariantCulture));
        AgregarCsv(sb, "TITULAR", datos.NumeroSocio, "estado_socio", datos.EstadoSocio);

        for (var i = 0; i < datos.Direcciones.Count; i++)
        {
            var d = datos.Direcciones[i];
            var clave = string.Create(CultureInfo.InvariantCulture, $"DIR-{i + 1}");
            AgregarCsv(sb, "DIRECCION", clave, "tipo", d.Tipo);
            AgregarCsv(sb, "DIRECCION", clave, "parroquia_id", d.ParroquiaId);
            AgregarCsv(sb, "DIRECCION", clave, "direccion", d.Direccion);
        }

        for (var i = 0; i < datos.Contactos.Count; i++)
        {
            var c = datos.Contactos[i];
            var clave = string.Create(CultureInfo.InvariantCulture, $"CTO-{i + 1}");
            AgregarCsv(sb, "CONTACTO", clave, c.Tipo, c.Valor);
        }

        foreach (var c in datos.Consentimientos)
        {
            var clave = c.ConsentimientoId.ToString("D");
            AgregarCsv(sb, "CONSENTIMIENTO", clave, "finalidad", c.Finalidad);
            AgregarCsv(sb, "CONSENTIMIENTO", clave, "otorgado", c.Otorgado ? "1" : "0");
            AgregarCsv(sb, "CONSENTIMIENTO", clave, "fecha_utc", c.FechaUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture));
        }

        foreach (var a in datos.CuentasAhorro)
        {
            AgregarCsv(sb, "AHORRO", a.NumeroCuenta, "saldo_contable_centavos", a.SaldoContableCentavos.ToString(CultureInfo.InvariantCulture));
            AgregarCsv(sb, "AHORRO", a.NumeroCuenta, "estado", a.Estado);
        }

        foreach (var cr in datos.Creditos)
        {
            AgregarCsv(sb, "CREDITO", cr.NumeroOperacion, "monto_centavos", cr.MontoCentavos.ToString(CultureInfo.InvariantCulture));
            AgregarCsv(sb, "CREDITO", cr.NumeroOperacion, "saldo_capital_centavos", cr.SaldoCapitalCentavos.ToString(CultureInfo.InvariantCulture));
            AgregarCsv(sb, "CREDITO", cr.NumeroOperacion, "estado", cr.Estado);
        }

        return (
            Encoding.UTF8.GetBytes(sb.ToString()),
            "text/csv; charset=utf-8",
            "csv");
    }

    private static void AgregarCsv(StringBuilder sb, string seccion, string clave, string campo, string valor)
    {
        sb.Append(EscaparCsv(seccion)).Append(',')
            .Append(EscaparCsv(clave)).Append(',')
            .Append(EscaparCsv(campo)).Append(',')
            .Append(EscaparCsv(valor)).AppendLine();
    }

    private static string EscaparCsv(string valor)
    {
        if (string.IsNullOrEmpty(valor))
        {
            return string.Empty;
        }

        // Defensa contra CSV Formula Injection (OWASP): neutralizar prefijos ejecutables en hojas de cálculo.
        var seguro = valor[0] is '=' or '+' or '-' or '@' or '\t' or '\r'
            ? $"'{valor}"
            : valor;

        if (!seguro.Contains(',') && !seguro.Contains('"') && !seguro.Contains('\r') && !seguro.Contains('\n'))
        {
            return seguro;
        }

        return $"\"{seguro.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }

    private bool ValidarSesionActiva(out Guid actorId, out Guid sesionId, out ErrorAplicacion? error)
    {
        if (!sesion.Autenticada || sesion.EsSistema ||
            sesion.UsuarioId is not { } usuario || usuario == Guid.Empty ||
            sesion.SesionId is not { } sesionActual || sesionActual == Guid.Empty)
        {
            actorId = Guid.Empty;
            sesionId = Guid.Empty;
            error = ErrorAplicacion.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión humana autenticada de administrador para atender derechos del titular.");
            return false;
        }

        actorId = usuario;
        sesionId = sesionActual;
        error = null;
        return true;
    }

    private async Task<Resultado> AutorizarActorAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        var autorizacion = PoliticaAutorizacion
            .PermisoEfectivo(
                PermisoAtenderDerechosDelTitular,
                "Se requiere el permiso vigente d13.atender_derechos_del_titular para atender derechos del titular.")
            .Evaluar(rolesYPermisos);
        return autorizacion.EsFallo
            ? Error.Funcional("E-SEG-PERMISO-DENEGADO", autorizacion.Error.Mensaje)
            : Resultado.Exito();
    }

    private static SolicitudDerechoDto MapearSolicitud(
        SolicitudDerechoDatos entidad,
        bool subsisteConservacion,
        string? sustento,
        Guid? accesoDatoId,
        string huella) =>
        new(
            entidad.SolicitudDerechoId,
            entidad.SocioId,
            entidad.DerechoComoTexto(),
            entidad.RecibidaUtc,
            entidad.FechaLimite,
            entidad.RespondidaUtc,
            entidad.Resultado is { } r ? SolicitudDerechoDatos.ResultadoATexto(r) : null,
            SolicitudDerechoDatos.ObtenerCodigoParametroPlazo(entidad.Derecho),
            subsisteConservacion,
            sustento,
            accesoDatoId,
            huella);

    private static string CalcularHuellaRegistro(Guid socioId, string derecho, DateTimeOffset recibidaUtc)
    {
        var canonico = JsonSerializer.SerializeToUtf8Bytes(new
        {
            Tipo = "REGISTRO",
            SocioId = socioId.ToString("D"),
            Derecho = derecho,
            RecibidaUtc = recibidaUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
        });

        return Convert.ToHexStringLower(SHA256.HashData(canonico));
    }

    private static string CalcularHuellaRespuesta(
        Guid solicitudDerechoId,
        string resultado,
        string? motivo,
        string? sustentoConservacion)
    {
        var canonico = JsonSerializer.SerializeToUtf8Bytes(new
        {
            Tipo = "RESPUESTA",
            SolicitudDerechoId = solicitudDerechoId.ToString("D"),
            Resultado = resultado,
            Motivo = (motivo ?? string.Empty).Trim(),
            SustentoConservacion = (sustentoConservacion ?? string.Empty).Trim(),
        });

        return Convert.ToHexStringLower(SHA256.HashData(canonico));
    }

    private static string CalcularHuellaExportacion(
        Guid solicitudDerechoId,
        string formato,
        bool titularAcreditado,
        bool tratamientoAutomatizado,
        bool existeExcepcionLegal,
        string? detalleExcepcionLegal)
    {
        var canonico = JsonSerializer.SerializeToUtf8Bytes(new
        {
            Tipo = "PORTABILIDAD",
            SolicitudDerechoId = solicitudDerechoId.ToString("D"),
            Formato = formato,
            TitularAcreditado = titularAcreditado,
            TratamientoAutomatizado = tratamientoAutomatizado,
            ExisteExcepcionLegal = existeExcepcionLegal,
            DetalleExcepcionLegal = (detalleExcepcionLegal ?? string.Empty).Trim(),
        });

        return Convert.ToHexStringLower(SHA256.HashData(canonico));
    }

    private sealed class EstrategiaRegistrarSolicitud(
        ServicioAtenderDerechosDelTitular servicio,
        Guid comandoId,
        Guid actorId,
        Guid sesionId,
        Guid socioId,
        DerechoTitular derecho,
        DateTimeOffset recibidaUtc,
        string huella) : IEstrategiaComandoIdempotente<SolicitudDerechoDto>
    {
        public Guid ComandoId => comandoId;
        public string Operacion => OperacionRegistrar;
        public string EntidadTabla => TablaSolicitudes;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<SolicitudDerechoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarRegistroAsync(transaccion, sesionId, socioId, derecho, recibidaUtc, huella, ct);

        public Resultado<SolicitudDerechoDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            var guardado = existente.Como<SolicitudDerechoDto>();
            return string.Equals(guardado.Huella, huella, StringComparison.Ordinal)
                ? guardado
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con parámetros distintos.");
        }
    }

    private sealed class EstrategiaResponderSolicitud(
        ServicioAtenderDerechosDelTitular servicio,
        Guid comandoId,
        Guid actorId,
        Guid sesionId,
        Guid solicitudDerechoId,
        ResultadoSolicitudDerecho resultado,
        string motivo,
        string? sustentoConservacion,
        DateTimeOffset respondidaUtc,
        string huella) : IEstrategiaComandoIdempotente<SolicitudDerechoDto>
    {
        public Guid ComandoId => comandoId;
        public string Operacion => OperacionResponder;
        public string EntidadTabla => TablaSolicitudes;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<SolicitudDerechoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarRespuestaAsync(
                transaccion,
                sesionId,
                solicitudDerechoId,
                resultado,
                motivo,
                sustentoConservacion,
                respondidaUtc,
                huella,
                ct);

        public Resultado<SolicitudDerechoDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            var guardado = existente.Como<SolicitudDerechoDto>();
            return string.Equals(guardado.Huella, huella, StringComparison.Ordinal)
                ? guardado
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con parámetros distintos.");
        }
    }

    private sealed class EstrategiaExportarPortabilidad(
        ServicioAtenderDerechosDelTitular servicio,
        Guid comandoId,
        Guid actorId,
        Guid sesionId,
        Guid solicitudDerechoId,
        FormatoExportacionPortabilidad formato,
        bool titularAcreditado,
        bool tratamientoAutomatizado,
        bool existeExcepcionLegal,
        string? detalleExcepcionLegal,
        string huella) : IEstrategiaComandoIdempotente<ExportacionPortabilidadDto>
    {
        public Guid ComandoId => comandoId;
        public string Operacion => OperacionExportar;
        public string EntidadTabla => TablaSolicitudes;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<ExportacionPortabilidadDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarExportacionAsync(
                transaccion,
                sesionId,
                solicitudDerechoId,
                formato,
                titularAcreditado,
                tratamientoAutomatizado,
                existeExcepcionLegal,
                detalleExcepcionLegal,
                huella,
                ct);

        public Resultado<ExportacionPortabilidadDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            var guardado = existente.Como<ExportacionPortabilidadDto>();
            return string.Equals(guardado.HuellaSolicitud, huella, StringComparison.Ordinal)
                ? guardado
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con parámetros distintos.");
        }
    }
}
