using System.Globalization;
using Grpc.Core;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Regulacion;
using SICAFIN.Contratos.Regulacion;
using ErrorContrato = SICAFIN.Contratos.Comun.Error;
using TipoErrorContrato = SICAFIN.Contratos.Comun.TipoError;

namespace SICAFIN.Servicio.Modulos.Regulacion;

/// <summary>Adaptador gRPC de normas y parámetros regulatorios.</summary>
public sealed class NormasYParametrosGrpc(
    ServicioDefinirProductoDeAhorro servicio,
    ServicioConfigurarCanalesDePago? canalesPago = null,
    ServicioVersionarParametroNormativo? versionadorParametros = null,
    ServicioDefinirProductoDeCredito? productoCredito = null,
    ServicioMantenerManualDeCredito? manualCredito = null,
    ServicioFijarPoliticasDeRiesgoYCumplimiento? politicasRiesgo = null,
    ServicioRegistrarNormaYObligaciones? registroNormas = null,
    ServicioAtenderAlertasDeCumplimiento? atencionAlertas = null,
    ServicioConsultarReferenciasRegulacion? referencias = null,
    ServicioConsultarTasasAlivioYRequisitos? consultaTasasAlivioYRequisitos = null)
    : ServicioNormasYParametros.ServicioNormasYParametrosBase
{
    public override async Task<ConsultarTasasAlivioYRequisitosRespuesta> ConsultarTasasAlivioYRequisitos(
        ConsultarTasasAlivioYRequisitosSolicitud request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        if (consultaTasasAlivioYRequisitos is null)
        {
            return new ConsultarTasasAlivioYRequisitosRespuesta
            {
                Exito = false,
                Error = new ErrorContrato
                {
                    Codigo = "E-REG-TASAS-SERVICIO",
                    Mensaje = "Consulta de tasas, alivio y requisitos no disponible.",
                    Tipo = TipoErrorContrato.Tecnico,
                },
            };
        }

        var servicioTasas = consultaTasasAlivioYRequisitos;
        var respuesta = await servicioTasas.Consultar(
            request.FechaReferencia,
            request.SoloVigentes,
            request.Limite,
            context.CancellationToken).ConfigureAwait(false);
        if (respuesta.EsFallo)
        {
            return new ConsultarTasasAlivioYRequisitosRespuesta
            {
                Exito = false,
                Error = CrearError(respuesta.Error),
            };
        }

        var datos = respuesta.Datos!;
        var salida = new ConsultarTasasAlivioYRequisitosRespuesta { Exito = true };
        foreach (var tasa in datos.TasasMaximas)
        {
            salida.TasasMaximas.Add(new TasaMaximaConsultaDatos
            {
                TasaMaximaId = FormatearGuid(tasa.TasaMaximaId),
                SegmentoId = FormatearGuid(tasa.SegmentoId),
                CodigoSegmento = tasa.CodigoSegmento,
                NombreSegmento = tasa.NombreSegmento,
                NormaId = FormatearGuid(tasa.NormaId),
                NumeroNorma = tasa.NumeroNorma,
                TituloNorma = tasa.TituloNorma,
                TasaEfectivaMaximaMillonesimas = tasa.TasaEfectivaMaximaMillonesimas,
                VigenteDesde = FormatearFecha(tasa.VigenteDesde),
                VigenteHasta = tasa.VigenteHasta is { } hasta ? FormatearFecha(hasta) : string.Empty,
            });
        }

        foreach (var medida in datos.MedidasAlivio)
        {
            salida.MedidasAlivio.Add(new MedidaAlivioConsultaDatos
            {
                MedidaId = FormatearGuid(medida.MedidaId),
                NormaId = FormatearGuid(medida.NormaId),
                NumeroNorma = medida.NumeroNorma,
                TituloNorma = medida.TituloNorma,
                CodigoReporte = medida.CodigoReporte,
                AplicableDesde = FormatearFecha(medida.AplicableDesde),
                AplicableHasta = medida.AplicableHasta is { } hasta ? FormatearFecha(hasta) : string.Empty,
                ReportarHasta = medida.ReportarHasta is { } reportar ? FormatearFecha(reportar) : string.Empty,
                CantidadTerritorios = medida.CantidadTerritorios,
                TerritoriosResumen = medida.TerritoriosResumen,
            });
        }

        foreach (var requisito in datos.RequisitosCargo)
        {
            salida.RequisitosCargo.Add(new RequisitoCargoConsultaDatos
            {
                RequisitoId = FormatearGuid(requisito.RequisitoId),
                GrupoId = FormatearGuid(requisito.GrupoId),
                CodigoGrupo = requisito.CodigoGrupo,
                Cargo = requisito.Cargo,
                Requisito = requisito.Requisito,
                ArticuloId = FormatearGuid(requisito.ArticuloId),
                NumeroArticulo = requisito.NumeroArticulo,
                NormaId = FormatearGuid(requisito.NormaId),
                NumeroNorma = requisito.NumeroNorma,
                TituloNorma = requisito.TituloNorma,
                VigenteDesde = FormatearFecha(requisito.VigenteDesde),
                VigenteHasta = requisito.VigenteHasta is { } hasta ? FormatearFecha(hasta) : string.Empty,
            });
        }

        return salida;
    }

    public override async Task<ConsultarReferenciasRegulacionRespuesta> ConsultarReferenciasRegulacion(
        ConsultarReferenciasRegulacionSolicitud request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        if (referencias is null)
        {
            return new ConsultarReferenciasRegulacionRespuesta
            {
                Exito = false,
                Error = new ErrorContrato
                {
                    Codigo = "E-REG-REFERENCIAS-SERVICIO",
                    Mensaje = "El servicio de referencias regulatorias no está configurado.",
                    Tipo = TipoErrorContrato.Tecnico,
                },
            };
        }

        var respuesta = await referencias.Consultar(request.Tipo, request.Limite, context.CancellationToken).ConfigureAwait(false);
        if (respuesta.EsFallo)
        {
            return new ConsultarReferenciasRegulacionRespuesta { Exito = false, Error = CrearError(respuesta.Error) };
        }

        var salida = new ConsultarReferenciasRegulacionRespuesta { Exito = true };
        foreach (var dato in respuesta.Datos!)
        {
            salida.Opciones.Add(new ReferenciaRegulacionDatos { Id = dato.Id, Etiqueta = dato.Etiqueta });
        }

        return salida;
    }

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
                request.CodigoModalidad,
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

    public override async Task<ProductoAhorroRespuesta> PublicarCondicionesAhorro(
        PublicarCondicionesAhorroSolicitud request, ServerCallContext context)
    {
        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.ProductoId, out var productoId) ||
            !Identificador(request.VersionEsperadaId, out var versionId) ||
            !Identificador(request.ResolucionId, out var resolucionId))
        {
            return RespuestaInvalidaProducto();
        }

        var comando = new PublicarCondicionesAhorroComando(comandoId, productoId, versionId, resolucionId,
            request.SaldoMinimoCentavos, request.Retirable,
            request.HasAportePeriodicoCentavos ? request.AportePeriodicoCentavos : null,
            string.IsNullOrWhiteSpace(request.Periodicidad) ? null : request.Periodicidad,
            request.TasaNominalAnualMillonesimas);
        return ConvertirProducto(await servicio.PublicarCondicionesParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false));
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

    /// <summary>Define y opcionalmente activa un producto de crédito.</summary>
    public override async Task<ProductoCreditoRespuesta> DefinirProductoCredito(
        DefinirProductoCreditoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.ResolucionId, out var resolucionId) ||
            !IdentificadorOpcional(request.SegmentoId, out var segmentoId) ||
            !Fecha(request.VigenteDesde, out var vigenteDesde) ||
            !TryConvertirEvaluacion(request.EvaluacionRiesgo, out var evaluacion))
        {
            return new ProductoCreditoRespuesta { Error = ErrorSolicitudInvalida() };
        }

        NuevoSegmentoCreditoEntrada? nuevoSegmento = null;
        if (request.NuevoSegmento is { } seg)
        {
            if (!IdentificadorOpcional(seg.NormaId, out var normaId) ||
                !FechaOpcional(seg.VigenteDesde, out var segVigenteDesde))
            {
                return new ProductoCreditoRespuesta { Error = ErrorSolicitudInvalida() };
            }

            nuevoSegmento = new NuevoSegmentoCreditoEntrada(
                seg.Codigo,
                seg.Nombre,
                seg.HasTasaEfectivaMaximaMillonesimas ? seg.TasaEfectivaMaximaMillonesimas : null,
                normaId,
                segVigenteDesde);
        }

        var perfiles = request.PerfilesSujeto
            .Select(static p => new PerfilSujetoCreditoEntrada(
                p.EdadMin,
                p.EdadMax,
                p.Actividades,
                string.IsNullOrWhiteSpace(p.Genero) ? null : p.Genero,
                p.IngresoMinimoCentavos))
            .ToArray();

        var ordenes = new List<OrdenImputacionCanalEntrada>(request.OrdenesImputacion.Count);
        foreach (var ord in request.OrdenesImputacion)
        {
            if (!IdentificadorOpcional(ord.CanalId, out var canalId))
            {
                return new ProductoCreditoRespuesta { Error = ErrorSolicitudInvalida() };
            }

            ordenes.Add(new OrdenImputacionCanalEntrada(
                canalId,
                string.IsNullOrWhiteSpace(ord.CodigoCanal) ? null : ord.CodigoCanal,
                [.. ord.OrdenImputacion.Select(static p => new PosicionImputacionEntrada(p.Componente, p.Orden))]));
        }

        var requisitos = request.RequisitosDocumentales
            .Select(static r => new RequisitoDocumentalProductoEntrada(r.Documento, r.Obligatorio, r.AplicaGarante))
            .ToArray();

        var respuesta = await ObtenerServicioProductoCredito().DefinirProductoCredito(
            new DefinirProductoCreditoComando(
                comandoId,
                request.Codigo,
                request.Nombre,
                segmentoId,
                nuevoSegmento,
                request.Metodo,
                request.TasaNominalAnualMillonesimas,
                request.MontoMinimoCentavos,
                request.MontoMaximoCentavos,
                request.PlazoMaxMeses,
                request.PctEncajeMillonesimas,
                request.GarantesRequeridos,
                vigenteDesde,
                resolucionId,
                evaluacion,
                request.ActivarAlDefinir,
                perfiles,
                ordenes,
                requisitos),
            context.CancellationToken).ConfigureAwait(false);

        return respuesta.Exito
            ? new ProductoCreditoRespuesta { Exito = true, Producto = MapearProductoCredito(respuesta.Datos!) }
            : new ProductoCreditoRespuesta { Error = CrearError(respuesta.Error) };
    }

    /// <summary>Activa o reactiva un producto de crédito.</summary>
    public override async Task<ProductoCreditoRespuesta> ActivarProductoCredito(
        ActivarProductoCreditoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.ProductoId, out var productoId) ||
            !Identificador(request.ResolucionId, out var resolucionId) ||
            !TryConvertirEvaluacion(request.EvaluacionRiesgo, out var evaluacion))
        {
            return new ProductoCreditoRespuesta { Error = ErrorSolicitudInvalida() };
        }

        var respuesta = await ObtenerServicioProductoCredito().ActivarProductoCredito(
            new ActivarProductoCreditoComando(comandoId, productoId, resolucionId, evaluacion),
            context.CancellationToken).ConfigureAwait(false);

        return respuesta.Exito
            ? new ProductoCreditoRespuesta { Exito = true, Producto = MapearProductoCredito(respuesta.Datos!) }
            : new ProductoCreditoRespuesta { Error = CrearError(respuesta.Error) };
    }

    /// <summary>Suspende un producto de crédito activo.</summary>
    public override async Task<ProductoCreditoRespuesta> SuspenderProductoCredito(
        SuspenderProductoCreditoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.ProductoId, out var productoId) ||
            !Identificador(request.ResolucionId, out var resolucionId))
        {
            return new ProductoCreditoRespuesta { Error = ErrorSolicitudInvalida() };
        }

        var respuesta = await ObtenerServicioProductoCredito().SuspenderProductoCredito(
            new SuspenderProductoCreditoComando(comandoId, productoId, resolucionId),
            context.CancellationToken).ConfigureAwait(false);

        return respuesta.Exito
            ? new ProductoCreditoRespuesta { Exito = true, Producto = MapearProductoCredito(respuesta.Datos!) }
            : new ProductoCreditoRespuesta { Error = CrearError(respuesta.Error) };
    }

    /// <summary>Retira definitivamente un producto de crédito.</summary>
    public override async Task<ProductoCreditoRespuesta> RetirarProductoCredito(
        RetirarProductoCreditoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.ProductoId, out var productoId) ||
            !Identificador(request.ResolucionId, out var resolucionId) ||
            !FechaOpcional(request.VigenteHasta, out var vigenteHasta))
        {
            return new ProductoCreditoRespuesta { Error = ErrorSolicitudInvalida() };
        }

        var respuesta = await ObtenerServicioProductoCredito().RetirarProductoCredito(
            new RetirarProductoCreditoComando(comandoId, productoId, resolucionId, vigenteHasta),
            context.CancellationToken).ConfigureAwait(false);

        return respuesta.Exito
            ? new ProductoCreditoRespuesta { Exito = true, Producto = MapearProductoCredito(respuesta.Datos!) }
            : new ProductoCreditoRespuesta { Error = CrearError(respuesta.Error) };
    }

    /// <summary>Consulta los productos de crédito registrados.</summary>
    public override async Task<ListadoProductosCreditoRespuesta> ConsultarProductosCredito(
        ConsultarProductosCreditoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var respuesta = await ObtenerServicioProductoCredito().ConsultarProductosCredito(
            request.SoloActivos,
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo)
        {
            return new ListadoProductosCreditoRespuesta { Error = CrearError(respuesta.Error) };
        }

        var salida = new ListadoProductosCreditoRespuesta { Exito = true };
        foreach (var producto in respuesta.Datos!)
        {
            salida.Productos.Add(MapearProductoCredito(producto));
        }

        return salida;
    }

    /// <summary>Configura o actualiza un canal de pago y su orden de imputación.</summary>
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

    /// <summary>Valida la autorización escrita y el tope de descuento por rol de pagos.</summary>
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

    /// <summary>Consulta los canales de pago y su orden de imputación vigente publicados para socios.</summary>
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

    /// <summary>Versiona un parámetro normativo validando fundamento vigente y jerarquía.</summary>
    public override async Task<ParametroNormativoRespuesta> VersionarParametroNormativo(
        VersionarParametroNormativoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IdentificadorOpcional(request.ParametroSuperiorId, out var parametroSuperiorId) ||
            !Fecha(request.VigenteDesde, out var vigenteDesde))
        {
            return new ParametroNormativoRespuesta { Error = ErrorSolicitudInvalida() };
        }

        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        _ = Guid.TryParseExact(request.ArticuloId, "D", out var articuloId);

        var respuesta = await ObtenerVersionador().VersionarParametro(
            new VersionarParametroNormativoComando(
                comandoId,
                request.Codigo,
                request.Valor,
                string.IsNullOrWhiteSpace(request.Unidad) ? null : request.Unidad,
                vigenteDesde,
                articuloId,
                parametroSuperiorId,
                string.IsNullOrWhiteSpace(request.SentidoValidacion) ? null : request.SentidoValidacion),
            context.CancellationToken).ConfigureAwait(false);

        return respuesta.Exito
            ? new ParametroNormativoRespuesta { Exito = true, Parametro = MapearParametro(respuesta.Datos!) }
            : new ParametroNormativoRespuesta { Error = CrearError(respuesta.Error) };
    }

    /// <summary>Fija una nueva tasa efectiva máxima para un segmento de crédito.</summary>
    public override async Task<TasaMaximaRespuesta> FijarTasaMaximaSegmento(
        FijarTasaMaximaSegmentoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IdentificadorOpcional(request.ArticuloId, out var articuloId) ||
            !Fecha(request.VigenteDesde, out var vigenteDesde))
        {
            return new TasaMaximaRespuesta { Error = ErrorSolicitudInvalida() };
        }

        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        _ = Guid.TryParseExact(request.SegmentoId, "D", out var segmentoId);
        _ = Guid.TryParseExact(request.NormaId, "D", out var normaId);

        var respuesta = await ObtenerVersionador().FijarTasaMaxima(
            new FijarTasaMaximaSegmentoComando(
                comandoId,
                segmentoId,
                request.TasaEfectivaMaximaMillonesimas,
                vigenteDesde,
                normaId,
                articuloId),
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo)
        {
            return new TasaMaximaRespuesta { Error = CrearError(respuesta.Error) };
        }

        var d = respuesta.Datos!;
        return new TasaMaximaRespuesta
        {
            Exito = true,
            TasaMaxima = new TasaMaximaSegmentoDatos
            {
                TasaMaximaId = FormatearGuid(d.TasaMaximaId),
                SegmentoId = FormatearGuid(d.SegmentoId),
                CodigoSegmento = d.CodigoSegmento,
                NormaId = FormatearGuid(d.NormaId),
                TasaEfectivaMaximaMillonesimas = d.TasaEfectivaMaximaMillonesimas,
                VigenteDesde = FormatearFecha(d.VigenteDesde),
                VigenteHasta = d.VigenteHasta is { } h ? FormatearFecha(h) : string.Empty,
                RegistradoEnUtc = FormatearUtc(d.RegistradoEnUtc),
                TasaAnteriorCerradaId = d.TasaAnteriorCerradaId is { } ant ? FormatearGuid(ant) : string.Empty,
            },
        };
    }

    /// <summary>Registra una medida de alivio financiero con cobertura territorial.</summary>
    public override async Task<MedidaAlivioRespuesta> RegistrarMedidaAlivio(
        RegistrarMedidaAlivioSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Fecha(request.AplicableDesde, out var aplicableDesde) ||
            !FechaOpcional(request.AplicableHasta, out var aplicableHasta) ||
            !FechaOpcional(request.ReportarHasta, out var reportarHasta))
        {
            return new MedidaAlivioRespuesta { Error = ErrorSolicitudInvalida() };
        }

        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        _ = Guid.TryParseExact(request.NormaId, "D", out var normaId);

        var territorios = request.Territorios
            .Select(static t => new TerritorioAlivioEntrada(
                t.ProvinciaId,
                string.IsNullOrWhiteSpace(t.CantonId) ? null : t.CantonId,
                string.IsNullOrWhiteSpace(t.ParroquiaId) ? null : t.ParroquiaId))
            .ToArray();

        var respuesta = await ObtenerVersionador().RegistrarMedidaAlivio(
            new RegistrarMedidaAlivioComando(
                comandoId,
                normaId,
                request.CodigoReporte,
                aplicableDesde,
                aplicableHasta,
                reportarHasta,
                territorios),
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo)
        {
            return new MedidaAlivioRespuesta { Error = CrearError(respuesta.Error) };
        }

        var d = respuesta.Datos!;
        var medida = new MedidaAlivioDatos
        {
            MedidaId = FormatearGuid(d.MedidaId),
            NormaId = FormatearGuid(d.NormaId),
            CodigoReporte = d.CodigoReporte,
            AplicableDesde = FormatearFecha(d.AplicableDesde),
            AplicableHasta = d.AplicableHasta is { } ah ? FormatearFecha(ah) : string.Empty,
            ReportarHasta = d.ReportarHasta is { } rh ? FormatearFecha(rh) : string.Empty,
        };
        foreach (var t in d.Territorios)
        {
            medida.Territorios.Add(new TerritorioAlivioDatos
            {
                ProvinciaId = t.ProvinciaId,
                CantonId = t.CantonId ?? string.Empty,
                ParroquiaId = t.ParroquiaId ?? string.Empty,
            });
        }

        return new MedidaAlivioRespuesta { Exito = true, Medida = medida };
    }

    /// <summary>Versiona un requisito normativo de cargo por grupo.</summary>
    public override async Task<RequisitoCargoRespuesta> VersionarRequisitoCargo(
        VersionarRequisitoCargoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Fecha(request.VigenteDesde, out var vigenteDesde))
        {
            return new RequisitoCargoRespuesta { Error = ErrorSolicitudInvalida() };
        }

        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        _ = Guid.TryParseExact(request.GrupoId, "D", out var grupoId);
        _ = Guid.TryParseExact(request.ArticuloId, "D", out var articuloId);

        var respuesta = await ObtenerVersionador().VersionarRequisitoCargo(
            new VersionarRequisitoCargoComando(
                comandoId,
                grupoId,
                request.Cargo,
                request.Requisito,
                vigenteDesde,
                articuloId),
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo)
        {
            return new RequisitoCargoRespuesta { Error = CrearError(respuesta.Error) };
        }

        var d = respuesta.Datos!;
        return new RequisitoCargoRespuesta
        {
            Exito = true,
            Requisito = new VersionRequisitoCargoDatos
            {
                RequisitoId = FormatearGuid(d.RequisitoId),
                GrupoId = FormatearGuid(d.GrupoId),
                Cargo = d.Cargo,
                Requisito = d.Requisito,
                ArticuloId = FormatearGuid(d.ArticuloId),
                VigenteDesde = FormatearFecha(d.VigenteDesde),
                VigenteHasta = d.VigenteHasta is { } h ? FormatearFecha(h) : string.Empty,
                RegistradoEnUtc = FormatearUtc(d.RegistradoEnUtc),
                RequisitoAnteriorCerradoId = d.RequisitoAnteriorCerradoId is { } ant ? FormatearGuid(ant) : string.Empty,
            },
        };
    }

    /// <summary>Registra un feriado nacional o local en el calendario de la caja.</summary>
    public override async Task<FeriadoRespuesta> RegistrarFeriado(
        RegistrarFeriadoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Fecha(request.Fecha, out var fecha) ||
            !Fecha(request.VigenteDesde, out var vigenteDesde) ||
            !FechaOpcional(request.VigenteHasta, out var vigenteHasta) ||
            !IdentificadorOpcional(request.NormaId, out var normaId))
        {
            return new FeriadoRespuesta { Error = ErrorSolicitudInvalida() };
        }

        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);

        var respuesta = await ObtenerVersionador().RegistrarFeriado(
            new RegistrarFeriadoComando(
                comandoId,
                fecha,
                request.Nombre,
                request.Ambito,
                vigenteDesde,
                vigenteHasta,
                normaId),
            context.CancellationToken).ConfigureAwait(false);

        return respuesta.Exito
            ? new FeriadoRespuesta { Exito = true, Feriado = MapearFeriado(respuesta.Datos!) }
            : new FeriadoRespuesta { Error = CrearError(respuesta.Error) };
    }

    /// <summary>Corrige un feriado cerrando la versión anterior sin borrarla.</summary>
    public override async Task<FeriadoRespuesta> CorregirFeriado(
        CorregirFeriadoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Fecha(request.NuevaFecha, out var nuevaFecha) ||
            !Fecha(request.NuevoVigenteDesde, out var nuevoVigenteDesde) ||
            !FechaOpcional(request.NuevoVigenteHasta, out var nuevoVigenteHasta) ||
            !FechaOpcional(request.FechaCierreAnterior, out var fechaCierreAnterior) ||
            !IdentificadorOpcional(request.NuevaNormaId, out var nuevaNormaId))
        {
            return new FeriadoRespuesta { Error = ErrorSolicitudInvalida() };
        }

        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        _ = Guid.TryParseExact(request.FeriadoAnteriorId, "D", out var feriadoAnteriorId);

        var respuesta = await ObtenerVersionador().CorregirFeriado(
            new CorregirFeriadoComando(
                comandoId,
                feriadoAnteriorId,
                nuevaFecha,
                request.NuevoNombre,
                request.NuevoAmbito,
                nuevoVigenteDesde,
                nuevoVigenteHasta,
                nuevaNormaId,
                fechaCierreAnterior),
            context.CancellationToken).ConfigureAwait(false);

        return respuesta.Exito
            ? new FeriadoRespuesta { Exito = true, Feriado = MapearFeriado(respuesta.Datos!) }
            : new FeriadoRespuesta { Error = CrearError(respuesta.Error) };
    }

    /// <summary>Da de baja un feriado fijando <c>vigente_hasta</c> sin eliminarlo.</summary>
    public override async Task<FeriadoRespuesta> DarDeBajaFeriado(
        DarDeBajaFeriadoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Fecha(request.VigenteHasta, out var vigenteHasta))
        {
            return new FeriadoRespuesta { Error = ErrorSolicitudInvalida() };
        }

        _ = Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId);
        _ = Guid.TryParseExact(request.FeriadoId, "D", out var feriadoId);

        var respuesta = await ObtenerVersionador().DarDeBajaFeriado(
            new DarDeBajaFeriadoComando(comandoId, feriadoId, vigenteHasta),
            context.CancellationToken).ConfigureAwait(false);

        return respuesta.Exito
            ? new FeriadoRespuesta { Exito = true, Feriado = MapearFeriado(respuesta.Datos!) }
            : new FeriadoRespuesta { Error = CrearError(respuesta.Error) };
    }

    /// <summary>Consulta parámetros normativos vigentes o históricos.</summary>
    public override async Task<ConsultarParametrosNormativosRespuesta> ConsultarParametrosNormativos(
        ConsultarParametrosNormativosSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!FechaOpcional(request.FechaConsulta, out var fechaConsulta))
        {
            return new ConsultarParametrosNormativosRespuesta { Error = ErrorSolicitudInvalida() };
        }

        var respuesta = await ObtenerVersionador().ConsultarParametrosNormativos(
            string.IsNullOrWhiteSpace(request.Codigo) ? null : request.Codigo,
            request.SoloVigentes,
            fechaConsulta,
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo)
        {
            return new ConsultarParametrosNormativosRespuesta { Error = CrearError(respuesta.Error) };
        }

        var salida = new ConsultarParametrosNormativosRespuesta { Exito = true };
        foreach (var item in respuesta.Datos!)
        {
            salida.Parametros.Add(MapearParametro(item));
        }

        return salida;
    }

    /// <summary>Consulta el calendario de feriados y el aviso preventivo de diciembre.</summary>
    public override async Task<ConsultarCalendarioFeriadosRespuesta> ConsultarCalendarioFeriados(
        ConsultarCalendarioFeriadosSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!FechaOpcional(request.FechaReferencia, out var fechaReferencia))
        {
            return new ConsultarCalendarioFeriadosRespuesta { Error = ErrorSolicitudInvalida() };
        }

        var respuesta = await ObtenerVersionador().ConsultarCalendarioFeriados(
            request.HasAnio ? request.Anio : null,
            request.SoloVigentes,
            fechaReferencia,
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo)
        {
            return new ConsultarCalendarioFeriadosRespuesta { Error = CrearError(respuesta.Error) };
        }

        var cal = respuesta.Datos!;
        var salida = new ConsultarCalendarioFeriadosRespuesta
        {
            Exito = true,
            FechaReferencia = FormatearFecha(cal.FechaReferencia),
            RequiereAvisoAnioSiguiente = cal.RequiereAvisoAnioSiguiente,
            MensajeAvisoAnioSiguiente = cal.MensajeAvisoAnioSiguiente ?? string.Empty,
        };
        foreach (var feriado in cal.Feriados)
        {
            salida.Feriados.Add(MapearFeriado(feriado));
        }

        return salida;
    }

    /// <summary>Registra una nueva versión del manual de crédito.</summary>
    public override async Task<VersionManualCreditoRespuesta> VersionarManualCredito(
        VersionarManualCreditoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.ResolucionAprobacionId, out var resolucionId) ||
            !Fecha(request.VigenteDesde, out var vigenteDesde) ||
            !FechaOpcional(request.FechaUltimaRevision, out var fechaUltimaRevision) ||
            !FechaOpcional(request.FechaEnvioSeps, out var fechaEnvioSeps) ||
            !IdentificadorOpcional(request.ArchivoId, out var archivoId))
        {
            return new VersionManualCreditoRespuesta { Error = ErrorSolicitudInvalida() };
        }

        var niveles = new List<NivelAprobacionEntrada>(request.NivelesAprobacion.Count);
        foreach (var n in request.NivelesAprobacion)
        {
            if (!Identificador(n.OrganoId, out var organoId))
            {
                return new VersionManualCreditoRespuesta { Error = ErrorSolicitudInvalida() };
            }

            niveles.Add(new NivelAprobacionEntrada(
                n.MontoDesdeCentavos,
                n.HasMontoHastaCentavos ? n.MontoHastaCentavos : null,
                n.RiesgoMax,
                organoId,
                n.FirmasRequeridas));
        }

        var requisitos = new List<RequisitoDocumentalManualEntrada>(request.RequisitosDocumentales.Count);
        foreach (var r in request.RequisitosDocumentales)
        {
            if (!Identificador(r.ProductoId, out var productoId))
            {
                return new VersionManualCreditoRespuesta { Error = ErrorSolicitudInvalida() };
            }

            requisitos.Add(new RequisitoDocumentalManualEntrada(
                productoId,
                r.Documento,
                r.Obligatorio,
                r.AplicaGarante));
        }

        ArchivoManualEntrada? nuevoArchivo = request.NuevoArchivo is { } arch
            ? new ArchivoManualEntrada(
                arch.Nombre,
                arch.Clasificacion,
                arch.Contenido.ToByteArray(),
                string.IsNullOrWhiteSpace(arch.HuellaSha256Esperada) ? null : arch.HuellaSha256Esperada)
            : null;

        var respuesta = await ObtenerServicioManualCredito().VersionarManual(
            new VersionarManualCreditoComando(
                comandoId,
                resolucionId,
                vigenteDesde,
                niveles,
                fechaUltimaRevision,
                fechaEnvioSeps,
                archivoId,
                nuevoArchivo,
                requisitos),
            context.CancellationToken).ConfigureAwait(false);

        return respuesta.Exito
            ? new VersionManualCreditoRespuesta { Exito = true, VersionManual = MapearVersionManual(respuesta.Datos!) }
            : new VersionManualCreditoRespuesta { Error = CrearError(respuesta.Error) };
    }

    /// <summary>Consulta el manual de crédito vigente y su historial de versiones.</summary>
    public override async Task<ConsultarManualCreditoRespuesta> ConsultarManualCredito(
        ConsultarManualCreditoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!FechaOpcional(request.FechaReferencia, out var fechaReferencia))
        {
            return new ConsultarManualCreditoRespuesta { Error = ErrorSolicitudInvalida() };
        }

        var respuesta = await ObtenerServicioManualCredito().ConsultarManualCredito(
            fechaReferencia,
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo)
        {
            return new ConsultarManualCreditoRespuesta { Error = CrearError(respuesta.Error) };
        }

        if (respuesta.Datos is not { } manual)
        {
            return new ConsultarManualCreditoRespuesta { Exito = true };
        }

        var datos = new ManualCreditoDatos
        {
            ManualId = FormatearGuid(manual.ManualId),
            Tipo = manual.Tipo,
        };
        if (manual.VersionVigente is { } vigente)
        {
            datos.VersionVigente = MapearVersionManual(vigente);
        }

        foreach (var version in manual.HistorialVersiones)
        {
            datos.HistorialVersiones.Add(MapearVersionManual(version));
        }

        return new ConsultarManualCreditoRespuesta { Exito = true, Manual = datos };
    }

    private ServicioMantenerManualDeCredito ObtenerServicioManualCredito() =>
        manualCredito ?? throw new InvalidOperationException(
            "El servicio ServicioMantenerManualDeCredito no está configurado en NormasYParametrosGrpc.");

    /// <summary>Fija una banda de calificación, política de provisión o regla de cumplimiento.</summary>
    public override async Task<FijarPoliticaRiesgoCumplimientoRespuesta> FijarPoliticaRiesgoCumplimiento(
        FijarPoliticaRiesgoCumplimientoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.ResolucionId, out var resolucionId))
        {
            return new FijarPoliticaRiesgoCumplimientoRespuesta { Error = ErrorSolicitudInvalida() };
        }

        var cerrarAnterior = !request.HasCerrarVersionAnterior || request.CerrarVersionAnterior;

        MatrizCalificacionEntrada? bandaEntrada = null;
        if (request.BandaCalificacion is { } b)
        {
            if (!Identificador(b.ArticuloId, out var articuloId) ||
                !IdentificadorOpcional(b.SegmentoId, out var segmentoId) ||
                !Fecha(b.VigenteDesde, out var vigenteDesde) ||
                !FechaOpcional(b.VigenteHasta, out var vigenteHasta))
            {
                return new FijarPoliticaRiesgoCumplimientoRespuesta { Error = ErrorSolicitudInvalida() };
            }

            bandaEntrada = new MatrizCalificacionEntrada(
                articuloId,
                b.TipoActivo,
                segmentoId,
                b.Categoria,
                b.Metodo,
                b.HasDiasDesde ? b.DiasDesde : null,
                b.HasDiasHasta ? b.DiasHasta : null,
                b.PctMinimo,
                b.PctMaximo,
                vigenteDesde,
                vigenteHasta,
                cerrarAnterior);
        }

        PoliticaProvisionEntrada? politicaEntrada = null;
        if (request.PoliticaProvision is { } p)
        {
            if (!Identificador(p.MatrizCalificacionId, out var matrizId) ||
                !Fecha(p.VigenteDesde, out var vigenteDesde) ||
                !FechaOpcional(p.VigenteHasta, out var vigenteHasta))
            {
                return new FijarPoliticaRiesgoCumplimientoRespuesta { Error = ErrorSolicitudInvalida() };
            }

            politicaEntrada = new PoliticaProvisionEntrada(
                matrizId,
                p.PctProvision,
                vigenteDesde,
                vigenteHasta,
                cerrarAnterior);
        }

        ReglaCumplimientoEntrada? reglaEntrada = null;
        if (request.ReglaCumplimiento is { } r)
        {
            if (!Identificador(r.ArticuloId, out var articuloId) ||
                !Identificador(r.ParametroId, out var parametroId) ||
                !IdentificadorOpcional(r.GrupoId, out var grupoId))
            {
                return new FijarPoliticaRiesgoCumplimientoRespuesta { Error = ErrorSolicitudInvalida() };
            }

            reglaEntrada = new ReglaCumplimientoEntrada(
                articuloId,
                parametroId,
                grupoId,
                r.Codigo,
                r.Descripcion,
                r.TipoControl,
                r.Momento,
                r.Expresion,
                r.Severidad);
        }

        var respuesta = await ObtenerServicioPoliticasRiesgo().FijarPolitica(
            new FijarPoliticaRiesgoCumplimientoComando(
                comandoId,
                resolucionId,
                bandaEntrada,
                politicaEntrada,
                reglaEntrada),
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo)
        {
            return new FijarPoliticaRiesgoCumplimientoRespuesta { Error = CrearError(respuesta.Error) };
        }

        var d = respuesta.Datos!;
        var datos = new PoliticaRiesgoCumplimientoDatos
        {
            TipoElemento = d.TipoElemento,
            ResolucionId = FormatearGuid(d.ResolucionId),
        };
        if (d.BandaCalificacion is { } bandaDto)
        {
            datos.BandaCalificacion = MapearMatrizCalificacion(bandaDto);
        }

        if (d.PoliticaProvision is { } politicaDto)
        {
            datos.PoliticaProvision = MapearPoliticaProvision(politicaDto);
        }

        if (d.ReglaCumplimiento is { } reglaDto)
        {
            datos.ReglaCumplimiento = MapearReglaCumplimiento(reglaDto);
        }

        return new FijarPoliticaRiesgoCumplimientoRespuesta { Exito = true, Politica = datos };
    }

    /// <summary>Consulta bandas de calificación, políticas de provisión y reglas de cumplimiento.</summary>
    public override async Task<ConsultarPoliticasRiesgoCumplimientoRespuesta> ConsultarPoliticasRiesgoCumplimiento(
        ConsultarPoliticasRiesgoCumplimientoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IdentificadorOpcional(request.SegmentoId, out var segmentoId) ||
            !IdentificadorOpcional(request.MatrizCalificacionId, out var matrizId) ||
            !IdentificadorOpcional(request.GrupoId, out var grupoId) ||
            !FechaOpcional(request.FechaReferencia, out var fechaReferencia))
        {
            return new ConsultarPoliticasRiesgoCumplimientoRespuesta { Error = ErrorSolicitudInvalida() };
        }

        var respuesta = await ObtenerServicioPoliticasRiesgo().ConsultarPoliticas(
            new ConsultarPoliticasRiesgoCumplimientoConsulta(
                string.IsNullOrWhiteSpace(request.TipoActivo) ? null : request.TipoActivo,
                segmentoId,
                matrizId,
                grupoId,
                request.SoloVigentes,
                fechaReferencia),
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo)
        {
            return new ConsultarPoliticasRiesgoCumplimientoRespuesta { Error = CrearError(respuesta.Error) };
        }

        var datos = respuesta.Datos!;
        var salida = new ConsultarPoliticasRiesgoCumplimientoRespuesta
        {
            Exito = true,
            FechaReferencia = FormatearFecha(datos.FechaReferencia),
        };
        foreach (var banda in datos.BandasCalificacion)
        {
            salida.BandasCalificacion.Add(MapearMatrizCalificacion(banda));
        }

        foreach (var politica in datos.PoliticasProvision)
        {
            salida.PoliticasProvision.Add(MapearPoliticaProvision(politica));
        }

        foreach (var regla in datos.ReglasCumplimiento)
        {
            salida.ReglasCumplimiento.Add(MapearReglaCumplimiento(regla));
        }

        return salida;
    }

    private ServicioFijarPoliticasDeRiesgoYCumplimiento ObtenerServicioPoliticasRiesgo() =>
        politicasRiesgo ?? throw new InvalidOperationException(
            "El servicio ServicioFijarPoliticasDeRiesgoYCumplimiento no está configurado en NormasYParametrosGrpc.");

    private static MatrizCalificacionDatos MapearMatrizCalificacion(MatrizCalificacionDto dto)
    {
        var datos = new MatrizCalificacionDatos
        {
            MatrizCalificacionId = FormatearGuid(dto.MatrizCalificacionId),
            ArticuloId = FormatearGuid(dto.ArticuloId),
            TipoActivo = dto.TipoActivo,
            SegmentoId = dto.SegmentoId is { } s ? FormatearGuid(s) : string.Empty,
            Categoria = dto.Categoria,
            Metodo = dto.Metodo,
            PctMinimo = dto.PctMinimo,
            PctMaximo = dto.PctMaximo,
            VigenteDesde = FormatearFecha(dto.VigenteDesde),
            VigenteHasta = dto.VigenteHasta is { } h ? FormatearFecha(h) : string.Empty,
            RegistradoEnUtc = FormatearUtc(dto.RegistradoEnUtc),
            VersionAnteriorCerradaId = dto.VersionAnteriorCerradaId is { } ant ? FormatearGuid(ant) : string.Empty,
        };
        if (dto.DiasDesde is { } dd)
        {
            datos.DiasDesde = dd;
        }

        if (dto.DiasHasta is { } dh)
        {
            datos.DiasHasta = dh;
        }

        return datos;
    }

    private static PoliticaProvisionDatos MapearPoliticaProvision(PoliticaProvisionDto dto) => new()
    {
        PoliticaProvisionId = FormatearGuid(dto.PoliticaProvisionId),
        MatrizCalificacionId = FormatearGuid(dto.MatrizCalificacionId),
        PctProvision = dto.PctProvision,
        ResolucionId = dto.ResolucionId is { } r ? FormatearGuid(r) : string.Empty,
        VigenteDesde = FormatearFecha(dto.VigenteDesde),
        VigenteHasta = dto.VigenteHasta is { } h ? FormatearFecha(h) : string.Empty,
        RegistradoEnUtc = FormatearUtc(dto.RegistradoEnUtc),
        VersionAnteriorCerradaId = dto.VersionAnteriorCerradaId is { } ant ? FormatearGuid(ant) : string.Empty,
    };

    private static ReglaCumplimientoDatos MapearReglaCumplimiento(ReglaCumplimientoDto dto) => new()
    {
        ReglaId = FormatearGuid(dto.ReglaId),
        ArticuloId = FormatearGuid(dto.ArticuloId),
        ParametroId = FormatearGuid(dto.ParametroId),
        GrupoId = dto.GrupoId is { } g ? FormatearGuid(g) : string.Empty,
        Codigo = dto.Codigo,
        Descripcion = dto.Descripcion,
        TipoControl = dto.TipoControl,
        Momento = dto.Momento,
        Expresion = dto.Expresion,
        Severidad = dto.Severidad,
    };

    private static VersionManualCreditoDatos MapearVersionManual(VersionManualCreditoDto dto)
    {
        var datos = new VersionManualCreditoDatos
        {
            VersionManualId = FormatearGuid(dto.VersionManualId),
            ManualId = FormatearGuid(dto.ManualId),
            Version = dto.Version,
            ResolucionAprobacionId = FormatearGuid(dto.ResolucionAprobacionId),
            VigenteDesde = FormatearFecha(dto.VigenteDesde),
            FechaUltimaRevision = dto.FechaUltimaRevision is { } rev ? FormatearFecha(rev) : string.Empty,
            FechaEnvioSeps = dto.FechaEnvioSeps is { } env ? FormatearFecha(env) : string.Empty,
            ArchivoId = dto.ArchivoId is { } arch ? FormatearGuid(arch) : string.Empty,
            HuellaArchivoSha256 = dto.HuellaArchivoSha256 ?? string.Empty,
        };

        foreach (var nivel in dto.NivelesAprobacion)
        {
            var nivelMsg = new NivelAprobacionDatos
            {
                NivelId = FormatearGuid(nivel.NivelId),
                VersionManualId = FormatearGuid(nivel.VersionManualId),
                MontoDesdeCentavos = nivel.MontoDesdeCentavos,
                RiesgoMax = nivel.RiesgoMax,
                OrganoId = FormatearGuid(nivel.OrganoId),
                FirmasRequeridas = nivel.FirmasRequeridas,
                RegistradoEnUtc = FormatearUtc(nivel.RegistradoEnUtc),
            };
            if (nivel.MontoHastaCentavos is { } hasta)
            {
                nivelMsg.MontoHastaCentavos = hasta;
            }

            datos.NivelesAprobacion.Add(nivelMsg);
        }

        foreach (var req in dto.RequisitosDocumentales)
        {
            datos.RequisitosDocumentales.Add(new RequisitoDocumentalManualDatos
            {
                RequisitoDocumentalId = FormatearGuid(req.RequisitoDocumentalId),
                ProductoId = FormatearGuid(req.ProductoId),
                Documento = req.Documento,
                Obligatorio = req.Obligatorio,
                AplicaGarante = req.AplicaGarante,
            });
        }

        return datos;
    }

    private ServicioDefinirProductoDeCredito ObtenerServicioProductoCredito() =>
        productoCredito ?? throw new InvalidOperationException(
            "El servicio ServicioDefinirProductoDeCredito no está configurado en NormasYParametrosGrpc.");

    private static ProductoCreditoDatos MapearProductoCredito(ProductoCreditoDto dto)
    {
        var mensaje = new ProductoCreditoDatos
        {
            ProductoId = FormatearGuid(dto.ProductoId),
            Codigo = dto.Codigo,
            Nombre = dto.Nombre,
            Estado = dto.Estado,
            SegmentoId = FormatearGuid(dto.SegmentoId),
            CodigoSegmento = dto.CodigoSegmento,
            NombreSegmento = dto.NombreSegmento,
            Metodo = dto.Metodo,
            TasaNominalAnualMillonesimas = dto.TasaNominalAnualMillonesimas,
            TasaEfectivaMaximaVigenteMillonesimas = dto.TasaEfectivaMaximaVigenteMillonesimas,
            MontoMinimoCentavos = dto.MontoMinimoCentavos,
            MontoMaximoCentavos = dto.MontoMaximoCentavos,
            PlazoMaxMeses = dto.PlazoMaxMeses,
            PctEncajeMillonesimas = dto.PctEncajeMillonesimas,
            GarantesRequeridos = dto.GarantesRequeridos,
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

        foreach (var perfil in dto.PerfilesSujeto)
        {
            mensaje.PerfilesSujeto.Add(new PerfilSujetoCreditoDatos
            {
                PerfilSujetoId = FormatearGuid(perfil.PerfilSujetoId),
                EdadMin = perfil.EdadMin,
                EdadMax = perfil.EdadMax,
                Actividades = perfil.Actividades,
                Genero = perfil.Genero,
                IngresoMinimoCentavos = perfil.IngresoMinimoCentavos,
            });
        }

        foreach (var ordenCanal in dto.OrdenesImputacion)
        {
            var canalMsg = new OrdenImputacionCanalDatos
            {
                CanalId = FormatearGuid(ordenCanal.CanalId),
                CodigoCanal = ordenCanal.CodigoCanal,
            };
            foreach (var pos in ordenCanal.OrdenImputacion)
            {
                canalMsg.OrdenImputacion.Add(MapearPosicionImputacion(pos));
            }

            mensaje.OrdenesImputacion.Add(canalMsg);
        }

        foreach (var req in dto.RequisitosDocumentales)
        {
            mensaje.RequisitosDocumentales.Add(new RequisitoDocumentalProductoDatos
            {
                RequisitoDocumentalId = FormatearGuid(req.RequisitoDocumentalId),
                Documento = req.Documento,
                Obligatorio = req.Obligatorio,
                AplicaGarante = req.AplicaGarante,
            });
        }

        return mensaje;
    }

    private ServicioVersionarParametroNormativo ObtenerVersionador() =>
        versionadorParametros ?? throw new InvalidOperationException(
            "El servicio ServicioVersionarParametroNormativo no está configurado en NormasYParametrosGrpc.");

    private static ParametroNormativoDatos MapearParametro(ParametroNormativoDto p)
    {
        var datos = new ParametroNormativoDatos
        {
            ParametroId = FormatearGuid(p.ParametroId),
            ArticuloId = FormatearGuid(p.ArticuloId),
            Codigo = p.Codigo,
            Valor = p.Valor,
            Unidad = p.Unidad,
            VigenteDesde = FormatearFecha(p.VigenteDesde),
            VigenteHasta = p.VigenteHasta is { } h ? FormatearFecha(h) : string.Empty,
            RegistradoEnUtc = FormatearUtc(p.RegistradoEnUtc),
            ParametroAnteriorCerradoId = p.ParametroAnteriorCerradoId is { } ant ? FormatearGuid(ant) : string.Empty,
        };

        if (p.ValidacionJerarquica is { } val)
        {
            datos.ValidacionJerarquica = new ValidacionJerarquicaDatos
            {
                ValidacionId = FormatearGuid(val.ValidacionId),
                ParametroInferiorId = FormatearGuid(val.ParametroInferiorId),
                ParametroSuperiorId = FormatearGuid(val.ParametroSuperiorId),
                Sentido = val.Sentido,
                Resultado = val.Resultado,
                FechaUtc = FormatearUtc(val.FechaUtc),
            };
        }

        return datos;
    }

    private static FeriadoDatos MapearFeriado(FeriadoDto f) => new()
    {
        FeriadoId = FormatearGuid(f.FeriadoId),
        Fecha = FormatearFecha(f.Fecha),
        Nombre = f.Nombre,
        Ambito = f.Ambito,
        VigenteDesde = FormatearFecha(f.VigenteDesde),
        VigenteHasta = f.VigenteHasta is { } h ? FormatearFecha(h) : string.Empty,
        NormaId = f.NormaId is { } n ? FormatearGuid(n) : string.Empty,
        FeriadoAnteriorCerradoId = f.FeriadoAnteriorCerradoId is { } ant ? FormatearGuid(ant) : string.Empty,
    };

    private static string FormatearUtc(DateTimeOffset valor) =>
        valor.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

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

        if (dto.Condiciones is { } comp)
        {
            var compProto = new CondicionesAhorroDatos
            {
                VersionProductoId = FormatearGuid(comp.VersionProductoId),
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

            mensaje.Condiciones = compProto;
        }

        return mensaje;
    }

    private static TasaAhorroDatos MapearTasa(TasaAhorroDto tasa) => new()
    {
        TasaId = FormatearGuid(tasa.TasaId),
        VersionProductoId = FormatearGuid(tasa.VersionProductoId),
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

    public override async Task<RegistrarNormaYObligacionesRespuesta> RegistrarNormaYObligaciones(
        RegistrarNormaYObligacionesSolicitud request,
        ServerCallContext context)
    {
        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.EnteId, out var enteId) ||
            !IdentificadorOpcional(request.NormaSuperiorId, out var normaSuperiorId) ||
            !Fecha(request.FechaExpedicion, out var fechaExpedicion) ||
            !Fecha(request.VigenteDesde, out var vigenteDesde) ||
            !FechaOpcional(request.VigenteHasta, out var vigenteHasta))
        {
            return new RegistrarNormaYObligacionesRespuesta { Exito = false, Error = ErrorSolicitudInvalida() };
        }

        var articulos = new List<ArticuloNormaEntrada>(request.Articulos.Count);
        foreach (var art in request.Articulos)
        {
            if (!FechaOpcional(art.FechaDerogacion, out var fechaDer) ||
                !IdentificadorOpcional(art.NormaDerogatoriaId, out var normaDerId))
            {
                return new RegistrarNormaYObligacionesRespuesta { Exito = false, Error = ErrorSolicitudInvalida() };
            }

            articulos.Add(new ArticuloNormaEntrada(
                art.Numero,
                art.TextoResumen,
                art.Ambito,
                string.IsNullOrWhiteSpace(art.EstadoVigencia) ? "VIGENTE" : art.EstadoVigencia,
                fechaDer,
                normaDerId));
        }

        var derogaciones = new List<DerogacionArticuloEntrada>(request.Derogaciones.Count);
        foreach (var der in request.Derogaciones)
        {
            if (!Identificador(der.ArticuloId, out var articuloId) ||
                !Fecha(der.FechaDerogacion, out var fechaDer))
            {
                return new RegistrarNormaYObligacionesRespuesta { Exito = false, Error = ErrorSolicitudInvalida() };
            }

            derogaciones.Add(new DerogacionArticuloEntrada(articuloId, fechaDer));
        }

        var conflictos = new List<ConflictoNormativoEntrada>(request.Conflictos.Count);
        foreach (var conf in request.Conflictos)
        {
            if (!Identificador(conf.NormaBId, out var contraparteId) ||
                !IdentificadorOpcional(conf.NormaPrevaleceId, out var prevaleceId) ||
                !FechaOpcional(conf.FechaAnalisis, out var fechaAnalisis))
            {
                return new RegistrarNormaYObligacionesRespuesta { Exito = false, Error = ErrorSolicitudInvalida() };
            }

            conflictos.Add(new ConflictoNormativoEntrada(
                contraparteId,
                conf.Materia,
                conf.Criterio,
                conf.Fundamento,
                prevaleceId,
                fechaAnalisis));
        }

        var obligaciones = new List<ObligacionReporteEntrada>(request.Obligaciones.Count);
        foreach (var obl in request.Obligaciones)
        {
            if (!Identificador(obl.EnteId, out var enteOblId) ||
                !IdentificadorOpcional(obl.EstructuraId, out var estructuraId))
            {
                return new RegistrarNormaYObligacionesRespuesta { Exito = false, Error = ErrorSolicitudInvalida() };
            }

            obligaciones.Add(new ObligacionReporteEntrada(
                enteOblId,
                obl.Codigo,
                obl.Periodicidad,
                obl.HasDiaLimite ? obl.DiaLimite : null,
                obl.PlazoDiasEvento,
                obl.Formato,
                estructuraId));
        }

        var resultado = await ObtenerServicioNormas().RegistrarNorma(
            new RegistrarNormaComando(
                comandoId,
                enteId,
                request.NivelJerarquico,
                request.TipoNorma,
                normaSuperiorId,
                request.UbicacionCodificacion,
                request.Numero,
                request.Titulo,
                fechaExpedicion,
                vigenteDesde,
                vigenteHasta,
                request.RegistroOficial,
                request.UrlFuente,
                articulos,
                derogaciones,
                conflictos,
                obligaciones),
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new RegistrarNormaYObligacionesRespuesta
            {
                Exito = false,
                Error = CrearError(resultado.Error!),
            };
        }

        var resp = new RegistrarNormaYObligacionesRespuesta
        {
            Exito = true,
            Norma = MapearNorma(resultado.Datos.Norma),
        };
        foreach (var a in resultado.Datos.Articulos)
        {
            resp.Articulos.Add(MapearArticuloNorma(a));
        }

        foreach (var a in resultado.Datos.ArticulosDerogados)
        {
            resp.ArticulosDerogados.Add(MapearArticuloNorma(a));
        }

        foreach (var c in resultado.Datos.Conflictos)
        {
            resp.Conflictos.Add(MapearConflictoNormativo(c));
        }

        foreach (var o in resultado.Datos.Obligaciones)
        {
            resp.Obligaciones.Add(MapearObligacionReporte(o));
        }

        return resp;
    }

    public override async Task<DerogarArticuloNormaRespuesta> DerogarArticuloNorma(
        DerogarArticuloNormaSolicitud request,
        ServerCallContext context)
    {
        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.ArticuloId, out var articuloId) ||
            !Fecha(request.FechaDerogacion, out var fechaDerogacion) ||
            !Identificador(request.NormaDerogatoriaId, out var normaDerogatoriaId))
        {
            return new DerogarArticuloNormaRespuesta { Exito = false, Error = ErrorSolicitudInvalida() };
        }

        var resultado = await ObtenerServicioNormas().DerogarArticulo(
            new DerogarArticuloComando(comandoId, articuloId, fechaDerogacion, normaDerogatoriaId),
            context.CancellationToken).ConfigureAwait(false);

        return resultado.Exito && resultado.Datos is not null
            ? new DerogarArticuloNormaRespuesta { Exito = true, Articulo = MapearArticuloNorma(resultado.Datos) }
            : new DerogarArticuloNormaRespuesta { Exito = false, Error = CrearError(resultado.Error!) };
    }

    public override async Task<ConsultarNormasYObligacionesRespuesta> ConsultarNormasYObligaciones(
        ConsultarNormasYObligacionesSolicitud request,
        ServerCallContext context)
    {
        if (!IdentificadorOpcional(request.EnteId, out var enteId) ||
            !IdentificadorOpcional(request.NormaId, out var normaId) ||
            !FechaOpcional(request.FechaReferencia, out var fechaReferencia))
        {
            return new ConsultarNormasYObligacionesRespuesta { Exito = false, Error = ErrorSolicitudInvalida() };
        }

        var resultado = await ObtenerServicioNormas().ConsultarNormas(
            new ConsultarNormasConsulta(enteId, normaId, request.SoloVigentes, fechaReferencia),
            context.CancellationToken).ConfigureAwait(false);

        if (!resultado.Exito || resultado.Datos is null)
        {
            return new ConsultarNormasYObligacionesRespuesta
            {
                Exito = false,
                Error = CrearError(resultado.Error!),
            };
        }

        var resp = new ConsultarNormasYObligacionesRespuesta
        {
            Exito = true,
            FechaReferencia = FormatearFecha(resultado.Datos.FechaReferencia),
        };
        foreach (var n in resultado.Datos.Normas)
        {
            resp.Normas.Add(MapearNorma(n));
        }

        foreach (var a in resultado.Datos.Articulos)
        {
            resp.Articulos.Add(MapearArticuloNorma(a));
        }

        foreach (var c in resultado.Datos.Conflictos)
        {
            resp.Conflictos.Add(MapearConflictoNormativo(c));
        }

        foreach (var o in resultado.Datos.Obligaciones)
        {
            resp.Obligaciones.Add(MapearObligacionReporte(o));
        }

        return resp;
    }

    private ServicioRegistrarNormaYObligaciones ObtenerServicioNormas() =>
        registroNormas ?? throw new InvalidOperationException(
            "El servicio ServicioRegistrarNormaYObligaciones no está configurado en NormasYParametrosGrpc.");

    private static NormaDatos MapearNorma(NormaDto n) => new()
    {
        NormaId = FormatearGuid(n.NormaId),
        EnteId = FormatearGuid(n.EnteId),
        NivelJerarquico = n.NivelJerarquico,
        TipoNorma = n.TipoNorma,
        NormaSuperiorId = n.NormaSuperiorId is { } sup ? FormatearGuid(sup) : string.Empty,
        UbicacionCodificacion = n.UbicacionCodificacion,
        Numero = n.Numero,
        Titulo = n.Titulo,
        FechaExpedicion = FormatearFecha(n.FechaExpedicion),
        VigenteDesde = FormatearFecha(n.VigenteDesde),
        VigenteHasta = n.VigenteHasta is { } h ? FormatearFecha(h) : string.Empty,
        RegistroOficial = n.RegistroOficial,
        UrlFuente = n.UrlFuente,
    };

    private static ArticuloNormaDatos MapearArticuloNorma(ArticuloNormaDto a) => new()
    {
        ArticuloId = FormatearGuid(a.ArticuloId),
        NormaId = FormatearGuid(a.NormaId),
        Numero = a.Numero,
        TextoResumen = a.TextoResumen,
        EstadoVigencia = a.EstadoVigencia,
        FechaDerogacion = a.FechaDerogacion is { } f ? FormatearFecha(f) : string.Empty,
        NormaDerogatoriaId = a.NormaDerogatoriaId is { } d ? FormatearGuid(d) : string.Empty,
        Ambito = a.Ambito,
    };

    private static ConflictoNormativoDatos MapearConflictoNormativo(ConflictoNormativoDto c) => new()
    {
        ConflictoId = FormatearGuid(c.ConflictoId),
        NormaAId = FormatearGuid(c.NormaAId),
        NormaBId = FormatearGuid(c.NormaBId),
        Materia = c.Materia,
        Criterio = c.Criterio,
        NormaPrevaleceId = FormatearGuid(c.NormaPrevaleceId),
        Fundamento = c.Fundamento,
        FechaAnalisis = FormatearFecha(c.FechaAnalisis),
        AnalizadoPor = FormatearGuid(c.AnalizadoPor),
    };

    private static ObligacionReporteDatos MapearObligacionReporte(ObligacionReporteDto o)
    {
        var msg = new ObligacionReporteDatos
        {
            ObligacionId = FormatearGuid(o.ObligacionId),
            EnteId = FormatearGuid(o.EnteId),
            NormaId = FormatearGuid(o.NormaId),
            EstructuraId = o.EstructuraId is { } e ? FormatearGuid(e) : string.Empty,
            Codigo = o.Codigo,
            Periodicidad = o.Periodicidad,
            PlazoDiasEvento = o.PlazoDiasEvento,
            Formato = o.Formato,
        };
        if (o.DiaLimite is { } dia)
        {
            msg.DiaLimite = dia;
        }

        return msg;
    }

    /// <summary>Asigna responsable y registra la acción correctiva de una alerta de cumplimiento.</summary>
    public override async Task<AlertaCumplimientoRespuesta> GestionarAlertaCumplimiento(
        GestionarAlertaCumplimientoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.AlertaCumplimientoId, out var alertaId) ||
            !Identificador(request.ResponsableId, out var responsableId) ||
            !IdentificadorOpcional(request.EvidenciaArchivoId, out var evidenciaId))
        {
            return new AlertaCumplimientoRespuesta { Exito = false, Error = ErrorSolicitudInvalida() };
        }

        var respuesta = await ObtenerServicioAlertas().GestionarAlertaCumplimiento(
            new GestionarAlertaCumplimientoComando(
                comandoId,
                alertaId,
                responsableId,
                request.AccionCorrectiva,
                evidenciaId),
            context.CancellationToken).ConfigureAwait(false);

        return respuesta.Exito && respuesta.Datos is not null
            ? new AlertaCumplimientoRespuesta { Exito = true, Alerta = MapearAlertaCumplimiento(respuesta.Datos) }
            : new AlertaCumplimientoRespuesta { Exito = false, Error = CrearError(respuesta.Error!) };
    }

    /// <summary>Cierra una alerta de cumplimiento con justificación cuando el incumplimiento se corrige.</summary>
    public override async Task<AlertaCumplimientoRespuesta> CerrarAlertaCumplimiento(
        CerrarAlertaCumplimientoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.AlertaCumplimientoId, out var alertaId) ||
            !IdentificadorOpcional(request.EvidenciaArchivoId, out var evidenciaId))
        {
            return new AlertaCumplimientoRespuesta { Exito = false, Error = ErrorSolicitudInvalida() };
        }

        var respuesta = await ObtenerServicioAlertas().CerrarAlertaCumplimiento(
            new CerrarAlertaCumplimientoComando(
                comandoId,
                alertaId,
                request.JustificacionCierre,
                evidenciaId),
            context.CancellationToken).ConfigureAwait(false);

        return respuesta.Exito && respuesta.Datos is not null
            ? new AlertaCumplimientoRespuesta { Exito = true, Alerta = MapearAlertaCumplimiento(respuesta.Datos) }
            : new AlertaCumplimientoRespuesta { Exito = false, Error = CrearError(respuesta.Error!) };
    }

    /// <summary>Consulta las alertas de cumplimiento normativo registradas.</summary>
    public override async Task<ConsultarAlertasCumplimientoRespuesta> ConsultarAlertasCumplimiento(
        ConsultarAlertasCumplimientoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!IdentificadorOpcional(request.ResponsableId, out var responsableId) ||
            !IdentificadorOpcional(request.ReglaId, out var reglaId))
        {
            return new ConsultarAlertasCumplimientoRespuesta { Exito = false, Error = ErrorSolicitudInvalida() };
        }

        var respuesta = await ObtenerServicioAlertas().ConsultarAlertasCumplimiento(
            new ConsultarAlertasCumplimientoConsulta(
                string.IsNullOrWhiteSpace(request.Estado) ? null : request.Estado,
                responsableId,
                reglaId,
                request.Limite > 0 ? request.Limite : 200),
            context.CancellationToken).ConfigureAwait(false);

        if (!respuesta.Exito || respuesta.Datos is null)
        {
            return new ConsultarAlertasCumplimientoRespuesta { Exito = false, Error = CrearError(respuesta.Error!) };
        }

        var salida = new ConsultarAlertasCumplimientoRespuesta { Exito = true };
        foreach (var alerta in respuesta.Datos)
        {
            salida.Alertas.Add(MapearAlertaCumplimiento(alerta));
        }

        return salida;
    }

    private ServicioAtenderAlertasDeCumplimiento ObtenerServicioAlertas() =>
        atencionAlertas ?? throw new InvalidOperationException(
            "El servicio ServicioAtenderAlertasDeCumplimiento no está configurado en NormasYParametrosGrpc.");

    private static AlertaCumplimientoDatos MapearAlertaCumplimiento(AlertaCumplimientoDto a) => new()
    {
        AlertaCumplimientoId = FormatearGuid(a.AlertaCumplimientoId),
        EvaluacionId = FormatearGuid(a.EvaluacionId),
        ReglaId = FormatearGuid(a.ReglaId),
        CodigoRegla = a.CodigoRegla,
        DescripcionRegla = a.DescripcionRegla,
        SeveridadRegla = a.SeveridadRegla,
        FechaCorteEvaluacion = FormatearFecha(a.FechaCorteEvaluacion),
        ValorMedido = a.ValorMedido,
        ValorLimite = a.ValorLimite,
        ResultadoUltimaEvaluacion = a.ResultadoUltimaEvaluacion,
        FechaUtc = FormatearUtc(a.FechaUtc),
        Estado = a.Estado,
        ResponsableId = FormatearGuid(a.ResponsableId),
        Justificacion = a.Justificacion ?? string.Empty,
        EvidenciaArchivoId = a.EvidenciaArchivoId is { } ev ? FormatearGuid(ev) : string.Empty,
        IncumplimientoPersiste = a.IncumplimientoPersiste,
    };

    private static string FormatearGuid(Guid valor) => valor.ToString("D", CultureInfo.InvariantCulture);

    private static string FormatearFecha(DateOnly valor) => valor.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
