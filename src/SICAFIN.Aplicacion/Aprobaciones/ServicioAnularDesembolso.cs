using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Supervision;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.ControlAcceso;


namespace SICAFIN.Aplicacion.Aprobaciones;

/// <summary>Comando idempotente para anular un desembolso de crédito vigente sin pagos.</summary>
public sealed record AnularDesembolsoComando(
    Guid ComandoId,
    Guid CreditoId,
    string Motivo,
    Guid? SolicitudAprobacionId = null);

/// <summary>Comprobante persistido de la anulación de un desembolso.</summary>
public sealed record DesembolsoAnuladoDto(
    Guid CreditoId,
    Guid DesembolsoId,
    string NumeroOperacion,
    Guid TransaccionAnulacionId,
    string ComprobanteAnulacion,
    Guid AsientoId,
    string NumeroAsiento,
    Guid CuentaAhorroId,
    Guid MovimientoDebitoId,
    long ValorNetoDebitadoCentavos,
    long SaldoContableResultanteCentavos,
    int BloqueosLiberados,
    long MontoBloqueosLiberadosCentavos,
    string EstadoCreditoResultante,
    DateOnly FechaContable,
    Guid? AprobadoPor,
    Guid? SolicitudAprobacionId,
    string HuellaIntencion,
    bool PendienteDobleFirma = false,
    Guid? IntencionFinancieraId = null);

/// <summary>
/// Caso de uso Anular desembolso:
/// exige permiso <c>d2.anular_desembolso</c>, valida que el crédito esté <c>VIGENTE</c> sin pagos registrados,
/// verifica disponibilidad del neto en la cuenta de ahorro (<c>R-02</c>) y doble firma (<c>R-03</c>),
/// contabiliza la transacción <c>ANULACION</c> vía <see cref="Contabilizar"/>,
/// debita el neto de la cuenta, libera bloqueos/garantías de ahorro del crédito y deja el crédito <c>CANCELADO</c>.
/// </summary>
public sealed class ServicioAnularDesembolso
{
    /// <summary>Permiso funcional requerido en <c>aud_rol_permiso</c>.</summary>
    public const string PermisoAnularDesembolso = "d2.anular_desembolso";

    /// <summary>Nombre estable de la operación idempotente en <c>aud_comando_procesado</c>.</summary>
    public const string OperacionAnularDesembolso = "D2.AnularDesembolso";

    private const string RolAuditor = "AUDITOR";
    private const string TablaTransaccion = "tes_transaccion";
    private const string CodigoTipoAnulacion = "ANULACION";
    private const string ComponenteContableCapital = "CAPITAL";
    private const int LongitudMaximaMotivo = 2000;

    private readonly EjecutorComandoIdempotente _ejecutor;
    private readonly ISesion _sesion;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly IUsuarioAccesoRepositorio _usuarios;
    private readonly IReversoOperacionRepositorio _repositorio;
    private readonly ITransaccionRepositorio _transacciones;
    private readonly Contabilizar _contabilizar;
    private readonly TimeProvider _reloj;

    /// <summary>Inicializa el servicio de anulación de desembolsos de supervisión de caja.</summary>
    public ServicioAnularDesembolso(
        EjecutorComandoIdempotente ejecutor,
        ISesion sesion,
        ISesionUsuarioRepositorio sesiones,
        IUsuarioAccesoRepositorio usuarios,
        IReversoOperacionRepositorio repositorio,
        ITransaccionRepositorio transacciones,
        Contabilizar contabilizar,
        TimeProvider? reloj = null)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(repositorio);
        ArgumentNullException.ThrowIfNull(transacciones);
        ArgumentNullException.ThrowIfNull(contabilizar);

        _ejecutor = ejecutor;
        _sesion = sesion;
        _sesiones = sesiones;
        _usuarios = usuarios;
        _repositorio = repositorio;
        _transacciones = transacciones;
        _contabilizar = contabilizar;
        _reloj = reloj ?? TimeProvider.System;
    }

    /// <summary>Anula el desembolso de un crédito vigente sin pagos en una sola unidad de trabajo idempotente.</summary>
    public async Task<RespuestaAplicacion<DesembolsoAnuladoDto>> AnularDesembolso(
        AnularDesembolsoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<DesembolsoAnuladoDto>(actor.Error.Codigo, actor.Error.Mensaje);
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<DesembolsoAnuladoDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio.");
        }

        if (comando.CreditoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<DesembolsoAnuladoDto>(
                CodigosError.PersistenciaValidacion,
                "Indique el crédito cuyo desembolso desea anular.");
        }

        var motivoLimpio = string.IsNullOrWhiteSpace(comando.Motivo) ? null : comando.Motivo.Trim();
        if (motivoLimpio is null || motivoLimpio.Length > LongitudMaximaMotivo)
        {
            return RespuestaAplicacion.Fallo<DesembolsoAnuladoDto>(
                "E-CRE-ANULACION-MOTIVO",
                "Ingrese un motivo válido para anular el desembolso.");
        }

        var huella = CalcularHuellaIntencion(comando, motivoLimpio);
        return await _ejecutor
            .EjecutarParaServicio(new EstrategiaAnularDesembolso(this, comando, motivoLimpio, actor.Valor, huella), ct)
            .ConfigureAwait(false);
    }

    private Resultado<Guid> ValidarSesionBasica() =>
        !_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { } actorId || actorId == Guid.Empty || _sesion.SesionId is null
            ? Error.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión de usuario autenticada para anular un desembolso.")
            : actorId;

    private async Task<Resultado> AutorizarActorAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var usuario = await _usuarios.ObtenerPorId(tx, actorId, ct).ConfigureAwait(false);
        if (usuario is null || usuario.Estado != EstadoUsuario.Activo)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "El usuario de la sesión no se encuentra activo para anular desembolsos.");
        }

        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        return PoliticaAutorizacion
            .PermisoEfectivo(
                PermisoAnularDesembolso,
                "No cuenta con el permiso d2.anular_desembolso para anular desembolsos.")
            .Evaluar(rolesYPermisos);
    }

    private async Task<Resultado<SalidaComando<DesembolsoAnuladoDto>>> EjecutarEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        AnularDesembolsoComando comando,
        string motivoLimpio,
        Guid actorId,
        string huella,
        CancellationToken ct)
    {
        var desembolso = await _repositorio
            .ObtenerDesembolsoParaAnulacion(tx, comando.CreditoId, ct)
            .ConfigureAwait(false);
        if (desembolso is null)
        {
            return Error.Funcional(
                CodigosError.PersistenciaReferencia,
                "No se encontró un desembolso registrado para el crédito indicado.");
        }

        if (!string.Equals(desembolso.EstadoCredito, "VIGENTE", StringComparison.Ordinal))
        {
            return Error.Funcional(
                "E-CRE-ANULACION-ESTADO",
                "Solo se puede anular el desembolso de un crédito en estado VIGENTE.");
        }

        var pagosVigentes = await _repositorio
            .ContarPagosVigentesCredito(tx, desembolso.CreditoId, ct)
            .ConfigureAwait(false);
        if (pagosVigentes > 0)
        {
            return Error.Funcional(
                "E-CRE-ANULACION-CON-PAGOS",
                "No se puede anular el desembolso porque el crédito ya registra pagos vigentes.");
        }

        if (string.Equals(desembolso.EstadoCuentaAhorro, "CANCELADA", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigosError.Aho007,
                "La cuenta de ahorro asociada al desembolso está cancelada y no admite débitos.");
        }

        // Regla R-02: saldo disponible = saldo contable - suma de bloqueos VIGENTES.
        var totalBloqueadoVigente = await _repositorio
            .ObtenerTotalBloqueadoVigenteCuenta(tx, desembolso.CuentaAhorroId, ct)
            .ConfigureAwait(false);
        var saldoDisponible = checked(desembolso.SaldoContableCuentaCentavos - totalBloqueadoVigente);
        if (desembolso.ValorNetoCentavos <= 0 || desembolso.ValorNetoCentavos > saldoDisponible)
        {
            return Error.Funcional(
                "E-AHO-SALDO-INSUFICIENTE",
                "El neto del desembolso ya no está disponible en la cuenta de ahorro del socio (R-02).");
        }

        var movDesembolso = await _repositorio
            .ResolverMovimientoDesembolso(tx, desembolso.TransaccionDesembolsoId, desembolso.CuentaAhorroId, ct)
            .ConfigureAwait(false);
        if (movDesembolso is null)
        {
            return Error.Funcional(
                "E-AHO-SALDO-INSUFICIENTE",
                "No existe saldo suficiente en la cuenta de ahorro para debitar el desembolso.");
        }

        var versionProductoId = movDesembolso.Value.VersionProductoId;
        var montoAnularCentavos = movDesembolso.Value.MontoAcreditadoCentavos > 0
            ? movDesembolso.Value.MontoAcreditadoCentavos
            : desembolso.ValorNetoCentavos;

        var saldoVersionActual = await _repositorio
            .ObtenerSaldoActualCuenta(tx, desembolso.CuentaAhorroId, versionProductoId, ct)
            .ConfigureAwait(false);
        if (saldoVersionActual < montoAnularCentavos)
        {
            return Error.Funcional(
                "E-AHO-SALDO-INSUFICIENTE",
                "No existe saldo suficiente en la cuenta de ahorro para debitar el desembolso.");
        }

        var tipoAnulacion = await _repositorio
            .ObtenerTipoTransaccionPorCodigo(tx, CodigoTipoAnulacion, ct)
            .ConfigureAwait(false);
        if (tipoAnulacion is null)
        {
            return Error.Tecnico(
                CodigosError.PersistenciaReferencia,
                "No se encuentra configurado el tipo de transacción ANULACION.");
        }

        var requiereDobleFirma = tipoAnulacion.RequiereDobleFirma &&
            (tipoAnulacion.MontoDobleFirma.Centavos == 0 ||
             montoAnularCentavos >= tipoAnulacion.MontoDobleFirma.Centavos);

        Guid? aprobadorEfectivo = null;
        if (requiereDobleFirma && comando.SolicitudAprobacionId is null)
        {
            var intencionId = Guid.CreateVersion7();
            var nuevaSolicitudId = Guid.CreateVersion7();
            var cargaJson = JsonSerializer.Serialize(new
            {
                TransaccionOriginalId = desembolso.TransaccionDesembolsoId,
                comando.CreditoId,
                Motivo = motivoLimpio,
            });

            await _repositorio
                .RegistrarIntencionYSolicitudAprobacion(
                    tx,
                    intencionId,
                    comando.ComandoId.ToString("D"),
                    OperacionAnularDesembolso,
                    cargaJson,
                    huella,
                    nuevaSolicitudId,
                    actorId,
                    _reloj.GetUtcNow(),
                    ct)
                .ConfigureAwait(false);

            var pendienteDto = new DesembolsoAnuladoDto(
                desembolso.CreditoId,
                desembolso.DesembolsoId,
                desembolso.NumeroOperacion,
                Guid.Empty,
                string.Empty,
                Guid.Empty,
                string.Empty,
                desembolso.CuentaAhorroId,
                Guid.Empty,
                montoAnularCentavos,
                desembolso.SaldoContableCuentaCentavos,
                BloqueosLiberados: 0,
                MontoBloqueosLiberadosCentavos: 0,
                EstadoCreditoResultante: "PENDIENTE_DOBLE_FIRMA",
                desembolso.FechaDesembolso,
                AprobadoPor: null,
                SolicitudAprobacionId: nuevaSolicitudId,
                HuellaIntencion: huella,
                PendienteDobleFirma: true,
                IntencionFinancieraId: intencionId);

            return new SalidaComando<DesembolsoAnuladoDto>(
                nuevaSolicitudId.ToString("D", CultureInfo.InvariantCulture),
                pendienteDto);
        }

        if (comando.SolicitudAprobacionId is { } solicitudAprobacionId)
        {
            if (solicitudAprobacionId == Guid.Empty)
            {
                return Error.Funcional(
                    CodigosError.Tes013,
                    "Indique una solicitud de aprobación válida para la doble firma.");
            }

            var datosSolicitud = await _transacciones
                .ObtenerSolicitudParaEjecucion(tx, solicitudAprobacionId, ct)
                .ConfigureAwait(false);
            if (datosSolicitud is not null)
            {
                var solicitudDominio = new SolicitudAprobacion(
                    datosSolicitud.SolicitudId,
                    datosSolicitud.SolicitanteId,
                    datosSolicitud.AprobadorId,
                    datosSolicitud.Estado,
                    datosSolicitud.FechaSolicitud,
                    datosSolicitud.FechaResolucion,
                    datosSolicitud.IntencionFinancieraId,
                    datosSolicitud.MotivoRechazo);
                var validacionEjecucion = solicitudDominio.ValidarParaEjecucion(
                    _reloj.GetUtcNow(),
                    vigenciaMaxima: TimeSpan.FromHours(24),
                    yaConsumida: datosSolicitud.YaConsumida);
                if (validacionEjecucion.EsFallo
                    && string.Equals(validacionEjecucion.Error.Codigo, "E-AUD-EXPIRADA", StringComparison.Ordinal))
                {
                    return validacionEjecucion.Error;
                }

                if (string.Equals(datosSolicitud.Estado, "APROBADA", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(datosSolicitud.OperacionIntencion, OperacionAnularDesembolso, StringComparison.Ordinal)
                    && !string.IsNullOrWhiteSpace(datosSolicitud.HashIntencion)
                    && !string.Equals(datosSolicitud.HashIntencion, huella, StringComparison.Ordinal))
                {
                    return Error.Funcional(
                        "E-AUD-INTENCION-ALTERADA",
                        "Los parámetros de la anulación no coinciden con la intención financiera aprobada en doble firma.");
                }
            }

            var aprobadorSolicitud = await _transacciones
                .ObtenerAprobadorDeSolicitudValida(tx, solicitudAprobacionId, actorId, ct)
                .ConfigureAwait(false);
            if (aprobadorSolicitud is null)
            {
                return Error.Funcional(
                    CodigosError.Tes013,
                    "La solicitud de aprobación debe estar aprobada por otro usuario y no haber sido utilizada.");
            }

            aprobadorEfectivo = aprobadorSolicitud.Value;
        }

        var documentoSoporte = FormarDocumentoSoporte(desembolso.NumeroOperacion);
        var glosa = FormarGlosaAnulacion(desembolso.NumeroOperacion, motivoLimpio);
        var valorAnulacion = Dinero.DeCentavos(montoAnularCentavos);

        // contabilización atómica de la transacción ANULACION y su asiento aprobado.
        var solicitudContab = new SolicitudContabilizacion(
            tipoAnulacion.TipoId,
            valorAnulacion,
            glosa,
            TurnoId: null,
            SocioId: desembolso.SocioId,
            DocumentoSoporte: documentoSoporte,
            AprobadoPor: aprobadorEfectivo,
            SolicitudAprobacionId: comando.SolicitudAprobacionId,
            Partidas:
            [
                new PartidaAContabilizar(
                    valorAnulacion,
                    Componente: ComponenteContableCapital,
                    ProductoId: desembolso.ProductoId,
                    SegmentoId: desembolso.SegmentoId,
                    EstadoCartera: desembolso.EstadoCartera,
                    SocioId: desembolso.SocioId,
                    Referencia: documentoSoporte),
            ]);

        var contabRes = await _contabilizar
            .EjecutarEnTransaccion(tx, solicitudContab, ct)
            .ConfigureAwait(false);
        if (contabRes.EsFallo)
        {
            return contabRes.Error;
        }

        var contab = contabRes.Valor;

        // Paso 4: liberar primero los bloqueos/garantías de ahorro vinculados al crédito (incluyendo ENCAJE_CREDITO).
        var bloqueosVigentes = await _repositorio
            .ListarBloqueosGarantiaVigentesPorCredito(tx, desembolso.CreditoId, ct)
            .ConfigureAwait(false);
        await _repositorio
            .LiberarGarantiasYBloqueosDeCredito(tx, desembolso.CreditoId, bloqueosVigentes, contab.FechaContable, ct)
            .ConfigureAwait(false);

        // Paso 5: debitar el monto acreditado en la cuenta de ahorro del socio (bruto cuando hubo encaje depositado).
        var saldoCuentaActual = await _repositorio
            .ObtenerSaldoActualCuenta(tx, desembolso.CuentaAhorroId, versionProductoId, ct)
            .ConfigureAwait(false);
        var saldoResultante = checked(saldoCuentaActual - montoAnularCentavos);
        if (saldoResultante < 0)
        {
            return Error.Funcional(
                CodigosError.Aho004,
                "El saldo de la cuenta de ahorro es insuficiente para debitar el desembolso.");
        }

        var secuencia = await _repositorio
            .ObtenerSiguienteSecuenciaMovimiento(tx, desembolso.CuentaAhorroId, ct)
            .ConfigureAwait(false);
        var movimientoDebitoId = Guid.CreateVersion7();

        await _repositorio
            .RegistrarMovimientoAhorroYActualizarSaldos(
                tx,
                movimientoDebitoId,
                contab.TransaccionId,
                desembolso.CuentaAhorroId,
                versionProductoId,
                "D",
                montoAnularCentavos,
                saldoResultante,
                deltaSaldoContableCentavos: -montoAnularCentavos,
                contab.FechaContable,
                secuencia,
                revierteMovimientoId: null,
                ct)
            .ConfigureAwait(false);

        // Dejar el crédito CANCELADO por la anulación del desembolso (conservando cre_desembolso y tes_transaccion original).
        await _repositorio
            .CancelarCreditoPorAnulacionDesembolso(tx, desembolso.CreditoId, ct)
            .ConfigureAwait(false);

        var montoBloqueosLiberados = bloqueosVigentes.Sum(static b => b.ValorCentavos);
        var saldoContableResultante = checked(desembolso.SaldoContableCuentaCentavos - montoAnularCentavos);

        var dto = new DesembolsoAnuladoDto(
            desembolso.CreditoId,
            desembolso.DesembolsoId,
            desembolso.NumeroOperacion,
            contab.TransaccionId,
            contab.Comprobante,
            contab.AsientoId,
            contab.NumeroAsiento,
            desembolso.CuentaAhorroId,
            movimientoDebitoId,
            montoAnularCentavos,
            saldoContableResultante,
            bloqueosVigentes.Count,
            montoBloqueosLiberados,
            "CANCELADO",
            contab.FechaContable,
            aprobadorEfectivo,
            comando.SolicitudAprobacionId,
            huella);

        return new SalidaComando<DesembolsoAnuladoDto>(
            contab.TransaccionId.ToString("D", CultureInfo.InvariantCulture),
            dto);
    }

    private static string FormarDocumentoSoporte(string numeroOperacion)
    {
        var texto = string.Concat("ANUL-", numeroOperacion);
        return texto.Length > 200 ? texto[..200] : texto;
    }

    private static string FormarGlosaAnulacion(string numeroOperacion, string motivo)
    {
        var texto = string.Concat("Anulación de desembolso de crédito ", numeroOperacion, ": ", motivo);
        return texto.Length > AsientoContable.LongitudMaximaTexto
            ? texto[..AsientoContable.LongitudMaximaTexto]
            : texto;
    }

    private static string CalcularHuellaIntencion(AnularDesembolsoComando comando, string motivoLimpio)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(new
        {
            CreditoId = comando.CreditoId.ToString("D", CultureInfo.InvariantCulture),
            Motivo = motivoLimpio,
            // La solicitud se genera después de aprobar la intención; no forma parte de ella.
            // Mantener el campo nulo conserva la huella de solicitudes ya registradas.
            SolicitudAprobacionId = (string?)null,
        });
        return Convert.ToHexStringLower(SHA256.HashData(payload));
    }

    private sealed class EstrategiaAnularDesembolso(
        ServicioAnularDesembolso servicio,
        AnularDesembolsoComando comando,
        string motivoLimpio,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<DesembolsoAnuladoDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionAnularDesembolso;

        public string EntidadTabla => TablaTransaccion;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<DesembolsoAnuladoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarEnTransaccionAsync(transaccion, comando, motivoLimpio, actorId, huella, ct);

        public Resultado<DesembolsoAnuladoDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var previo = existente.Como<DesembolsoAnuladoDto>();
            return string.Equals(previo.HuellaIntencion, huella, StringComparison.Ordinal)
                ? previo
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado para anular un desembolso distinto.");
        }
    }
}
