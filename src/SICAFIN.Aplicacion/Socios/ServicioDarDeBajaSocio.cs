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
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Dominio.Institucion;
using SICAFIN.Dominio.Socios;


namespace SICAFIN.Aplicacion.Socios;

/// <summary>Comando idempotente para dar de baja a un socio activo.</summary>
public sealed record DarDeBajaSocioComando(
    Guid ComandoId,
    Guid SocioId,
    string Causa,
    DateOnly? FechaSolicitud = null,
    string? MotivoSalida = null,
    Guid? ResolucionId = null,
    Guid? ArchivoRespaldoId = null,
    ArchivoAdmisionEntrada? DocumentoRespaldo = null,
    Guid? AutorizacionExternaId = null);

/// <summary>
/// Proyección DTO del socio dado de baja, su asiento histórico inmutable y alertas normativas
/// . Libre de tipos de <c>SICAFIN.Dominio</c>.
/// </summary>
public sealed record SocioDadoDeBajaDto(
    Guid SocioId,
    Guid PersonaId,
    string NumeroSocio,
    string EstadoAnterior,
    string EstadoNuevo,
    string Causa,
    DateOnly FechaSolicitud,
    DateOnly FechaSalida,
    string MotivoSalida,
    Guid HistId,
    Guid? ResolucionId,
    Guid? ArchivoRespaldoId,
    bool LiquidacionPendiente,
    bool EsGaranteCreditoVigente,
    int CreditosGarantizadosVigentes,
    string ReglaSocioGaranteAplicada,
    string? AvisoGarante,
    bool AlertaMinimoSocios,
    int SociosActivosRestantes,
    long MinimoSociosNormativo,
    string? MensajeAlertaMinimoSocios,
    string HuellaSolicitud);

/// <summary>
/// Caso de uso Dar de baja socio:
/// valida que el socio esté <c>ACTIVO</c>, verifica que no sea dignatario en funciones,
/// aplica la regla institucional si es garante de créditos vigentes, archiva o valida el
/// respaldo documental (solicitud de retiro, resolución de exclusión o acta de defunción),
/// transiciona el estado a <c>RETIRADO</c>, <c>EXCLUIDO</c> o <c>FALLECIDO</c> guardando el
/// historial inmutable <c>per_socio_estado_hist</c>, deja pendiente la liquidación de haberes
/// y evalúa la alerta normativa <c>MINIMO_SOCIOS</c>.
/// </summary>
public sealed class ServicioDarDeBajaSocio
{
    /// <summary>Permiso funcional requerido en <c>aud_rol_permiso</c> para dar de baja socios.</summary>
    public const string PermisoDarDeBajaSocio = "d3.dar_de_baja_socio";

    /// <summary>Código del parámetro normativo de número mínimo de socios activos (JPRF Arts. 310.1.c y 318.2.f).</summary>
    public const string CodigoMinimoSocios = "MINIMO_SOCIOS";

    private const string RolSecretario = "SECRETARIO";
    private const string OperacionDarDeBajaSocio = "D3.DarDeBajaSocio";
    private const string TablaSocio = "per_socio";
    private const string UnidadSocios = "SOCIOS";

    private readonly EjecutorComandoIdempotente _ejecutor;
    private readonly ISesion _sesion;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly IUsuarioAccesoRepositorio _usuarios;
    private readonly ISocioRepositorio _socios;
    private readonly IArchivoDigitalRepositorio _archivos;
    private readonly IAlmacenArchivoDigital? _almacen;
    private readonly IParametrosVigentes _parametrosVigentes;
    private readonly TimeProvider _reloj;

    /// <summary>Inicializa el servicio transaccional de baja de socios.</summary>
    public ServicioDarDeBajaSocio(
        EjecutorComandoIdempotente ejecutor,
        ISesion sesion,
        ISesionUsuarioRepositorio sesiones,
        IUsuarioAccesoRepositorio usuarios,
        ISocioRepositorio socios,
        IArchivoDigitalRepositorio archivos,
        IAlmacenArchivoDigital? almacen,
        IParametrosVigentes parametrosVigentes,
        TimeProvider reloj)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(socios);
        ArgumentNullException.ThrowIfNull(archivos);
        ArgumentNullException.ThrowIfNull(parametrosVigentes);
        ArgumentNullException.ThrowIfNull(reloj);

        _ejecutor = ejecutor;
        _sesion = sesion;
        _sesiones = sesiones;
        _usuarios = usuarios;
        _socios = socios;
        _archivos = archivos;
        _almacen = almacen;
        _parametrosVigentes = parametrosVigentes;
        _reloj = reloj;
    }

    /// <summary>Ejecuta la baja del socio devolviendo <see cref="RespuestaAplicacion{T}"/> libre de tipos de dominio.</summary>
    public async Task<RespuestaAplicacion<SocioDadoDeBajaDto>> DarDeBajaParaServicio(
        DarDeBajaSocioComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<SocioDadoDeBajaDto>(
                actor.Error.Codigo,
                actor.Error.Mensaje,
                actor.Error.Tipo == TipoError.Tecnico);
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<SocioDadoDeBajaDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio.");
        }

        var huellaSolicitud = CalcularHuellaSolicitud(comando);
        var estrategia = new EstrategiaDarDeBajaSocio(this, comando, actor.Valor, huellaSolicitud);

        RespuestaAplicacion<SocioDadoDeBajaDto> respuesta;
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

    /// <summary>Ejecuta la baja del socio devolviendo <see cref="Resultado{T}"/> (<c>ServicioDarDeBajaSocio.darDeBaja</c>).</summary>
    public async Task<Resultado<SocioDadoDeBajaDto>> DarDeBaja(
        DarDeBajaSocioComando comando,
        CancellationToken ct = default)
    {
        var respuesta = await DarDeBajaParaServicio(comando, ct).ConfigureAwait(false);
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
                "Se requiere una sesión de usuario autenticada para dar de baja socios.")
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
                "El usuario de la sesión no se encuentra activo para dar de baja socios.");
        }

        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolSecretario, StringComparer.Ordinal)
            || !rolesYPermisos.Permisos.Contains(PermisoDarDeBajaSocio, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un Secretario vigente con el permiso d3.dar_de_baja_socio puede dar de baja socios.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<SocioDadoDeBajaDto>>> EjecutarBajaEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        DarDeBajaSocioComando comando,
        Guid actorId,
        string huellaSolicitud,
        Action<Guid> registrarArchivoGuardado,
        CancellationToken ct)
    {
        if (comando.SocioId == Guid.Empty)
        {
            return Error.Funcional("E-PER-SOCIO-REQUERIDO", "El identificador del socio es obligatorio.");
        }

        var causaRes = Socio.ParsearCausa(comando.Causa);
        if (causaRes.EsFallo || causaRes.Valor == CausaCambioEstadoSocio.Admision)
        {
            return Error.Funcional(
                "E-PER-CAUSA-BAJA",
                "La causa de baja debe ser RETIRO, EXCLUSION, PERDIDA_DE_VINCULO o FALLECIMIENTO.");
        }

        var causa = causaRes.Valor;

        if (comando.ResolucionId is { } rid && rid == Guid.Empty)
        {
            return Error.Funcional(
                "E-PER-RESOLUCION-REQUERIDA",
                "El identificador de la resolución no puede ser vacío.");
        }

        if (comando.AutorizacionExternaId is { } autIdCheck && autIdCheck == Guid.Empty)
        {
            return Error.Funcional(
                "E-AUT-ID",
                "El identificador de autorización externa no puede ser vacío.");
        }

        if (comando.ArchivoRespaldoId is { } aid && aid == Guid.Empty)
        {
            return Error.Funcional(
                "E-CMP-ARCHIVO-ID",
                "El identificador del archivo de respaldo no puede ser vacío.");
        }

        var fechaOperativa = await _socios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (!fechaOperativa.HasValue)
        {
            return Error.Funcional(
                "E-OP-FECHA-NO-ABIERTA",
                "No existe una fecha operativa abierta para dar de baja socios.");
        }

        var socio = await _socios.ObtenerPorId(tx, comando.SocioId, ct).ConfigureAwait(false);
        if (socio is null)
        {
            return Error.Funcional(
                "E-PER-SOCIO-NO-ENCONTRADO",
                "El socio indicado no existe en el registro institucional.");
        }

        // Flujos 2a y 2b: validar estado ACTIVO, dignatario en funciones y garantías vigentes.
        var contextoBaja = await _socios
            .ObtenerContextoBajaSocio(tx, socio.SocioId, fechaOperativa.Value, ct)
            .ConfigureAwait(false);

        var evaluacionBaja = socio.VerificarPrecondicionesBaja(
            contextoBaja.EsDignatarioEnFunciones,
            contextoBaja.CreditosGarantizadosVigentes,
            contextoBaja.ReglaSocioGarante);
        if (evaluacionBaja.EsFallo)
        {
            return evaluacionBaja.Error;
        }

        // Validar respaldo de decisión si es exclusión / pérdida de vínculo (resolución de gobierno o autorización externa).
        if (causa is CausaCambioEstadoSocio.Exclusion or CausaCambioEstadoSocio.PerdidaDeVinculo)
        {
            if (!comando.ResolucionId.HasValue && !comando.AutorizacionExternaId.HasValue)
            {
                return Error.Funcional(
                    "E-PER-RESOLUCION-REQUERIDA",
                    "La exclusión del socio requiere una resolución del órgano competente o una referencia de autorización externa.");
            }
        }

        if (comando.ResolucionId is { } resolucionId)
        {
            var resolucion = await _socios.ObtenerResolucionAdmision(tx, resolucionId, ct).ConfigureAwait(false);
            if (resolucion is null)
            {
                return Error.Funcional(
                    "E-PER-RESOLUCION-NO-ENCONTRADA",
                    "La resolución del órgano indicada no existe.");
            }

            if (!resolucion.SesionConQuorum)
            {
                return Error.Funcional(
                    "E-PER-RESOLUCION-ORGANO",
                    "La resolución de baja debe provenir de una sesión con quórum válido.");
            }
        }

        // Preparar o verificar respaldo documental (solicitud de retiro o acta de defunción).
        ArchivoDigital? archivoNuevo = null;
        Guid? archivoRespaldoId = comando.ArchivoRespaldoId;

        if (comando.DocumentoRespaldo is { } docEntrada)
        {
            if (_almacen is null)
            {
                return Error.Tecnico(
                    "E-CMP-ALMACEN-NO-CONFIGURADO",
                    "El almacén binario de archivos digitales no está configurado en el servicio.");
            }

            var tipoEsperado = causa == CausaCambioEstadoSocio.Fallecimiento
                ? TipoDocumental.Acta
                : TipoDocumental.Formulario;

            var ahoraUtc = _reloj.GetUtcNow().ToUniversalTime();
            var archivoRes = PrepararArchivoRespaldo(docEntrada, tipoEsperado, ahoraUtc, actorId);
            if (archivoRes.EsFallo)
            {
                return archivoRes.Error;
            }

            archivoNuevo = archivoRes.Valor;
            if (!await _socios.PoliticaRetencionExiste(tx, archivoNuevo.PoliticaRetencionId, ct).ConfigureAwait(false))
            {
                return Error.Funcional(
                    "E-CMP-POLITICA-NO-ENCONTRADA",
                    "La política de retención documental indicada no existe.");
            }

            archivoRespaldoId = archivoNuevo.ArchivoId;
        }
        else if (archivoRespaldoId is { } idExistente)
        {
            if (!await _socios.ArchivoDigitalExiste(tx, idExistente, ct).ConfigureAwait(false))
            {
                return Error.Funcional(
                    "E-CMP-ARCHIVO-NO-ENCONTRADO",
                    "El archivo digital de respaldo indicado no existe.");
            }
        }

        var parametroMinimo = await _parametrosVigentes
            .ObtenerVigente(CodigoMinimoSocios, fechaOperativa.Value, ct)
            .ConfigureAwait(false);
        if (parametroMinimo is null)
        {
            return Error.Funcional(
                "E-REG-PARAMETRO-NO-VIGENTE",
                $"No existe el parámetro normativo vigente {CodigoMinimoSocios}.");
        }

        if (!string.Equals(parametroMinimo.Unidad, UnidadSocios, StringComparison.Ordinal) || parametroMinimo.Valor < 1)
        {
            return Error.Tecnico(
                "E-REG-UNIDAD-PARAMETRO",
                $"El parámetro normativo {CodigoMinimoSocios} registra una unidad o valor incompatible ({parametroMinimo.Unidad}).");
        }

        var estadoAnterior = socio.EstadoComoTexto();
        var fechaSolicitud = comando.FechaSolicitud ?? fechaOperativa.Value;

        var transicion = causa switch
        {
            CausaCambioEstadoSocio.Retiro => socio.Retirar(
                fechaSolicitud,
                fechaOperativa.Value,
                archivoRespaldoId ?? Guid.Empty,
                comando.MotivoSalida,
                comando.ResolucionId,
                comando.AutorizacionExternaId),
            CausaCambioEstadoSocio.Exclusion => socio.Excluir(
                fechaSolicitud,
                fechaOperativa.Value,
                comando.ResolucionId,
                porPerdidaDeVinculo: false,
                comando.MotivoSalida,
                comando.AutorizacionExternaId),
            CausaCambioEstadoSocio.PerdidaDeVinculo => socio.Excluir(
                fechaSolicitud,
                fechaOperativa.Value,
                comando.ResolucionId,
                porPerdidaDeVinculo: true,
                comando.MotivoSalida,
                comando.AutorizacionExternaId),
            CausaCambioEstadoSocio.Fallecimiento => socio.RegistrarFallecimiento(
                fechaSolicitud,
                fechaOperativa.Value,
                archivoRespaldoId ?? Guid.Empty,
                comando.MotivoSalida,
                comando.ResolucionId,
                comando.AutorizacionExternaId),
            _ => Error.Funcional(
                "E-PER-CAUSA-BAJA",
                "La causa de baja indicada no es válida."),
        };

        if (transicion.EsFallo)
        {
            return transicion.Error;
        }

        if (archivoNuevo is not null)
        {
            await _archivos.Insertar(tx, archivoNuevo, ct).ConfigureAwait(false);
            await _almacen!.Guardar(archivoNuevo.ArchivoId, comando.DocumentoRespaldo!.Contenido, ct).ConfigureAwait(false);
            registrarArchivoGuardado(archivoNuevo.ArchivoId);
        }

        var historialBaja = transicion.Valor;
        await _socios.RegistrarBaja(tx, socio, historialBaja, ct).ConfigureAwait(false);

        var sociosActivosRestantes = await _socios.ContarSociosActivos(tx, ct).ConfigureAwait(false);
        var alertaMinimo = sociosActivosRestantes < parametroMinimo.Valor;
        var mensajeMinimo = alertaMinimo
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"Alerta normativa para el Representante Legal y el Órgano de Control: quedan {sociosActivosRestantes} socios activos, por debajo del mínimo normativo de {parametroMinimo.Valor} (JPRF Arts. 310.1.c y 318.2.f). La eventual causal corresponde declararla a la SEPS.")
            : null;

        var reglaTexto = contextoBaja.ReglaSocioGarante == ReglaSocioGarante.RetenerAhorro
            ? "RETENER_AHORRO"
            : "RECHAZAR_BAJA";

        var avisoGarante = evaluacionBaja.Valor.EsGaranteVigente
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"El socio es garante de {contextoBaja.CreditosGarantizadosVigentes} crédito(s) vigente(s); conforme a la regla institucional {reglaTexto}, se retendrá el ahorro correspondiente al liquidar sus haberes.")
            : null;

        var dto = new SocioDadoDeBajaDto(
            socio.SocioId,
            socio.PersonaId,
            socio.NumeroSocio,
            estadoAnterior,
            socio.EstadoComoTexto(),
            Socio.CausaComoTexto(historialBaja.Causa),
            historialBaja.FechaSolicitud,
            historialBaja.FechaEfecto,
            socio.MotivoSalida ?? string.Empty,
            historialBaja.HistId,
            historialBaja.ResolucionId,
            archivoRespaldoId,
            LiquidacionPendiente: true,
            evaluacionBaja.Valor.EsGaranteVigente,
            contextoBaja.CreditosGarantizadosVigentes,
            reglaTexto,
            avisoGarante,
            alertaMinimo,
            sociosActivosRestantes,
            parametroMinimo.Valor,
            mensajeMinimo,
            huellaSolicitud);

        return new SalidaComando<SocioDadoDeBajaDto>(socio.SocioId.ToString("D"), dto);
    }

    private static Resultado<ArchivoDigital> PrepararArchivoRespaldo(
        ArchivoAdmisionEntrada entrada,
        TipoDocumental tipoPorDefecto,
        DateTimeOffset ahoraUtc,
        Guid actorId)
    {
        var tipoDocumental = tipoPorDefecto;
        if (!string.IsNullOrWhiteSpace(entrada.TipoDocumental))
        {
            var tipoParseado = ArchivoDigital.ParsearTipoDocumental(entrada.TipoDocumental);
            if (tipoParseado.EsFallo)
            {
                return tipoParseado.Error;
            }

            tipoDocumental = tipoParseado.Valor;
        }

        var clasificacion = ArchivoDigital.ParsearClasificacion(entrada.Clasificacion);
        if (clasificacion.EsFallo)
        {
            return clasificacion.Error;
        }

        return ArchivoDigital.RegistrarDocumento(
            Guid.CreateVersion7(),
            entrada.NombreArchivo,
            tipoDocumental,
            clasificacion.Valor,
            entrada.Contenido.Span,
            ahoraUtc,
            actorId,
            entrada.PoliticaRetencionId,
            entrada.ConservarHasta,
            entrada.HuellaSha256Esperada,
            entrada.TamanoBytesDeclarado);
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

    private static string CalcularHuellaSolicitud(DarDeBajaSocioComando comando)
    {
        var carga = new
        {
            comando.SocioId,
            Causa = comando.Causa?.Trim().ToUpperInvariant(),
            FechaSolicitud = comando.FechaSolicitud?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            MotivoSalida = comando.MotivoSalida?.Trim(),
            comando.ResolucionId,
            comando.ArchivoRespaldoId,
            DocumentoRespaldo = ResumirArchivoParaHuella(comando.DocumentoRespaldo),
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

    private sealed class EstrategiaDarDeBajaSocio(
        ServicioDarDeBajaSocio propietario,
        DarDeBajaSocioComando comando,
        Guid actorId,
        string huellaSolicitud) : IEstrategiaComandoIdempotente<SocioDadoDeBajaDto>
    {
        public List<Guid> ArchivosGuardados { get; } = [];

        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionDarDeBajaSocio;

        public string EntidadTabla => TablaSocio;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => propietario.AutorizarActorEnTransaccionAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<SocioDadoDeBajaDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            propietario.EjecutarBajaEnTransaccionAsync(
                transaccion,
                comando,
                actorId,
                huellaSolicitud,
                ArchivosGuardados.Add,
                ct);

        public Resultado<SocioDadoDeBajaDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var previo = existente.Como<SocioDadoDeBajaDto>();
            return string.Equals(previo.HuellaSolicitud, huellaSolicitud, StringComparison.Ordinal)
                ? previo
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con una solicitud de baja distinta.");
        }
    }
}
