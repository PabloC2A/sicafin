using System.Buffers;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.CajaOperativa;

using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Contabilidad;


namespace SICAFIN.Aplicacion.Comun;

/// <summary>Datos mínimos de una cuenta del plan contable consultada por código.</summary>
public sealed record CuentaPlanPorCodigoDatos(
    Guid CuentaContableId,
    string Codigo,
    bool Movimiento,
    bool TieneSubcuentas,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta);

/// <summary>Puerto de persistencia de <see cref="AsientoContable"/> y sus consultas operativas.</summary>
public interface IAsientoContableRepositorio
{
    /// <summary>Obtiene la fecha operativa abierta actual de <c>reg_fecha_operativa</c>.</summary>
    Task<DateOnly?> ObtenerFechaOperativaAbierta(ITransaccionUnidadDeTrabajo tx, CancellationToken ct);

    /// <summary>Obtiene el periodo contable correspondiente al año y mes de <paramref name="fecha"/>.</summary>
    Task<PeriodoContableContexto?> ObtenerPeriodoParaFecha(ITransaccionUnidadDeTrabajo tx, DateOnly fecha, CancellationToken ct);

    /// <summary>Lista reglas de <c>con_matriz_contable</c> vigentes a <paramref name="fecha"/> para <paramref name="tipoId"/>.</summary>
    Task<IReadOnlyList<MatrizContable>> ListarMatrizVigente(
        ITransaccionUnidadDeTrabajo tx,
        Guid tipoId,
        DateOnly fecha,
        CancellationToken ct);

    /// <summary>Consulta una cuenta del plan contable por su código canónico (sin puntos).</summary>
    Task<CuentaPlanPorCodigoDatos?> ObtenerCuentaPorCodigo(
        ITransaccionUnidadDeTrabajo tx,
        string codigoCanonico,
        CancellationToken ct);

    /// <summary>Genera el siguiente número consecutivo de asiento contable.</summary>
    Task<string> GenerarSiguienteNumeroAsiento(ITransaccionUnidadDeTrabajo tx, DateOnly fecha, CancellationToken ct);

    /// <summary>Inserta la cabecera en estado <c>BORRADOR</c> y sus líneas en <c>con_asiento_detalle</c>.</summary>
    Task InsertarBorradorYDetalles(ITransaccionUnidadDeTrabajo tx, AsientoContable asiento, CancellationToken ct);

    /// <summary>Aprueba en base de datos el asiento previamente insertado en estado <c>BORRADOR</c>.</summary>
    Task Aprobar(ITransaccionUnidadDeTrabajo tx, Guid asientoId, Guid aprobadoPor, CancellationToken ct);
}

/// <summary>Proyección de una solicitud de doble firma e intención financiera para validar su ejecución.</summary>
public sealed record SolicitudAprobacionEjecucionDatos(
    Guid SolicitudId,
    Guid SolicitanteId,
    Guid? AprobadorId,
    string Estado,
    DateTimeOffset FechaSolicitud,
    DateTimeOffset? FechaResolucion,
    Guid IntencionFinancieraId,
    string? MotivoRechazo,
    string? OperacionIntencion,
    string? HashIntencion,
    bool YaConsumida);

/// <summary>Puerto de persistencia de <see cref="Transaccion"/>.</summary>
public interface ITransaccionRepositorio
{
    /// <summary>Consulta la definición normativa de un tipo de transacción (<c>tes_tipo_transaccion</c>).</summary>
    Task<TipoTransaccionDatos?> ObtenerTipo(ITransaccionUnidadDeTrabajo tx, Guid tipoId, CancellationToken ct);

    /// <summary>
    /// Verifica una solicitud de aprobación aprobada por segunda persona distinta del actor y aún no consumida,
    /// devolviendo el identificador del aprobador registrado en <c>aud_solicitud_aprobacion</c>.
    /// </summary>
    Task<Guid?> ObtenerAprobadorDeSolicitudValida(
        ITransaccionUnidadDeTrabajo tx,
        Guid solicitudAprobacionId,
        Guid actorId,
        CancellationToken ct);

    /// <summary>
    /// Obtiene los metadatos completos de la solicitud de doble firma e intención financiera vinculada
    /// para validar expiración (<c>E-AUD-EXPIRADA</c>) e integridad de intención (<c>E-AUD-INTENCION-ALTERADA</c>).
    /// </summary>
    Task<SolicitudAprobacionEjecucionDatos?> ObtenerSolicitudParaEjecucion(
        ITransaccionUnidadDeTrabajo tx,
        Guid solicitudAprobacionId,
        CancellationToken ct) =>
        Task.FromResult<SolicitudAprobacionEjecucionDatos?>(null);

    /// <summary>Genera el siguiente número consecutivo de comprobante de tesorería.</summary>
    Task<string> GenerarSiguienteComprobante(ITransaccionUnidadDeTrabajo tx, DateOnly fecha, CancellationToken ct);

    /// <summary>Inserta la fila vigente en <c>tes_transaccion</c> vinculada al asiento aprobado.</summary>
    Task Insertar(ITransaccionUnidadDeTrabajo tx, Transaccion transaccion, CancellationToken ct);
}

/// <summary>
/// Solicitud de contabilización dentro de una unidad de trabajo activa.
/// <para>
/// <see cref="Contabilizar"/> restringe <paramref name="TipoAsiento"/> a
/// <see cref="TipoAsiento.Diario"/> para los asientos automáticos emitidos bajo <c>AmbitoSistema()</c>;
/// los demás tipos (<c>Ajuste</c>, <c>Provision</c>, <c>Depreciacion</c>, <c>Cierre</c>, <c>Reverso</c>)
/// siguen disponibles en <see cref="AsientoContable"/> y <see cref="GeneradorAsientos"/> para sus casos de uso dedicados.
/// </para>
/// <para>
/// Respecto a doble firma, cuando la operación la exige se valida <paramref name="SolicitudAprobacionId"/>
/// contra <c>aud_solicitud_aprobacion</c> y se exige un aprobador distinto del registrador tanto en dominio
/// como al persistir <c>tes_transaccion.aprobado_por</c>, impidiendo confirmar filas incompletas con
/// <c>aprobado_por IS NULL</c> (reforzado en esquema <c>user_version = 4</c> por
/// <c>trg_tes_transaccion__actor_sesion_aprobado_por_ins</c>, Issue #64).
/// </para>
/// </summary>
public sealed record SolicitudContabilizacion(
    Guid TipoId,
    Dinero Valor,
    string Glosa,
    Guid? TurnoId = null,
    Guid? SocioId = null,
    Guid? ProveedorId = null,
    string? DocumentoSoporte = null,
    DateOnly? FechaContable = null,
    Guid? AprobadoPor = null,
    Guid? SolicitudAprobacionId = null,
    IReadOnlyList<PartidaAContabilizar>? Partidas = null,
    TipoAsiento TipoAsiento = TipoAsiento.Diario,
    bool PermitirSesionSistema = false,
    IReadOnlyList<PartidaAContabilizar>? PartidasDebe = null);

/// <summary>Comando autónomo e idempotente para ejecutar <see cref="Contabilizar"/>.</summary>
public sealed record ComandoContabilizacion(
    Guid ComandoId,
    string Operacion,
    SolicitudContabilizacion Solicitud);

/// <summary>Resultado confirmado de una operación contabilizada por <see cref="Contabilizar"/>.</summary>
public sealed record ResultadoContabilizacion(
    Guid TransaccionId,
    string Comprobante,
    Guid AsientoId,
    string NumeroAsiento,
    DateOnly FechaContable,
    long ValorCentavos,
    string HuellaIntencion);

/// <summary>
/// Secuencia común Contabilizar una transacción: genera y aprueba el
/// asiento automático bajo la sesión técnica <c>sistema</c>, restablece incondicionalmente la sesión
/// humana en <c>finally</c> y persiste <c>tes_transaccion</c> vinculada en la misma unidad de trabajo.
/// </summary>
public sealed class Contabilizar(
    IUnidadDeTrabajo unidadDeTrabajo,
    ISesion sesion,
    ITraductorErrores traductor,
    TimeProvider reloj,
    IAsientoContableRepositorio asientos,
    ITransaccionRepositorio transacciones)
{
    private const string TablaTransaccion = "tes_transaccion";
    private const string CodigoErrorEfectosRequeridos = "E-COM-EFECTOS-REQUERIDOS";
    private static readonly JsonSerializerOptions OpcionesJsonCanonico = new()
    {
        WriteIndented = false,
    };
    private readonly GeneradorAsientos _generador = new();

    internal async Task<Resultado<MatrizContable>> ResolverImputacion(
        ITransaccionUnidadDeTrabajo tx, ContextoMatrizContable contexto, CancellationToken ct)
    {
        var reglas = await asientos.ListarMatrizVigente(tx, contexto.TipoId, contexto.FechaContable, ct).ConfigureAwait(false);
        return GeneradorAsientos.SeleccionarRegla(reglas, contexto);
    }

    internal async Task<Resultado<Guid>> ResolverCuentaContableParaOrdenAsync(
        ITransaccionUnidadDeTrabajo tx,
        string codigoCuentaContable,
        DateOnly fechaOperativa,
        CancellationToken ct)
    {
        var codigoLimpio = codigoCuentaContable.Trim();
        var validacionSintaxis = CuentaContable.ValidarCodigoYMovimiento(codigoLimpio, movimiento: true, tieneSubcuentas: false);
        if (validacionSintaxis.EsFallo)
        {
            return validacionSintaxis.Error;
        }

        var codigoCanonico = codigoLimpio.Replace(".", string.Empty, StringComparison.Ordinal);
        var cuenta = await asientos.ObtenerCuentaPorCodigo(tx, codigoCanonico, ct).ConfigureAwait(false);
        if (cuenta is null)
        {
            return Error.Funcional(
                "E-CON-CUENTA-NO-ENCONTRADA",
                $"La cuenta contable '{codigoLimpio}' no existe en el plan de cuentas.");
        }

        if (!cuenta.Movimiento || cuenta.TieneSubcuentas)
        {
            return Error.Funcional(
                "E-CON-012",
                $"La cuenta contable '{cuenta.Codigo}' no admite movimientos (debe ser una cuenta hoja).");
        }

        var validacionCuenta = CuentaContable.ValidarMovimiento(cuenta.Codigo, cuenta.TieneSubcuentas);
        if (validacionCuenta.EsFallo)
        {
            return validacionCuenta.Error;
        }

        if (fechaOperativa < cuenta.VigenteDesde || (cuenta.VigenteHasta is { } vigenteHasta && fechaOperativa > vigenteHasta))
        {
            return Error.Funcional(
                "E-CON-013",
                $"La cuenta contable '{cuenta.Codigo}' no está vigente para la fecha operativa {fechaOperativa:yyyy-MM-dd}.");
        }

        return cuenta.CuentaContableId;
    }

    /// <summary>
    /// Ejecuta dentro de la transacción <c>BEGIN IMMEDIATE</c> abierta por el llamador,
    /// sin confirmar ni revertir por cuenta propia.
    /// </summary>
    public Task<Resultado<ResultadoContabilizacion>> EjecutarEnTransaccion(
        ITransaccionUnidadDeTrabajo tx,
        SolicitudContabilizacion solicitud,
        CancellationToken ct = default) =>
        EjecutarEnTransaccionInterno(tx, solicitud, tipoResuelto: null, ct);

    private async Task<Resultado<ResultadoContabilizacion>> EjecutarEnTransaccionInterno(
        ITransaccionUnidadDeTrabajo tx,
        SolicitudContabilizacion solicitud,
        TipoTransaccionDatos? tipoResuelto,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(solicitud);

        if (!sesion.Autenticada || (!solicitud.PermitirSesionSistema && sesion.EsSistema) || sesion.UsuarioId is not { } actorId || sesion.SesionId is null)
        {
            return Error.Funcional("E-SEG-SESION", "Se requiere una sesión de usuario activa para contabilizar la transacción.");
        }

        try
        {
            if (solicitud.TipoAsiento != TipoAsiento.Diario)
            {
                return Error.Funcional(
                    CodigosError.PersistenciaValidacion,
                    "La contabilización operativa automática solo admite asientos de tipo Diario.");
            }

            var fechaOperativa = await asientos.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
            if (fechaOperativa is not { } fecha)
            {
                return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta para contabilizar la operación.");
            }

            if (solicitud.FechaContable is { } fechaExplicita && fechaExplicita != fecha)
            {
                return Error.Funcional(
                    CodigosError.Reg013,
                    "La fecha contable debe coincidir con la fecha operativa abierta de la caja.");
            }

            var tipo = tipoResuelto ?? await transacciones.ObtenerTipo(tx, solicitud.TipoId, ct).ConfigureAwait(false);
            if (tipo is null)
            {
                return Error.Funcional(CodigosError.PersistenciaReferencia, "El tipo de transacción seleccionado no existe.");
            }

            var requiereDobleFirma = tipo.RequiereDobleFirma &&
                (tipo.MontoDobleFirma.Centavos == 0 || solicitud.Valor.Centavos >= tipo.MontoDobleFirma.Centavos);

            Guid? aprobadorEfectivo = solicitud.AprobadoPor;
            if (requiereDobleFirma && solicitud.SolicitudAprobacionId is null)
            {
                return Error.Funcional(
                    CodigosError.Tes013,
                    "La operación exige doble firma mediante una solicitud de aprobación aprobada por un supervisor.");
            }

            if (solicitud.SolicitudAprobacionId is { } solicitudAprobacionId)
            {
                var aprobadorSolicitud = await transacciones
                    .ObtenerAprobadorDeSolicitudValida(tx, solicitudAprobacionId, actorId, ct)
                    .ConfigureAwait(false);
                if (aprobadorSolicitud is null)
                {
                    return Error.Funcional(
                        CodigosError.Tes013,
                        "La solicitud de aprobación debe estar aprobada por un supervisor distinto del registrador y no haber sido utilizada.");
                }

                if (solicitud.AprobadoPor is { } aprobadorExplicito && aprobadorExplicito != aprobadorSolicitud.Value)
                {
                    return Error.Funcional(
                        CodigosError.Tes013,
                        "El aprobador indicado no coincide con el supervisor que aprobó la solicitud.");
                }

                aprobadorEfectivo = aprobadorSolicitud.Value;
            }

            var periodo = await asientos.ObtenerPeriodoParaFecha(tx, fecha, ct).ConfigureAwait(false);
            if (periodo is null)
            {
                return Error.Funcional(CodigosError.Con008, "No existe un periodo contable configurado para la fecha operativa.");
            }

            var reglas = await asientos.ListarMatrizVigente(tx, tipo.TipoId, fecha, ct).ConfigureAwait(false);
            var comprobante = await transacciones.GenerarSiguienteComprobante(tx, fecha, ct).ConfigureAwait(false);
            var numeroAsiento = await asientos.GenerarSiguienteNumeroAsiento(tx, fecha, ct).ConfigureAwait(false);

            var creacionTransaccion = Transaccion.Registrar(
                tipo,
                comprobante,
                solicitud.Valor,
                fecha,
                reloj.GetUtcNow(),
                actorId,
                solicitud.TurnoId,
                solicitud.SocioId,
                solicitud.ProveedorId,
                solicitud.DocumentoSoporte,
                aprobadorEfectivo,
                solicitud.SolicitudAprobacionId);
            if (creacionTransaccion.EsFallo)
            {
                return creacionTransaccion.Error;
            }

            var transaccion = creacionTransaccion.Valor;
            var partidas = ResolverPartidas(solicitud);
            var solicitudAsiento = new SolicitudAsientoAutomatico(
                numeroAsiento,
                solicitud.Glosa,
                periodo,
                partidas,
                reglas,
                solicitud.TipoAsiento,
                solicitud.PartidasDebe);

            var datosContables = new DatosTransaccionContable(transaccion.TipoId, transaccion.FechaContable, transaccion.Valor);
            var borradorAsiento = _generador.Contabilizar(datosContables, solicitudAsiento);
            if (borradorAsiento.EsFallo)
            {
                return borradorAsiento.Error;
            }

            var asiento = borradorAsiento.Valor;
            using (sesion.AmbitoSistema())
            {
                await asientos.InsertarBorradorYDetalles(tx, asiento, ct).ConfigureAwait(false);
                var aprobacion = asiento.Aprobar(AsientoContable.UsuarioSistemaId);
                if (aprobacion.EsFallo)
                {
                    return aprobacion.Error;
                }

                await asientos.Aprobar(tx, asiento.AsientoId, AsientoContable.UsuarioSistemaId, ct).ConfigureAwait(false);
            }

            var vinculacion = transaccion.Contabilizar(asiento);
            if (vinculacion.EsFallo)
            {
                return vinculacion.Error;
            }

            await transacciones.Insertar(tx, transaccion, ct).ConfigureAwait(false);

            var huellaIntencion = CalcularHuellaIntencion(string.Empty, solicitud, fecha);
            return new ResultadoContabilizacion(
                transaccion.TransaccionId,
                transaccion.Comprobante,
                asiento.AsientoId,
                asiento.Numero,
                transaccion.FechaContable,
                transaccion.Valor.Centavos,
                huellaIntencion);
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            return traductor.Traducir(excepcion);
        }
    }

    /// <summary>
    /// Ejecuta en una unidad de trabajo propia <c>BEGIN IMMEDIATE … COMMIT</c> con control
    /// de idempotencia sobre <c>aud_comando_procesado</c>, sin efectos operativos adicionales.
    /// <para>
    /// Restringida estrictamente a operaciones no auxiliares de tesorería o contabilidad (<c>TES</c>/<c>CON</c>)
    /// que no generan movimientos en libros auxiliares. Cualquier operación de módulos auxiliares
    /// (<c>AHO</c>, <c>CRE</c>, <c>PER</c>) es rechazada con <c>E-COM-EFECTOS-REQUERIDOS</c> antes de
    /// insertar asientos, transacciones o comandos procesados, exigiendo el uso de
    /// <see cref="Ejecutar{TEfecto}"/>.
    /// </para>
    /// </summary>
    public Task<Resultado<ResultadoContabilizacion>> Ejecutar(
        ComandoContabilizacion comando,
        CancellationToken ct = default) =>
        EjecutarInterno(comando, efectosCanonicos: null, registrarEfectos: null, verificarInmutabilidadEfectos: null, ct);

    /// <summary>
    /// Ejecuta en una unidad de trabajo propia <c>BEGIN IMMEDIATE … COMMIT</c> con control
    /// de idempotencia sobre <c>aud_comando_procesado</c> y efectos operativos derivados obligatoriamente
    /// de <paramref name="datosEfectos"/>. Los mismos datos se serializan de forma canónica en la huella
    /// de intención y se entregan a <paramref name="registrarEfectos"/>, rechazando datos ausentes,
    /// vacíos o mutados durante la ejecución.
    /// </summary>
    public Task<Resultado<ResultadoContabilizacion>> Ejecutar<TEfecto>(
        ComandoContabilizacion comando,
        TEfecto datosEfectos,
        Func<ITransaccionUnidadDeTrabajo, ResultadoContabilizacion, TEfecto, CancellationToken, Task<Resultado>> registrarEfectos,
        CancellationToken ct = default)
        where TEfecto : notnull
    {
        ArgumentNullException.ThrowIfNull(comando);
        ArgumentNullException.ThrowIfNull(comando.Solicitud);
        ArgumentNullException.ThrowIfNull(registrarEfectos);

        var efectosCanonicos = SerializarEfectosCanonicos(datosEfectos);
        if (efectosCanonicos.EsFallo)
        {
            return Task.FromResult(Resultado<ResultadoContabilizacion>.Fallo(efectosCanonicos.Error));
        }

        var huellaInicialEfectos = efectosCanonicos.Valor;
        return EjecutarInterno(
            comando,
            huellaInicialEfectos,
            (tx, resultado, token) => registrarEfectos(tx, resultado, datosEfectos, token),
            () =>
            {
                var actual = SerializarEfectosCanonicos(datosEfectos);
                return actual.EsExito && string.Equals(actual.Valor, huellaInicialEfectos, StringComparison.Ordinal);
            },
            ct);
    }

    private async Task<Resultado<ResultadoContabilizacion>> EjecutarInterno(
        ComandoContabilizacion comando,
        string? efectosCanonicos,
        Func<ITransaccionUnidadDeTrabajo, ResultadoContabilizacion, CancellationToken, Task<Resultado>>? registrarEfectos,
        Func<bool>? verificarInmutabilidadEfectos,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(comando);
        ArgumentNullException.ThrowIfNull(comando.Solicitud);

        if (comando.ComandoId == Guid.Empty || comando.ComandoId.Version != 7)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "Ingrese un identificador de comando UUIDv7.");
        }

        if (string.IsNullOrWhiteSpace(comando.Operacion))
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Indique la operación del comando contable.");
        }

        if (!sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is null || sesion.SesionId is null)
        {
            return Error.Funcional("E-SEG-SESION", "Se requiere una sesión de usuario activa para contabilizar la transacción.");
        }

        ITransaccionUnidadDeTrabajo? tx = null;
        try
        {
            tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var procesado = await tx.YaProcesado(comando.ComandoId, comando.Operacion, TablaTransaccion, ct).ConfigureAwait(false);
            if (procesado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return procesado.Error;
            }

            if (procesado.Valor is { } anterior)
            {
                var previo = anterior.Como<ResultadoContabilizacion>();
                var fechaIntencion = comando.Solicitud.FechaContable ?? previo.FechaContable;
                var huellaActual = CalcularHuellaIntencion(comando.Operacion, comando.Solicitud, fechaIntencion, efectosCanonicos);
                if (!string.Equals(previo.HuellaIntencion, huellaActual, StringComparison.Ordinal))
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return Error.Funcional(
                        "E-COM-IDEMPOTENCIA-CONFLICTO",
                        "El identificador del comando ya fue utilizado para una intención financiera distinta.");
                }

                await tx.Deshacer(ct).ConfigureAwait(false);
                return previo;
            }

            TipoTransaccionDatos? tipoResuelto = null;
            if (registrarEfectos is null)
            {
                tipoResuelto = await transacciones.ObtenerTipo(tx, comando.Solicitud.TipoId, ct).ConfigureAwait(false);
                if (tipoResuelto is null)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return Error.Funcional(CodigosError.PersistenciaReferencia, "El tipo de transacción seleccionado no existe.");
                }

                if (RequiereEfectosOperativos(tipoResuelto))
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return Error.Funcional(
                        CodigoErrorEfectosRequeridos,
                        $"Las operaciones del módulo {tipoResuelto.Modulo} ({tipoResuelto.Codigo}) requieren registrar sus efectos operativos en la misma unidad de trabajo mediante Ejecutar<TEfecto>.");
                }
            }

            var contabilizado = await EjecutarEnTransaccionInterno(tx, comando.Solicitud, tipoResuelto, ct).ConfigureAwait(false);
            if (contabilizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return contabilizado.Error;
            }

            if (registrarEfectos is not null)
            {
                var efectos = await registrarEfectos(tx, contabilizado.Valor, ct).ConfigureAwait(false);
                if (efectos.EsFallo)
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return efectos.Error;
                }

                if (verificarInmutabilidadEfectos is not null && !verificarInmutabilidadEfectos())
                {
                    await tx.Deshacer(ct).ConfigureAwait(false);
                    return Error.Funcional(
                        CodigosError.PersistenciaValidacion,
                        "Los datos de los efectos operativos deben permanecer inmutables durante la contabilización.");
                }
            }

            var resultadoConHuella = contabilizado.Valor with
            {
                HuellaIntencion = CalcularHuellaIntencion(comando.Operacion, comando.Solicitud, contabilizado.Valor.FechaContable, efectosCanonicos),
            };

            var confirmado = await tx.Confirmar(
                comando.ComandoId,
                comando.Operacion,
                TablaTransaccion,
                resultadoConHuella.TransaccionId.ToString("D", CultureInfo.InvariantCulture),
                resultadoConHuella,
                ct).ConfigureAwait(false);

            if (confirmado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return confirmado.Error;
            }

            return confirmado.Valor;
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            if (tx is not null)
            {
                await tx.Deshacer(CancellationToken.None).ConfigureAwait(false);
            }

            return traductor.Traducir(excepcion);
        }
        finally
        {
            if (tx is not null)
            {
                await tx.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    private static bool RequiereEfectosOperativos(TipoTransaccionDatos tipo) =>
        !string.Equals(tipo.Modulo.Trim(), "TES", StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(tipo.Modulo.Trim(), "CON", StringComparison.OrdinalIgnoreCase);

    private static IReadOnlyList<PartidaAContabilizar> ResolverPartidas(SolicitudContabilizacion solicitud)
    {
        if (solicitud.Partidas is { Count: > 0 } explicitas)
        {
            return explicitas;
        }

        return
        [
            new PartidaAContabilizar(
                solicitud.Valor,
                SocioId: solicitud.SocioId,
                Referencia: solicitud.DocumentoSoporte),
        ];
    }

    private static Resultado<string> SerializarEfectosCanonicos<TEfecto>(TEfecto datosEfectos)
    {
        if (datosEfectos is null)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "Los datos de los efectos operativos son obligatorios cuando la operación registra efectos adicionales.");
        }

        if (datosEfectos is string texto && string.IsNullOrWhiteSpace(texto))
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "Los datos de los efectos operativos no pueden estar vacíos.");
        }

        JsonElement elemento;
        try
        {
            elemento = JsonSerializer.SerializeToElement(datosEfectos, datosEfectos.GetType(), OpcionesJsonCanonico);
        }
        catch (Exception excepcion) when (excepcion is NotSupportedException or JsonException)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "Los datos de los efectos operativos deben ser serializables de forma canónica.");
        }

        if (EsJsonVacio(elemento))
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "Los datos de los efectos operativos deben contener información verificable para la idempotencia.");
        }

        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteString("Tipo", datosEfectos.GetType().FullName ?? typeof(TEfecto).Name);
            writer.WritePropertyName("Datos");
            EscribirJsonCanonico(writer, elemento);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static bool EsJsonVacio(JsonElement elemento) => elemento.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => true,
        JsonValueKind.String => string.IsNullOrWhiteSpace(elemento.GetString()),
        JsonValueKind.Object => !elemento.EnumerateObject().MoveNext(),
        JsonValueKind.Array => elemento.GetArrayLength() == 0,
        _ => false,
    };

    private static void EscribirJsonCanonico(Utf8JsonWriter writer, JsonElement elemento)
    {
        switch (elemento.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var propiedad in elemento.EnumerateObject().OrderBy(static p => p.Name, StringComparer.Ordinal))
                {
                    writer.WritePropertyName(propiedad.Name);
                    EscribirJsonCanonico(writer, propiedad.Value);
                }

                writer.WriteEndObject();
                break;

            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in elemento.EnumerateArray())
                {
                    EscribirJsonCanonico(writer, item);
                }

                writer.WriteEndArray();
                break;

            default:
                elemento.WriteTo(writer);
                break;
        }
    }

    private static string CalcularHuellaIntencion(
        string operacion,
        SolicitudContabilizacion solicitud,
        DateOnly fechaContable,
        string? efectosCanonicos = null)
    {
        var partidas = ResolverPartidas(solicitud);
        var canonico = new
        {
            Operacion = (operacion ?? string.Empty).Trim(),
            TipoId = solicitud.TipoId.ToString("D", CultureInfo.InvariantCulture),
            ValorCentavos = solicitud.Valor.Centavos,
            Glosa = (solicitud.Glosa ?? string.Empty).Trim(),
            TurnoId = solicitud.TurnoId?.ToString("D", CultureInfo.InvariantCulture),
            SocioId = solicitud.SocioId?.ToString("D", CultureInfo.InvariantCulture),
            ProveedorId = solicitud.ProveedorId?.ToString("D", CultureInfo.InvariantCulture),
            DocumentoSoporte = solicitud.DocumentoSoporte?.Trim(),
            FechaContable = fechaContable.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            AprobadoPor = solicitud.AprobadoPor?.ToString("D", CultureInfo.InvariantCulture),
            SolicitudAprobacionId = solicitud.SolicitudAprobacionId?.ToString("D", CultureInfo.InvariantCulture),
            TipoAsiento = solicitud.TipoAsiento.ToString(),
            Efectos = efectosCanonicos,
            Partidas = partidas.Select(static p => new
            {
                MontoCentavos = p.Monto.Centavos,
                p.Componente,
                ProductoId = p.ProductoId?.ToString("D", CultureInfo.InvariantCulture),
                SegmentoId = p.SegmentoId?.ToString("D", CultureInfo.InvariantCulture),
                p.EstadoCartera,
                SocioId = p.SocioId?.ToString("D", CultureInfo.InvariantCulture),
                Referencia = p.Referencia?.Trim(),
            }),
        };

        return Convert.ToHexStringLower(
            SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(canonico, OpcionesJsonCanonico))));
    }
}
