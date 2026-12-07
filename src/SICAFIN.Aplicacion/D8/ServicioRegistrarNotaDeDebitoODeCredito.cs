using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D1;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ContabilidadYNomina;
using SICAFIN.Dominio.PersonasSociosYOrganos;
using SICAFIN.Dominio.RegulacionYLimites;
using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

namespace SICAFIN.Aplicacion.D8;

/// <summary>Comando idempotente para registrar una nota de débito o de crédito sobre cuenta de ahorro (<c>CU-D8.9</c>, <c>SCRUM-149</c>).</summary>
public sealed record RegistrarNotaContableComando(
    Guid ComandoId,
    Guid? CuentaAhorroId,
    string? NumeroCuenta,
    string TipoNota,
    long MontoCentavos,
    string Motivo,
    string DocumentoSoporte,
    Guid? SolicitudAprobacionId = null,
    Guid? AprobadoPor = null);

/// <summary>Resultado confirmado de una nota de débito o crédito o solicitud pendiente de doble firma (<c>CU-D8.9</c>).</summary>
public sealed record NotaContableDto(
    bool PendienteDobleFirma,
    Guid? SolicitudAprobacionId,
    Guid? IntencionFinancieraId,
    Guid? MovimientoId,
    Guid? TransaccionId,
    string? Comprobante,
    Guid? AsientoId,
    string? NumeroAsiento,
    Guid CuentaAhorroId,
    string NumeroCuenta,
    string TipoNota,
    DateOnly FechaContable,
    long MontoCentavos,
    long SaldoAnteriorCentavos,
    long SaldoResultanteCentavos,
    string DocumentoSoporte,
    bool AlertaRegimenArranque,
    IReadOnlyList<AlertaDepositoDto> Alertas);

/// <summary>
/// Caso de uso <c>CU-D8.9 Registrar nota de débito o de crédito</c> (<c>SD-D8.9</c>, <c>SCRUM-149</c>):
/// no mueve efectivo ni exige turno de caja, exige documento soporte obligatorio,
/// valida disponible en nota de débito (<c>R-02</c>), controla <c>PCT_AHO_SOCIO</c> con régimen de arranque
/// (<c>DEC-72</c>) y <c>UMBRAL_RESU</c> (<c>SD-C3</c>) en nota de crédito con alerta secuencial al oficial de cumplimiento,
/// aplica doble firma configurable por tipo de transacción (<c>NOTA_DEBITO</c> / <c>NOTA_CREDITO</c>; <c>R-03</c>)
/// y contabiliza atómicamente (<c>SD-C1</c>).
/// </summary>
public sealed class ServicioRegistrarNotaDeDebitoODeCredito
{
    /// <summary>Permiso funcional requerido en <c>aud_rol_permiso</c> (<c>SCRUM-149</c>).</summary>
    public const string PermisoRegistrarNota = "d8.registrar_nota_de_debito_o_de_credito";

    /// <summary>Nombre estable de la operación idempotente en <c>aud_comando_procesado</c>.</summary>
    public const string OperacionRegistrarNota = "D8.RegistrarNotaDebitoCredito";

    private const string RolContador = "CONTADOR";
    private const string TipoNotaDebito = "DEBITO";
    private const string TipoNotaCredito = "CREDITO";
    private const string CodigoTipoNotaDebito = "NOTA_DEBITO";
    private const string CodigoTipoNotaCredito = "NOTA_CREDITO";
    private const string TablaTransaccion = "tes_transaccion";
    private const string ComponenteContableCapital = "CAPITAL";
    private const string CodigoAlertaRegimenArranque = "ALERTA-LIM5-ARRANQUE";

    private readonly EjecutorComandoIdempotente _ejecutor;
    private readonly ISesion _sesion;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly IUsuarioAccesoRepositorio _usuarios;
    private readonly ISocioRepositorio _socios;
    private readonly ICuentaAhorroRepositorio _cuentas;
    private readonly Contabilizar _contabilizar;
    private readonly VerificarLimites _verificarLimites;
    private readonly TimeProvider _reloj;

    /// <summary>Inicializa el servicio transaccional de notas de débito y crédito (<c>CU-D8.9</c>).</summary>
    public ServicioRegistrarNotaDeDebitoODeCredito(
        EjecutorComandoIdempotente ejecutor,
        ISesion sesion,
        ISesionUsuarioRepositorio sesiones,
        IUsuarioAccesoRepositorio usuarios,
        ISocioRepositorio socios,
        ICuentaAhorroRepositorio cuentas,
        Contabilizar contabilizar,
        VerificarLimites verificarLimites,
        TimeProvider reloj)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(socios);
        ArgumentNullException.ThrowIfNull(cuentas);
        ArgumentNullException.ThrowIfNull(contabilizar);
        ArgumentNullException.ThrowIfNull(verificarLimites);
        ArgumentNullException.ThrowIfNull(reloj);

        _ejecutor = ejecutor;
        _sesion = sesion;
        _sesiones = sesiones;
        _usuarios = usuarios;
        _socios = socios;
        _cuentas = cuentas;
        _contabilizar = contabilizar;
        _verificarLimites = verificarLimites;
        _reloj = reloj;
    }

    /// <summary>Registra una nota de débito o crédito con respaldo documental y contabilización atómica (<c>CU-D8.9</c>).</summary>
    public async Task<RespuestaAplicacion<NotaContableDto>> RegistrarNota(
        RegistrarNotaContableComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<NotaContableDto>(actor.Error.Codigo, actor.Error.Mensaje);
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<NotaContableDto>("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
        }

        var tipoNormalizado = comando.TipoNota?.Trim().ToUpperInvariant() ?? string.Empty;
        if (tipoNormalizado is not (TipoNotaDebito or TipoNotaCredito))
        {
            return RespuestaAplicacion.Fallo<NotaContableDto>(
                "E-CON-NOTA-TIPO-INVALIDO",
                "El tipo de nota debe ser DEBITO o CREDITO.");
        }

        if (comando.MontoCentavos <= 0 || comando.MontoCentavos > CuentaAhorro.MontoMaximoCentavos)
        {
            return RespuestaAplicacion.Fallo<NotaContableDto>(
                "E-AHO-MONTO-INVALIDO",
                "El monto de la nota debe ser mayor que cero y no superar el máximo permitido.");
        }

        if (string.IsNullOrWhiteSpace(comando.DocumentoSoporte))
        {
            return RespuestaAplicacion.Fallo<NotaContableDto>(
                "E-CON-NOTA-SOPORTE-REQUERIDO",
                "Toda nota de débito o crédito requiere el documento que respalda el ajuste.");
        }

        if (string.IsNullOrWhiteSpace(comando.Motivo))
        {
            return RespuestaAplicacion.Fallo<NotaContableDto>(
                "E-CON-NOTA-MOTIVO-REQUERIDO",
                "Debe ingresar el motivo de la nota contable.");
        }

        if ((comando.CuentaAhorroId is null || comando.CuentaAhorroId == Guid.Empty)
            && string.IsNullOrWhiteSpace(comando.NumeroCuenta))
        {
            return RespuestaAplicacion.Fallo<NotaContableDto>(
                "E-AHO-CUENTA-REQUERIDA",
                "Debe indicar el identificador o el número de cuenta de ahorro.");
        }

        var estrategia = new EstrategiaRegistrarNota(this, comando, tipoNormalizado, actor.Valor);
        var respuesta = await _ejecutor.EjecutarParaServicio(estrategia, ct).ConfigureAwait(false);
        if (respuesta.EsFallo && estrategia.RechazoResuPendiente is { } rechazo)
        {
            await _verificarLimites.RegistrarAlertaRechazoTopeResu(
                rechazo.SocioId,
                rechazo.FechaOperativa,
                rechazo.Monto,
                rechazo.Motivo,
                comandoId: null,
                ct).ConfigureAwait(false);
        }

        return respuesta;
    }

    private Resultado<Guid> ValidarSesionBasica() =>
        !_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { Version: 7 } actorId || _sesion.SesionId is not { Version: 7 }
            ? Error.Funcional("E-SEG-SESION", "Se requiere una sesión de contador autenticada para registrar notas.")
            : actorId;

    private async Task<Resultado> AutorizarContadorAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var usuario = await _usuarios.ObtenerPorId(tx, actorId, ct).ConfigureAwait(false);
        if (usuario is null || usuario.Estado != EstadoUsuario.Activo)
        {
            return Error.Funcional("E-SEG-SESION", "El usuario de la sesión no está activo.");
        }

        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolContador, StringComparer.Ordinal)
            || !rolesYPermisos.Permisos.Contains(PermisoRegistrarNota, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un contador activo con el permiso d8.registrar_nota_de_debito_o_de_credito puede registrar notas.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<NotaContableDto>>> EjecutarNotaEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        RegistrarNotaContableComando comando,
        string tipoNota,
        Guid contadorId,
        Action<RechazoResuPendiente> registrarRechazoResu,
        CancellationToken ct)
    {
        var autorizado = await AutorizarContadorAsync(tx, contadorId, ct).ConfigureAwait(false);
        if (autorizado.EsFallo)
        {
            return autorizado.Error;
        }

        var fechaOperativa = await _usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (fechaOperativa is not { } fecha)
        {
            return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta.");
        }

        var cuenta = comando.CuentaAhorroId is { } cid && cid != Guid.Empty
            ? await _cuentas.ObtenerPorId(tx, cid, ct).ConfigureAwait(false)
            : await _cuentas.ObtenerPorNumeroCuenta(tx, comando.NumeroCuenta!.Trim(), ct).ConfigureAwait(false);
        if (cuenta is null)
        {
            return Error.Funcional("E-AHO-CUENTA-NO-ENCONTRADA", "La cuenta de ahorro indicada no existe.");
        }

        if (cuenta.Estado == EstadoCuentaAhorro.Cancelada)
        {
            return Error.Funcional(CodigosError.Aho007, "La cuenta está cancelada y no admite notas contables.");
        }

        var esDebito = string.Equals(tipoNota, TipoNotaDebito, StringComparison.Ordinal);
        if (esDebito && cuenta.Estado == EstadoCuentaAhorro.Bloqueada)
        {
            return Error.Funcional("E-AHO-CUENTA-BLOQUEADA", "La cuenta está bloqueada y no admite notas de débito.");
        }

        var socio = await _socios.ObtenerPorId(tx, cuenta.SocioId, ct).ConfigureAwait(false);
        if (socio is null || socio.Estado != EstadoSocio.Activo)
        {
            return Error.Funcional("E-PER-SOCIO-NO-ACTIVO", "El socio titular de la cuenta debe encontrarse ACTIVO.");
        }

        var productoCtx = await _cuentas.ObtenerProductoAhorroVigente(tx, fecha, ct).ConfigureAwait(false);
        if (productoCtx is null)
        {
            return Error.Funcional("E-AHO-PRODUCTO-NO-VIGENTE", "No existe un producto de ahorro a la vista activo vigente.");
        }

        var codigoTipoTx = esDebito ? CodigoTipoNotaDebito : CodigoTipoNotaCredito;
        var tipoId = await _cuentas.ObtenerTipoTransaccionPorCodigo(tx, codigoTipoTx, ct).ConfigureAwait(false);
        if (tipoId is null)
        {
            return Error.Tecnico("E-TES-TIPO-NO-CONFIGURADO", $"No existe el tipo de transacción {codigoTipoTx} en tes_tipo_transaccion.");
        }

        var monto = Dinero.DeCentavos(comando.MontoCentavos);
        Dinero saldoDisponibleVista = Dinero.Cero;
        var alertaRegimenArranque = false;
        AlertaDepositoDto[] alertas = [];

        if (esDebito)
        {
            (_, saldoDisponibleVista) = await _cuentas.ObtenerDisponibilidadRetiro(tx, cuenta.CuentaAhorroId, ct).ConfigureAwait(false);
            var maximoRetirable = CuentaAhorro.CalcularMontoMaximoRetirable(saldoDisponibleVista, productoCtx.Componente.SaldoMinimo);
            if (monto.Centavos > maximoRetirable.Centavos)
            {
                return Error.Funcional(
                    "E-AHO-SALDO-INSUFICIENTE",
                    $"La nota de débito (USD {monto}) supera el saldo disponible de la cuenta (USD {maximoRetirable}).");
            }
        }
        else
        {
            var captaciones = await _cuentas.ObtenerContextoCaptaciones(tx, ct).ConfigureAwait(false);
            var evalPctRes = await _verificarLimites
                .VerificarDepositoEnTransaccion(
                    tx,
                    cuenta.SaldoContable,
                    monto,
                    captaciones.TotalDepositos,
                    captaciones.SociosConSaldo,
                    ct)
                .ConfigureAwait(false);
            if (evalPctRes.EsFallo)
            {
                return evalPctRes.Error;
            }

            var evalPct = evalPctRes.Valor;
            if (evalPct.Evaluacion.Nivel == NivelEvaluacionLimite.Bloqueado)
            {
                return Error.Funcional(evalPct.Evaluacion.CodigoError!, evalPct.Evaluacion.Mensaje);
            }

            if (evalPct.Evaluacion.ExcepcionArranqueAplicada)
            {
                alertaRegimenArranque = true;
                alertas =
                [
                    new AlertaDepositoDto("REPRESENTANTE_LEGAL", CodigoAlertaRegimenArranque, evalPct.Evaluacion.Mensaje),
                    new AlertaDepositoDto("ORGANO_CONTROL", CodigoAlertaRegimenArranque, evalPct.Evaluacion.Mensaje),
                ];
            }

            var evalResuRes = await _verificarLimites
                .EvaluarTopeResuEnTransaccion(
                    tx,
                    new VerificarTopeResuComando(
                        cuenta.CuentaAhorroId,
                        monto,
                        $"Nota de crédito en cuenta {cuenta.NumeroCuenta}"),
                    ct)
                .ConfigureAwait(false);
            if (evalResuRes.EsFallo)
            {
                return evalResuRes.Error;
            }

            var evalResu = evalResuRes.Valor;
            if (evalResu.Evaluacion.Nivel == NivelEvaluacionLimite.Bloqueado)
            {
                registrarRechazoResu(new RechazoResuPendiente(
                    evalResu.SocioId,
                    evalResu.FechaOperativa,
                    monto,
                    $"Nota de crédito cuenta {cuenta.NumeroCuenta}: {evalResu.Evaluacion.Mensaje}"));
                return Error.Funcional(
                    evalResu.Evaluacion.CodigoError ?? ValidadorLimites.CodigoErrorTopeResu,
                    evalResu.Evaluacion.Mensaje);
            }
        }

        var componenteId = cuenta.SaldosComponentes.Any(s => s.ComponenteId == productoCtx.Componente.ComponenteId)
            ? productoCtx.Componente.ComponenteId
            : (cuenta.SaldosComponentes.Count > 0 ? cuenta.SaldosComponentes[0].ComponenteId : productoCtx.Componente.ComponenteId);

        var reglaDobleFirma = await _cuentas.ObtenerReglaDobleFirmaTipoTransaccion(tx, tipoId.Value, ct).ConfigureAwait(false);
        var requiereDobleFirma = reglaDobleFirma is { RequiereDobleFirma: true } regla
            && (regla.MontoDobleFirma.Centavos == 0 || monto.Centavos >= regla.MontoDobleFirma.Centavos);

        var docSoporte = comando.DocumentoSoporte.Trim();
        Guid? aprobadorEfectivo = comando.AprobadoPor;
        if (requiereDobleFirma && comando.SolicitudAprobacionId is null)
        {
            var intencionId = Guid.CreateVersion7();
            var solicitudId = Guid.CreateVersion7();
            var ahoraUtc = _reloj.GetUtcNow();
            var payload = JsonSerializer.Serialize(new
            {
                op = OperacionRegistrarNota,
                tipo = tipoNota,
                cuenta = cuenta.CuentaAhorroId.ToString("D"),
                monto = monto.Centavos,
                soporte = docSoporte,
                fecha = fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            });
            var huella = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));

            await _cuentas.RegistrarIntencionYSolicitudAprobacion(
                tx,
                new IntencionFinancieraRetiroEntrada(
                    intencionId,
                    Version: 1,
                    OperacionRegistrarNota,
                    cuenta.CuentaAhorroId,
                    componenteId,
                    monto.Centavos,
                    TurnoId: null,
                    fecha,
                    contadorId,
                    payload,
                    huella,
                    ahoraUtc),
                new SolicitudAprobacionRetiroEntrada(
                    solicitudId,
                    OperacionRegistrarNota,
                    TablaTransaccion,
                    cuenta.CuentaAhorroId.ToString("D"),
                    contadorId,
                    ahoraUtc,
                    intencionId),
                ct).ConfigureAwait(false);

            var pendiente = new NotaContableDto(
                PendienteDobleFirma: true,
                SolicitudAprobacionId: solicitudId,
                IntencionFinancieraId: intencionId,
                MovimientoId: null,
                TransaccionId: null,
                Comprobante: null,
                AsientoId: null,
                NumeroAsiento: null,
                CuentaAhorroId: cuenta.CuentaAhorroId,
                NumeroCuenta: cuenta.NumeroCuenta,
                TipoNota: tipoNota,
                FechaContable: fecha,
                MontoCentavos: monto.Centavos,
                SaldoAnteriorCentavos: cuenta.SaldoContable.Centavos,
                SaldoResultanteCentavos: cuenta.SaldoContable.Centavos,
                DocumentoSoporte: docSoporte,
                AlertaRegimenArranque: false,
                Alertas: []);
            return new SalidaComando<NotaContableDto>(solicitudId.ToString("D"), pendiente);
        }

        if (comando.SolicitudAprobacionId is { } solId)
        {
            var ctxSol = await _cuentas.ObtenerSolicitudAprobacionRetiro(tx, solId, ct).ConfigureAwait(false);
            if (ctxSol is null || !string.Equals(ctxSol.Estado, "APROBADA", StringComparison.Ordinal) || ctxSol.Consumida)
            {
                return Error.Funcional(CodigosError.Tes013, "La solicitud de doble firma no existe, no está aprobada o ya fue consumida.");
            }

            if (ctxSol.MontoCentavosIntencion != monto.Centavos || ctxSol.CuentaIdIntencion != cuenta.CuentaAhorroId)
            {
                return Error.Funcional("E-AUD-INTENCION-DISTINTA", "Los datos de la nota no coinciden con la intención aprobada.");
            }

            aprobadorEfectivo = ctxSol.AprobadorId;
        }

        var saldoAnterior = cuenta.SaldoContable.Centavos;
        var solicitudContab = new SolicitudContabilizacion(
            tipoId.Value,
            monto,
            $"Nota de {tipoNota.ToLowerInvariant()} cuenta {cuenta.NumeroCuenta}: {comando.Motivo.Trim()}",
            TurnoId: null,
            SocioId: socio.SocioId,
            DocumentoSoporte: docSoporte,
            FechaContable: fecha,
            AprobadoPor: aprobadorEfectivo,
            SolicitudAprobacionId: comando.SolicitudAprobacionId,
            Partidas:
            [
                new PartidaAContabilizar(
                    monto,
                    Componente: ComponenteContableCapital,
                    ProductoId: productoCtx.Producto.ProductoId,
                    SocioId: socio.SocioId,
                    Referencia: docSoporte),
            ]);

        var contabRes = await _contabilizar.EjecutarEnTransaccion(tx, solicitudContab, ct).ConfigureAwait(false);
        if (contabRes.EsFallo)
        {
            return contabRes.Error;
        }

        var contab = contabRes.Valor;
        Guid movimientoId;
        if (esDebito)
        {
            var movRes = cuenta.Retirar(
                Guid.CreateVersion7(),
                contab.TransaccionId,
                componenteId,
                monto,
                fecha,
                saldoDisponibleVista,
                productoCtx.Componente.SaldoMinimo,
                productoCtx.Componente.Retirable);
            if (movRes.EsFallo)
            {
                return movRes.Error;
            }

            movimientoId = movRes.Valor.MovimientoId;
            await _cuentas.RegistrarRetiro(tx, cuenta, movRes.Valor, ct).ConfigureAwait(false);
        }
        else
        {
            var movRes = cuenta.Depositar(
                Guid.CreateVersion7(),
                contab.TransaccionId,
                componenteId,
                monto,
                fecha);
            if (movRes.EsFallo)
            {
                return movRes.Error;
            }

            movimientoId = movRes.Valor.MovimientoId;
            await _cuentas.RegistrarDeposito(tx, cuenta, movRes.Valor, ct).ConfigureAwait(false);
        }

        var dto = new NotaContableDto(
            PendienteDobleFirma: false,
            SolicitudAprobacionId: comando.SolicitudAprobacionId,
            IntencionFinancieraId: null,
            MovimientoId: movimientoId,
            TransaccionId: contab.TransaccionId,
            Comprobante: contab.Comprobante,
            AsientoId: contab.AsientoId,
            NumeroAsiento: contab.NumeroAsiento,
            CuentaAhorroId: cuenta.CuentaAhorroId,
            NumeroCuenta: cuenta.NumeroCuenta,
            TipoNota: tipoNota,
            FechaContable: fecha,
            MontoCentavos: monto.Centavos,
            SaldoAnteriorCentavos: saldoAnterior,
            SaldoResultanteCentavos: cuenta.SaldoContable.Centavos,
            DocumentoSoporte: docSoporte,
            AlertaRegimenArranque: alertaRegimenArranque,
            Alertas: alertas);

        return new SalidaComando<NotaContableDto>(contab.TransaccionId.ToString("D"), dto);
    }

    private sealed record RechazoResuPendiente(Guid SocioId, DateOnly FechaOperativa, Dinero Monto, string Motivo);

    private sealed class EstrategiaRegistrarNota(
        ServicioRegistrarNotaDeDebitoODeCredito servicio,
        RegistrarNotaContableComando comando,
        string tipoNota,
        Guid contadorId)
        : IEstrategiaComandoIdempotente<NotaContableDto>
    {
        public Guid ComandoId => comando.ComandoId;
        public string Operacion => OperacionRegistrarNota;
        public string EntidadTabla => TablaTransaccion;
        public RechazoResuPendiente? RechazoResuPendiente { get; private set; }

        public Task<Resultado<SalidaComando<NotaContableDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct) =>
            servicio.EjecutarNotaEnTransaccionAsync(
                transaccion,
                comando,
                tipoNota,
                contadorId,
                r => RechazoResuPendiente = r,
                ct);
    }
}
