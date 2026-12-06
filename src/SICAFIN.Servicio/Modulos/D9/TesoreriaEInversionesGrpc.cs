using System.Globalization;
using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.D9;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D9;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D9;

/// <summary>
/// Adaptador gRPC del módulo D9 Tesorería e inversiones (<c>SCRUM-98 / CU-D9.1</c>);
/// traduce los mensajes de transporte y delega en <see cref="ServicioConciliarCuentaBancaria"/>
/// sin acoplarse a <c>SICAFIN.Dominio</c>.
/// </summary>
[EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
public sealed class TesoreriaEInversionesGrpc(
    ServicioConciliarCuentaBancaria servicio)
    : ServicioTesoreriaEInversiones.ServicioTesoreriaEInversionesBase
{
    private readonly ServicioConciliarCuentaBancaria _servicio =
        servicio ?? throw new ArgumentNullException(nameof(servicio));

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
}
