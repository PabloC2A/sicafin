using System.Globalization;
using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Aplicacion.Tesoreria;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Tesoreria;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.Tesoreria;

/// <summary>
/// Adaptador gRPC del módulo D9 Tesorería e inversiones (<c>SCRUM-98 / SCRUM-122 / SCRUM-150 / SCRUM-151</c>);
/// traduce los mensajes de transporte y delega sin acoplarse a <c>SICAFIN.Dominio</c>.
/// </summary>
[EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
public sealed class TesoreriaEInversionesGrpc(
    ServicioConciliarCuentaBancaria servicio,
    ServicioRegistrarInversion? servicioInversion = null,
    ServicioRegistrarOrdenDePago? servicioOrdenPago = null,
    ServicioRegistrarOrdenDeIngreso? servicioOrdenIngreso = null)
    : ServicioTesoreriaEInversiones.ServicioTesoreriaEInversionesBase
{
    private readonly ServicioConciliarCuentaBancaria _servicio =
        servicio ?? throw new ArgumentNullException(nameof(servicio));

    private readonly ServicioRegistrarInversion? _servicioInversion = servicioInversion;

    /// <summary>Registra una entidad financiera o actualiza su tipo y código (<c>SCRUM-98 CA-2/CA-3</c>).</summary>
    public override async Task<RegistrarOActualizarEntidadSfnRespuesta> RegistrarOActualizarEntidadSfn(
        RegistrarOActualizarEntidadSfnSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloEntidad("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.PersonaId, out var personaId))
        {
            return FalloEntidad("E-TES-ENTIDAD-DATOS", "El identificador de la persona no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuidOpcional(request.EntidadSfnId, out var entidadSfnId))
        {
            return FalloEntidad("E-TES-ENTIDAD-DATOS", "El identificador de la entidad financiera no tiene el formato UUID requerido.", false);
        }

        var comando = new RegistrarOActualizarEntidadSfnComando(
            comandoId,
            personaId,
            request.Tipo,
            request.CodigoEntidad,
            entidadSfnId);

        var respuesta = await _servicio
            .RegistrarOActualizarEntidadSfn(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloEntidad(
                respuesta.Error?.Codigo ?? "E-TES-ENTIDAD-DATOS",
                respuesta.Error?.Mensaje ?? "No se pudo registrar o actualizar la entidad financiera.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        return new RegistrarOActualizarEntidadSfnRespuesta
        {
            Exito = true,
            Entidad = new EntidadSfnContrato
            {
                EntidadSfnId = datos.EntidadSfnId.ToString("D"),
                PersonaId = datos.PersonaId.ToString("D"),
                Tipo = datos.Tipo,
                CodigoEntidad = datos.CodigoEntidad,
                FueActualizada = datos.FueActualizada,
            },
        };
    }

    /// <summary>Registra una cuenta institucional y opcionalmente su entidad financiera (<c>SCRUM-98 CA-2</c>).</summary>
    public override async Task<RegistrarCuentaInstitucionalRespuesta> RegistrarCuentaInstitucional(
        RegistrarCuentaInstitucionalSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloCuenta("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuidOpcional(request.EntidadSfnId, out var entidadSfnId))
        {
            return FalloCuenta("E-TES-CUENTA-DATOS", "El identificador de la entidad financiera no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuidOpcional(request.PersonaEntidadId, out var personaEntidadId))
        {
            return FalloCuenta("E-TES-ENTIDAD-DATOS", "El identificador de la persona de la entidad no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.CuentaContableId, out var cuentaContableId))
        {
            return FalloCuenta("E-TES-CUENTA-DATOS", "El identificador de la cuenta contable no tiene el formato UUID requerido.", false);
        }

        var comando = new RegistrarCuentaInstitucionalComando(
            comandoId,
            entidadSfnId,
            personaEntidadId,
            string.IsNullOrWhiteSpace(request.TipoEntidad) ? null : request.TipoEntidad,
            string.IsNullOrWhiteSpace(request.CodigoEntidad) ? null : request.CodigoEntidad,
            request.Numero,
            request.TipoCuenta,
            request.FirmasAutorizadas,
            cuentaContableId);

        var respuesta = await _servicio
            .RegistrarCuentaInstitucional(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloCuenta(
                respuesta.Error?.Codigo ?? "E-TES-CUENTA-DATOS",
                respuesta.Error?.Mensaje ?? "No se pudo registrar la cuenta institucional.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        return new RegistrarCuentaInstitucionalRespuesta
        {
            Exito = true,
            Cuenta = new CuentaInstitucionalContrato
            {
                CuentaInstId = datos.CuentaInstId.ToString("D"),
                EntidadSfnId = datos.EntidadSfnId.ToString("D"),
                Numero = datos.Numero,
                Tipo = datos.Tipo,
                FirmasAutorizadas = datos.FirmasAutorizadas,
                CuentaContableId = datos.CuentaContableId.ToString("D"),
                EntidadRegistradaEnOperacion = datos.EntidadRegistradaEnOperacion,
            },
        };
    }

    /// <summary>Registra los movimientos del estado de cuenta bancario (<c>SCRUM-98 CA-1/CA-2</c>).</summary>
    public override async Task<RegistrarMovimientosBancariosRespuesta> RegistrarMovimientosBancarios(
        RegistrarMovimientosBancariosSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloMovimientos("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuidOpcional(request.CuentaInstId, out var cuentaInstId))
        {
            return FalloMovimientos("E-TES-CUENTA-DATOS", "El identificador de la cuenta institucional no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuidOpcional(request.EntidadSfnId, out var entidadSfnId))
        {
            return FalloMovimientos("E-TES-ENTIDAD-DATOS", "El identificador de la entidad financiera no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuidOpcional(request.PersonaEntidadId, out var personaEntidadId))
        {
            return FalloMovimientos("E-TES-ENTIDAD-DATOS", "El identificador de la persona de la entidad no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuidOpcional(request.CuentaContableId, out var cuentaContableId))
        {
            return FalloMovimientos("E-TES-CUENTA-DATOS", "El identificador de la cuenta contable no tiene el formato UUID requerido.", false);
        }

        var movimientos = new List<MovimientoBancarioEntradaComando>(request.Movimientos.Count);
        foreach (var item in request.Movimientos)
        {
            if (!IntentarParsearFecha(item.Fecha, out var fecha))
            {
                return FalloMovimientos("E-TES-MOVIMIENTO-DATOS", "La fecha del movimiento bancario debe tener formato ISO AAAA-MM-DD.", false);
            }

            if (!IntentarParsearUuidOpcional(item.TransaccionId, out var transaccionId))
            {
                return FalloMovimientos("E-TES-MOVIMIENTO-DATOS", "El identificador de la transacción vinculada no tiene el formato UUID requerido.", false);
            }

            movimientos.Add(new MovimientoBancarioEntradaComando(
                item.Tipo,
                fecha,
                item.Valor?.Centavos ?? 0L,
                string.IsNullOrWhiteSpace(item.Referencia) ? null : item.Referencia,
                transaccionId));
        }

        var comando = new RegistrarMovimientosBancariosComando(
            comandoId,
            cuentaInstId,
            movimientos,
            entidadSfnId,
            personaEntidadId,
            string.IsNullOrWhiteSpace(request.TipoEntidad) ? null : request.TipoEntidad,
            string.IsNullOrWhiteSpace(request.CodigoEntidad) ? null : request.CodigoEntidad,
            string.IsNullOrWhiteSpace(request.NumeroCuenta) ? null : request.NumeroCuenta,
            string.IsNullOrWhiteSpace(request.TipoCuenta) ? null : request.TipoCuenta,
            string.IsNullOrWhiteSpace(request.FirmasAutorizadas) ? null : request.FirmasAutorizadas,
            cuentaContableId);

        var respuesta = await _servicio
            .RegistrarMovimientos(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloMovimientos(
                respuesta.Error?.Codigo ?? "E-TES-MOVIMIENTO-DATOS",
                respuesta.Error?.Mensaje ?? "No se pudieron registrar los movimientos bancarios.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        var lote = new MovimientosBancariosRegistradosContrato
        {
            CuentaInstId = datos.CuentaInstId.ToString("D"),
            EntidadSfnId = datos.EntidadSfnId.ToString("D"),
            CuentaRegistradaEnOperacion = datos.CuentaRegistradaEnOperacion,
            EntidadRegistradaEnOperacion = datos.EntidadRegistradaEnOperacion,
        };

        foreach (var mov in datos.Movimientos)
        {
            lote.Movimientos.Add(new MovimientoBancarioContrato
            {
                MovBancoId = mov.MovBancoId.ToString("D"),
                Tipo = mov.Tipo,
                CuentaInstId = mov.CuentaInstId.ToString("D"),
                TransaccionId = mov.TransaccionId?.ToString("D") ?? string.Empty,
                Fecha = mov.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Valor = new Dinero { Centavos = mov.ValorCentavos },
                Referencia = mov.Referencia ?? string.Empty,
            });
        }

        return new RegistrarMovimientosBancariosRespuesta
        {
            Exito = true,
            Lote = lote,
        };
    }

    /// <summary>Concilia el mes de una cuenta institucional y devuelve sus partidas (<c>SCRUM-98 CA-1</c>).</summary>
    public override async Task<ConciliarCuentaBancariaRespuesta> ConciliarCuentaBancaria(
        ConciliarCuentaBancariaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloConciliar("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.CuentaInstId, out var cuentaInstId))
        {
            return FalloConciliar("E-TES-CONCILIACION-DATOS", "El identificador de la cuenta institucional no tiene el formato UUID requerido.", false);
        }

        var comando = new ConciliarCuentaBancariaComando(
            comandoId,
            cuentaInstId,
            request.Periodo,
            request.SaldoEstadoCuenta?.Centavos ?? 0L);

        var respuesta = await _servicio
            .Conciliar(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloConciliar(
                respuesta.Error?.Codigo ?? "E-TES-CONCILIACION-DATOS",
                respuesta.Error?.Mensaje ?? "No se pudo ejecutar la conciliación bancaria.",
                respuesta.Error?.EsTecnico ?? false);
        }

        return new ConciliarCuentaBancariaRespuesta
        {
            Exito = true,
            Conciliacion = MapearConciliacion(respuesta.Datos),
        };
    }

    /// <summary>Consulta en solo lectura una conciliación bancaria registrada.</summary>
    public override async Task<ConsultarConciliacionBancariaRespuesta> ConsultarConciliacionBancaria(
        ConsultarConciliacionBancariaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ConciliacionId, out var conciliacionId))
        {
            return FalloConsultar("E-TES-CONCILIACION-DATOS", "El identificador de la conciliación no tiene el formato UUID requerido.", false);
        }

        var respuesta = await _servicio
            .ConsultarConciliacion(conciliacionId, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloConsultar(
                respuesta.Error?.Codigo ?? "E-TES-CONCILIACION-NO-ENCONTRADA",
                respuesta.Error?.Mensaje ?? "No se pudo consultar la conciliación bancaria.",
                respuesta.Error?.EsTecnico ?? false);
        }

        return new ConsultarConciliacionBancariaRespuesta
        {
            Exito = true,
            Conciliacion = MapearConciliacion(respuesta.Datos),
        };
    }

    /// <summary>Registra y contabiliza una inversión financiera institucional (<c>SCRUM-122 / CU-D9.2</c>).</summary>
    public override async Task<RegistrarInversionRespuesta> RegistrarInversion(
        RegistrarInversionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (_servicioInversion is null)
        {
            return FalloRegistrarInversion("E-TES-SERVICIO-NO-DISPONIBLE", "El servicio de registro de inversiones no está configurado.", true);
        }

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloRegistrarInversion("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.EntidadSfnId, out var entidadSfnId))
        {
            return FalloRegistrarInversion("E-TES-INVERSION-DATOS", "El identificador de la entidad financiera no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearFechaOpcional(request.Apertura, out var apertura))
        {
            return FalloRegistrarInversion("E-TES-INVERSION-DATOS", "La fecha de apertura debe tener formato ISO AAAA-MM-DD.", false);
        }

        if (!IntentarParsearFechaOpcional(request.Vencimiento, out var vencimiento))
        {
            return FalloRegistrarInversion("E-TES-INVERSION-DATOS", "La fecha de vencimiento debe tener formato ISO AAAA-MM-DD.", false);
        }

        if (!IntentarParsearUuidOpcional(request.CuentaContableId, out var cuentaContableId))
        {
            return FalloRegistrarInversion("E-TES-INVERSION-DATOS", "El identificador de la cuenta contable no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuidOpcional(request.ResolucionId, out var resolucionId))
        {
            return FalloRegistrarInversion("E-TES-INVERSION-DATOS", "El identificador de la resolución no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuidOpcional(request.SolicitudAprobacionId, out var solicitudAprobacionId))
        {
            return FalloRegistrarInversion("E-TES-INVERSION-DATOS", "El identificador de la solicitud de aprobación no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuidOpcional(request.TipoTransaccionId, out var tipoTransaccionId))
        {
            return FalloRegistrarInversion("E-TES-INVERSION-DATOS", "El identificador del tipo de transacción no tiene el formato UUID requerido.", false);
        }

        var comando = new RegistrarInversionComando(
            comandoId,
            entidadSfnId,
            request.Tipo,
            request.Monto?.Centavos ?? 0L,
            request.Tasa?.Millonesimas ?? 0L,
            apertura,
            request.PlazoDias > 0 ? request.PlazoDias : null,
            vencimiento,
            request.BaseDias > 0 ? request.BaseDias : null,
            string.IsNullOrWhiteSpace(request.PeriodicidadPagoInteres) ? null : request.PeriodicidadPagoInteres,
            cuentaContableId,
            resolucionId,
            solicitudAprobacionId,
            tipoTransaccionId,
            string.IsNullOrWhiteSpace(request.Glosa) ? null : request.Glosa,
            string.IsNullOrWhiteSpace(request.DocumentoSoporte) ? null : request.DocumentoSoporte);

        var respuesta = await _servicioInversion
            .RegistrarInversion(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloRegistrarInversion(
                respuesta.Error?.Codigo ?? "E-TES-INVERSION-DATOS",
                respuesta.Error?.Mensaje ?? "No se pudo registrar la inversión.",
                respuesta.Error?.EsTecnico ?? false);
        }

        return new RegistrarInversionRespuesta
        {
            Exito = true,
            Inversion = MapearInversion(respuesta.Datos),
        };
    }

    /// <summary>Consulta en solo lectura una inversión financiera registrada (<c>SCRUM-122</c>).</summary>
    public override async Task<ConsultarInversionRespuesta> ConsultarInversion(
        ConsultarInversionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (_servicioInversion is null)
        {
            return FalloConsultarInversion("E-TES-SERVICIO-NO-DISPONIBLE", "El servicio de registro de inversiones no está configurado.", true);
        }

        if (!IntentarParsearUuid(request.InversionId, out var inversionId))
        {
            return FalloConsultarInversion("E-TES-INVERSION-DATOS", "El identificador de la inversión no tiene el formato UUID requerido.", false);
        }

        var respuesta = await _servicioInversion
            .ConsultarInversion(inversionId, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloConsultarInversion(
                respuesta.Error?.Codigo ?? "E-TES-INVERSION-NO-ENCONTRADA",
                respuesta.Error?.Mensaje ?? "No se pudo consultar la inversión.",
                respuesta.Error?.EsTecnico ?? false);
        }

        return new ConsultarInversionRespuesta
        {
            Exito = true,
            Inversion = MapearInversion(respuesta.Datos),
        };
    }

    private static InversionContrato MapearInversion(InversionDto datos)
    {
        var contrato = new InversionContrato
        {
            InversionId = datos.InversionId.ToString("D"),
            EntidadSfnId = datos.EntidadSfnId.ToString("D"),
            CodigoEntidad = datos.CodigoEntidad,
            TipoEntidad = datos.TipoEntidad,
            Tipo = datos.Tipo,
            Monto = new Dinero { Centavos = datos.MontoCentavos },
            Tasa = new Tasa { Millonesimas = datos.TasaMillonesimas },
            Apertura = datos.Apertura.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Vencimiento = datos.Vencimiento.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            PlazoDias = datos.PlazoDias,
            Estado = datos.Estado,
            BaseDias = datos.BaseDias,
            PeriodicidadPagoInteres = datos.PeriodicidadPagoInteres,
            InteresDevengado = new Dinero { Centavos = datos.InteresDevengadoCentavos },
            RetencionIr = new Dinero { Centavos = datos.RetencionIrCentavos },
            RendimientoProyectado = new Dinero { Centavos = datos.RendimientoProyectadoCentavos },
            CuentaContableId = datos.CuentaContableId?.ToString("D") ?? string.Empty,
            AsientoId = datos.AsientoId?.ToString("D") ?? string.Empty,
            TransaccionId = datos.TransaccionId?.ToString("D") ?? string.Empty,
            Comprobante = datos.Comprobante ?? string.Empty,
            NumeroAsiento = datos.NumeroAsiento ?? string.Empty,
            ResolucionId = datos.ResolucionId?.ToString("D") ?? string.Empty,
        };

        foreach (var cuota in datos.Cronograma)
        {
            contrato.Cronograma.Add(new CuotaCronogramaInversionContrato
            {
                NumeroCuota = cuota.NumeroCuota,
                FechaPago = cuota.FechaPago.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                DiasPeriodo = cuota.DiasPeriodo,
                RendimientoEstimado = new Dinero { Centavos = cuota.RendimientoEstimadoCentavos },
            });
        }

        return contrato;
    }

    private static ConciliacionBancariaContrato MapearConciliacion(ConciliacionBancariaDto datos)
    {
        var contrato = new ConciliacionBancariaContrato
        {
            ConciliacionId = datos.ConciliacionId.ToString("D"),
            CuentaInstId = datos.CuentaInstId.ToString("D"),
            Periodo = datos.Periodo,
            SaldoEstadoCuenta = new Dinero { Centavos = datos.SaldoEstadoCuentaCentavos },
            SaldoLibros = new Dinero { Centavos = datos.SaldoLibrosCentavos },
            Diferencia = new Dinero { Centavos = datos.DiferenciaCentavos },
            ElaboradoPor = datos.ElaboradoPor.ToString("D"),
            RevisadoPor = datos.RevisadoPor?.ToString("D") ?? string.Empty,
            EstaCuadrada = datos.EstaCuadrada,
        };

        foreach (var partida in datos.Partidas)
        {
            contrato.Partidas.Add(new PartidaConciliatoriaContrato
            {
                MovBancoId = partida.MovBancoId?.ToString("D") ?? string.Empty,
                TransaccionId = partida.TransaccionId?.ToString("D") ?? string.Empty,
                AsientoId = partida.AsientoId?.ToString("D") ?? string.Empty,
                Tipo = partida.Tipo,
                Fecha = partida.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Valor = new Dinero { Centavos = partida.ValorCentavos },
                Referencia = partida.Referencia ?? string.Empty,
                Categoria = partida.Categoria,
                Descripcion = partida.Descripcion,
            });
        }

        return contrato;
    }

    private static bool IntentarParsearUuid(string? texto, out Guid valor) =>
        Guid.TryParseExact(texto?.Trim(), "D", out valor) && valor != Guid.Empty;

    private static bool IntentarParsearUuidOpcional(string? texto, out Guid? valor)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            valor = null;
            return true;
        }

        if (IntentarParsearUuid(texto, out var parsed))
        {
            valor = parsed;
            return true;
        }

        valor = null;
        return false;
    }

    private static bool IntentarParsearFecha(string? texto, out DateOnly fecha) =>
        DateOnly.TryParseExact(
            texto?.Trim(),
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out fecha);

    private static bool IntentarParsearFechaOpcional(string? texto, out DateOnly? fecha)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            fecha = null;
            return true;
        }

        if (IntentarParsearFecha(texto, out var parsed))
        {
            fecha = parsed;
            return true;
        }

        fecha = null;
        return false;
    }

    private static Error CrearError(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Codigo = codigo,
            Mensaje = mensaje,
            Tipo = esTecnico ? TipoError.Tecnico : TipoError.Funcional,
        };

    private static RegistrarOActualizarEntidadSfnRespuesta FalloEntidad(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    private static RegistrarCuentaInstitucionalRespuesta FalloCuenta(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    private static RegistrarMovimientosBancariosRespuesta FalloMovimientos(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    private static ConciliarCuentaBancariaRespuesta FalloConciliar(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    private static ConsultarConciliacionBancariaRespuesta FalloConsultar(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    private static RegistrarInversionRespuesta FalloRegistrarInversion(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    private static ConsultarInversionRespuesta FalloConsultarInversion(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    /// <summary>Registra una orden de pago propia en efectivo (<c>CU-D9.5 / SCRUM-150</c>).</summary>
    public override async Task<RegistrarOrdenPagoRespuesta> RegistrarOrdenPago(
        RegistrarOrdenPagoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (servicioOrdenPago is null)
        {
            return new() { Exito = false, Error = CrearError("E-COM-SERVICIO-NO-CONFIGURADO", "El servicio de órdenes de pago no está configurado.", true) };
        }

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId)
            || !IntentarParsearUuid(request.PersonaBeneficiarioId, out var personaId)
            || !IntentarParsearUuidOpcional(request.TurnoId, out var turnoId)
            || !IntentarParsearUuidOpcional(request.ProveedorId, out var proveedorId)
            || !IntentarParsearUuidOpcional(request.SolicitudAprobacionId, out var solicitudId)
            || !IntentarParsearUuidOpcional(request.AprobadoPor, out var aprobadoPor))
        {
            return new() { Exito = false, Error = CrearError("E-COM-SOLICITUD", "Revise los identificadores UUID enviados en la orden de pago.", false) };
        }

        var res = await servicioOrdenPago.RegistrarOrdenPago(
            new RegistrarOrdenDePagoComando(
                comandoId,
                turnoId,
                personaId,
                proveedorId,
                request.BeneficiarioNombre,
                request.Concepto,
                request.Monto?.Centavos ?? 0,
                request.DocumentoSoporte,
                string.IsNullOrWhiteSpace(request.CodigoCuentaContable) ? null : request.CodigoCuentaContable,
                solicitudId,
                aprobadoPor),
            context.CancellationToken).ConfigureAwait(false);
        if (res.EsFallo)
        {
            return new() { Exito = false, Error = CrearError(res.Error.Codigo, res.Error.Mensaje, res.Error.EsTecnico) };
        }

        var d = res.Datos!;
        return new RegistrarOrdenPagoRespuesta
        {
            Exito = true,
            PendienteDobleFirma = d.PendienteDobleFirma,
            SolicitudAprobacionId = d.SolicitudAprobacionId?.ToString("D") ?? string.Empty,
            IntencionFinancieraId = d.IntencionFinancieraId?.ToString("D") ?? string.Empty,
            TransaccionId = d.TransaccionId?.ToString("D") ?? string.Empty,
            Comprobante = d.Comprobante ?? string.Empty,
            AsientoId = d.AsientoId?.ToString("D") ?? string.Empty,
            NumeroAsiento = d.NumeroAsiento ?? string.Empty,
            TurnoId = d.TurnoId.ToString("D"),
            FechaContable = d.FechaContable.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Monto = new Dinero { Centavos = d.MontoCentavos },
            SaldoSistemaTurnoResultante = new Dinero { Centavos = d.SaldoSistemaTurnoResultanteCentavos },
            BeneficiarioNombre = d.BeneficiarioNombre,
            Concepto = d.Concepto,
            DocumentoSoporte = d.DocumentoSoporte,
        };
    }

    /// <summary>Registra una orden de ingreso propia en efectivo (<c>CU-D9.6 / SCRUM-151</c>).</summary>
    public override async Task<RegistrarOrdenIngresoRespuesta> RegistrarOrdenIngreso(
        RegistrarOrdenIngresoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (servicioOrdenIngreso is null)
        {
            return new() { Exito = false, Error = CrearError("E-COM-SERVICIO-NO-CONFIGURADO", "El servicio de órdenes de ingreso no está configurado.", true) };
        }

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId)
            || !IntentarParsearUuid(request.PersonaEntregaId, out var personaId)
            || !IntentarParsearUuidOpcional(request.TurnoId, out var turnoId)
            || !IntentarParsearUuidOpcional(request.SocioId, out var socioId)
            || !IntentarParsearUuidOpcional(request.SolicitudAprobacionId, out var solicitudId)
            || !IntentarParsearUuidOpcional(request.AprobadoPor, out var aprobadoPor))
        {
            return new() { Exito = false, Error = CrearError("E-COM-SOLICITUD", "Revise los identificadores UUID enviados en la orden de ingreso.", false) };
        }

        DatosFormularioLicitudEntrada? licitud = null;
        if (request.FormularioLicitud is { } fl)
        {
            if (!IntentarParsearUuidOpcional(fl.ArchivoId, out var archivoId))
            {
                return new() { Exito = false, Error = CrearError("E-COM-SOLICITUD", "El identificador del archivo de licitud no es válido.", false) };
            }

            licitud = new DatosFormularioLicitudEntrada(fl.BeneficiarioFinal, fl.OrigenFondos, fl.DestinoFondos, fl.Forma, archivoId);
        }

        var res = await servicioOrdenIngreso.RegistrarOrdenIngreso(
            new RegistrarOrdenDeIngresoComando(
                comandoId,
                turnoId,
                personaId,
                socioId,
                request.QuienEntregaNombre,
                request.Concepto,
                request.Monto?.Centavos ?? 0,
                string.IsNullOrWhiteSpace(request.DocumentoSoporte) ? null : request.DocumentoSoporte,
                string.IsNullOrWhiteSpace(request.CodigoCuentaContable) ? null : request.CodigoCuentaContable,
                solicitudId,
                aprobadoPor,
                licitud),
            context.CancellationToken).ConfigureAwait(false);
        if (res.EsFallo)
        {
            return new() { Exito = false, Error = CrearError(res.Error.Codigo, res.Error.Mensaje, res.Error.EsTecnico) };
        }

        var d = res.Datos!;
        return new RegistrarOrdenIngresoRespuesta
        {
            Exito = true,
            PendienteDobleFirma = d.PendienteDobleFirma,
            SolicitudAprobacionId = d.SolicitudAprobacionId?.ToString("D") ?? string.Empty,
            IntencionFinancieraId = d.IntencionFinancieraId?.ToString("D") ?? string.Empty,
            TransaccionId = d.TransaccionId?.ToString("D") ?? string.Empty,
            Comprobante = d.Comprobante ?? string.Empty,
            AsientoId = d.AsientoId?.ToString("D") ?? string.Empty,
            NumeroAsiento = d.NumeroAsiento ?? string.Empty,
            TurnoId = d.TurnoId.ToString("D"),
            FechaContable = d.FechaContable.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Monto = new Dinero { Centavos = d.MontoCentavos },
            SaldoSistemaTurnoResultante = new Dinero { Centavos = d.SaldoSistemaTurnoResultanteCentavos },
            FormularioLicitudId = d.FormularioLicitudId?.ToString("D") ?? string.Empty,
            QuienEntregaNombre = d.QuienEntregaNombre,
            Concepto = d.Concepto,
        };
    }
}
