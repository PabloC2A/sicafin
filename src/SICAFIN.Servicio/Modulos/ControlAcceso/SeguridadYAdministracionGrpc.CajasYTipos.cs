using System.Globalization;
using Google.Protobuf.Collections;
using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Servicio.Modulos.ControlAcceso;

public sealed partial class SeguridadYAdministracionGrpc
{
    /// <summary>Configura cajas, fondos y tipos de transacción vigentes (<c>SCRUM-35 CA-1, CA-2</c>).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ConfigurarCajasYTiposTransaccionRespuesta> ConfigurarCajasYTiposTransaccion(
        ConfigurarCajasYTiposTransaccionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return new ConfigurarCajasYTiposTransaccionRespuesta { Exito = false, Error = ErrorComandoId() };
        }

        if (!TryMapearCajasEntrada(request.Cajas, out var cajas, out var errorCaja))
        {
            return new ConfigurarCajasYTiposTransaccionRespuesta { Exito = false, Error = errorCaja };
        }

        if (!TryMapearTiposEntrada(request.TiposTransaccion, out var tipos, out var errorTipo))
        {
            return new ConfigurarCajasYTiposTransaccionRespuesta { Exito = false, Error = errorTipo };
        }

        var resultado = await servicioConfigurarCajasYTipos.ConfigurarCajasParaServicio(
            new ConfigurarCajasYTiposComando(comandoId, cajas, tipos),
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new ConfigurarCajasYTiposTransaccionRespuesta { Exito = false, Error = MapearErrorCajasYTipos(resultado) };
        }

        var respuesta = new ConfigurarCajasYTiposTransaccionRespuesta { Exito = true };
        respuesta.Cajas.AddRange(resultado.Datos.Cajas.Select(MapearCajaContrato));
        respuesta.TiposTransaccion.AddRange(resultado.Datos.TiposTransaccion.Select(MapearTipoTransaccionContrato));
        return respuesta;
    }

    /// <summary>Lista las cajas y tipos de transacción vigentes, opcionalmente filtrados (<c>SCRUM-35</c>).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ListarCajasYTiposTransaccionRespuesta> ListarCajasYTiposTransaccion(
        ListarCajasYTiposTransaccionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        Guid? oficinaId = null;
        if (!string.IsNullOrWhiteSpace(request.OficinaId))
        {
            if (!TryParsearUuid(request.OficinaId, out var oficinaParseada))
            {
                return new ListarCajasYTiposTransaccionRespuesta
                {
                    Exito = false,
                    Error = CrearErrorFuncional("E-TES-CAJA-OFICINA-INVALIDA", "El identificador de la oficina no tiene formato UUID válido."),
                };
            }

            oficinaId = oficinaParseada;
        }

        var resultado = await servicioConfigurarCajasYTipos.ListarCajasYTiposParaServicio(
            new ListarCajasYTiposConsulta(oficinaId, request.SoloPermitidosNorma),
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new ListarCajasYTiposTransaccionRespuesta { Exito = false, Error = MapearErrorCajasYTipos(resultado) };
        }

        var respuesta = new ListarCajasYTiposTransaccionRespuesta { Exito = true };
        respuesta.Cajas.AddRange(resultado.Datos.Cajas.Select(MapearCajaContrato));
        respuesta.TiposTransaccion.AddRange(resultado.Datos.TiposTransaccion.Select(MapearTipoTransaccionContrato));
        return respuesta;
    }

    private static bool TryMapearCajasEntrada(
        RepeatedField<CajaEntradaContrato> contratos,
        out List<CajaEntrada> cajas,
        out Error? error)
    {
        cajas = new List<CajaEntrada>(contratos.Count);
        foreach (var c in contratos)
        {
            Guid? cajaId = null;
            if (!string.IsNullOrWhiteSpace(c.CajaId))
            {
                if (!TryParsearUuid(c.CajaId, out var cajaParseada))
                {
                    error = CrearErrorFuncional("E-TES-CAJA-ID-INVALIDO", "El identificador de la caja no tiene formato UUID válido.");
                    return false;
                }

                cajaId = cajaParseada;
            }

            if (!TryParsearUuid(c.OficinaId, out var oficinaId))
            {
                error = CrearErrorFuncional("E-TES-CAJA-OFICINA-INVALIDA", "El identificador de la oficina de la caja no tiene formato UUID válido.");
                return false;
            }

            cajas.Add(new CajaEntrada(
                cajaId,
                oficinaId,
                ConvertirTipoCajaTexto(c.Tipo),
                c.LimiteEfectivo?.Centavos ?? 0));
        }

        error = null;
        return true;
    }

    private static bool TryMapearTiposEntrada(
        RepeatedField<TipoTransaccionEntradaContrato> contratos,
        out List<TipoTransaccionEntrada> tipos,
        out Error? error)
    {
        tipos = new List<TipoTransaccionEntrada>(contratos.Count);
        foreach (var t in contratos)
        {
            Guid? tipoId = null;
            if (!string.IsNullOrWhiteSpace(t.TipoId))
            {
                if (!TryParsearUuid(t.TipoId, out var tipoParseado))
                {
                    error = CrearErrorFuncional("E-TES-TIPO-ID-INVALIDO", "El identificador del tipo de transacción no tiene formato UUID válido.");
                    return false;
                }

                tipoId = tipoParseado;
            }

            tipos.Add(new TipoTransaccionEntrada(
                tipoId,
                t.Codigo,
                ConvertirModuloTransaccionTexto(t.Modulo),
                ConvertirNaturalezaTransaccionTexto(t.Naturaleza),
                t.AfectaEfectivo,
                t.RequiereDobleFirma,
                t.MontoDobleFirma?.Centavos ?? 0));
        }

        error = null;
        return true;
    }

    private static Error MapearErrorCajasYTipos<T>(RespuestaServicioCajasYTipos<T> respuesta) => new()
    {
        Codigo = respuesta.CodigoError ?? "E-DAT-000",
        Mensaje = respuesta.MensajeError ?? "No se pudo completar la configuración de cajas y tipos de transacción.",
        Tipo = respuesta.EsErrorTecnico ? TipoError.Tecnico : TipoError.Funcional,
    };

    private static CajaDatosContrato MapearCajaContrato(CajaDto dto) => new()
    {
        CajaId = dto.CajaId.ToString("D"),
        OficinaId = dto.OficinaId.ToString("D"),
        Tipo = dto.Tipo switch
        {
            "VENTANILLA" => TipoCajaContrato.TipoCajaVentanilla,
            "FONDO" => TipoCajaContrato.TipoCajaFondo,
            _ => TipoCajaContrato.TipoCajaNoEspecificado,
        },
        LimiteEfectivo = new SICAFIN.Contratos.Comun.Dinero { Centavos = dto.LimiteEfectivoCentavos },
    };

    private static TipoTransaccionDatosContrato MapearTipoTransaccionContrato(TipoTransaccionDto dto) => new()
    {
        TipoId = dto.TipoId.ToString("D"),
        Codigo = dto.Codigo,
        Modulo = dto.Modulo switch
        {
            "AHO" => ModuloTransaccionContrato.ModuloTransaccionAho,
            "CRE" => ModuloTransaccionContrato.ModuloTransaccionCre,
            "PER" => ModuloTransaccionContrato.ModuloTransaccionPer,
            "TES" => ModuloTransaccionContrato.ModuloTransaccionTes,
            "CON" => ModuloTransaccionContrato.ModuloTransaccionCon,
            _ => ModuloTransaccionContrato.ModuloTransaccionNoEspecificado,
        },
        Naturaleza = dto.Naturaleza switch
        {
            "I" => NaturalezaTransaccionContrato.NaturalezaTransaccionIngreso,
            "E" => NaturalezaTransaccionContrato.NaturalezaTransaccionEgreso,
            _ => NaturalezaTransaccionContrato.NaturalezaTransaccionNoEspecificada,
        },
        AfectaEfectivo = dto.AfectaEfectivo,
        PermitidaNorma = dto.PermitidaNorma,
        RequiereDobleFirma = dto.RequiereDobleFirma,
        MontoDobleFirma = new SICAFIN.Contratos.Comun.Dinero { Centavos = dto.MontoDobleFirmaCentavos },
    };

    private static string ConvertirTipoCajaTexto(TipoCajaContrato tipo) => tipo switch
    {
        TipoCajaContrato.TipoCajaVentanilla => "VENTANILLA",
        TipoCajaContrato.TipoCajaFondo => "FONDO",
        _ => string.Empty,
    };

    private static string ConvertirModuloTransaccionTexto(ModuloTransaccionContrato modulo) => modulo switch
    {
        ModuloTransaccionContrato.ModuloTransaccionAho => "AHO",
        ModuloTransaccionContrato.ModuloTransaccionCre => "CRE",
        ModuloTransaccionContrato.ModuloTransaccionPer => "PER",
        ModuloTransaccionContrato.ModuloTransaccionTes => "TES",
        ModuloTransaccionContrato.ModuloTransaccionCon => "CON",
        _ => string.Empty,
    };

    private static string ConvertirNaturalezaTransaccionTexto(NaturalezaTransaccionContrato naturaleza) => naturaleza switch
    {
        NaturalezaTransaccionContrato.NaturalezaTransaccionIngreso => "I",
        NaturalezaTransaccionContrato.NaturalezaTransaccionEgreso => "E",
        _ => string.Empty,
    };
}
