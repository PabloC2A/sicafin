using System.Globalization;
using Grpc.Core;
using SICAFIN.Aplicacion.Aportaciones;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Fondos;
using SICAFIN.Aplicacion.Recaudacion;
using SICAFIN.Contratos.Aportaciones;
using SICAFIN.Contratos.Comun;

namespace SICAFIN.Servicio.Modulos.Aportaciones;

/// <summary>Endpoint gRPC para Aportaciones Patrimoniales, Fondos Institucionales y Recaudación Compuesta (libre de referencias a Dominio).</summary>
public sealed class AportacionesYFondosGrpc(
    ServicioAportacionesPatrimoniales aportaciones,
    ServicioFondosInstitucionales fondos,
    ServicioRecaudacionCompuesta recaudacion) : AportacionesYFondosServicio.AportacionesYFondosServicioBase
{
    public override async Task<ProductoAportacionRespuesta> DefinirProductoAportacion(
        DefinirProductoAportacionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Guid.TryParse(request.ComandoId, out var comandoId))
        {
            return new ProductoAportacionRespuesta { Exito = false, Error = ErrorProto("E-COM-COMANDO-ID", "Identificador de comando inválido.") };
        }

        var res = await aportaciones.DefinirProductoParaServicio(
            new DefinirProductoAportacionComando(
                comandoId,
                request.Codigo,
                request.Nombre,
                request.ValorNominalCentavos,
                request.AportePeriodicoCentavos > 0 ? request.AportePeriodicoCentavos : null,
                string.IsNullOrWhiteSpace(request.Periodicidad) ? null : request.Periodicidad,
                request.PermiteTransferencia,
                request.PermiteAplicacionCredito,
                ParsearGuidOpcional(request.ResolucionId)),
            context.CancellationToken).ConfigureAwait(false);

        if (!res.Exito || res.Datos is null)
        {
            return new ProductoAportacionRespuesta { Exito = false, Error = MapearError(res.Error!) };
        }

        var d = res.Datos;
        return new ProductoAportacionRespuesta
        {
            Exito = true,
            Datos = new ProductoAportacionDatos
            {
                ProductoAportacionId = d.ProductoAportacionId.ToString("D"),
                VersionProductoId = d.VersionProductoId.ToString("D"),
                Codigo = d.Codigo,
                Nombre = d.Nombre,
                Estado = d.Estado,
                VigenteDesde = d.VigenteDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                ValorNominalCentavos = d.ValorNominalCentavos,
                AportePeriodicoCentavos = d.AportePeriodicoCentavos ?? 0L,
                Periodicidad = d.Periodicidad ?? string.Empty,
                PermiteTransferencia = d.PermiteTransferencia,
                PermiteAplicacionCredito = d.PermiteAplicacionCredito,
            },
        };
    }

    public override async Task<CuentaAportacionesRespuesta> AbrirCuentaAportaciones(
        AbrirCuentaAportacionesSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Guid.TryParse(request.ComandoId, out var comandoId)
            || !Guid.TryParse(request.SocioId, out var socioId)
            || !Guid.TryParse(request.ProductoAportacionId, out var productoId))
        {
            return new CuentaAportacionesRespuesta { Exito = false, Error = ErrorProto("E-APO-ID", "Identificadores inválidos para abrir cuenta de aportaciones.") };
        }

        var res = await aportaciones.AbrirCuentaParaServicio(
            new AbrirCuentaAportacionesComando(comandoId, socioId, productoId),
            context.CancellationToken).ConfigureAwait(false);

        return !res.Exito || res.Datos is null
            ? new CuentaAportacionesRespuesta { Exito = false, Error = MapearError(res.Error!) }
            : new CuentaAportacionesRespuesta { Exito = true, Datos = MapearCuenta(res.Datos) };
    }

    public override async Task<AportacionRegistradaRespuesta> RegistrarAportacion(
        RegistrarAportacionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Guid.TryParse(request.ComandoId, out var comandoId)
            || !Guid.TryParse(request.SocioId, out var socioId)
            || !Guid.TryParse(request.TipoTransaccionId, out var tipoId))
        {
            return new AportacionRegistradaRespuesta { Exito = false, Error = ErrorProto("E-APO-ID", "Identificadores inválidos para registrar aportación.") };
        }

        var res = await aportaciones.RegistrarAportacionParaServicio(
            new RegistrarAportacionPatrimonialComando(
                comandoId,
                socioId,
                tipoId,
                request.MontoCentavos,
                ParsearGuidOpcional(request.TurnoId),
                string.IsNullOrWhiteSpace(request.DocumentoSoporte) ? null : request.DocumentoSoporte),
            context.CancellationToken).ConfigureAwait(false);

        if (!res.Exito || res.Datos is null)
        {
            return new AportacionRegistradaRespuesta { Exito = false, Error = MapearError(res.Error!) };
        }

        var d = res.Datos;
        var datos = new AportacionRegistradaDatos
        {
            MovimientoId = d.MovimientoId.ToString("D"),
            TransaccionId = d.TransaccionId.ToString("D"),
            AsientoId = d.AsientoId.ToString("D"),
            Cuenta = MapearCuenta(d.Cuenta),
            CertificadosEmitidosEnOperacion = d.CertificadosEmitidosEnOperacion,
        };
        datos.NumerosCertificadosEmitidos.AddRange(d.NumerosCertificadosEmitidos);
        return new AportacionRegistradaRespuesta { Exito = true, Datos = datos };
    }

    public override async Task<LiquidacionAportacionesRespuesta> LiquidarCuentaAportaciones(
        LiquidarCuentaAportacionesSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Guid.TryParse(request.ComandoId, out var comandoId)
            || !Guid.TryParse(request.SocioId, out var socioId)
            || !Guid.TryParse(request.TipoTransaccionId, out var tipoId))
        {
            return new LiquidacionAportacionesRespuesta { Exito = false, Error = ErrorProto("E-APO-ID", "Identificadores inválidos para liquidar cuenta de aportaciones.") };
        }

        var res = await aportaciones.LiquidarCuentaParaServicio(
            new LiquidarCuentaAportacionesComando(
                comandoId,
                socioId,
                tipoId,
                ParsearGuidOpcional(request.TurnoId),
                string.IsNullOrWhiteSpace(request.DocumentoSoporte) ? null : request.DocumentoSoporte),
            context.CancellationToken).ConfigureAwait(false);

        if (!res.Exito || res.Datos is null)
        {
            return new LiquidacionAportacionesRespuesta { Exito = false, Error = MapearError(res.Error!) };
        }

        var d = res.Datos;
        return new LiquidacionAportacionesRespuesta
        {
            Exito = true,
            Datos = new LiquidacionAportacionesDatos
            {
                MovimientoId = d.MovimientoId?.ToString("D") ?? string.Empty,
                TransaccionId = d.TransaccionId?.ToString("D") ?? string.Empty,
                AsientoId = d.AsientoId?.ToString("D") ?? string.Empty,
                CapitalLiquidadoCentavos = d.CapitalLiquidadoCentavos,
                Cuenta = MapearCuenta(d.Cuenta),
            },
        };
    }

    public override async Task<CuentaAportacionesRespuesta> ObtenerCuentaAportacionesPorSocio(
        ObtenerPorSocioSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Guid.TryParse(request.SocioId, out var socioId))
        {
            return new CuentaAportacionesRespuesta { Exito = false, Error = ErrorProto("E-APO-ID", "Identificador de socio inválido.") };
        }

        var res = await aportaciones.ObtenerCuentaPorSocioParaServicio(socioId, context.CancellationToken).ConfigureAwait(false);
        if (!res.Exito)
        {
            return new CuentaAportacionesRespuesta { Exito = false, Error = MapearError(res.Error!) };
        }

        return res.Datos is null
            ? new CuentaAportacionesRespuesta { Exito = false, Error = ErrorProto("E-APO-CUENTA-NO-ENCONTRADA", "El socio no posee una cuenta de aportaciones.") }
            : new CuentaAportacionesRespuesta { Exito = true, Datos = MapearCuenta(res.Datos) };
    }

    public override async Task<FondoInstitucionalRespuesta> CrearFondoInstitucional(
        CrearFondoInstitucionalSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Guid.TryParse(request.ComandoId, out var comandoId))
        {
            return new FondoInstitucionalRespuesta { Exito = false, Error = ErrorProto("E-COM-COMANDO-ID", "Identificador de comando inválido.") };
        }

        var res = await fondos.CrearFondoParaServicio(
            new CrearFondoInstitucionalComando(
                comandoId,
                request.Codigo,
                request.Nombre,
                request.Modalidad,
                request.ContribucionPeriodicaCentavos > 0 ? request.ContribucionPeriodicaCentavos : null,
                string.IsNullOrWhiteSpace(request.Periodicidad) ? null : request.Periodicidad,
                request.Devolutivo,
                ParsearGuidOpcional(request.ResolucionId)),
            context.CancellationToken).ConfigureAwait(false);

        if (!res.Exito || res.Datos is null)
        {
            return new FondoInstitucionalRespuesta { Exito = false, Error = MapearError(res.Error!) };
        }

        var d = res.Datos;
        return new FondoInstitucionalRespuesta
        {
            Exito = true,
            Datos = new FondoInstitucionalDatos
            {
                FondoId = d.FondoId.ToString("D"),
                Codigo = d.Codigo,
                Nombre = d.Nombre,
                SaldoDisponibleCentavos = d.SaldoDisponibleCentavos,
                Activo = d.Activo,
                PoliticaFondoId = d.PoliticaFondoId.ToString("D"),
                NumeroVersion = d.NumeroVersion,
                Modalidad = d.Modalidad,
                ContribucionPeriodicaCentavos = d.ContribucionPeriodicaCentavos ?? 0L,
                Periodicidad = d.Periodicidad ?? string.Empty,
                Devolutivo = d.Devolutivo,
            },
        };
    }

    public override async Task<MovimientoFondoRespuesta> RegistrarIngresoFondo(
        RegistrarIngresoFondoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Guid.TryParse(request.ComandoId, out var comandoId)
            || !Guid.TryParse(request.FondoId, out var fondoId)
            || !Guid.TryParse(request.TipoTransaccionId, out var tipoId))
        {
            return new MovimientoFondoRespuesta { Exito = false, Error = ErrorProto("E-FON-ID", "Identificadores inválidos para el ingreso al fondo.") };
        }

        var res = await fondos.RegistrarIngresoParaServicio(
            new RegistrarIngresoFondoComando(
                comandoId,
                fondoId,
                tipoId,
                request.MontoCentavos,
                ParsearGuidOpcional(request.SocioId),
                request.EsProvisionInstitucional,
                ParsearGuidOpcional(request.TurnoId),
                string.IsNullOrWhiteSpace(request.DocumentoSoporte) ? null : request.DocumentoSoporte),
            context.CancellationToken).ConfigureAwait(false);

        return !res.Exito || res.Datos is null
            ? new MovimientoFondoRespuesta { Exito = false, Error = MapearError(res.Error!) }
            : new MovimientoFondoRespuesta { Exito = true, Datos = MapearMovimientoFondo(res.Datos) };
    }

    public override async Task<MovimientoFondoRespuesta> PagarBeneficioFondo(
        PagarBeneficioFondoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Guid.TryParse(request.ComandoId, out var comandoId)
            || !Guid.TryParse(request.FondoId, out var fondoId)
            || !Guid.TryParse(request.SocioBeneficiarioId, out var socioId)
            || !Guid.TryParse(request.TipoTransaccionId, out var tipoId))
        {
            return new MovimientoFondoRespuesta { Exito = false, Error = ErrorProto("E-FON-ID", "Identificadores inválidos para pagar beneficio del fondo.") };
        }

        var res = await fondos.PagarBeneficioParaServicio(
            new PagarBeneficioFondoComando(
                comandoId,
                fondoId,
                socioId,
                tipoId,
                request.EventoClave,
                request.MontoCentavos,
                ParsearGuidOpcional(request.TurnoId),
                string.IsNullOrWhiteSpace(request.DocumentoSoporte) ? null : request.DocumentoSoporte),
            context.CancellationToken).ConfigureAwait(false);

        return !res.Exito || res.Datos is null
            ? new MovimientoFondoRespuesta { Exito = false, Error = MapearError(res.Error!) }
            : new MovimientoFondoRespuesta { Exito = true, Datos = MapearMovimientoFondo(res.Datos) };
    }

    public override async Task<PoliticaCuotaRespuesta> DefinirPoliticaCuotaCompuesta(
        DefinirPoliticaCuotaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Guid.TryParse(request.ComandoId, out var comandoId))
        {
            return new PoliticaCuotaRespuesta { Exito = false, Error = ErrorProto("E-COM-COMANDO-ID", "Identificador de comando inválido.") };
        }

        var reglas = request.Reglas.Select(static r => new ReglaCuotaCompuestaEntrada(
            r.Orden,
            r.TipoDestino,
            r.Modo,
            r.ValorFijoCentavos > 0 ? r.ValorFijoCentavos : null,
            r.PorcentajeMillonesimas > 0 ? r.PorcentajeMillonesimas : null,
            ParsearGuidOpcional(r.DestinoId))).ToArray();

        var res = await recaudacion.DefinirPoliticaParaServicio(
            new DefinirPoliticaCuotaCompuestaComando(
                comandoId,
                request.Codigo,
                request.MontoReferencialCentavos,
                request.Periodicidad,
                reglas,
                ParsearGuidOpcional(request.ResolucionId)),
            context.CancellationToken).ConfigureAwait(false);

        if (!res.Exito || res.Datos is null)
        {
            return new PoliticaCuotaRespuesta { Exito = false, Error = MapearError(res.Error!) };
        }

        var d = res.Datos;
        return new PoliticaCuotaRespuesta
        {
            Exito = true,
            Datos = new PoliticaCuotaDatos
            {
                PoliticaCuotaId = d.PoliticaCuotaId.ToString("D"),
                Codigo = d.Codigo,
                NumeroVersion = d.NumeroVersion,
                MontoReferencialCentavos = d.MontoReferencialCentavos,
                Periodicidad = d.Periodicidad,
                VigenteDesde = d.VigenteDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                CantidadReglas = d.CantidadReglas,
            },
        };
    }

    public override async Task<RecaudacionCompuestaRespuesta> RegistrarRecaudacionCompuesta(
        RegistrarRecaudacionSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Guid.TryParse(request.ComandoId, out var comandoId)
            || !Guid.TryParse(request.PoliticaCuotaId, out var politicaId)
            || !Guid.TryParse(request.SocioId, out var socioId)
            || !Guid.TryParse(request.TipoTransaccionId, out var tipoId))
        {
            return new RecaudacionCompuestaRespuesta { Exito = false, Error = ErrorProto("E-REC-ID", "Identificadores inválidos para la recaudación compuesta.") };
        }

        var res = await recaudacion.RegistrarRecaudacionParaServicio(
            new RegistrarRecaudacionCompuestaComando(
                comandoId,
                politicaId,
                socioId,
                tipoId,
                request.MontoCentavos,
                ParsearGuidOpcional(request.TurnoId),
                string.IsNullOrWhiteSpace(request.DocumentoSoporte) ? null : request.DocumentoSoporte),
            context.CancellationToken).ConfigureAwait(false);

        if (!res.Exito || res.Datos is null)
        {
            return new RecaudacionCompuestaRespuesta { Exito = false, Error = MapearError(res.Error!) };
        }

        var d = res.Datos;
        var datos = new RecaudacionCompuestaDatos
        {
            TransaccionId = d.TransaccionId.ToString("D"),
            AsientoId = d.AsientoId.ToString("D"),
            PoliticaCuotaId = d.PoliticaCuotaId.ToString("D"),
            SocioId = d.SocioId.ToString("D"),
            MontoTotalCentavos = d.MontoTotalCentavos,
            CertificadosEmitidos = d.CertificadosEmitidos,
        };
        foreach (var app in d.Aplicaciones)
        {
            datos.Aplicaciones.Add(new DetalleAplicacionRecaudacionDatos
            {
                TipoDestino = app.TipoDestino,
                DestinoId = app.DestinoId?.ToString("D") ?? string.Empty,
                MontoCentavos = app.MontoCentavos,
            });
        }

        return new RecaudacionCompuestaRespuesta { Exito = true, Datos = datos };
    }

    public override async Task<ListaProductosAportacionRespuesta> ListarProductosAportacion(
        ConsultaVaciaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        var res = await aportaciones.ListarProductosActivosParaServicio(context.CancellationToken).ConfigureAwait(false);
        if (!res.Exito || res.Datos is null)
        {
            return new ListaProductosAportacionRespuesta { Exito = false, Error = MapearError(res.Error!) };
        }

        var salida = new ListaProductosAportacionRespuesta { Exito = true };
        foreach (var d in res.Datos)
        {
            salida.Productos.Add(new ProductoAportacionDatos
            {
                ProductoAportacionId = d.ProductoAportacionId.ToString("D"),
                VersionProductoId = d.VersionProductoId.ToString("D"),
                Codigo = d.Codigo,
                Nombre = d.Nombre,
                Estado = d.Estado,
                VigenteDesde = d.VigenteDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                ValorNominalCentavos = d.ValorNominalCentavos,
                AportePeriodicoCentavos = d.AportePeriodicoCentavos ?? 0L,
                Periodicidad = d.Periodicidad ?? string.Empty,
                PermiteTransferencia = d.PermiteTransferencia,
                PermiteAplicacionCredito = d.PermiteAplicacionCredito,
            });
        }

        return salida;
    }

    public override async Task<ListaFondosInstitucionalesRespuesta> ListarFondosInstitucionales(
        ConsultaVaciaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        var res = await fondos.ListarFondosActivosParaServicio(context.CancellationToken).ConfigureAwait(false);
        if (!res.Exito || res.Datos is null)
        {
            return new ListaFondosInstitucionalesRespuesta { Exito = false, Error = MapearError(res.Error!) };
        }

        var salida = new ListaFondosInstitucionalesRespuesta { Exito = true };
        foreach (var d in res.Datos)
        {
            salida.Fondos.Add(new FondoInstitucionalDatos
            {
                FondoId = d.FondoId.ToString("D"),
                Codigo = d.Codigo,
                Nombre = d.Nombre,
                SaldoDisponibleCentavos = d.SaldoDisponibleCentavos,
                Activo = d.Activo,
                PoliticaFondoId = d.PoliticaFondoId.ToString("D"),
                NumeroVersion = d.NumeroVersion,
                Modalidad = d.Modalidad,
                ContribucionPeriodicaCentavos = d.ContribucionPeriodicaCentavos ?? 0L,
                Periodicidad = d.Periodicidad ?? string.Empty,
                Devolutivo = d.Devolutivo,
            });
        }

        return salida;
    }

    public override async Task<ListaPoliticasCuotaRespuesta> ListarPoliticasCuotaActivas(
        ConsultaVaciaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        var res = await recaudacion.ListarPoliticasActivasParaServicio(context.CancellationToken).ConfigureAwait(false);
        if (!res.Exito || res.Datos is null)
        {
            return new ListaPoliticasCuotaRespuesta { Exito = false, Error = MapearError(res.Error!) };
        }

        var salida = new ListaPoliticasCuotaRespuesta { Exito = true };
        foreach (var d in res.Datos)
        {
            salida.Politicas.Add(new PoliticaCuotaDatos
            {
                PoliticaCuotaId = d.PoliticaCuotaId.ToString("D"),
                Codigo = d.Codigo,
                NumeroVersion = d.NumeroVersion,
                MontoReferencialCentavos = d.MontoReferencialCentavos,
                Periodicidad = d.Periodicidad,
                VigenteDesde = d.VigenteDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                CantidadReglas = d.CantidadReglas,
            });
        }

        return salida;
    }

    private static Guid? ParsearGuidOpcional(string? valor) =>
        Guid.TryParse(valor, out var g) && g != Guid.Empty ? g : null;

    private static Contratos.Comun.Error ErrorProto(string codigo, string mensaje) => new()
    {
        Codigo = codigo,
        Mensaje = mensaje,
        Tipo = Contratos.Comun.TipoError.Funcional,
    };

    private static Contratos.Comun.Error MapearError(ErrorAplicacion error) => new()
    {
        Codigo = error.Codigo,
        Mensaje = error.Mensaje,
        Tipo = error.EsTecnico
            ? Contratos.Comun.TipoError.Tecnico
            : Contratos.Comun.TipoError.Funcional,
    };

    private static CuentaAportacionesDatos MapearCuenta(CuentaAportacionesDto d) => new()
    {
        CuentaAportacionId = d.CuentaAportacionId.ToString("D"),
        SocioId = d.SocioId.ToString("D"),
        VersionProductoId = d.VersionProductoId.ToString("D"),
        NumeroCuenta = d.NumeroCuenta,
        FechaApertura = d.FechaApertura.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        CapitalAportadoCentavos = d.CapitalAportadoCentavos,
        CertificadosEmitidos = d.CertificadosEmitidos,
        RemanentePendienteCentavos = d.RemanentePendienteCentavos,
        Estado = d.Estado,
        FechaCierre = d.FechaCierre?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
    };

    private static MovimientoFondoDatos MapearMovimientoFondo(MovimientoFondoRegistradoDto d) => new()
    {
        MovimientoFondoId = d.MovimientoFondoId.ToString("D"),
        FondoId = d.FondoId.ToString("D"),
        TransaccionId = d.TransaccionId.ToString("D"),
        AsientoId = d.AsientoId.ToString("D"),
        TipoMovimiento = d.TipoMovimiento,
        Naturaleza = d.Naturaleza,
        ValorCentavos = d.ValorCentavos,
        SaldoResultanteCentavos = d.SaldoResultanteCentavos,
        EventoClave = d.EventoClave ?? string.Empty,
        FechaValor = d.FechaValor.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
    };
}
