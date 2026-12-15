using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Reportes;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Reportes;


namespace SICAFIN.Aplicacion.Reportes;

/// <summary>Comando idempotente para emitir un estado financiero NIIF/SEPS.</summary>
public sealed record EmitirEstadoFinancieroComando(
    Guid ComandoId,
    Guid PeriodoContableId,
    string TipoEstado,
    Guid? ArchivoId = null);

/// <summary>Comando idempotente para emitir el juego completo de los 5 estados financieros NIIF/SEPS.</summary>
public sealed record EmitirJuegoEstadosFinancierosComando(
    Guid ComandoId,
    Guid PeriodoContableId);

/// <summary>Comando idempotente para registrar los firmantes manuales de un estado financiero.</summary>
public sealed record FirmarEstadoFinancieroComando(
    Guid ComandoId,
    Guid ReporteEmitidoId,
    Guid RepresentanteDignatarioId,
    Guid? ContadorUsuarioId = null);

/// <summary>Comando idempotente para reemplazar un estado financiero firmado con la siguiente versión.</summary>
public sealed record ReemplazarEstadoFinancieroComando(
    Guid ComandoId,
    Guid EmisionAnteriorId,
    Guid? ArchivoId = null);

/// <summary>Renglón de cuenta incluido en un estado financiero emitido.</summary>
public sealed record LineaEstadoFinancieroDto(
    int Linea,
    Guid CuentaContableId,
    long ValorCentavos);

/// <summary>Proyección libre de dominio de un estado financiero emitido.</summary>
public sealed record EstadoFinancieroEmitidoDto(
    Guid ReporteEmitidoId,
    Guid PeriodoContableId,
    DateOnly FechaCorte,
    string TipoEstado,
    int Version,
    Guid? ReemplazaEmisionId,
    string Estado,
    bool AprobadoPorAsamblea,
    DateTimeOffset GeneradoUtc,
    Guid ElaboradoPor,
    Guid? FirmadoContador,
    Guid? FirmadoRepresentante,
    int CantidadLineas,
    IReadOnlyList<LineaEstadoFinancieroDto> Lineas);

/// <summary>Proyección del juego completo de 5 estados financieros NIIF/SEPS emitidos en un período cerrado.</summary>
public sealed record JuegoEstadosFinancierosDto(
    Guid PeriodoContableId,
    DateOnly FechaCorte,
    IReadOnlyList<EstadoFinancieroEmitidoDto> Estados);

/// <summary>
/// Caso de uso Emitir estados financieros:
/// emite los 5 estados financieros NIIF/SEPS sobre un período cerrado (excluyendo <c>BALANCE_SOCIAL</c> y
/// <c>APORTES</c>), registra los firmantes manuales distintos (contador y representante legal) dejando la
/// emisión <c>FIRMADO</c> e inmutable (sin aprobarla automáticamente), y permite reemplazos versionados.
/// </summary>
public sealed class ServicioEmitirEstadosFinancieros(
    EjecutorComandoIdempotente ejecutor,
    IReportesEIndicadoresRepositorio repositorio,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    TimeProvider reloj)
{
    /// <summary>Permiso funcional requerido para emitir estados financieros.</summary>
    public const string PermisoEmitirEstadosFinancieros = "d10.emitir_estados_financieros";

    private const string TablaReporte = "rep_reporte_emitido";
    private const string OperacionEmitir = "D10.EmitirEstadoFinanciero";
    private const string OperacionEmitirJuego = "D10.EmitirJuegoEstadosFinancieros";
    private const string OperacionFirmar = "D10.FirmarEstadoFinanciero";
    private const string OperacionReemplazar = "D10.ReemplazarEstadoFinanciero";

    /// <summary>Emite y valida un estado financiero NIIF/SEPS de un período cerrado.</summary>
    public Task<RespuestaAplicacion<EstadoFinancieroEmitidoDto>> EmitirEstado(
        EmitirEstadoFinancieroComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<EstadoFinancieroEmitidoDto>(fallo));
        }

        return ejecutor.EjecutarParaServicio(
            comando.ComandoId,
            OperacionEmitir,
            TablaReporte,
            (tx, token) => EmitirEstadoEnTxAsync(tx, comando, actorId, token),
            autorizar: (tx, token) => AutorizarAsync(tx, actorId, token),
            ct: ct);
    }

    /// <summary>Emite y valida el juego completo de los 5 estados financieros NIIF/SEPS en una sola transacción.</summary>
    public Task<RespuestaAplicacion<JuegoEstadosFinancierosDto>> EmitirJuegoCompleto(
        EmitirJuegoEstadosFinancierosComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<JuegoEstadosFinancierosDto>(fallo));
        }

        return ejecutor.EjecutarParaServicio(
            comando.ComandoId,
            OperacionEmitirJuego,
            TablaReporte,
            (tx, token) => EmitirJuegoEnTxAsync(tx, comando, actorId, token),
            autorizar: (tx, token) => AutorizarAsync(tx, actorId, token),
            ct: ct);
    }

    /// <summary>Registra las firmas manuales del contador y del representante legal (<c>VALIDADO -> FIRMADO</c>).</summary>
    public Task<RespuestaAplicacion<EstadoFinancieroEmitidoDto>> Firmar(
        FirmarEstadoFinancieroComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<EstadoFinancieroEmitidoDto>(fallo));
        }

        return ejecutor.EjecutarParaServicio(
            comando.ComandoId,
            OperacionFirmar,
            TablaReporte,
            (tx, token) => FirmarEnTxAsync(tx, comando, actorId, token),
            autorizar: (tx, token) => AutorizarAsync(tx, actorId, token),
            ct: ct);
    }

    /// <summary>Crea la versión siguiente que reemplaza a un estado financiero firmado (<c>E-REP-008</c>).</summary>
    public Task<RespuestaAplicacion<EstadoFinancieroEmitidoDto>> Reemplazar(
        ReemplazarEstadoFinancieroComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (ValidarSesionYComando(comando.ComandoId, out var actorId) is { } fallo)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<EstadoFinancieroEmitidoDto>(fallo));
        }

        return ejecutor.EjecutarParaServicio(
            comando.ComandoId,
            OperacionReemplazar,
            TablaReporte,
            (tx, token) => ReemplazarEnTxAsync(tx, comando, actorId, token),
            autorizar: (tx, token) => AutorizarAsync(tx, actorId, token),
            ct: ct);
    }

    private ErrorAplicacion? ValidarSesionYComando(Guid comandoId, out Guid actorId)
    {
        if (!sesion.Autenticada || sesion.UsuarioId is not { } id || id == Guid.Empty)
        {
            actorId = Guid.Empty;
            return ErrorAplicacion.Funcional(
                "E-SEG-SESION",
                "Debe iniciar sesión para emitir o firmar estados financieros.");
        }

        if (comandoId == Guid.Empty || comandoId.Version != 7)
        {
            actorId = Guid.Empty;
            return ErrorAplicacion.Funcional(
                "E-COM-COMANDO-ID",
                "El identificador del comando debe ser un UUID versión 7.");
        }

        actorId = id;
        return null;
    }

    private async Task<Resultado> AutorizarAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        if (sesion.EsSistema)
        {
            return Resultado.Exito();
        }

        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        return PoliticaAutorizacion
            .PermisoEfectivo(
                PermisoEmitirEstadosFinancieros,
                $"El usuario no cuenta con el permiso {PermisoEmitirEstadosFinancieros}.")
            .Evaluar(rolesYPermisos);
    }

    private async Task<Resultado<SalidaComando<EstadoFinancieroEmitidoDto>>> EmitirEstadoEnTxAsync(
        ITransaccionUnidadDeTrabajo tx,
        EmitirEstadoFinancieroComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        var auth = await AutorizarAsync(tx, actorId, ct).ConfigureAwait(false);
        if (auth.EsFallo)
        {
            return auth.Error;
        }

        var tipoRes = ReporteEmitido.ParsearTipoEstadoFinanciero(comando.TipoEstado);
        if (tipoRes.EsFallo)
        {
            return tipoRes.Error;
        }

        var periodo = await repositorio.ObtenerPeriodoPorId(tx, comando.PeriodoContableId, ct).ConfigureAwait(false);
        if (periodo is null)
        {
            return Error.Funcional("E-CON-008", "El período contable indicado no existe.");
        }

        if (string.Equals(periodo.Estado, "ABIERTO", StringComparison.OrdinalIgnoreCase))
        {
            return Error.Funcional(
                "E-REP-PERIODO-ABIERTO",
                "Solo se pueden emitir estados financieros sobre un período contable cerrado.");
        }

        var emisionRes = await ConstruirYPersistirEstadoAsync(
            tx,
            periodo,
            tipoRes.Valor,
            actorId,
            reemplazaEmisionId: null,
            version: 1,
            comando.ArchivoId,
            ct).ConfigureAwait(false);
        if (emisionRes.EsFallo)
        {
            return emisionRes.Error;
        }

        var dto = MapearDto(emisionRes.Valor);
        return new SalidaComando<EstadoFinancieroEmitidoDto>(dto.ReporteEmitidoId.ToString("D"), dto);
    }

    private async Task<Resultado<SalidaComando<JuegoEstadosFinancierosDto>>> EmitirJuegoEnTxAsync(
        ITransaccionUnidadDeTrabajo tx,
        EmitirJuegoEstadosFinancierosComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        var auth = await AutorizarAsync(tx, actorId, ct).ConfigureAwait(false);
        if (auth.EsFallo)
        {
            return auth.Error;
        }

        var periodo = await repositorio.ObtenerPeriodoPorId(tx, comando.PeriodoContableId, ct).ConfigureAwait(false);
        if (periodo is null)
        {
            return Error.Funcional("E-CON-008", "El período contable indicado no existe.");
        }

        if (string.Equals(periodo.Estado, "ABIERTO", StringComparison.OrdinalIgnoreCase))
        {
            return Error.Funcional(
                "E-REP-PERIODO-ABIERTO",
                "Solo se pueden emitir estados financieros sobre un período contable cerrado.");
        }

        var emitidos = new List<EstadoFinancieroEmitidoDto>(ReporteEmitido.EstadosFinancierosObligatorios.Count);
        foreach (var tipoEstado in ReporteEmitido.EstadosFinancierosObligatorios)
        {
            var emisionRes = await ConstruirYPersistirEstadoAsync(
                tx,
                periodo,
                tipoEstado,
                actorId,
                reemplazaEmisionId: null,
                version: 1,
                archivoId: null,
                ct).ConfigureAwait(false);
            if (emisionRes.EsFallo)
            {
                return emisionRes.Error;
            }

            emitidos.Add(MapearDto(emisionRes.Valor));
        }

        var dto = new JuegoEstadosFinancierosDto(periodo.PeriodoContableId, periodo.FechaCorte, emitidos);
        return new SalidaComando<JuegoEstadosFinancierosDto>(emitidos[0].ReporteEmitidoId.ToString("D"), dto);
    }

    private async Task<Resultado<SalidaComando<EstadoFinancieroEmitidoDto>>> FirmarEnTxAsync(
        ITransaccionUnidadDeTrabajo tx,
        FirmarEstadoFinancieroComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        var auth = await AutorizarAsync(tx, actorId, ct).ConfigureAwait(false);
        if (auth.EsFallo)
        {
            return auth.Error;
        }

        var reporte = await repositorio.ObtenerReporteEmitidoPorId(tx, comando.ReporteEmitidoId, ct).ConfigureAwait(false);
        if (reporte is null)
        {
            return Error.Funcional("E-REP-NO-ENCONTRADO", "La emisión de estado financiero indicada no existe.");
        }

        var contadorUsuarioId = comando.ContadorUsuarioId ?? actorId;
        var personaContador = await repositorio.ObtenerPersonaIdDeUsuario(tx, contadorUsuarioId, ct).ConfigureAwait(false);
        if (personaContador is not { } personaContadorId)
        {
            return Error.Funcional("E-REP-FIRMANTES", "El contador firmante indicado no existe en el registro de usuarios.");
        }

        var personaRepresentante = await repositorio.ObtenerPersonaIdDeDignatario(tx, comando.RepresentanteDignatarioId, ct).ConfigureAwait(false);
        if (personaRepresentante is not { } personaRepresentanteId)
        {
            return Error.Funcional("E-REP-FIRMANTES", "El representante legal firmante indicado no existe o no mantiene el cargo vigente de Representante Legal.");
        }

        var firmaRes = reporte.Firmar(
            contadorUsuarioId,
            personaContadorId,
            comando.RepresentanteDignatarioId,
            personaRepresentanteId);
        if (firmaRes.EsFallo)
        {
            return firmaRes.Error;
        }

        if (!(sesion.EsSistema && comando.ContadorUsuarioId is null))
        {
            var rolesContador = await sesiones.ObtenerRolesYPermisos(tx, contadorUsuarioId, ct).ConfigureAwait(false);
            var contadorHabilitado = !rolesContador.Roles.Contains("AUDITOR", StringComparer.Ordinal)
                && (rolesContador.Roles.Contains("CONTADOR", StringComparer.Ordinal)
                    || rolesContador.Roles.Contains(SICAFIN.Dominio.ControlAcceso.PermisosSistema.RolOperadorIntegral, StringComparer.Ordinal)
                    || PoliticaAutorizacion.PermisoEfectivo(PermisoEmitirEstadosFinancieros, "Firmante contable").Evaluar(rolesContador).EsExito);
            if (!contadorHabilitado)
            {
                return Error.Funcional("E-REP-FIRMANTES", "El contador firmante indicado no posee rol ni permiso contable vigente.");
            }
        }

        await repositorio.ActualizarFirmaReporteEmitido(
            tx,
            reporte.ReporteEmitidoId,
            contadorUsuarioId,
            comando.RepresentanteDignatarioId,
            ct).ConfigureAwait(false);

        var dto = MapearDto(reporte);
        return new SalidaComando<EstadoFinancieroEmitidoDto>(dto.ReporteEmitidoId.ToString("D"), dto);
    }

    private async Task<Resultado<SalidaComando<EstadoFinancieroEmitidoDto>>> ReemplazarEnTxAsync(
        ITransaccionUnidadDeTrabajo tx,
        ReemplazarEstadoFinancieroComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        var auth = await AutorizarAsync(tx, actorId, ct).ConfigureAwait(false);
        if (auth.EsFallo)
        {
            return auth.Error;
        }

        var anterior = await repositorio.ObtenerReporteEmitidoPorId(tx, comando.EmisionAnteriorId, ct).ConfigureAwait(false);
        if (anterior is null)
        {
            return Error.Funcional("E-REP-NO-ENCONTRADO", "La emisión anterior indicada no existe.");
        }

        if (anterior.Tipo != TipoReporteEmitido.EstadoFinanciero || anterior.TipoEstado is not { } tipoEstado)
        {
            return Error.Funcional("E-REP-008", "La emisión seleccionada no corresponde a un estado financiero.");
        }

        var reemplazable = anterior.VerificarReemplazable();
        if (reemplazable.EsFallo)
        {
            return reemplazable.Error;
        }

        var periodo = await repositorio.ObtenerPeriodoPorId(tx, anterior.PeriodoContableId, ct).ConfigureAwait(false);
        if (periodo is null)
        {
            return Error.Funcional("E-CON-008", "El período contable de la emisión anterior no existe.");
        }

        var nuevaRes = await ConstruirYPersistirEstadoAsync(
            tx,
            periodo,
            tipoEstado,
            actorId,
            reemplazaEmisionId: anterior.ReporteEmitidoId,
            version: checked(anterior.Version + 1),
            comando.ArchivoId,
            ct).ConfigureAwait(false);
        if (nuevaRes.EsFallo)
        {
            return nuevaRes.Error;
        }

        var dto = MapearDto(nuevaRes.Valor);
        return new SalidaComando<EstadoFinancieroEmitidoDto>(dto.ReporteEmitidoId.ToString("D"), dto);
    }

    private async Task<Resultado<ReporteEmitido>> ConstruirYPersistirEstadoAsync(
        ITransaccionUnidadDeTrabajo tx,
        PeriodoContableInfo periodo,
        TipoEstadoFinanciero tipoEstado,
        Guid actorId,
        Guid? reemplazaEmisionId,
        int version,
        Guid? archivoId,
        CancellationToken ct)
    {
        var cuentasRes = await ObtenerRenglonesParaEstadoAsync(tx, periodo.PeriodoContableId, tipoEstado, ct)
            .ConfigureAwait(false);
        if (cuentasRes.EsFallo)
        {
            return cuentasRes.Error;
        }

        var cuentasConValor = cuentasRes.Valor;

        var reporteRes = ReporteEmitido.CrearEstadoFinanciero(
            tipoEstado,
            periodo.PeriodoContableId,
            periodo.FechaCorte,
            actorId,
            reloj.GetUtcNow(),
            cuentasConValor.Count,
            reemplazaEmisionId,
            version,
            obligacionId: null,
            archivoId: archivoId);
        if (reporteRes.EsFallo)
        {
            return reporteRes.Error;
        }

        var reporte = reporteRes.Valor;
        await repositorio.InsertarReporteEmitido(tx, reporte, ct).ConfigureAwait(false);

        var numLinea = 1;
        foreach (var (cuentaId, valorCentavos) in cuentasConValor)
        {
            var lineaRes = LineaReporteEmitido.CrearCuenta(reporte.ReporteEmitidoId, numLinea++, cuentaId, valorCentavos);
            if (lineaRes.EsFallo)
            {
                return lineaRes.Error;
            }

            var addRes = reporte.AgregarRenglon(lineaRes.Valor);
            if (addRes.EsFallo)
            {
                return addRes.Error;
            }

            await repositorio.InsertarLineaReporteEmitido(tx, lineaRes.Valor, ct).ConfigureAwait(false);
        }

        var valRes = reporte.Validar();
        if (valRes.EsFallo)
        {
            return valRes.Error;
        }

        await repositorio.ActualizarEstadoValidado(tx, reporte.ReporteEmitidoId, ct).ConfigureAwait(false);
        return reporte;
    }

    private async Task<Resultado<IReadOnlyList<(Guid CuentaContableId, long ValorCentavos)>>> ObtenerRenglonesParaEstadoAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid periodoContableId,
        TipoEstadoFinanciero tipoEstado,
        CancellationToken ct)
    {
        if (tipoEstado == TipoEstadoFinanciero.FlujoEfectivo)
        {
            var flujo = await repositorio.ObtenerFlujoEfectivoPeriodo(tx, periodoContableId, ct).ConfigureAwait(false);
            return Resultado<IReadOnlyList<(Guid CuentaContableId, long ValorCentavos)>>.Exito(
                [.. flujo.Select(static f => (f.CuentaContableId, f.VariacionCentavos))]);
        }

        var saldos = await repositorio.ObtenerSaldosCierrePeriodo(tx, periodoContableId, ct).ConfigureAwait(false);
        if (tipoEstado == TipoEstadoFinanciero.SituacionFinanciera)
        {
            var cuadre = ValidarEcuacionSituacionFinanciera(saldos, out var resultadoEjercicio);
            if (cuadre.EsFallo)
            {
                return cuadre.Error;
            }

            var renglonesBalance = saldos
                .Where(static s => s.Grupo is "1" or "2" or "3")
                .Select(static s => (s.CuentaContableId, s.SaldoCentavos))
                .ToList();

            if (resultadoEjercicio != 0 && !saldos.Any(static s => string.Equals(s.Codigo, "3603", StringComparison.Ordinal)))
            {
                var cuentaResultadoId = await repositorio.ObtenerCuentaResultadoEjercicioId(tx, ct).ConfigureAwait(false);
                if (cuentaResultadoId is { } idResultado)
                {
                    renglonesBalance.Add((idResultado, resultadoEjercicio));
                }
            }

            return Resultado<IReadOnlyList<(Guid CuentaContableId, long ValorCentavos)>>.Exito(renglonesBalance);
        }

        IEnumerable<SaldoCuentaCierreInfo> filtrados = tipoEstado switch
        {
            TipoEstadoFinanciero.Resultados => saldos.Where(static s => s.Grupo is "4" or "5"),
            TipoEstadoFinanciero.CambiosPatrimonio => saldos.Where(static s => s.Grupo is "3"),
            TipoEstadoFinanciero.Notas => saldos,
            _ => [],
        };

        return Resultado<IReadOnlyList<(Guid CuentaContableId, long ValorCentavos)>>.Exito(
            [.. filtrados.Select(static s => (s.CuentaContableId, s.SaldoCentavos))]);
    }

    private static Resultado ValidarEcuacionSituacionFinanciera(
        IReadOnlyList<SaldoCuentaCierreInfo> saldos,
        out long resultado)
    {
        long activo = 0L;
        long pasivo = 0L;
        long patrimonio = 0L;
        long ingresos = 0L;
        long gastos = 0L;

        foreach (var s in saldos)
        {
            if (!s.Movimiento)
            {
                continue;
            }

            var esDeudora = string.Equals(s.Naturaleza, "D", StringComparison.Ordinal);
            switch (s.Grupo)
            {
                case "1":
                    activo = checked(activo + (esDeudora ? s.SaldoCentavos : -s.SaldoCentavos));
                    break;
                case "2":
                    pasivo = checked(pasivo + (esDeudora ? -s.SaldoCentavos : s.SaldoCentavos));
                    break;
                case "3":
                    patrimonio = checked(patrimonio + (esDeudora ? -s.SaldoCentavos : s.SaldoCentavos));
                    break;
                case "4":
                    gastos = checked(gastos + (esDeudora ? s.SaldoCentavos : -s.SaldoCentavos));
                    break;
                case "5":
                    ingresos = checked(ingresos + (esDeudora ? -s.SaldoCentavos : s.SaldoCentavos));
                    break;
            }
        }

        resultado = checked(ingresos - gastos);
        return ValidadorCuadreContable.ValidarEcuacionBalance(activo, pasivo, patrimonio, resultado);
    }

    private static EstadoFinancieroEmitidoDto MapearDto(ReporteEmitido r) =>
        new(
            r.ReporteEmitidoId,
            r.PeriodoContableId,
            r.FechaCorte,
            r.TipoEstadoComoTexto() ?? string.Empty,
            r.Version,
            r.ReemplazaEmisionId,
            r.EstadoComoTexto(),
            AprobadoPorAsamblea: false, // La aprobación ocurre únicamente mediante resolución de asamblea en el cierre anual.
            r.GeneradoUtc,
            r.ElaboradoPor,
            r.FirmadoContador,
            r.FirmadoRepresentante,
            r.Lineas.Count,
            [
                .. r.Lineas
                    .Where(static l => l.CuentaContableId is not null)
                    .Select(static l => new LineaEstadoFinancieroDto(l.Linea, l.CuentaContableId!.Value, l.ValorCentavos)),
            ]);
}
