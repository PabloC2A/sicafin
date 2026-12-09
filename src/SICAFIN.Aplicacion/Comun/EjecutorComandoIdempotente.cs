using System.Data.Common;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.Comun;


namespace SICAFIN.Aplicacion.Comun;

/// <summary>
/// Resultado producido dentro de una transacción listo para confirmarse de forma idempotente en
/// <c>aud_comando_procesado</c>.
/// </summary>
/// <typeparam name="T">Tipo de la proyección devuelta por el comando.</typeparam>
/// <param name="RegistroId">Identificador del registro principal afectado en la base de datos.</param>
/// <param name="Valor">Carga útil devuelta y serializada para reintentos idempotentes.</param>
public sealed record SalidaComando<T>(string RegistroId, T Valor);

/// <summary>
/// Contrato de estrategia para comandos idempotentes coordinados por <see cref="EjecutorComandoIdempotente"/>
/// (patrón Strategy).
/// </summary>
/// <typeparam name="T">Tipo del resultado devuelto por el comando.</typeparam>
public interface IEstrategiaComandoIdempotente<T>
{
    /// <summary>Identificador único del comando.</summary>
    Guid ComandoId { get; }

    /// <summary>Nombre estable de la operación registrada en <c>aud_comando_procesado</c>.</summary>
    string Operacion { get; }

    /// <summary>Nombre de la tabla principal afectada.</summary>
    string EntidadTabla { get; }

    /// <summary>
    /// Autorización del actor. Cuando existe, se evalúa dentro de la transacción antes de devolver un
    /// reintento, de modo que quien perdió el permiso no recibe el resultado guardado.
    /// </summary>
    Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>>? Autorizar => null;

    /// <summary>
    /// Valida precondiciones dentro de la transacción <c>BEGIN IMMEDIATE</c> antes de verificar o
    /// ejecutar el comando (por ejemplo, permisos vivos del actor).
    /// </summary>
    Task<Resultado> ValidarEnTransaccion(ITransaccionUnidadDeTrabajo transaccion, CancellationToken ct = default) =>
        Task.FromResult(Resultado.Exito());

    /// <summary>Ejecuta la lógica de negocio y persistencia dentro de la transacción activa.</summary>
    Task<Resultado<SalidaComando<T>>> Ejecutar(ITransaccionUnidadDeTrabajo transaccion, CancellationToken ct = default);

    /// <summary>
    /// Recupera y valida la coherencia de un comando previamente confirmado en <c>aud_comando_procesado</c>.
    /// </summary>
    Resultado<T> ResolverIdempotencia(ComandoProcesado existente)
    {
        ArgumentNullException.ThrowIfNull(existente);
        return existente.Como<T>();
    }
}

/// <summary>
/// Coordinador reutilizable que encapsula el ciclo de idempotencia y transacción <c>BEGIN IMMEDIATE</c>
/// (<c>YaProcesado → Iniciar → Validar → Ejecutar → Confirmar / Deshacer</c>; patrones Template Method y Strategy).
/// </summary>
public sealed class EjecutorComandoIdempotente
{
    private const string CodigoComandoObligatorio = "E-COM-COMANDO-ID";
    private const string CodigoConflictoIdempotencia = "E-COM-IDEMPOTENCIA-CONFLICTO";

    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly ITraductorErrores _traductorErrores;

    /// <summary>Inicializa el coordinador de comandos idempotentes.</summary>
    public EjecutorComandoIdempotente(
        IUnidadDeTrabajo unidadDeTrabajo,
        ITraductorErrores traductorErrores)
    {
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(traductorErrores);

        _unidadDeTrabajo = unidadDeTrabajo;
        _traductorErrores = traductorErrores;
    }

    /// <summary>
    /// Ejecuta un comando idempotente definido por una estrategia y devuelve un <see cref="Resultado{T}"/>.
    /// </summary>
    public async Task<Resultado<T>> Ejecutar<T>(
        IEstrategiaComandoIdempotente<T> estrategia,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(estrategia);

        if (ValidarMetadatosComando(estrategia) is { EsFallo: true } errorEntrada)
        {
            return errorEntrada.Error;
        }

        try
        {
            if (estrategia.Autorizar is null)
            {
                var previo = await VerificarIdempotenciaPreviaAsync(estrategia, ct).ConfigureAwait(false);
                if (previo.Resuelto)
                {
                    return previo.Resultado!;
                }
            }

            return await EjecutarDentroDeTransaccionAsync(estrategia, ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            return _traductorErrores.Traducir(ex);
        }
    }

    /// <summary>
    /// Ejecuta un comando idempotente mediante delegados sin requerir una clase de estrategia dedicada.
    /// </summary>
    public Task<Resultado<T>> Ejecutar<T>(
        Guid comandoId,
        string operacion,
        string entidadTabla,
        Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado<SalidaComando<T>>>> ejecutar,
        Func<ComandoProcesado, Resultado<T>>? resolverIdempotencia = null,
        Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>>? autorizar = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(ejecutar);

        return Ejecutar(
            new EstrategiaDelegada<T>(comandoId, operacion, entidadTabla, ejecutar, resolverIdempotencia, autorizar),
            ct);
    }

    /// <summary>
    /// Ejecuta un comando idempotente mediante estrategia y lo adapta a <see cref="RespuestaAplicacion{T}"/>.
    /// </summary>
    public async Task<RespuestaAplicacion<T>> EjecutarParaServicio<T>(
        IEstrategiaComandoIdempotente<T> estrategia,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await Ejecutar(estrategia, ct).ConfigureAwait(false));

    /// <summary>
    /// Ejecuta un comando idempotente mediante delegados y lo adapta a <see cref="RespuestaAplicacion{T}"/>.
    /// </summary>
    public async Task<RespuestaAplicacion<T>> EjecutarParaServicio<T>(
        Guid comandoId,
        string operacion,
        string entidadTabla,
        Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado<SalidaComando<T>>>> ejecutar,
        Func<ComandoProcesado, Resultado<T>>? resolverIdempotencia = null,
        Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>>? autorizar = null,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await Ejecutar(
            comandoId,
            operacion,
            entidadTabla,
            ejecutar,
            resolverIdempotencia,
            autorizar,
            ct).ConfigureAwait(false));

    /// <summary>
    /// Ejecuta un comando idempotente autorizando declarativamente contra <see cref="PoliticaAutorizacion"/>
    /// dentro de la misma transacción <c>BEGIN IMMEDIATE</c>.
    /// </summary>
    public Task<RespuestaAplicacion<T>> EjecutarParaServicio<T>(
        Guid comandoId,
        string operacion,
        string entidadTabla,
        IContextoActor actor,
        PoliticaAutorizacion politica,
        Func<ITransaccionUnidadDeTrabajo, Guid, CancellationToken, Task<Resultado<SalidaComando<T>>>> ejecutar,
        Func<ComandoProcesado, Resultado<T>>? resolverIdempotencia = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(politica);
        ArgumentNullException.ThrowIfNull(ejecutar);

        var actorValidado = actor.RequerirActorHumano();
        if (actorValidado.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Desde<T>(actorValidado.Error));
        }

        return EjecutarParaServicio(
            comandoId,
            operacion,
            entidadTabla,
            (tx, token) => ejecutar(tx, actorValidado.Valor, token),
            resolverIdempotencia,
            async (tx, token) =>
            {
                var autorizado = await actor.AutorizarAsync(tx, politica, token).ConfigureAwait(false);
                return autorizado.EsFallo ? autorizado.Error : Resultado.Exito();
            },
            ct);
    }

    private static Resultado ValidarMetadatosComando<T>(IEstrategiaComandoIdempotente<T> estrategia)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(estrategia.Operacion);
        ArgumentException.ThrowIfNullOrWhiteSpace(estrategia.EntidadTabla);

        return estrategia.ComandoId == Guid.Empty
            ? Error.Funcional(CodigoComandoObligatorio, "El identificador del comando es obligatorio.")
            : Resultado.Exito();
    }

    private async Task<EstadoIdempotencia<T>> VerificarIdempotenciaPreviaAsync<T>(
        IEstrategiaComandoIdempotente<T> estrategia,
        CancellationToken ct)
    {
        var previo = await _unidadDeTrabajo.YaProcesado(
            estrategia.ComandoId,
            estrategia.Operacion,
            ct).ConfigureAwait(false);

        return InterpretarConsultaIdempotencia(estrategia, previo);
    }

    private static async Task<EstadoIdempotencia<T>> VerificarIdempotenciaEnTransaccionAsync<T>(
        ITransaccionUnidadDeTrabajo tx,
        IEstrategiaComandoIdempotente<T> estrategia,
        CancellationToken ct)
    {
        var previo = await tx.YaProcesado(
            estrategia.ComandoId,
            estrategia.Operacion,
            estrategia.EntidadTabla,
            ct).ConfigureAwait(false);

        return InterpretarConsultaIdempotencia(estrategia, previo);
    }

    private async Task<Resultado<T>> EjecutarDentroDeTransaccionAsync<T>(
        IEstrategiaComandoIdempotente<T> estrategia,
        CancellationToken ct)
    {
        var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
        try
        {
            if (estrategia.Autorizar is { } autorizar)
            {
                var autorizado = await autorizar(tx, ct).ConfigureAwait(false);
                if (autorizado.EsFallo)
                {
                    await DeshacerSeguroAsync(tx, ct).ConfigureAwait(false);
                    return autorizado.Error;
                }
            }

            var previo = await VerificarIdempotenciaEnTransaccionAsync(tx, estrategia, ct).ConfigureAwait(false);
            if (previo.Resuelto)
            {
                await DeshacerSeguroAsync(tx, ct).ConfigureAwait(false);
                return previo.Resultado!;
            }

            var validacion = await estrategia.ValidarEnTransaccion(tx, ct).ConfigureAwait(false);
            if (validacion.EsFallo)
            {
                await DeshacerSeguroAsync(tx, ct).ConfigureAwait(false);
                return validacion.Error;
            }

            var ejecucion = await estrategia.Ejecutar(tx, ct).ConfigureAwait(false);
            if (ejecucion.EsFallo)
            {
                await DeshacerSeguroAsync(tx, ct).ConfigureAwait(false);
                return ejecucion.Error;
            }

            var salida = ejecucion.Valor;
            if (salida is null || string.IsNullOrWhiteSpace(salida.RegistroId))
            {
                await DeshacerSeguroAsync(tx, ct).ConfigureAwait(false);
                throw new InvalidOperationException("La estrategia de comando debe devolver un RegistroId válido.");
            }

            return await tx.Confirmar(
                estrategia.ComandoId,
                estrategia.Operacion,
                estrategia.EntidadTabla,
                salida.RegistroId,
                salida.Valor,
                ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            await DeshacerSeguroAsync(tx, CancellationToken.None).ConfigureAwait(false);
            return _traductorErrores.Traducir(ex);
        }
        finally
        {
            await tx.DisposeAsync().ConfigureAwait(false);
        }
    }

    private static async Task DeshacerSeguroAsync(ITransaccionUnidadDeTrabajo tx, CancellationToken ct)
    {
        try
        {
            await tx.Deshacer(ct).ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            // La transacción ya fue revertida o cerrada por el motor antes de la limpieza.
        }
    }

    private static EstadoIdempotencia<T> InterpretarConsultaIdempotencia<T>(
        IEstrategiaComandoIdempotente<T> estrategia,
        Resultado<ComandoProcesado?> consulta)
    {
        if (consulta.EsFallo)
        {
            return EstadoIdempotencia<T>.ConResultado(consulta.Error);
        }

        if (consulta.Valor is not { } existente)
        {
            return EstadoIdempotencia<T>.SinProcesar();
        }

        return EstadoIdempotencia<T>.ConResultado(ResolverExistente(estrategia, existente));
    }

    private static Resultado<T> ResolverExistente<T>(
        IEstrategiaComandoIdempotente<T> estrategia,
        ComandoProcesado existente)
    {
        if (!string.Equals(existente.EntidadTabla, estrategia.EntidadTabla, StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigoConflictoIdempotencia,
                "El identificador del comando ya fue utilizado para una entidad distinta.");
        }

        return estrategia.ResolverIdempotencia(existente);
    }

    private readonly record struct EstadoIdempotencia<T>(bool Resuelto, Resultado<T>? Resultado)
    {
        public static EstadoIdempotencia<T> SinProcesar() => new(false, null);

        public static EstadoIdempotencia<T> ConResultado(Resultado<T> resultado) => new(true, resultado);
    }

    private sealed class EstrategiaDelegada<T>(
        Guid comandoId,
        string operacion,
        string entidadTabla,
        Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado<SalidaComando<T>>>> ejecutar,
        Func<ComandoProcesado, Resultado<T>>? resolverIdempotencia,
        Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>>? autorizar) : IEstrategiaComandoIdempotente<T>
    {
        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>>? Autorizar => autorizar;

        public Guid ComandoId => comandoId;

        public string Operacion => operacion;

        public string EntidadTabla => entidadTabla;

        public Task<Resultado<SalidaComando<T>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            ejecutar(transaccion, ct);

        public Resultado<T> ResolverIdempotencia(ComandoProcesado existente) =>
            resolverIdempotencia is not null
                ? resolverIdempotencia(existente)
                : existente.Como<T>();
    }
}
