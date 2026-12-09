using Google.Protobuf.Collections;
using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.ControlAcceso;

public sealed partial class SeguridadYAdministracionGrpc
{
    /// <summary>Carga un catálogo externo con sus valores, homologaciones y ente nuevo si aplica (<c>SCRUM-36 CA-1, CA-3, CA-4</c>).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<CargarCatalogoExternoRespuesta> CargarCatalogoExterno(
        CargarCatalogoExternoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryConstruirComandoCargarCatalogo(request, out var comando, out var errorEntrada))
        {
            return new CargarCatalogoExternoRespuesta { Exito = false, Error = errorEntrada };
        }

        var resultado = await servicioCatalogosExternos.CargarCatalogoParaServicio(
            comando!,
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new CargarCatalogoExternoRespuesta { Exito = false, Error = MapearErrorCatalogos(resultado) };
        }

        return new CargarCatalogoExternoRespuesta
        {
            Exito = true,
            EnteRegistrado = resultado.Datos.EnteRegistrado,
            Catalogo = MapearCatalogoContrato(resultado.Datos.Catalogo),
            CodigoVerificado = resultado.Datos.CodigoVerificado ?? string.Empty,
        };
    }

    /// <summary>Registra un nivel de jerarquía normativa o política de retención documental (<c>SCRUM-36 Flujo 1a CA-2</c>).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<RegistrarTablaReferenciaRespuesta> RegistrarTablaReferencia(
        RegistrarTablaReferenciaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryConstruirComandoRegistrarTabla(request, out var comando, out var errorEntrada))
        {
            return new RegistrarTablaReferenciaRespuesta { Exito = false, Error = errorEntrada };
        }

        var resultado = await servicioCatalogosExternos.RegistrarTablaParaServicio(
            comando!,
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new RegistrarTablaReferenciaRespuesta { Exito = false, Error = MapearErrorCatalogos(resultado) };
        }

        return MapearRegistrarTablaRespuesta(request.TipoTabla, resultado.Datos);
    }

    /// <summary>Traduce un código interno al valor externo vigente a la fecha del hecho (<c>SCRUM-36 N-06</c>).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<TraducirCodigoExternoRespuesta> TraducirCodigoExterno(
        TraducirCodigoExternoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryParsearFecha(request.FechaHecho, out var fechaHecho))
        {
            return new TraducirCodigoExternoRespuesta
            {
                Exito = false,
                Error = CrearErrorFuncional("E-REG-FECHA-INVALIDA", "La fecha del hecho debe tener formato AAAA-MM-DD."),
            };
        }

        if (!TryParsearUuidOpcional(
            request.CatalogoId,
            "E-CMP-CATALOGO-INVALIDO",
            "El identificador del catálogo externo no tiene formato UUID.",
            out var catalogoId,
            out var errorCatalogo))
        {
            return new TraducirCodigoExternoRespuesta { Exito = false, Error = errorCatalogo };
        }

        var resultado = await servicioCatalogosExternos.TraducirParaServicio(
            new TraducirCodigoConsulta(
                request.ListaInterna,
                request.ValorInterno,
                fechaHecho,
                NormalizarTextoOpcional(request.CatalogoNumero),
                NormalizarTextoOpcional(request.EnteCodigo),
                catalogoId),
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new TraducirCodigoExternoRespuesta { Exito = false, Error = MapearErrorCatalogos(resultado) };
        }

        return MapearTraduccionRespuesta(resultado.Datos);
    }

    /// <summary>Lista entes reguladores, catálogos externos y tablas de referencia registradas (<c>SCRUM-36</c>).</summary>
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<ListarCatalogosExternosRespuesta> ListarCatalogosExternos(
        ListarCatalogosExternosSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var resultado = await servicioCatalogosExternos.ListarCatalogosParaServicio(
            NormalizarTextoOpcional(request.EnteCodigo),
            request.IncluirValores,
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new ListarCatalogosExternosRespuesta { Exito = false, Error = MapearErrorCatalogos(resultado) };
        }

        return MapearListarCatalogosRespuesta(resultado.Datos);
    }

    private static bool TryConstruirComandoCargarCatalogo(
        CargarCatalogoExternoSolicitud request,
        out CargarCatalogoComando? comando,
        out Error? error)
    {
        comando = null;
        if (!TryParsearUuidEstricto(request.ComandoId?.Valor, out var comandoId))
        {
            error = ErrorComandoId();
            return false;
        }

        if (!TryParsearFecha(request.VigenteDesde, out var vigenteDesde)
            || !TryParsearFechaOpcional(request.FechaVerificacion, out var fechaVerificacion))
        {
            error = CrearErrorFuncional("E-REG-FECHA-INVALIDA", "Las fechas del catálogo deben tener formato AAAA-MM-DD.");
            return false;
        }

        if (!TryParsearValoresCatalogo(request.Valores, out var valores, out error)
            || !TryParsearHomologacionesCatalogo(request.Homologaciones, out var homologaciones, out error))
        {
            return false;
        }

        comando = new CargarCatalogoComando(
            comandoId,
            request.EnteCodigo,
            request.EnteNombre,
            request.Numero,
            request.Nombre,
            request.VersionFuente,
            vigenteDesde,
            valores,
            homologaciones,
            NormalizarTextoOpcional(request.ListaVerificacion),
            NormalizarTextoOpcional(request.ValorVerificacion),
            fechaVerificacion);
        return true;
    }

    private static bool TryParsearValoresCatalogo(
        RepeatedField<ValorCatalogoEntradaContrato> contratos,
        out List<ValorCatalogoEntrada> valores,
        out Error? error)
    {
        valores = new List<ValorCatalogoEntrada>(contratos.Count);
        foreach (var v in contratos)
        {
            if (!TryParsearFecha(v.VigenteDesde, out var vDesde)
                || !TryParsearFechaOpcional(v.VigenteHasta, out var vHasta))
            {
                error = CrearErrorFuncional("E-REG-FECHA-INVALIDA", "Las fechas de los valores de catálogo deben tener formato AAAA-MM-DD.");
                return false;
            }

            valores.Add(new ValorCatalogoEntrada(v.Codigo, v.Descripcion, vDesde, vHasta));
        }

        error = null;
        return true;
    }

    private static bool TryParsearHomologacionesCatalogo(
        RepeatedField<HomologacionCodigoEntradaContrato> contratos,
        out List<HomologacionCodigoEntrada> homologaciones,
        out Error? error)
    {
        homologaciones = new List<HomologacionCodigoEntrada>(contratos.Count);
        foreach (var h in contratos)
        {
            if (!TryParsearFecha(h.VigenteDesde, out var hDesde)
                || !TryParsearFechaOpcional(h.VigenteHasta, out var hHasta))
            {
                error = CrearErrorFuncional("E-REG-FECHA-INVALIDA", "Las fechas de las homologaciones deben tener formato AAAA-MM-DD.");
                return false;
            }

            homologaciones.Add(new HomologacionCodigoEntrada(h.ListaInterna, h.ValorInterno, h.CodigoExterno, hDesde, hHasta));
        }

        error = null;
        return true;
    }

    private static bool TryConstruirComandoRegistrarTabla(
        RegistrarTablaReferenciaSolicitud request,
        out RegistrarTablaComando? comando,
        out Error? error)
    {
        comando = null;
        if (!TryParsearUuidEstricto(request.ComandoId?.Valor, out var comandoId))
        {
            error = ErrorComandoId();
            return false;
        }

        var tipoTabla = request.TipoTabla switch
        {
            TipoTablaReferenciaContrato.TipoTablaReferenciaJerarquiaNormativa => ServicioMantenerCatalogosExternos.TipoTablaJerarquia,
            TipoTablaReferenciaContrato.TipoTablaReferenciaPoliticaRetencion => ServicioMantenerCatalogosExternos.TipoTablaPoliticaRetencion,
            _ => string.Empty,
        };

        var jerarquia = request.Jerarquia is null
            ? null
            : new DatosJerarquiaNormativaSolicitud(request.Jerarquia.Nivel, request.Jerarquia.Nombre, request.Jerarquia.Ejemplo);

        DatosPoliticaRetencionSolicitud? politica = null;
        if (request.PoliticaRetencion is not null)
        {
            if (!TryParsearUuidEstricto(request.PoliticaRetencion.ArticuloId, out var articuloId))
            {
                error = CrearErrorFuncional("E-AUD-POLITICA-ARTICULO", "El identificador del artículo normativo no tiene formato UUID.");
                return false;
            }

            politica = new DatosPoliticaRetencionSolicitud(
                request.PoliticaRetencion.TipoRegistro,
                ConvertirSoporteTexto(request.PoliticaRetencion.Soporte),
                request.PoliticaRetencion.EventoInicio,
                request.PoliticaRetencion.Anios,
                articuloId);
        }

        comando = new RegistrarTablaComando(comandoId, tipoTabla, jerarquia, politica);
        error = null;
        return true;
    }

    private static RegistrarTablaReferenciaRespuesta MapearRegistrarTablaRespuesta(
        TipoTablaReferenciaContrato tipoTabla,
        ResultadoTablaReferenciaDto datos)
    {
        var respuesta = new RegistrarTablaReferenciaRespuesta
        {
            Exito = true,
            TipoTabla = tipoTabla,
        };

        if (datos.Jerarquia is { } jerarquia)
        {
            respuesta.Jerarquia = MapearJerarquiaContrato(jerarquia);
        }

        if (datos.PoliticaRetencion is { } politica)
        {
            respuesta.PoliticaRetencion = MapearPoliticaContrato(politica);
        }

        return respuesta;
    }

    private static TraducirCodigoExternoRespuesta MapearTraduccionRespuesta(ResultadoTraduccionCodigoDto datos) => new()
    {
        Exito = true,
        Encontrado = datos.Encontrado,
        CatalogoId = datos.CatalogoId?.ToString("D") ?? string.Empty,
        CatalogoNumero = datos.CatalogoNumero ?? string.Empty,
        ValorId = datos.ValorId?.ToString("D") ?? string.Empty,
        CodigoExterno = datos.CodigoExterno ?? string.Empty,
        Descripcion = datos.Descripcion ?? string.Empty,
    };

    private static ListarCatalogosExternosRespuesta MapearListarCatalogosRespuesta(ListadoCatalogosExternosDto datos)
    {
        var respuesta = new ListarCatalogosExternosRespuesta { Exito = true };
        respuesta.Entes.AddRange(datos.Entes.Select(e => new EnteReguladorDatosContrato
        {
            EnteId = e.EnteId.ToString("D"),
            Codigo = e.Codigo,
            Nombre = e.Nombre,
        }));
        respuesta.Catalogos.AddRange(datos.Catalogos.Select(MapearCatalogoContrato));
        respuesta.Jerarquias.AddRange(datos.Jerarquias.Select(MapearJerarquiaContrato));
        respuesta.PoliticasRetencion.AddRange(datos.PoliticasRetencion.Select(MapearPoliticaContrato));
        return respuesta;
    }

    private static Error MapearErrorCatalogos<T>(RespuestaServicioCatalogos<T> respuesta) => CrearError(
        respuesta.CodigoError,
        respuesta.MensajeError,
        respuesta.EsErrorTecnico,
        CodigoErrorPorDefecto,
        "No se pudo completar la operación sobre catálogos externos.");

    private static CatalogoExternoDatosContrato MapearCatalogoContrato(CatalogoExternoDto dto)
    {
        var contrato = new CatalogoExternoDatosContrato
        {
            CatalogoId = dto.CatalogoId.ToString("D"),
            EnteId = dto.EnteId.ToString("D"),
            EnteCodigo = dto.EnteCodigo,
            EnteNombre = dto.EnteNombre,
            Numero = dto.Numero,
            Nombre = dto.Nombre,
            VersionFuente = dto.VersionFuente,
            VigenteDesde = FormatearFecha(dto.VigenteDesde),
        };

        contrato.Valores.AddRange(dto.Valores.Select(MapearValorCatalogoContrato));
        contrato.Homologaciones.AddRange(dto.Homologaciones.Select(MapearHomologacionContrato));
        return contrato;
    }

    private static ValorCatalogoDatosContrato MapearValorCatalogoContrato(ValorCatalogoDto v) => new()
    {
        ValorId = v.ValorId.ToString("D"),
        CatalogoId = v.CatalogoId.ToString("D"),
        Codigo = v.Codigo,
        Descripcion = v.Descripcion,
        VigenteDesde = FormatearFecha(v.VigenteDesde),
        VigenteHasta = FormatearFechaOpcional(v.VigenteHasta),
    };

    private static HomologacionCodigoDatosContrato MapearHomologacionContrato(HomologacionCodigoDto h) => new()
    {
        HomologacionId = h.HomologacionId.ToString("D"),
        ListaInterna = h.ListaInterna,
        ValorInterno = h.ValorInterno,
        ValorId = h.ValorId.ToString("D"),
        CodigoExterno = h.CodigoExterno,
        VigenteDesde = FormatearFecha(h.VigenteDesde),
        VigenteHasta = FormatearFechaOpcional(h.VigenteHasta),
    };

    private static JerarquiaNormativaDatosContrato MapearJerarquiaContrato(JerarquiaNormativaDto j) => new()
    {
        Nivel = j.Nivel,
        Nombre = j.Nombre,
        Ejemplo = j.Ejemplo,
    };

    private static PoliticaRetencionDatosContrato MapearPoliticaContrato(PoliticaRetencionDto dto) => new()
    {
        PoliticaRetencionId = dto.PoliticaRetencionId.ToString("D"),
        TipoRegistro = dto.TipoRegistro,
        Soporte = dto.Soporte switch
        {
            "FISICO" => SoportePoliticaRetencionContrato.SoportePoliticaRetencionFisico,
            "DIGITAL" => SoportePoliticaRetencionContrato.SoportePoliticaRetencionDigital,
            _ => SoportePoliticaRetencionContrato.SoportePoliticaRetencionNoEspecificado,
        },
        EventoInicio = dto.EventoInicio,
        Anios = dto.Anios,
        ArticuloId = dto.ArticuloId.ToString("D"),
    };

    private static string ConvertirSoporteTexto(SoportePoliticaRetencionContrato soporte) => soporte switch
    {
        SoportePoliticaRetencionContrato.SoportePoliticaRetencionFisico => "FISICO",
        SoportePoliticaRetencionContrato.SoportePoliticaRetencionDigital => "DIGITAL",
        _ => string.Empty,
    };
}
