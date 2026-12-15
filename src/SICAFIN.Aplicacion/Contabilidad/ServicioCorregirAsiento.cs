using System.Globalization;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Contabilidad;


namespace SICAFIN.Aplicacion.Contabilidad;

/// <summary>
/// Comando idempotente para corregir un asiento contable: anula si está en borrador o crea su reverso
/// espejo en el periodo abierto si está aprobado.
/// </summary>
public sealed record CorregirAsientoComando(
    Guid ComandoId,
    Guid AsientoId,
    string Motivo,
    DateOnly? FechaReverso = null,
    Guid? PeriodoContableId = null,
    string? GlosaReverso = null);

/// <summary>
/// Comando idempotente para aprobar un asiento de reverso aplicando segregación de funciones o excepción
/// configurable <c>R-05</c>.
/// </summary>
public sealed record AprobarReversoAsientoComando(
    Guid ComandoId,
    Guid AsientoId,
    string? JustificacionExcepcion = null);

/// <summary>Proyección devuelta y persistida para idempotencia del flujo de corrección de asientos.</summary>
public sealed record CorreccionAsientoDto(
    Guid AsientoOriginalId,
    string Accion,
    Guid AsientoResultanteId,
    string Numero,
    Guid PeriodoContableId,
    DateOnly Fecha,
    string Tipo,
    string Glosa,
    string Estado,
    Guid? RevierteAsientoId,
    string? MotivoReverso,
    bool Cuadra,
    long TotalDebeCentavos,
    long TotalHaberCentavos,
    Guid ElaboradoPor,
    Guid? AprobadoPor,
    bool ExcepcionSinSegundaPersona,
    IReadOnlyList<LineaAsientoManualDto> Lineas);

/// <summary>
/// Caso de uso Corregir asiento: anula asientos en borrador, genera
/// asientos de reverso en espejo sobre un periodo abierto para asientos aprobados y gestiona la
/// aprobación del reverso respetando <c>R-05</c> sin borrado físico.
/// </summary>
public sealed class ServicioCorregirAsiento(
    EjecutorComandoIdempotente ejecutor,
    IAsientoCorreccionRepositorio asientos,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    TimeProvider reloj)
{
    /// <summary>Permiso requerido para corregir asientos y aprobar reversos.</summary>
    public const string PermisoCorregirAsiento = "d8.corregir_asiento";

    private const string RolContador = "CONTADOR";
    private const string TablaAsiento = "con_asiento_contable";

    /// <summary>
    /// Corrige un asiento registrado: si está en borrador lo anula; si está aprobado crea el asiento
    /// de reverso en espejo en estado borrador dentro del periodo contable abierto.
    /// </summary>
    public Task<RespuestaAplicacion<CorreccionAsientoDto>> CorregirAsiento(
        CorregirAsientoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!TryObtenerActorAutenticado(out var actorId))
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<CorreccionAsientoDto>(
                "E-SEG-SESION",
                "Debe iniciar sesión para corregir un asiento contable."));
        }

        return ejecutor.EjecutarParaServicio(new EstrategiaCorreccion(this, comando, actorId), ct);
    }

    /// <summary>Aprueba un asiento de reverso en borrador aplicando control <c>R-05</c> y espejo contable.</summary>
    public Task<RespuestaAplicacion<CorreccionAsientoDto>> AprobarAsiento(
        AprobarReversoAsientoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!TryObtenerActorAutenticado(out var actorId))
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<CorreccionAsientoDto>(
                "E-SEG-SESION",
                "Debe iniciar sesión para aprobar el asiento de reverso."));
        }

        return ejecutor.EjecutarParaServicio(new EstrategiaAprobacion(this, comando, actorId), ct);
    }

    private bool TryObtenerActorAutenticado(out Guid actorId)
    {
        if (sesion.Autenticada &&
            !sesion.EsSistema &&
            sesion.UsuarioId is { } id &&
            id != Guid.Empty &&
            sesion.SesionId is { } sesionId &&
            sesionId != Guid.Empty)
        {
            actorId = id;
            return true;
        }

        actorId = Guid.Empty;
        return false;
    }

    private async Task<Resultado> AutorizarContadorAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolContador, StringComparer.Ordinal) ||
            !rolesYPermisos.Permisos.Contains(PermisoCorregirAsiento, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO",
                "Se requieren el rol Contador y el permiso para corregir asientos contables.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<CorreccionAsientoDto>>> EjecutarCorreccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        CorregirAsientoComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        if (comando.AsientoId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Seleccione un asiento contable válido.");
        }

        var original = await asientos.ObtenerPorId(tx, comando.AsientoId, ct).ConfigureAwait(false);
        if (original is null)
        {
            return Error.Funcional("E-CON-NO-ENCONTRADO", "El asiento contable indicado no existe.");
        }

        if (original.Estado == EstadoAsiento.Borrador)
        {
            var anulacion = original.Anular(actorId, comando.Motivo);
            if (anulacion.EsFallo)
            {
                return anulacion.Error;
            }

            await asientos.Anular(tx, original.AsientoId, ct).ConfigureAwait(false);
            await asientos.RegistrarAnulacionEnBitacora(
                tx,
                original.AsientoId,
                actorId,
                reloj.GetUtcNow(),
                comando.Motivo.Trim(),
                ct).ConfigureAwait(false);

            return new SalidaComando<CorreccionAsientoDto>(
                original.AsientoId.ToString("D", CultureInfo.InvariantCulture),
                Proyectar(original.AsientoId, "ANULADO", original));
        }

        if (original.Estado != EstadoAsiento.Aprobado)
        {
            return Error.Funcional(
                CodigosError.Con002,
                "Transición de estado no permitida; el asiento seleccionado ya se encuentra anulado.");
        }

        if (original.Origen == OrigenAsiento.Automatico &&
            await asientos.TieneTransaccionTesoreriaVinculada(tx, original.AsientoId, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                "E-CON-ASIENTO-AUTOMATICO-TES",
                "Un asiento automático vinculado a una transacción operativa debe revertirse mediante supervisión de caja o anulación operativa, no con reverso contable puro.");
        }

        var reversoExistente = await asientos.ObtenerReversoPorAsientoOriginalId(tx, original.AsientoId, ct).ConfigureAwait(false);
        if (reversoExistente is not null)
        {
            return Error.Funcional(
                CodigosError.PersistenciaDuplicado,
                "El asiento aprobado ya cuenta con un asiento de reverso registrado.");
        }

        var fechaReverso = comando.FechaReverso
            ?? await asientos.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false)
            ?? original.Fecha;

        var periodo = comando.PeriodoContableId is { } periodoId && periodoId != Guid.Empty
            ? await asientos.ObtenerPeriodoPorId(tx, periodoId, ct).ConfigureAwait(false)
            : await asientos.ObtenerPeriodoPorFecha(tx, fechaReverso, ct).ConfigureAwait(false);
        if (periodo is null)
        {
            return Error.Funcional(
                CodigosError.Con008,
                "No existe un periodo contable configurado para registrar el reverso.");
        }

        var validacionPeriodo = AsientoContable.ValidarFechaEnPeriodo(
            fechaReverso,
            periodo.Anio,
            periodo.Mes,
            periodo.Abierto);
        if (validacionPeriodo.EsFallo)
        {
            return validacionPeriodo.Error;
        }

        var numeroReverso = await asientos.GenerarSiguienteNumeroAsiento(tx, fechaReverso, ct).ConfigureAwait(false);
        var creacionReverso = original.Revertir(
            numeroReverso,
            periodo.PeriodoContableId,
            fechaReverso,
            actorId,
            comando.Motivo,
            comando.GlosaReverso);
        if (creacionReverso.EsFallo)
        {
            return creacionReverso.Error;
        }

        var reverso = creacionReverso.Valor;
        await asientos.InsertarBorradorYDetalles(tx, reverso, ct).ConfigureAwait(false);

        return new SalidaComando<CorreccionAsientoDto>(
            reverso.AsientoId.ToString("D", CultureInfo.InvariantCulture),
            Proyectar(original.AsientoId, "REVERSO_CREADO", reverso));
    }

    private async Task<Resultado<SalidaComando<CorreccionAsientoDto>>> EjecutarAprobacionAsync(
        ITransaccionUnidadDeTrabajo tx,
        AprobarReversoAsientoComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        if (comando.AsientoId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Seleccione un asiento de reverso válido.");
        }

        var asiento = await asientos.ObtenerPorId(tx, comando.AsientoId, ct).ConfigureAwait(false);
        if (asiento is null)
        {
            return Error.Funcional("E-CON-NO-ENCONTRADO", "El asiento contable indicado no existe.");
        }

        if (asiento.RevierteAsientoId is { } originalId)
        {
            var original = await asientos.ObtenerPorId(tx, originalId, ct).ConfigureAwait(false);
            if (original is null)
            {
                return Error.Funcional(CodigosError.Con003, "El asiento original referenciado por el reverso no existe.");
            }

            var espejo = asiento.ValidarEspejoDe(original);
            if (espejo.EsFallo)
            {
                return espejo.Error;
            }
        }

        var exigeSegundaPersona = await asientos.InstitucionExigeAprobacionAsiento(tx, ct).ConfigureAwait(false);
        var aprobacion = asiento.Aprobar(actorId, exigeSegundaPersona, comando.JustificacionExcepcion);
        if (aprobacion.EsFallo)
        {
            return aprobacion.Error;
        }

        await asientos.Aprobar(tx, asiento.AsientoId, actorId, ct).ConfigureAwait(false);

        if (asiento.ExcepcionSinSegundaPersona && asiento.JustificacionExcepcion is { } justificacion)
        {
            await asientos.RegistrarExcepcionAprobacionEnBitacora(
                tx,
                asiento.AsientoId,
                actorId,
                asiento.Fecha,
                reloj.GetUtcNow(),
                justificacion,
                ct).ConfigureAwait(false);
        }

        return new SalidaComando<CorreccionAsientoDto>(
            asiento.AsientoId.ToString("D", CultureInfo.InvariantCulture),
            Proyectar(asiento.RevierteAsientoId ?? asiento.AsientoId, "REVERSO_APROBADO", asiento));
    }

    private static CorreccionAsientoDto Proyectar(Guid asientoOriginalId, string accion, AsientoContable asiento) =>
        new(
            asientoOriginalId,
            accion,
            asiento.AsientoId,
            asiento.Numero,
            asiento.PeriodoContableId,
            asiento.Fecha,
            asiento.TipoCodigo,
            asiento.Glosa,
            asiento.EstadoCodigo,
            asiento.RevierteAsientoId,
            asiento.MotivoReverso,
            asiento.Cuadra,
            asiento.TotalDebe.Centavos,
            asiento.TotalHaber.Centavos,
            asiento.ElaboradoPor,
            asiento.AprobadoPor,
            asiento.ExcepcionSinSegundaPersona,
            [
                .. asiento.Lineas.Select(static l => new LineaAsientoManualDto(
                    l.DetalleId,
                    l.CuentaContableId,
                    l.SocioId,
                    l.Debe.Centavos,
                    l.Haber.Centavos,
                    l.Referencia)),
            ]);

    private sealed class EstrategiaCorreccion(
        ServicioCorregirAsiento servicio,
        CorregirAsientoComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<CorreccionAsientoDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => "D8.CorregirAsiento";

        public string EntidadTabla => TablaAsiento;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarContadorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<CorreccionAsientoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarCorreccionAsync(transaccion, comando, actorId, ct);
    }

    private sealed class EstrategiaAprobacion(
        ServicioCorregirAsiento servicio,
        AprobarReversoAsientoComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<CorreccionAsientoDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => "D8.AprobarReversoAsiento";

        public string EntidadTabla => TablaAsiento;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarContadorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<CorreccionAsientoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarAprobacionAsync(transaccion, comando, actorId, ct);
    }
}
