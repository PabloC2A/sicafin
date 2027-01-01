using System.Globalization;
using Grpc.Core;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Contabilidad;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Contabilidad;
using SICAFIN.Infraestructura.Datos.Persistencia;
using ErrorContrato = SICAFIN.Contratos.Comun.Error;
using TipoErrorContrato = SICAFIN.Contratos.Comun.TipoError;

namespace SICAFIN.Servicio.Modulos.Contabilidad;

/// <summary>Expone los comandos y consultas contables; las escrituras pasan por el caso de uso.</summary>
public sealed partial class ContabilidadYCierreGrpc(
    ServicioMantenerPlanDeCuentasYMatrizContable servicio,
    ConsultaSql? consultas = null,
    ServicioRegistrarAsientoManual? asientosManuales = null,
    ServicioCorregirAsiento? correccionAsientos = null,
    ServicioCuadrarAuxiliaresConLaContabilidad? cuadreAuxiliares = null,
    ServicioCerrarPeriodoContable? cierrePeriodo = null,
    ServicioCerrarEjercicioYAbrirElSiguiente? cierreEjercicio = null,
    ServicioLiquidarRolDePagos? liquidacionRol = null,
    ServicioElaborarPresupuestoYSeguirEjecucion? presupuesto = null,
    ServicioRegistrarNotaDeDebitoODeCredito? notasContables = null,
    EjecutorConsultaAutorizada? ejecutorConsultas = null,
    ServicioListarAsientosContables? listadoAsientos = null)
    : ServicioContabilidadYCierre.ServicioContabilidadYCierreBase
{
    public override async Task<ContabilidadRespuesta> Mantener(MantenerContabilidadSolicitud request, ServerCallContext context)
    {
        if (!Identificador(request.ComandoId?.Valor, out var comandoId))
        {
            return PeticionInvalida();
        }

        switch (request.ElementoCase)
        {
            case MantenerContabilidadSolicitud.ElementoOneofCase.Cuenta:
                var cuenta = request.Cuenta;
                if (Fecha(cuenta.VigenteDesde, out var desdeCuenta) && IdentificadorOpcional(request.ResolucionId, out var resolucion))
                {
                    return Convertir(await servicio.MantenerParaServicio(comandoId, resolucion,
                        new CuentaPlan(cuenta.Codigo, cuenta.Nombre, cuenta.Nivel, cuenta.CodigoPadre, cuenta.Naturaleza,
                            cuenta.Movimiento, cuenta.ReportableSeps, cuenta.UsadaPorCaja, desdeCuenta),
                        context.CancellationToken).ConfigureAwait(false));
                }

                break;
            case MantenerContabilidadSolicitud.ElementoOneofCase.Matriz:
                var matriz = request.Matriz;
                if (Fecha(matriz.VigenteDesde, out var desdeMatriz) &&
                    Identificador(matriz.TipoId, out var tipo) &&
                    Identificador(matriz.CuentaDebeId, out var debeMatriz) &&
                    Identificador(matriz.CuentaHaberId, out var haberMatriz) &&
                    IdentificadorOpcional(matriz.ProductoId, out var producto) &&
                    IdentificadorOpcional(matriz.SegmentoId, out var segmento))
                {
                    return Convertir(await servicio.MantenerParaServicio(comandoId,
                        new DatosReglaContable(tipo, Opcional(matriz.Componente), producto, segmento,
                            Opcional(matriz.EstadoCartera), debeMatriz, haberMatriz, desdeMatriz),
                        context.CancellationToken).ConfigureAwait(false));
                }

                break;
            case MantenerContabilidadSolicitud.ElementoOneofCase.Concepto:
                var concepto = request.Concepto;
                if (Fecha(concepto.VigenteDesde, out var desdeConcepto) &&
                    Identificador(concepto.CuentaDebeId, out var debeConcepto) &&
                    Identificador(concepto.CuentaHaberId, out var haberConcepto) &&
                    IdentificadorOpcional(concepto.ArticuloId, out var articulo))
                {
                    return Convertir(await servicio.MantenerParaServicio(comandoId,
                        new DatosConceptoContable(concepto.Codigo, concepto.Nombre, concepto.Tipo, concepto.Calculo,
                            concepto.HasPorcentajeMillonesimas ? concepto.PorcentajeMillonesimas : null,
                            debeConcepto, haberConcepto, articulo, desdeConcepto),
                        context.CancellationToken).ConfigureAwait(false));
                }

                break;
        }

        return PeticionInvalida();
    }

    public override async Task<ContabilidadRespuesta> CargarPlanCuentas(CargarPlanCuentasSolicitud request, ServerCallContext context)
    {
        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !IdentificadorOpcional(request.ResolucionId, out var resolucionId))
        {
            return PeticionInvalida();
        }

        return Convertir(await servicio.CargarPlanCuentasParaServicio(comandoId, resolucionId, request.CsvUtf8.Memory,
            context.CancellationToken).ConfigureAwait(false));
    }

    public override async Task<AsientoManualRespuesta> RegistrarAsientoManual(
        RegistrarAsientoManualSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (asientosManuales is null)
        {
            return ServicioAsientosNoDisponible();
        }

        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !IdentificadorOpcional(request.PeriodoContableId, out var periodoContableId) ||
            !Fecha(request.Fecha, out var fecha))
        {
            return PeticionAsientoInvalida();
        }

        var lineas = new List<LineaAsientoManualEntrada>(request.Lineas.Count);
        foreach (var linea in request.Lineas)
        {
            if (!Identificador(linea.CuentaContableId, out var cuentaContableId) ||
                !IdentificadorOpcional(linea.SocioId, out var socioId))
            {
                return PeticionAsientoInvalida();
            }

            lineas.Add(new LineaAsientoManualEntrada(
                cuentaContableId,
                linea.Debe?.Centavos ?? 0,
                linea.Haber?.Centavos ?? 0,
                socioId,
                Opcional(linea.Referencia)));
        }

        var respuesta = await asientosManuales.RegistrarAsiento(
            new RegistrarAsientoManualComando(
                comandoId,
                fecha,
                request.Tipo,
                request.Glosa,
                lineas,
                periodoContableId),
            context.CancellationToken).ConfigureAwait(false);

        return ConvertirAsiento(respuesta);
    }

    public override async Task<AsientoManualRespuesta> AprobarAsientoManual(
        AprobarAsientoManualSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (asientosManuales is null)
        {
            return ServicioAsientosNoDisponible();
        }

        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.AsientoId, out var asientoId) ||
            !IdentificadorOpcional(request.ArqueoId, out var arqueoId))
        {
            return PeticionAsientoInvalida();
        }

        var respuesta = await asientosManuales.AprobarAsiento(
            new AprobarAsientoManualComando(
                comandoId,
                asientoId,
                arqueoId,
                Opcional(request.JustificacionExcepcion)),
            context.CancellationToken).ConfigureAwait(false);

        return ConvertirAsiento(respuesta);
    }

    public override async Task<AsientoManualRespuesta> RechazarAsientoManual(
        RechazarAsientoManualSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (asientosManuales is null)
        {
            return ServicioAsientosNoDisponible();
        }

        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.AsientoId, out var asientoId))
        {
            return PeticionAsientoInvalida();
        }

        var respuesta = await asientosManuales.RechazarAsiento(
            new RechazarAsientoManualComando(comandoId, asientoId, request.Motivo),
            context.CancellationToken).ConfigureAwait(false);

        return ConvertirAsiento(respuesta);
    }

    public override async Task<CorreccionAsientoRespuesta> CorregirAsiento(
        CorregirAsientoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (correccionAsientos is null)
        {
            return ServicioCorreccionNoDisponible();
        }

        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.AsientoId, out var asientoId) ||
            !IdentificadorOpcional(request.PeriodoContableId, out var periodoContableId) ||
            !FechaOpcional(request.FechaReverso, out var fechaReverso))
        {
            return PeticionCorreccionInvalida();
        }

        var respuesta = await correccionAsientos.CorregirAsiento(
            new CorregirAsientoComando(
                comandoId,
                asientoId,
                request.Motivo,
                fechaReverso,
                periodoContableId,
                Opcional(request.GlosaReverso)),
            context.CancellationToken).ConfigureAwait(false);

        return ConvertirCorreccion(respuesta);
    }

    public override async Task<CorreccionAsientoRespuesta> AprobarReversoAsiento(
        AprobarReversoAsientoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (correccionAsientos is null)
        {
            return ServicioCorreccionNoDisponible();
        }

        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.AsientoId, out var asientoId))
        {
            return PeticionCorreccionInvalida();
        }

        var respuesta = await correccionAsientos.AprobarAsiento(
            new AprobarReversoAsientoComando(
                comandoId,
                asientoId,
                Opcional(request.JustificacionExcepcion)),
            context.CancellationToken).ConfigureAwait(false);

        return ConvertirCorreccion(respuesta);
    }

    public override async Task<CuadrarAuxiliaresRespuesta> CuadrarAuxiliares(
        CuadrarAuxiliaresSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (cuadreAuxiliares is null)
        {
            return ServicioCuadreNoDisponible();
        }

        if (!Fecha(request.FechaCorte, out var fechaCorte) ||
            !IdentificadorOpcional(request.PeriodoContableId, out var periodoContableId))
        {
            return PeticionCuadreInvalida();
        }

        var respuesta = await cuadreAuxiliares.CuadrarAuxiliares(
            new CuadrarAuxiliaresConsulta(fechaCorte, periodoContableId),
            context.CancellationToken).ConfigureAwait(false);

        return ConvertirCuadre(respuesta);
    }

    public override async Task<CerrarPeriodoContableRespuesta> CerrarPeriodoContable(
        CerrarPeriodoContableSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (cierrePeriodo is null)
        {
            return ServicioCierrePeriodoNoDisponible();
        }

        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.PeriodoContableId, out var periodoContableId))
        {
            return PeticionCierrePeriodoInvalida();
        }

        var respuesta = await cierrePeriodo.CerrarPeriodo(
            new CerrarPeriodoContableComando(
                comandoId,
                periodoContableId,
                Opcional(request.DirectorioRespaldo)),
            context.CancellationToken).ConfigureAwait(false);

        return ConvertirCierrePeriodo(respuesta);
    }

    public override async Task<PropuestaCierreEjercicioRespuesta> CerrarEjercicio(
        CerrarEjercicioSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (cierreEjercicio is null)
        {
            return ServicioCierreEjercicioNoDisponiblePropuesta();
        }

        if (!Identificador(request.EjercicioId, out var ejercicioId))
        {
            return PeticionPropuestaCierreEjercicioInvalida();
        }

        var baseReparto = string.IsNullOrWhiteSpace(request.BaseReparto) ? "AHORRO_PROMEDIO" : request.BaseReparto;
        var respuesta = await cierreEjercicio.CerrarEjercicio(
            new CerrarEjercicioComando(
                ejercicioId,
                baseReparto,
                request.HasPctReservaAprobadoMillonesimas ? request.PctReservaAprobadoMillonesimas : null),
            context.CancellationToken).ConfigureAwait(false);

        return ConvertirPropuestaCierreEjercicio(respuesta);
    }

    public override async Task<AprobarCierreEjercicioRespuesta> AprobarCierreEjercicio(
        AprobarCierreEjercicioSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (cierreEjercicio is null)
        {
            return ServicioCierreEjercicioNoDisponibleAprobar();
        }

        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.EjercicioId, out var ejercicioId) ||
            !IdentificadorOpcional(request.ResolucionAsambleaId, out var resolucionId) ||
            !IdentificadorOpcional(request.AuditoriaControlId, out var auditoriaId))
        {
            return PeticionAprobarCierreEjercicioInvalida();
        }

        var baseReparto = string.IsNullOrWhiteSpace(request.BaseReparto) ? "AHORRO_PROMEDIO" : request.BaseReparto;
        var respuesta = await cierreEjercicio.AprobarCierre(
            new AprobarCierreEjercicioComando(
                comandoId,
                ejercicioId,
                resolucionId,
                auditoriaId,
                baseReparto,
                request.HasPctReservaAprobadoMillonesimas ? request.PctReservaAprobadoMillonesimas : null,
                Opcional(request.DirectorioRespaldo)),
            context.CancellationToken).ConfigureAwait(false);

        return ConvertirAprobarCierreEjercicio(respuesta);
    }

    public override async Task<RolDePagosRespuesta> LiquidarRolDePagos(
        LiquidarRolDePagosSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (liquidacionRol is null)
        {
            return ServicioRolNoDisponible();
        }

        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.PeriodoContableId, out var periodoContableId))
        {
            return PeticionRolInvalida();
        }

        var ajustes = new List<AjusteConceptoNominaEntrada>(request.AjustesManuales.Count);
        foreach (var ajuste in request.AjustesManuales)
        {
            if (!Identificador(ajuste.EmpleadoId, out var empleadoId) ||
                !Identificador(ajuste.ConceptoNominaId, out var conceptoNominaId))
            {
                return PeticionRolInvalida();
            }

            ajustes.Add(new AjusteConceptoNominaEntrada(
                empleadoId,
                conceptoNominaId,
                ajuste.Valor?.Centavos ?? 0));
        }

        var respuesta = await liquidacionRol.LiquidarRol(
            new LiquidarRolComando(comandoId, periodoContableId, ajustes),
            context.CancellationToken).ConfigureAwait(false);

        return ConvertirRolDePagos(respuesta);
    }

    public override async Task<RolDePagosRespuesta> AprobarRolDePagos(
        AprobarRolDePagosSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (liquidacionRol is null)
        {
            return ServicioRolNoDisponible();
        }

        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.RolPagosId, out var rolPagosId) ||
            !IdentificadorOpcional(request.SolicitudAprobacionId, out var solicitudAprobacionId) ||
            !IdentificadorOpcional(request.TipoTransaccionId, out var tipoTransaccionId))
        {
            return PeticionRolInvalida();
        }

        var respuesta = await liquidacionRol.AprobarRol(
            new AprobarRolComando(
                comandoId,
                rolPagosId,
                solicitudAprobacionId,
                tipoTransaccionId,
                Opcional(request.Glosa)),
            context.CancellationToken).ConfigureAwait(false);

        return ConvertirRolDePagos(respuesta);
    }

    public override async Task<PresupuestoRespuesta> RegistrarPresupuesto(
        RegistrarPresupuestoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (presupuesto is null)
        {
            return ServicioPresupuestoNoDisponible();
        }

        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.EjercicioId, out var ejercicioId) ||
            !Identificador(request.ResolucionId, out var resolucionId))
        {
            return PeticionPresupuestoInvalida();
        }

        var partidas = new List<PartidaPresupuestoEntrada>(request.Partidas.Count);
        foreach (var item in request.Partidas)
        {
            if (!Identificador(item.CuentaContableId, out var cuentaContableId))
            {
                return PeticionPresupuestoInvalida();
            }

            partidas.Add(new PartidaPresupuestoEntrada(
                cuentaContableId,
                item.Mes,
                item.Valor?.Centavos ?? 0));
        }

        var respuesta = await presupuesto.RegistrarPresupuesto(
            new RegistrarPresupuestoComando(comandoId, ejercicioId, resolucionId, partidas),
            context.CancellationToken).ConfigureAwait(false);

        return ConvertirPresupuesto(respuesta);
    }

    public override async Task<PresupuestoRespuesta> ReformarPresupuesto(
        ReformarPresupuestoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (presupuesto is null)
        {
            return ServicioPresupuestoNoDisponible();
        }

        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !Identificador(request.EjercicioId, out var ejercicioId) ||
            !Identificador(request.ResolucionId, out var resolucionId) ||
            !Identificador(request.CuentaContableId, out var cuentaContableId))
        {
            return PeticionPresupuestoInvalida();
        }

        var respuesta = await presupuesto.ReformarPresupuesto(
            new ReformarPresupuestoComando(
                comandoId,
                ejercicioId,
                resolucionId,
                cuentaContableId,
                request.Mes,
                request.NuevoValor?.Centavos ?? 0,
                request.Motivo),
            context.CancellationToken).ConfigureAwait(false);

        return ConvertirPresupuesto(respuesta);
    }

    public override async Task<EjecucionPresupuestoRespuesta> ConsultarEjecucionPresupuesto(
        ConsultarEjecucionPresupuestoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (presupuesto is null)
        {
            return ServicioEjecucionPresupuestoNoDisponible();
        }

        if (!Identificador(request.EjercicioId, out var ejercicioId) ||
            !IdentificadorOpcional(request.CuentaContableId, out var cuentaContableId))
        {
            return PeticionEjecucionPresupuestoInvalida();
        }

        var respuesta = await presupuesto.ConsultarEjecucion(
            new ConsultarEjecucionPresupuestoConsulta(
                ejercicioId,
                request.HasMes ? request.Mes : null,
                cuentaContableId),
            context.CancellationToken).ConfigureAwait(false);

        return ConvertirEjecucionPresupuesto(respuesta);
    }

    private static bool Identificador(string? texto, out Guid id) => Guid.TryParseExact(texto, "D", out id) && id != Guid.Empty;

    private static bool IdentificadorOpcional(string texto, out Guid? id)
    {
        id = null;
        if (texto.Length == 0)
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

    private static bool Fecha(string valor, out DateOnly fecha) =>
        DateOnly.TryParseExact(valor, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out fecha);

    private static bool FechaOpcional(string valor, out DateOnly? fecha)
    {
        fecha = null;
        if (valor.Length == 0)
        {
            return true;
        }

        if (!Fecha(valor, out var parsed))
        {
            return false;
        }

        fecha = parsed;
        return true;
    }

    private static string? Opcional(string valor) => valor.Length == 0 ? null : valor;

    private static ContabilidadRespuesta PeticionInvalida() =>
        new()
        {
            Error = new ErrorContrato
            {
                Codigo = "E-CON-SOLICITUD",
                Mensaje = "Revise los identificadores y las fechas del comando contable.",
                Tipo = TipoErrorContrato.Funcional,
            }
        };

    private static ContabilidadRespuesta Convertir(RespuestaContableServicio resultado)
    {
        if (resultado.Rechazo is { } rechazo)
        {
            return new() { Error = Convertir(rechazo) };
        }

        var respuesta = new ContabilidadRespuesta();
        respuesta.RegistrosId.AddRange(resultado.RegistrosId.Select(id => id.ToString("D")));
        respuesta.ErroresFila.AddRange(resultado.Errores.Select(fila =>
            new ObservacionFilaPlan { Fila = fila.Fila, Error = Convertir(fila.Rechazo) }));
        if (resultado.Aprobacion is { } aprobacion)
        {
            respuesta.ResolucionId = aprobacion.ResolucionId.ToString("D");
            respuesta.ActaId = aprobacion.ActaId.ToString("D");
            respuesta.FechaAprobacion = aprobacion.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        return respuesta;
    }

    private static ErrorContrato Convertir(RechazoContable error) => new()
    {
        Codigo = error.Codigo,
        Mensaje = error.Mensaje,
        Tipo = error.EsTecnico ? TipoErrorContrato.Tecnico : TipoErrorContrato.Funcional,
    };

    private static AsientoManualRespuesta PeticionAsientoInvalida() =>
        new()
        {
            Exito = false,
            Error = new ErrorContrato
            {
                Codigo = "E-CON-SOLICITUD",
                Mensaje = "Revise los identificadores y las fechas del asiento contable manual.",
                Tipo = TipoErrorContrato.Funcional,
            },
        };

    private static AsientoManualRespuesta ServicioAsientosNoDisponible() =>
        new()
        {
            Exito = false,
            Error = new ErrorContrato
            {
                Codigo = "E-CON-SERVICIO",
                Mensaje = "El servicio de asientos manuales no se encuentra configurado.",
                Tipo = TipoErrorContrato.Tecnico,
            },
        };

    private static AsientoManualRespuesta ConvertirAsiento(RespuestaAplicacion<AsientoManualDto> resultado)
    {
        if (resultado.EsFallo)
        {
            return new AsientoManualRespuesta
            {
                Exito = false,
                Error = new ErrorContrato
                {
                    Codigo = resultado.Error.Codigo,
                    Mensaje = resultado.Error.Mensaje,
                    Tipo = resultado.Error.EsTecnico ? TipoErrorContrato.Tecnico : TipoErrorContrato.Funcional,
                },
            };
        }

        var dto = resultado.Datos!;
        var respuesta = new AsientoManualRespuesta
        {
            Exito = true,
            AsientoId = dto.AsientoId.ToString("D"),
            Numero = dto.Numero,
            PeriodoContableId = dto.PeriodoContableId.ToString("D"),
            Fecha = dto.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Tipo = dto.Tipo,
            Glosa = dto.Glosa,
            Estado = dto.Estado,
            Cuadra = dto.Cuadra,
            TotalDebe = new Dinero { Centavos = dto.TotalDebeCentavos },
            TotalHaber = new Dinero { Centavos = dto.TotalHaberCentavos },
            ElaboradoPor = dto.ElaboradoPor.ToString("D"),
            AprobadoPor = dto.AprobadoPor?.ToString("D") ?? string.Empty,
            ExcepcionSinSegundaPersona = dto.ExcepcionSinSegundaPersona,
            ArqueoId = dto.ArqueoId?.ToString("D") ?? string.Empty,
        };

        respuesta.Lineas.AddRange(dto.Lineas.Select(static l => new LineaAsientoManualRespuesta
        {
            DetalleId = l.DetalleId.ToString("D"),
            CuentaContableId = l.CuentaContableId.ToString("D"),
            SocioId = l.SocioId?.ToString("D") ?? string.Empty,
            Debe = new Dinero { Centavos = l.DebeCentavos },
            Haber = new Dinero { Centavos = l.HaberCentavos },
            Referencia = l.Referencia ?? string.Empty,
        }));

        return respuesta;
    }

    private static CorreccionAsientoRespuesta PeticionCorreccionInvalida() =>
        new()
        {
            Exito = false,
            Error = new ErrorContrato
            {
                Codigo = "E-CON-SOLICITUD",
                Mensaje = "Revise los identificadores y las fechas de la corrección de asiento contable.",
                Tipo = TipoErrorContrato.Funcional,
            },
        };

    private static CorreccionAsientoRespuesta ServicioCorreccionNoDisponible() =>
        new()
        {
            Exito = false,
            Error = new ErrorContrato
            {
                Codigo = "E-CON-SERVICIO",
                Mensaje = "El servicio de corrección de asientos no se encuentra configurado.",
                Tipo = TipoErrorContrato.Tecnico,
            },
        };

    private static CorreccionAsientoRespuesta ConvertirCorreccion(RespuestaAplicacion<CorreccionAsientoDto> resultado)
    {
        if (resultado.EsFallo)
        {
            return new CorreccionAsientoRespuesta
            {
                Exito = false,
                Error = new ErrorContrato
                {
                    Codigo = resultado.Error.Codigo,
                    Mensaje = resultado.Error.Mensaje,
                    Tipo = resultado.Error.EsTecnico ? TipoErrorContrato.Tecnico : TipoErrorContrato.Funcional,
                },
            };
        }

        var dto = resultado.Datos!;
        var respuesta = new CorreccionAsientoRespuesta
        {
            Exito = true,
            Accion = dto.Accion,
            AsientoOriginalId = dto.AsientoOriginalId.ToString("D"),
            AsientoResultanteId = dto.AsientoResultanteId.ToString("D"),
            Numero = dto.Numero,
            PeriodoContableId = dto.PeriodoContableId.ToString("D"),
            Fecha = dto.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Tipo = dto.Tipo,
            Glosa = dto.Glosa,
            Estado = dto.Estado,
            RevierteAsientoId = dto.RevierteAsientoId?.ToString("D") ?? string.Empty,
            MotivoReverso = dto.MotivoReverso ?? string.Empty,
            Cuadra = dto.Cuadra,
            TotalDebe = new Dinero { Centavos = dto.TotalDebeCentavos },
            TotalHaber = new Dinero { Centavos = dto.TotalHaberCentavos },
            ElaboradoPor = dto.ElaboradoPor.ToString("D"),
            AprobadoPor = dto.AprobadoPor?.ToString("D") ?? string.Empty,
            ExcepcionSinSegundaPersona = dto.ExcepcionSinSegundaPersona,
        };

        respuesta.Lineas.AddRange(dto.Lineas.Select(static l => new LineaAsientoManualRespuesta
        {
            DetalleId = l.DetalleId.ToString("D"),
            CuentaContableId = l.CuentaContableId.ToString("D"),
            SocioId = l.SocioId?.ToString("D") ?? string.Empty,
            Debe = new Dinero { Centavos = l.DebeCentavos },
            Haber = new Dinero { Centavos = l.HaberCentavos },
            Referencia = l.Referencia ?? string.Empty,
        }));

        return respuesta;
    }

    private static CuadrarAuxiliaresRespuesta PeticionCuadreInvalida() =>
        new()
        {
            Exito = false,
            Error = new ErrorContrato
            {
                Codigo = "E-CON-SOLICITUD",
                Mensaje = "Revise la fecha de corte y el identificador de periodo para el cuadre de auxiliares.",
                Tipo = TipoErrorContrato.Funcional,
            },
        };

    private static CuadrarAuxiliaresRespuesta ServicioCuadreNoDisponible() =>
        new()
        {
            Exito = false,
            Error = new ErrorContrato
            {
                Codigo = "E-CON-SERVICIO",
                Mensaje = "El servicio de cuadre de auxiliares no se encuentra configurado.",
                Tipo = TipoErrorContrato.Tecnico,
            },
        };

    private static CuadrarAuxiliaresRespuesta ConvertirCuadre(RespuestaAplicacion<CuadreAuxiliaresDto> resultado)
    {
        if (resultado.EsFallo)
        {
            return new CuadrarAuxiliaresRespuesta
            {
                Exito = false,
                Error = new ErrorContrato
                {
                    Codigo = resultado.Error.Codigo,
                    Mensaje = resultado.Error.Mensaje,
                    Tipo = resultado.Error.EsTecnico ? TipoErrorContrato.Tecnico : TipoErrorContrato.Funcional,
                },
            };
        }

        var dto = resultado.Datos!;
        var respuesta = new CuadrarAuxiliaresRespuesta
        {
            Exito = true,
            FechaCorte = dto.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            PeriodoContableId = dto.PeriodoContableId?.ToString("D") ?? string.Empty,
            IntegridadAprobada = dto.IntegridadAprobada,
            AuxiliaresCuadrados = dto.AuxiliaresCuadrados,
        };

        respuesta.TransaccionesSinAsiento.AddRange(dto.TransaccionesSinAsiento.Select(static t => new TransaccionSinAsientoResumen
        {
            TransaccionId = t.TransaccionId.ToString("D"),
            Comprobante = t.Comprobante,
            FechaContable = t.FechaContable.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Valor = new Dinero { Centavos = t.ValorCentavos },
            AsientoId = t.AsientoId?.ToString("D") ?? string.Empty,
            EstadoAsiento = t.EstadoAsiento ?? string.Empty,
            TotalDebeAsiento = t.TotalDebeAsientoCentavos is { } totalDebe ? new Dinero { Centavos = totalDebe } : null,
        }));

        respuesta.DiscrepanciasAhorro.AddRange(dto.DiscrepanciasAhorro.Select(static d => new DiscrepanciaSaldoAhorroResumen
        {
            CuentaAhorroId = d.CuentaAhorroId.ToString("D"),
            VersionProductoId = d.VersionProductoId.ToString("D"),
            SaldoGuardado = new Dinero { Centavos = d.SaldoGuardadoCentavos },
            SaldoMovimientos = new Dinero { Centavos = d.SaldoMovimientosCentavos },
            Diferencia = new Dinero { Centavos = d.DiferenciaCentavos },
        }));

        respuesta.Partidas.AddRange(dto.Partidas.Select(ConvertirPartidaCuadre));
        respuesta.Diferencias.AddRange(dto.Diferencias.Select(ConvertirPartidaCuadre));

        return respuesta;
    }

    private static DiferenciaCuadreAuxiliarResumen ConvertirPartidaCuadre(DiferenciaCuadreAuxiliarDto p) =>
        new()
        {
            Auxiliar = p.Auxiliar,
            CodigoCuenta = p.CodigoCuenta,
            NombreCuenta = p.NombreCuenta,
            SaldoAuxiliar = new Dinero { Centavos = p.SaldoAuxiliarCentavos },
            SaldoMayor = new Dinero { Centavos = p.SaldoMayorCentavos },
            Diferencia = new Dinero { Centavos = p.DiferenciaCentavos },
            Cuadra = p.Cuadra,
            FuenteMayor = p.FuenteMayor,
        };

    private static CerrarPeriodoContableRespuesta PeticionCierrePeriodoInvalida() =>
        new()
        {
            Exito = false,
            Error = new ErrorContrato
            {
                Codigo = "E-CON-SOLICITUD",
                Mensaje = "Revise los identificadores del comando y del periodo contable.",
                Tipo = TipoErrorContrato.Funcional,
            },
        };

    private static CerrarPeriodoContableRespuesta ServicioCierrePeriodoNoDisponible() =>
        new()
        {
            Exito = false,
            Error = new ErrorContrato
            {
                Codigo = "E-CON-SERVICIO",
                Mensaje = "El servicio de cierre de periodo contable no se encuentra configurado.",
                Tipo = TipoErrorContrato.Tecnico,
            },
        };

    private static CerrarPeriodoContableRespuesta ConvertirCierrePeriodo(
        RespuestaAplicacion<CierrePeriodoContableDto> resultado)
    {
        if (resultado.EsFallo)
        {
            return new CerrarPeriodoContableRespuesta
            {
                Exito = false,
                Error = new ErrorContrato
                {
                    Codigo = resultado.Error.Codigo,
                    Mensaje = resultado.Error.Mensaje,
                    Tipo = resultado.Error.EsTecnico ? TipoErrorContrato.Tecnico : TipoErrorContrato.Funcional,
                },
            };
        }

        var dto = resultado.Datos!;
        return new CerrarPeriodoContableRespuesta
        {
            Exito = true,
            PeriodoContableId = dto.PeriodoContableId.ToString("D"),
            EjercicioId = dto.EjercicioId.ToString("D"),
            Anio = dto.Anio,
            Mes = dto.Mes,
            FechaCorte = dto.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Estado = dto.Estado,
            CerradoPor = dto.CerradoPor.ToString("D"),
            FechaCierreUtc = dto.FechaCierreUtc.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            CantidadSaldosCongelados = dto.CantidadSaldosCongelados,
            CantidadCortesAhorroCongelados = dto.CantidadCortesAhorroCongelados,
            SiguientePeriodoContableId = dto.SiguientePeriodoContableId?.ToString("D") ?? string.Empty,
            SiguienteMes = dto.SiguienteMes ?? 0,
            RutaRespaldo = dto.RutaRespaldo,
            HuellaRespaldoSha256 = dto.HuellaRespaldoSha256,
        };
    }

    private static PropuestaCierreEjercicioRespuesta PeticionPropuestaCierreEjercicioInvalida() =>
        new()
        {
            Exito = false,
            Error = new ErrorContrato
            {
                Codigo = "E-CON-SOLICITUD",
                Mensaje = "Revise el identificador del ejercicio contable para calcular el cierre anual.",
                Tipo = TipoErrorContrato.Funcional,
            },
        };

    private static PropuestaCierreEjercicioRespuesta ServicioCierreEjercicioNoDisponiblePropuesta() =>
        new()
        {
            Exito = false,
            Error = new ErrorContrato
            {
                Codigo = "E-CON-SERVICIO",
                Mensaje = "El servicio de cierre anual de ejercicio no se encuentra configurado.",
                Tipo = TipoErrorContrato.Tecnico,
            },
        };

    private static PropuestaCierreEjercicioRespuesta ConvertirPropuestaCierreEjercicio(
        RespuestaAplicacion<PropuestaCierreEjercicioDto> resultado)
    {
        if (resultado.EsFallo)
        {
            return new PropuestaCierreEjercicioRespuesta
            {
                Exito = false,
                Error = new ErrorContrato
                {
                    Codigo = resultado.Error.Codigo,
                    Mensaje = resultado.Error.Mensaje,
                    Tipo = resultado.Error.EsTecnico ? TipoErrorContrato.Tecnico : TipoErrorContrato.Funcional,
                },
            };
        }

        var dto = resultado.Datos!;
        var respuesta = new PropuestaCierreEjercicioRespuesta
        {
            Exito = true,
            EjercicioId = dto.EjercicioId.ToString("D"),
            Anio = dto.Anio,
            Resultado = new Dinero { Centavos = dto.ResultadoCentavos },
            ExcedenteSocios = new Dinero { Centavos = dto.ExcedenteSociosCentavos },
            UtilidadTerceros = new Dinero { Centavos = dto.UtilidadTercerosCentavos },
            EsExcedente = dto.EsExcedente,
            PctReservaMinimoMillonesimas = dto.PctReservaMinimoMillonesimas,
            PctReservaAplicadoMillonesimas = dto.PctReservaAplicadoMillonesimas,
            ValorReservaLegal = new Dinero { Centavos = dto.ValorReservaLegalCentavos },
            MontoDistribuible = new Dinero { Centavos = dto.MontoDistribuibleCentavos },
            BaseReparto = dto.BaseReparto,
        };

        respuesta.Socios.AddRange(dto.Socios.Select(static s => new ExcedenteSocioResumen
        {
            SocioId = s.SocioId.ToString("D"),
            BaseSocio = new Dinero { Centavos = s.BaseSocioCentavos },
            Valor = new Dinero { Centavos = s.ValorCentavos },
        }));

        return respuesta;
    }

    private static AprobarCierreEjercicioRespuesta PeticionAprobarCierreEjercicioInvalida() =>
        new()
        {
            Exito = false,
            Error = new ErrorContrato
            {
                Codigo = "E-CON-SOLICITUD",
                Mensaje = "Revise los identificadores del comando, ejercicio y resolución de asamblea.",
                Tipo = TipoErrorContrato.Funcional,
            },
        };

    private static AprobarCierreEjercicioRespuesta ServicioCierreEjercicioNoDisponibleAprobar() =>
        new()
        {
            Exito = false,
            Error = new ErrorContrato
            {
                Codigo = "E-CON-SERVICIO",
                Mensaje = "El servicio de cierre anual de ejercicio no se encuentra configurado.",
                Tipo = TipoErrorContrato.Tecnico,
            },
        };

    private static AprobarCierreEjercicioRespuesta ConvertirAprobarCierreEjercicio(
        RespuestaAplicacion<AprobarCierreEjercicioDto> resultado)
    {
        if (resultado.EsFallo)
        {
            return new AprobarCierreEjercicioRespuesta
            {
                Exito = false,
                Error = new ErrorContrato
                {
                    Codigo = resultado.Error.Codigo,
                    Mensaje = resultado.Error.Mensaje,
                    Tipo = resultado.Error.EsTecnico ? TipoErrorContrato.Tecnico : TipoErrorContrato.Funcional,
                },
            };
        }

        var dto = resultado.Datos!;
        var respuesta = new AprobarCierreEjercicioRespuesta
        {
            Exito = true,
            CierreId = dto.CierreId.ToString("D"),
            EjercicioId = dto.EjercicioId.ToString("D"),
            Anio = dto.Anio,
            EstadoEjercicio = dto.EstadoEjercicio,
            Resultado = new Dinero { Centavos = dto.ResultadoCentavos },
            ExcedenteSocios = new Dinero { Centavos = dto.ExcedenteSociosCentavos },
            UtilidadTerceros = new Dinero { Centavos = dto.UtilidadTercerosCentavos },
            EsExcedente = dto.EsExcedente,
            ResolucionAsambleaId = dto.ResolucionAsambleaId?.ToString("D") ?? string.Empty,
            AuditoriaControlId = dto.AuditoriaControlId?.ToString("D") ?? string.Empty,
            ReservaId = dto.ReservaId?.ToString("D") ?? string.Empty,
            PctReservaMillonesimas = dto.PctReservaMillonesimas,
            ValorReservaLegal = new Dinero { Centavos = dto.ValorReservaLegalCentavos },
            AsientoCierreId = dto.AsientoCierreId?.ToString("D") ?? string.Empty,
            DistribucionId = dto.DistribucionId?.ToString("D") ?? string.Empty,
            BaseReparto = dto.BaseReparto ?? string.Empty,
            MontoDistribuido = new Dinero { Centavos = dto.MontoDistribuidoCentavos },
            SiguienteEjercicioId = dto.SiguienteEjercicioId.ToString("D"),
            SiguienteAnio = dto.SiguienteAnio,
            SiguientePrimerPeriodoId = dto.SiguientePrimerPeriodoId.ToString("D"),
            RutaRespaldo = dto.RutaRespaldo,
            HuellaRespaldoSha256 = dto.HuellaRespaldoSha256,
        };

        respuesta.Socios.AddRange(dto.Socios.Select(static s => new ExcedenteSocioResumen
        {
            SocioId = s.SocioId.ToString("D"),
            BaseSocio = new Dinero { Centavos = s.BaseSocioCentavos },
            Valor = new Dinero { Centavos = s.ValorCentavos },
        }));

        return respuesta;
    }

    private static RolDePagosRespuesta PeticionRolInvalida() =>
        new()
        {
            Exito = false,
            Error = new ErrorContrato
            {
                Codigo = "E-CON-SOLICITUD",
                Mensaje = "Revise los identificadores del comando, periodo contable y rol de pagos.",
                Tipo = TipoErrorContrato.Funcional,
            },
        };

    private static RolDePagosRespuesta ServicioRolNoDisponible() =>
        new()
        {
            Exito = false,
            Error = new ErrorContrato
            {
                Codigo = "E-CON-SERVICIO",
                Mensaje = "El servicio de liquidación de rol de pagos no se encuentra configurado.",
                Tipo = TipoErrorContrato.Tecnico,
            },
        };

    private static RolDePagosRespuesta ConvertirRolDePagos(RespuestaAplicacion<RolDePagosDto> resultado)
    {
        if (resultado.EsFallo)
        {
            return new RolDePagosRespuesta
            {
                Exito = false,
                Error = new ErrorContrato
                {
                    Codigo = resultado.Error.Codigo,
                    Mensaje = resultado.Error.Mensaje,
                    Tipo = resultado.Error.EsTecnico ? TipoErrorContrato.Tecnico : TipoErrorContrato.Funcional,
                },
            };
        }

        var dto = resultado.Datos!;
        var respuesta = new RolDePagosRespuesta
        {
            Exito = true,
            RolPagosId = dto.RolPagosId.ToString("D"),
            PeriodoContableId = dto.PeriodoContableId.ToString("D"),
            Periodo = dto.Periodo,
            Estado = dto.Estado,
            ElaboradoPor = dto.ElaboradoPor.ToString("D"),
            AprobadoPor = dto.AprobadoPor?.ToString("D") ?? string.Empty,
            AsientoId = dto.AsientoId?.ToString("D") ?? string.Empty,
            TransaccionId = dto.TransaccionId?.ToString("D") ?? string.Empty,
            NumeroAsiento = dto.NumeroAsiento ?? string.Empty,
            Comprobante = dto.Comprobante ?? string.Empty,
            TotalIngresos = new Dinero { Centavos = dto.TotalIngresosCentavos },
            TotalDescuentos = new Dinero { Centavos = dto.TotalDescuentosCentavos },
            NetoAPagar = new Dinero { Centavos = dto.NetoAPagarCentavos },
            TotalCostoPatronal = new Dinero { Centavos = dto.TotalCostoPatronalCentavos },
        };

        respuesta.Empleados.AddRange(dto.Empleados.Select(static e => new ResumenEmpleadoRolResumen
        {
            EmpleadoId = e.EmpleadoId.ToString("D"),
            Ingresos = new Dinero { Centavos = e.IngresosCentavos },
            Descuentos = new Dinero { Centavos = e.DescuentosCentavos },
            NetoAPagar = new Dinero { Centavos = e.NetoAPagarCentavos },
            AportePatronal = new Dinero { Centavos = e.AportePatronalCentavos },
            Provisiones = new Dinero { Centavos = e.ProvisionesCentavos },
            CostoPatronal = new Dinero { Centavos = e.CostoPatronalCentavos },
        }));

        respuesta.Detalles.AddRange(dto.Detalles.Select(static d => new DetalleRolPagosResumen
        {
            EmpleadoId = d.EmpleadoId.ToString("D"),
            ConceptoNominaId = d.ConceptoNominaId.ToString("D"),
            CodigoConcepto = d.CodigoConcepto,
            TipoConcepto = d.TipoConcepto,
            Base = new Dinero { Centavos = d.BaseCentavos },
            Valor = new Dinero { Centavos = d.ValorCentavos },
        }));

        return respuesta;
    }

    private static PresupuestoRespuesta PeticionPresupuestoInvalida() =>
        new()
        {
            Exito = false,
            Error = new ErrorContrato
            {
                Codigo = "E-CON-SOLICITUD",
                Mensaje = "Revise los identificadores de comando, ejercicio, resolución y cuentas del presupuesto.",
                Tipo = TipoErrorContrato.Funcional,
            },
        };

    private static PresupuestoRespuesta ServicioPresupuestoNoDisponible() =>
        new()
        {
            Exito = false,
            Error = new ErrorContrato
            {
                Codigo = "E-CON-SERVICIO",
                Mensaje = "El servicio de presupuesto no se encuentra configurado.",
                Tipo = TipoErrorContrato.Tecnico,
            },
        };

    private static PresupuestoRespuesta ConvertirPresupuesto(RespuestaAplicacion<PresupuestoRegistradoDto> resultado)
    {
        if (resultado.EsFallo)
        {
            return new PresupuestoRespuesta
            {
                Exito = false,
                Error = new ErrorContrato
                {
                    Codigo = resultado.Error.Codigo,
                    Mensaje = resultado.Error.Mensaje,
                    Tipo = resultado.Error.EsTecnico ? TipoErrorContrato.Tecnico : TipoErrorContrato.Funcional,
                },
            };
        }

        var dto = resultado.Datos!;
        var respuesta = new PresupuestoRespuesta
        {
            Exito = true,
            EjercicioId = dto.EjercicioId.ToString("D"),
            Anio = dto.Anio,
            ResolucionId = dto.ResolucionId.ToString("D"),
            TotalPresupuestado = new Dinero { Centavos = dto.TotalPresupuestadoCentavos },
        };

        respuesta.Partidas.AddRange(dto.Partidas.Select(static p => new PartidaPresupuestoResumen
        {
            PresupuestoId = p.PresupuestoId.ToString("D"),
            EjercicioId = p.EjercicioId.ToString("D"),
            CuentaContableId = p.CuentaContableId.ToString("D"),
            CodigoCuenta = p.CodigoCuenta,
            NombreCuenta = p.NombreCuenta,
            Mes = p.Mes,
            Valor = new Dinero { Centavos = p.ValorCentavos },
            ResolucionId = p.ResolucionId?.ToString("D") ?? string.Empty,
        }));

        return respuesta;
    }

    private static EjecucionPresupuestoRespuesta PeticionEjecucionPresupuestoInvalida() =>
        new()
        {
            Exito = false,
            Error = new ErrorContrato
            {
                Codigo = "E-CON-SOLICITUD",
                Mensaje = "Revise los identificadores de ejercicio y cuenta contable para consultar la ejecución.",
                Tipo = TipoErrorContrato.Funcional,
            },
        };

    private static EjecucionPresupuestoRespuesta ServicioEjecucionPresupuestoNoDisponible() =>
        new()
        {
            Exito = false,
            Error = new ErrorContrato
            {
                Codigo = "E-CON-SERVICIO",
                Mensaje = "El servicio de seguimiento presupuestario no se encuentra configurado.",
                Tipo = TipoErrorContrato.Tecnico,
            },
        };

    private static EjecucionPresupuestoRespuesta ConvertirEjecucionPresupuesto(
        RespuestaAplicacion<EjecucionPresupuestoDto> resultado)
    {
        if (resultado.EsFallo)
        {
            return new EjecucionPresupuestoRespuesta
            {
                Exito = false,
                Error = new ErrorContrato
                {
                    Codigo = resultado.Error.Codigo,
                    Mensaje = resultado.Error.Mensaje,
                    Tipo = resultado.Error.EsTecnico ? TipoErrorContrato.Tecnico : TipoErrorContrato.Funcional,
                },
            };
        }

        var dto = resultado.Datos!;
        var respuesta = new EjecucionPresupuestoRespuesta
        {
            Exito = true,
            EjercicioId = dto.EjercicioId.ToString("D"),
            Anio = dto.Anio,
            EsPreliminar = dto.EsPreliminar,
            TotalPresupuestado = new Dinero { Centavos = dto.TotalPresupuestadoCentavos },
            TotalEjecutado = new Dinero { Centavos = dto.TotalEjecutadoCentavos },
            TotalVariacion = new Dinero { Centavos = dto.TotalVariacionCentavos },
            PorcentajeEjecucionTotalMillonesimas = dto.PorcentajeEjecucionTotalMillonesimas,
        };

        respuesta.Partidas.AddRange(dto.Partidas.Select(static p => new EjecucionPartidaPresupuestoResumen
        {
            CuentaContableId = p.CuentaContableId.ToString("D"),
            CodigoCuenta = p.CodigoCuenta,
            NombreCuenta = p.NombreCuenta,
            Mes = p.Mes,
            Presupuestado = new Dinero { Centavos = p.PresupuestadoCentavos },
            Ejecutado = new Dinero { Centavos = p.EjecutadoCentavos },
            Variacion = new Dinero { Centavos = p.VariacionCentavos },
            PorcentajeEjecucionMillonesimas = p.PorcentajeEjecucionMillonesimas,
        }));

        return respuesta;
    }

    public override async Task<RegistrarNotaDebitoOCreditoRespuesta> RegistrarNotaDebitoOCredito(
        RegistrarNotaDebitoOCreditoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (notasContables is null)
        {
            return new()
            {
                Exito = false,
                Error = new ErrorContrato { Codigo = "E-CON-SERVICIO", Mensaje = "El servicio de notas de débito y crédito no está configurado.", Tipo = TipoErrorContrato.Tecnico },
            };
        }

        if (!Identificador(request.ComandoId?.Valor, out var comandoId)
            || !IdentificadorOpcional(request.CuentaAhorroId, out var cuentaId)
            || !IdentificadorOpcional(request.SolicitudAprobacionId, out var solicitudId)
            || !IdentificadorOpcional(request.AprobadoPor, out var aprobadoPor))
        {
            return new()
            {
                Exito = false,
                Error = new ErrorContrato { Codigo = "E-CON-SOLICITUD", Mensaje = "Revise los identificadores enviados para la nota contable.", Tipo = TipoErrorContrato.Funcional },
            };
        }

        var res = await notasContables.RegistrarNota(
            new RegistrarNotaContableComando(
                comandoId,
                cuentaId,
                Opcional(request.NumeroCuenta),
                request.TipoNota,
                request.Monto?.Centavos ?? 0,
                request.Motivo,
                request.DocumentoSoporte,
                solicitudId,
                aprobadoPor),
            context.CancellationToken).ConfigureAwait(false);
        if (res.EsFallo)
        {
            return new()
            {
                Exito = false,
                Error = new ErrorContrato
                {
                    Codigo = res.Error.Codigo,
                    Mensaje = res.Error.Mensaje,
                    Tipo = res.Error.EsTecnico ? TipoErrorContrato.Tecnico : TipoErrorContrato.Funcional,
                },
            };
        }

        var d = res.Datos!;
        var resp = new RegistrarNotaDebitoOCreditoRespuesta
        {
            Exito = true,
            PendienteDobleFirma = d.PendienteDobleFirma,
            SolicitudAprobacionId = d.SolicitudAprobacionId?.ToString("D") ?? string.Empty,
            IntencionFinancieraId = d.IntencionFinancieraId?.ToString("D") ?? string.Empty,
            MovimientoId = d.MovimientoId?.ToString("D") ?? string.Empty,
            TransaccionId = d.TransaccionId?.ToString("D") ?? string.Empty,
            Comprobante = d.Comprobante ?? string.Empty,
            AsientoId = d.AsientoId?.ToString("D") ?? string.Empty,
            NumeroAsiento = d.NumeroAsiento ?? string.Empty,
            CuentaAhorroId = d.CuentaAhorroId.ToString("D"),
            NumeroCuenta = d.NumeroCuenta,
            TipoNota = d.TipoNota,
            FechaContable = d.FechaContable.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Monto = new Dinero { Centavos = d.MontoCentavos },
            SaldoAnterior = new Dinero { Centavos = d.SaldoAnteriorCentavos },
            SaldoResultante = new Dinero { Centavos = d.SaldoResultanteCentavos },
            DocumentoSoporte = d.DocumentoSoporte,
            AlertaRegimenArranque = d.AlertaRegimenArranque,
        };
        resp.Alertas.AddRange(d.Alertas.Select(static a => new AlertaNotaContableContrato
        {
            Destinatario = a.Destinatario,
            Codigo = a.Codigo,
            Mensaje = a.Mensaje,
        }));
        return resp;
    }
}
