using System.Globalization;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.CajaOperativa;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Contabilidad;


namespace SICAFIN.Aplicacion.Contabilidad;

/// <summary>Partida de entrada para registrar un asiento contable manual.</summary>
public sealed record LineaAsientoManualEntrada(
    Guid CuentaContableId,
    long DebeCentavos,
    long HaberCentavos,
    Guid? SocioId = null,
    string? Referencia = null);

/// <summary>Comando idempotente para crear un borrador de asiento contable manual (<c>SCRUM-53</c>).</summary>
public sealed record RegistrarAsientoManualComando(
    Guid ComandoId,
    DateOnly Fecha,
    string Tipo,
    string Glosa,
    IReadOnlyList<LineaAsientoManualEntrada> Lineas,
    Guid? PeriodoContableId = null,
    string? DocumentoSoporte = null);

/// <summary>Comando idempotente para aprobar un asiento contable manual y, opcionalmente, regularizar un arqueo (<c>SCRUM-53</c>).</summary>
public sealed record AprobarAsientoManualComando(
    Guid ComandoId,
    Guid AsientoId,
    Guid? ArqueoId = null,
    string? JustificacionExcepcion = null);

/// <summary>Comando idempotente para rechazar la aprobación de un asiento manual dejándolo en borrador (<c>SCRUM-53/CA-3</c>).</summary>
public sealed record RechazarAsientoManualComando(
    Guid ComandoId,
    Guid AsientoId,
    string Motivo);

/// <summary>Proyección de una partida registrada en un asiento manual.</summary>
public sealed record LineaAsientoManualDto(
    Guid DetalleId,
    Guid CuentaContableId,
    Guid? SocioId,
    long DebeCentavos,
    long HaberCentavos,
    string? Referencia);

/// <summary>Proyección devuelta y persistida para idempotencia del flujo de asientos manuales (<c>SCRUM-53</c>).</summary>
public sealed record AsientoManualDto(
    Guid AsientoId,
    string Numero,
    Guid PeriodoContableId,
    DateOnly Fecha,
    string Tipo,
    string Glosa,
    string Estado,
    bool Cuadra,
    long TotalDebeCentavos,
    long TotalHaberCentavos,
    Guid ElaboradoPor,
    Guid? AprobadoPor,
    bool ExcepcionSinSegundaPersona,
    Guid? ArqueoId,
    IReadOnlyList<LineaAsientoManualDto> Lineas);

/// <summary>
/// Caso de uso <c>CU-D8.1 Registrar asiento manual</c> (<c>SCRUM-53</c>): elabora borradores manuales
/// en cuentas de movimiento sobre un periodo abierto, aprueba con segregación de funciones o excepción
/// <c>R-05</c>, permite rechazar devolviendo a borrador y vincula arqueos con diferencia.
/// </summary>
public sealed class ServicioRegistrarAsientoManual(
    EjecutorComandoIdempotente ejecutor,
    IAsientoManualRepositorio asientos,
    IArqueoCajaRepositorio arqueos,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    TimeProvider reloj)
{
    /// <summary>Permiso requerido para registrar, aprobar o rechazar asientos manuales.</summary>
    public const string PermisoRegistrarAsientoManual = "d8.registrar_asiento_manual";

    private const string RolContador = "CONTADOR";
    private const string TablaAsiento = "con_asiento_contable";

    /// <summary>Crea un asiento manual en estado <c>BORRADOR</c> con sus líneas de debe y haber.</summary>
    public Task<RespuestaAplicacion<AsientoManualDto>> RegistrarAsiento(
        RegistrarAsientoManualComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!TryObtenerActorAutenticado(out var actorId))
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<AsientoManualDto>(
                "E-SEG-SESION",
                "Debe iniciar sesión para registrar un asiento manual."));
        }

        return ejecutor.EjecutarParaServicio(new EstrategiaRegistro(this, comando, actorId), ct);
    }

    /// <summary>Aprueba un asiento manual en borrador aplicando control <c>R-05</c> y vinculación opcional a arqueo.</summary>
    public Task<RespuestaAplicacion<AsientoManualDto>> AprobarAsiento(
        AprobarAsientoManualComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!TryObtenerActorAutenticado(out var actorId))
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<AsientoManualDto>(
                "E-SEG-SESION",
                "Debe iniciar sesión para aprobar un asiento manual."));
        }

        return ejecutor.EjecutarParaServicio(new EstrategiaAprobacion(this, comando, actorId), ct);
    }

    /// <summary>Rechaza la aprobación de un asiento manual dejándolo en borrador para su corrección (<c>CU-D8.2</c>).</summary>
    public Task<RespuestaAplicacion<AsientoManualDto>> RechazarAsiento(
        RechazarAsientoManualComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!TryObtenerActorAutenticado(out var actorId))
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<AsientoManualDto>(
                "E-SEG-SESION",
                "Debe iniciar sesión para rechazar un asiento manual."));
        }

        return ejecutor.EjecutarParaServicio(new EstrategiaRechazo(this, comando, actorId), ct);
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
            !rolesYPermisos.Permisos.Contains(PermisoRegistrarAsientoManual, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO",
                "Se requieren el rol Contador y el permiso para registrar asientos manuales.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<AsientoManualDto>>> EjecutarRegistroAsync(
        ITransaccionUnidadDeTrabajo tx,
        RegistrarAsientoManualComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        var tipoResultado = AsientoContable.ParsearTipo(comando.Tipo);
        if (tipoResultado.EsFallo)
        {
            return tipoResultado.Error;
        }

        if (tipoResultado.Valor == TipoAsiento.Reverso)
        {
            return Error.Funcional(
                CodigosError.Con003,
                "Los asientos de reverso se generan mediante el flujo de reverso de asiento aprobado.");
        }

        if (comando.Lineas is null || comando.Lineas.Count == 0)
        {
            return Error.Funcional(
                CodigosError.Con005,
                "El asiento manual debe incluir partidas de debe y haber.");
        }

        var documentoSoporte = string.IsNullOrWhiteSpace(comando.DocumentoSoporte)
            ? null
            : comando.DocumentoSoporte.Trim();
        var tieneReferenciaEnLineas = comando.Lineas.Any(static l => !string.IsNullOrWhiteSpace(l.Referencia));
        if (documentoSoporte is null && !tieneReferenciaEnLineas)
        {
            return Error.Funcional(
                "E-CON-SOPORTE-REQUERIDO",
                "El asiento manual requiere un documento soporte en cabecera o referencia documental en sus partidas.");
        }

        var periodo = comando.PeriodoContableId is { } periodoId && periodoId != Guid.Empty
            ? await asientos.ObtenerPeriodoPorId(tx, periodoId, ct).ConfigureAwait(false)
            : await asientos.ObtenerPeriodoPorFecha(tx, comando.Fecha, ct).ConfigureAwait(false);
        if (periodo is null)
        {
            return Error.Funcional(
                CodigosError.Con008,
                "No existe un periodo contable configurado para la fecha del asiento.");
        }

        var validacionPeriodo = AsientoContable.ValidarFechaEnPeriodo(
            comando.Fecha,
            periodo.Anio,
            periodo.Mes,
            periodo.Abierto);
        if (validacionPeriodo.EsFallo)
        {
            return validacionPeriodo.Error;
        }

        var cuentasIds = comando.Lineas
            .Select(static l => l.CuentaContableId)
            .Distinct()
            .ToArray();
        var cuentas = await asientos.ObtenerCuentasPorIds(tx, cuentasIds, ct).ConfigureAwait(false);

        foreach (var linea in comando.Lineas)
        {
            if (linea.CuentaContableId == Guid.Empty || !cuentas.TryGetValue(linea.CuentaContableId, out var cuenta))
            {
                return Error.Funcional(
                    CodigosError.PersistenciaReferencia,
                    "Una o más cuentas contables seleccionadas no existen.");
            }

            var validacionCuenta = AsientoContable.ValidarCuentaImputable(
                cuenta.Movimiento,
                comando.Fecha,
                cuenta.VigenteDesde,
                cuenta.VigenteHasta);
            if (validacionCuenta.EsFallo)
            {
                return validacionCuenta.Error;
            }
        }

        var numero = await asientos.GenerarSiguienteNumeroAsiento(tx, comando.Fecha, ct).ConfigureAwait(false);
        var creacion = AsientoContable.CrearBorrador(
            numero,
            periodo.PeriodoContableId,
            comando.Fecha,
            tipoResultado.Valor,
            OrigenAsiento.Manual,
            comando.Glosa,
            actorId);
        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        var asiento = creacion.Valor;
        foreach (var linea in comando.Lineas)
        {
            var tieneDebe = linea.DebeCentavos > 0;
            var tieneHaber = linea.HaberCentavos > 0;
            if (tieneDebe == tieneHaber || linea.DebeCentavos < 0 || linea.HaberCentavos < 0)
            {
                return Error.Funcional(
                    CodigosError.PersistenciaValidacion,
                    "Cada partida debe registrar un monto positivo exclusivamente en el debe o en el haber.");
            }

            var referenciaLinea = string.IsNullOrWhiteSpace(linea.Referencia)
                ? documentoSoporte
                : linea.Referencia.Trim();
            var agregada = tieneDebe
                ? asiento.Debitar(linea.CuentaContableId, Dinero.DeCentavos(linea.DebeCentavos), linea.SocioId, referenciaLinea)
                : asiento.Acreditar(linea.CuentaContableId, Dinero.DeCentavos(linea.HaberCentavos), linea.SocioId, referenciaLinea);
            if (agregada.EsFallo)
            {
                return agregada.Error;
            }
        }

        await asientos.InsertarBorradorYDetalles(tx, asiento, ct).ConfigureAwait(false);
        return new SalidaComando<AsientoManualDto>(
            asiento.AsientoId.ToString("D", CultureInfo.InvariantCulture),
            Proyectar(asiento, arqueoId: null));
    }

    private async Task<Resultado<SalidaComando<AsientoManualDto>>> EjecutarAprobacionAsync(
        ITransaccionUnidadDeTrabajo tx,
        AprobarAsientoManualComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        if (comando.AsientoId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Seleccione un asiento contable válido.");
        }

        var asiento = await asientos.ObtenerPorId(tx, comando.AsientoId, ct).ConfigureAwait(false);
        if (asiento is null)
        {
            return Error.Funcional("E-CON-NO-ENCONTRADO", "El asiento contable indicado no existe.");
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

        Guid? arqueoVinculadoId = null;
        if (comando.ArqueoId is { } arqueoId && arqueoId != Guid.Empty)
        {
            var arqueo = await arqueos.ObtenerPorId(tx, arqueoId, ct).ConfigureAwait(false);
            if (arqueo is null)
            {
                return Error.Funcional("E-TES-ARQUEO-NO-ENCONTRADO", "El arqueo de caja indicado no existe.");
            }

            var regularizacion = arqueo.Regularizar(asiento);
            if (regularizacion.EsFallo)
            {
                return regularizacion.Error;
            }

            await arqueos.VincularAsiento(tx, arqueo.ArqueoId, asiento.AsientoId, ct).ConfigureAwait(false);
            arqueoVinculadoId = arqueo.ArqueoId;
        }

        return new SalidaComando<AsientoManualDto>(
            asiento.AsientoId.ToString("D", CultureInfo.InvariantCulture),
            Proyectar(asiento, arqueoVinculadoId));
    }

    private async Task<Resultado<SalidaComando<AsientoManualDto>>> EjecutarRechazoAsync(
        ITransaccionUnidadDeTrabajo tx,
        RechazarAsientoManualComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        if (comando.AsientoId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Seleccione un asiento contable válido.");
        }

        var asiento = await asientos.ObtenerPorId(tx, comando.AsientoId, ct).ConfigureAwait(false);
        if (asiento is null)
        {
            return Error.Funcional("E-CON-NO-ENCONTRADO", "El asiento contable indicado no existe.");
        }

        var rechazo = asiento.Rechazar(actorId, comando.Motivo);
        if (rechazo.EsFallo)
        {
            return rechazo.Error;
        }

        await asientos.RegistrarRechazoEnBitacora(
            tx,
            asiento.AsientoId,
            actorId,
            reloj.GetUtcNow(),
            comando.Motivo.Trim(),
            ct).ConfigureAwait(false);

        return new SalidaComando<AsientoManualDto>(
            asiento.AsientoId.ToString("D", CultureInfo.InvariantCulture),
            Proyectar(asiento, arqueoId: null));
    }

    private static AsientoManualDto Proyectar(AsientoContable asiento, Guid? arqueoId) =>
        new(
            asiento.AsientoId,
            asiento.Numero,
            asiento.PeriodoContableId,
            asiento.Fecha,
            asiento.TipoCodigo,
            asiento.Glosa,
            asiento.EstadoCodigo,
            asiento.Cuadra,
            asiento.TotalDebe.Centavos,
            asiento.TotalHaber.Centavos,
            asiento.ElaboradoPor,
            asiento.AprobadoPor,
            asiento.ExcepcionSinSegundaPersona,
            arqueoId,
            [
                .. asiento.Lineas.Select(static l => new LineaAsientoManualDto(
                    l.DetalleId,
                    l.CuentaContableId,
                    l.SocioId,
                    l.Debe.Centavos,
                    l.Haber.Centavos,
                    l.Referencia)),
            ]);

    private sealed class EstrategiaRegistro(
        ServicioRegistrarAsientoManual servicio,
        RegistrarAsientoManualComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<AsientoManualDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => "D8.RegistrarAsientoManual";

        public string EntidadTabla => TablaAsiento;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarContadorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<AsientoManualDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarRegistroAsync(transaccion, comando, actorId, ct);
    }

    private sealed class EstrategiaAprobacion(
        ServicioRegistrarAsientoManual servicio,
        AprobarAsientoManualComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<AsientoManualDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => "D8.AprobarAsientoManual";

        public string EntidadTabla => TablaAsiento;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarContadorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<AsientoManualDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarAprobacionAsync(transaccion, comando, actorId, ct);
    }

    private sealed class EstrategiaRechazo(
        ServicioRegistrarAsientoManual servicio,
        RechazarAsientoManualComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<AsientoManualDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => "D8.RechazarAsientoManual";

        public string EntidadTabla => TablaAsiento;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarContadorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<AsientoManualDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarRechazoAsync(transaccion, comando, actorId, ct);
    }
}
