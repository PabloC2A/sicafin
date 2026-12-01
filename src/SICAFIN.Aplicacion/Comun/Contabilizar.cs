using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.CajaYTesoreria;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ContabilidadYNomina;

namespace SICAFIN.Aplicacion.Comun;

/// <summary>Puerto de persistencia de <see cref="AsientoContable"/> y sus consultas operativas (<c>ADR-035</c>).</summary>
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

    /// <summary>Genera el siguiente número consecutivo de asiento contable.</summary>
    Task<string> GenerarSiguienteNumeroAsiento(ITransaccionUnidadDeTrabajo tx, DateOnly fecha, CancellationToken ct);

    /// <summary>Inserta la cabecera en estado <c>BORRADOR</c> y sus líneas en <c>con_asiento_detalle</c>.</summary>
    Task InsertarBorradorYDetalles(ITransaccionUnidadDeTrabajo tx, AsientoContable asiento, CancellationToken ct);

    /// <summary>Aprueba en base de datos el asiento previamente insertado en estado <c>BORRADOR</c>.</summary>
    Task Aprobar(ITransaccionUnidadDeTrabajo tx, Guid asientoId, Guid aprobadoPor, CancellationToken ct);
}

/// <summary>Puerto de persistencia de <see cref="Transaccion"/> (<c>ADR-035</c>).</summary>
public interface ITransaccionRepositorio
{
    /// <summary>Consulta la definición normativa de un tipo de transacción (<c>tes_tipo_transaccion</c>).</summary>
    Task<TipoTransaccionDatos?> ObtenerTipo(ITransaccionUnidadDeTrabajo tx, Guid tipoId, CancellationToken ct);

    /// <summary>Genera el siguiente número consecutivo de comprobante de tesorería.</summary>
    Task<string> GenerarSiguienteComprobante(ITransaccionUnidadDeTrabajo tx, DateOnly fecha, CancellationToken ct);

    /// <summary>Inserta la fila vigente en <c>tes_transaccion</c> vinculada al asiento aprobado.</summary>
    Task Insertar(ITransaccionUnidadDeTrabajo tx, Transaccion transaccion, CancellationToken ct);
}

/// <summary>Solicitud de contabilización dentro de una unidad de trabajo activa (<c>SD-C1</c>).</summary>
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
    TipoAsiento TipoAsiento = TipoAsiento.Diario);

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
/// Secuencia común <c>SD-C1 Contabilizar una transacción</c> (<c>SCRUM-83</c>): genera y aprueba el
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
    private readonly GeneradorAsientos _generador = new();

    /// <summary>
    /// Ejecuta <c>SD-C1</c> dentro de la transacción <c>BEGIN IMMEDIATE</c> abierta por el llamador,
    /// sin confirmar ni revertir por cuenta propia.
    /// </summary>
    public async Task<Resultado<ResultadoContabilizacion>> EjecutarEnTransaccion(
        ITransaccionUnidadDeTrabajo tx,
        SolicitudContabilizacion solicitud,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(solicitud);

        if (!sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is not { } actorId || sesion.SesionId is null)
        {
            return Error.Funcional("E-SEG-SESION", "Se requiere una sesión de usuario activa para contabilizar la transacción.");
        }

        try
        {
            var fechaContable = solicitud.FechaContable ?? await asientos.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
            if (fechaContable is not { } fecha)
            {
                return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta para contabilizar la operación.");
            }

            var tipo = await transacciones.ObtenerTipo(tx, solicitud.TipoId, ct).ConfigureAwait(false);
            if (tipo is null)
            {
                return Error.Funcional(CodigosError.PersistenciaReferencia, "El tipo de transacción seleccionado no existe.");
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
                solicitud.AprobadoPor,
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
                solicitud.TipoAsiento);

            var borradorAsiento = _generador.Contabilizar(transaccion, solicitudAsiento);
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
    /// Ejecuta <c>SD-C1</c> en una unidad de trabajo propia <c>BEGIN IMMEDIATE … COMMIT</c> con control
    /// de idempotencia sobre <c>aud_comando_procesado</c> y efectos operativos opcionales.
    /// </summary>
    public async Task<Resultado<ResultadoContabilizacion>> Ejecutar(
        ComandoContabilizacion comando,
        Func<ITransaccionUnidadDeTrabajo, ResultadoContabilizacion, CancellationToken, Task<Resultado>>? registrarEfectos = null,
        CancellationToken ct = default)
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

        await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
        try
        {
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
                var huellaActual = CalcularHuellaIntencion(comando.Operacion, comando.Solicitud, fechaIntencion);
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

            var contabilizado = await EjecutarEnTransaccion(tx, comando.Solicitud, ct).ConfigureAwait(false);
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
            }

            var resultadoConHuella = contabilizado.Valor with
            {
                HuellaIntencion = CalcularHuellaIntencion(comando.Operacion, comando.Solicitud, contabilizado.Valor.FechaContable),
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
            await tx.Deshacer(ct).ConfigureAwait(false);
            return traductor.Traducir(excepcion);
        }
    }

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

    private static string CalcularHuellaIntencion(string operacion, SolicitudContabilizacion solicitud, DateOnly fechaContable)
    {
        var partidas = ResolverPartidas(solicitud);
        var textoPartidas = string.Join(
            ';',
            partidas.Select(static p => string.Join(
                ',',
                p.Monto.Centavos.ToString(CultureInfo.InvariantCulture),
                p.Componente ?? string.Empty,
                p.ProductoId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
                p.SegmentoId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
                p.EstadoCartera ?? string.Empty,
                p.SocioId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
                p.Referencia?.Trim() ?? string.Empty)));

        var canonica = string.Join(
            '|',
            (operacion ?? string.Empty).Trim(),
            solicitud.TipoId.ToString("D", CultureInfo.InvariantCulture),
            solicitud.Valor.Centavos.ToString(CultureInfo.InvariantCulture),
            (solicitud.Glosa ?? string.Empty).Trim(),
            solicitud.TurnoId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
            solicitud.SocioId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
            solicitud.ProveedorId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
            solicitud.DocumentoSoporte?.Trim() ?? string.Empty,
            fechaContable.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            solicitud.AprobadoPor?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
            solicitud.SolicitudAprobacionId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
            solicitud.TipoAsiento.ToString(),
            partidas.Count.ToString(CultureInfo.InvariantCulture),
            textoPartidas);

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonica)));
    }
}
