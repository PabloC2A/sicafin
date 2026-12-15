using System.Globalization;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.CajaOperativa;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Contratos.CajaOperativa;
using SICAFIN.Contratos.Comun;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.CajaOperativa;

/// <summary>Adaptador gRPC de los casos de uso de ventanilla.</summary>
public sealed class VentanillaGrpc(
    ServicioAbrirTurno servicio,
    ServicioCerrarTurnoConArqueo? cierreTurno = null,
    ServicioDepositarAhorro? depositarAhorro = null,
    ServicioRetirarAhorro? retirarAhorro = null,
    ServicioCobrarCargoDelSocio? cobrarCargo = null,
    ServicioMoverEfectivoConLaBoveda? moverEfectivoBoveda = null,
    ServicioCobrarCuotaDeCredito? cobrarCuota = null,
    ServicioTransferirEntreCuentas? transferirEntreCuentas = null) : ServicioVentanilla.ServicioVentanillaBase
{
    /// <inheritdoc />
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<AbrirTurnoRespuesta> AbrirTurno(
        AbrirTurnoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId) || comandoId == Guid.Empty)
        {
            return Rechazar("E-COM-COMANDO-ID", "El identificador del comando no tiene formato UUID válido.");
        }

        if (!Guid.TryParseExact(request.CajaId, "D", out var cajaId) || cajaId == Guid.Empty)
        {
            return Rechazar("E-TES-TURNO-CAJA-NO-ENCONTRADA", "El identificador de la caja no tiene formato UUID válido.");
        }

        if (request.SaldoInicial is not { } saldoInicial)
        {
            return Rechazar("E-TES-TURNO-SALDO-INVALIDO", "Declare el saldo inicial de la caja, incluso si es cero.");
        }

        var resultado = await servicio.AbrirTurno(
            new AbrirTurnoComando(comandoId, cajaId, saldoInicial.Centavos), context.CancellationToken).ConfigureAwait(false);

        if (resultado.EsFallo)
        {
            return Rechazar(resultado.Error.Codigo, resultado.Error.Mensaje,
                resultado.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional);
        }

        var turno = resultado.Datos!;
        return new AbrirTurnoRespuesta
        {
            Exito = true,
            TurnoId = turno.TurnoId.ToString("D"),
            CajaId = turno.CajaId.ToString("D"),
            CajeroId = turno.CajeroId.ToString("D"),
            Fecha = turno.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            SaldoInicial = new Dinero { Centavos = turno.SaldoInicialCentavos },
            SaldoSistema = new Dinero { Centavos = turno.SaldoSistemaCentavos },
            Estado = turno.Estado,
        };
    }

    /// <inheritdoc />
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ArquearTurnoRespuesta> ArquearTurno(
        ArquearTurnoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (cierreTurno is null)
        {
            return RechazarArqueo("E-COM-SERVICIO-NO-CONFIGURADO", "El servicio de cierre de turno con arqueo no está configurado.", TipoError.Tecnico);
        }

        Guid? turnoId = null;
        if (!string.IsNullOrWhiteSpace(request.TurnoId))
        {
            if (!Guid.TryParseExact(request.TurnoId, "D", out var parsedTurnoId) || parsedTurnoId == Guid.Empty)
            {
                return RechazarArqueo("E-TES-TURNO-ID-INVALIDO", "El identificador del turno no tiene formato UUID válido.");
            }

            turnoId = parsedTurnoId;
        }

        if (!TryMapearDetalles(request.Detalles, out var detalles))
        {
            return RechazarArqueo("E-TES-ARQUEO-DENOMINACION-INVALIDA", "Cada renglón del conteo debe incluir una denominación monetaria.");
        }

        var resultado = await cierreTurno.Arquear(
            new ArquearTurnoConsulta(turnoId, detalles),
            context.CancellationToken).ConfigureAwait(false);

        if (resultado.EsFallo)
        {
            return RechazarArqueo(
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional);
        }

        var datos = resultado.Datos!;
        var respuesta = new ArquearTurnoRespuesta
        {
            Exito = true,
            TurnoId = datos.TurnoId.ToString("D"),
            CajaId = datos.CajaId.ToString("D"),
            CajeroId = datos.CajeroId.ToString("D"),
            Fecha = datos.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            TotalSistema = new Dinero { Centavos = datos.TotalSistemaCentavos },
            TotalFisico = new Dinero { Centavos = datos.TotalFisicoCentavos },
            Diferencia = new Dinero { Centavos = datos.DiferenciaCentavos },
            Resultado = datos.Resultado,
            ExigeTestigo = datos.ExigeTestigo,
            RequiereJustificacion = datos.RequiereJustificacion,
        };

        foreach (var d in datos.Detalles)
        {
            respuesta.Detalles.Add(new DetalleConteoContrato
            {
                Denominacion = new Dinero { Centavos = d.DenominacionCentavos },
                Cantidad = d.Cantidad,
            });
        }

        return respuesta;
    }

    /// <inheritdoc />
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<CerrarTurnoConArqueoRespuesta> CerrarTurnoConArqueo(
        CerrarTurnoConArqueoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (cierreTurno is null)
        {
            return RechazarCierre("E-COM-SERVICIO-NO-CONFIGURADO", "El servicio de cierre de turno con arqueo no está configurado.", TipoError.Tecnico);
        }

        if (!Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId) || comandoId == Guid.Empty)
        {
            return RechazarCierre("E-COM-COMANDO-ID", "El identificador del comando no tiene formato UUID válido.");
        }

        Guid? turnoId = null;
        if (!string.IsNullOrWhiteSpace(request.TurnoId))
        {
            if (!Guid.TryParseExact(request.TurnoId, "D", out var parsedTurnoId) || parsedTurnoId == Guid.Empty)
            {
                return RechazarCierre("E-TES-TURNO-ID-INVALIDO", "El identificador del turno no tiene formato UUID válido.");
            }

            turnoId = parsedTurnoId;
        }

        Guid? testigoId = null;
        if (!string.IsNullOrWhiteSpace(request.TestigoId))
        {
            if (!Guid.TryParseExact(request.TestigoId, "D", out var parsedTestigoId) || parsedTestigoId == Guid.Empty)
            {
                return RechazarCierre("E-TES-007", "El identificador del testigo no tiene formato UUID válido.");
            }

            testigoId = parsedTestigoId;
        }

        if (!TryMapearDetalles(request.Detalles, out var detalles))
        {
            return RechazarCierre("E-TES-ARQUEO-DENOMINACION-INVALIDA", "Cada renglón del conteo debe incluir una denominación monetaria.");
        }

        ActaArqueoEntrada? acta = null;
        if (request.Acta is { } actaContrato)
        {
            if (!Guid.TryParseExact(actaContrato.PoliticaRetencionId, "D", out var politicaId) || politicaId == Guid.Empty)
            {
                return RechazarCierre("E-CMP-POLITICA-RETENCION", "La política de retención documental no tiene formato UUID válido.");
            }

            DateOnly? conservarHasta = null;
            if (!string.IsNullOrWhiteSpace(actaContrato.ConservarHasta))
            {
                if (!DateOnly.TryParseExact(actaContrato.ConservarHasta, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fechaConservacion))
                {
                    return RechazarCierre("E-CMP-FECHA-CONSERVACION", "La fecha de conservación del acta debe tener formato AAAA-MM-DD.");
                }

                conservarHasta = fechaConservacion;
            }

            acta = new ActaArqueoEntrada(
                actaContrato.NombreArchivo,
                actaContrato.Clasificacion,
                actaContrato.Contenido.Memory,
                politicaId,
                string.IsNullOrWhiteSpace(actaContrato.HuellaSha256Esperada) ? null : actaContrato.HuellaSha256Esperada,
                actaContrato.HasTamanoBytesDeclarado ? actaContrato.TamanoBytesDeclarado : null,
                conservarHasta);
        }

        var resultado = await cierreTurno.CerrarArqueo(
            new CerrarTurnoConArqueoComando(
                comandoId,
                turnoId,
                detalles,
                testigoId,
                string.IsNullOrWhiteSpace(request.Justificacion) ? null : request.Justificacion,
                acta),
            context.CancellationToken).ConfigureAwait(false);

        if (resultado.EsFallo)
        {
            return RechazarCierre(
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional);
        }

        var datos = resultado.Datos!;
        var respuesta = new CerrarTurnoConArqueoRespuesta
        {
            Exito = true,
            TurnoId = datos.TurnoId.ToString("D"),
            CajaId = datos.CajaId.ToString("D"),
            CajeroId = datos.CajeroId.ToString("D"),
            Fecha = datos.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            EstadoTurno = datos.EstadoTurno,
            ArqueoId = datos.ArqueoId.ToString("D"),
            TipoArqueo = datos.TipoArqueo,
            FechaHoraUtc = datos.FechaHoraUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            TotalSistema = new Dinero { Centavos = datos.TotalSistemaCentavos },
            TotalFisico = new Dinero { Centavos = datos.TotalFisicoCentavos },
            Diferencia = new Dinero { Centavos = datos.DiferenciaCentavos },
            Resultado = datos.Resultado,
            RealizadoPor = datos.RealizadoPor.ToString("D"),
            TestigoId = datos.TestigoId?.ToString("D") ?? string.Empty,
            ArchivoId = datos.ArchivoId.ToString("D"),
            HuellaActaSha256 = datos.HuellaActaSha256,
            TamanoActaBytes = datos.TamanoActaBytes,
            Justificacion = datos.Justificacion ?? string.Empty,
            ExcepcionSinTestigoRegistrada = datos.ExcepcionSinTestigoRegistrada,
            PendienteRegularizar = datos.PendienteRegularizar,
        };

        foreach (var d in datos.Detalles)
        {
            respuesta.Detalles.Add(new DetalleConteoContrato
            {
                Denominacion = new Dinero { Centavos = d.DenominacionCentavos },
                Cantidad = d.Cantidad,
            });
        }

        return respuesta;
    }

    /// <inheritdoc />
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ConsultarCuentaDepositoRespuesta> ConsultarCuentaDeposito(
        ConsultarCuentaDepositoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (depositarAhorro is null)
        {
            return RechazarConsultaCuenta("E-COM-SERVICIO-NO-CONFIGURADO", "El servicio de depósito de ahorro no está configurado.", TipoError.Tecnico);
        }

        Guid? cuentaAhorroId = null;
        if (!string.IsNullOrWhiteSpace(request.CuentaAhorroId))
        {
            if (!Guid.TryParseExact(request.CuentaAhorroId, "D", out var parsedCuentaId) || parsedCuentaId == Guid.Empty)
            {
                return RechazarConsultaCuenta("E-AHO-CUENTA-ID", "El identificador de la cuenta de ahorro no tiene formato UUID válido.");
            }

            cuentaAhorroId = parsedCuentaId;
        }

        var numeroCuenta = string.IsNullOrWhiteSpace(request.NumeroCuenta) ? null : request.NumeroCuenta.Trim();
        var resultado = await depositarAhorro.ConsultarCuenta(
            new ConsultarCuentaDepositoConsulta(cuentaAhorroId, numeroCuenta),
            context.CancellationToken).ConfigureAwait(false);

        if (resultado.EsFallo)
        {
            return RechazarConsultaCuenta(
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional);
        }

        var datos = resultado.Datos!;
        return new ConsultarCuentaDepositoRespuesta
        {
            Exito = true,
            CuentaAhorroId = datos.CuentaAhorroId.ToString("D"),
            NumeroCuenta = datos.NumeroCuenta,
            SocioId = datos.SocioId.ToString("D"),
            PersonaId = datos.PersonaId.ToString("D"),
            EstadoSocio = datos.EstadoSocio,
            IdentificacionTitular = datos.IdentificacionTitular,
            NombreTitular = datos.NombreTitular,
            EstadoCuenta = datos.EstadoCuenta,
            SaldoContable = new Dinero { Centavos = datos.SaldoContableCentavos },
            SaldoBloqueado = new Dinero { Centavos = datos.SaldoBloqueadoCentavos },
            SaldoDisponible = new Dinero { Centavos = datos.SaldoDisponibleCentavos },
        };
    }

    /// <inheritdoc />
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<DepositarAhorroRespuesta> DepositarAhorro(
        DepositarAhorroSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (depositarAhorro is null)
        {
            return RechazarDeposito("E-COM-SERVICIO-NO-CONFIGURADO", "El servicio de depósito de ahorro no está configurado.", TipoError.Tecnico);
        }

        if (!Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId) || comandoId == Guid.Empty)
        {
            return RechazarDeposito("E-COM-COMANDO-ID", "El identificador del comando no tiene formato UUID válido.");
        }

        if (request.Monto is not { } monto)
        {
            return RechazarDeposito("E-AHO-MONTO-INVALIDO", "El monto del depósito es obligatorio.");
        }

        Guid? cuentaAhorroId = null;
        if (!string.IsNullOrWhiteSpace(request.CuentaAhorroId))
        {
            if (!Guid.TryParseExact(request.CuentaAhorroId, "D", out var parsedCuentaId) || parsedCuentaId == Guid.Empty)
            {
                return RechazarDeposito("E-AHO-CUENTA-ID", "El identificador de la cuenta de ahorro no tiene formato UUID válido.");
            }

            cuentaAhorroId = parsedCuentaId;
        }

        Guid? turnoId = null;
        if (!string.IsNullOrWhiteSpace(request.TurnoId))
        {
            if (!Guid.TryParseExact(request.TurnoId, "D", out var parsedTurnoId) || parsedTurnoId == Guid.Empty)
            {
                return RechazarDeposito("E-TES-TURNO-ID-INVALIDO", "El identificador del turno no tiene formato UUID válido.");
            }

            turnoId = parsedTurnoId;
        }

        Guid? solicitudAprobacionId = null;
        if (!string.IsNullOrWhiteSpace(request.SolicitudAprobacionId))
        {
            if (!Guid.TryParseExact(request.SolicitudAprobacionId, "D", out var parsedSolicitudId) || parsedSolicitudId == Guid.Empty)
            {
                return RechazarDeposito("E-TES-013", "El identificador de la solicitud de aprobación no tiene formato UUID válido.");
            }

            solicitudAprobacionId = parsedSolicitudId;
        }

        Guid? aprobadoPor = null;
        if (!string.IsNullOrWhiteSpace(request.AprobadoPor))
        {
            if (!Guid.TryParseExact(request.AprobadoPor, "D", out var parsedAprobadorId) || parsedAprobadorId == Guid.Empty)
            {
                return RechazarDeposito("E-TES-013", "El identificador del aprobador no tiene formato UUID válido.");
            }

            aprobadoPor = parsedAprobadorId;
        }

        DatosFormularioLicitudEntrada? formularioLicitud = null;
        if (request.FormularioLicitud is { } form)
        {
            Guid? archivoId = null;
            if (!string.IsNullOrWhiteSpace(form.ArchivoId))
            {
                if (!Guid.TryParseExact(form.ArchivoId, "D", out var parsedArchivoId) || parsedArchivoId == Guid.Empty)
                {
                    return RechazarDeposito("E-CMP-ARCHIVO-NO-ENCONTRADO", "El identificador del archivo de licitud no tiene formato UUID válido.");
                }

                archivoId = parsedArchivoId;
            }

            formularioLicitud = new DatosFormularioLicitudEntrada(
                form.BeneficiarioFinal,
                form.OrigenFondos,
                form.DestinoFondos,
                form.Forma,
                archivoId);
        }

        var resultado = await depositarAhorro.Depositar(
            new DepositarAhorroComando(
                comandoId,
                cuentaAhorroId,
                string.IsNullOrWhiteSpace(request.NumeroCuenta) ? null : request.NumeroCuenta.Trim(),
                monto.Centavos,
                turnoId,
                string.IsNullOrWhiteSpace(request.Naturaleza) ? "C" : request.Naturaleza.Trim(),
                string.IsNullOrWhiteSpace(request.DocumentoSoporte) ? null : request.DocumentoSoporte.Trim(),
                solicitudAprobacionId,
                aprobadoPor,
                formularioLicitud),
            context.CancellationToken).ConfigureAwait(false);

        if (resultado.EsFallo)
        {
            return RechazarDeposito(
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional);
        }

        var datos = resultado.Datos!;
        var respuesta = new DepositarAhorroRespuesta
        {
            Exito = true,
            MovimientoId = datos.MovimientoId.ToString("D"),
            TransaccionId = datos.TransaccionId.ToString("D"),
            Comprobante = datos.Comprobante,
            AsientoId = datos.AsientoId.ToString("D"),
            NumeroAsiento = datos.NumeroAsiento,
            CuentaAhorroId = datos.CuentaAhorroId.ToString("D"),
            NumeroCuenta = datos.NumeroCuenta,
            SocioId = datos.SocioId.ToString("D"),
            TurnoId = datos.TurnoId.ToString("D"),
            FechaContable = datos.FechaContable.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Monto = new Dinero { Centavos = datos.MontoCentavos },
            SaldoAnterior = new Dinero { Centavos = datos.SaldoAnteriorCentavos },
            SaldoResultante = new Dinero { Centavos = datos.SaldoResultanteCentavos },
            EstadoCuentaResultante = datos.EstadoCuentaResultante,
            FormularioLicitudId = datos.FormularioLicitudId?.ToString("D") ?? string.Empty,
            AlertaRegimenArranque = datos.AlertaRegimenArranque,
            PorcentajeParticipacionSocio = datos.PorcentajeParticipacionSocio ?? string.Empty,
            ComprobanteNombreArchivo = datos.ComprobantePdf?.NombreArchivo ?? string.Empty,
            ComprobanteTipoContenido = datos.ComprobantePdf?.TipoContenido ?? string.Empty,
            ComprobantePdf = datos.ComprobantePdf is { Contenido.Length: > 0 } pdf
                ? ByteString.CopyFrom(pdf.Contenido)
                : ByteString.Empty,
            ComprobanteHuellaSha256 = datos.ComprobantePdf?.HuellaSha256 ?? string.Empty,
        };

        foreach (var alerta in datos.Alertas)
        {
            respuesta.Alertas.Add(new AlertaDepositoContrato
            {
                Destinatario = alerta.Destinatario,
                Codigo = alerta.Codigo,
                Mensaje = alerta.Mensaje,
            });
        }

        return respuesta;
    }

    /// <inheritdoc />
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ConsultarCuentaRetiroRespuesta> ConsultarCuentaRetiro(
        ConsultarCuentaRetiroSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (retirarAhorro is null)
        {
            return RechazarConsultaRetiro("E-COM-SERVICIO-NO-CONFIGURADO", "El servicio de retiro de ahorro no está configurado.", TipoError.Tecnico);
        }

        Guid? cuentaAhorroId = null;
        if (!string.IsNullOrWhiteSpace(request.CuentaAhorroId))
        {
            if (!Guid.TryParseExact(request.CuentaAhorroId, "D", out var parsedCuentaId) || parsedCuentaId == Guid.Empty)
            {
                return RechazarConsultaRetiro("E-AHO-CUENTA-ID", "El identificador de la cuenta de ahorro no tiene formato UUID válido.");
            }

            cuentaAhorroId = parsedCuentaId;
        }

        var numeroCuenta = string.IsNullOrWhiteSpace(request.NumeroCuenta) ? null : request.NumeroCuenta.Trim();
        var resultado = await retirarAhorro.ConsultarCuenta(
            new ConsultarCuentaRetiroConsulta(cuentaAhorroId, numeroCuenta),
            context.CancellationToken).ConfigureAwait(false);

        if (resultado.EsFallo)
        {
            return RechazarConsultaRetiro(
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional);
        }

        var datos = resultado.Datos!;
        return new ConsultarCuentaRetiroRespuesta
        {
            Exito = true,
            CuentaAhorroId = datos.CuentaAhorroId.ToString("D"),
            NumeroCuenta = datos.NumeroCuenta,
            SocioId = datos.SocioId.ToString("D"),
            PersonaId = datos.PersonaId.ToString("D"),
            EstadoSocio = datos.EstadoSocio,
            IdentificacionTitular = datos.IdentificacionTitular,
            NombreTitular = datos.NombreTitular,
            EstadoCuenta = datos.EstadoCuenta,
            SaldoContable = new Dinero { Centavos = datos.SaldoContableCentavos },
            SaldoBloqueado = new Dinero { Centavos = datos.SaldoBloqueadoCentavos },
            SaldoDisponibleVista = new Dinero { Centavos = datos.SaldoDisponibleVistaCentavos },
            SaldoMinimo = new Dinero { Centavos = datos.SaldoMinimoCentavos },
            MontoMaximoRetirable = new Dinero { Centavos = datos.MontoMaximoRetirableCentavos },
        };
    }

    /// <inheritdoc />
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<RetirarAhorroRespuesta> RetirarAhorro(
        RetirarAhorroSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (retirarAhorro is null)
        {
            return RechazarRetiro("E-COM-SERVICIO-NO-CONFIGURADO", "El servicio de retiro de ahorro no está configurado.", TipoError.Tecnico);
        }

        if (!Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId) || comandoId == Guid.Empty)
        {
            return RechazarRetiro("E-COM-COMANDO-ID", "El identificador del comando no tiene formato UUID válido.");
        }

        if (request.Monto is not { } monto)
        {
            return RechazarRetiro("E-AHO-MONTO-INVALIDO", "El monto del retiro es obligatorio.");
        }

        Guid? cuentaAhorroId = null;
        if (!string.IsNullOrWhiteSpace(request.CuentaAhorroId))
        {
            if (!Guid.TryParseExact(request.CuentaAhorroId, "D", out var parsedCuentaId) || parsedCuentaId == Guid.Empty)
            {
                return RechazarRetiro("E-AHO-CUENTA-ID", "El identificador de la cuenta de ahorro no tiene formato UUID válido.");
            }

            cuentaAhorroId = parsedCuentaId;
        }

        Guid? turnoId = null;
        if (!string.IsNullOrWhiteSpace(request.TurnoId))
        {
            if (!Guid.TryParseExact(request.TurnoId, "D", out var parsedTurnoId) || parsedTurnoId == Guid.Empty)
            {
                return RechazarRetiro("E-TES-TURNO-ID-INVALIDO", "El identificador del turno no tiene formato UUID válido.");
            }

            turnoId = parsedTurnoId;
        }

        Guid? solicitudAprobacionId = null;
        if (!string.IsNullOrWhiteSpace(request.SolicitudAprobacionId))
        {
            if (!Guid.TryParseExact(request.SolicitudAprobacionId, "D", out var parsedSolicitudId) || parsedSolicitudId == Guid.Empty)
            {
                return RechazarRetiro("E-TES-013", "El identificador de la solicitud de aprobación no tiene formato UUID válido.");
            }

            solicitudAprobacionId = parsedSolicitudId;
        }

        Guid? aprobadoPor = null;
        if (!string.IsNullOrWhiteSpace(request.AprobadoPor))
        {
            if (!Guid.TryParseExact(request.AprobadoPor, "D", out var parsedAprobadorId) || parsedAprobadorId == Guid.Empty)
            {
                return RechazarRetiro("E-TES-013", "El identificador del aprobador no tiene formato UUID válido.");
            }

            aprobadoPor = parsedAprobadorId;
        }

        DatosFormularioLicitudEntrada? formularioLicitud = null;
        if (request.FormularioLicitud is { } form)
        {
            Guid? archivoId = null;
            if (!string.IsNullOrWhiteSpace(form.ArchivoId))
            {
                if (!Guid.TryParseExact(form.ArchivoId, "D", out var parsedArchivoId) || parsedArchivoId == Guid.Empty)
                {
                    return RechazarRetiro("E-CMP-ARCHIVO-NO-ENCONTRADO", "El identificador del archivo de licitud no tiene formato UUID válido.");
                }

                archivoId = parsedArchivoId;
            }

            formularioLicitud = new DatosFormularioLicitudEntrada(
                form.BeneficiarioFinal,
                form.OrigenFondos,
                form.DestinoFondos,
                form.Forma,
                archivoId);
        }

        var resultado = await retirarAhorro.Retirar(
            new RetirarAhorroComando(
                comandoId,
                cuentaAhorroId,
                string.IsNullOrWhiteSpace(request.NumeroCuenta) ? null : request.NumeroCuenta.Trim(),
                monto.Centavos,
                turnoId,
                string.IsNullOrWhiteSpace(request.Naturaleza) ? "D" : request.Naturaleza.Trim(),
                string.IsNullOrWhiteSpace(request.DocumentoSoporte) ? null : request.DocumentoSoporte.Trim(),
                solicitudAprobacionId,
                aprobadoPor,
                formularioLicitud),
            context.CancellationToken).ConfigureAwait(false);

        if (resultado.EsFallo)
        {
            return RechazarRetiro(
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional);
        }

        var datos = resultado.Datos!;
        return new RetirarAhorroRespuesta
        {
            Exito = true,
            PendienteDobleFirma = datos.PendienteDobleFirma,
            SolicitudAprobacionId = datos.SolicitudAprobacionId?.ToString("D") ?? string.Empty,
            IntencionFinancieraId = datos.IntencionFinancieraId?.ToString("D") ?? string.Empty,
            MovimientoId = datos.MovimientoId?.ToString("D") ?? string.Empty,
            TransaccionId = datos.TransaccionId?.ToString("D") ?? string.Empty,
            Comprobante = datos.Comprobante ?? string.Empty,
            AsientoId = datos.AsientoId?.ToString("D") ?? string.Empty,
            NumeroAsiento = datos.NumeroAsiento ?? string.Empty,
            CuentaAhorroId = datos.CuentaAhorroId.ToString("D"),
            NumeroCuenta = datos.NumeroCuenta,
            SocioId = datos.SocioId.ToString("D"),
            TurnoId = datos.TurnoId.ToString("D"),
            FechaContable = datos.FechaContable.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Monto = new Dinero { Centavos = datos.MontoCentavos },
            SaldoAnterior = new Dinero { Centavos = datos.SaldoAnteriorCentavos },
            SaldoResultante = new Dinero { Centavos = datos.SaldoResultanteCentavos },
            SaldoDisponibleResultante = new Dinero { Centavos = datos.SaldoDisponibleResultanteCentavos },
            MontoMaximoRetirableResultante = new Dinero { Centavos = datos.MontoMaximoRetirableResultanteCentavos },
            EstadoCuentaResultante = datos.EstadoCuentaResultante,
            FormularioLicitudId = datos.FormularioLicitudId?.ToString("D") ?? string.Empty,
            ComprobanteNombreArchivo = datos.ComprobantePdf?.NombreArchivo ?? string.Empty,
            ComprobanteTipoContenido = datos.ComprobantePdf?.TipoContenido ?? string.Empty,
            ComprobantePdf = datos.ComprobantePdf is { Contenido.Length: > 0 } pdf
                ? ByteString.CopyFrom(pdf.Contenido)
                : ByteString.Empty,
            ComprobanteHuellaSha256 = datos.ComprobantePdf?.HuellaSha256 ?? string.Empty,
        };
    }

    /// <inheritdoc />
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ConsultarCargosSocioRespuesta> ConsultarCargosSocio(
        ConsultarCargosSocioSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (cobrarCargo is null)
        {
            return RechazarConsultaCargos("E-COM-SERVICIO-NO-CONFIGURADO", "El servicio de cobro de cargos del socio no está configurado.", TipoError.Tecnico);
        }

        Guid? socioId = null;
        if (!string.IsNullOrWhiteSpace(request.SocioId))
        {
            if (!Guid.TryParseExact(request.SocioId, "D", out var parsedSocioId) || parsedSocioId == Guid.Empty)
            {
                return RechazarConsultaCargos("E-GOB-SOCIO-REQUERIDO", "El identificador del socio no tiene formato UUID válido.");
            }

            socioId = parsedSocioId;
        }

        var resultado = await cobrarCargo.ConsultarCargos(
            new ConsultarCargosSocioConsulta(
                socioId,
                string.IsNullOrWhiteSpace(request.NumeroSocio) ? null : request.NumeroSocio.Trim(),
                string.IsNullOrWhiteSpace(request.Identificacion) ? null : request.Identificacion.Trim()),
            context.CancellationToken).ConfigureAwait(false);

        if (resultado.EsFallo)
        {
            return RechazarConsultaCargos(
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional);
        }

        var datos = resultado.Datos!;
        var respuesta = new ConsultarCargosSocioRespuesta
        {
            Exito = true,
            SocioId = datos.SocioId.ToString("D"),
            PersonaId = datos.PersonaId.ToString("D"),
            NumeroSocio = datos.NumeroSocio,
            Identificacion = datos.Identificacion,
            NombreTitular = datos.NombreTitular,
            EstadoSocio = datos.EstadoSocio,
        };

        foreach (var c in datos.Cargos)
        {
            respuesta.Cargos.Add(new CargoPendienteSocioContrato
            {
                CargoSocioId = c.CargoSocioId.ToString("D"),
                ConceptoId = c.ConceptoId.ToString("D"),
                CodigoConcepto = c.CodigoConcepto,
                TipoValor = c.TipoValor,
                SesionId = c.SesionId?.ToString("D") ?? string.Empty,
                Fecha = c.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Valor = new Dinero { Centavos = c.ValorCentavos },
                Pagado = new Dinero { Centavos = c.PagadoCentavos },
                SaldoPendiente = new Dinero { Centavos = c.SaldoPendienteCentavos },
                Estado = c.Estado,
                ResolucionId = c.ResolucionId?.ToString("D") ?? string.Empty,
            });
        }

        return respuesta;
    }

    /// <inheritdoc />
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ConsultarCreditoCobroRespuesta> ConsultarCreditoCobro(
        ConsultarCreditoCobroSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (cobrarCuota is null)
        {
            return RechazarConsultaCreditoCobro("E-COM-SERVICIO-NO-CONFIGURADO", "El servicio de cobro de cuota de crédito no está configurado.", TipoError.Tecnico);
        }

        Guid? creditoId = null;
        if (!string.IsNullOrWhiteSpace(request.CreditoId))
        {
            if (!Guid.TryParseExact(request.CreditoId, "D", out var parsedCreditoId) || parsedCreditoId == Guid.Empty)
            {
                return RechazarConsultaCreditoCobro("E-CRE-CREDITO-ID", "El identificador del crédito no tiene formato UUID válido.");
            }

            creditoId = parsedCreditoId;
        }

        var resultado = await cobrarCuota.ConsultarCredito(
            new ConsultarCreditoParaCobroConsulta(
                creditoId,
                string.IsNullOrWhiteSpace(request.NumeroOperacion) ? null : request.NumeroOperacion.Trim(),
                string.IsNullOrWhiteSpace(request.CanalCodigo) ? null : request.CanalCodigo.Trim()),
            context.CancellationToken).ConfigureAwait(false);

        if (resultado.EsFallo)
        {
            return RechazarConsultaCreditoCobro(
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional);
        }

        var datos = resultado.Datos!;
        var respuesta = new ConsultarCreditoCobroRespuesta
        {
            Exito = true,
            CreditoId = datos.CreditoId.ToString("D"),
            NumeroOperacion = datos.NumeroOperacion,
            SocioId = datos.SocioId.ToString("D"),
            PersonaId = datos.PersonaId.ToString("D"),
            NumeroSocio = datos.NumeroSocio,
            IdentificacionTitular = datos.IdentificacionTitular,
            NombreTitular = datos.NombreTitular,
            EstadoSocio = datos.EstadoSocio,
            ProductoId = datos.ProductoId.ToString("D"),
            EstadoCredito = datos.EstadoCredito,
            EstadoCartera = datos.EstadoCartera,
            FechaConsulta = datos.FechaConsulta.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            DiasMora = datos.DiasMora,
            SaldoCapital = new Dinero { Centavos = datos.SaldoCapitalCentavos },
            CapitalVencido = new Dinero { Centavos = datos.CapitalVencidoCentavos },
            InteresPendienteTotal = new Dinero { Centavos = datos.InteresPendienteTotalCentavos },
            MoraPendienteTotal = new Dinero { Centavos = datos.MoraPendienteTotalCentavos },
            TotalAPagar = new Dinero { Centavos = datos.TotalAPagarCentavos },
            CanalCodigo = datos.CanalCodigo,
        };

        respuesta.OrdenImputacion.AddRange(datos.OrdenImputacion);
        foreach (var q in datos.Cuotas)
        {
            respuesta.Cuotas.Add(new CuotaPendienteCobroContrato
            {
                CuotaId = q.CuotaId.ToString("D"),
                Numero = q.Numero,
                Vencimiento = q.Vencimiento.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Capital = new Dinero { Centavos = q.CapitalCentavos },
                Interes = new Dinero { Centavos = q.InteresCentavos },
                CapitalPagado = new Dinero { Centavos = q.CapitalPagadoCentavos },
                InteresPagado = new Dinero { Centavos = q.InteresPagadoCentavos },
                MoraCalculada = new Dinero { Centavos = q.MoraCalculadaCentavos },
                MoraPagada = new Dinero { Centavos = q.MoraPagadaCentavos },
                MoraPendiente = new Dinero { Centavos = q.MoraPendienteCentavos },
                SaldoPendienteTotal = new Dinero { Centavos = q.SaldoPendienteTotalCentavos },
                Estado = q.Estado,
            });
        }

        return respuesta;
    }

    /// <inheritdoc />
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<CobrarCuotaCreditoRespuesta> CobrarCuotaCredito(
        CobrarCuotaCreditoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (cobrarCuota is null)
        {
            return RechazarCobroCuota("E-COM-SERVICIO-NO-CONFIGURADO", "El servicio de cobro de cuota de crédito no está configurado.", TipoError.Tecnico);
        }

        if (!Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId) || comandoId == Guid.Empty)
        {
            return RechazarCobroCuota("E-COM-COMANDO-ID", "El identificador del comando no tiene formato UUID válido.");
        }

        Guid? creditoId = null;
        if (!string.IsNullOrWhiteSpace(request.CreditoId))
        {
            if (!Guid.TryParseExact(request.CreditoId, "D", out var parsedCreditoId) || parsedCreditoId == Guid.Empty)
            {
                return RechazarCobroCuota("E-CRE-CREDITO-ID", "El identificador del crédito no tiene formato UUID válido.");
            }

            creditoId = parsedCreditoId;
        }

        if (request.Monto is not { } monto)
        {
            return RechazarCobroCuota("E-CRE-PAGO-MONTO-INVALIDO", "El monto a cobrar de la cuota es obligatorio.");
        }

        Guid? turnoId = null;
        if (!string.IsNullOrWhiteSpace(request.TurnoId))
        {
            if (!Guid.TryParseExact(request.TurnoId, "D", out var parsedTurnoId) || parsedTurnoId == Guid.Empty)
            {
                return RechazarCobroCuota("E-TES-TURNO-ID-INVALIDO", "El identificador del turno no tiene formato UUID válido.");
            }

            turnoId = parsedTurnoId;
        }

        Guid? solicitudAprobacionId = null;
        if (!string.IsNullOrWhiteSpace(request.SolicitudAprobacionId))
        {
            if (!Guid.TryParseExact(request.SolicitudAprobacionId, "D", out var parsedSolicitudId) || parsedSolicitudId == Guid.Empty)
            {
                return RechazarCobroCuota("E-TES-013", "El identificador de la solicitud de aprobación no tiene formato UUID válido.");
            }

            solicitudAprobacionId = parsedSolicitudId;
        }

        Guid? aprobadoPor = null;
        if (!string.IsNullOrWhiteSpace(request.AprobadoPor))
        {
            if (!Guid.TryParseExact(request.AprobadoPor, "D", out var parsedAprobadorId) || parsedAprobadorId == Guid.Empty)
            {
                return RechazarCobroCuota("E-TES-013", "El identificador del aprobador no tiene formato UUID válido.");
            }

            aprobadoPor = parsedAprobadorId;
        }

        DatosFormularioLicitudEntrada? formularioLicitud = null;
        if (request.FormularioLicitud is { } form)
        {
            Guid? archivoId = null;
            if (!string.IsNullOrWhiteSpace(form.ArchivoId))
            {
                if (!Guid.TryParseExact(form.ArchivoId, "D", out var parsedArchivoId) || parsedArchivoId == Guid.Empty)
                {
                    return RechazarCobroCuota("E-CMP-ARCHIVO-NO-ENCONTRADO", "El identificador del archivo de licitud no tiene formato UUID válido.");
                }

                archivoId = parsedArchivoId;
            }

            formularioLicitud = new DatosFormularioLicitudEntrada(
                form.BeneficiarioFinal,
                form.OrigenFondos,
                form.DestinoFondos,
                form.Forma,
                archivoId);
        }

        List<FuentePagoEntrada>? fuentes = null;
        if (request.Fuentes.Count > 0)
        {
            fuentes = new List<FuentePagoEntrada>(request.Fuentes.Count);
            foreach (var f in request.Fuentes)
            {
                Guid? cuentaAhorroId = null;
                if (!string.IsNullOrWhiteSpace(f.CuentaAhorroId))
                {
                    if (!Guid.TryParse(f.CuentaAhorroId, out var parsedAho) || parsedAho == Guid.Empty)
                    {
                        return RechazarCobroCuota("E-CRE-FUENTE-AHORRO", "Identificador de cuenta de ahorro inválido.");
                    }

                    cuentaAhorroId = parsedAho;
                }

                Guid? cuentaInstId = null;
                if (!string.IsNullOrWhiteSpace(f.CuentaInstitucionalId))
                {
                    if (!Guid.TryParse(f.CuentaInstitucionalId, out var parsedInst) || parsedInst == Guid.Empty)
                    {
                        return RechazarCobroCuota("E-CRE-FUENTE-BANCO", "Identificador de cuenta institucional inválido.");
                    }

                    cuentaInstId = parsedInst;
                }

                fuentes.Add(new FuentePagoEntrada(
                    f.TipoFuente,
                    f.Monto?.Centavos ?? 0L,
                    cuentaAhorroId,
                    cuentaInstId,
                    string.IsNullOrWhiteSpace(f.Referencia) ? null : f.Referencia.Trim()));
            }
        }

        var resultado = await cobrarCuota.CobrarCuota(
            new CobrarCuotaDeCreditoComando(
                comandoId,
                creditoId,
                string.IsNullOrWhiteSpace(request.NumeroOperacion) ? null : request.NumeroOperacion.Trim(),
                monto.Centavos,
                turnoId,
                string.IsNullOrWhiteSpace(request.CanalCodigo) ? null : request.CanalCodigo.Trim(),
                string.IsNullOrWhiteSpace(request.DocumentoSoporte) ? null : request.DocumentoSoporte.Trim(),
                solicitudAprobacionId,
                aprobadoPor,
                formularioLicitud,
                string.IsNullOrWhiteSpace(request.CodigoTipoTransaccion) ? null : request.CodigoTipoTransaccion.Trim(),
                fuentes),
            context.CancellationToken).ConfigureAwait(false);

        if (resultado.EsFallo)
        {
            return RechazarCobroCuota(
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional);
        }

        var datos = resultado.Datos!;
        var respuesta = new CobrarCuotaCreditoRespuesta
        {
            Exito = true,
            PendienteDobleFirma = datos.PendienteDobleFirma,
            SolicitudAprobacionId = datos.SolicitudAprobacionId?.ToString("D") ?? string.Empty,
            IntencionFinancieraId = datos.IntencionFinancieraId?.ToString("D") ?? string.Empty,
            PagoId = datos.PagoId?.ToString("D") ?? string.Empty,
            TransaccionId = datos.TransaccionId?.ToString("D") ?? string.Empty,
            Comprobante = datos.Comprobante ?? string.Empty,
            AsientoId = datos.AsientoId?.ToString("D") ?? string.Empty,
            NumeroAsiento = datos.NumeroAsiento ?? string.Empty,
            CreditoId = datos.CreditoId.ToString("D"),
            NumeroOperacion = datos.NumeroOperacion,
            SocioId = datos.SocioId.ToString("D"),
            CanalId = datos.CanalId.ToString("D"),
            CanalCodigo = datos.CanalCodigo,
            TurnoId = datos.TurnoId?.ToString("D") ?? string.Empty,
            FechaContable = datos.FechaContable.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            MontoPagado = new Dinero { Centavos = datos.MontoPagadoCentavos },
            MoraImputada = new Dinero { Centavos = datos.MoraImputadaCentavos },
            InteresImputado = new Dinero { Centavos = datos.InteresImputadoCentavos },
            CapitalImputado = new Dinero { Centavos = datos.CapitalImputadoCentavos },
            SaldoCapitalAnterior = new Dinero { Centavos = datos.SaldoCapitalAnteriorCentavos },
            SaldoCapitalResultante = new Dinero { Centavos = datos.SaldoCapitalResultanteCentavos },
            EstadoCreditoResultante = datos.EstadoCreditoResultante,
            FormularioLicitudId = datos.FormularioLicitudId?.ToString("D") ?? string.Empty,
            ComprobanteNombreArchivo = datos.ComprobantePdf?.NombreArchivo ?? string.Empty,
            ComprobanteTipoContenido = datos.ComprobantePdf?.TipoContenido ?? string.Empty,
            ComprobantePdf = datos.ComprobantePdf is { Contenido.Length: > 0 } pdf
                ? ByteString.CopyFrom(pdf.Contenido)
                : ByteString.Empty,
            ComprobanteHuellaSha256 = datos.ComprobantePdf?.HuellaSha256 ?? string.Empty,
        };

        foreach (var d in datos.Detalles)
        {
            respuesta.Detalles.Add(new DetallePagoCuotaContrato
            {
                PagoDetalleId = d.PagoDetalleId.ToString("D"),
                CuotaId = d.CuotaId.ToString("D"),
                NumeroCuota = d.NumeroCuota,
                CargoId = d.CargoId?.ToString("D") ?? string.Empty,
                Componente = d.Componente,
                Valor = new Dinero { Centavos = d.ValorCentavos },
            });
        }

        if (datos.FuentesAplicadas is { Count: > 0 })
        {
            foreach (var f in datos.FuentesAplicadas)
            {
                respuesta.FuentesAplicadas.Add(new FuentePagoCuotaContrato
                {
                    PagoFuenteId = f.PagoFuenteId.ToString("D"),
                    TipoFuente = f.TipoFuente,
                    Monto = new Dinero { Centavos = f.MontoCentavos },
                    CuentaAhorroId = f.CuentaAhorroId?.ToString("D") ?? string.Empty,
                    CuentaInstitucionalId = f.CuentaInstitucionalId?.ToString("D") ?? string.Empty,
                    Referencia = f.Referencia ?? string.Empty,
                });
            }
        }

        return respuesta;
    }

    /// <inheritdoc />
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<CobrarCargoSocioRespuesta> CobrarCargoSocio(
        CobrarCargoSocioSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (cobrarCargo is null)
        {
            return RechazarCobroCargo("E-COM-SERVICIO-NO-CONFIGURADO", "El servicio de cobro de cargos del socio no está configurado.", TipoError.Tecnico);
        }

        if (!Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId) || comandoId == Guid.Empty)
        {
            return RechazarCobroCargo("E-COM-COMANDO-ID", "El identificador del comando no tiene formato UUID válido.");
        }

        if (!Guid.TryParseExact(request.CargoSocioId, "D", out var cargoSocioId) || cargoSocioId == Guid.Empty)
        {
            return RechazarCobroCargo("E-GOB-CARGO-ID", "El identificador del cargo al socio no tiene formato UUID válido.");
        }

        if (request.Monto is not { } monto)
        {
            return RechazarCobroCargo("E-GOB-CARGO-MONTO-INVALIDO", "El monto a cobrar del cargo es obligatorio.");
        }

        Guid? turnoId = null;
        if (!string.IsNullOrWhiteSpace(request.TurnoId))
        {
            if (!Guid.TryParseExact(request.TurnoId, "D", out var parsedTurnoId) || parsedTurnoId == Guid.Empty)
            {
                return RechazarCobroCargo("E-TES-TURNO-ID-INVALIDO", "El identificador del turno no tiene formato UUID válido.");
            }

            turnoId = parsedTurnoId;
        }

        Guid? solicitudAprobacionId = null;
        if (!string.IsNullOrWhiteSpace(request.SolicitudAprobacionId))
        {
            if (!Guid.TryParseExact(request.SolicitudAprobacionId, "D", out var parsedSolicitudId) || parsedSolicitudId == Guid.Empty)
            {
                return RechazarCobroCargo("E-TES-013", "El identificador de la solicitud de aprobación no tiene formato UUID válido.");
            }

            solicitudAprobacionId = parsedSolicitudId;
        }

        Guid? aprobadoPor = null;
        if (!string.IsNullOrWhiteSpace(request.AprobadoPor))
        {
            if (!Guid.TryParseExact(request.AprobadoPor, "D", out var parsedAprobadorId) || parsedAprobadorId == Guid.Empty)
            {
                return RechazarCobroCargo("E-TES-013", "El identificador del aprobador no tiene formato UUID válido.");
            }

            aprobadoPor = parsedAprobadorId;
        }

        DatosFormularioLicitudEntrada? formularioLicitud = null;
        if (request.FormularioLicitud is { } form)
        {
            Guid? archivoId = null;
            if (!string.IsNullOrWhiteSpace(form.ArchivoId))
            {
                if (!Guid.TryParseExact(form.ArchivoId, "D", out var parsedArchivoId) || parsedArchivoId == Guid.Empty)
                {
                    return RechazarCobroCargo("E-CMP-ARCHIVO-NO-ENCONTRADO", "El identificador del archivo de licitud no tiene formato UUID válido.");
                }

                archivoId = parsedArchivoId;
            }

            formularioLicitud = new DatosFormularioLicitudEntrada(
                form.BeneficiarioFinal,
                form.OrigenFondos,
                form.DestinoFondos,
                form.Forma,
                archivoId);
        }

        var resultado = await cobrarCargo.CobrarCargo(
            new CobrarCargoDelSocioComando(
                comandoId,
                cargoSocioId,
                monto.Centavos,
                turnoId,
                string.IsNullOrWhiteSpace(request.DocumentoSoporte) ? null : request.DocumentoSoporte.Trim(),
                solicitudAprobacionId,
                aprobadoPor,
                formularioLicitud,
                string.IsNullOrWhiteSpace(request.CodigoTipoTransaccion) ? null : request.CodigoTipoTransaccion.Trim()),
            context.CancellationToken).ConfigureAwait(false);

        if (resultado.EsFallo)
        {
            return RechazarCobroCargo(
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional);
        }

        var datos = resultado.Datos!;
        return new CobrarCargoSocioRespuesta
        {
            Exito = true,
            PendienteDobleFirma = datos.PendienteDobleFirma,
            SolicitudAprobacionId = datos.SolicitudAprobacionId?.ToString("D") ?? string.Empty,
            IntencionFinancieraId = datos.IntencionFinancieraId?.ToString("D") ?? string.Empty,
            TransaccionId = datos.TransaccionId?.ToString("D") ?? string.Empty,
            Comprobante = datos.Comprobante ?? string.Empty,
            AsientoId = datos.AsientoId?.ToString("D") ?? string.Empty,
            NumeroAsiento = datos.NumeroAsiento ?? string.Empty,
            CargoSocioId = datos.CargoSocioId.ToString("D"),
            SocioId = datos.SocioId.ToString("D"),
            ConceptoId = datos.ConceptoId.ToString("D"),
            CodigoConcepto = datos.CodigoConcepto,
            TurnoId = datos.TurnoId.ToString("D"),
            FechaContable = datos.FechaContable.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            MontoCobrado = new Dinero { Centavos = datos.MontoCobradoCentavos },
            ValorCargo = new Dinero { Centavos = datos.ValorCargoCentavos },
            PagadoAnterior = new Dinero { Centavos = datos.PagadoAnteriorCentavos },
            PagadoResultante = new Dinero { Centavos = datos.PagadoResultanteCentavos },
            SaldoPendienteResultante = new Dinero { Centavos = datos.SaldoPendienteResultanteCentavos },
            EstadoCargoResultante = datos.EstadoCargoResultante,
            FormularioLicitudId = datos.FormularioLicitudId?.ToString("D") ?? string.Empty,
            ComprobanteNombreArchivo = datos.ComprobantePdf?.NombreArchivo ?? string.Empty,
            ComprobanteTipoContenido = datos.ComprobantePdf?.TipoContenido ?? string.Empty,
            ComprobantePdf = datos.ComprobantePdf is { Contenido.Length: > 0 } pdf
                ? ByteString.CopyFrom(pdf.Contenido)
                : ByteString.Empty,
            ComprobanteHuellaSha256 = datos.ComprobantePdf?.HuellaSha256 ?? string.Empty,
        };
    }

    /// <inheritdoc />
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<MoverEfectivoConLaBovedaRespuesta> MoverEfectivoConLaBoveda(
        MoverEfectivoConLaBovedaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (moverEfectivoBoveda is null)
        {
            return RechazarMovimientoBoveda("E-COM-SERVICIO-NO-CONFIGURADO", "El servicio de movimiento de efectivo con la bóveda no está configurado.", TipoError.Tecnico);
        }

        if (!Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId) || comandoId == Guid.Empty)
        {
            return RechazarMovimientoBoveda("E-COM-COMANDO-ID", "El identificador del comando no tiene formato UUID válido.");
        }

        if (request.Monto is not { } monto)
        {
            return RechazarMovimientoBoveda("E-TES-BOVEDA-MONTO-INVALIDO", "El monto del movimiento con bóveda es obligatorio.");
        }

        Guid? turnoId = null;
        if (!string.IsNullOrWhiteSpace(request.TurnoId))
        {
            if (!Guid.TryParseExact(request.TurnoId, "D", out var parsedTurnoId) || parsedTurnoId == Guid.Empty)
            {
                return RechazarMovimientoBoveda("E-TES-TURNO-ID-INVALIDO", "El identificador del turno no tiene formato UUID válido.");
            }

            turnoId = parsedTurnoId;
        }

        Guid? bovedaId = null;
        if (!string.IsNullOrWhiteSpace(request.BovedaId))
        {
            if (!Guid.TryParseExact(request.BovedaId, "D", out var parsedBovedaId) || parsedBovedaId == Guid.Empty)
            {
                return RechazarMovimientoBoveda("E-TES-BOVEDA-ID-INVALIDO", "El identificador de la bóveda no tiene formato UUID válido.");
            }

            bovedaId = parsedBovedaId;
        }

        Guid? solicitudAprobacionId = null;
        if (!string.IsNullOrWhiteSpace(request.SolicitudAprobacionId))
        {
            if (!Guid.TryParseExact(request.SolicitudAprobacionId, "D", out var parsedSolicitudId) || parsedSolicitudId == Guid.Empty)
            {
                return RechazarMovimientoBoveda("E-TES-013", "El identificador de la solicitud de aprobación no tiene formato UUID válido.");
            }

            solicitudAprobacionId = parsedSolicitudId;
        }

        Guid? aprobadoPor = null;
        if (!string.IsNullOrWhiteSpace(request.AprobadoPor))
        {
            if (!Guid.TryParseExact(request.AprobadoPor, "D", out var parsedAprobadorId) || parsedAprobadorId == Guid.Empty)
            {
                return RechazarMovimientoBoveda("E-TES-013", "El identificador del aprobador no tiene formato UUID válido.");
            }

            aprobadoPor = parsedAprobadorId;
        }

        Guid? tipoTransaccionId = null;
        if (!string.IsNullOrWhiteSpace(request.TipoTransaccionId))
        {
            if (!Guid.TryParseExact(request.TipoTransaccionId, "D", out var parsedTipoId) || parsedTipoId == Guid.Empty)
            {
                return RechazarMovimientoBoveda("E-TES-TIPO-ID-INVALIDO", "El identificador del tipo de transacción no tiene formato UUID válido.");
            }

            tipoTransaccionId = parsedTipoId;
        }

        var resultado = await moverEfectivoBoveda.MoverEfectivo(
            new MoverEfectivoConLaBovedaComando(
                comandoId,
                request.Sentido,
                monto.Centavos,
                turnoId,
                bovedaId,
                string.IsNullOrWhiteSpace(request.DocumentoSoporte) ? null : request.DocumentoSoporte.Trim(),
                solicitudAprobacionId,
                aprobadoPor,
                tipoTransaccionId,
                string.IsNullOrWhiteSpace(request.CodigoTipoTransaccion) ? null : request.CodigoTipoTransaccion.Trim()),
            context.CancellationToken).ConfigureAwait(false);

        if (resultado.EsFallo)
        {
            return RechazarMovimientoBoveda(
                resultado.Error.Codigo,
                resultado.Error.Mensaje,
                resultado.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional);
        }

        var datos = resultado.Datos!;
        return new MoverEfectivoConLaBovedaRespuesta
        {
            Exito = true,
            PendienteDobleFirma = datos.PendienteDobleFirma,
            SolicitudAprobacionId = datos.SolicitudAprobacionId?.ToString("D") ?? string.Empty,
            IntencionFinancieraId = datos.IntencionFinancieraId?.ToString("D") ?? string.Empty,
            TransaccionId = datos.TransaccionId?.ToString("D") ?? string.Empty,
            Comprobante = datos.Comprobante ?? string.Empty,
            AsientoId = datos.AsientoId?.ToString("D") ?? string.Empty,
            NumeroAsiento = datos.NumeroAsiento ?? string.Empty,
            TurnoId = datos.TurnoId.ToString("D"),
            CajaId = datos.CajaId.ToString("D"),
            BovedaId = datos.BovedaId?.ToString("D") ?? string.Empty,
            TipoTransaccionId = datos.TipoTransaccionId.ToString("D"),
            CodigoTipoTransaccion = datos.CodigoTipoTransaccion,
            Sentido = datos.Sentido,
            FechaContable = datos.FechaContable.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Monto = new Dinero { Centavos = datos.MontoCentavos },
            SaldoTurnoAnterior = new Dinero { Centavos = datos.SaldoTurnoAnteriorCentavos },
            SaldoTurnoResultante = new Dinero { Centavos = datos.SaldoTurnoResultanteCentavos },
            LimiteEfectivoCaja = new Dinero { Centavos = datos.LimiteEfectivoCajaCentavos },
            CajeroId = datos.CajeroId.ToString("D"),
            SupervisorAprobadorId = datos.SupervisorAprobadorId?.ToString("D") ?? string.Empty,
            ComprobanteNombreArchivo = datos.ComprobantePdf?.NombreArchivo ?? string.Empty,
            ComprobanteTipoContenido = datos.ComprobantePdf?.TipoContenido ?? string.Empty,
            ComprobantePdf = datos.ComprobantePdf is { Contenido.Length: > 0 } pdf
                ? ByteString.CopyFrom(pdf.Contenido)
                : ByteString.Empty,
            ComprobanteHuellaSha256 = datos.ComprobantePdf?.HuellaSha256 ?? string.Empty,
        };
    }

    private static bool TryMapearDetalles(
        Google.Protobuf.Collections.RepeatedField<DetalleConteoContrato> origen,
        out List<DetalleConteoEntrada> destino)
    {
        destino = new List<DetalleConteoEntrada>(origen.Count);
        foreach (var d in origen)
        {
            if (d.Denominacion is null)
            {
                return false;
            }

            destino.Add(new DetalleConteoEntrada(d.Denominacion.Centavos, d.Cantidad));
        }

        return true;
    }

    private static AbrirTurnoRespuesta Rechazar(string codigo, string mensaje, TipoError tipo = TipoError.Funcional) =>
        new() { Error = new Error { Codigo = codigo, Mensaje = mensaje, Tipo = tipo } };

    private static ArquearTurnoRespuesta RechazarArqueo(string codigo, string mensaje, TipoError tipo = TipoError.Funcional) =>
        new() { Error = new Error { Codigo = codigo, Mensaje = mensaje, Tipo = tipo } };

    private static CerrarTurnoConArqueoRespuesta RechazarCierre(string codigo, string mensaje, TipoError tipo = TipoError.Funcional) =>
        new() { Error = new Error { Codigo = codigo, Mensaje = mensaje, Tipo = tipo } };

    private static ConsultarCuentaDepositoRespuesta RechazarConsultaCuenta(string codigo, string mensaje, TipoError tipo = TipoError.Funcional) =>
        new() { Error = new Error { Codigo = codigo, Mensaje = mensaje, Tipo = tipo } };

    private static DepositarAhorroRespuesta RechazarDeposito(string codigo, string mensaje, TipoError tipo = TipoError.Funcional) =>
        new() { Error = new Error { Codigo = codigo, Mensaje = mensaje, Tipo = tipo } };

    private static ConsultarCuentaRetiroRespuesta RechazarConsultaRetiro(string codigo, string mensaje, TipoError tipo = TipoError.Funcional) =>
        new() { Error = new Error { Codigo = codigo, Mensaje = mensaje, Tipo = tipo } };

    private static RetirarAhorroRespuesta RechazarRetiro(string codigo, string mensaje, TipoError tipo = TipoError.Funcional) =>
        new() { Error = new Error { Codigo = codigo, Mensaje = mensaje, Tipo = tipo } };

    private static ConsultarCargosSocioRespuesta RechazarConsultaCargos(string codigo, string mensaje, TipoError tipo = TipoError.Funcional) =>
        new() { Error = new Error { Codigo = codigo, Mensaje = mensaje, Tipo = tipo } };

    private static CobrarCargoSocioRespuesta RechazarCobroCargo(string codigo, string mensaje, TipoError tipo = TipoError.Funcional) =>
        new() { Error = new Error { Codigo = codigo, Mensaje = mensaje, Tipo = tipo } };

    private static ConsultarCreditoCobroRespuesta RechazarConsultaCreditoCobro(string codigo, string mensaje, TipoError tipo = TipoError.Funcional) =>
        new() { Error = new Error { Codigo = codigo, Mensaje = mensaje, Tipo = tipo } };

    private static CobrarCuotaCreditoRespuesta RechazarCobroCuota(string codigo, string mensaje, TipoError tipo = TipoError.Funcional) =>
        new() { Error = new Error { Codigo = codigo, Mensaje = mensaje, Tipo = tipo } };

    private static MoverEfectivoConLaBovedaRespuesta RechazarMovimientoBoveda(string codigo, string mensaje, TipoError tipo = TipoError.Funcional) =>
        new() { Error = new Error { Codigo = codigo, Mensaje = mensaje, Tipo = tipo } };

    /// <inheritdoc />
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ConsultarCuentaRetiroRespuesta> ConsultarCuentaTransferencia(
        ConsultarCuentaTransferenciaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (transferirEntreCuentas is null)
        {
            return RechazarConsultaRetiro("E-COM-SERVICIO-NO-CONFIGURADO", "El servicio de transferencias entre cuentas no está configurado.", TipoError.Tecnico);
        }

        Guid? cuentaId = null;
        if (!string.IsNullOrWhiteSpace(request.CuentaAhorroId))
        {
            if (!Guid.TryParseExact(request.CuentaAhorroId, "D", out var parsed) || parsed == Guid.Empty)
            {
                return RechazarConsultaRetiro("E-AHO-CUENTA-ID", "El identificador de la cuenta no tiene formato UUID válido.");
            }

            cuentaId = parsed;
        }

        var res = await transferirEntreCuentas
            .ConsultarCuenta(new ConsultarCuentaTransferenciaConsulta(cuentaId, request.NumeroCuenta), context.CancellationToken)
            .ConfigureAwait(false);
        if (res.EsFallo)
        {
            return RechazarConsultaRetiro(res.Error.Codigo, res.Error.Mensaje, res.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional);
        }

        var d = res.Datos!;
        return new ConsultarCuentaRetiroRespuesta
        {
            Exito = true,
            CuentaAhorroId = d.CuentaAhorroId.ToString("D"),
            NumeroCuenta = d.NumeroCuenta,
            SocioId = d.SocioId.ToString("D"),
            PersonaId = d.PersonaId.ToString("D"),
            EstadoSocio = d.EstadoSocio,
            IdentificacionTitular = d.IdentificacionTitular,
            NombreTitular = d.NombreTitular,
            EstadoCuenta = d.EstadoCuenta,
            SaldoContable = new Dinero { Centavos = d.SaldoContableCentavos },
            SaldoBloqueado = new Dinero { Centavos = d.SaldoBloqueadoCentavos },
            SaldoDisponibleVista = new Dinero { Centavos = d.SaldoDisponibleVistaCentavos },
            SaldoMinimo = new Dinero { Centavos = d.SaldoMinimoCentavos },
            MontoMaximoRetirable = new Dinero { Centavos = d.MontoMaximoRetirableCentavos },
        };
    }

    /// <inheritdoc />
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<TransferirEntreCuentasRespuesta> TransferirEntreCuentas(
        TransferirEntreCuentasSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (transferirEntreCuentas is null)
        {
            return new() { Error = new Error { Codigo = "E-COM-SERVICIO-NO-CONFIGURADO", Mensaje = "El servicio de transferencias entre cuentas no está configurado.", Tipo = TipoError.Tecnico } };
        }

        if (!Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId) || comandoId == Guid.Empty)
        {
            return new() { Error = new Error { Codigo = "E-COM-COMANDO-ID", Mensaje = "El identificador del comando no tiene formato UUID válido.", Tipo = TipoError.Funcional } };
        }

        Guid? origId = null;
        if (!string.IsNullOrWhiteSpace(request.CuentaOrigenId))
        {
            if (!Guid.TryParseExact(request.CuentaOrigenId, "D", out var o) || o == Guid.Empty)
            {
                return new() { Error = new Error { Codigo = "E-AHO-CUENTA-ID", Mensaje = "El identificador de la cuenta de origen no es válido.", Tipo = TipoError.Funcional } };
            }

            origId = o;
        }

        Guid? destId = null;
        if (!string.IsNullOrWhiteSpace(request.CuentaDestinoId))
        {
            if (!Guid.TryParseExact(request.CuentaDestinoId, "D", out var ds) || ds == Guid.Empty)
            {
                return new() { Error = new Error { Codigo = "E-AHO-CUENTA-ID", Mensaje = "El identificador de la cuenta de destino no es válido.", Tipo = TipoError.Funcional } };
            }

            destId = ds;
        }

        Guid? solAprobId = null;
        if (!string.IsNullOrWhiteSpace(request.SolicitudAprobacionId))
        {
            if (!Guid.TryParseExact(request.SolicitudAprobacionId, "D", out var sa) || sa == Guid.Empty)
            {
                return new() { Error = new Error { Codigo = "E-TES-013", Mensaje = "El identificador de la solicitud de aprobación no es válido.", Tipo = TipoError.Funcional } };
            }

            solAprobId = sa;
        }

        Guid? aprobadoPor = null;
        if (!string.IsNullOrWhiteSpace(request.AprobadoPor))
        {
            if (!Guid.TryParseExact(request.AprobadoPor, "D", out var ap) || ap == Guid.Empty)
            {
                return new() { Error = new Error { Codigo = "E-SEG-USUARIO-ID", Mensaje = "El identificador del aprobador no es válido.", Tipo = TipoError.Funcional } };
            }

            aprobadoPor = ap;
        }

        var res = await transferirEntreCuentas.Transferir(
            new TransferirEntreCuentasComando(
                comandoId,
                origId,
                string.IsNullOrWhiteSpace(request.NumeroCuentaOrigen) ? null : request.NumeroCuentaOrigen,
                destId,
                string.IsNullOrWhiteSpace(request.NumeroCuentaDestino) ? null : request.NumeroCuentaDestino,
                request.Monto?.Centavos ?? 0,
                string.IsNullOrWhiteSpace(request.DocumentoSoporte) ? null : request.DocumentoSoporte,
                solAprobId,
                aprobadoPor),
            context.CancellationToken).ConfigureAwait(false);
        if (res.EsFallo)
        {
            return new() { Error = new Error { Codigo = res.Error.Codigo, Mensaje = res.Error.Mensaje, Tipo = res.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional } };
        }

        var d = res.Datos!;
        var resp = new TransferirEntreCuentasRespuesta
        {
            Exito = true,
            PendienteDobleFirma = d.PendienteDobleFirma,
            SolicitudAprobacionId = d.SolicitudAprobacionId?.ToString("D") ?? string.Empty,
            IntencionFinancieraId = d.IntencionFinancieraId?.ToString("D") ?? string.Empty,
            MovimientoDebitoId = d.MovimientoDebitoId?.ToString("D") ?? string.Empty,
            MovimientoCreditoId = d.MovimientoCreditoId?.ToString("D") ?? string.Empty,
            TransaccionId = d.TransaccionId?.ToString("D") ?? string.Empty,
            Comprobante = d.Comprobante ?? string.Empty,
            AsientoId = d.AsientoId?.ToString("D") ?? string.Empty,
            NumeroAsiento = d.NumeroAsiento ?? string.Empty,
            CuentaOrigenId = d.CuentaOrigenId.ToString("D"),
            NumeroCuentaOrigen = d.NumeroCuentaOrigen,
            CuentaDestinoId = d.CuentaDestinoId.ToString("D"),
            NumeroCuentaDestino = d.NumeroCuentaDestino,
            FechaContable = d.FechaContable.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Monto = new Dinero { Centavos = d.MontoCentavos },
            SaldoOrigenResultante = new Dinero { Centavos = d.SaldoOrigenResultanteCentavos },
            SaldoDestinoResultante = new Dinero { Centavos = d.SaldoDestinoResultanteCentavos },
            AlertaRegimenArranque = d.AlertaRegimenArranque,
        };
        resp.Alertas.AddRange(d.Alertas.Select(a => new AlertaDepositoContrato
        {
            Destinatario = a.Destinatario,
            Codigo = a.Codigo,
            Mensaje = a.Mensaje,
        }));
        return resp;
    }
}
