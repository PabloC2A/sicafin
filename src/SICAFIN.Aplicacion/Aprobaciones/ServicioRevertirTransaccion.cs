using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.CajaOperativa;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Supervision;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.ControlAcceso;


namespace SICAFIN.Aplicacion.Aprobaciones;

/// <summary>Comando idempotente para revertir una transacción vigente.</summary>
public sealed record RevertirTransaccionComando(
    Guid ComandoId,
    Guid TransaccionOriginalId,
    string Motivo,
    Guid? TurnoId = null,
    Guid? SolicitudAprobacionId = null,
    Guid? CargoSocioId = null,
    bool SolicitarDobleFirma = false);

/// <summary>Comprobante persistido de una transacción revertida.</summary>
public sealed record TransaccionRevertidaDto(
    Guid TransaccionOriginalId,
    Guid TransaccionReversoId,
    string ComprobanteReverso,
    Guid AsientoReversoId,
    string NumeroAsientoReverso,
    string CodigoTipo,
    long ValorCentavos,
    DateOnly FechaContable,
    string TipoCompensacion,
    int MovimientosAhorroCompensados,
    int CuotasRestauradas,
    Guid? CreditoRestauradoId,
    string? EstadoCreditoResultante,
    Guid? CargoRestauradoId,
    Guid? TurnoId,
    Guid? AprobadoPor,
    Guid? SolicitudAprobacionId,
    string HuellaIntencion,
    bool PendienteAprobacion = false);

/// <summary>
/// Caso de uso Revertir transacción:
/// exige permiso <c>d2.revertir_transaccion</c>, turno <c>ABIERTO</c> solo si afecta efectivo (<c>R-01</c>),
/// doble firma cuando aplica (<c>R-03</c>), y ejecuta en una sola unidad de trabajo el orden:
/// aprobar asiento espejo (<c>tipo='REVERSO'</c>), insertar transacción reverso (<c>reversa_de_id</c>),
/// invocar <see cref="CompensarReverso"/> y marcar la transacción original como <c>estado='R'</c>.
/// </summary>
public sealed class ServicioRevertirTransaccion
{
    /// <summary>Permiso funcional requerido en <c>aud_rol_permiso</c>.</summary>
    public const string PermisoRevertirTransaccion = "d2.revertir_transaccion";

    /// <summary>Nombre estable de la operación idempotente en <c>aud_comando_procesado</c>.</summary>
    public const string OperacionRevertirTransaccion = "D2.RevertirTransaccion";

    private const string RolAuditor = "AUDITOR";
    private const string TablaTransaccion = "tes_transaccion";
    private const int LongitudMaximaMotivo = 2000;

    private readonly EjecutorComandoIdempotente _ejecutor;
    private readonly ISesion _sesion;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly IUsuarioAccesoRepositorio _usuarios;
    private readonly ITurnoCajaRepositorio _turnos;
    private readonly IAsientoCorreccionRepositorio _asientos;
    private readonly ITransaccionRepositorio _transacciones;
    private readonly IReversoOperacionRepositorio _repositorio;
    private readonly CompensarReverso _compensarReverso;
    private readonly TimeProvider _reloj;

    /// <summary>Inicializa el servicio de reverso de transacciones de supervisión de caja.</summary>
    public ServicioRevertirTransaccion(
        EjecutorComandoIdempotente ejecutor,
        ISesion sesion,
        ISesionUsuarioRepositorio sesiones,
        IUsuarioAccesoRepositorio usuarios,
        ITurnoCajaRepositorio turnos,
        IAsientoCorreccionRepositorio asientos,
        ITransaccionRepositorio transacciones,
        IReversoOperacionRepositorio repositorio,
        CompensarReverso compensarReverso,
        TimeProvider reloj)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(turnos);
        ArgumentNullException.ThrowIfNull(asientos);
        ArgumentNullException.ThrowIfNull(transacciones);
        ArgumentNullException.ThrowIfNull(repositorio);
        ArgumentNullException.ThrowIfNull(compensarReverso);
        ArgumentNullException.ThrowIfNull(reloj);

        _ejecutor = ejecutor;
        _sesion = sesion;
        _sesiones = sesiones;
        _usuarios = usuarios;
        _turnos = turnos;
        _asientos = asientos;
        _transacciones = transacciones;
        _repositorio = repositorio;
        _compensarReverso = compensarReverso;
        _reloj = reloj;
    }

    /// <summary>Revierte una transacción vigente en una sola unidad de trabajo idempotente.</summary>
    public async Task<RespuestaAplicacion<TransaccionRevertidaDto>> Revertir(
        RevertirTransaccionComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return RespuestaAplicacion.Fallo<TransaccionRevertidaDto>(actor.Error.Codigo, actor.Error.Mensaje);
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<TransaccionRevertidaDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio.");
        }

        if (comando.TransaccionOriginalId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<TransaccionRevertidaDto>(
                CodigosError.PersistenciaValidacion,
                "Indique la transacción original que desea revertir.");
        }

        var motivoLimpio = string.IsNullOrWhiteSpace(comando.Motivo) ? null : comando.Motivo.Trim();
        if (motivoLimpio is null || motivoLimpio.Length > LongitudMaximaMotivo)
        {
            return RespuestaAplicacion.Fallo<TransaccionRevertidaDto>(
                "E-TES-REVERSO-MOTIVO",
                "Ingrese un motivo válido para revertir la transacción.");
        }

        var huella = CalcularHuellaIntencion(comando, motivoLimpio);
        return await _ejecutor
            .EjecutarParaServicio(new EstrategiaRevertir(this, comando, motivoLimpio, actor.Valor, huella), ct)
            .ConfigureAwait(false);
    }

    private Resultado<Guid> ValidarSesionBasica() =>
        !_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { } actorId || actorId == Guid.Empty || _sesion.SesionId is null
            ? Error.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión de usuario autenticada para revertir una transacción.")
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
                "El usuario de la sesión no se encuentra activo para revertir transacciones.");
        }

        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        return PoliticaAutorizacion
            .PermisoEfectivo(
                PermisoRevertirTransaccion,
                "No cuenta con el permiso d2.revertir_transaccion para revertir transacciones.")
            .Evaluar(rolesYPermisos);
    }

    private async Task<Resultado<SalidaComando<TransaccionRevertidaDto>>> EjecutarEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        RevertirTransaccionComando comando,
        string motivoLimpio,
        Guid actorId,
        string huella,
        CancellationToken ct)
    {
        var original = await _repositorio
            .ObtenerTransaccionParaReverso(tx, comando.TransaccionOriginalId, ct)
            .ConfigureAwait(false);
        if (original is null)
        {
            return Error.Funcional(
                CodigosError.PersistenciaReferencia,
                "La transacción original indicada no existe.");
        }

        if (string.Equals(original.CodigoTipo, "DESEMB", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(original.CodigoTipo, "ANULACION", StringComparison.OrdinalIgnoreCase))
        {
            return Error.Funcional(
                CompensarReverso.CodigoDesembolsoRequiereAnulacion,
                "Un desembolso no se revierte por este camino; corríjalo mediante la anulación de desembolso.");
        }

        if (!original.PermitidaNorma)
        {
            return Error.Funcional(
                CodigosError.Tes010,
                "Este tipo de operación no está permitido por la normativa vigente.");
        }

        if (!string.Equals(original.Estado, "V", StringComparison.Ordinal) ||
            original.ReversaDeId is not null ||
            original.TieneReversoRegistrado)
        {
            return Error.Funcional(
                CodigosError.Tes006,
                "La transacción ya fue revertida o no se encuentra vigente para reverso.");
        }

        var asientoOriginal = await _asientos.ObtenerPorId(tx, original.AsientoId, ct).ConfigureAwait(false);
        if (asientoOriginal is null || asientoOriginal.Estado != EstadoAsiento.Aprobado)
        {
            return Error.Funcional(
                CodigosError.Con003,
                "Solo se puede revertir una transacción cuyo asiento contable está aprobado.");
        }

        var asientoReversoExistente = await _asientos
            .ObtenerReversoPorAsientoOriginalId(tx, asientoOriginal.AsientoId, ct)
            .ConfigureAwait(false);
        if (asientoReversoExistente is not null)
        {
            return Error.Funcional(
                CodigosError.Con003,
                "El asiento contable de la transacción original ya tiene un reverso registrado.");
        }

        var fechaOperativa = await _asientos.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (fechaOperativa is not { } fecha)
        {
            return Error.Funcional(
                CodigosError.Reg013,
                "No existe una fecha operativa abierta para registrar el reverso.");
        }

        var periodo = await _asientos.ObtenerPeriodoPorFecha(tx, fecha, ct).ConfigureAwait(false);
        if (periodo is null || !string.Equals(periodo.Estado, "ABIERTO", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigosError.Con008,
                "El periodo contable de la fecha operativa no está abierto.");
        }

        long montoEfectivoARevertir = 0;
        if (original.AfectaEfectivo)
        {
            montoEfectivoARevertir = original.ValorCentavos;
            var pagoCred = await _repositorio
                .ObtenerPagoCreditoPorTransaccion(tx, original.TransaccionId, ct)
                .ConfigureAwait(false);
            if (pagoCred is not null)
            {
                var fuentes = await _repositorio
                    .ListarFuentesPagoCredito(tx, pagoCred.PagoId, ct)
                    .ConfigureAwait(false);
                if (fuentes.Count > 0)
                {
                    montoEfectivoARevertir = fuentes
                        .Where(static f => string.Equals(f.TipoFuente, "EFECTIVO", StringComparison.OrdinalIgnoreCase))
                        .Sum(static f => f.ValorCentavos);
                }
            }
        }

        Guid? turnoEfectivoId = null;
        if (montoEfectivoARevertir > 0)
        {
            TurnoCaja? turno;
            if (comando.TurnoId is { } tid && tid != Guid.Empty)
            {
                turno = await _turnos.ObtenerPorId(tx, tid, ct).ConfigureAwait(false);
            }
            else
            {
                turno = await _turnos.ObtenerTurnoAbiertoPorCajero(tx, actorId, ct).ConfigureAwait(false);
            }

            if (turno is null || turno.Estado != EstadoTurno.Abierto)
            {
                return Error.Funcional(
                    CodigosError.Tes001,
                    "Las operaciones que reciben o entregan efectivo requieren un turno de caja abierto (R-01).");
            }

            turnoEfectivoId = turno.TurnoId;
        }
        else if (original.AfectaEfectivo)
        {
            if (comando.TurnoId is { } tidSolicitado && tidSolicitado != Guid.Empty)
            {
                var turnoSolicitado = await _turnos.ObtenerPorId(tx, tidSolicitado, ct).ConfigureAwait(false);
                if (turnoSolicitado is null)
                {
                    return Error.Funcional(
                        CodigosError.Tes001,
                        "El turno de referencia indicado para registrar el reverso no existe.");
                }

                turnoEfectivoId = turnoSolicitado.TurnoId;
            }
            else
            {
                var turnoAbierto = await _turnos.ObtenerTurnoAbiertoPorCajero(tx, actorId, ct).ConfigureAwait(false);
                turnoEfectivoId = turnoAbierto?.TurnoId ?? original.TurnoId;
            }

            if (turnoEfectivoId is null || turnoEfectivoId == Guid.Empty)
            {
                return Error.Funcional(
                    CodigosError.Tes001,
                    "Las operaciones asociadas a un tipo con efectivo requieren turno de referencia (E-TES-012).");
            }
        }

        var requiereDobleFirma = original.RequiereDobleFirma &&
            (original.MontoDobleFirmaCentavos == 0 || original.ValorCentavos >= original.MontoDobleFirmaCentavos);

        Guid? aprobadorEfectivo = null;
        if (requiereDobleFirma && comando.SolicitudAprobacionId is null)
        {
            if (comando.SolicitarDobleFirma)
            {
                var intencionId = Guid.CreateVersion7();
                var nuevaSolicitudId = Guid.CreateVersion7();
                var cargaJson = JsonSerializer.Serialize(new
                {
                    comando.TransaccionOriginalId,
                    Motivo = motivoLimpio,
                    comando.TurnoId,
                    comando.CargoSocioId,
                });

                await _repositorio.RegistrarIntencionYSolicitudAprobacion(
                    tx,
                    intencionId,
                    comando.ComandoId.ToString("D"),
                    OperacionRevertirTransaccion,
                    cargaJson,
                    huella,
                    nuevaSolicitudId,
                    actorId,
                    _reloj.GetUtcNow(),
                    ct).ConfigureAwait(false);

                var dtoPendiente = new TransaccionRevertidaDto(
                    TransaccionOriginalId: original.TransaccionId,
                    TransaccionReversoId: Guid.Empty,
                    ComprobanteReverso: string.Empty,
                    AsientoReversoId: Guid.Empty,
                    NumeroAsientoReverso: string.Empty,
                    CodigoTipo: original.CodigoTipo,
                    ValorCentavos: original.ValorCentavos,
                    FechaContable: fecha,
                    TipoCompensacion: "PENDIENTE_APROBACION",
                    MovimientosAhorroCompensados: 0,
                    CuotasRestauradas: 0,
                    CreditoRestauradoId: null,
                    EstadoCreditoResultante: null,
                    CargoRestauradoId: null,
                    TurnoId: turnoEfectivoId,
                    AprobadoPor: null,
                    SolicitudAprobacionId: nuevaSolicitudId,
                    HuellaIntencion: huella,
                    PendienteAprobacion: true);

                return new SalidaComando<TransaccionRevertidaDto>(nuevaSolicitudId.ToString("D"), dtoPendiente);
            }

            return Error.Funcional(
                CodigosError.Tes013,
                "La operación exige doble firma mediante una solicitud de aprobación aprobada por otro supervisor (R-03).");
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
                    && string.Equals(datosSolicitud.OperacionIntencion, OperacionRevertirTransaccion, StringComparison.Ordinal)
                    && !string.IsNullOrWhiteSpace(datosSolicitud.HashIntencion)
                    && !string.Equals(datosSolicitud.HashIntencion, huella, StringComparison.Ordinal))
                {
                    return Error.Funcional(
                        "E-AUD-INTENCION-ALTERADA",
                        "Los parámetros del reverso no coinciden con la intención financiera aprobada en doble firma.");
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

        // Orden paso 1: construir y aprobar el asiento espejo (tipo = 'REVERSO').
        var numeroAsientoReverso = await _asientos.GenerarSiguienteNumeroAsiento(tx, fecha, ct).ConfigureAwait(false);
        var glosaAsiento = FormarGlosaAsiento(original.Comprobante, motivoLimpio);
        var borradorAsientoRes = AsientoContable.CrearBorrador(
            numeroAsientoReverso,
            periodo.PeriodoContableId,
            fecha,
            TipoAsiento.Reverso,
            OrigenAsiento.Automatico,
            glosaAsiento,
            AsientoContable.UsuarioSistemaId,
            revierteAsientoId: asientoOriginal.AsientoId,
            motivoReverso: motivoLimpio);
        if (borradorAsientoRes.EsFallo)
        {
            return borradorAsientoRes.Error;
        }

        var asientoReverso = borradorAsientoRes.Valor;
        foreach (var linea in asientoOriginal.Lineas)
        {
            var resLinea = linea.Debe.Centavos > 0
                ? asientoReverso.Acreditar(linea.CuentaContableId, linea.Debe, linea.SocioId, linea.Referencia)
                : asientoReverso.Debitar(linea.CuentaContableId, linea.Haber, linea.SocioId, linea.Referencia);
            if (resLinea.EsFallo)
            {
                return resLinea.Error;
            }
        }

        var espejoRes = asientoReverso.ValidarEspejoDe(asientoOriginal);
        if (espejoRes.EsFallo)
        {
            return espejoRes.Error;
        }

        using (_sesion.AmbitoSistema())
        {
            await _asientos.InsertarBorradorYDetalles(tx, asientoReverso, ct).ConfigureAwait(false);
            var aprobacionAsiento = asientoReverso.Aprobar(AsientoContable.UsuarioSistemaId);
            if (aprobacionAsiento.EsFallo)
            {
                return aprobacionAsiento.Error;
            }

            await _asientos
                .Aprobar(tx, asientoReverso.AsientoId, AsientoContable.UsuarioSistemaId, ct)
                .ConfigureAwait(false);
        }

        // Orden paso 2: insertar la transacción de reverso con reversa_de_id y asiento espejo.
        var transaccionReversoId = Guid.CreateVersion7();
        var comprobanteReverso = await _transacciones.GenerarSiguienteComprobante(tx, fecha, ct).ConfigureAwait(false);
        var ahoraUtc = _reloj.GetUtcNow().ToUniversalTime();
        var hashRegistro = CalcularHashTransaccionReverso(
            transaccionReversoId,
            comprobanteReverso,
            turnoEfectivoId,
            original.TipoId,
            original.SocioId,
            original.ProveedorId,
            original.DocumentoSoporte,
            fecha,
            ahoraUtc,
            original.ValorCentavos,
            original.TransaccionId,
            motivoLimpio,
            actorId,
            aprobadorEfectivo,
            asientoReverso.AsientoId,
            comando.SolicitudAprobacionId);

        await _repositorio
            .InsertarTransaccionReverso(
                tx,
                transaccionReversoId,
                comprobanteReverso,
                turnoEfectivoId,
                original.TipoId,
                original.SocioId,
                original.ProveedorId,
                original.DocumentoSoporte,
                fecha,
                ahoraUtc,
                original.ValorCentavos,
                original.TransaccionId,
                motivoLimpio,
                actorId,
                aprobadorEfectivo,
                asientoReverso.AsientoId,
                hashRegistro,
                comando.SolicitudAprobacionId,
                ct)
            .ConfigureAwait(false);

        if (turnoEfectivoId is { } turnoIdAjuste && montoEfectivoARevertir > 0)
        {
            var deltaTurno = string.Equals(original.NaturalezaTipo, "I", StringComparison.Ordinal)
                ? -montoEfectivoARevertir
                : montoEfectivoARevertir;
            var ajustado = await _repositorio
                .AjustarSaldoSistemaTurno(tx, turnoIdAjuste, deltaTurno, ct)
                .ConfigureAwait(false);
            if (!ajustado)
            {
                return Error.Funcional(
                    "E-TES-SALDO-TURNO-INSUFICIENTE",
                    "El saldo de efectivo del turno abierto es insuficiente para completar el reverso.");
            }
        }

        // Orden paso 3: compensar los efectos operativos de la transacción original.
        var compensacionRes = await _compensarReverso
            .EjecutarEnTransaccion(
                tx,
                new SolicitudCompensacionReverso(
                    original.TransaccionId,
                    transaccionReversoId,
                    fecha,
                    comando.CargoSocioId),
                ct)
            .ConfigureAwait(false);
        if (compensacionRes.EsFallo)
        {
            return compensacionRes.Error;
        }

        // Orden paso 4: marcar la transacción original como REVERTIDA (estado = 'R').
        var marcada = await _repositorio
            .MarcarTransaccionOriginalRevertida(tx, original.TransaccionId, ct)
            .ConfigureAwait(false);
        if (!marcada)
        {
            return Error.Funcional(
                CodigosError.Tes004,
                "No se pudo marcar la transacción original como revertida.");
        }

        var comp = compensacionRes.Valor;
        var dto = new TransaccionRevertidaDto(
            original.TransaccionId,
            transaccionReversoId,
            comprobanteReverso,
            asientoReverso.AsientoId,
            asientoReverso.Numero,
            original.CodigoTipo,
            original.ValorCentavos,
            fecha,
            comp.TipoCompensacion,
            comp.MovimientosAhorroCompensados,
            comp.CuotasRestauradas,
            comp.CreditoRestauradoId,
            comp.EstadoCreditoResultante,
            comp.CargoRestauradoId,
            turnoEfectivoId,
            aprobadorEfectivo,
            comando.SolicitudAprobacionId,
            huella);

        return new SalidaComando<TransaccionRevertidaDto>(
            transaccionReversoId.ToString("D", CultureInfo.InvariantCulture),
            dto);
    }

    private static string FormarGlosaAsiento(string comprobanteOriginal, string motivo)
    {
        var texto = string.Concat("Reverso de transacción ", comprobanteOriginal, ": ", motivo);
        return texto.Length > AsientoContable.LongitudMaximaTexto
            ? texto[..AsientoContable.LongitudMaximaTexto]
            : texto;
    }

    private static string CalcularHuellaIntencion(RevertirTransaccionComando comando, string motivoLimpio)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(new
        {
            TransaccionOriginalId = comando.TransaccionOriginalId.ToString("D", CultureInfo.InvariantCulture),
            Motivo = motivoLimpio,
            TurnoId = comando.TurnoId?.ToString("D", CultureInfo.InvariantCulture),
            SolicitudAprobacionId = comando.SolicitudAprobacionId?.ToString("D", CultureInfo.InvariantCulture),
            CargoSocioId = comando.CargoSocioId?.ToString("D", CultureInfo.InvariantCulture),
        });
        return Convert.ToHexStringLower(SHA256.HashData(payload));
    }

    private static string CalcularHashTransaccionReverso(
        Guid transaccionId,
        string comprobante,
        Guid? turnoId,
        Guid tipoId,
        Guid? socioId,
        Guid? proveedorId,
        string? documentoSoporte,
        DateOnly fechaContable,
        DateTimeOffset fechaHoraRealUtc,
        long valorCentavos,
        Guid reversaDeId,
        string motivoReverso,
        Guid registradoPor,
        Guid? aprobadoPor,
        Guid asientoId,
        Guid? solicitudAprobacionId)
    {
        var texto = string.Join(
            '|',
            transaccionId.ToString("D", CultureInfo.InvariantCulture),
            comprobante,
            turnoId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
            tipoId.ToString("D", CultureInfo.InvariantCulture),
            socioId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
            proveedorId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
            documentoSoporte ?? string.Empty,
            fechaContable.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            fechaHoraRealUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            valorCentavos.ToString(CultureInfo.InvariantCulture),
            reversaDeId.ToString("D", CultureInfo.InvariantCulture),
            motivoReverso,
            registradoPor.ToString("D", CultureInfo.InvariantCulture),
            aprobadoPor?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
            asientoId.ToString("D", CultureInfo.InvariantCulture),
            solicitudAprobacionId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty);

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(texto)));
    }

    private sealed class EstrategiaRevertir(
        ServicioRevertirTransaccion servicio,
        RevertirTransaccionComando comando,
        string motivoLimpio,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<TransaccionRevertidaDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionRevertirTransaccion;

        public string EntidadTabla => TablaTransaccion;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarActorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<TransaccionRevertidaDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarEnTransaccionAsync(transaccion, comando, motivoLimpio, actorId, huella, ct);

        public Resultado<TransaccionRevertidaDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var previo = existente.Como<TransaccionRevertidaDto>();
            return string.Equals(previo.HuellaIntencion, huella, StringComparison.Ordinal)
                ? previo
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado para revertir una transacción distinta.");
        }
    }
}
