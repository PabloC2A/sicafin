using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D11;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Puertos.CajaYTesoreria;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.CajaYTesoreria;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ContabilidadYNomina;
using SICAFIN.Dominio.PersonasSociosYOrganos;
using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;
using SICAFIN.Dominio.RegulacionYLimites;
using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

namespace SICAFIN.Aplicacion.D1;

/// <summary>Consulta de titular y saldos de una cuenta de ahorro antes de confirmar un depósito (<c>CU-D1.2</c> pasos 1-2).</summary>
public sealed record ConsultarCuentaDepositoConsulta(
    Guid? CuentaAhorroId = null,
    string? NumeroCuenta = null);

/// <summary>Proyección de titular y saldos de la cuenta de ahorro para confirmación del cajero (<c>CU-D1.2</c>).</summary>
public sealed record CuentaDepositoConsultaDto(
    Guid CuentaAhorroId,
    string NumeroCuenta,
    Guid SocioId,
    Guid PersonaId,
    string EstadoSocio,
    string IdentificacionTitular,
    string NombreTitular,
    string EstadoCuenta,
    long SaldoContableCentavos,
    long SaldoBloqueadoCentavos,
    long SaldoDisponibleCentavos);

/// <summary>Comando idempotente para registrar un depósito de ahorro en efectivo (<c>CU-D1.2</c>, <c>SCRUM-46</c>).</summary>
public sealed record DepositarAhorroComando(
    Guid ComandoId,
    Guid? CuentaAhorroId,
    string? NumeroCuenta,
    long MontoCentavos,
    Guid? TurnoId = null,
    string Naturaleza = "C",
    string? DocumentoSoporte = null,
    Guid? SolicitudAprobacionId = null,
    Guid? AprobadoPor = null,
    DatosFormularioLicitudEntrada? FormularioLicitud = null);

/// <summary>Alerta regulatoria o preventiva generada al registrar un depósito (<c>DEC-72</c>, <c>SCRUM-46</c>).</summary>
public sealed record AlertaDepositoDto(
    string Destinatario,
    string Codigo,
    string Mensaje);

/// <summary>Comprobante PDF emitido tras el <c>COMMIT</c> mediante <c>SD-C4</c> (<c>SCRUM-147</c>).</summary>
public sealed record ComprobanteDepositoDto(
    string NombreArchivo,
    string TipoContenido,
    byte[] Contenido,
    string HuellaSha256);

/// <summary>Resultado confirmado de un depósito de ahorro (<c>CU-D1.2</c>, <c>SCRUM-46</c>).</summary>
public sealed record DepositoAhorroDto(
    Guid MovimientoId,
    Guid TransaccionId,
    string Comprobante,
    Guid AsientoId,
    string NumeroAsiento,
    Guid CuentaAhorroId,
    string NumeroCuenta,
    Guid SocioId,
    Guid TurnoId,
    DateOnly FechaContable,
    long MontoCentavos,
    long SaldoAnteriorCentavos,
    long SaldoResultanteCentavos,
    string EstadoCuentaResultante,
    Guid? FormularioLicitudId,
    bool AlertaRegimenArranque,
    string? PorcentajeParticipacionSocio,
    IReadOnlyList<AlertaDepositoDto> Alertas,
    ComprobanteDepositoDto? ComprobantePdf,
    string HuellaSolicitud);

/// <summary>
/// Caso de uso <c>CU-D1.2 Depositar ahorro</c> (<c>SD-D1.2</c>, <c>SCRUM-46</c>):
/// consulta titular y saldos de la cuenta, exige turno <c>ABIERTO</c> del cajero (<c>R-01</c>),
/// controla <c>PCT_AHO_SOCIO</c> con régimen de arranque <c>LIM5_*</c> (<c>DEC-72</c>),
/// tope <c>UMBRAL_RESU</c>, <c>EFECTIVO_MAXIMO</c> y <c>UMBRAL_LICITUD</c> (<c>SD-C2</c>/<c>SD-C3</c>),
/// contabiliza atómicamente con <c>Contabilizar</c> (<c>SD-C1</c>, <c>Componente = "CAPITAL"</c> y <c>ProductoId</c>),
/// acredita <c>aho_movimiento_ahorro</c>, <c>aho_saldo_componente</c> y <c>aho_cuenta_ahorro</c> (reactivando cuentas
/// <c>INACTIVA</c>), actualiza el turno y emite el comprobante mediante <c>SD-C4</c> (<c>SCRUM-147</c>) tras el <c>COMMIT</c>.
/// </summary>
public sealed class ServicioDepositarAhorro
{
    /// <summary>Permiso funcional requerido en <c>aud_rol_permiso</c> para depositar ahorro (<c>SCRUM-46</c>).</summary>
    public const string PermisoDepositarAhorro = "d1.depositar_ahorro";

    /// <summary>Nombre estable de la operación idempotente en <c>aud_comando_procesado</c>.</summary>
    public const string OperacionDepositarAhorro = "D1.DepositarAhorro";

    private const string RolCajero = "CAJERO";
    private const string TablaTransaccion = "tes_transaccion";
    private const string ComponenteContableCapital = "CAPITAL";
    private const string CodigoErrorLicitudRequerida = "E-PLA-LICITUD-REQUERIDA";
    private const string CodigoAlertaRegimenArranque = "ALERTA-LIM5-ARRANQUE";
    private const string CodigoAlertaNoventaPorCiento = "ALERTA-LIM-90";

    private readonly EjecutorComandoIdempotente _ejecutor;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly ISesion _sesion;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly IUsuarioAccesoRepositorio _usuarios;
    private readonly ITurnoCajaRepositorio _turnos;
    private readonly ISocioRepositorio _socios;
    private readonly ICuentaAhorroRepositorio _cuentas;
    private readonly Contabilizar _contabilizar;
    private readonly VerificarLimites _verificarLimites;
    private readonly ServicioControlLavadoEnEfectivo _controlLavado;
    private readonly ITraductorErrores _traductorErrores;
    private readonly IExportadorReporte? _exportadorReporte;

    /// <summary>Inicializa el servicio transaccional de depósitos de ahorro en ventanilla (<c>CU-D1.2</c>).</summary>
    public ServicioDepositarAhorro(
        EjecutorComandoIdempotente ejecutor,
        IUnidadDeTrabajo unidadDeTrabajo,
        ISesion sesion,
        ISesionUsuarioRepositorio sesiones,
        IUsuarioAccesoRepositorio usuarios,
        ITurnoCajaRepositorio turnos,
        ISocioRepositorio socios,
        ICuentaAhorroRepositorio cuentas,
        Contabilizar contabilizar,
        VerificarLimites verificarLimites,
        ServicioControlLavadoEnEfectivo controlLavado,
        ITraductorErrores traductorErrores,
        IExportadorReporte? exportadorReporte = null)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(turnos);
        ArgumentNullException.ThrowIfNull(socios);
        ArgumentNullException.ThrowIfNull(cuentas);
        ArgumentNullException.ThrowIfNull(contabilizar);
        ArgumentNullException.ThrowIfNull(verificarLimites);
        ArgumentNullException.ThrowIfNull(controlLavado);
        ArgumentNullException.ThrowIfNull(traductorErrores);

        _ejecutor = ejecutor;
        _unidadDeTrabajo = unidadDeTrabajo;
        _sesion = sesion;
        _sesiones = sesiones;
        _usuarios = usuarios;
        _turnos = turnos;
        _socios = socios;
        _cuentas = cuentas;
        _contabilizar = contabilizar;
        _verificarLimites = verificarLimites;
        _controlLavado = controlLavado;
        _traductorErrores = traductorErrores;
        _exportadorReporte = exportadorReporte;
    }

    /// <summary>Consulta titular y saldos de la cuenta de ahorro para confirmación del cajero (<c>CU-D1.2</c> pasos 1-2).</summary>
    public async Task<RespuestaAplicacion<CuentaDepositoConsultaDto>> ConsultarCuenta(
        ConsultarCuentaDepositoConsulta consulta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(consulta);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<CuentaDepositoConsultaDto>(actor.Error.Codigo, actor.Error.Mensaje);
        }

        if ((consulta.CuentaAhorroId is null || consulta.CuentaAhorroId == Guid.Empty)
            && string.IsNullOrWhiteSpace(consulta.NumeroCuenta))
        {
            return RespuestaAplicacion.Fallo<CuentaDepositoConsultaDto>(
                "E-AHO-CUENTA-REQUERIDA",
                "Ingrese el identificador o el número de cuenta de ahorro para consultar.");
        }

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await AutorizarCajeroAsync(tx, actor.Valor, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Fallo<CuentaDepositoConsultaDto>(autorizado.Error.Codigo, autorizado.Error.Mensaje);
            }

            var resumen = await _cuentas
                .ObtenerResumenParaDeposito(tx, consulta.CuentaAhorroId, consulta.NumeroCuenta, ct)
                .ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);

            if (resumen is null)
            {
                return RespuestaAplicacion.Fallo<CuentaDepositoConsultaDto>(
                    "E-AHO-CUENTA-NO-ENCONTRADA",
                    "La cuenta de ahorro indicada no existe.");
            }

            return RespuestaAplicacion.Exito(new CuentaDepositoConsultaDto(
                resumen.CuentaAhorroId,
                resumen.NumeroCuenta,
                resumen.SocioId,
                resumen.PersonaId,
                resumen.EstadoSocio,
                resumen.IdentificacionTitular,
                resumen.NombreTitular,
                resumen.EstadoCuenta,
                resumen.SaldoContable.Centavos,
                resumen.SaldoBloqueado.Centavos,
                resumen.SaldoDisponible.Centavos));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var error = _traductorErrores.Traducir(ex);
            return RespuestaAplicacion.Fallo<CuentaDepositoConsultaDto>(
                error.Codigo,
                error.Mensaje,
                error.Tipo == TipoError.Tecnico);
        }
    }

    /// <summary>Ejecuta el depósito de ahorro en una sola unidad de trabajo y emite el comprobante tras el <c>COMMIT</c>.</summary>
    public async Task<RespuestaAplicacion<DepositoAhorroDto>> Depositar(
        DepositarAhorroComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<DepositoAhorroDto>(actor.Error.Codigo, actor.Error.Mensaje);
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<DepositoAhorroDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio.");
        }

        var validacionEntrada = ValidarEntradaDeposito(comando);
        if (validacionEntrada.EsFallo)
        {
            return RespuestaAplicacion.Fallo<DepositoAhorroDto>(
                validacionEntrada.Error.Codigo,
                validacionEntrada.Error.Mensaje);
        }

        var huellaSolicitud = CalcularHuellaSolicitud(comando);
        var estrategia = new EstrategiaDepositarAhorro(this, comando, actor.Valor, huellaSolicitud);
        var respuesta = await _ejecutor.EjecutarParaServicio(estrategia, ct).ConfigureAwait(false);

        if (respuesta.EsFallo)
        {
            if (estrategia.RechazoPlaPendiente is { } rechazoPla)
            {
                await RegistrarAlertaSecuencialTrasRechazoAsync(rechazoPla, ct).ConfigureAwait(false);
            }

            return respuesta;
        }

        var datos = respuesta.Datos!;
        var comprobante = await EmitirComprobantePostCommitAsync(datos, ct).ConfigureAwait(false);
        return comprobante is null
            ? respuesta
            : RespuestaAplicacion.Exito(datos with { ComprobantePdf = comprobante });
    }

    private static Resultado ValidarEntradaDeposito(DepositarAhorroComando comando)
    {
        var naturalezaValida = CuentaAhorro.ValidarNaturalezaDeposito(comando.Naturaleza);
        if (naturalezaValida.EsFallo)
        {
            return naturalezaValida.Error;
        }

        if (comando.MontoCentavos <= 0 || comando.MontoCentavos > CuentaAhorro.MontoMaximoCentavos)
        {
            return Error.Funcional(
                "E-AHO-MONTO-INVALIDO",
                "El monto del depósito debe ser mayor que cero y no superar el máximo permitido.");
        }

        if ((comando.CuentaAhorroId is null || comando.CuentaAhorroId == Guid.Empty)
            && string.IsNullOrWhiteSpace(comando.NumeroCuenta))
        {
            return Error.Funcional(
                "E-AHO-CUENTA-REQUERIDA",
                "Debe indicar el identificador o el número de la cuenta de ahorro.");
        }

        if (comando.TurnoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-TES-TURNO-ID-INVALIDO",
                "El identificador del turno de caja no es válido.");
        }

        return Resultado.Exito();
    }

    private Resultado<Guid> ValidarSesionBasica() =>
        !_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { Version: 7 } actorId || _sesion.SesionId is not { Version: 7 }
            ? Error.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión de usuario autenticada para operar depósitos de ahorro.")
            : actorId;

    private async Task<Resultado> AutorizarCajeroAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var usuario = await _usuarios.ObtenerPorId(tx, actorId, ct).ConfigureAwait(false);
        if (usuario is null || usuario.Estado != EstadoUsuario.Activo)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "El usuario de la sesión no se encuentra activo para operar en ventanilla.");
        }

        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolCajero, StringComparer.Ordinal)
            || !rolesYPermisos.Permisos.Contains(PermisoDepositarAhorro, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un cajero activo con el permiso d1.depositar_ahorro puede registrar depósitos de ahorro.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<DepositoAhorroDto>>> EjecutarDepositoEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        DepositarAhorroComando comando,
        Guid cajeroId,
        string huellaSolicitud,
        Action<RechazoPlaPendiente> registrarRechazoPla,
        CancellationToken ct)
    {
        var fechaOperativa = await _usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (fechaOperativa is not { } fecha)
        {
            return Error.Funcional(
                CodigosError.Reg013,
                "No existe una fecha operativa abierta para registrar el depósito de ahorro.");
        }

        var turnoRes = await ResolverTurnoAbiertoCajeroAsync(tx, comando.TurnoId, cajeroId, fecha, ct).ConfigureAwait(false);
        if (turnoRes.EsFallo)
        {
            return turnoRes.Error;
        }

        var turno = turnoRes.Valor;

        var cuenta = comando.CuentaAhorroId is { } cuentaId && cuentaId != Guid.Empty
            ? await _cuentas.ObtenerPorId(tx, cuentaId, ct).ConfigureAwait(false)
            : await _cuentas.ObtenerPorNumeroCuenta(tx, comando.NumeroCuenta!.Trim(), ct).ConfigureAwait(false);
        if (cuenta is null)
        {
            return Error.Funcional("E-AHO-CUENTA-NO-ENCONTRADA", "La cuenta de ahorro indicada no existe.");
        }

        if (cuenta.Estado == EstadoCuentaAhorro.Cancelada)
        {
            return Error.Funcional(
                CodigosError.Aho007,
                "La cuenta está cancelada y no admite movimientos. Seleccione una cuenta activa.");
        }

        var socio = await _socios.ObtenerPorId(tx, cuenta.SocioId, ct).ConfigureAwait(false);
        if (socio is null)
        {
            return Error.Funcional("E-PER-SOCIO-NO-ENCONTRADO", "El socio titular de la cuenta no existe.");
        }

        if (socio.Estado != EstadoSocio.Activo)
        {
            return Error.Funcional(
                "E-PER-SOCIO-NO-ACTIVO",
                "Solo un socio en estado ACTIVO puede registrar depósitos en su cuenta de ahorro.");
        }

        var productoCtx = await _cuentas.ObtenerProductoAhorroVigente(tx, fecha, ct).ConfigureAwait(false);
        if (productoCtx is null)
        {
            return Error.Funcional(
                "E-AHO-PRODUCTO-NO-VIGENTE",
                "No existe un producto de ahorro a la vista activo vigente para registrar el depósito.");
        }

        var tipoDepositoId = await _cuentas.ObtenerTipoTransaccionDepositoAhorroId(tx, ct).ConfigureAwait(false);
        if (tipoDepositoId is null)
        {
            return Error.Tecnico(
                "E-TES-TIPO-NO-CONFIGURADO",
                "No existe el tipo de transacción DEP_AHO configurado en tes_tipo_transaccion.");
        }

        var monto = Dinero.DeCentavos(comando.MontoCentavos);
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

        var alertas = ConstruirAlertasPrudenciales(evalPct);

        var evalPlaRes = await _controlLavado
            .EvaluarEnTransaccion(
                tx,
                new EvaluarControlEfectivoComando(
                    ComandoId: null,
                    SocioId: socio.SocioId,
                    PersonaId: socio.PersonaId,
                    TipoTransaccionId: tipoDepositoId.Value,
                    CodigoTipoTransaccion: null,
                    MontoCentavos: monto.Centavos,
                    DescripcionOperacion: $"Depósito de ahorro en cuenta {cuenta.NumeroCuenta}",
                    CuentaAhorroId: cuenta.CuentaAhorroId,
                    EvaluarTopeResu: true),
                ct)
            .ConfigureAwait(false);
        if (evalPlaRes.EsFallo)
        {
            return evalPlaRes.Error;
        }

        var evalPla = evalPlaRes.Valor;
        if (!evalPla.Permitida)
        {
            registrarRechazoPla(new RechazoPlaPendiente(
                evalPla.RechazoPorResu,
                socio.SocioId,
                evalPla.PersonaId,
                evalPla.FechaOperativa,
                monto,
                evalPla.CodigoSenalPla ?? ValidadorLimites.CodigoSenalRechazoTopeResu,
                $"Depósito de ahorro cuenta {cuenta.NumeroCuenta}: {evalPla.Mensaje}"));

            return Error.Funcional(
                evalPla.CodigoRechazo ?? ValidadorLimites.CodigoErrorTopeResu,
                evalPla.Mensaje);
        }

        if (evalPla.RequiereFormularioLicitud)
        {
            if (comando.FormularioLicitud is null)
            {
                return Error.Funcional(
                    CodigoErrorLicitudRequerida,
                    $"El efectivo acumulado del mes alcanza el umbral de licitud vigente (USD {Dinero.DeCentavos(evalPla.UmbralLicitudVigenteCentavos)}). Registre el formulario de licitud de fondos antes de finalizar el depósito.");
            }

            var validacionLicitud = FormularioLicitud.ValidarDatos(new DatosFormularioLicitud(
                comando.FormularioLicitud.BeneficiarioFinal,
                comando.FormularioLicitud.OrigenFondos,
                comando.FormularioLicitud.DestinoFondos,
                comando.FormularioLicitud.Forma,
                comando.FormularioLicitud.ArchivoId));
            if (validacionLicitud.EsFallo)
            {
                return validacionLicitud.Error;
            }
        }

        var documentoSoporteLimpio = string.IsNullOrWhiteSpace(comando.DocumentoSoporte)
            ? null
            : comando.DocumentoSoporte.Trim();

        var solicitudContab = new SolicitudContabilizacion(
            tipoDepositoId.Value,
            monto,
            $"Depósito en cuenta de ahorro {cuenta.NumeroCuenta}",
            TurnoId: turno.TurnoId,
            SocioId: socio.SocioId,
            DocumentoSoporte: documentoSoporteLimpio,
            FechaContable: fecha,
            AprobadoPor: comando.AprobadoPor,
            SolicitudAprobacionId: comando.SolicitudAprobacionId,
            Partidas:
            [
                new PartidaAContabilizar(
                    monto,
                    Componente: ComponenteContableCapital,
                    ProductoId: productoCtx.Producto.ProductoId,
                    SocioId: socio.SocioId,
                    Referencia: documentoSoporteLimpio),
            ]);

        var contabRes = await _contabilizar.EjecutarEnTransaccion(tx, solicitudContab, ct).ConfigureAwait(false);
        if (contabRes.EsFallo)
        {
            return contabRes.Error;
        }

        var contab = contabRes.Valor;

        Guid? formularioLicitudId = null;
        if (evalPla.RequiereFormularioLicitud)
        {
            var licitudRes = await _controlLavado
                .RegistrarFormularioLicitudEnTransaccion(
                    tx,
                    new RegistrarFormularioLicitudEnTransaccionComando(
                        contab.TransaccionId,
                        evalPla.ContraparteId,
                        fecha,
                        evalPla.EfectivoAcumuladoMesCentavos,
                        comando.FormularioLicitud!),
                    ct)
                .ConfigureAwait(false);
            if (licitudRes.EsFallo)
            {
                return licitudRes.Error;
            }

            formularioLicitudId = licitudRes.Valor.LicitudId;
        }

        var saldoAnterior = cuenta.SaldoContable;
        var componenteId = cuenta.SaldosComponentes.Any(s => s.ComponenteId == productoCtx.Componente.ComponenteId)
            ? productoCtx.Componente.ComponenteId
            : cuenta.SaldosComponentes.Count > 0
                ? cuenta.SaldosComponentes[0].ComponenteId
                : productoCtx.Componente.ComponenteId;

        var movimientoRes = cuenta.Depositar(
            Guid.CreateVersion7(),
            contab.TransaccionId,
            componenteId,
            monto,
            fecha);
        if (movimientoRes.EsFallo)
        {
            return movimientoRes.Error;
        }

        var turnoRegistroRes = turno.Registrar(monto, esIngreso: true);
        if (turnoRegistroRes.EsFallo)
        {
            return turnoRegistroRes.Error;
        }

        await _cuentas.RegistrarDeposito(tx, cuenta, movimientoRes.Valor, ct).ConfigureAwait(false);
        await _cuentas.IncrementarSaldoSistemaTurno(tx, turno.TurnoId, monto, ct).ConfigureAwait(false);

        var dto = new DepositoAhorroDto(
            movimientoRes.Valor.MovimientoId,
            contab.TransaccionId,
            contab.Comprobante,
            contab.AsientoId,
            contab.NumeroAsiento,
            cuenta.CuentaAhorroId,
            cuenta.NumeroCuenta,
            socio.SocioId,
            turno.TurnoId,
            contab.FechaContable,
            monto.Centavos,
            saldoAnterior.Centavos,
            cuenta.SaldoContable.Centavos,
            cuenta.EstadoComoTexto(),
            formularioLicitudId,
            evalPct.Evaluacion.ExcepcionArranqueAplicada,
            evalPct.PorcentajeParticipacionSocioTexto,
            alertas,
            ComprobantePdf: null,
            huellaSolicitud);

        return new SalidaComando<DepositoAhorroDto>(
            contab.TransaccionId.ToString("D", CultureInfo.InvariantCulture),
            dto);
    }

    private async Task<Resultado<TurnoCaja>> ResolverTurnoAbiertoCajeroAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid? turnoIdSolicitado,
        Guid cajeroId,
        DateOnly fechaOperativa,
        CancellationToken ct)
    {
        var turno = turnoIdSolicitado is { } turnoId
            ? await _turnos.ObtenerPorId(tx, turnoId, ct).ConfigureAwait(false)
            : await _turnos.ObtenerTurnoAbiertoPorCajero(tx, cajeroId, ct).ConfigureAwait(false);

        if (turno is null || turno.Estado != EstadoTurno.Abierto)
        {
            return Error.Funcional(
                "E-TES-TURNO-NO-ABIERTO",
                "Debe mantener un turno de caja ABIERTO para registrar depósitos en efectivo (R-01).");
        }

        if (turno.CajeroId != cajeroId)
        {
            return Error.Funcional(
                "E-TES-TURNO-CAJERO-DISTINTO",
                "El turno de caja indicado pertenece a otro cajero.");
        }

        if (turno.Fecha != fechaOperativa)
        {
            return Error.Funcional(
                "E-TES-TURNO-FECHA",
                "El turno de caja abierto no corresponde a la fecha operativa vigente.");
        }

        return turno;
    }

    private static List<AlertaDepositoDto> ConstruirAlertasPrudenciales(EvaluacionDepositoLimite evalPct)
    {
        var alertas = new List<AlertaDepositoDto>();
        if (evalPct.Evaluacion.ExcepcionArranqueAplicada)
        {
            alertas.Add(new AlertaDepositoDto(
                "REPRESENTANTE_LEGAL",
                CodigoAlertaRegimenArranque,
                evalPct.Evaluacion.Mensaje));
            alertas.Add(new AlertaDepositoDto(
                "ORGANO_CONTROL",
                CodigoAlertaRegimenArranque,
                evalPct.Evaluacion.Mensaje));
        }
        else if (evalPct.Evaluacion.Nivel == NivelEvaluacionLimite.AlertaNoventaPorCiento)
        {
            alertas.Add(new AlertaDepositoDto(
                "REPRESENTANTE_LEGAL",
                CodigoAlertaNoventaPorCiento,
                evalPct.Evaluacion.Mensaje));
            alertas.Add(new AlertaDepositoDto(
                "ORGANO_CONTROL",
                CodigoAlertaNoventaPorCiento,
                evalPct.Evaluacion.Mensaje));
        }

        return alertas;
    }

    private async Task RegistrarAlertaSecuencialTrasRechazoAsync(RechazoPlaPendiente rechazo, CancellationToken ct)
    {
        if (rechazo.EsTopeResu)
        {
            await _verificarLimites
                .RegistrarAlertaRechazoTopeResu(
                    rechazo.SocioId,
                    rechazo.FechaOperativa,
                    rechazo.Monto,
                    rechazo.Motivo,
                    comandoId: null,
                    ct)
                .ConfigureAwait(false);
            return;
        }

        var txSecuencial = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
        await _controlLavado
            .RegistrarAlertaRechazoEnSecuencial(
                txSecuencial,
                new RegistrarAlertaRechazoEfectivoComando(
                    rechazo.PersonaId,
                    rechazo.SocioId,
                    rechazo.FechaOperativa,
                    rechazo.Monto.Centavos,
                    rechazo.CodigoSenalPla,
                    rechazo.Motivo,
                    ComandoId: null),
                ct)
            .ConfigureAwait(false);
    }

    private async Task<ComprobanteDepositoDto?> EmitirComprobantePostCommitAsync(
        DepositoAhorroDto datos,
        CancellationToken ct)
    {
        if (_exportadorReporte is null)
        {
            return null;
        }

        var tabla = new TablaReporte(
            Titulo: $"Comprobante de depósito de ahorro {datos.Comprobante}",
            FechaCorte: datos.FechaContable,
            EsPreliminar: false,
            Columnas:
            [
                new ColumnaReporte("Concepto", "Concepto"),
                new ColumnaReporte("Valor", "Valor"),
            ],
            Filas:
            [
                new Dictionary<string, object?> { ["Concepto"] = "Comprobante", ["Valor"] = datos.Comprobante },
                new Dictionary<string, object?> { ["Concepto"] = "Asiento contable", ["Valor"] = datos.NumeroAsiento },
                new Dictionary<string, object?> { ["Concepto"] = "Fecha contable", ["Valor"] = datos.FechaContable },
                new Dictionary<string, object?> { ["Concepto"] = "Cuenta de ahorro", ["Valor"] = datos.NumeroCuenta },
                new Dictionary<string, object?> { ["Concepto"] = "Monto depositado (USD)", ["Valor"] = Dinero.DeCentavos(datos.MontoCentavos) },
                new Dictionary<string, object?> { ["Concepto"] = "Saldo anterior (USD)", ["Valor"] = Dinero.DeCentavos(datos.SaldoAnteriorCentavos) },
                new Dictionary<string, object?> { ["Concepto"] = "Saldo resultante (USD)", ["Valor"] = Dinero.DeCentavos(datos.SaldoResultanteCentavos) },
            ]);

        var archivoRes = await _exportadorReporte.GenerarArchivo(tabla, FormatoSalida.Pdf, ct).ConfigureAwait(false);
        if (archivoRes.EsFallo)
        {
            return null;
        }

        var archivo = archivoRes.Valor;
        return new ComprobanteDepositoDto(
            archivo.NombreArchivo,
            archivo.TipoContenido,
            archivo.Contenido,
            archivo.HuellaSha256);
    }

    private static string CalcularHuellaSolicitud(DepositarAhorroComando comando)
    {
        var carga = new
        {
            comando.CuentaAhorroId,
            NumeroCuenta = string.IsNullOrWhiteSpace(comando.NumeroCuenta) ? null : comando.NumeroCuenta.Trim(),
            comando.MontoCentavos,
            comando.TurnoId,
            Naturaleza = comando.Naturaleza?.Trim().ToUpperInvariant(),
            DocumentoSoporte = string.IsNullOrWhiteSpace(comando.DocumentoSoporte) ? null : comando.DocumentoSoporte.Trim(),
            comando.SolicitudAprobacionId,
            comando.AprobadoPor,
            FormularioLicitud = comando.FormularioLicitud is null
                ? null
                : new
                {
                    BeneficiarioFinal = comando.FormularioLicitud.BeneficiarioFinal?.Trim(),
                    OrigenFondos = comando.FormularioLicitud.OrigenFondos?.Trim(),
                    DestinoFondos = comando.FormularioLicitud.DestinoFondos?.Trim(),
                    Forma = comando.FormularioLicitud.Forma?.Trim().ToUpperInvariant(),
                    comando.FormularioLicitud.ArchivoId,
                },
        };

        var json = JsonSerializer.Serialize(carga);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    private sealed record RechazoPlaPendiente(
        bool EsTopeResu,
        Guid SocioId,
        Guid PersonaId,
        DateOnly FechaOperativa,
        Dinero Monto,
        string CodigoSenalPla,
        string Motivo);

    private sealed class EstrategiaDepositarAhorro(
        ServicioDepositarAhorro propietario,
        DepositarAhorroComando comando,
        Guid cajeroId,
        string huellaSolicitud) : IEstrategiaComandoIdempotente<DepositoAhorroDto>
    {
        public RechazoPlaPendiente? RechazoPlaPendiente { get; private set; }

        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionDepositarAhorro;

        public string EntidadTabla => TablaTransaccion;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => propietario.AutorizarCajeroAsync(tx, cajeroId, ct);

        public Task<Resultado<SalidaComando<DepositoAhorroDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            propietario.EjecutarDepositoEnTransaccionAsync(
                transaccion,
                comando,
                cajeroId,
                huellaSolicitud,
                rechazo => RechazoPlaPendiente = rechazo,
                ct);

        public Resultado<DepositoAhorroDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var previo = existente.Como<DepositoAhorroDto>();
            return string.Equals(previo.HuellaSolicitud, huellaSolicitud, StringComparison.Ordinal)
                ? previo
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con una solicitud de depósito distinta.");
        }
    }
}
