using System.Globalization;
using Grpc.Core;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D12;
using SICAFIN.Contratos.D12;
using ErrorContrato = SICAFIN.Contratos.Comun.Error;
using TipoErrorContrato = SICAFIN.Contratos.Comun.TipoError;

namespace SICAFIN.Servicio.Modulos.D12;

/// <summary>Adaptador gRPC de D12 Normas y parámetros (<c>CU-D12.1</c> SCRUM-38 y <c>CU-D12.3</c> SCRUM-65).</summary>
public sealed class NormasYParametrosGrpc(
    ServicioDefinirProductoDeAhorro servicio,
    ServicioConfigurarCanalesDePago? canalesPago = null)
    : ServicioNormasYParametros.ServicioNormasYParametrosBase
{
    public override async Task<ProductoAhorroRespuesta> DefinirProductoAhorro(
        DefinirProductoAhorroSolicitud request,
        ServerCallContext context)
    {
        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.ResolucionId, out var resolucionId) ||
            !Fecha(request.VigenteDesde, out var vigenteDesde) ||
            !TryConvertirEvaluacion(request.EvaluacionRiesgo, out var evaluacion))
        {
            return RespuestaInvalidaProducto();
        }

        var respuesta = await servicio.DefinirProductoAhorroParaServicio(
            new DefinirProductoAhorroComando(
                comandoId,
                request.Codigo,
                request.Nombre,
                request.MontoMinimoAperturaCentavos,
                request.SaldoMinimoCentavos,
                request.Retirable,
                request.CodigoComponente,
                request.HasAportePeriodicoCentavos ? request.AportePeriodicoCentavos : null,
                string.IsNullOrWhiteSpace(request.Periodicidad) ? null : request.Periodicidad,
                request.TasaNominalAnualMillonesimas,
                vigenteDesde,
                resolucionId,
                evaluacion,
                request.ActivarAlDefinir),
            context.CancellationToken).ConfigureAwait(false);

        return ConvertirProducto(respuesta);
    }

    public override async Task<ProductoAhorroRespuesta> ActivarProductoAhorro(
        ActivarProductoAhorroSolicitud request,
        ServerCallContext context)
    {
        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.ProductoId, out var productoId) ||
            !Identificador(request.ResolucionId, out var resolucionId) ||
            !TryConvertirEvaluacion(request.EvaluacionRiesgo, out var evaluacion))
        {
            return RespuestaInvalidaProducto();
        }

        var respuesta = await servicio.ActivarProductoAhorroParaServicio(
            new ActivarProductoAhorroComando(comandoId, productoId, resolucionId, evaluacion),
            context.CancellationToken).ConfigureAwait(false);

        return ConvertirProducto(respuesta);
    }

    public override async Task<ProductoAhorroRespuesta> SuspenderProductoAhorro(
        SuspenderProductoAhorroSolicitud request,
        ServerCallContext context)
    {
        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.ProductoId, out var productoId) ||
            !Identificador(request.ResolucionId, out var resolucionId))
        {
            return RespuestaInvalidaProducto();
        }

        var respuesta = await servicio.SuspenderParaServicio(
            new SuspenderProductoAhorroComando(comandoId, productoId, resolucionId),
            context.CancellationToken).ConfigureAwait(false);

        return ConvertirProducto(respuesta);
    }

    public override async Task<ProductoAhorroRespuesta> RetirarProductoAhorro(
        RetirarProductoAhorroSolicitud request,
        ServerCallContext context)
    {
        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.ProductoId, out var productoId) ||
            !Identificador(request.ResolucionId, out var resolucionId) ||
            !FechaOpcional(request.VigenteHasta, out var vigenteHasta))
        {
            return RespuestaInvalidaProducto();
        }

        var respuesta = await servicio.RetirarProductoParaServicio(
            new RetirarProductoAhorroComando(comandoId, productoId, resolucionId, vigenteHasta),
            context.CancellationToken).ConfigureAwait(false);

        return ConvertirProducto(respuesta);
    }

    public override async Task<TasaAhorroRespuesta> FijarTasaAhorro(
        FijarTasaAhorroSolicitud request,
        ServerCallContext context)
    {
        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.ProductoId, out var productoId) ||
            !Fecha(request.VigenteDesde, out var vigenteDesde) ||
            !Identificador(request.ResolucionId, out var resolucionId))
        {
            return new TasaAhorroRespuesta { Error = ErrorSolicitudInvalida() };
        }

        var respuesta = await servicio.FijarTasaAhorroParaServicio(
            new FijarTasaAhorroComando(comandoId, productoId, request.TasaNominalAnualMillonesimas, vigenteDesde, resolucionId),
            context.CancellationToken).ConfigureAwait(false);

        return respuesta.Exitoso && respuesta.Valor is not null
            ? new TasaAhorroRespuesta { Tasa = MapearTasa(respuesta.Valor) }
            : new TasaAhorroRespuesta { Error = CrearError(respuesta.CodigoError, respuesta.MensajeError, respuesta.EsTecnico) };
    }

    public override async Task<ListadoProductosAhorroRespuesta> ConsultarProductosAhorro(
        ConsultarProductosAhorroSolicitud request,
        ServerCallContext context)
    {
        var respuesta = await servicio.ConsultarProductosAhorroParaServicio(request.SoloActivos, context.CancellationToken)
            .ConfigureAwait(false);

        var salida = new ListadoProductosAhorroRespuesta();
        if (!respuesta.Exitoso || respuesta.Valor is null)
        {
            salida.Error = CrearError(respuesta.CodigoError, respuesta.MensajeError, respuesta.EsTecnico);
            return salida;
        }

        foreach (var producto in respuesta.Valor)
        {
            salida.Productos.Add(MapearProducto(producto));
        }

        return salida;
    }

    /// <summary>Configura o actualiza un canal de pago y su orden de imputación (<c>SCRUM-65</c>).</summary>
    public override async Task<ConfigurarCanalPagoRespuesta> ConfigurarCanalPago(
        ConfigurarCanalPagoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicioCanales = ObtenerServicioCanales();
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        _ = Guid.TryParseExact(request.ProductoId, "D", out var productoId);
        _ = Guid.TryParseExact(request.ResolucionId, "D", out var resolucionId);

        var orden = request.OrdenImputacion
            .Select(p => new PosicionImputacionEntrada(p.Componente, p.Orden))
            .ToArray();

        var respuesta = await servicioCanales.ConfigurarCanal(
            new ConfigurarCanalPagoComando(comandoId, request.CodigoCanal, productoId, orden, resolucionId),
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo)
        {
            return new ConfigurarCanalPagoRespuesta { Error = CrearError(respuesta.Error) };
        }

        var canal = respuesta.Datos!;
        var datos = new CanalPagoDatos
        {
            CanalId = FormatearGuid(canal.CanalId),
            Codigo = canal.Codigo,
            ProductoId = FormatearGuid(canal.ProductoId),
            ResolucionId = FormatearGuid(canal.ResolucionId),
        };
        foreach (var pos in canal.OrdenImputacion)
        {
            datos.OrdenImputacion.Add(MapearPosicionImputacion(pos));
        }

        return new ConfigurarCanalPagoRespuesta
        {
            Exito = true,
            Canal = datos,
        };
    }

    /// <summary>Valida la autorización escrita y el tope de descuento por rol de pagos (<c>SCRUM-65/CA-2</c>).</summary>
    public override async Task<ValidarDescuentoRolPagosRespuesta> ValidarDescuentoRolPagos(
        ValidarDescuentoRolPagosSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicioCanales = ObtenerServicioCanales();
        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        _ = Guid.TryParseExact(request.SocioId, "D", out var socioId);
        var archivoValido = IdentificadorOpcional(request.AutorizacionEscritaArchivoId, out var archivoId);
        var archivoFinal = archivoValido ? archivoId : Guid.Empty;

        var respuesta = await servicioCanales.ValidarDescuentoRolPagos(
            new ValidarDescuentoRolPagosComando(
                comandoId,
                socioId,
                archivoFinal,
                request.RemuneracionInformadaCentavos,
                request.DescuentoSolicitadoCentavos),
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo)
        {
            return new ValidarDescuentoRolPagosRespuesta { Error = CrearError(respuesta.Error) };
        }

        var v = respuesta.Datos!;
        return new ValidarDescuentoRolPagosRespuesta
        {
            Exito = true,
            Validacion = new ValidacionDescuentoRolPagosDatos
            {
                CanalId = FormatearGuid(v.CanalId),
                SocioId = FormatearGuid(v.SocioId),
                AutorizacionEscritaArchivoId = FormatearGuid(v.AutorizacionEscritaArchivoId),
                RemuneracionInformadaCentavos = v.RemuneracionInformadaCentavos,
                DescuentoSolicitadoCentavos = v.DescuentoSolicitadoCentavos,
                DescuentoMaximoPermitidoCentavos = v.DescuentoMaximoPermitidoCentavos,
                PorcentajeMaximoMillonesimas = v.PorcentajeMaximoMillonesimas,
                FechaEvaluacion = FormatearFecha(v.FechaEvaluacion),
            },
        };
    }

    /// <summary>Consulta los canales de pago y su orden de imputación vigente publicados para socios (<c>SCRUM-65</c>).</summary>
    public override async Task<ConsultarCanalesPagoRespuesta> ConsultarCanalesPago(
        ConsultarCanalesPagoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IdentificadorOpcional(request.ProductoId, out var productoId))
        {
            return new ConsultarCanalesPagoRespuesta { Error = ErrorSolicitudInvalida() };
        }

        var servicioCanales = ObtenerServicioCanales();
        var respuesta = await servicioCanales.ConsultarCanalesPago(productoId, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo)
        {
            return new ConsultarCanalesPagoRespuesta { Error = CrearError(respuesta.Error) };
        }

        var salida = new ConsultarCanalesPagoRespuesta { Exito = true };
        foreach (var canal in respuesta.Datos!)
        {
            var item = new CanalPagoPublicacionDatos
            {
                CanalId = FormatearGuid(canal.CanalId),
                Codigo = canal.Codigo,
            };
            foreach (var pos in canal.OrdenImputacion)
            {
                item.OrdenImputacion.Add(MapearPosicionImputacion(pos));
            }

            salida.Canales.Add(item);
        }

        return salida;
    }

    private ServicioConfigurarCanalesDePago ObtenerServicioCanales() =>
        canalesPago ?? throw new InvalidOperationException(
            "El servicio ServicioConfigurarCanalesDePago no está configurado en NormasYParametrosGrpc.");

    private static PosicionImputacionDatos MapearPosicionImputacion(PosicionImputacionDto pos) => new()
    {
        ProductoId = FormatearGuid(pos.ProductoId),
        CanalId = FormatearGuid(pos.CanalId),
        Componente = pos.Componente,
        Orden = pos.Orden,
    };

    private static ErrorContrato CrearError(ErrorAplicacion error) => new()
    {
        Codigo = error.Codigo,
        Mensaje = error.Mensaje,
        Tipo = error.EsTecnico ? TipoErrorContrato.Tecnico : TipoErrorContrato.Funcional,
    };

    private static bool TryConvertirEvaluacion(
        EvaluacionRiesgoProductoDatos? datos,
        out EvaluacionRiesgoEntrada? evaluacion)
    {
        evaluacion = null;
        if (datos is null)
        {
            return true;
        }

        if (!Fecha(datos.Fecha, out var fecha) ||
            !IdentificadorOpcional(datos.ResolucionId, out var resolucionId))
        {
            return false;
        }

        evaluacion = new EvaluacionRiesgoEntrada(
            datos.RiesgosIdentificados,
            datos.NivelRiesgo,
            datos.Controles,
            fecha,
            resolucionId);
        return true;
    }

    private static ProductoAhorroRespuesta ConvertirProducto(RespuestaServicioNormas<ProductoAhorroDto> respuesta) =>
        respuesta.Exitoso && respuesta.Valor is not null
            ? new ProductoAhorroRespuesta { Producto = MapearProducto(respuesta.Valor) }
            : new ProductoAhorroRespuesta { Error = CrearError(respuesta.CodigoError, respuesta.MensajeError, respuesta.EsTecnico) };

    private static ProductoAhorroDatos MapearProducto(ProductoAhorroDto dto)
    {
        var mensaje = new ProductoAhorroDatos
        {
            ProductoId = FormatearGuid(dto.ProductoId),
            Tipo = dto.Tipo,
            Codigo = dto.Codigo,
            Nombre = dto.Nombre,
            Estado = dto.Estado,
            MontoMinimoAperturaCentavos = dto.MontoMinimoAperturaCentavos,
            ResolucionId = dto.ResolucionId is { } r ? FormatearGuid(r) : string.Empty,
            EvaluacionRiesgoId = dto.EvaluacionRiesgoId is { } e ? FormatearGuid(e) : string.Empty,
            VigenteDesde = FormatearFecha(dto.VigenteDesde),
            VigenteHasta = dto.VigenteHasta is { } hasta ? FormatearFecha(hasta) : string.Empty,
        };

        if (dto.EvaluacionRiesgo is { } eval)
        {
            mensaje.EvaluacionRiesgo = new EvaluacionRiesgoProductoResumen
            {
                EvaluacionRiesgoId = FormatearGuid(eval.EvaluacionRiesgoId),
                ProductoId = FormatearGuid(eval.ProductoId),
                RiesgosIdentificados = eval.RiesgosIdentificados,
                NivelRiesgo = eval.NivelRiesgo,
                Controles = eval.Controles,
                Fecha = FormatearFecha(eval.Fecha),
                ResolucionId = eval.ResolucionId is { } evalRes ? FormatearGuid(evalRes) : string.Empty,
            };
        }

        if (dto.Componente is { } comp)
        {
            var compProto = new ComponenteAhorroDatos
            {
                ComponenteId = FormatearGuid(comp.ComponenteId),
                ProductoId = FormatearGuid(comp.ProductoId),
                Codigo = comp.Codigo,
                Activo = comp.Activo,
                Retirable = comp.Retirable,
                Periodicidad = comp.Periodicidad ?? string.Empty,
                ResolucionId = comp.ResolucionId is { } compRes ? FormatearGuid(compRes) : string.Empty,
                SaldoMinimoCentavos = comp.SaldoMinimoCentavos,
            };

            if (comp.AportePeriodicoCentavos is { } aporte)
            {
                compProto.AportePeriodicoCentavos = aporte;
            }

            foreach (var tasa in comp.Tasas)
            {
                compProto.Tasas.Add(MapearTasa(tasa));
            }

            mensaje.Componente = compProto;
        }

        return mensaje;
    }

    private static TasaAhorroDatos MapearTasa(TasaAhorroDto tasa) => new()
    {
        TasaId = FormatearGuid(tasa.TasaId),
        ComponenteId = FormatearGuid(tasa.ComponenteId),
        TasaNominalAnualMillonesimas = tasa.TasaNominalAnualMillonesimas,
        VigenteDesde = FormatearFecha(tasa.VigenteDesde),
        VigenteHasta = tasa.VigenteHasta is { } hasta ? FormatearFecha(hasta) : string.Empty,
        ResolucionId = tasa.ResolucionId is { } res ? FormatearGuid(res) : string.Empty,
    };

    private static ProductoAhorroRespuesta RespuestaInvalidaProducto() =>
        new() { Error = ErrorSolicitudInvalida() };

    private static ErrorContrato ErrorSolicitudInvalida() => new()
    {
        Codigo = "E-AHO-SOLICITUD",
        Mensaje = "Revise los identificadores UUID y las fechas en formato AAAA-MM-DD.",
        Tipo = TipoErrorContrato.Funcional,
    };

    private static ErrorContrato CrearError(string? codigo, string? mensaje, bool esTecnico) => new()
    {
        Codigo = codigo ?? "E-DAT-000",
        Mensaje = mensaje ?? "No fue posible procesar la operación del producto de ahorro.",
        Tipo = esTecnico ? TipoErrorContrato.Tecnico : TipoErrorContrato.Funcional,
    };

    private static bool Identificador(string? texto, out Guid id) =>
        Guid.TryParseExact(texto, "D", out id) && id != Guid.Empty;

    private static bool IdentificadorOpcional(string? texto, out Guid? id)
    {
        id = null;
        if (string.IsNullOrEmpty(texto))
        {
            return true;
        }

        if (!Identificador(texto, out var valor))
        {
            return false;
        }

        id = valor;
        return true;
    }

    private static bool Fecha(string? texto, out DateOnly fecha) =>
        DateOnly.TryParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out fecha);

    private static bool FechaOpcional(string? texto, out DateOnly? fecha)
    {
        fecha = null;
        if (string.IsNullOrEmpty(texto))
        {
            return true;
        }

        if (!Fecha(texto, out var valor))
        {
            return false;
        }

        fecha = valor;
        return true;
    }

    private static string FormatearGuid(Guid valor) => valor.ToString("D", CultureInfo.InvariantCulture);

    private static string FormatearFecha(DateOnly valor) => valor.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
