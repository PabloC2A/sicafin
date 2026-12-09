using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.ControlAcceso;

public sealed partial class SeguridadYAdministracionGrpc
{
    /// <summary>Configura la institución única, su oficina activa y su vínculo común (CU-D13.3 CA-1).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ConfigurarInstitucionRespuesta> ConfigurarInstitucion(
        ConfigurarInstitucionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryConstruirComandoConfigurarInstitucion(request, out var comando, out var errorEntrada))
        {
            return new ConfigurarInstitucionRespuesta { Exito = false, Error = errorEntrada };
        }

        var resultado = await servicioConfigurarInstitucion.ConfigurarInstitucionParaServicio(
            comando!,
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new ConfigurarInstitucionRespuesta { Exito = false, Error = MapearErrorInstitucion(resultado) };
        }

        return new ConfigurarInstitucionRespuesta
        {
            Exito = true,
            Institucion = MapearInstitucionContrato(resultado.Datos.Institucion),
            Oficina = MapearOficinaContrato(resultado.Datos.Oficina),
            VinculoComun = MapearVinculoContrato(resultado.Datos.VinculoComun),
        };
    }

    /// <summary>Actualiza la dirección y datos operativos de la única oficina (Flujo 1a CA-2).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ActualizarOficinaRespuesta> ActualizarOficina(
        ActualizarOficinaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            return new ActualizarOficinaRespuesta { Exito = false, Error = ErrorComandoId() };
        }

        if (!TryParsearUuid(request.OficinaId, out var oficinaId))
        {
            return new ActualizarOficinaRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-REG-OFICINA-ID", "El identificador de la oficina no tiene el formato UUID requerido."),
            };
        }

        var resultado = await servicioConfigurarInstitucion.ActualizarOficinaParaServicio(
            new ActualizarOficinaComando(
                comandoId,
                oficinaId,
                request.Direccion,
                NormalizarTextoOpcional(request.Referencia),
                NormalizarTextoOpcional(request.ParroquiaId),
                request.HasExhibeAutorizacion ? request.ExhibeAutorizacion : null),
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new ActualizarOficinaRespuesta { Exito = false, Error = MapearErrorInstitucion(resultado) };
        }

        return new ActualizarOficinaRespuesta
        {
            Exito = true,
            Oficina = MapearOficinaContrato(resultado.Datos),
        };
    }

    /// <summary>Cierra la vigencia del vínculo común anterior y registra uno nuevo compatible (Flujo 1b CA-3).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<CambiarVinculoComunRespuesta> CambiarVinculoComun(
        CambiarVinculoComunSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryConstruirComandoCambiarVinculo(request, out var comando, out var errorEntrada))
        {
            return new CambiarVinculoComunRespuesta { Exito = false, Error = errorEntrada };
        }

        var resultado = await servicioConfigurarInstitucion.CambiarVinculoComunParaServicio(
            comando!,
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new CambiarVinculoComunRespuesta { Exito = false, Error = MapearErrorInstitucion(resultado) };
        }

        return new CambiarVinculoComunRespuesta
        {
            Exito = true,
            VinculoCerrado = MapearVinculoContrato(resultado.Datos.VinculoCerrado),
            VinculoVigente = MapearVinculoContrato(resultado.Datos.VinculoVigente),
        };
    }

    /// <summary>Consulta la configuración institucional vigente, su oficina única y su historial de vínculos.</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ObtenerConfiguracionInstitucionalRespuesta> ObtenerConfiguracionInstitucional(
        ObtenerConfiguracionInstitucionalSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var resultado = await servicioConfigurarInstitucion
            .ObtenerConfiguracionInstitucionalParaServicio(context.CancellationToken)
            .ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new ObtenerConfiguracionInstitucionalRespuesta
            {
                Exito = false,
                Error = MapearErrorInstitucion(resultado),
            };
        }

        return MapearObtenerConfiguracionRespuesta(resultado.Datos);
    }

    private static bool TryConstruirComandoConfigurarInstitucion(
        ConfigurarInstitucionSolicitud request,
        out ConfigurarInstitucionComando? comando,
        out Error? error)
    {
        comando = null;
        if (!TryParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            error = ErrorComandoId();
            return false;
        }

        if (request.Institucion is null || request.Oficina is null || request.VinculoComun is null)
        {
            error = CrearErrorFuncional("E-REG-DATOS-INCOMPLETOS", "Debe enviar institución, oficina y vínculo común.");
            return false;
        }

        var inst = request.Institucion;
        if (!TryParsearFecha(inst.FechaResolucion, out var fechaResolucion)
            || !TryParsearFecha(inst.FechaLimiteRegularizacion, out var fechaLimite)
            || !TryParsearFechaOpcional(inst.FechaUltimaActualizacionUafe, out var fechaUafe))
        {
            error = CrearErrorFuncional("E-REG-FECHA-INVALIDA", "Las fechas institucionales deben tener formato AAAA-MM-DD.");
            return false;
        }

        if (!TryParsearVinculoSolicitud(request.VinculoComun, out var vinculoSolicitud, out error))
        {
            return false;
        }

        comando = new ConfigurarInstitucionComando(
            comandoId,
            MapearDatosInstitucionSolicitud(inst, fechaResolucion, fechaLimite, fechaUafe),
            new DatosOficinaSolicitud(
                request.Oficina.ParroquiaId,
                request.Oficina.CodigoSeps,
                request.Oficina.Direccion,
                request.Oficina.Referencia,
                request.Oficina.ExhibeAutorizacion),
            vinculoSolicitud!);
        return true;
    }

    private static bool TryConstruirComandoCambiarVinculo(
        CambiarVinculoComunSolicitud request,
        out CambiarVinculoComunComando? comando,
        out Error? error)
    {
        comando = null;
        if (!TryParsearUuid(request.ComandoId?.Valor, out var comandoId))
        {
            error = ErrorComandoId();
            return false;
        }

        if (!TryParsearUuid(request.InstitucionId, out var institucionId))
        {
            error = CrearErrorFuncional("E-REG-INSTITUCION-ID", "El identificador de la institución no tiene el formato UUID requerido.");
            return false;
        }

        if (!TryParsearFecha(request.FechaCierreAnterior, out var fechaCierre))
        {
            error = CrearErrorFuncional("E-REG-FECHA-INVALIDA", "La fecha de cierre debe expresarse en formato AAAA-MM-DD.");
            return false;
        }

        if (request.NuevoVinculo is null)
        {
            error = CrearErrorFuncional("E-REG-DATOS-INCOMPLETOS", "Debe enviar los datos del nuevo vínculo común.");
            return false;
        }

        if (!TryParsearVinculoSolicitud(request.NuevoVinculo, out var vinculoSolicitud, out error))
        {
            return false;
        }

        comando = new CambiarVinculoComunComando(comandoId, institucionId, fechaCierre, vinculoSolicitud!);
        return true;
    }

    private static DatosInstitucionSolicitud MapearDatosInstitucionSolicitud(
        InstitucionDatosContrato inst,
        DateOnly fechaResolucion,
        DateOnly fechaLimite,
        DateOnly? fechaUafe) => new(
            inst.Ruc,
            inst.Denominacion,
            ConvertirTipoEntidadTexto(inst.TipoEntidad),
            inst.ResolucionSeps,
            fechaResolucion,
            inst.CodigoCatastro,
            inst.CodigoUafe,
            fechaUafe,
            ConvertirEstadoJuridicoTexto(inst.EstadoJuridico),
            ConvertirEstadoRegularizacionTexto(inst.EstadoRegularizacion),
            fechaLimite,
            inst.SeguroDepositos,
            inst.Telefono,
            inst.CorreoElectronico,
            ConvertirReglaGaranteTexto(inst.ReglaSocioGarante),
            inst.ExigeAprobacionAsiento,
            inst.ExigeTestigoArqueo);

    private static ObtenerConfiguracionInstitucionalRespuesta MapearObtenerConfiguracionRespuesta(
        ConfiguracionInstitucionalDto datos)
    {
        var respuesta = new ObtenerConfiguracionInstitucionalRespuesta
        {
            Exito = true,
            Configurada = datos.Configurada,
        };

        if (datos.Institucion is not null)
        {
            respuesta.Institucion = MapearInstitucionContrato(datos.Institucion);
        }

        if (datos.Oficina is not null)
        {
            respuesta.Oficina = MapearOficinaContrato(datos.Oficina);
        }

        if (datos.VinculoVigente is not null)
        {
            respuesta.VinculoVigente = MapearVinculoContrato(datos.VinculoVigente);
        }

        respuesta.HistorialVinculos.AddRange(datos.HistorialVinculos.Select(MapearVinculoContrato));
        return respuesta;
    }

    private static Error MapearErrorInstitucion<T>(RespuestaServicioInstitucion<T> respuesta) => CrearError(
        respuesta.CodigoError,
        respuesta.MensajeError,
        respuesta.EsErrorTecnico,
        CodigoErrorPorDefecto,
        "No se pudo completar la operación institucional solicitada.");

    private static bool TryParsearVinculoSolicitud(
        VinculoComunDatosContrato contrato,
        out DatosVinculoComunSolicitud? solicitud,
        out Error? error)
    {
        if (!TryParsearFecha(contrato.VigenteDesde, out var desde)
            || !TryParsearFechaOpcional(contrato.VigenteHasta, out var hasta))
        {
            solicitud = null;
            error = CrearErrorFuncional("E-REG-FECHA-INVALIDA", "Las fechas del vínculo común deben tener formato AAAA-MM-DD.");
            return false;
        }

        solicitud = new DatosVinculoComunSolicitud(
            ConvertirTipoVinculoTexto(contrato.Tipo),
            contrato.EntidadReferencia,
            contrato.DocumentoLegal,
            desde,
            hasta);
        error = null;
        return true;
    }

    private static InstitucionDatosContrato MapearInstitucionContrato(InstitucionDto dto) => new()
    {
        InstitucionId = dto.InstitucionId.ToString("D"),
        Ruc = dto.Ruc,
        Denominacion = dto.Denominacion,
        TipoEntidad = dto.TipoEntidad switch
        {
            "COMUNAL" => TipoEntidadInstitucionContrato.TipoEntidadInstitucionComunal,
            "AHORRO" => TipoEntidadInstitucionContrato.TipoEntidadInstitucionAhorro,
            _ => TipoEntidadInstitucionContrato.TipoEntidadInstitucionNoEspecificado,
        },
        ResolucionSeps = dto.ResolucionSeps,
        FechaResolucion = FormatearFecha(dto.FechaResolucion),
        CodigoCatastro = dto.CodigoCatastro ?? string.Empty,
        CodigoUafe = dto.CodigoUafe ?? string.Empty,
        FechaUltimaActualizacionUafe = FormatearFechaOpcional(dto.FechaUltimaActualizacionUafe),
        EstadoJuridico = dto.EstadoJuridico switch
        {
            "ACTIVA" => EstadoJuridicoInstitucionContrato.EstadoJuridicoInstitucionActiva,
            "EN_LIQUIDACION" => EstadoJuridicoInstitucionContrato.EstadoJuridicoInstitucionEnLiquidacion,
            "LIQUIDADA" => EstadoJuridicoInstitucionContrato.EstadoJuridicoInstitucionLiquidada,
            _ => EstadoJuridicoInstitucionContrato.EstadoJuridicoInstitucionNoEspecificado,
        },
        EstadoRegularizacion = dto.EstadoRegularizacion switch
        {
            "CONSTITUCION_EXTRAORDINARIA" => EstadoRegularizacionInstitucionContrato.EstadoRegularizacionConstitucionExtraordinaria,
            "ADECUACION" => EstadoRegularizacionInstitucionContrato.EstadoRegularizacionAdecuacion,
            "REGULARIZADA" => EstadoRegularizacionInstitucionContrato.EstadoRegularizacionRegularizada,
            _ => EstadoRegularizacionInstitucionContrato.EstadoRegularizacionNoEspecificado,
        },
        FechaLimiteRegularizacion = FormatearFecha(dto.FechaLimiteRegularizacion),
        SeguroDepositos = dto.SeguroDepositos,
        Telefono = dto.Telefono,
        CorreoElectronico = dto.CorreoElectronico,
        ReglaSocioGarante = dto.ReglaSocioGarante switch
        {
            "RECHAZAR_BAJA" => ReglaSocioGaranteContrato.ReglaSocioGaranteRechazarBaja,
            "RETENER_AHORRO" => ReglaSocioGaranteContrato.ReglaSocioGaranteRetenerAhorro,
            _ => ReglaSocioGaranteContrato.ReglaSocioGaranteNoEspecificada,
        },
        ExigeAprobacionAsiento = dto.ExigeAprobacionAsiento,
        ExigeTestigoArqueo = dto.ExigeTestigoArqueo,
    };

    private static OficinaDatosContrato MapearOficinaContrato(OficinaDto dto) => new()
    {
        OficinaId = dto.OficinaId.ToString("D"),
        InstitucionId = dto.InstitucionId.ToString("D"),
        ParroquiaId = dto.ParroquiaId,
        CodigoSeps = dto.CodigoSeps,
        Direccion = dto.Direccion,
        Referencia = dto.Referencia ?? string.Empty,
        ExhibeAutorizacion = dto.ExhibeAutorizacion,
    };

    private static VinculoComunDatosContrato MapearVinculoContrato(VinculoComunDto dto) => new()
    {
        VinculoId = dto.VinculoId.ToString("D"),
        InstitucionId = dto.InstitucionId.ToString("D"),
        Tipo = dto.Tipo switch
        {
            "GEOGRAFICO" => TipoVinculoComunContrato.TipoVinculoComunGeografico,
            "GREMIO" => TipoVinculoComunContrato.TipoVinculoComunGremio,
            "INSTITUCION" => TipoVinculoComunContrato.TipoVinculoComunInstitucion,
            "EMPLEADOR" => TipoVinculoComunContrato.TipoVinculoComunEmpleador,
            "FAMILIAR" => TipoVinculoComunContrato.TipoVinculoComunFamiliar,
            "BARRIAL" => TipoVinculoComunContrato.TipoVinculoComunBarrial,
            "COOPERATIVA_NO_AYC" => TipoVinculoComunContrato.TipoVinculoComunCooperativaNoAyc,
            _ => TipoVinculoComunContrato.TipoVinculoComunNoEspecificado,
        },
        EntidadReferencia = dto.EntidadReferencia ?? string.Empty,
        DocumentoLegal = dto.DocumentoLegal,
        VigenteDesde = FormatearFecha(dto.VigenteDesde),
        VigenteHasta = FormatearFechaOpcional(dto.VigenteHasta),
    };

    private static string ConvertirTipoEntidadTexto(TipoEntidadInstitucionContrato tipo) => tipo switch
    {
        TipoEntidadInstitucionContrato.TipoEntidadInstitucionComunal => "COMUNAL",
        TipoEntidadInstitucionContrato.TipoEntidadInstitucionAhorro => "AHORRO",
        _ => string.Empty,
    };

    private static string ConvertirEstadoJuridicoTexto(EstadoJuridicoInstitucionContrato estado) => estado switch
    {
        EstadoJuridicoInstitucionContrato.EstadoJuridicoInstitucionActiva => "ACTIVA",
        EstadoJuridicoInstitucionContrato.EstadoJuridicoInstitucionEnLiquidacion => "EN_LIQUIDACION",
        EstadoJuridicoInstitucionContrato.EstadoJuridicoInstitucionLiquidada => "LIQUIDADA",
        _ => string.Empty,
    };

    private static string ConvertirEstadoRegularizacionTexto(EstadoRegularizacionInstitucionContrato estado) => estado switch
    {
        EstadoRegularizacionInstitucionContrato.EstadoRegularizacionConstitucionExtraordinaria => "CONSTITUCION_EXTRAORDINARIA",
        EstadoRegularizacionInstitucionContrato.EstadoRegularizacionAdecuacion => "ADECUACION",
        EstadoRegularizacionInstitucionContrato.EstadoRegularizacionRegularizada => "REGULARIZADA",
        _ => string.Empty,
    };

    private static string ConvertirReglaGaranteTexto(ReglaSocioGaranteContrato regla) => regla switch
    {
        ReglaSocioGaranteContrato.ReglaSocioGaranteRechazarBaja => "RECHAZAR_BAJA",
        ReglaSocioGaranteContrato.ReglaSocioGaranteRetenerAhorro => "RETENER_AHORRO",
        _ => string.Empty,
    };

    private static string ConvertirTipoVinculoTexto(TipoVinculoComunContrato tipo) => tipo switch
    {
        TipoVinculoComunContrato.TipoVinculoComunGeografico => "GEOGRAFICO",
        TipoVinculoComunContrato.TipoVinculoComunGremio => "GREMIO",
        TipoVinculoComunContrato.TipoVinculoComunInstitucion => "INSTITUCION",
        TipoVinculoComunContrato.TipoVinculoComunEmpleador => "EMPLEADOR",
        TipoVinculoComunContrato.TipoVinculoComunFamiliar => "FAMILIAR",
        TipoVinculoComunContrato.TipoVinculoComunBarrial => "BARRIAL",
        TipoVinculoComunContrato.TipoVinculoComunCooperativaNoAyc => "COOPERATIVA_NO_AYC",
        _ => string.Empty,
    };
}
