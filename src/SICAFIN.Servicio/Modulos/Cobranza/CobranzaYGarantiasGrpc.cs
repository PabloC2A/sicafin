using System.Globalization;
using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.Cobranza;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Cobranza;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.Cobranza;

/// <summary>
/// Adaptador gRPC del módulo D6 Cartera, cobranza y garantías (<c>SCRUM-71</c>, <c>SCRUM-94</c>, <c>SCRUM-95</c>);
/// traduce mensajes de transporte hacia los servicios de aplicación de D6 sin acoplarse a <c>SICAFIN.Dominio</c>.
/// </summary>
[EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
public sealed class CobranzaYGarantiasGrpc(
    ServicioRegistrarGarantia servicio,
    ServicioGestionarCobranza servicioCobranza,
    ServicioPrecancelarCredito servicioPrecancelacion)
    : ServicioCobranzaYGarantias.ServicioCobranzaYGarantiasBase
{
    private readonly ServicioRegistrarGarantia _servicio =
        servicio ?? throw new ArgumentNullException(nameof(servicio));
    private readonly ServicioGestionarCobranza _servicioCobranza =
        servicioCobranza ?? throw new ArgumentNullException(nameof(servicioCobranza));
    private readonly ServicioPrecancelarCredito _servicioPrecancelacion =
        servicioPrecancelacion ?? throw new ArgumentNullException(nameof(servicioPrecancelacion));

    /// <summary>Registra una garantía real o autoliquidable y la vincula al crédito (<c>SCRUM-71 CA-1</c>).</summary>
    public override async Task<RegistrarGarantiaRealRespuesta> RegistrarGarantiaReal(
        RegistrarGarantiaRealSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloRegistrarReal("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.CreditoId, out var creditoId))
        {
            return FalloRegistrarReal("E-CRE-CREDITO-ID", "El identificador del crédito no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuidOpcional(request.GarantiaExistenteId, out var garantiaExistenteId))
        {
            return FalloRegistrarReal("E-CRE-GARANTIA-ID", "El identificador de la garantía existente no tiene el formato UUID requerido.", false);
        }

        var personaPropietariaId = Guid.Empty;
        var fechaAvaluo = default(DateOnly);
        if (!garantiaExistenteId.HasValue)
        {
            if (!IntentarParsearUuid(request.PersonaPropietariaId, out personaPropietariaId))
            {
                return FalloRegistrarReal("E-CRE-GARANTIA-ID", "El identificador de la persona propietaria no tiene el formato UUID requerido.", false);
            }

            if (!IntentarParsearFecha(request.FechaAvaluo, out fechaAvaluo))
            {
                return FalloRegistrarReal("E-CRE-AVALUO-FECHA", "La fecha del avalúo debe tener formato ISO AAAA-MM-DD.", false);
            }
        }
        else
        {
            IntentarParsearUuidOpcional(request.PersonaPropietariaId, out var pOpt);
            personaPropietariaId = pOpt ?? Guid.Empty;
            if (!string.IsNullOrWhiteSpace(request.FechaAvaluo) && !IntentarParsearFecha(request.FechaAvaluo, out fechaAvaluo))
            {
                return FalloRegistrarReal("E-CRE-AVALUO-FECHA", "La fecha del avalúo debe tener formato ISO AAAA-MM-DD.", false);
            }
        }

        var comando = new RegistrarGarantiaRealComando(
            comandoId,
            creditoId,
            request.Tipo,
            request.NumeroRegistro,
            personaPropietariaId,
            request.Descripcion,
            request.ValorAvaluo?.Centavos ?? 0L,
            request.ValorRealizacion?.Centavos ?? 0L,
            fechaAvaluo,
            string.IsNullOrWhiteSpace(request.Perito) ? null : request.Perito,
            request.ValorCubierto?.Centavos ?? 0L,
            garantiaExistenteId);

        var respuesta = await _servicio
            .RegistrarGarantiaRealParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloRegistrarReal(
                respuesta.Error?.Codigo ?? "E-CRE-GARANTIA-DATOS",
                respuesta.Error?.Mensaje ?? "No se pudo registrar la garantía real.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        return new RegistrarGarantiaRealRespuesta
        {
            Exito = true,
            Garantia = new GarantiaRealRegistradaContrato
            {
                CreditoId = datos.CreditoId.ToString("D"),
                GarantiaId = datos.GarantiaId.ToString("D"),
                Tipo = datos.Tipo,
                NumeroRegistro = datos.NumeroRegistro,
                PersonaPropietariaId = datos.PersonaPropietariaId.ToString("D"),
                Descripcion = datos.Descripcion,
                ValorAvaluo = new Dinero { Centavos = datos.ValorAvaluoCentavos },
                ValorRealizacion = new Dinero { Centavos = datos.ValorRealizacionCentavos },
                FechaAvaluo = datos.FechaAvaluo.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Perito = datos.Perito ?? string.Empty,
                ValorCubierto = new Dinero { Centavos = datos.ValorCubiertoCentavos },
                Desde = datos.Desde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Hasta = datos.Hasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            },
        };
    }

    /// <summary>Registra un garante solidario y bloquea el porcentaje pactado en su cuenta de ahorro (<c>SCRUM-71 CA-1</c>).</summary>
    public override async Task<RegistrarGaranteCreditoRespuesta> RegistrarGaranteCredito(
        RegistrarGaranteCreditoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloRegistrarGarante("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.CreditoId, out var creditoId))
        {
            return FalloRegistrarGarante("E-CRE-CREDITO-ID", "El identificador del crédito no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.SocioGaranteId, out var socioGaranteId))
        {
            return FalloRegistrarGarante("E-CRE-GARANTE-ID", "El identificador del socio garante no tiene el formato UUID requerido.", false);
        }

        var comando = new RegistrarGaranteCreditoComando(
            comandoId,
            creditoId,
            socioGaranteId,
            request.PctBloqueo?.Millonesimas ?? 0L);

        var respuesta = await _servicio
            .RegistrarGaranteParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloRegistrarGarante(
                respuesta.Error?.Codigo ?? "E-CRE-GARANTE-DATOS",
                respuesta.Error?.Mensaje ?? "No se pudo registrar el garante del crédito.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        return new RegistrarGaranteCreditoRespuesta
        {
            Exito = true,
            Garante = new GaranteCreditoRegistradoContrato
            {
                CreditoId = datos.CreditoId.ToString("D"),
                GaranteId = datos.GaranteId.ToString("D"),
                SocioGaranteId = datos.SocioGaranteId.ToString("D"),
                PctBloqueo = new Tasa { Millonesimas = datos.PctBloqueoMillonesimas },
                BloqueoId = datos.BloqueoId.ToString("D"),
                CuentaAhorroId = datos.CuentaAhorroId.ToString("D"),
                MontoBloqueado = new Dinero { Centavos = datos.MontoBloqueadoCentavos },
                SaldoBloqueadoCuenta = new Dinero { Centavos = datos.SaldoBloqueadoCuentaCentavos },
                Desde = datos.Desde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                EstadoBloqueo = datos.EstadoBloqueo,
            },
        };
    }

    /// <summary>Actualiza el avalúo vigente de una garantía real (<c>SCRUM-71 CA-2</c>).</summary>
    public override async Task<RevaluarGarantiaRealRespuesta> RevaluarGarantiaReal(
        RevaluarGarantiaRealSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloRevaluar("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.GarantiaId, out var garantiaId))
        {
            return FalloRevaluar("E-CRE-GARANTIA-ID", "El identificador de la garantía real no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearFecha(request.NuevaFechaAvaluo, out var nuevaFechaAvaluo))
        {
            return FalloRevaluar("E-CRE-AVALUO-FECHA", "La nueva fecha del avalúo debe tener formato ISO AAAA-MM-DD.", false);
        }

        var comando = new RevaluarGarantiaRealComando(
            comandoId,
            garantiaId,
            request.NuevoValorAvaluo?.Centavos ?? 0L,
            request.NuevoValorRealizacion?.Centavos ?? 0L,
            nuevaFechaAvaluo,
            string.IsNullOrWhiteSpace(request.NuevoPerito) ? null : request.NuevoPerito);

        var respuesta = await _servicio
            .RevaluarGarantiaRealParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloRevaluar(
                respuesta.Error?.Codigo ?? "E-CRE-AVALUO-DATOS",
                respuesta.Error?.Mensaje ?? "No se pudo revaluar la garantía real.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        return new RevaluarGarantiaRealRespuesta
        {
            Exito = true,
            Garantia = new GarantiaRealRevaluadaContrato
            {
                GarantiaId = datos.GarantiaId.ToString("D"),
                Tipo = datos.Tipo,
                NumeroRegistro = datos.NumeroRegistro,
                ValorAvaluo = new Dinero { Centavos = datos.ValorAvaluoCentavos },
                ValorRealizacion = new Dinero { Centavos = datos.ValorRealizacionCentavos },
                FechaAvaluo = datos.FechaAvaluo.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Perito = datos.Perito ?? string.Empty,
            },
        };
    }

    /// <summary>Libera garantías reales y bloqueos de garantes de un crédito cancelado.</summary>
    public override async Task<LiberarGarantiasCreditoRespuesta> LiberarGarantiasCredito(
        LiberarGarantiasCreditoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloLiberar("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.CreditoId, out var creditoId))
        {
            return FalloLiberar("E-CRE-CREDITO-ID", "El identificador del crédito no tiene el formato UUID requerido.", false);
        }

        var respuesta = await _servicio
            .LiberarGarantiasPorCancelacionParaServicio(
                new LiberarGarantiasCreditoComando(comandoId, creditoId),
                context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloLiberar(
                respuesta.Error?.Codigo ?? "E-CRE-GARANTIA-LIBERACION",
                respuesta.Error?.Mensaje ?? "No se pudieron liberar las garantías del crédito.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        return new LiberarGarantiasCreditoRespuesta
        {
            Exito = true,
            Liberacion = new GarantiasCreditoLiberadasContrato
            {
                CreditoId = datos.CreditoId.ToString("D"),
                GarantiasRealesLiberadas = datos.GarantiasRealesLiberadas,
                BloqueosGarantesLiberados = datos.BloqueosGarantesLiberados,
                MontoBloqueosLiberados = new Dinero { Centavos = datos.MontoBloqueosLiberadosCentavos },
                FechaLiberacion = datos.FechaLiberacion.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            },
        };
    }

    /// <summary>Consulta créditos en mora con días de retraso y etapa sugerida (<c>SCRUM-94 / CU-D6.1</c>).</summary>
    public override async Task<ConsultarMoraRespuesta> ConsultarMora(
        ConsultarMoraSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuidOpcional(request.CreditoId, out var creditoId))
        {
            return new ConsultarMoraRespuesta
            {
                Exito = false,
                Error = CrearError("E-CRE-CREDITO-ID", "El identificador del crédito no tiene el formato UUID requerido.", false),
            };
        }

        var respuesta = await _servicioCobranza
            .ConsultarMora(new ConsultarMoraConsulta(creditoId), context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return new ConsultarMoraRespuesta
            {
                Exito = false,
                Error = CrearError(
                    respuesta.Error?.Codigo ?? "E-CRE-COB-CONSULTA",
                    respuesta.Error?.Mensaje ?? "No se pudo consultar la cartera en mora.",
                    respuesta.Error?.EsTecnico ?? false),
            };
        }

        var datos = respuesta.Datos;
        var res = new ConsultarMoraRespuesta
        {
            Exito = true,
            FechaCorte = datos.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            DiasMoraJudicialVigente = datos.DiasMoraJudicialVigente,
        };

        foreach (var item in datos.Creditos)
        {
            res.Creditos.Add(new CreditoEnMoraContrato
            {
                CreditoId = item.CreditoId.ToString("D"),
                NumeroOperacion = item.NumeroOperacion,
                SocioId = item.SocioId.ToString("D"),
                NumeroSocio = item.NumeroSocio,
                NombreSocio = item.NombreSocio,
                SaldoCapital = new Dinero { Centavos = item.SaldoCapitalCentavos },
                CapitalVencido = new Dinero { Centavos = item.CapitalVencidoCentavos },
                DiasMora = item.DiasMora,
                CuotasVencidas = item.CuotasVencidas,
                EstadoCartera = item.EstadoCartera,
                EtapaSugerida = item.EtapaSugerida,
                ElegibleEtapaJudicial = item.ElegibleEtapaJudicial,
                FechaVencimientoMasAntigua = item.FechaVencimientoMasAntigua.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            });
        }

        return res;
    }

    /// <summary>Registra una gestión de cobranza sin cargo al socio (<c>SCRUM-94 / CU-D6.1</c>).</summary>
    public override async Task<RegistrarGestionCobranzaRespuesta> RegistrarGestionCobranza(
        RegistrarGestionCobranzaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloRegistrarGestion("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.CreditoId, out var creditoId))
        {
            return FalloRegistrarGestion("E-CRE-CREDITO-ID", "El identificador del crédito no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuidOpcional(request.ArchivoRespaldoId, out var archivoRespaldoId))
        {
            return FalloRegistrarGestion("E-CMP-ARCHIVO-ID", "El identificador del archivo de respaldo no tiene el formato UUID requerido.", false);
        }

        DateOnly? compromisoPago = null;
        if (!string.IsNullOrWhiteSpace(request.CompromisoPago))
        {
            if (!IntentarParsearFecha(request.CompromisoPago, out var fechaCompromiso))
            {
                return FalloRegistrarGestion("E-CRE-COB-COMPROMISO", "La fecha de compromiso de pago debe tener formato ISO AAAA-MM-DD.", false);
            }

            compromisoPago = fechaCompromiso;
        }

        var comando = new RegistrarGestionCobranzaComando(
            comandoId,
            creditoId,
            request.Etapa,
            request.Medio,
            request.Resultado,
            compromisoPago,
            string.IsNullOrWhiteSpace(request.NumeroJuicio) ? null : request.NumeroJuicio,
            string.IsNullOrWhiteSpace(request.AbogadoPatrocinador) ? null : request.AbogadoPatrocinador,
            request.EsProrrogaOJustificacion,
            archivoRespaldoId,
            request.CargoNotificacion?.Centavos ?? 0L);

        var respuesta = await _servicioCobranza
            .RegistrarGestion(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloRegistrarGestion(
                respuesta.Error?.Codigo ?? "E-CRE-COB-REGISTRO",
                respuesta.Error?.Mensaje ?? "No se pudo registrar la gestión de cobranza.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        return new RegistrarGestionCobranzaRespuesta
        {
            Exito = true,
            Gestion = new GestionCobranzaRegistradaContrato
            {
                GestionId = datos.GestionId.ToString("D"),
                CreditoId = datos.CreditoId.ToString("D"),
                Etapa = datos.Etapa,
                Fecha = datos.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Medio = datos.Medio,
                Resultado = datos.Resultado,
                CompromisoPago = datos.CompromisoPago?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
                NumeroJuicio = datos.NumeroJuicio ?? string.Empty,
                AbogadoPatrocinador = datos.AbogadoPatrocinador ?? string.Empty,
                ArchivoRespaldoId = datos.ArchivoRespaldoId?.ToString("D") ?? string.Empty,
                GestorId = datos.GestorId.ToString("D"),
                CargoCobrado = new Dinero { Centavos = datos.CargoCobradoCentavos },
            },
        };
    }

    /// <summary>Aplica el diferimiento extraordinario <c>JPRFM-2026-051-F</c> (<c>SCRUM-94 CA-2</c>).</summary>
    public override async Task<DiferirCreditoRespuesta> DiferirCredito(
        DiferirCreditoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloDiferir("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.CreditoId, out var creditoId))
        {
            return FalloDiferir("E-CRE-CREDITO-ID", "El identificador del crédito no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.MedidaId, out var medidaId))
        {
            return FalloDiferir("E-CRE-ALIVIO-MEDIDA", "El identificador de la medida de alivio no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.ResolucionId, out var resolucionId))
        {
            return FalloDiferir("E-CRE-ALIVIO-RESOLUCION", "El identificador de la resolución no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuid(request.ArchivoEvidenciaId, out var archivoId))
        {
            return FalloDiferir("E-CRE-ALIVIO-EVIDENCIA", "El identificador del archivo de evidencia no tiene el formato UUID requerido.", false);
        }

        var comando = new DiferirCreditoComando(
            comandoId,
            creditoId,
            medidaId,
            request.DiasDiferimiento,
            resolucionId,
            archivoId,
            request.EvaluacionAfectacionRealizada,
            request.TablaInformadaAlDeudor,
            request.AceptacionEscritaDeudor);

        var respuesta = await _servicioCobranza
            .Diferir(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloDiferir(
                respuesta.Error?.Codigo ?? "E-CRE-ALIVIO-DIFERIMIENTO",
                respuesta.Error?.Mensaje ?? "No se pudo aplicar el diferimiento extraordinario.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        return new DiferirCreditoRespuesta
        {
            Exito = true,
            Diferimiento = new DiferimientoCreditoAplicadoContrato
            {
                CreditoId = datos.CreditoId.ToString("D"),
                MedidaId = datos.MedidaId.ToString("D"),
                PeriodoGracia = datos.PeriodoGracia,
                NumeroPeriodosGracia = datos.NumeroPeriodosGracia,
                DiasDiferimiento = datos.DiasDiferimiento,
                ResolucionId = datos.ResolucionId.ToString("D"),
                ArchivoEvidenciaId = datos.ArchivoEvidenciaId.ToString("D"),
                CuotasDiferidas = datos.CuotasDiferidas,
                NuevaFechaVencimiento = datos.NuevaFechaVencimiento.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            },
        };
    }

    /// <summary>Simula una precancelación total o parcial sin penalidad (<c>SCRUM-95 / CU-D6.2</c>).</summary>
    public override async Task<SimularPrecancelacionRespuesta> SimularPrecancelacion(
        SimularPrecancelacionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuidOpcional(request.CreditoId, out var creditoId))
        {
            return new SimularPrecancelacionRespuesta
            {
                Exito = false,
                Error = CrearError("E-CRE-CREDITO-ID", "El identificador del crédito no tiene el formato UUID requerido.", false),
            };
        }

        var consulta = new SimularPrecancelacionConsulta(
            creditoId,
            string.IsNullOrWhiteSpace(request.NumeroOperacion) ? null : request.NumeroOperacion,
            request.Total,
            request.MontoAbonoCapital?.Centavos,
            string.IsNullOrWhiteSpace(request.Recalculo) ? null : request.Recalculo);

        var respuesta = await _servicioPrecancelacion
            .SimularPrecancelacion(consulta, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return new SimularPrecancelacionRespuesta
            {
                Exito = false,
                Error = CrearError(
                    respuesta.Error?.Codigo ?? "E-CRE-PRECANCEL-SIMULACION",
                    respuesta.Error?.Mensaje ?? "No se pudo simular la precancelación del crédito.",
                    respuesta.Error?.EsTecnico ?? false),
            };
        }

        var d = respuesta.Datos;
        return new SimularPrecancelacionRespuesta
        {
            Exito = true,
            Simulacion = new SimulacionPrecancelacionContrato
            {
                CreditoId = d.CreditoId.ToString("D"),
                NumeroOperacion = d.NumeroOperacion,
                FechaCorte = d.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Total = d.Total,
                Recalculo = d.Recalculo,
                CapitalPendienteAnterior = new Dinero { Centavos = d.CapitalPendienteAnteriorCentavos },
                CapitalAbonado = new Dinero { Centavos = d.CapitalAbonadoCentavos },
                CapitalPendienteResultante = new Dinero { Centavos = d.CapitalPendienteResultanteCentavos },
                InteresDevengadoAlCorte = new Dinero { Centavos = d.InteresDevengadoAlCorteCentavos },
                MoraPendiente = new Dinero { Centavos = d.MoraPendienteCentavos },
                Penalidad = new Dinero { Centavos = d.PenalidadCentavos },
                TotalAPagar = new Dinero { Centavos = d.TotalAPagarCentavos },
                CuotasPendientesAnteriores = d.CuotasPendientesAnteriores,
                CuotasPendientesResultantes = d.CuotasPendientesResultantes,
                NuevaFechaVencimiento = d.NuevaFechaVencimiento.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            },
        };
    }

    /// <summary>Ejecuta la precancelación total o parcial de un crédito (<c>SCRUM-95 / CU-D6.2</c>).</summary>
    public override async Task<PrecancelarCreditoRespuesta> PrecancelarCredito(
        PrecancelarCreditoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IntentarParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return FalloPrecancelar("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuidOpcional(request.CreditoId, out var creditoId))
        {
            return FalloPrecancelar("E-CRE-CREDITO-ID", "El identificador del crédito no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuidOpcional(request.TurnoId, out var turnoId))
        {
            return FalloPrecancelar("E-TES-TURNO-ID-INVALIDO", "El identificador del turno no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuidOpcional(request.SolicitudAprobacionId, out var solicitudAprobacionId))
        {
            return FalloPrecancelar("E-TES-013", "El identificador de la solicitud de aprobación no tiene el formato UUID requerido.", false);
        }

        if (!IntentarParsearUuidOpcional(request.AprobadoPor, out var aprobadoPor))
        {
            return FalloPrecancelar("E-TES-013", "El identificador del aprobador no tiene el formato UUID requerido.", false);
        }

        DatosFormularioLicitudEntrada? licitud = null;
        if (request.FormularioLicitud is not null)
        {
            if (!IntentarParsearUuidOpcional(request.FormularioLicitud.ArchivoId, out var archivoLicitudId))
            {
                return FalloPrecancelar("E-CMP-ARCHIVO-ID", "El identificador del archivo de licitud no tiene el formato UUID requerido.", false);
            }

            licitud = new DatosFormularioLicitudEntrada(
                request.FormularioLicitud.BeneficiarioFinal,
                request.FormularioLicitud.OrigenFondos,
                request.FormularioLicitud.DestinoFondos,
                request.FormularioLicitud.Forma,
                archivoLicitudId);
        }

        var comando = new PrecancelarCreditoComando(
            comandoId,
            creditoId,
            string.IsNullOrWhiteSpace(request.NumeroOperacion) ? null : request.NumeroOperacion,
            request.Total,
            request.MontoAbonoCapital?.Centavos,
            string.IsNullOrWhiteSpace(request.Recalculo) ? null : request.Recalculo,
            turnoId,
            string.IsNullOrWhiteSpace(request.CanalCodigo) ? null : request.CanalCodigo,
            string.IsNullOrWhiteSpace(request.DocumentoSoporte) ? null : request.DocumentoSoporte,
            solicitudAprobacionId,
            aprobadoPor,
            licitud,
            string.IsNullOrWhiteSpace(request.CodigoTipoTransaccion) ? null : request.CodigoTipoTransaccion);

        var respuesta = await _servicioPrecancelacion
            .Precancelar(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return FalloPrecancelar(
                respuesta.Error?.Codigo ?? "E-CRE-PRECANCEL",
                respuesta.Error?.Mensaje ?? "No se pudo precancelar el crédito.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var d = respuesta.Datos;
        return new PrecancelarCreditoRespuesta
        {
            Exito = true,
            Precancelacion = new PrecancelacionCreditoContrato
            {
                PendienteDobleFirma = d.PendienteDobleFirma,
                SolicitudAprobacionId = d.SolicitudAprobacionId?.ToString("D") ?? string.Empty,
                IntencionFinancieraId = d.IntencionFinancieraId?.ToString("D") ?? string.Empty,
                PrecancelacionId = d.PrecancelacionId?.ToString("D") ?? string.Empty,
                PagoId = d.PagoId?.ToString("D") ?? string.Empty,
                TransaccionId = d.TransaccionId?.ToString("D") ?? string.Empty,
                Comprobante = d.Comprobante ?? string.Empty,
                AsientoId = d.AsientoId?.ToString("D") ?? string.Empty,
                NumeroAsiento = d.NumeroAsiento ?? string.Empty,
                CreditoId = d.CreditoId.ToString("D"),
                NumeroOperacion = d.NumeroOperacion,
                SocioId = d.SocioId.ToString("D"),
                Total = d.Total,
                Recalculo = d.Recalculo,
                TurnoId = d.TurnoId?.ToString("D") ?? string.Empty,
                FechaContable = d.FechaContable.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                CapitalAbonado = new Dinero { Centavos = d.CapitalAbonadoCentavos },
                InteresDevengadoPagado = new Dinero { Centavos = d.InteresDevengadoPagadoCentavos },
                MoraPagada = new Dinero { Centavos = d.MoraPagadaCentavos },
                Penalidad = new Dinero { Centavos = d.PenalidadCentavos },
                TotalPagado = new Dinero { Centavos = d.TotalPagadoCentavos },
                SaldoCapitalAnterior = new Dinero { Centavos = d.SaldoCapitalAnteriorCentavos },
                SaldoCapitalResultante = new Dinero { Centavos = d.SaldoCapitalResultanteCentavos },
                EstadoCreditoResultante = d.EstadoCreditoResultante,
                GarantiasRealesLiberadas = d.GarantiasRealesLiberadas,
                BloqueosAhorroLiberados = d.BloqueosAhorroLiberados,
                MontoBloqueosLiberados = new Dinero { Centavos = d.MontoBloqueosLiberadosCentavos },
                FormularioLicitudId = d.FormularioLicitudId?.ToString("D") ?? string.Empty,
            },
        };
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

    private static RegistrarGarantiaRealRespuesta FalloRegistrarReal(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    private static RegistrarGaranteCreditoRespuesta FalloRegistrarGarante(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    private static RevaluarGarantiaRealRespuesta FalloRevaluar(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    private static LiberarGarantiasCreditoRespuesta FalloLiberar(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    private static RegistrarGestionCobranzaRespuesta FalloRegistrarGestion(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    private static DiferirCreditoRespuesta FalloDiferir(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };

    private static PrecancelarCreditoRespuesta FalloPrecancelar(string codigo, string mensaje, bool esTecnico) =>
        new() { Exito = false, Error = CrearError(codigo, mensaje, esTecnico) };
}
