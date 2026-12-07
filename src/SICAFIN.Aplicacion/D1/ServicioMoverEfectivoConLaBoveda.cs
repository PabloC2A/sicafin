using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.CajaYTesoreria;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.CajaYTesoreria;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ContabilidadYNomina;
using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

namespace SICAFIN.Aplicacion.D1;

/// <summary>Comando idempotente para mover efectivo entre la caja de ventanilla y la bóveda (<c>CU-D1.6</c>, <c>SCRUM-49</c>).</summary>
public sealed record MoverEfectivoConLaBovedaComando(
    Guid ComandoId,
    string Sentido,
    long MontoCentavos,
    Guid? TurnoId = null,
    Guid? BovedaId = null,
    string? DocumentoSoporte = null,
    Guid? SolicitudAprobacionId = null,
    Guid? AprobadoPor = null,
    Guid? TipoTransaccionId = null,
    string? CodigoTipoTransaccion = null);

/// <summary>Comprobante PDF emitido tras el <c>COMMIT</c> para firma del cajero y supervisor (<c>CU-D1.6</c> paso 5).</summary>
public sealed record ComprobanteMovimientoBovedaDto(
    string NombreArchivo,
    string TipoContenido,
    byte[] Contenido,
    string HuellaSha256);

/// <summary>Resultado confirmado del movimiento de efectivo con la bóveda o solicitud pendiente de doble firma (<c>CU-D1.6</c>, <c>SCRUM-49</c>).</summary>
public sealed record MovimientoBovedaDto(
    bool PendienteDobleFirma,
    Guid? SolicitudAprobacionId,
    Guid? IntencionFinancieraId,
    Guid? TransaccionId,
    string? Comprobante,
    Guid? AsientoId,
    string? NumeroAsiento,
    Guid TurnoId,
    Guid CajaId,
    Guid? BovedaId,
    Guid TipoTransaccionId,
    string CodigoTipoTransaccion,
    string Sentido,
    DateOnly FechaContable,
    long MontoCentavos,
    long SaldoTurnoAnteriorCentavos,
    long SaldoTurnoResultanteCentavos,
    long LimiteEfectivoCajaCentavos,
    Guid CajeroId,
    Guid? SupervisorAprobadorId,
    ComprobanteMovimientoBovedaDto? ComprobantePdf,
    string HuellaSolicitud);

/// <summary>
/// Caso de uso <c>CU-D1.6 Mover efectivo con la bóveda</c> (<c>SD-D1.6</c>, <c>SCRUM-49</c>):
/// exige turno <c>ABIERTO</c> del cajero (<c>R-01</c>), valida límite de efectivo de la caja en
/// dotaciones (<c>CA-2</c>) y disponibilidad en devoluciones, gestiona doble firma con intención
/// inmutable (<c>R-03</c>, <c>aud_intencion_financiera</c> + <c>aud_solicitud_aprobacion</c>),
/// contabiliza atómicamente con <c>Contabilizar</c> (<c>SD-C1</c>), actualiza <c>tes_turno_caja</c>
/// y emite el comprobante PDF tras el <c>COMMIT</c>.
/// </summary>
public sealed class ServicioMoverEfectivoConLaBoveda
{
    /// <summary>Permiso funcional requerido en <c>aud_rol_permiso</c> para mover efectivo con la bóveda (<c>SCRUM-49</c>).</summary>
    public const string PermisoMoverEfectivo = "d1.mover_efectivo_con_la_boveda";

    /// <summary>Nombre estable de la operación idempotente en <c>aud_comando_procesado</c> y <c>aud_solicitud_aprobacion</c>.</summary>
    public const string OperacionMoverEfectivo = "D1.MoverEfectivoConLaBoveda";

    /// <summary>Código de parámetro normativo opcional para umbral de doble firma en movimientos con bóveda.</summary>
    public const string CodigoParametroMontoDobleFirma = "MONTO_DOBLE_FIRMA_BOVEDA";

    private const string RolCajero = "CAJERO";
    private const string TablaTransaccion = "tes_transaccion";
    private const string CodigoErrorIntencionDistinta = "E-AUD-INTENCION-DISTINTA";

    private static readonly string[] CodigosPorDefectoDotacion =
        ["DOTACION_BOVEDA", "MOVIMIENTO_BOVEDA", "ORDEN_INGRESO"];

    private static readonly string[] CodigosPorDefectoDevolucion =
        ["DEVOLUCION_BOVEDA", "MOVIMIENTO_BOVEDA", "EGRESO_GASTO"];

    private static readonly JsonSerializerOptions OpcionesJsonCanonico = new()
    {
        WriteIndented = false,
    };

    private readonly EjecutorComandoIdempotente _ejecutor;
    private readonly ISesion _sesion;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly IUsuarioAccesoRepositorio _usuarios;
    private readonly ICajaRepositorio _cajas;
    private readonly ITurnoCajaRepositorio _turnos;
    private readonly IMovimientoBovedaRepositorio _bovedas;
    private readonly IParametrosVigentes _parametrosVigentes;
    private readonly Contabilizar _contabilizar;
    private readonly TimeProvider _reloj;
    private readonly IExportadorReporte? _exportadorReporte;

    /// <summary>Inicializa el servicio transaccional de movimiento de efectivo entre ventanilla y bóveda (<c>CU-D1.6</c>).</summary>
    public ServicioMoverEfectivoConLaBoveda(
        EjecutorComandoIdempotente ejecutor,
        ISesion sesion,
        ISesionUsuarioRepositorio sesiones,
        IUsuarioAccesoRepositorio usuarios,
        ICajaRepositorio cajas,
        ITurnoCajaRepositorio turnos,
        IMovimientoBovedaRepositorio bovedas,
        IParametrosVigentes parametrosVigentes,
        Contabilizar contabilizar,
        TimeProvider? reloj = null,
        IExportadorReporte? exportadorReporte = null)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(cajas);
        ArgumentNullException.ThrowIfNull(turnos);
        ArgumentNullException.ThrowIfNull(bovedas);
        ArgumentNullException.ThrowIfNull(parametrosVigentes);
        ArgumentNullException.ThrowIfNull(contabilizar);

        _ejecutor = ejecutor;
        _sesion = sesion;
        _sesiones = sesiones;
        _usuarios = usuarios;
        _cajas = cajas;
        _turnos = turnos;
        _bovedas = bovedas;
        _parametrosVigentes = parametrosVigentes;
        _contabilizar = contabilizar;
        _reloj = reloj ?? TimeProvider.System;
        _exportadorReporte = exportadorReporte;
    }

    /// <summary>
    /// Ejecuta el movimiento de efectivo con la bóveda en una sola unidad de trabajo
    /// (<c>BEGIN IMMEDIATE … COMMIT</c>) y emite el comprobante PDF tras el <c>COMMIT</c>.
    /// </summary>
    public async Task<RespuestaAplicacion<MovimientoBovedaDto>> MoverEfectivo(
        MoverEfectivoConLaBovedaComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<MovimientoBovedaDto>(actor.Error.Codigo, actor.Error.Mensaje);
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<MovimientoBovedaDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio.");
        }

        var validacionEntrada = ValidarEntrada(comando);
        if (validacionEntrada.EsFallo)
        {
            return RespuestaAplicacion.Fallo<MovimientoBovedaDto>(
                validacionEntrada.Error.Codigo,
                validacionEntrada.Error.Mensaje);
        }

        var sentido = validacionEntrada.Valor;
        var huellaSolicitud = CalcularHuellaSolicitud(comando, sentido);
        var estrategia = new EstrategiaMoverEfectivo(this, comando, sentido, actor.Valor, huellaSolicitud);
        var respuesta = await _ejecutor.EjecutarParaServicio(estrategia, ct).ConfigureAwait(false);

        if (respuesta.EsFallo)
        {
            return respuesta;
        }

        var datos = respuesta.Datos!;
        if (datos.PendienteDobleFirma)
        {
            return respuesta;
        }

        var comprobante = await EmitirComprobantePostCommitAsync(datos, ct).ConfigureAwait(false);
        return comprobante is null
            ? respuesta
            : RespuestaAplicacion.Exito(datos with { ComprobantePdf = comprobante });
    }

    private static Resultado<SentidoMovimientoBoveda> ValidarEntrada(MoverEfectivoConLaBovedaComando comando)
    {
        var sentido = MovimientoBoveda.ParsearSentido(comando.Sentido);
        if (sentido.EsFallo)
        {
            return sentido.Error;
        }

        if (comando.MontoCentavos <= 0 || comando.MontoCentavos > Caja.MontoMaximoCentavos)
        {
            return Error.Funcional(
                MovimientoBoveda.CodigoMontoInvalido,
                "El monto del movimiento con bóveda debe ser mayor que cero y no superar el máximo permitido.");
        }

        if (comando.TurnoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-TES-TURNO-ID-INVALIDO",
                "El identificador del turno de caja no es válido.");
        }

        if (comando.BovedaId == Guid.Empty)
        {
            return Error.Funcional(
                "E-TES-BOVEDA-ID-INVALIDO",
                "El identificador de la bóveda no es válido.");
        }

        if (comando.TipoTransaccionId == Guid.Empty)
        {
            return Error.Funcional(
                "E-TES-TIPO-ID-INVALIDO",
                "El identificador del tipo de transacción no es válido.");
        }

        if (comando.SolicitudAprobacionId == Guid.Empty)
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "El identificador de la solicitud de aprobación no es válido.");
        }

        if (comando.AprobadoPor == Guid.Empty)
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "El identificador del aprobador no es válido.");
        }

        return sentido.Valor;
    }

    private Resultado<Guid> ValidarSesionBasica() =>
        !_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { Version: 7 } actorId || _sesion.SesionId is not { Version: 7 }
            ? Error.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión de usuario autenticada para mover efectivo con la bóveda.")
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
            || !rolesYPermisos.Permisos.Contains(PermisoMoverEfectivo, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un cajero activo con el permiso d1.mover_efectivo_con_la_boveda puede mover efectivo con la bóveda.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<MovimientoBovedaDto>>> EjecutarMovimientoEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        MoverEfectivoConLaBovedaComando comando,
        SentidoMovimientoBoveda sentido,
        Guid cajeroId,
        string huellaSolicitud,
        CancellationToken ct)
    {
        var fechaOperativa = await _usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (fechaOperativa is not { } fecha)
        {
            return Error.Funcional(
                CodigosError.Reg013,
                "No existe una fecha operativa abierta para mover efectivo con la bóveda.");
        }

        var umbralParamRes = await ObtenerUmbralDobleFirmaParametricoAsync(fecha, ct).ConfigureAwait(false);
        if (umbralParamRes.EsFallo)
        {
            return umbralParamRes.Error;
        }

        var turnoRes = await ResolverTurnoAbiertoCajeroAsync(tx, comando.TurnoId, cajeroId, fecha, ct).ConfigureAwait(false);
        if (turnoRes.EsFallo)
        {
            return turnoRes.Error;
        }

        var turno = turnoRes.Valor;
        var cajaVentanilla = await _cajas.ObtenerPorId(tx, turno.CajaId, ct).ConfigureAwait(false);
        if (cajaVentanilla is null)
        {
            return Error.Funcional(
                "E-TES-TURNO-CAJA-NO-ENCONTRADA",
                "La caja de ventanilla asociada al turno no existe.");
        }

        Caja? cajaBoveda = null;
        if (comando.BovedaId is { } bovedaId)
        {
            cajaBoveda = await _cajas.ObtenerPorId(tx, bovedaId, ct).ConfigureAwait(false);
            if (cajaBoveda is null)
            {
                return Error.Funcional(
                    "E-TES-BOVEDA-NO-ENCONTRADA",
                    "La caja de bóveda indicada no existe.");
            }
        }
        else
        {
            cajaBoveda = await _bovedas.ObtenerCajaFondoPorOficina(tx, cajaVentanilla.OficinaId, ct).ConfigureAwait(false);
        }

        var monto = Dinero.DeCentavos(comando.MontoCentavos);
        var validacionDominio = MovimientoBoveda.ValidarMovimiento(cajaVentanilla, turno, sentido, monto, cajaBoveda);
        if (validacionDominio.EsFallo)
        {
            return validacionDominio.Error;
        }

        var tipoRes = await ResolverTipoTransaccionAsync(tx, comando, sentido, ct).ConfigureAwait(false);
        if (tipoRes.EsFallo)
        {
            return tipoRes.Error;
        }

        var tipo = tipoRes.Valor;
        if (!tipo.PermitidaNorma)
        {
            return Error.Funcional(
                CodigosError.Tes010,
                "Este tipo de operación no está permitido por la normativa vigente (JPRF Art. 316).");
        }

        if (!tipo.AfectaEfectivo)
        {
            return Error.Funcional(
                "E-TES-TIPO-SIN-EFECTIVO",
                "El tipo de transacción para mover efectivo con la bóveda debe afectar efectivo.");
        }

        var sentidoTexto = MovimientoBoveda.FormatearSentido(sentido);
        var bovedaEfectivaId = cajaBoveda?.CajaId;
        var (payloadIntencionJson, huellaIntencion) = ConstruirIntencionFinancieraCanon(
            cajaVentanilla.CajaId,
            tipo.TipoId,
            bovedaEfectivaId,
            sentidoTexto,
            monto.Centavos,
            turno.TurnoId,
            fecha,
            cajeroId);

        var requiereDobleFirma = MovimientoBoveda.RequiereDobleFirma(tipo, monto, umbralParamRes.Valor);
        Guid? aprobadorEfectivo = comando.AprobadoPor;

        if (requiereDobleFirma && comando.SolicitudAprobacionId is null)
        {
            var intencionId = Guid.CreateVersion7();
            var solicitudId = Guid.CreateVersion7();
            var ahoraUtc = _reloj.GetUtcNow();

            await _bovedas
                .RegistrarIntencionYSolicitudAprobacion(
                    tx,
                    new IntencionFinancieraBovedaEntrada(
                        intencionId,
                        Version: 1,
                        OperacionMoverEfectivo,
                        cajaVentanilla.CajaId,
                        tipo.TipoId,
                        monto.Centavos,
                        turno.TurnoId,
                        fecha,
                        cajeroId,
                        payloadIntencionJson,
                        huellaIntencion,
                        ahoraUtc),
                    new SolicitudAprobacionBovedaEntrada(
                        solicitudId,
                        OperacionMoverEfectivo,
                        TablaTransaccion,
                        turno.TurnoId.ToString("D"),
                        cajeroId,
                        ahoraUtc,
                        intencionId),
                    ct)
                .ConfigureAwait(false);

            var pendienteDto = new MovimientoBovedaDto(
                PendienteDobleFirma: true,
                SolicitudAprobacionId: solicitudId,
                IntencionFinancieraId: intencionId,
                TransaccionId: null,
                Comprobante: null,
                AsientoId: null,
                NumeroAsiento: null,
                TurnoId: turno.TurnoId,
                CajaId: cajaVentanilla.CajaId,
                BovedaId: bovedaEfectivaId,
                TipoTransaccionId: tipo.TipoId,
                CodigoTipoTransaccion: tipo.Codigo,
                Sentido: sentidoTexto,
                FechaContable: fecha,
                MontoCentavos: monto.Centavos,
                SaldoTurnoAnteriorCentavos: turno.SaldoSistema.Centavos,
                SaldoTurnoResultanteCentavos: turno.SaldoSistema.Centavos,
                LimiteEfectivoCajaCentavos: cajaVentanilla.LimiteEfectivo.Centavos,
                CajeroId: cajeroId,
                SupervisorAprobadorId: null,
                ComprobantePdf: null,
                HuellaSolicitud: huellaSolicitud);

            return new SalidaComando<MovimientoBovedaDto>(
                solicitudId.ToString("D", CultureInfo.InvariantCulture),
                pendienteDto);
        }

        if (comando.SolicitudAprobacionId is { } solicitudAprobacionId)
        {
            var validacionSolicitud = await ValidarSolicitudAprobacionAsync(
                tx,
                solicitudAprobacionId,
                cajeroId,
                comando.AprobadoPor,
                cajaVentanilla.CajaId,
                tipo.TipoId,
                monto.Centavos,
                turno.TurnoId,
                fecha,
                huellaIntencion,
                ct).ConfigureAwait(false);
            if (validacionSolicitud.EsFallo)
            {
                return validacionSolicitud.Error;
            }

            aprobadorEfectivo = validacionSolicitud.Valor;
        }

        var documentoSoporteLimpio = string.IsNullOrWhiteSpace(comando.DocumentoSoporte)
            ? null
            : comando.DocumentoSoporte.Trim();

        var glosa = sentido == SentidoMovimientoBoveda.Dotacion
            ? $"Dotación de efectivo desde bóveda a caja {cajaVentanilla.CajaId:D}"
            : $"Devolución de efectivo desde caja {cajaVentanilla.CajaId:D} hacia bóveda";

        var solicitudContab = new SolicitudContabilizacion(
            tipo.TipoId,
            monto,
            glosa,
            TurnoId: turno.TurnoId,
            DocumentoSoporte: documentoSoporteLimpio,
            FechaContable: fecha,
            AprobadoPor: aprobadorEfectivo,
            SolicitudAprobacionId: comando.SolicitudAprobacionId,
            Partidas:
            [
                new PartidaAContabilizar(
                    monto,
                    Referencia: documentoSoporteLimpio ?? bovedaEfectivaId?.ToString("D") ?? turno.TurnoId.ToString("D")),
            ]);

        var contabRes = await _contabilizar.EjecutarEnTransaccion(tx, solicitudContab, ct).ConfigureAwait(false);
        if (contabRes.EsFallo)
        {
            return contabRes.Error;
        }

        var contab = contabRes.Valor;
        var saldoAnterior = turno.SaldoSistema;
        var esDotacion = sentido == SentidoMovimientoBoveda.Dotacion;

        var turnoRegistroRes = turno.Registrar(monto, esIngreso: esDotacion);
        if (turnoRegistroRes.EsFallo)
        {
            return turnoRegistroRes.Error;
        }

        var deltaCentavos = esDotacion ? monto.Centavos : -monto.Centavos;
        var actualizado = await _bovedas.ActualizarSaldoSistemaTurno(tx, turno.TurnoId, deltaCentavos, ct).ConfigureAwait(false);
        if (!actualizado)
        {
            return Error.Funcional(
                "E-TES-TURNO-NO-ABIERTO",
                "El turno de caja cambió de estado o no dispone de saldo suficiente antes de confirmar el movimiento.");
        }

        var dto = new MovimientoBovedaDto(
            PendienteDobleFirma: false,
            SolicitudAprobacionId: comando.SolicitudAprobacionId,
            IntencionFinancieraId: null,
            TransaccionId: contab.TransaccionId,
            Comprobante: contab.Comprobante,
            AsientoId: contab.AsientoId,
            NumeroAsiento: contab.NumeroAsiento,
            TurnoId: turno.TurnoId,
            CajaId: cajaVentanilla.CajaId,
            BovedaId: bovedaEfectivaId,
            TipoTransaccionId: tipo.TipoId,
            CodigoTipoTransaccion: tipo.Codigo,
            Sentido: sentidoTexto,
            FechaContable: contab.FechaContable,
            MontoCentavos: monto.Centavos,
            SaldoTurnoAnteriorCentavos: saldoAnterior.Centavos,
            SaldoTurnoResultanteCentavos: turno.SaldoSistema.Centavos,
            LimiteEfectivoCajaCentavos: cajaVentanilla.LimiteEfectivo.Centavos,
            CajeroId: cajeroId,
            SupervisorAprobadorId: aprobadorEfectivo,
            ComprobantePdf: null,
            HuellaSolicitud: huellaSolicitud);

        return new SalidaComando<MovimientoBovedaDto>(
            contab.TransaccionId.ToString("D", CultureInfo.InvariantCulture),
            dto);
    }

    private async Task<Resultado<Dinero?>> ObtenerUmbralDobleFirmaParametricoAsync(DateOnly fecha, CancellationToken ct)
    {
        var parametro = await _parametrosVigentes.ObtenerVigente(CodigoParametroMontoDobleFirma, fecha, ct).ConfigureAwait(false);
        if (parametro is null)
        {
            return Resultado<Dinero?>.Exito(null);
        }

        if (!string.Equals(parametro.Unidad, "USD_CENTAVOS", StringComparison.Ordinal))
        {
            return Error.Tecnico(
                "E-REG-UNIDAD-PARAMETRO",
                $"El parámetro normativo «{CodigoParametroMontoDobleFirma}» registra una unidad incompatible ({parametro.Unidad}).");
        }

        return Resultado<Dinero?>.Exito(Dinero.DeCentavos(parametro.Valor));
    }

    private async Task<Resultado<TipoTransaccionDatos>> ResolverTipoTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        MoverEfectivoConLaBovedaComando comando,
        SentidoMovimientoBoveda sentido,
        CancellationToken ct)
    {
        if (comando.TipoTransaccionId is { } tipoId)
        {
            var porId = await _bovedas.ObtenerTipoTransaccionPorId(tx, tipoId, ct).ConfigureAwait(false);
            return porId is null
                ? Error.Tecnico("E-TES-TIPO-NO-CONFIGURADO", "El tipo de transacción indicado no existe en tes_tipo_transaccion.")
                : porId;
        }

        if (!string.IsNullOrWhiteSpace(comando.CodigoTipoTransaccion))
        {
            var codigo = comando.CodigoTipoTransaccion.Trim().ToUpperInvariant();
            var porCodigo = await _bovedas.ObtenerTipoTransaccionPorCodigo(tx, codigo, ct).ConfigureAwait(false);
            return porCodigo is null
                ? Error.Tecnico("E-TES-TIPO-NO-CONFIGURADO", $"No existe el tipo de transacción {codigo} configurado en tes_tipo_transaccion.")
                : porCodigo;
        }

        var candidatos = sentido == SentidoMovimientoBoveda.Dotacion
            ? CodigosPorDefectoDotacion
            : CodigosPorDefectoDevolucion;

        foreach (var codigo in candidatos)
        {
            var encontrado = await _bovedas.ObtenerTipoTransaccionPorCodigo(tx, codigo, ct).ConfigureAwait(false);
            if (encontrado is not null)
            {
                return encontrado;
            }
        }

        return Error.Tecnico(
            "E-TES-TIPO-NO-CONFIGURADO",
            "No existe un tipo de transacción configurado para movimientos de efectivo con la bóveda.");
    }

    private async Task<Resultado<Guid>> ValidarSolicitudAprobacionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid solicitudAprobacionId,
        Guid cajeroId,
        Guid? aprobadoPorExplicito,
        Guid cajaVentanillaId,
        Guid tipoTransaccionId,
        long montoCentavos,
        Guid turnoId,
        DateOnly fechaOperativa,
        string huellaIntencion,
        CancellationToken ct)
    {
        var solicitud = await _bovedas
            .ObtenerSolicitudAprobacion(tx, solicitudAprobacionId, ct)
            .ConfigureAwait(false);
        if (solicitud is null)
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación indicada no existe.");
        }

        if (!string.Equals(solicitud.Operacion, OperacionMoverEfectivo, StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorIntencionDistinta,
                "La solicitud de aprobación corresponde a una operación distinta al movimiento de efectivo con bóveda.");
        }

        if (string.Equals(solicitud.Estado, "RECHAZADA", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación fue rechazada por el supervisor; no se puede ejecutar el movimiento.");
        }

        if (!string.Equals(solicitud.Estado, "APROBADA", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación aún se encuentra pendiente de resolución del supervisor.");
        }

        if (solicitud.SolicitanteId != cajeroId)
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación pertenece a otro cajero solicitante.");
        }

        if (solicitud.AprobadorId is not { } aprobadorId || aprobadorId == cajeroId)
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación requiere un aprobador distinto del cajero solicitante.");
        }

        if (aprobadoPorExplicito is { } explicito && explicito != aprobadorId)
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "El aprobador indicado no coincide con el supervisor que aprobó la solicitud.");
        }

        if (solicitud.Consumida)
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación ya fue consumida por una transacción previa.");
        }

        if (solicitud.IntencionFinancieraId is null
            || !string.Equals(solicitud.TipoOperacionIntencion, OperacionMoverEfectivo, StringComparison.Ordinal)
            || solicitud.CajaVentanillaIdIntencion != cajaVentanillaId
            || solicitud.TipoTransaccionIdIntencion != tipoTransaccionId
            || solicitud.MontoCentavosIntencion != montoCentavos
            || solicitud.TurnoIdIntencion != turnoId
            || solicitud.FechaOperativaIntencion != fechaOperativa
            || solicitud.SolicitanteIdIntencion != cajeroId
            || !string.Equals(solicitud.HuellaIntencion, huellaIntencion, StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorIntencionDistinta,
                "Los parámetros del movimiento (sentido, bóveda, monto, turno o fecha) no coinciden con la intención aprobada; genere una nueva solicitud de doble firma.");
        }

        return aprobadorId;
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
                "Debe mantener un turno de caja ABIERTO para mover efectivo con la bóveda (R-01).");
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

    private async Task<ComprobanteMovimientoBovedaDto?> EmitirComprobantePostCommitAsync(
        MovimientoBovedaDto datos,
        CancellationToken ct)
    {
        if (_exportadorReporte is null)
        {
            return null;
        }

        var tabla = new TablaReporte(
            Titulo: $"Comprobante de movimiento con bóveda {datos.Comprobante}",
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
                new Dictionary<string, object?> { ["Concepto"] = "Sentido", ["Valor"] = datos.Sentido },
                new Dictionary<string, object?> { ["Concepto"] = "Caja ventanilla", ["Valor"] = datos.CajaId.ToString("D") },
                new Dictionary<string, object?> { ["Concepto"] = "Bóveda", ["Valor"] = datos.BovedaId?.ToString("D") ?? "No especificada" },
                new Dictionary<string, object?> { ["Concepto"] = "Monto movido (USD)", ["Valor"] = Dinero.DeCentavos(datos.MontoCentavos) },
                new Dictionary<string, object?> { ["Concepto"] = "Saldo turno anterior (USD)", ["Valor"] = Dinero.DeCentavos(datos.SaldoTurnoAnteriorCentavos) },
                new Dictionary<string, object?> { ["Concepto"] = "Saldo turno resultante (USD)", ["Valor"] = Dinero.DeCentavos(datos.SaldoTurnoResultanteCentavos) },
                new Dictionary<string, object?> { ["Concepto"] = "Firma cajero", ["Valor"] = datos.CajeroId.ToString("D") },
                new Dictionary<string, object?> { ["Concepto"] = "Firma supervisor", ["Valor"] = datos.SupervisorAprobadorId?.ToString("D") ?? "Pendiente de firma física" },
            ]);

        var archivoRes = await _exportadorReporte.GenerarArchivo(tabla, FormatoSalida.Pdf, ct).ConfigureAwait(false);
        if (archivoRes.EsFallo)
        {
            return null;
        }

        var archivo = archivoRes.Valor;
        return new ComprobanteMovimientoBovedaDto(
            archivo.NombreArchivo,
            archivo.TipoContenido,
            archivo.Contenido,
            archivo.HuellaSha256);
    }

    private static (string PayloadJson, string HuellaSha256) ConstruirIntencionFinancieraCanon(
        Guid cajaVentanillaId,
        Guid tipoTransaccionId,
        Guid? bovedaId,
        string sentido,
        long montoCentavos,
        Guid turnoId,
        DateOnly fechaOperativa,
        Guid solicitanteId)
    {
        var carga = new
        {
            version = 1,
            tipoOperacion = OperacionMoverEfectivo,
            cajaVentanillaId = cajaVentanillaId.ToString("D"),
            tipoTransaccionId = tipoTransaccionId.ToString("D"),
            bovedaId = bovedaId?.ToString("D"),
            sentido,
            montoCentavos,
            turnoId = turnoId.ToString("D"),
            fechaOperativa = fechaOperativa.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            solicitanteId = solicitanteId.ToString("D"),
        };

        var json = JsonSerializer.Serialize(carga, OpcionesJsonCanonico);
        var huella = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
        return (json, huella);
    }

    private static string CalcularHuellaSolicitud(
        MoverEfectivoConLaBovedaComando comando,
        SentidoMovimientoBoveda sentido)
    {
        var carga = new
        {
            Sentido = MovimientoBoveda.FormatearSentido(sentido),
            comando.MontoCentavos,
            comando.TurnoId,
            comando.BovedaId,
            DocumentoSoporte = string.IsNullOrWhiteSpace(comando.DocumentoSoporte) ? null : comando.DocumentoSoporte.Trim(),
            comando.SolicitudAprobacionId,
            comando.AprobadoPor,
            comando.TipoTransaccionId,
            CodigoTipoTransaccion = string.IsNullOrWhiteSpace(comando.CodigoTipoTransaccion)
                ? null
                : comando.CodigoTipoTransaccion.Trim().ToUpperInvariant(),
        };

        var json = JsonSerializer.Serialize(carga, OpcionesJsonCanonico);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    private sealed class EstrategiaMoverEfectivo(
        ServicioMoverEfectivoConLaBoveda propietario,
        MoverEfectivoConLaBovedaComando comando,
        SentidoMovimientoBoveda sentido,
        Guid cajeroId,
        string huellaSolicitud) : IEstrategiaComandoIdempotente<MovimientoBovedaDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionMoverEfectivo;

        public string EntidadTabla => TablaTransaccion;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => propietario.AutorizarCajeroAsync(tx, cajeroId, ct);

        public Task<Resultado<SalidaComando<MovimientoBovedaDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            propietario.EjecutarMovimientoEnTransaccionAsync(
                transaccion,
                comando,
                sentido,
                cajeroId,
                huellaSolicitud,
                ct);

        public Resultado<MovimientoBovedaDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var previo = existente.Como<MovimientoBovedaDto>();
            return string.Equals(previo.HuellaSolicitud, huellaSolicitud, StringComparison.Ordinal)
                ? previo
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con una solicitud de movimiento con bóveda distinta.");
        }
    }
}
