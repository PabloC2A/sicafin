using System.Security.Cryptography;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.PrevencionLavado;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Dominio.Regulacion;


namespace SICAFIN.Aplicacion.PrevencionLavado;

/// <summary>Datos declarativos ingresados para registrar un formulario de licitud de fondos.</summary>
public sealed record DatosFormularioLicitudEntrada(
    string? BeneficiarioFinal,
    string? OrigenFondos,
    string? DestinoFondos,
    string? Forma,
    Guid? ArchivoId = null);

/// <summary>Solicitud de evaluación del control de lavado en efectivo.</summary>
public sealed record EvaluarControlEfectivoComando(
    Guid? ComandoId,
    Guid? SocioId,
    Guid? PersonaId,
    Guid? TipoTransaccionId,
    string? CodigoTipoTransaccion,
    long MontoCentavos,
    string? DescripcionOperacion = null,
    Guid? CuentaAhorroId = null,
    bool EvaluarTopeResu = false,
    bool ForzarAfectaEfectivo = false);

/// <summary>
/// Resultado de evaluar el control de efectivo dentro de una transacción <c>BEGIN IMMEDIATE</c> activa
/// sin cerrarla, para composición con ventanilla, crédito o tesorería.
/// </summary>
public sealed record EvaluacionControlEfectivoEnTransaccion(
    bool Permitida,
    bool RequiereFormularioLicitud,
    string? CodigoRechazo,
    string? CodigoSenalPla,
    Guid PersonaId,
    Guid? ContraparteId,
    DateOnly FechaOperativa,
    long EfectivoAcumuladoVentanaCentavos,
    long EfectivoAcumuladoMesCentavos,
    long EfectivoMaximoVigenteCentavos,
    long UmbralLicitudVigenteCentavos,
    int DiasAcumuladoUmbral,
    string Mensaje,
    bool RechazoPorResu = false);

/// <summary>Resultado confirmado de la evaluación del control de lavado en efectivo.</summary>
public sealed record ResultadoControlEfectivoDto(
    bool Permitida,
    bool RequiereFormularioLicitud,
    string? CodigoRechazo,
    string? CodigoSenalPla,
    Guid? AlertaLavadoId,
    long EfectivoAcumuladoVentanaCentavos,
    long EfectivoAcumuladoMesCentavos,
    long EfectivoMaximoVigenteCentavos,
    long UmbralLicitudVigenteCentavos,
    int DiasAcumuladoUmbral,
    string Mensaje,
    string Huella);

/// <summary>Solicitud de registro secuencial de alerta PLA tras rechazo por efectivo máximo o fraccionamiento.</summary>
public sealed record RegistrarAlertaRechazoEfectivoComando(
    Guid? PersonaId,
    Guid? SocioId,
    DateOnly FechaOperativa,
    long MontoCentavos,
    string CodigoSenalPla,
    string Motivo,
    Guid? ComandoId = null);

/// <summary>Solicitud para persistir <c>pla_formulario_licitud</c> inmediatamente después de <c>tes_transaccion</c> en la misma unidad de trabajo.</summary>
public sealed record RegistrarFormularioLicitudEnTransaccionComando(
    Guid TransaccionId,
    Guid? ContraparteId,
    DateOnly FechaOperativa,
    long EfectivoAcumuladoMesCentavos,
    DatosFormularioLicitudEntrada Formulario);

/// <summary>Solicitud autónoma e idempotente para registrar un formulario de licitud vinculado a una transacción vigente.</summary>
public sealed record RegistrarFormularioLicitudComando(
    Guid ComandoId,
    Guid TransaccionId,
    Guid? ContraparteId,
    DatosFormularioLicitudEntrada? Formulario);

/// <summary>Proyección confirmada de un formulario de licitud registrado en <c>pla_formulario_licitud</c>.</summary>
public sealed record FormularioLicitudRegistradoDto(
    Guid LicitudId,
    Guid TransaccionId,
    Guid ContraparteId,
    string Periodo,
    long EfectivoAcumuladoMesCentavos,
    string Forma,
    DateTimeOffset FirmadoUtc,
    string Huella);

/// <summary>
/// Secuencia común Control de lavado en efectivo:
/// lee <c>EFECTIVO_MAXIMO</c>, <c>UMBRAL_LICITUD</c> y <c>DIAS_ACUMULADO_UMBRAL</c> desde
/// <see cref="IParametrosVigentes"/>, delega el control RESU a <see cref="VerificarLimites"/>
/// ejecuta registro secuencial de alertas PLA tras rechazos y gestiona la
/// persistencia de <c>pla_formulario_licitud</c>.
/// </summary>
public sealed class ServicioControlLavadoEnEfectivo(
    EjecutorComandoIdempotente ejecutor,
    IUnidadDeTrabajo unidadDeTrabajo,
    IParametrosVigentes parametrosVigentes,
    IControlLavadoRepositorio controlLavado,
    IAlertaLavadoRepositorio alertas,
    IFormularioLicitudRepositorio formulariosLicitud,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    ITraductorErrores traductorErrores,
    TimeProvider reloj,
    VerificarLimites? verificarLimites = null)
{
    public const string OperacionEvaluarControl = "D11.EvaluarControlEfectivo";
    public const string OperacionRegistrarLicitud = "D11.RegistrarFormularioLicitud";

    private const string TablaAlertaLavado = "pla_alerta_lavado";
    private const string TablaFormularioLicitud = "pla_formulario_licitud";
    private const string CodigoErrorComandoId = "E-COM-COMANDO-ID";
    private const string CodigoErrorIdempotenciaConflicto = "E-COM-IDEMPOTENCIA-CONFLICTO";
    private const string CodigoErrorOficialNoVigente = "E-PLA-OFICIAL-NO-VIGENTE";
    private const string CodigoErrorSenalNoConfigurada = "E-PLA-SENAL-NO-CONFIGURADA";
    private const string CodigoErrorTipoNoEncontrado = "E-TES-TIPO-NO-ENCONTRADO";
    private const string CodigoErrorPersonaNoEncontrada = "E-PER-NO-ENCONTRADA";
    private const string CodigoErrorTransaccionNoEncontrada = "E-TES-TRANSACCION-NO-ENCONTRADA";
    private const string CodigoErrorTransaccionEstado = "E-TES-TRANSACCION-ESTADO";
    private const string CodigoErrorContraparteRequerida = "E-PLA-CONTRAPARTE-REQUERIDA";
    private const string CodigoErrorArchivoNoEncontrado = "E-CMP-ARCHIVO-NO-ENCONTRADO";
    private const string CodigoErrorLicitudDuplicada = "E-PLA-LICITUD-DUPLICADA";
    private const string CodigoErrorDependenciaResu = "E-COM-DEPENDENCIA-RESU";

    private static readonly HashSet<string> RolesOperativosPermitidos = new(StringComparer.Ordinal)
    {
        "CAJERO",
        "OFICIAL_CUMPLIMIENTO",
        "SUPERVISOR",
        "OFICIAL_CREDITO",
        "CONTADOR",
        "SECRETARIO",
        "REPRESENTANTE_LEGAL",
        "ADMINISTRADOR_SISTEMA",
    };

    /// <summary>
    /// Evalúa el control de lavado en efectivo dentro de una transacción <c>BEGIN IMMEDIATE</c>
    /// abierta por el consumidor (ventanilla, crédito o tesorería), sin cerrarla ni revertirla.
    /// </summary>
    public async Task<Resultado<EvaluacionControlEfectivoEnTransaccion>> EvaluarEnTransaccion(
        ITransaccionUnidadDeTrabajo tx,
        EvaluarControlEfectivoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarComandoEvaluacion(comando) is { } errorEntrada)
        {
            return errorEntrada;
        }

        try
        {
            return await EvaluarEnTransaccionInterno(tx, comando, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    /// <summary>
    /// Registra un formulario de licitud dentro de la misma transacción <c>BEGIN IMMEDIATE</c>
    /// inmediatamente después de insertar <c>tes_transaccion</c>.
    /// </summary>
    public async Task<Resultado<FormularioLicitudRegistradoDto>> RegistrarFormularioLicitudEnTransaccion(
        ITransaccionUnidadDeTrabajo tx,
        RegistrarFormularioLicitudEnTransaccionComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(comando);

        if (comando.TransaccionId == Guid.Empty)
        {
            return Error.Funcional(MotorPla.CodigoErrorContextoInvalido, "El identificador de la transacción es obligatorio.");
        }

        var entradaDominio = MapearDatosFormulario(comando.Formulario);
        var validacionDatos = FormularioLicitud.ValidarDatos(entradaDominio);
        if (validacionDatos.EsFallo)
        {
            return validacionDatos.Error;
        }

        try
        {
            var transaccion = await controlLavado.ObtenerTransaccionParaLicitud(tx, comando.TransaccionId, ct)
                .ConfigureAwait(false);
            if (transaccion is null)
            {
                return Error.Funcional(
                    CodigoErrorTransaccionNoEncontrada,
                    "Debe registrar primero la transacción antes de persistir el formulario de licitud.");
            }

            if (!string.Equals(transaccion.Estado, "V", StringComparison.Ordinal))
            {
                return Error.Funcional(
                    CodigoErrorTransaccionEstado,
                    "Solo se puede asociar un formulario de licitud a una transacción vigente.");
            }

            var contraparteResuelta = await ResolverContraparteParaLicitud(
                tx,
                comando.ContraparteId,
                transaccion.PersonaId,
                comando.FechaOperativa,
                ct).ConfigureAwait(false);
            if (contraparteResuelta.EsFallo)
            {
                return contraparteResuelta.Error;
            }

            if (validacionDatos.Valor.ArchivoId is { } archivoId &&
                !await controlLavado.ExisteArchivoDigital(tx, archivoId, ct).ConfigureAwait(false))
            {
                return Error.Funcional(CodigoErrorArchivoNoEncontrado, "El archivo adjunto del formulario de licitud no existe.");
            }

            var formulario = FormularioLicitud.Crear(
                Guid.CreateVersion7(),
                comando.TransaccionId,
                contraparteResuelta.Valor,
                comando.FechaOperativa,
                Dinero.DeCentavos(comando.EfectivoAcumuladoMesCentavos),
                validacionDatos.Valor,
                reloj.GetUtcNow());
            if (formulario.EsFallo)
            {
                return formulario.Error;
            }

            await formulariosLicitud.Insertar(tx, formulario.Valor, ct).ConfigureAwait(false);
            var registrado = formulario.Valor;
            return new FormularioLicitudRegistradoDto(
                registrado.LicitudId,
                registrado.TransaccionId,
                registrado.ContraparteId,
                registrado.Periodo,
                registrado.EfectivoAcumuladoMes.Centavos,
                registrado.Forma,
                registrado.FirmadoUtc,
                string.Empty);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    /// <summary>
    /// Aplica registro secuencial tras un rechazo por <c>EFECTIVO_MAXIMO</c> o <c>FRACCIONAMIENTO</c>:
    /// revierte <paramref name="transaccionRechazada"/> y abre una nueva transacción
    /// <c>BEGIN IMMEDIATE … COMMIT</c> para persistir <c>pla_alerta_lavado</c> en estado <c>PENDIENTE</c>
    ///
    /// </summary>
    public async Task<Resultado<Guid>> RegistrarAlertaRechazoEnSecuencial(
        ITransaccionUnidadDeTrabajo transaccionRechazada,
        RegistrarAlertaRechazoEfectivoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccionRechazada);
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarDatosAlerta(comando) is { } errorValidacion)
        {
            await transaccionRechazada.Deshacer(CancellationToken.None).ConfigureAwait(false);
            return errorValidacion;
        }

        try
        {
            return await unidadDeTrabajo.EjecutarSecuencialTrasRechazo(
                transaccionRechazada,
                (txAlerta, ctAlerta) => PersistirAlertaSecuencial(txAlerta, comando, huella: null, resultadoDtoFactory: null, ctAlerta),
                ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return AsegurarErrorTecnicoRecuperable(traductorErrores.Traducir(ex));
        }
    }

    /// <summary>
    /// Registra una alerta <c>PENDIENTE</c> en una transacción independiente tras el rechazo
    /// de una operación financiera cuya transacción principal ya fue revertida.
    /// </summary>
    public async Task<Resultado<Guid>> RegistrarAlertaTrasRechazo(
        RegistrarAlertaRechazoEfectivoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
        return await RegistrarAlertaRechazoEnSecuencial(tx, comando, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Evalúa una operación en efectivo de forma autónoma. Si resulta rechazada por
    /// <c>EFECTIVO_MAXIMO</c> o <c>FRACCIONAMIENTO</c>, ejecuta <c>ROLLBACK</c> y registra
    /// secuencialmente la alerta <c>PENDIENTE</c> antes de devolver el resultado del rechazo.
    /// </summary>
    public async Task<Resultado<ResultadoControlEfectivoDto>> EvaluarControlEfectivo(
        EvaluarControlEfectivoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is not { Version: 7 } actorId || sesion.SesionId is not { Version: 7 })
        {
            return Error.Funcional("E-SEG-SESION", "Se requiere una sesión de usuario autenticada.");
        }

        if (comando.ComandoId is { } cmd && cmd.Version != 7)
        {
            return Error.Funcional(CodigoErrorComandoId, "El identificador del comando debe ser un UUID versión 7.");
        }

        if (ValidarComandoEvaluacion(comando) is { } errorEntrada)
        {
            return errorEntrada;
        }

        var huella = CalcularHuella(comando with { ComandoId = null });

        if (comando.ComandoId is { } cmdIdPrevio)
        {
            var previo = await unidadDeTrabajo.YaProcesado(cmdIdPrevio, OperacionEvaluarControl, ct).ConfigureAwait(false);
            if (previo.EsFallo)
            {
                return previo.Error;
            }

            if (previo.Valor is { } existente)
            {
                return ResolverIdempotenciaEvaluacion(existente, huella);
            }
        }

        var propiedadTransferida = false;
        ITransaccionUnidadDeTrabajo? tx = null;
        try
        {
            tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);

            var autorizado = await Autorizar(tx, actorId, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return autorizado.Error;
            }

            if (comando.ComandoId is { } cmdIdTx)
            {
                var previoTx = await tx.YaProcesado(cmdIdTx, OperacionEvaluarControl, TablaAlertaLavado, ct).ConfigureAwait(false);
                if (previoTx.EsFallo)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return previoTx.Error;
                }

                if (previoTx.Valor is { } existenteTx)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return ResolverIdempotenciaEvaluacion(existenteTx, huella);
                }
            }

            var evaluado = await EvaluarEnTransaccionInterno(tx, comando, ct).ConfigureAwait(false);
            if (evaluado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return evaluado.Error;
            }

            var eval = evaluado.Valor;
            if (eval.Permitida)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return new ResultadoControlEfectivoDto(
                    Permitida: true,
                    eval.RequiereFormularioLicitud,
                    eval.CodigoRechazo,
                    eval.CodigoSenalPla,
                    AlertaLavadoId: null,
                    eval.EfectivoAcumuladoVentanaCentavos,
                    eval.EfectivoAcumuladoMesCentavos,
                    eval.EfectivoMaximoVigenteCentavos,
                    eval.UmbralLicitudVigenteCentavos,
                    eval.DiasAcumuladoUmbral,
                    eval.Mensaje,
                    huella);
            }

            if (eval.RechazoPorResu)
            {
                if (verificarLimites is null)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return Error.Tecnico(CodigoErrorDependenciaResu, "El evaluador de límites RESU no está disponible.");
                }

                await tx.Deshacer(CancellationToken.None).ConfigureAwait(false);
                propiedadTransferida = true;

                var motivoResu = string.IsNullOrWhiteSpace(comando.DescripcionOperacion)
                    ? eval.Mensaje
                    : $"{comando.DescripcionOperacion.Trim()}: {eval.Mensaje}";
                var alertaResu = await verificarLimites.RegistrarAlertaRechazoTopeResu(
                    tx,
                    comando.SocioId!.Value,
                    eval.FechaOperativa,
                    Dinero.DeCentavos(comando.MontoCentavos),
                    motivoResu,
                    comandoId: null,
                    ct).ConfigureAwait(false);

                return alertaResu.EsExito
                    ? new ResultadoControlEfectivoDto(
                        Permitida: false,
                        RequiereFormularioLicitud: false,
                        eval.CodigoRechazo,
                        eval.CodigoSenalPla,
                        AlertaLavadoId: alertaResu.Valor,
                        eval.EfectivoAcumuladoVentanaCentavos,
                        eval.EfectivoAcumuladoMesCentavos,
                        eval.EfectivoMaximoVigenteCentavos,
                        eval.UmbralLicitudVigenteCentavos,
                        eval.DiasAcumuladoUmbral,
                        eval.Mensaje,
                        huella)
                    : alertaResu.Error;
            }

            await tx.Deshacer(CancellationToken.None).ConfigureAwait(false);
            propiedadTransferida = true;

            var motivoAlerta = string.IsNullOrWhiteSpace(comando.DescripcionOperacion)
                ? eval.Mensaje
                : $"{comando.DescripcionOperacion.Trim()}: {eval.Mensaje}";

            var comandoAlerta = new RegistrarAlertaRechazoEfectivoComando(
                eval.PersonaId,
                comando.SocioId,
                eval.FechaOperativa,
                comando.MontoCentavos,
                eval.CodigoSenalPla!,
                motivoAlerta,
                comando.ComandoId);

            var alertaId = await unidadDeTrabajo.EjecutarSecuencialTrasRechazo(
                tx,
                (txAlerta, ctAlerta) => PersistirAlertaSecuencial(
                    txAlerta,
                    comandoAlerta,
                    huella,
                    id => new ResultadoControlEfectivoDto(
                        Permitida: false,
                        RequiereFormularioLicitud: false,
                        eval.CodigoRechazo,
                        eval.CodigoSenalPla,
                        AlertaLavadoId: id,
                        eval.EfectivoAcumuladoVentanaCentavos,
                        eval.EfectivoAcumuladoMesCentavos,
                        eval.EfectivoMaximoVigenteCentavos,
                        eval.UmbralLicitudVigenteCentavos,
                        eval.DiasAcumuladoUmbral,
                        eval.Mensaje,
                        huella),
                    ctAlerta),
                ct).ConfigureAwait(false);

            return alertaId.EsExito
                ? new ResultadoControlEfectivoDto(
                    Permitida: false,
                    RequiereFormularioLicitud: false,
                    eval.CodigoRechazo,
                    eval.CodigoSenalPla,
                    AlertaLavadoId: alertaId.Valor,
                    eval.EfectivoAcumuladoVentanaCentavos,
                    eval.EfectivoAcumuladoMesCentavos,
                    eval.EfectivoMaximoVigenteCentavos,
                    eval.UmbralLicitudVigenteCentavos,
                    eval.DiasAcumuladoUmbral,
                    eval.Mensaje,
                    huella)
                : alertaId.Error;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return AsegurarErrorTecnicoRecuperable(traductorErrores.Traducir(ex));
        }
        finally
        {
            if (tx is not null && !propiedadTransferida)
            {
                await tx.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Versión adaptada a <see cref="RespuestaAplicacion{T}"/> para consumo directo desde gRPC.
    /// </summary>
    public async Task<RespuestaAplicacion<ResultadoControlEfectivoDto>> EvaluarControlEfectivoParaServicio(
        EvaluarControlEfectivoComando comando,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await EvaluarControlEfectivo(comando, ct).ConfigureAwait(false));

    /// <summary>
    /// Registra un formulario de licitud vinculado a una transacción vigente mediante
    /// <see cref="EjecutorComandoIdempotente"/>.
    /// </summary>
    public Task<Resultado<FormularioLicitudRegistradoDto>> RegistrarFormularioLicitud(
        RegistrarFormularioLicitudComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaLicitud(comando);
        return estrategia.EsFallo
            ? Task.FromResult(Resultado<FormularioLicitudRegistradoDto>.Fallo(estrategia.Error))
            : ejecutor.Ejecutar(estrategia.Valor, ct);
    }

    /// <summary>
    /// Versión adaptada a <see cref="RespuestaAplicacion{T}"/> con <see cref="EjecutorComandoIdempotente.EjecutarParaServicio{T}(IEstrategiaComandoIdempotente{T}, CancellationToken)"/>
    /// para consumo directo desde gRPC.
    /// </summary>
    public Task<RespuestaAplicacion<FormularioLicitudRegistradoDto>> RegistrarFormularioLicitudParaServicio(
        RegistrarFormularioLicitudComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaLicitud(comando);
        return estrategia.EsFallo
            ? Task.FromResult(RespuestaAplicacion.Fallo<FormularioLicitudRegistradoDto>(
                estrategia.Error.Codigo,
                estrategia.Error.Mensaje,
                estrategia.Error.Tipo == TipoError.Tecnico))
            : ejecutor.EjecutarParaServicio(estrategia.Valor, ct);
    }

    private Resultado<EstrategiaRegistrarFormularioLicitud> PrepararEstrategiaLicitud(RegistrarFormularioLicitudComando comando)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is not { Version: 7 } actorId || sesion.SesionId is not { Version: 7 })
        {
            return Error.Funcional("E-SEG-SESION", "Se requiere una sesión de usuario autenticada.");
        }

        if (comando.ComandoId.Version != 7)
        {
            return Error.Funcional(CodigoErrorComandoId, "El identificador del comando debe ser un UUID versión 7.");
        }

        if (comando.TransaccionId == Guid.Empty)
        {
            return Error.Funcional(MotorPla.CodigoErrorContextoInvalido, "El identificador de la transacción es obligatorio.");
        }

        if (comando.ContraparteId == Guid.Empty)
        {
            return Error.Funcional(MotorPla.CodigoErrorContextoInvalido, "El identificador de la contraparte no puede ser vacío.");
        }

        var datosValidados = FormularioLicitud.ValidarDatos(MapearDatosFormulario(comando.Formulario));
        if (datosValidados.EsFallo)
        {
            return datosValidados.Error;
        }

        var huella = CalcularHuella(comando with { ComandoId = Guid.Empty });
        return new EstrategiaRegistrarFormularioLicitud(this, comando, datosValidados.Valor, actorId, huella);
    }

    private async Task<Resultado<EvaluacionControlEfectivoEnTransaccion>> EvaluarEnTransaccionInterno(
        ITransaccionUnidadDeTrabajo tx,
        EvaluarControlEfectivoComando comando,
        CancellationToken ct)
    {
        var fechaOperativa = await controlLavado.ObtenerFechaOperativaVigente(tx, ct).ConfigureAwait(false);
        if (fechaOperativa is not { } fecha)
        {
            return Error.Funcional(
                CodigosError.Reg013,
                "No existe una fecha operativa abierta o en cierre para evaluar el control de lavado en efectivo.");
        }

        var parametros = await CargarParametrosControl(fecha, ct).ConfigureAwait(false);
        if (parametros.EsFallo)
        {
            return parametros.Error;
        }

        var tipo = comando.TipoTransaccionId is { } tipoId
            ? await controlLavado.ObtenerTipoTransaccion(tx, tipoId, ct).ConfigureAwait(false)
            : await controlLavado.ObtenerTipoTransaccionPorCodigo(tx, comando.CodigoTipoTransaccion!.Trim(), ct).ConfigureAwait(false);
        if (tipo is null)
        {
            return Error.Funcional(
                CodigoErrorTipoNoEncontrado,
                "El tipo de transacción indicado no existe en el catálogo vigente.");
        }

        var personaId = await ResolverPersona(tx, comando.PersonaId, comando.SocioId, ct).ConfigureAwait(false);
        if (personaId.EsFallo)
        {
            return personaId.Error;
        }

        var contraparteId = await alertas.ObtenerContrapartePorPersona(tx, personaId.Valor, fecha, ct).ConfigureAwait(false);

        if (comando.EvaluarTopeResu && comando.CuentaAhorroId is { } cuentaId)
        {
            if (verificarLimites is null)
            {
                return Error.Tecnico(
                    CodigoErrorDependenciaResu,
                    "El evaluador de límites RESU no está disponible.");
            }

            var resu = await verificarLimites.EvaluarTopeResuEnTransaccion(
                tx,
                new VerificarTopeResuComando(
                    cuentaId,
                    Dinero.DeCentavos(comando.MontoCentavos),
                    comando.DescripcionOperacion,
                    comando.ComandoId),
                ct).ConfigureAwait(false);
            if (resu.EsFallo)
            {
                return resu.Error;
            }

            if (resu.Valor.Evaluacion.Nivel == NivelEvaluacionLimite.Bloqueado)
            {
                return new EvaluacionControlEfectivoEnTransaccion(
                    Permitida: false,
                    RequiereFormularioLicitud: false,
                    CodigoRechazo: resu.Valor.Evaluacion.CodigoError,
                    CodigoSenalPla: resu.Valor.Evaluacion.CodigoSenalPla,
                    PersonaId: personaId.Valor,
                    ContraparteId: contraparteId,
                    FechaOperativa: fecha,
                    EfectivoAcumuladoVentanaCentavos: 0,
                    EfectivoAcumuladoMesCentavos: 0,
                    EfectivoMaximoVigenteCentavos: parametros.Valor.EfectivoMaximo.Centavos,
                    UmbralLicitudVigenteCentavos: parametros.Valor.UmbralLicitud.Centavos,
                    DiasAcumuladoUmbral: parametros.Valor.DiasAcumuladoUmbral,
                    Mensaje: resu.Valor.Evaluacion.Mensaje,
                    RechazoPorResu: true);
            }
        }

        var acumulados = await controlLavado.ObtenerAcumuladosEfectivo(
            tx,
            personaId.Valor,
            fecha,
            parametros.Valor.DiasAcumuladoUmbral,
            ct).ConfigureAwait(false);

        var evaluacion = MotorPla.EvaluarOperacion(
            new ContextoControlEfectivo(
                Dinero.DeCentavos(comando.MontoCentavos),
                tipo.AfectaEfectivo || comando.ForzarAfectaEfectivo,
                acumulados.AcumuladoVentanaEfectivo,
                acumulados.AcumuladoMesEfectivo,
                fecha),
            parametros.Valor);
        if (evaluacion.EsFallo)
        {
            return evaluacion.Error;
        }

        var ev = evaluacion.Valor;
        return new EvaluacionControlEfectivoEnTransaccion(
            ev.Permitida,
            ev.RequiereFormularioLicitud,
            ev.CodigoError,
            ev.CodigoSenalPla,
            personaId.Valor,
            contraparteId,
            fecha,
            ev.EfectivoAcumuladoVentanaProyectado.Centavos,
            ev.EfectivoAcumuladoMesProyectado.Centavos,
            parametros.Valor.EfectivoMaximo.Centavos,
            parametros.Valor.UmbralLicitud.Centavos,
            parametros.Valor.DiasAcumuladoUmbral,
            ev.Mensaje);
    }

    private async Task<Resultado<SalidaComando<FormularioLicitudRegistradoDto>>> EjecutarRegistroLicitud(
        ITransaccionUnidadDeTrabajo tx,
        RegistrarFormularioLicitudComando comando,
        DatosFormularioLicitud datosValidados,
        string huella,
        CancellationToken ct)
    {
        var transaccion = await controlLavado.ObtenerTransaccionParaLicitud(tx, comando.TransaccionId, ct)
            .ConfigureAwait(false);
        if (transaccion is null)
        {
            return Error.Funcional(
                CodigoErrorTransaccionNoEncontrada,
                "La transacción indicada no existe.");
        }

        if (!string.Equals(transaccion.Estado, "V", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorTransaccionEstado,
                "Solo se puede registrar un formulario de licitud sobre una transacción vigente.");
        }

        if (!transaccion.AfectaEfectivo)
        {
            return Error.Funcional(
                MotorPla.CodigoErrorContextoInvalido,
                "La transacción seleccionada no corresponde a una operación en efectivo.");
        }

        if (await formulariosLicitud.ObtenerPorTransaccion(tx, comando.TransaccionId, ct).ConfigureAwait(false) is not null)
        {
            return Error.Funcional(
                CodigoErrorLicitudDuplicada,
                "La transacción ya cuenta con un formulario de licitud de fondos registrado.");
        }

        var contraparteId = await ResolverContraparteParaLicitud(
            tx,
            comando.ContraparteId,
            transaccion.PersonaId,
            transaccion.FechaContable,
            ct).ConfigureAwait(false);
        if (contraparteId.EsFallo)
        {
            return contraparteId.Error;
        }

        if (datosValidados.ArchivoId is { } archivoId &&
            !await controlLavado.ExisteArchivoDigital(tx, archivoId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                CodigoErrorArchivoNoEncontrado,
                "El archivo digital adjunto del formulario de licitud no existe.");
        }

        var personaId = transaccion.PersonaId
            ?? await controlLavado.ObtenerPersonaPorContraparte(tx, contraparteId.Valor, ct).ConfigureAwait(false);
        if (personaId is not { } idPersona)
        {
            return Error.Funcional(
                CodigoErrorPersonaNoEncontrada,
                "No se pudo determinar la persona asociada a la transacción.");
        }

        var dias = ExigirParametro(
            await parametrosVigentes.DiasAcumuladoUmbral(transaccion.FechaContable, ct).ConfigureAwait(false),
            "DIAS_ACUMULADO_UMBRAL");
        if (dias.EsFallo)
        {
            return dias.Error;
        }

        if (dias.Valor <= 0)
        {
            return Error.Funcional(
                MotorPla.CodigoErrorParametroInvalido,
                "El parámetro DIAS_ACUMULADO_UMBRAL vigente debe ser mayor que cero.");
        }

        var acumulados = await controlLavado.ObtenerAcumuladosEfectivo(
            tx,
            idPersona,
            transaccion.FechaContable,
            dias.Valor,
            ct).ConfigureAwait(false);

        var formulario = FormularioLicitud.Crear(
            Guid.CreateVersion7(),
            comando.TransaccionId,
            contraparteId.Valor,
            transaccion.FechaContable,
            acumulados.AcumuladoMesEfectivo,
            datosValidados,
            reloj.GetUtcNow());
        if (formulario.EsFallo)
        {
            return formulario.Error;
        }

        await formulariosLicitud.Insertar(tx, formulario.Valor, ct).ConfigureAwait(false);

        var creado = formulario.Valor;
        var dto = new FormularioLicitudRegistradoDto(
            creado.LicitudId,
            creado.TransaccionId,
            creado.ContraparteId,
            creado.Periodo,
            creado.EfectivoAcumuladoMes.Centavos,
            creado.Forma,
            creado.FirmadoUtc,
            huella);

        return new SalidaComando<FormularioLicitudRegistradoDto>(creado.LicitudId.ToString("D"), dto);
    }

    private async Task<Resultado<Guid>> PersistirAlertaSecuencial(
        ITransaccionUnidadDeTrabajo txAlerta,
        RegistrarAlertaRechazoEfectivoComando comando,
        string? huella,
        Func<Guid, ResultadoControlEfectivoDto>? resultadoDtoFactory,
        CancellationToken ctAlerta)
    {
        try
        {
            if (comando.ComandoId is { } cmdId)
            {
                var operacion = resultadoDtoFactory is not null ? OperacionEvaluarControl : OperacionEvaluarControl + ".Alerta";
                var previo = await txAlerta.YaProcesado(cmdId, operacion, TablaAlertaLavado, ctAlerta).ConfigureAwait(false);
                if (previo.EsFallo)
                {
                    await txAlerta.Deshacer(ctAlerta).ConfigureAwait(false);
                    return PreservarConflictoOTecnicoRecuperable(previo.Error);
                }

                if (previo.Valor is { } existente)
                {
                    await txAlerta.Deshacer(ctAlerta).ConfigureAwait(false);
                    if (resultadoDtoFactory is not null && huella is not null)
                    {
                        var resuelto = ResolverIdempotenciaEvaluacion(existente, huella);
                        return resuelto.EsExito && resuelto.Valor.AlertaLavadoId is { } idExistente
                            ? idExistente
                            : PreservarConflictoOTecnicoRecuperable(resuelto.Error);
                    }

                    return existente.Como<Guid>();
                }
            }

            var oficialId = await alertas.ObtenerOficialCumplimientoVigente(txAlerta, comando.FechaOperativa, ctAlerta)
                .ConfigureAwait(false);
            if (oficialId is null)
            {
                await txAlerta.Deshacer(ctAlerta).ConfigureAwait(false);
                return Error.Tecnico(
                    CodigoErrorOficialNoVigente,
                    "No existe un oficial de cumplimiento vigente para registrar la alerta de lavado.");
            }

            var senalId = await alertas.ObtenerSenalAlertaPorCodigo(txAlerta, comando.CodigoSenalPla, ctAlerta)
                .ConfigureAwait(false);
            if (senalId is null)
            {
                await txAlerta.Deshacer(ctAlerta).ConfigureAwait(false);
                return Error.Tecnico(
                    CodigoErrorSenalNoConfigurada,
                    $"No se encuentra configurada la señal de alerta {comando.CodigoSenalPla}.");
            }

            Guid? contraparteId = null;
            if (comando.PersonaId is { } personaId)
            {
                contraparteId = await alertas.ObtenerContrapartePorPersona(txAlerta, personaId, comando.FechaOperativa, ctAlerta)
                    .ConfigureAwait(false);
            }
            else if (comando.SocioId is { } socioId)
            {
                contraparteId = await alertas.ObtenerContrapartePorSocio(txAlerta, socioId, comando.FechaOperativa, ctAlerta)
                    .ConfigureAwait(false);
            }

            var alerta = AlertaLavado.CrearPendiente(
                Guid.CreateVersion7(),
                contraparteId,
                senalId.Value,
                transaccionId: null,
                comando.FechaOperativa,
                Dinero.DeCentavos(comando.MontoCentavos),
                NormalizarMotivo(comando.Motivo),
                oficialId.Value);
            if (alerta.EsFallo)
            {
                await txAlerta.Deshacer(ctAlerta).ConfigureAwait(false);
                return AsegurarErrorTecnicoRecuperable(alerta.Error);
            }

            await alertas.Insertar(txAlerta, alerta.Valor, ctAlerta).ConfigureAwait(false);
            var idAlerta = alerta.Valor.AlertaLavadoId;

            if (comando.ComandoId is { } idCmd)
            {
                if (resultadoDtoFactory is not null)
                {
                    var dtoConfirmado = resultadoDtoFactory(idAlerta);
                    var confirmacionDto = await txAlerta.Confirmar(
                        idCmd,
                        OperacionEvaluarControl,
                        TablaAlertaLavado,
                        idAlerta.ToString("D"),
                        dtoConfirmado,
                        ctAlerta).ConfigureAwait(false);
                    return confirmacionDto.EsExito
                        ? idAlerta
                        : PreservarConflictoOTecnicoRecuperable(confirmacionDto.Error);
                }

                var confirmacionId = await txAlerta.Confirmar(
                    idCmd,
                    OperacionEvaluarControl + ".Alerta",
                    TablaAlertaLavado,
                    idAlerta.ToString("D"),
                    idAlerta,
                    ctAlerta).ConfigureAwait(false);
                return confirmacionId.EsExito
                    ? confirmacionId.Valor
                    : PreservarConflictoOTecnicoRecuperable(confirmacionId.Error);
            }

            var confirmacion = await txAlerta.Confirmar(ctAlerta).ConfigureAwait(false);
            return confirmacion.EsExito
                ? idAlerta
                : AsegurarErrorTecnicoRecuperable(confirmacion.Error);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await txAlerta.Deshacer(CancellationToken.None).ConfigureAwait(false);
            return AsegurarErrorTecnicoRecuperable(traductorErrores.Traducir(ex));
        }
    }

    private async Task<Resultado<ParametrosControlEfectivo>> CargarParametrosControl(DateOnly fecha, CancellationToken ct)
    {
        var efectivoMaximo = ExigirParametro(
            await parametrosVigentes.EfectivoMaximo(fecha, ct).ConfigureAwait(false),
            "EFECTIVO_MAXIMO");
        if (efectivoMaximo.EsFallo)
        {
            return efectivoMaximo.Error;
        }

        var umbralLicitud = ExigirParametro(
            await parametrosVigentes.UmbralLicitud(fecha, ct).ConfigureAwait(false),
            "UMBRAL_LICITUD");
        if (umbralLicitud.EsFallo)
        {
            return umbralLicitud.Error;
        }

        var dias = ExigirParametro(
            await parametrosVigentes.DiasAcumuladoUmbral(fecha, ct).ConfigureAwait(false),
            "DIAS_ACUMULADO_UMBRAL");
        if (dias.EsFallo)
        {
            return dias.Error;
        }

        if (efectivoMaximo.Valor.Centavos <= 0)
        {
            return Error.Funcional(
                MotorPla.CodigoErrorParametroInvalido,
                "El parámetro EFECTIVO_MAXIMO vigente debe ser mayor que cero.");
        }

        if (umbralLicitud.Valor.Centavos <= 0)
        {
            return Error.Funcional(
                MotorPla.CodigoErrorParametroInvalido,
                "El parámetro UMBRAL_LICITUD vigente debe ser mayor que cero.");
        }

        if (dias.Valor <= 0)
        {
            return Error.Funcional(
                MotorPla.CodigoErrorParametroInvalido,
                "El parámetro DIAS_ACUMULADO_UMBRAL vigente debe ser mayor que cero.");
        }

        return new ParametrosControlEfectivo(efectivoMaximo.Valor, umbralLicitud.Valor, dias.Valor);
    }

    private async Task<Resultado<Guid>> ResolverPersona(
        ITransaccionUnidadDeTrabajo tx,
        Guid? personaId,
        Guid? socioId,
        CancellationToken ct)
    {
        Guid? personaDesdeSocio = null;
        if (socioId is { } sid)
        {
            personaDesdeSocio = await controlLavado.ResolverPersonaPorSocio(tx, sid, ct).ConfigureAwait(false);
            if (personaDesdeSocio is null)
            {
                return Error.Funcional(CodigoErrorPersonaNoEncontrada, "El socio indicado no existe.");
            }
        }

        if (personaId is { } pid)
        {
            if (!await controlLavado.ExistePersona(tx, pid, ct).ConfigureAwait(false))
            {
                return Error.Funcional(CodigoErrorPersonaNoEncontrada, "La persona indicada no existe.");
            }

            if (personaDesdeSocio is { } ps && ps != pid)
            {
                return Error.Funcional(
                    MotorPla.CodigoErrorContextoInvalido,
                    "El socio indicado no corresponde a la persona proporcionada.");
            }

            return pid;
        }

        return personaDesdeSocio is { } resuelta
            ? resuelta
            : Error.Funcional(CodigoErrorPersonaNoEncontrada, "Debe indicar el socio o la persona de la operación.");
    }

    private async Task<Resultado<Guid>> ResolverContraparteParaLicitud(
        ITransaccionUnidadDeTrabajo tx,
        Guid? contraparteIdInformada,
        Guid? personaTransaccion,
        DateOnly fechaOperativa,
        CancellationToken ct)
    {
        if (contraparteIdInformada is { } cid)
        {
            if (!await controlLavado.ExisteContraparte(tx, cid, ct).ConfigureAwait(false))
            {
                return Error.Funcional(
                    CodigoErrorContraparteRequerida,
                    "La contraparte indicada para el formulario de licitud no existe.");
            }

            if (personaTransaccion is { } pidTx)
            {
                var personaContraparte = await controlLavado.ObtenerPersonaPorContraparte(tx, cid, ct).ConfigureAwait(false);
                if (personaContraparte != pidTx)
                {
                    return Error.Funcional(
                        MotorPla.CodigoErrorContextoInvalido,
                        "La contraparte indicada no corresponde a la persona de la transacción.");
                }
            }

            return cid;
        }

        if (personaTransaccion is { } pid)
        {
            var contraparte = await alertas.ObtenerContrapartePorPersona(tx, pid, fechaOperativa, ct).ConfigureAwait(false);
            if (contraparte is { } resuelta)
            {
                return resuelta;
            }
        }

        return Error.Funcional(
            CodigoErrorContraparteRequerida,
            "La persona asociada a la transacción debe estar registrada como contraparte para emitir el formulario de licitud.");
    }

    private async Task<Resultado> Autorizar(ITransaccionUnidadDeTrabajo tx, Guid actorId, CancellationToken ct)
    {
        var actor = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (actor.Roles.Contains("AUDITOR", StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-AUDITOR-SOLO-LECTURA",
                "El rol Auditor tiene acceso exclusivo de solo lectura evaluadora y no puede operar el control de lavado en efectivo.");
        }

        return actor.Permisos.Count > 0 || actor.Roles.Any(RolesOperativosPermitidos.Contains)
            ? Resultado.Exito()
            : Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Su usuario no tiene permisos operativos vigentes para operar el control de lavado en efectivo.");
    }

    private static Error? ValidarComandoEvaluacion(EvaluarControlEfectivoComando comando)
    {
        if (comando.ComandoId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorComandoId, "El identificador del comando no es válido.");
        }

        if (comando.SocioId == Guid.Empty || comando.PersonaId == Guid.Empty)
        {
            return Error.Funcional(MotorPla.CodigoErrorContextoInvalido, "El identificador del socio o persona no puede ser vacío.");
        }

        if (comando.SocioId is null && comando.PersonaId is null)
        {
            return Error.Funcional(MotorPla.CodigoErrorContextoInvalido, "Debe indicar el socio o la persona de la operación.");
        }

        if (comando.TipoTransaccionId == Guid.Empty)
        {
            return Error.Funcional(MotorPla.CodigoErrorContextoInvalido, "El identificador del tipo de transacción no puede ser vacío.");
        }

        if (comando.TipoTransaccionId is null && string.IsNullOrWhiteSpace(comando.CodigoTipoTransaccion))
        {
            return Error.Funcional(MotorPla.CodigoErrorContextoInvalido, "Debe indicar el tipo de transacción de la operación.");
        }

        if (comando.MontoCentavos <= 0)
        {
            return Error.Funcional(MotorPla.CodigoErrorContextoInvalido, "El monto de la operación debe ser mayor que cero.");
        }

        if (comando.EvaluarTopeResu && (comando.CuentaAhorroId is null || comando.CuentaAhorroId == Guid.Empty || comando.SocioId is null))
        {
            return Error.Funcional(
                MotorPla.CodigoErrorContextoInvalido,
                "Para evaluar el tope RESU junto con el control de efectivo debe indicar la cuenta de ahorro y el socio.");
        }

        return null;
    }

    private static Error? ValidarDatosAlerta(RegistrarAlertaRechazoEfectivoComando comando)
    {
        if (comando.ComandoId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorComandoId, "El identificador del comando no es válido.");
        }

        if (comando.PersonaId is null && comando.SocioId is null)
        {
            return Error.Funcional(MotorPla.CodigoErrorContextoInvalido, "Debe indicar la persona o el socio de la alerta.");
        }

        if (comando.PersonaId == Guid.Empty || comando.SocioId == Guid.Empty)
        {
            return Error.Funcional(MotorPla.CodigoErrorContextoInvalido, "El identificador de persona o socio no puede ser vacío.");
        }

        if (comando.FechaOperativa == default)
        {
            return Error.Funcional(MotorPla.CodigoErrorContextoInvalido, "La fecha operativa de la alerta es obligatoria.");
        }

        if (comando.MontoCentavos <= 0)
        {
            return Error.Funcional(MotorPla.CodigoErrorContextoInvalido, "El monto de la alerta debe ser mayor que cero.");
        }

        if (comando.CodigoSenalPla is not (MotorPla.CodigoSenalRechazoEfectivoMaximo or MotorPla.CodigoSenalFraccionamiento))
        {
            return Error.Funcional(
                MotorPla.CodigoErrorContextoInvalido,
                "La señal de alerta debe ser RECHAZO_EFECTIVO_MAXIMO o FRACCIONAMIENTO.");
        }

        if (string.IsNullOrWhiteSpace(comando.Motivo))
        {
            return Error.Funcional(MotorPla.CodigoErrorContextoInvalido, "El motivo de la alerta es obligatorio.");
        }

        return null;
    }

    private static DatosFormularioLicitud? MapearDatosFormulario(DatosFormularioLicitudEntrada? entrada) =>
        entrada is null
            ? null
            : new DatosFormularioLicitud(
                entrada.BeneficiarioFinal,
                entrada.OrigenFondos,
                entrada.DestinoFondos,
                entrada.Forma,
                entrada.ArchivoId);

    private static Resultado<T> ExigirParametro<T>(Resultado<T?> lectura, string codigo)
        where T : struct
    {
        if (lectura.EsFallo)
        {
            return lectura.Error;
        }

        return lectura.Valor is { } valor
            ? valor
            : Error.Funcional(
                MotorPla.CodigoErrorParametroNoVigente,
                $"No existe un parámetro {codigo} vigente para la fecha operativa.");
    }

    private static string NormalizarMotivo(string motivo)
    {
        var limpio = motivo.Trim();
        return limpio.Length <= AlertaLavado.LongitudMaximaMotivo
            ? limpio
            : limpio[..AlertaLavado.LongitudMaximaMotivo];
    }

    private static Resultado<ResultadoControlEfectivoDto> ResolverIdempotenciaEvaluacion(
        ComandoProcesado existente,
        string huella)
    {
        var guardado = existente.Como<ResultadoControlEfectivoDto>();
        return string.Equals(guardado.Huella, huella, StringComparison.Ordinal)
            ? guardado
            : Error.Funcional(
                CodigoErrorIdempotenciaConflicto,
                "El identificador de comando ya fue utilizado con datos distintos.");
    }

    private static Error PreservarConflictoOTecnicoRecuperable(Error error) =>
        string.Equals(error.Codigo, CodigoErrorIdempotenciaConflicto, StringComparison.Ordinal)
            ? error
            : AsegurarErrorTecnicoRecuperable(error);

    private static Error AsegurarErrorTecnicoRecuperable(Error error) =>
        error.Tipo == TipoError.Tecnico
            ? error
            : Error.Tecnico(error.Codigo, error.Mensaje);

    private static string CalcularHuella<T>(T valor) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(valor)));

    private sealed class EstrategiaRegistrarFormularioLicitud(
        ServicioControlLavadoEnEfectivo servicio,
        RegistrarFormularioLicitudComando comando,
        DatosFormularioLicitud datosValidados,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<FormularioLicitudRegistradoDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionRegistrarLicitud;

        public string EntidadTabla => TablaFormularioLicitud;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.Autorizar(tx, actorId, ct);

        public Task<Resultado<SalidaComando<FormularioLicitudRegistradoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarRegistroLicitud(transaccion, comando, datosValidados, huella, ct);

        public Resultado<FormularioLicitudRegistradoDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var guardado = existente.Como<FormularioLicitudRegistradoDto>();
            return string.Equals(guardado.Huella, huella, StringComparison.Ordinal)
                ? guardado
                : Error.Funcional(
                    CodigoErrorIdempotenciaConflicto,
                    "El identificador de comando ya fue utilizado con datos distintos.");
        }
    }
}
