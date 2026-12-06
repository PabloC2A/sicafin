using System.Globalization;
using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.D6;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D6;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D6;

/// <summary>
/// Adaptador gRPC del módulo D6 Cartera, cobranza y garantías (<c>SCRUM-71 / CU-D6.5</c>);
/// traduce mensajes de transporte hacia <see cref="ServicioRegistrarGarantia"/> sin acoplarse a <c>SICAFIN.Dominio</c>.
/// </summary>
[EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
public sealed class CobranzaYGarantiasGrpc(
    ServicioRegistrarGarantia servicio)
    : ServicioCobranzaYGarantias.ServicioCobranzaYGarantiasBase
{
    private readonly ServicioRegistrarGarantia _servicio =
        servicio ?? throw new ArgumentNullException(nameof(servicio));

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
}
