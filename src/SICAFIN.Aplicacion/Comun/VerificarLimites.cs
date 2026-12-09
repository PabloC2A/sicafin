using System.Data;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.RegulacionYLimites;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Regulacion;


namespace SICAFIN.Aplicacion.Comun;

/// <summary>Solicitud de evaluación de límites prudenciales vigentes (<c>SD-C3</c>, <c>SCRUM-85</c>).</summary>
public sealed record VerificarLimitesPrudencialesComando(
    Dinero? ActivosProyectados = null,
    Dinero? AhorroSocioProyectado = null,
    Dinero? DepositosTotales = null,
    Dinero? CreditoSocioProyectado = null,
    Dinero? ActivosTotales = null,
    Dinero? ActivosFijosProyectados = null,
    bool VerificarOficinaUnica = false,
    int OficinasAdicionales = 0,
    int? SociosConSaldoActuales = null,
    Dinero? TotalDepositosActuales = null);

/// <summary>Solicitud de verificación del tope RESU sobre una cuenta de ahorro (<c>SD-C3</c>, <c>SCRUM-85</c>).</summary>
public sealed record VerificarTopeResuComando(
    Guid CuentaAhorroId,
    Dinero MontoCreditoOperacion,
    string? DescripcionOperacion = null,
    Guid? ComandoId = null);

/// <summary>
/// Resultado de evaluar el tope RESU dentro de una transacción <c>BEGIN IMMEDIATE</c> activa
/// sin cerrarla, para composición con comandos financieros (<c>SD-C3</c>, <c>SCRUM-85</c>).
/// </summary>
public sealed record EvaluacionTopeResuEnTransaccion(
    EvaluacionLimite Evaluacion,
    Guid SocioId,
    DateOnly FechaOperativa);

/// <summary>Resultado confirmado de la verificación de tope RESU y su alerta secuencial en caso de rechazo.</summary>
public sealed record ResultadoVerificacionTopeResu(
    bool Permitida,
    EvaluacionLimite Evaluacion,
    Guid? AlertaLavadoId = null);

/// <summary>
/// Secuencia común <c>SD-C3 Verificar límites normativos</c> (<c>SCRUM-85</c>): consulta parámetros
/// vigentes desde <c>reg_parametro_normativo</c> dentro de <c>BEGIN IMMEDIATE</c>, delega la
/// decisión al dominio (<see cref="ValidadorLimites"/>) y registra secuencialmente las alertas PLA
/// tras un rechazo por tope RESU. Expone operaciones componibles sobre una transacción activa
/// (<c>*EnTransaccion</c>) y flujo autónomo retrocompatible.
/// </summary>
public sealed class VerificarLimites(
    IUnidadDeTrabajo unidadDeTrabajo,
    IParametrosVigentes parametrosVigentes,
    ILimitesNormativosRepositorio repositorio,
    ITraductorErrores traductorErrores)
{
    private const string CodigoPctActivoFijo = "PCT_ACT_FIJO";
    private const string CodigoUnidadPorcentajeCentesimas = "PORCENTAJE_CENTESIMAS";
    private const string CodigoUnidadMillonesimas = "MILLONESIMAS";
    private const string CodigoErrorUnidadParametro = "E-REG-UNIDAD-PARAMETRO";
    private const string CodigoErrorCuentaNoEncontrada = "E-AHO-CUENTA-NO-ENCONTRADA";
    private const string CodigoErrorOficialNoVigente = "E-PLA-OFICIAL-NO-VIGENTE";
    private const string CodigoErrorSenalNoConfigurada = "E-PLA-SENAL-NO-CONFIGURADA";
    private const string CodigoErrorComandoId = "E-COM-COMANDO-ID";
    private const string CodigoErrorIdempotenciaConflicto = "E-COM-IDEMPOTENCIA-CONFLICTO";
    private const string OperacionRechazoTopeResu = "Comun.RechazoTopeResu";
    private const string TablaAlertaLavado = "pla_alerta_lavado";
    private const int MaximoCaracteresMotivo = 2000;

    /// <summary>
    /// Evalúa los límites prudenciales aplicables dentro de una transacción <c>BEGIN IMMEDIATE</c>
    /// abierta por el llamador, sin confirmar ni revertir la transacción.
    /// </summary>
    public async Task<Resultado<ResultadoEvaluacionLimites>> VerificarLimitesPrudencialesEnTransaccion(
        ITransaccionUnidadDeTrabajo tx,
        VerificarLimitesPrudencialesComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(comando);

        if (comando.OficinasAdicionales < 0)
        {
            return Error.Funcional(
                ValidadorLimites.CodigoErrorContextoInvalido,
                "La cantidad de oficinas adicionales no puede ser negativa.");
        }

        try
        {
            return await EvaluarPrudencialesInterno(tx, comando, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    /// <summary>
    /// Evalúa el límite <c>PCT_AHO_SOCIO</c> y el régimen de arranque <c>LIM5_*</c> (<c>DEC-72</c>)
    /// dentro de la transacción <c>BEGIN IMMEDIATE</c> activa para un depósito de ahorro (<c>SCRUM-46</c>).
    /// </summary>
    public async Task<Resultado<EvaluacionDepositoLimite>> VerificarDepositoEnTransaccion(
        ITransaccionUnidadDeTrabajo tx,
        Dinero saldoSocioActual,
        Dinero montoDeposito,
        Dinero totalDepositosActuales,
        int sociosConSaldoActuales,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        try
        {
            var fecha = await ObtenerFechaOperativa(tx, ct).ConfigureAwait(false);
            if (fecha.EsFallo)
            {
                return fecha.Error;
            }

            var pctAhorro = await parametrosVigentes.PctMaxAhorroSocio(fecha.Valor, ct).ConfigureAwait(false);
            if (pctAhorro.EsFallo)
            {
                return pctAhorro.Error;
            }

            var regimenArranque = await parametrosVigentes.Lim5RegimenArranque(fecha.Valor, ct).ConfigureAwait(false);
            if (regimenArranque.EsFallo)
            {
                return regimenArranque.Error;
            }

            var minSocios = await parametrosVigentes.Lim5MinSociosConSaldo(fecha.Valor, ct).ConfigureAwait(false);
            if (minSocios.EsFallo)
            {
                return minSocios.Error;
            }

            var minTotal = await parametrosVigentes.Lim5MinTotalDepositos(fecha.Valor, ct).ConfigureAwait(false);
            if (minTotal.EsFallo)
            {
                return minTotal.Error;
            }

            var parametros = new ParametrosLimitesNormativos(
                PctAhorroSocio: pctAhorro.Valor,
                Lim5RegimenArranque: regimenArranque.Valor,
                Lim5MinSociosConSaldo: minSocios.Valor,
                Lim5MinTotalDepositos: minTotal.Valor);

            return ValidadorLimites.VerificarDeposito(
                saldoSocioActual,
                montoDeposito,
                totalDepositosActuales,
                sociosConSaldoActuales,
                parametros);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    /// <summary>
    /// Evalúa los límites prudenciales aplicables a <paramref name="comando"/> dentro de una
    /// transacción <c>BEGIN IMMEDIATE</c> propia y la revierte sin confirmar escrituras.
    /// </summary>
    public async Task<Resultado<ResultadoEvaluacionLimites>> VerificarLimitesPrudenciales(
        VerificarLimitesPrudencialesComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (comando.OficinasAdicionales < 0)
        {
            return Error.Funcional(
                ValidadorLimites.CodigoErrorContextoInvalido,
                "La cantidad de oficinas adicionales no puede ser negativa.");
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var evaluacion = await VerificarLimitesPrudencialesEnTransaccion(tx, comando, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);
            return evaluacion;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    /// <summary>
    /// Evalúa el tope RESU dentro de la transacción <c>BEGIN IMMEDIATE</c> abierta por el llamador,
    /// devolviendo la evaluación, el socio y la fecha operativa sin cerrar ni revertir <paramref name="tx"/>.
    /// </summary>
    public async Task<Resultado<EvaluacionTopeResuEnTransaccion>> EvaluarTopeResuEnTransaccion(
        ITransaccionUnidadDeTrabajo tx,
        VerificarTopeResuComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(comando);

        if (comando.CuentaAhorroId == Guid.Empty)
        {
            return Error.Funcional(
                CodigoErrorCuentaNoEncontrada,
                "El identificador de la cuenta de ahorro es obligatorio.");
        }

        try
        {
            return await EvaluarTopeResuInterno(tx, comando, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    /// <summary>
    /// Registra de forma secuencial la alerta PLA <c>PENDIENTE</c> tras un rechazo por tope RESU
    /// luego de que el llamador revirtió su transacción financiera. Si <paramref name="comandoId"/>
    /// es informado, verifica y confirma idempotencia en <c>aud_comando_procesado</c> dentro de la
    /// misma segunda transacción (<c>NUCLEO_FINANCIERO.md</c> §4).
    /// </summary>
    public Task<Resultado<Guid>> RegistrarAlertaRechazoTopeResu(
        Guid socioId,
        DateOnly fechaOperativa,
        Dinero montoOperacion,
        string motivo,
        Guid? comandoId = null,
        CancellationToken ct = default) =>
        RegistrarAlertaRechazoTopeResu(
            TransaccionPreviaRevertida.Instancia,
            socioId,
            fechaOperativa,
            montoOperacion,
            motivo,
            comandoId,
            ct);

    /// <summary>
    /// Revierte <paramref name="transaccionRechazada"/> mediante
    /// <see cref="IUnidadDeTrabajo.EjecutarSecuencialTrasRechazo{T}"/> y registra en una nueva
    /// transacción <c>BEGIN IMMEDIATE … COMMIT</c> la alerta PLA <c>PENDIENTE</c> por rechazo RESU
    /// junto con la idempotencia opcional en <c>aud_comando_procesado</c>.
    /// </summary>
    public async Task<Resultado<Guid>> RegistrarAlertaRechazoTopeResu(
        ITransaccionUnidadDeTrabajo transaccionRechazada,
        Guid socioId,
        DateOnly fechaOperativa,
        Dinero montoOperacion,
        string motivo,
        Guid? comandoId = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccionRechazada);

        if (ValidarDatosAlerta(socioId, montoOperacion, motivo, comandoId) is { } errorValidacion)
        {
            await transaccionRechazada.Deshacer(CancellationToken.None).ConfigureAwait(false);
            return errorValidacion;
        }

        var motivoNormalizado = NormalizarMotivo(motivo);
        try
        {
            return await unidadDeTrabajo.EjecutarSecuencialTrasRechazo(
                transaccionRechazada,
                (txAlerta, ctAlerta) => PersistirAlertaEnTransaccion(
                    txAlerta,
                    socioId,
                    fechaOperativa,
                    montoOperacion,
                    motivoNormalizado,
                    comandoId,
                    ctAlerta),
                ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return AsegurarErrorTecnicoRecuperable(traductorErrores.Traducir(ex));
        }
    }

    /// <summary>
    /// Verifica el tope RESU de una cuenta dentro de <c>BEGIN IMMEDIATE</c>. Si la operación alcanza
    /// el umbral, revierte la transacción de verificación y registra secuencialmente la alerta PLA
    /// en estado <c>PENDIENTE</c> (<c>NUCLEO_FINANCIERO.md</c> §4, <c>SCRUM-85</c> CA-4, CA-5).
    /// </summary>
    public async Task<Resultado<ResultadoVerificacionTopeResu>> VerificarTopeResu(
        VerificarTopeResuComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (comando.CuentaAhorroId == Guid.Empty)
        {
            return Error.Funcional(
                CodigoErrorCuentaNoEncontrada,
                "El identificador de la cuenta de ahorro es obligatorio.");
        }

        var propiedadTransferida = false;
        ITransaccionUnidadDeTrabajo? tx = null;
        try
        {
            tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var evaluado = await EvaluarTopeResuEnTransaccion(tx, comando, ct).ConfigureAwait(false);
            if (evaluado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return evaluado.Error;
            }

            var resultado = evaluado.Valor;
            if (resultado.Evaluacion.Nivel != NivelEvaluacionLimite.Bloqueado)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return new ResultadoVerificacionTopeResu(Permitida: true, resultado.Evaluacion, AlertaLavadoId: null);
            }

            await tx.Deshacer(CancellationToken.None).ConfigureAwait(false);
            propiedadTransferida = true;

            var motivo = ConstruirMotivoAlerta(comando.DescripcionOperacion, resultado.Evaluacion);
            var alerta = await RegistrarAlertaRechazoTopeResu(
                tx,
                resultado.SocioId,
                resultado.FechaOperativa,
                comando.MontoCreditoOperacion,
                motivo,
                comando.ComandoId,
                ct).ConfigureAwait(false);

            return alerta.EsExito
                ? new ResultadoVerificacionTopeResu(Permitida: false, resultado.Evaluacion, AlertaLavadoId: alerta.Valor)
                : alerta.Error;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return traductorErrores.Traducir(ex);
        }
        finally
        {
            if (tx is not null && !propiedadTransferida)
            {
                await tx.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    private async Task<Resultado<ResultadoEvaluacionLimites>> EvaluarPrudencialesInterno(
        ITransaccionUnidadDeTrabajo tx,
        VerificarLimitesPrudencialesComando comando,
        CancellationToken ct)
    {
        var fecha = await ObtenerFechaOperativa(tx, ct).ConfigureAwait(false);
        if (fecha.EsFallo)
        {
            return fecha.Error;
        }

        var parametros = await CargarParametrosPrudenciales(fecha.Valor, comando, ct).ConfigureAwait(false);
        if (parametros.EsFallo)
        {
            return parametros.Error;
        }

        int? oficinasProyectadas = null;
        if (comando.VerificarOficinaUnica || comando.OficinasAdicionales > 0)
        {
            var oficinasActuales = await repositorio.ContarOficinas(tx, ct).ConfigureAwait(false);
            oficinasProyectadas = checked(oficinasActuales + comando.OficinasAdicionales);
        }

        var contexto = new ContextoLimitesPrudenciales(
            ActivosProyectados: comando.ActivosProyectados,
            AhorroSocioProyectado: comando.AhorroSocioProyectado,
            DepositosTotales: comando.DepositosTotales,
            CreditoSocioProyectado: comando.CreditoSocioProyectado,
            ActivosTotales: comando.ActivosTotales,
            ActivosFijosProyectados: comando.ActivosFijosProyectados,
            CantidadOficinasProyectadas: oficinasProyectadas,
            SociosConSaldoActuales: comando.SociosConSaldoActuales,
            TotalDepositosActuales: comando.TotalDepositosActuales);

        return ValidadorLimites.EvaluarLimitesPrudenciales(contexto, parametros.Valor);
    }

    private async Task<Resultado<ParametrosLimitesNormativos>> CargarParametrosPrudenciales(
        DateOnly fecha,
        VerificarLimitesPrudencialesComando comando,
        CancellationToken ct)
    {
        var topeActivos = comando.ActivosProyectados is not null
            ? await parametrosVigentes.TopeActivos(fecha, ct).ConfigureAwait(false)
            : Resultado<Dinero?>.Exito(null);
        if (topeActivos.EsFallo)
        {
            return topeActivos.Error;
        }

        var pctAhorro = comando.AhorroSocioProyectado is not null
            ? await parametrosVigentes.PctMaxAhorroSocio(fecha, ct).ConfigureAwait(false)
            : Resultado<Tasa?>.Exito(null);
        if (pctAhorro.EsFallo)
        {
            return pctAhorro.Error;
        }

        var lim5Regimen = comando.AhorroSocioProyectado is not null && comando.SociosConSaldoActuales is not null
            ? await parametrosVigentes.Lim5RegimenArranque(fecha, ct).ConfigureAwait(false)
            : Resultado<bool?>.Exito(null);
        if (lim5Regimen.EsFallo)
        {
            return lim5Regimen.Error;
        }

        var lim5MinSocios = comando.AhorroSocioProyectado is not null && comando.SociosConSaldoActuales is not null
            ? await parametrosVigentes.Lim5MinSociosConSaldo(fecha, ct).ConfigureAwait(false)
            : Resultado<int?>.Exito(null);
        if (lim5MinSocios.EsFallo)
        {
            return lim5MinSocios.Error;
        }

        var lim5MinDepositos = comando.AhorroSocioProyectado is not null && comando.SociosConSaldoActuales is not null
            ? await parametrosVigentes.Lim5MinTotalDepositos(fecha, ct).ConfigureAwait(false)
            : Resultado<Dinero?>.Exito(null);
        if (lim5MinDepositos.EsFallo)
        {
            return lim5MinDepositos.Error;
        }

        var pctCredito = comando.CreditoSocioProyectado is not null
            ? await parametrosVigentes.PctMaxCreditoSocio(fecha, ct).ConfigureAwait(false)
            : Resultado<Tasa?>.Exito(null);
        if (pctCredito.EsFallo)
        {
            return pctCredito.Error;
        }

        var pctActivoFijo = comando.ActivosFijosProyectados is not null
            ? await ObtenerTasaPorCodigo(CodigoPctActivoFijo, fecha, ct).ConfigureAwait(false)
            : Resultado<Tasa?>.Exito(null);
        if (pctActivoFijo.EsFallo)
        {
            return pctActivoFijo.Error;
        }

        return new ParametrosLimitesNormativos(
            TopeActivos: topeActivos.Valor,
            PctAhorroSocio: pctAhorro.Valor,
            PctCreditoSocio: pctCredito.Valor,
            PctActivoFijo: pctActivoFijo.Valor,
            Lim5RegimenArranque: lim5Regimen.Valor,
            Lim5MinSociosConSaldo: lim5MinSocios.Valor,
            Lim5MinTotalDepositos: lim5MinDepositos.Valor);
    }

    private async Task<Resultado<EvaluacionTopeResuEnTransaccion>> EvaluarTopeResuInterno(
        ITransaccionUnidadDeTrabajo tx,
        VerificarTopeResuComando comando,
        CancellationToken ct)
    {
        var fecha = await ObtenerFechaOperativa(tx, ct).ConfigureAwait(false);
        if (fecha.EsFallo)
        {
            return fecha.Error;
        }

        var cuenta = await repositorio.ObtenerTopeResuCuenta(tx, comando.CuentaAhorroId, ct).ConfigureAwait(false);
        if (cuenta is null)
        {
            return Error.Funcional(CodigoErrorCuentaNoEncontrada, "La cuenta de ahorro indicada no existe.");
        }

        var parametros = await CargarParametrosTopeResu(fecha.Valor, ct).ConfigureAwait(false);
        if (parametros.EsFallo)
        {
            return parametros.Error;
        }

        var (umbralResu, inclusivo) = parametros.Valor;
        var evaluacion = ValidadorLimites.VerificarTopeResu(
            cuenta.SaldoActual,
            cuenta.CreditosVentana,
            comando.MontoCreditoOperacion,
            umbralResu,
            inclusivo);

        return new EvaluacionTopeResuEnTransaccion(evaluacion, cuenta.SocioId, fecha.Valor);
    }

    private async Task<Resultado<(Dinero UmbralResu, bool TopeResuInclusivo)>> CargarParametrosTopeResu(
        DateOnly fecha,
        CancellationToken ct)
    {
        var umbral = ExigirParametro(await parametrosVigentes.UmbralResu(fecha, ct).ConfigureAwait(false), "UMBRAL_RESU");
        if (umbral.EsFallo)
        {
            return umbral.Error;
        }

        if (umbral.Valor.Centavos <= 0)
        {
            return Error.Funcional(
                ValidadorLimites.CodigoErrorParametroInvalido,
                "El parámetro UMBRAL_RESU vigente debe ser mayor que cero.");
        }

        var dias = ExigirParametro(await parametrosVigentes.DiasAcumuladoUmbral(fecha, ct).ConfigureAwait(false), "DIAS_ACUMULADO_UMBRAL");
        if (dias.EsFallo)
        {
            return dias.Error;
        }

        if (dias.Valor <= 0)
        {
            return Error.Funcional(
                ValidadorLimites.CodigoErrorParametroInvalido,
                "El parámetro DIAS_ACUMULADO_UMBRAL vigente debe ser mayor que cero.");
        }

        var inclusivo = ExigirParametro(await parametrosVigentes.TopeResuInclusivo(fecha, ct).ConfigureAwait(false), "TOPE_RESU_INCLUSIVO");
        if (inclusivo.EsFallo)
        {
            return inclusivo.Error;
        }

        return (umbral.Valor, inclusivo.Valor);
    }

    private async Task<Resultado<Guid>> PersistirAlertaEnTransaccion(
        ITransaccionUnidadDeTrabajo txAlerta,
        Guid socioId,
        DateOnly fechaOperativa,
        Dinero montoOperacion,
        string motivo,
        Guid? comandoId,
        CancellationToken ctAlerta)
    {
        try
        {
            if (comandoId is { } cmdId)
            {
                var previo = await txAlerta.YaProcesado(cmdId, OperacionRechazoTopeResu, TablaAlertaLavado, ctAlerta).ConfigureAwait(false);
                if (previo.EsFallo)
                {
                    await txAlerta.Deshacer(ctAlerta).ConfigureAwait(false);
                    return PreservarConflictoOTecnicoRecuperable(previo.Error);
                }

                if (previo.Valor is { } existente)
                {
                    await txAlerta.Deshacer(ctAlerta).ConfigureAwait(false);
                    return existente.Como<Guid>();
                }
            }

            var registro = await ConstruirRegistroAlerta(txAlerta, socioId, fechaOperativa, montoOperacion, motivo, ctAlerta).ConfigureAwait(false);
            if (registro.EsFallo)
            {
                await txAlerta.Deshacer(ctAlerta).ConfigureAwait(false);
                return registro.Error;
            }

            await repositorio.InsertarAlertaLavado(txAlerta, registro.Valor, ctAlerta).ConfigureAwait(false);
            return await ConfirmarAlerta(txAlerta, registro.Valor.AlertaLavadoId, comandoId, ctAlerta).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await txAlerta.Deshacer(CancellationToken.None).ConfigureAwait(false);
            return AsegurarErrorTecnicoRecuperable(traductorErrores.Traducir(ex));
        }
    }

    private async Task<Resultado<AlertaLavadoRegistro>> ConstruirRegistroAlerta(
        ITransaccionUnidadDeTrabajo txAlerta,
        Guid socioId,
        DateOnly fechaOperativa,
        Dinero montoOperacion,
        string motivo,
        CancellationToken ctAlerta)
    {
        var oficialId = await repositorio.ObtenerOficialCumplimientoVigente(txAlerta, fechaOperativa, ctAlerta).ConfigureAwait(false);
        if (oficialId is null)
        {
            return Error.Tecnico(
                CodigoErrorOficialNoVigente,
                "No existe un oficial de cumplimiento vigente para registrar la alerta por tope RESU.");
        }

        var senalId = await repositorio.ObtenerSenalAlertaPorCodigo(
            txAlerta,
            ValidadorLimites.CodigoSenalRechazoTopeResu,
            ctAlerta).ConfigureAwait(false);
        if (senalId is null)
        {
            return Error.Tecnico(
                CodigoErrorSenalNoConfigurada,
                "No se encuentra configurada la señal de alerta RECHAZO_TOPE_RESU.");
        }

        var contraparteId = await repositorio.ObtenerContrapartePorSocio(txAlerta, socioId, ctAlerta).ConfigureAwait(false);
        return new AlertaLavadoRegistro(
            Guid.CreateVersion7(),
            contraparteId,
            senalId.Value,
            fechaOperativa,
            montoOperacion,
            motivo,
            oficialId.Value);
    }

    private static async Task<Resultado<Guid>> ConfirmarAlerta(
        ITransaccionUnidadDeTrabajo txAlerta,
        Guid alertaId,
        Guid? comandoId,
        CancellationToken ctAlerta)
    {
        if (comandoId is { } cmdId)
        {
            var confirmacionIdempotente = await txAlerta.Confirmar(
                cmdId,
                OperacionRechazoTopeResu,
                TablaAlertaLavado,
                alertaId.ToString("D"),
                alertaId,
                ctAlerta).ConfigureAwait(false);

            return confirmacionIdempotente.EsExito
                ? confirmacionIdempotente.Valor
                : PreservarConflictoOTecnicoRecuperable(confirmacionIdempotente.Error);
        }

        var confirmacion = await txAlerta.Confirmar(ctAlerta).ConfigureAwait(false);
        return confirmacion.EsExito
            ? alertaId
            : AsegurarErrorTecnicoRecuperable(confirmacion.Error);
    }

    private async Task<Resultado<DateOnly>> ObtenerFechaOperativa(ITransaccionUnidadDeTrabajo tx, CancellationToken ct)
    {
        var fecha = await repositorio.ObtenerFechaOperativaVigente(tx, ct).ConfigureAwait(false);
        return fecha is { } vigente
            ? vigente
            : Error.Funcional(
                CodigosError.Reg013,
                "No existe una fecha operativa abierta o en cierre para verificar límites normativos (ADR-036).");
    }

    private async Task<Resultado<Tasa?>> ObtenerTasaPorCodigo(string codigo, DateOnly fecha, CancellationToken ct)
    {
        var parametro = await parametrosVigentes.ObtenerVigente(codigo, fecha, ct).ConfigureAwait(false);
        if (parametro is null)
        {
            return Resultado<Tasa?>.Exito(null);
        }

        if (parametro.Valor < 0)
        {
            return Error.Funcional(
                ValidadorLimites.CodigoErrorParametroInvalido,
                $"El parámetro normativo «{codigo}» contiene un valor negativo no válido.");
        }

        return parametro.Unidad switch
        {
            CodigoUnidadPorcentajeCentesimas => Resultado<Tasa?>.Exito(Tasa.DeCentesimasDePorcentaje(parametro.Valor)),
            CodigoUnidadMillonesimas => Resultado<Tasa?>.Exito(Tasa.DeMillonesimas(parametro.Valor)),
            _ => Error.Tecnico(
                CodigoErrorUnidadParametro,
                $"El parámetro normativo «{codigo}» registra la unidad «{parametro.Unidad}», incompatible con la unidad esperada ({CodigoUnidadPorcentajeCentesimas} o {CodigoUnidadMillonesimas})."),
        };
    }

    private static Error? ValidarDatosAlerta(
        Guid socioId,
        Dinero montoOperacion,
        string motivo,
        Guid? comandoId)
    {
        if (comandoId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorComandoId, "El identificador del comando no es válido.");
        }

        if (socioId == Guid.Empty)
        {
            return Error.Funcional(ValidadorLimites.CodigoErrorContextoInvalido, "El identificador del socio es obligatorio.");
        }

        if (montoOperacion.Centavos < 0)
        {
            return Error.Funcional(ValidadorLimites.CodigoErrorContextoInvalido, "El monto de la alerta por tope RESU no puede ser negativo.");
        }

        if (string.IsNullOrWhiteSpace(motivo))
        {
            return Error.Funcional(ValidadorLimites.CodigoErrorContextoInvalido, "El motivo de la alerta por tope RESU es obligatorio.");
        }

        return null;
    }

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
                ValidadorLimites.CodigoErrorParametroNoVigente,
                $"No existe un parámetro {codigo} vigente para la fecha operativa.");
    }

    private static string ConstruirMotivoAlerta(string? descripcionOperacion, EvaluacionLimite evaluacion)
    {
        var motivo = string.IsNullOrWhiteSpace(descripcionOperacion)
            ? evaluacion.Mensaje
            : $"{descripcionOperacion.Trim()}: {evaluacion.Mensaje}";

        return NormalizarMotivo(motivo);
    }

    private static string NormalizarMotivo(string motivo)
    {
        var limpio = motivo.Trim();
        return limpio.Length <= MaximoCaracteresMotivo
            ? limpio
            : limpio[..MaximoCaracteresMotivo];
    }

    private static Error PreservarConflictoOTecnicoRecuperable(Error error) =>
        string.Equals(error.Codigo, CodigoErrorIdempotenciaConflicto, StringComparison.Ordinal)
            ? error
            : AsegurarErrorTecnicoRecuperable(error);

    private static Error AsegurarErrorTecnicoRecuperable(Error error) =>
        error.Tipo == TipoError.Tecnico
            ? error
            : Error.Tecnico(error.Codigo, error.Mensaje);

    private sealed class TransaccionPreviaRevertida : ITransaccionUnidadDeTrabajo
    {
        public static readonly TransaccionPreviaRevertida Instancia = new();

        private TransaccionPreviaRevertida()
        {
        }

        public IDbConnection Conexion => throw new NotSupportedException("La transacción previa ya fue revertida.");

        public IDbTransaction Transaccion => throw new NotSupportedException("La transacción previa ya fue revertida.");

        public Task<Resultado<ComandoProcesado?>> YaProcesado(
            Guid comandoId,
            string operacionEsperada,
            string? entidadTablaEsperada = null,
            CancellationToken ct = default) =>
            throw new NotSupportedException("La transacción previa ya fue revertida.");

        public Task<Resultado<T>> Confirmar<T>(
            Guid comandoId,
            string operacion,
            string entidadTabla,
            string registroId,
            T resultado,
            CancellationToken ct = default) =>
            throw new NotSupportedException("La transacción previa ya fue revertida.");

        public Task<Resultado> Confirmar(CancellationToken ct = default) =>
            throw new NotSupportedException("La transacción previa ya fue revertida.");

        public Task Deshacer(CancellationToken ct = default) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
