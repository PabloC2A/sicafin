using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D11;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.CajaYTesoreria;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Dominio.CajaYTesoreria;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ContabilidadYNomina;
using SICAFIN.Dominio.PersonasSociosYOrganos;
using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;
using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

namespace SICAFIN.Aplicacion.D1;

/// <summary>Consulta de cargos pendientes de un socio previa al cobro en caja (<c>CU-D1.5</c> pasos 1-2).</summary>
public sealed record ConsultarCargosSocioConsulta(
    Guid? SocioId = null,
    string? NumeroSocio = null,
    string? Identificacion = null);

/// <summary>Detalle de un cargo pendiente del socio expuesto sin tipos de dominio (<c>CU-D1.5</c>).</summary>
public sealed record CargoPendienteSocioDto(
    Guid CargoSocioId,
    Guid ConceptoId,
    string CodigoConcepto,
    string TipoValor,
    Guid? SesionId,
    DateOnly Fecha,
    long ValorCentavos,
    long PagadoCentavos,
    long SaldoPendienteCentavos,
    string Estado,
    Guid? ResolucionId);

/// <summary>Proyección del socio y sus cargos pendientes por cobrar (<c>CU-D1.5</c>).</summary>
public sealed record CargosSocioConsultaDto(
    Guid SocioId,
    Guid PersonaId,
    string NumeroSocio,
    string Identificacion,
    string NombreTitular,
    string EstadoSocio,
    IReadOnlyList<CargoPendienteSocioDto> Cargos);

/// <summary>Comando idempotente para cobrar total o parcialmente un cargo del socio (<c>CU-D1.5</c>, <c>SCRUM-56</c>).</summary>
public sealed record CobrarCargoDelSocioComando(
    Guid ComandoId,
    Guid CargoSocioId,
    long MontoCentavos,
    Guid? TurnoId = null,
    string? DocumentoSoporte = null,
    Guid? SolicitudAprobacionId = null,
    Guid? AprobadoPor = null,
    DatosFormularioLicitudEntrada? FormularioLicitud = null,
    string? CodigoTipoTransaccion = null);

/// <summary>Comprobante PDF emitido tras el <c>COMMIT</c> mediante <c>SD-C4</c> (<c>SCRUM-56</c>).</summary>
public sealed record ComprobanteCobroCargoDto(
    string NombreArchivo,
    string TipoContenido,
    byte[] Contenido,
    string HuellaSha256);

/// <summary>Resultado confirmado del cobro de cargo al socio o solicitud pendiente de doble firma (<c>CU-D1.5</c>, <c>SCRUM-56</c>).</summary>
public sealed record CobroCargoSocioDto(
    bool PendienteDobleFirma,
    Guid? SolicitudAprobacionId,
    Guid? IntencionFinancieraId,
    Guid? TransaccionId,
    string? Comprobante,
    Guid? AsientoId,
    string? NumeroAsiento,
    Guid CargoSocioId,
    Guid SocioId,
    Guid ConceptoId,
    string CodigoConcepto,
    Guid TurnoId,
    DateOnly FechaContable,
    long MontoCobradoCentavos,
    long ValorCargoCentavos,
    long PagadoAnteriorCentavos,
    long PagadoResultanteCentavos,
    long SaldoPendienteResultanteCentavos,
    string EstadoCargoResultante,
    Guid? FormularioLicitudId,
    ComprobanteCobroCargoDto? ComprobantePdf,
    string HuellaSolicitud);

/// <summary>
/// Caso de uso <c>CU-D1.5 Cobrar cargo del socio</c> (<c>SD-D1.5</c>, <c>SCRUM-56</c>):
/// consulta cargos pendientes aprobados por resolución, exige turno <c>ABIERTO</c> del cajero (<c>R-01</c>),
/// controla <c>EFECTIVO_MAXIMO</c> y <c>UMBRAL_LICITUD</c> desde <see cref="IParametrosVigentes"/> (<c>SD-C2</c>),
/// gestiona doble firma con intención inmutable (<c>R-03</c>), contabiliza atómicamente con <c>Contabilizar</c>
/// (<c>SD-C1</c>), aplica el pago total o parcial sobre <c>per_cargo_socio</c> (<c>ES-20</c>), actualiza el turno
/// y emite el comprobante PDF tras el <c>COMMIT</c>.
/// </summary>
public sealed class ServicioCobrarCargoDelSocio
{
    /// <summary>Permiso funcional requerido en <c>aud_rol_permiso</c> para cobrar cargos del socio (<c>SCRUM-56</c>).</summary>
    public const string PermisoCobrarCargo = "d1.cobrar_cargo_del_socio";

    /// <summary>Nombre estable de la operación idempotente en <c>aud_comando_procesado</c> y <c>aud_solicitud_aprobacion</c>.</summary>
    public const string OperacionCobrarCargo = "D1.CobrarCargoDelSocio";

    /// <summary>Código canónico del tipo de transacción en <c>tes_tipo_transaccion</c> para cuotas y cargos de socios.</summary>
    public const string CodigoTipoTransaccionPorDefecto = "CUOTA_SOCIO";

    private const string RolCajero = "CAJERO";
    private const string TablaTransaccion = "tes_transaccion";
    private const string CodigoErrorLicitudRequerida = "E-PLA-LICITUD-REQUERIDA";
    private const string CodigoErrorIntencionDistinta = "E-AUD-INTENCION-DISTINTA";

    private static readonly JsonSerializerOptions OpcionesJsonCanonico = new()
    {
        WriteIndented = false,
    };

    private readonly EjecutorComandoIdempotente _ejecutor;
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly ISesion _sesion;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly IUsuarioAccesoRepositorio _usuarios;
    private readonly ITurnoCajaRepositorio _turnos;
    private readonly ISocioRepositorio _socios;
    private readonly ICobroCargoSocioRepositorio _cobros;
    private readonly IParametrosVigentes _parametrosVigentes;
    private readonly Contabilizar _contabilizar;
    private readonly ServicioControlLavadoEnEfectivo _controlLavado;
    private readonly ITraductorErrores _traductorErrores;
    private readonly TimeProvider _reloj;
    private readonly IExportadorReporte? _exportadorReporte;

    /// <summary>Inicializa el servicio transaccional de cobro de cargos del socio en ventanilla (<c>CU-D1.5</c>).</summary>
    public ServicioCobrarCargoDelSocio(
        EjecutorComandoIdempotente ejecutor,
        IUnidadDeTrabajo unidadDeTrabajo,
        ISesion sesion,
        ISesionUsuarioRepositorio sesiones,
        IUsuarioAccesoRepositorio usuarios,
        ITurnoCajaRepositorio turnos,
        ISocioRepositorio socios,
        ICobroCargoSocioRepositorio cobros,
        IParametrosVigentes parametrosVigentes,
        Contabilizar contabilizar,
        ServicioControlLavadoEnEfectivo controlLavado,
        ITraductorErrores traductorErrores,
        TimeProvider? reloj = null,
        IExportadorReporte? exportadorReporte = null)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(turnos);
        ArgumentNullException.ThrowIfNull(socios);
        ArgumentNullException.ThrowIfNull(cobros);
        ArgumentNullException.ThrowIfNull(parametrosVigentes);
        ArgumentNullException.ThrowIfNull(contabilizar);
        ArgumentNullException.ThrowIfNull(controlLavado);
        ArgumentNullException.ThrowIfNull(traductorErrores);

        _ejecutor = ejecutor;
        _unidadDeTrabajo = unidadDeTrabajo;
        _sesion = sesion;
        _sesiones = sesiones;
        _usuarios = usuarios;
        _turnos = turnos;
        _socios = socios;
        _cobros = cobros;
        _parametrosVigentes = parametrosVigentes;
        _contabilizar = contabilizar;
        _controlLavado = controlLavado;
        _traductorErrores = traductorErrores;
        _reloj = reloj ?? TimeProvider.System;
        _exportadorReporte = exportadorReporte;
    }

    /// <summary>Consulta los cargos pendientes aprobados por resolución de un socio (<c>CU-D1.5</c> pasos 1-2).</summary>
    public async Task<RespuestaAplicacion<CargosSocioConsultaDto>> ConsultarCargos(
        ConsultarCargosSocioConsulta consulta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(consulta);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<CargosSocioConsultaDto>(actor.Error.Codigo, actor.Error.Mensaje);
        }

        if ((consulta.SocioId is null || consulta.SocioId == Guid.Empty)
            && string.IsNullOrWhiteSpace(consulta.NumeroSocio)
            && string.IsNullOrWhiteSpace(consulta.Identificacion))
        {
            return RespuestaAplicacion.Fallo<CargosSocioConsultaDto>(
                "E-GOB-SOCIO-REQUERIDO",
                "Indique el identificador, número de socio o identificación para consultar cargos pendientes.");
        }

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var autorizado = await AutorizarCajeroAsync(tx, actor.Valor, ct).ConfigureAwait(false);
            if (autorizado.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Fallo<CargosSocioConsultaDto>(autorizado.Error.Codigo, autorizado.Error.Mensaje);
            }

            var socio = await _cobros
                .ObtenerSocioParaCobro(tx, consulta.SocioId, consulta.NumeroSocio, consulta.Identificacion, ct)
                .ConfigureAwait(false);
            if (socio is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return RespuestaAplicacion.Fallo<CargosSocioConsultaDto>(
                    "E-PER-SOCIO-NO-ENCONTRADO",
                    "El socio indicado no existe.");
            }

            var cargos = await _cobros.ListarCargosPendientesSocio(tx, socio.SocioId, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);

            var cargosDto = cargos
                .Where(c => c.ResolucionId is { } r && r != Guid.Empty)
                .Select(c => new CargoPendienteSocioDto(
                    c.CargoSocioId,
                    c.ConceptoId,
                    c.CodigoConcepto,
                    c.TipoValor,
                    c.SesionId,
                    c.Fecha,
                    c.ValorCentavos,
                    c.PagadoCentavos,
                    c.SaldoPendienteCentavos,
                    c.Estado,
                    c.ResolucionId))
                .ToArray();

            return RespuestaAplicacion.Exito(new CargosSocioConsultaDto(
                socio.SocioId,
                socio.PersonaId,
                socio.NumeroSocio,
                socio.Identificacion,
                socio.NombreTitular,
                socio.EstadoSocio,
                cargosDto));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var error = _traductorErrores.Traducir(ex);
            return RespuestaAplicacion.Fallo<CargosSocioConsultaDto>(
                error.Codigo,
                error.Mensaje,
                error.Tipo == TipoError.Tecnico);
        }
    }

    /// <summary>
    /// Ejecuta el cobro total o parcial de un cargo del socio en una sola unidad de trabajo
    /// (<c>BEGIN IMMEDIATE … COMMIT</c>) y emite el comprobante PDF tras el <c>COMMIT</c>.
    /// </summary>
    public async Task<RespuestaAplicacion<CobroCargoSocioDto>> CobrarCargo(
        CobrarCargoDelSocioComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<CobroCargoSocioDto>(actor.Error.Codigo, actor.Error.Mensaje);
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<CobroCargoSocioDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio.");
        }

        var validacionEntrada = ValidarEntradaCobro(comando);
        if (validacionEntrada.EsFallo)
        {
            return RespuestaAplicacion.Fallo<CobroCargoSocioDto>(
                validacionEntrada.Error.Codigo,
                validacionEntrada.Error.Mensaje);
        }

        var huellaSolicitud = CalcularHuellaSolicitud(comando);
        var estrategia = new EstrategiaCobrarCargoDelSocio(this, comando, actor.Valor, huellaSolicitud);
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
        if (datos.PendienteDobleFirma)
        {
            return respuesta;
        }

        var comprobante = await EmitirComprobantePostCommitAsync(datos, ct).ConfigureAwait(false);
        return comprobante is null
            ? respuesta
            : RespuestaAplicacion.Exito(datos with { ComprobantePdf = comprobante });
    }

    private static Resultado ValidarEntradaCobro(CobrarCargoDelSocioComando comando)
    {
        if (comando.CargoSocioId == Guid.Empty)
        {
            return Error.Funcional(
                "E-GOB-CARGO-ID",
                "El identificador del cargo al socio es obligatorio.");
        }

        if (comando.MontoCentavos <= 0 || comando.MontoCentavos > ConceptoCargo.ValorMaximoCentavos)
        {
            return Error.Funcional(
                "E-GOB-CARGO-MONTO-INVALIDO",
                "El monto a cobrar del cargo debe ser mayor que cero y no superar el máximo permitido.");
        }

        if (comando.TurnoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-TES-TURNO-ID-INVALIDO",
                "El identificador del turno de caja no es válido.");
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

        return Resultado.Exito();
    }

    private Resultado<Guid> ValidarSesionBasica() =>
        !_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { Version: 7 } actorId || _sesion.SesionId is not { Version: 7 }
            ? Error.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión de usuario autenticada para cobrar cargos de socios.")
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
            || !rolesYPermisos.Permisos.Contains(PermisoCobrarCargo, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un cajero activo con el permiso d1.cobrar_cargo_del_socio puede cobrar cargos de socios.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<CobroCargoSocioDto>>> EjecutarCobroEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        CobrarCargoDelSocioComando comando,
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
                "No existe una fecha operativa abierta para registrar el cobro del cargo.");
        }

        var turnoRes = await ResolverTurnoAbiertoCajeroAsync(tx, comando.TurnoId, cajeroId, fecha, ct).ConfigureAwait(false);
        if (turnoRes.EsFallo)
        {
            return turnoRes.Error;
        }

        var turno = turnoRes.Valor;

        var cargoCtx = await _cobros.ObtenerCargoParaCobro(tx, comando.CargoSocioId, ct).ConfigureAwait(false);
        if (cargoCtx is null)
        {
            return Error.Funcional("E-GOB-CARGO-NO-ENCONTRADO", "El cargo al socio indicado no existe.");
        }

        if (cargoCtx.ResolucionConceptoId is null || cargoCtx.ResolucionConceptoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-GOB-RESOLUCION-REQUERIDA",
                "Todo cargo al socio debe provenir de una resolución aprobada por órgano competente.");
        }

        var cargo = cargoCtx.Cargo;
        if (cargo.SocioId is not { } socioId || socioId == Guid.Empty)
        {
            return Error.Funcional("E-GOB-SOCIO-REQUERIDO", "El cargo no está asociado a un socio válido.");
        }

        var socio = await _socios.ObtenerPorId(tx, socioId, ct).ConfigureAwait(false);
        if (socio is null)
        {
            return Error.Funcional("E-PER-SOCIO-NO-ENCONTRADO", "El socio titular del cargo no existe.");
        }

        if (socio.Estado != EstadoSocio.Activo)
        {
            return Error.Funcional(
                "E-PER-SOCIO-NO-ACTIVO",
                "Solo un socio en estado ACTIVO puede pagar cargos en ventanilla.");
        }

        var monto = Dinero.DeCentavos(comando.MontoCentavos);
        var cargoActualizadoRes = cargo.Cobrar(monto);
        if (cargoActualizadoRes.EsFallo)
        {
            return cargoActualizadoRes.Error;
        }

        var cargoActualizado = cargoActualizadoRes.Valor;

        var codigoTipo = string.IsNullOrWhiteSpace(comando.CodigoTipoTransaccion)
            ? CodigoTipoTransaccionPorDefecto
            : comando.CodigoTipoTransaccion.Trim().ToUpperInvariant();

        var tipo = await _cobros.ObtenerTipoTransaccionPorCodigo(tx, codigoTipo, ct).ConfigureAwait(false);
        if (tipo is null)
        {
            return Error.Tecnico(
                "E-TES-TIPO-NO-CONFIGURADO",
                $"No existe el tipo de transacción {codigoTipo} configurado en tes_tipo_transaccion.");
        }

        if (!tipo.PermitidaNorma)
        {
            return Error.Funcional(
                CodigosError.Tes010,
                "Este tipo de operación no está permitido por la normativa vigente (JPRF Art. 316).");
        }

        var controlEfectivoRes = await EvaluarControlEfectivoAsync(
            tx,
            comando,
            socio,
            tipo.TipoId,
            cargo.CargoSocioId,
            cargoCtx.CodigoConcepto,
            monto,
            fecha,
            registrarRechazoPla,
            ct).ConfigureAwait(false);
        if (controlEfectivoRes.EsFallo)
        {
            return controlEfectivoRes.Error;
        }

        var evalPla = controlEfectivoRes.Valor;

        var (payloadIntencionJson, huellaIntencion) = ConstruirIntencionFinancieraCanon(
            cargo.CargoSocioId,
            cargo.ConceptoId,
            monto.Centavos,
            turno.TurnoId,
            fecha,
            cajeroId);

        var requiereDobleFirma = tipo.RequiereDobleFirma
            && (tipo.MontoDobleFirma.Centavos == 0 || monto.Centavos >= tipo.MontoDobleFirma.Centavos);

        Guid? aprobadorEfectivo = comando.AprobadoPor;
        if (requiereDobleFirma && comando.SolicitudAprobacionId is null)
        {
            var intencionId = Guid.CreateVersion7();
            var solicitudId = Guid.CreateVersion7();
            var ahoraUtc = _reloj.GetUtcNow();

            await _cobros
                .RegistrarIntencionYSolicitudAprobacion(
                    tx,
                    new IntencionFinancieraCobroCargoEntrada(
                        intencionId,
                        Version: 1,
                        OperacionCobrarCargo,
                        cargo.CargoSocioId,
                        cargo.ConceptoId,
                        monto.Centavos,
                        turno.TurnoId,
                        fecha,
                        cajeroId,
                        payloadIntencionJson,
                        huellaIntencion,
                        ahoraUtc),
                    new SolicitudAprobacionCobroCargoEntrada(
                        solicitudId,
                        OperacionCobrarCargo,
                        TablaTransaccion,
                        cargo.CargoSocioId.ToString("D"),
                        cajeroId,
                        ahoraUtc,
                        intencionId),
                    ct)
                .ConfigureAwait(false);

            var pendienteDto = new CobroCargoSocioDto(
                PendienteDobleFirma: true,
                SolicitudAprobacionId: solicitudId,
                IntencionFinancieraId: intencionId,
                TransaccionId: null,
                Comprobante: null,
                AsientoId: null,
                NumeroAsiento: null,
                CargoSocioId: cargo.CargoSocioId,
                SocioId: socio.SocioId,
                ConceptoId: cargo.ConceptoId,
                CodigoConcepto: cargoCtx.CodigoConcepto,
                TurnoId: turno.TurnoId,
                FechaContable: fecha,
                MontoCobradoCentavos: monto.Centavos,
                ValorCargoCentavos: cargo.Valor,
                PagadoAnteriorCentavos: cargo.Pagado,
                PagadoResultanteCentavos: cargo.Pagado,
                SaldoPendienteResultanteCentavos: cargo.SaldoPendiente.Centavos,
                EstadoCargoResultante: cargo.EstadoComoTexto(),
                FormularioLicitudId: null,
                ComprobantePdf: null,
                HuellaSolicitud: huellaSolicitud);

            return new SalidaComando<CobroCargoSocioDto>(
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
                cargo.CargoSocioId,
                cargo.ConceptoId,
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

        var solicitudContab = new SolicitudContabilizacion(
            tipo.TipoId,
            monto,
            $"Cobro de cargo {cargoCtx.CodigoConcepto} al socio {socio.NumeroSocio}",
            TurnoId: turno.TurnoId,
            SocioId: socio.SocioId,
            DocumentoSoporte: documentoSoporteLimpio,
            FechaContable: fecha,
            AprobadoPor: aprobadorEfectivo,
            SolicitudAprobacionId: comando.SolicitudAprobacionId,
            Partidas:
            [
                new PartidaAContabilizar(
                    monto,
                    SocioId: socio.SocioId,
                    Referencia: documentoSoporteLimpio ?? cargo.CargoSocioId.ToString("D")),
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

        var turnoRegistroRes = turno.Registrar(monto, esIngreso: true);
        if (turnoRegistroRes.EsFallo)
        {
            return turnoRegistroRes.Error;
        }

        var actualizado = await _cobros.ActualizarPagoCargo(tx, cargoActualizado, ct).ConfigureAwait(false);
        if (!actualizado)
        {
            return Error.Funcional(
                "E-GOB-CARGO-CONFLICTO",
                "El cargo del socio cambió de estado antes de confirmar el cobro.");
        }

        await _cobros.IncrementarSaldoSistemaTurno(tx, turno.TurnoId, monto, ct).ConfigureAwait(false);

        var dto = new CobroCargoSocioDto(
            PendienteDobleFirma: false,
            SolicitudAprobacionId: comando.SolicitudAprobacionId,
            IntencionFinancieraId: null,
            TransaccionId: contab.TransaccionId,
            Comprobante: contab.Comprobante,
            AsientoId: contab.AsientoId,
            NumeroAsiento: contab.NumeroAsiento,
            CargoSocioId: cargo.CargoSocioId,
            SocioId: socio.SocioId,
            ConceptoId: cargo.ConceptoId,
            CodigoConcepto: cargoCtx.CodigoConcepto,
            TurnoId: turno.TurnoId,
            FechaContable: contab.FechaContable,
            MontoCobradoCentavos: monto.Centavos,
            ValorCargoCentavos: cargoActualizado.Valor,
            PagadoAnteriorCentavos: cargo.Pagado,
            PagadoResultanteCentavos: cargoActualizado.Pagado,
            SaldoPendienteResultanteCentavos: cargoActualizado.SaldoPendiente.Centavos,
            EstadoCargoResultante: cargoActualizado.EstadoComoTexto(),
            FormularioLicitudId: formularioLicitudId,
            ComprobantePdf: null,
            HuellaSolicitud: huellaSolicitud);

        return new SalidaComando<CobroCargoSocioDto>(
            contab.TransaccionId.ToString("D", CultureInfo.InvariantCulture),
            dto);
    }

    private async Task<Resultado<EvaluacionControlEfectivoEnTransaccion>> EvaluarControlEfectivoAsync(
        ITransaccionUnidadDeTrabajo tx,
        CobrarCargoDelSocioComando comando,
        Socio socio,
        Guid tipoTransaccionId,
        Guid cargoSocioId,
        string codigoConcepto,
        Dinero monto,
        DateOnly fecha,
        Action<RechazoPlaPendiente> registrarRechazoPla,
        CancellationToken ct)
    {
        var efectivoMaxRes = await _parametrosVigentes.EfectivoMaximo(fecha, ct).ConfigureAwait(false);
        if (efectivoMaxRes.EsFallo)
        {
            return efectivoMaxRes.Error;
        }

        var umbralLicitudRes = await _parametrosVigentes.UmbralLicitud(fecha, ct).ConfigureAwait(false);
        if (umbralLicitudRes.EsFallo)
        {
            return umbralLicitudRes.Error;
        }

        var evalPlaRes = await _controlLavado
            .EvaluarEnTransaccion(
                tx,
                new EvaluarControlEfectivoComando(
                    ComandoId: null,
                    SocioId: socio.SocioId,
                    PersonaId: socio.PersonaId,
                    TipoTransaccionId: tipoTransaccionId,
                    CodigoTipoTransaccion: null,
                    MontoCentavos: monto.Centavos,
                    DescripcionOperacion: $"Cobro de cargo {codigoConcepto} ({cargoSocioId:D}) al socio {socio.NumeroSocio}",
                    CuentaAhorroId: null,
                    EvaluarTopeResu: false),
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
                socio.SocioId,
                evalPla.PersonaId,
                evalPla.FechaOperativa,
                monto,
                evalPla.CodigoSenalPla ?? MotorPla.CodigoSenalRechazoEfectivoMaximo,
                $"Cobro de cargo {codigoConcepto} al socio {socio.NumeroSocio}: {evalPla.Mensaje}"));

            return Error.Funcional(
                evalPla.CodigoRechazo ?? MotorPla.CodigoErrorEfectivoMaximo,
                evalPla.Mensaje);
        }

        if (evalPla.RequiereFormularioLicitud)
        {
            if (comando.FormularioLicitud is null)
            {
                return Error.Funcional(
                    CodigoErrorLicitudRequerida,
                    $"El efectivo acumulado del mes alcanza el umbral de licitud vigente (USD {Dinero.DeCentavos(evalPla.UmbralLicitudVigenteCentavos)}). Registre el formulario de licitud de fondos antes de finalizar el cobro.");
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

        return evalPla;
    }

    private async Task<Resultado<Guid>> ValidarSolicitudAprobacionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid solicitudAprobacionId,
        Guid cajeroId,
        Guid? aprobadoPorExplicito,
        Guid cargoSocioId,
        Guid conceptoId,
        long montoCentavos,
        Guid turnoId,
        DateOnly fechaOperativa,
        string huellaIntencion,
        CancellationToken ct)
    {
        var solicitud = await _cobros
            .ObtenerSolicitudAprobacion(tx, solicitudAprobacionId, ct)
            .ConfigureAwait(false);
        if (solicitud is null)
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación indicada no existe.");
        }

        if (!string.Equals(solicitud.Operacion, OperacionCobrarCargo, StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorIntencionDistinta,
                "La solicitud de aprobación corresponde a una operación distinta al cobro de cargo al socio.");
        }

        if (string.Equals(solicitud.Estado, "RECHAZADA", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "La solicitud de aprobación fue rechazada por el supervisor; no se puede ejecutar el cobro.");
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
            || !string.Equals(solicitud.TipoOperacionIntencion, OperacionCobrarCargo, StringComparison.Ordinal)
            || solicitud.CargoSocioIdIntencion != cargoSocioId
            || solicitud.ConceptoIdIntencion != conceptoId
            || solicitud.MontoCentavosIntencion != montoCentavos
            || solicitud.TurnoIdIntencion != turnoId
            || solicitud.FechaOperativaIntencion != fechaOperativa
            || solicitud.SolicitanteIdIntencion != cajeroId
            || !string.Equals(solicitud.HuellaIntencion, huellaIntencion, StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorIntencionDistinta,
                "Los parámetros del cobro (cargo, monto, turno o fecha) no coinciden con la intención aprobada; genere una nueva solicitud de doble firma.");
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
                "Debe mantener un turno de caja ABIERTO para cobrar cargos en efectivo (R-01).");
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

    private async Task RegistrarAlertaSecuencialTrasRechazoAsync(RechazoPlaPendiente rechazo, CancellationToken ct)
    {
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

    private async Task<ComprobanteCobroCargoDto?> EmitirComprobantePostCommitAsync(
        CobroCargoSocioDto datos,
        CancellationToken ct)
    {
        if (_exportadorReporte is null)
        {
            return null;
        }

        var tabla = new TablaReporte(
            Titulo: $"Comprobante de cobro de cargo {datos.Comprobante}",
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
                new Dictionary<string, object?> { ["Concepto"] = "Concepto de cargo", ["Valor"] = datos.CodigoConcepto },
                new Dictionary<string, object?> { ["Concepto"] = "Monto cobrado (USD)", ["Valor"] = Dinero.DeCentavos(datos.MontoCobradoCentavos) },
                new Dictionary<string, object?> { ["Concepto"] = "Pagado acumulado (USD)", ["Valor"] = Dinero.DeCentavos(datos.PagadoResultanteCentavos) },
                new Dictionary<string, object?> { ["Concepto"] = "Saldo pendiente (USD)", ["Valor"] = Dinero.DeCentavos(datos.SaldoPendienteResultanteCentavos) },
                new Dictionary<string, object?> { ["Concepto"] = "Estado del cargo", ["Valor"] = datos.EstadoCargoResultante },
            ]);

        var archivoRes = await _exportadorReporte.GenerarArchivo(tabla, FormatoSalida.Pdf, ct).ConfigureAwait(false);
        if (archivoRes.EsFallo)
        {
            return null;
        }

        var archivo = archivoRes.Valor;
        return new ComprobanteCobroCargoDto(
            archivo.NombreArchivo,
            archivo.TipoContenido,
            archivo.Contenido,
            archivo.HuellaSha256);
    }

    private static (string PayloadJson, string HuellaSha256) ConstruirIntencionFinancieraCanon(
        Guid cargoSocioId,
        Guid conceptoId,
        long montoCentavos,
        Guid turnoId,
        DateOnly fechaOperativa,
        Guid solicitanteId)
    {
        var carga = new
        {
            version = 1,
            tipoOperacion = OperacionCobrarCargo,
            cargoSocioId = cargoSocioId.ToString("D"),
            conceptoId = conceptoId.ToString("D"),
            montoCentavos,
            turnoId = turnoId.ToString("D"),
            fechaOperativa = fechaOperativa.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            solicitanteId = solicitanteId.ToString("D"),
        };

        var json = JsonSerializer.Serialize(carga, OpcionesJsonCanonico);
        var huella = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
        return (json, huella);
    }

    private static string CalcularHuellaSolicitud(CobrarCargoDelSocioComando comando)
    {
        var carga = new
        {
            comando.CargoSocioId,
            comando.MontoCentavos,
            comando.TurnoId,
            DocumentoSoporte = string.IsNullOrWhiteSpace(comando.DocumentoSoporte) ? null : comando.DocumentoSoporte.Trim(),
            comando.SolicitudAprobacionId,
            comando.AprobadoPor,
            CodigoTipoTransaccion = string.IsNullOrWhiteSpace(comando.CodigoTipoTransaccion)
                ? CodigoTipoTransaccionPorDefecto
                : comando.CodigoTipoTransaccion.Trim().ToUpperInvariant(),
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

        var json = JsonSerializer.Serialize(carga, OpcionesJsonCanonico);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    private sealed record RechazoPlaPendiente(
        Guid SocioId,
        Guid PersonaId,
        DateOnly FechaOperativa,
        Dinero Monto,
        string CodigoSenalPla,
        string Motivo);

    private sealed class EstrategiaCobrarCargoDelSocio(
        ServicioCobrarCargoDelSocio propietario,
        CobrarCargoDelSocioComando comando,
        Guid cajeroId,
        string huellaSolicitud) : IEstrategiaComandoIdempotente<CobroCargoSocioDto>
    {
        public RechazoPlaPendiente? RechazoPlaPendiente { get; private set; }

        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionCobrarCargo;

        public string EntidadTabla => TablaTransaccion;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => propietario.AutorizarCajeroAsync(tx, cajeroId, ct);

        public Task<Resultado<SalidaComando<CobroCargoSocioDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            propietario.EjecutarCobroEnTransaccionAsync(
                transaccion,
                comando,
                cajeroId,
                huellaSolicitud,
                rechazo => RechazoPlaPendiente = rechazo,
                ct);

        public Resultado<CobroCargoSocioDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var previo = existente.Como<CobroCargoSocioDto>();
            return string.Equals(previo.HuellaSolicitud, huellaSolicitud, StringComparison.Ordinal)
                ? previo
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con una solicitud de cobro de cargo distinta.");
        }
    }
}
