using System.Globalization;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Institucion;
using SICAFIN.Dominio.Nomina;


namespace SICAFIN.Aplicacion.Contabilidad;

/// <summary>Valor manual o fijo informado para un empleado y concepto en la liquidación del rol.</summary>
public sealed record AjusteConceptoNominaEntrada(
    Guid EmpleadoId,
    Guid ConceptoNominaId,
    long ValorCentavos);

/// <summary>Comando idempotente para crear y liquidar el borrador del rol de pagos mensual.</summary>
public sealed record LiquidarRolComando(
    Guid ComandoId,
    Guid PeriodoContableId,
    IReadOnlyList<AjusteConceptoNominaEntrada>? AjustesManuales = null);

/// <summary>Comando idempotente para aprobar, contabilizar y pagar un rol de pagos en borrador.</summary>
public sealed record AprobarRolComando(
    Guid ComandoId,
    Guid RolPagosId,
    Guid? SolicitudAprobacionId = null,
    Guid? TipoTransaccionId = null,
    string? Glosa = null);

/// <summary>Proyección libre de dominio de una línea liquidada del rol de pagos.</summary>
public sealed record DetalleRolPagosDto(
    Guid EmpleadoId,
    Guid ConceptoNominaId,
    string CodigoConcepto,
    string TipoConcepto,
    long BaseCentavos,
    long ValorCentavos);

/// <summary>Resumen calculado por empleado en el rol de pagos (solo tipos primitivos).</summary>
public sealed record ResumenEmpleadoRolDto(
    Guid EmpleadoId,
    long IngresosCentavos,
    long DescuentosCentavos,
    long NetoAPagarCentavos,
    long AportePatronalCentavos,
    long ProvisionesCentavos,
    long CostoPatronalCentavos);

/// <summary>Proyección devuelta y persistida para idempotencia de liquidación y pago del rol.</summary>
public sealed record RolDePagosDto(
    Guid RolPagosId,
    Guid PeriodoContableId,
    string Periodo,
    string Estado,
    Guid ElaboradoPor,
    Guid? AprobadoPor,
    Guid? AsientoId,
    Guid? TransaccionId,
    string? NumeroAsiento,
    string? Comprobante,
    long TotalIngresosCentavos,
    long TotalDescuentosCentavos,
    long NetoAPagarCentavos,
    long TotalCostoPatronalCentavos,
    IReadOnlyList<ResumenEmpleadoRolDto> Empleados,
    IReadOnlyList<DetalleRolPagosDto> Detalles);

/// <summary>
/// Caso de uso Liquidar rol de pagos:
/// liquida la nómina ecuatoriana mensual con parámetros vigentes vía <see cref="IParametrosVigentes"/>,
/// exige aprobación por segunda persona distinta del elaborador, aplica control de doble firma <c>R-03</c>
/// y contabiliza el pago atómicamente mediante <see cref="Contabilizar"/> en una misma unidad de trabajo.
/// </summary>
public sealed class ServicioLiquidarRolDePagos(
    EjecutorComandoIdempotente ejecutor,
    IRolPagosRepositorio roles,
    IParametrosVigentes parametros,
    Contabilizar contabilizar,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    EvaluadorCapacidadInstitucional evaluadorCapacidades)
{
    /// <summary>Permiso requerido para liquidar, aprobar y contabilizar el rol de pagos.</summary>
    public const string PermisoLiquidarRolDePagos = PermisosSistema.ContabilidadNomina;

    /// <summary>Identificador por defecto del tipo de transacción <c>ORDEN_PAGO</c> habilitado en tesorería.</summary>
    public static readonly Guid TipoOrdenPagoPorDefectoId = Guid.Parse("2ad3fbf2-a982-51b0-8e8a-5756c50519c3");

    private const string TablaRolPagos = "con_rol_pagos";

    /// <summary>Paso 1-3 del flujo: genera y liquida el borrador del rol de pagos del periodo.</summary>
    public async Task<RespuestaAplicacion<RolDePagosDto>> LiquidarRol(
        LiquidarRolComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var capacidad = await evaluadorCapacidades.ExigirOperacionPermitida(CodigosCapacidad.Nomina, ct).ConfigureAwait(false);
        if (capacidad.EsFallo)
        {
            return RespuestaAplicacion.Desde(Resultado<RolDePagosDto>.Fallo(capacidad.Error));
        }

        if (!TryObtenerActorAutenticado(out var actorId))
        {
            return RespuestaAplicacion.Fallo<RolDePagosDto>(
                "E-SEG-SESION",
                "Debe iniciar sesión para liquidar el rol de pagos.");
        }

        return await ejecutor.EjecutarParaServicio(new EstrategiaLiquidar(this, comando, actorId), ct).ConfigureAwait(false);
    }

    /// <summary>Paso 4-6 del flujo: aprueba por segunda persona, contabiliza y paga el rol de pagos.</summary>
    public async Task<RespuestaAplicacion<RolDePagosDto>> AprobarRol(
        AprobarRolComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var capacidad = await evaluadorCapacidades.ExigirOperacionPermitida(CodigosCapacidad.Nomina, ct).ConfigureAwait(false);
        if (capacidad.EsFallo)
        {
            return RespuestaAplicacion.Desde(Resultado<RolDePagosDto>.Fallo(capacidad.Error));
        }

        if (!TryObtenerActorAutenticado(out var actorId))
        {
            return RespuestaAplicacion.Fallo<RolDePagosDto>(
                "E-SEG-SESION",
                "Debe iniciar sesión para aprobar y pagar el rol de pagos.");
        }

        return await ejecutor.EjecutarParaServicio(new EstrategiaAprobar(this, comando, actorId), ct).ConfigureAwait(false);
    }

    private bool TryObtenerActorAutenticado(out Guid actorId)
    {
        if (sesion.Autenticada &&
            !sesion.EsSistema &&
            sesion.UsuarioId is { } id &&
            id != Guid.Empty &&
            sesion.SesionId is { } sesionId &&
            sesionId != Guid.Empty)
        {
            actorId = id;
            return true;
        }

        actorId = Guid.Empty;
        return false;
    }

    private async Task<Resultado> AutorizarContadorAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        return PoliticaAutorizacion
            .PermisoEfectivo(
                PermisoLiquidarRolDePagos,
                "Se requiere el permiso vigente para liquidar el rol de pagos.")
            .Evaluar(rolesYPermisos);
    }

    private async Task<Resultado<SalidaComando<RolDePagosDto>>> EjecutarLiquidacionAsync(
        ITransaccionUnidadDeTrabajo tx,
        LiquidarRolComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        if (comando.PeriodoContableId == Guid.Empty)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "Seleccione un periodo contable válido para liquidar el rol de pagos.");
        }

        var periodo = await roles.ObtenerPeriodoPorId(tx, comando.PeriodoContableId, ct).ConfigureAwait(false);
        if (periodo is null)
        {
            return Error.Funcional(
                CodigosError.Con008,
                "El periodo contable indicado no existe.");
        }

        if (!periodo.EstaAbierto)
        {
            return Error.Funcional(
                CodigosError.Con008,
                "El periodo contable no está abierto para liquidar el rol de pagos.");
        }

        var codigoPeriodo = string.Create(CultureInfo.InvariantCulture, $"{periodo.Anio:D4}-{periodo.Mes:D2}");
        if (await roles.ExisteRolEnPeriodo(tx, codigoPeriodo, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                CodigosError.PersistenciaDuplicado,
                $"Ya existe un rol de pagos registrado para el periodo {codigoPeriodo}.");
        }

        var fechaInicioPeriodo = new DateOnly(periodo.Anio, periodo.Mes, 1);
        var fechaFinPeriodo = new DateOnly(periodo.Anio, periodo.Mes, DateTime.DaysInMonth(periodo.Anio, periodo.Mes));
        var fechaOperativa = await roles.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        var fechaEvaluacion = fechaOperativa ?? fechaFinPeriodo;

        var parametrosNomina = await CargarParametrosVigentesAsync(fechaEvaluacion, ct).ConfigureAwait(false);
        if (parametrosNomina.EsFallo)
        {
            return parametrosNomina.Error;
        }

        var empleados = await roles
            .ListarEmpleadosActivosEnPeriodo(tx, fechaInicioPeriodo, fechaFinPeriodo, ct)
            .ConfigureAwait(false);

        var conceptos = await roles
            .ListarConceptosNominaVigentes(tx, fechaEvaluacion, ct)
            .ConfigureAwait(false);

        var ajustes = comando.AjustesManuales?
            .Select(static a => new AjusteManualConcepto(
                a.EmpleadoId,
                a.ConceptoNominaId,
                Dinero.DeCentavos(a.ValorCentavos)))
            .ToArray();

        var liquidacion = RolPagos.Liquidar(
            Guid.CreateVersion7(),
            periodo,
            actorId,
            empleados,
            conceptos,
            parametrosNomina.Valor,
            ajustes);

        if (liquidacion.EsFallo)
        {
            return liquidacion.Error;
        }

        var rol = liquidacion.Valor;
        await roles.InsertarBorradorYDetalles(tx, rol, ct).ConfigureAwait(false);

        return new SalidaComando<RolDePagosDto>(
            rol.RolPagosId.ToString("D", CultureInfo.InvariantCulture),
            Proyectar(rol, numeroAsiento: null, comprobante: null));
    }

    private async Task<Resultado<SalidaComando<RolDePagosDto>>> EjecutarAprobacionYPagoAsync(
        ITransaccionUnidadDeTrabajo tx,
        AprobarRolComando comando,
        Guid actorId,
        CancellationToken ct)
    {
        if (comando.RolPagosId == Guid.Empty)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "Seleccione un rol de pagos válido para aprobar.");
        }

        if (comando.TipoTransaccionId is { } tipoIdExplicito && tipoIdExplicito == Guid.Empty)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "El identificador del tipo de transacción no es válido.");
        }

        if (comando.SolicitudAprobacionId is { } solicitudIdExplicita && solicitudIdExplicita == Guid.Empty)
        {
            return Error.Funcional(
                CodigosError.Tes013,
                "El identificador de la solicitud de aprobación no es válido.");
        }

        var rol = await roles.ObtenerPorId(tx, comando.RolPagosId, ct).ConfigureAwait(false);
        if (rol is null)
        {
            return Error.Funcional(
                "E-CON-ROL-NO-ENCONTRADO",
                "El rol de pagos indicado no existe.");
        }

        var aprobacion = rol.Aprobar(actorId);
        if (aprobacion.EsFallo)
        {
            return aprobacion.Error;
        }

        await roles.ActualizarAprobacion(tx, rol, ct).ConfigureAwait(false);

        var tipoTransaccionId = comando.TipoTransaccionId ?? TipoOrdenPagoPorDefectoId;
        var glosa = string.IsNullOrWhiteSpace(comando.Glosa)
            ? $"Liquidación y pago del rol de pagos del periodo {rol.Periodo}"
            : comando.Glosa.Trim();

        var solicitudContab = new SolicitudContabilizacion(
            TipoId: tipoTransaccionId,
            Valor: rol.NetoAPagar(),
            Glosa: glosa,
            DocumentoSoporte: $"ROL-{rol.Periodo}",
            SolicitudAprobacionId: comando.SolicitudAprobacionId);

        var contab = await contabilizar.EjecutarEnTransaccion(tx, solicitudContab, ct).ConfigureAwait(false);
        if (contab.EsFallo)
        {
            return contab.Error;
        }

        var vincularAsiento = rol.Contabilizar(contab.Valor.AsientoId);
        if (vincularAsiento.EsFallo)
        {
            return vincularAsiento.Error;
        }

        var marcarPagado = rol.Pagar(contab.Valor.TransaccionId);
        if (marcarPagado.EsFallo)
        {
            return marcarPagado.Error;
        }

        await roles.ActualizarPago(tx, rol, ct).ConfigureAwait(false);

        return new SalidaComando<RolDePagosDto>(
            rol.RolPagosId.ToString("D", CultureInfo.InvariantCulture),
            Proyectar(rol, contab.Valor.NumeroAsiento, contab.Valor.Comprobante));
    }

    private async Task<Resultado<ParametrosNominaVigentes>> CargarParametrosVigentesAsync(
        DateOnly fecha,
        CancellationToken ct)
    {
        var aportePersonal = await LeerTasaObligatoriaAsync(
            () => parametros.IessAportePersonalPct(fecha, ct),
            "IESS_APORTE_PERSONAL_PCT").ConfigureAwait(false);
        if (aportePersonal.EsFallo)
        {
            return aportePersonal.Error;
        }

        var aportePatronal = await LeerTasaObligatoriaAsync(
            () => parametros.IessAportePatronalPct(fecha, ct),
            "IESS_APORTE_PATRONAL_PCT").ConfigureAwait(false);
        if (aportePatronal.EsFallo)
        {
            return aportePatronal.Error;
        }

        var sbuRes = await parametros.SalarioBasicoUnificado(fecha, ct).ConfigureAwait(false);
        if (sbuRes.EsFallo)
        {
            return sbuRes.Error;
        }

        if (sbuRes.Valor is not { } sbu)
        {
            return ErrorParametroFaltante("SALARIO_BASICO_UNIFICADO");
        }

        var decimoTercero = await LeerTasaObligatoriaAsync(
            () => parametros.DecimoTerceroPct(fecha, ct),
            "DECIMO_TERCERO_PCT").ConfigureAwait(false);
        if (decimoTercero.EsFallo)
        {
            return decimoTercero.Error;
        }

        var fondoReserva = await LeerTasaObligatoriaAsync(
            () => parametros.FondoReservaPct(fecha, ct),
            "FONDO_RESERVA_PCT").ConfigureAwait(false);
        if (fondoReserva.EsFallo)
        {
            return fondoReserva.Error;
        }

        var carenciaRes = await parametros.MesesCarenciaFondoReserva(fecha, ct).ConfigureAwait(false);
        if (carenciaRes.EsFallo)
        {
            return carenciaRes.Error;
        }

        if (carenciaRes.Valor is not { } mesesCarencia)
        {
            return ErrorParametroFaltante("MESES_CARENCIA_FONDO_RESERVA");
        }

        var vacaciones = await LeerTasaObligatoriaAsync(
            () => parametros.ProvisionVacacionesPct(fecha, ct),
            "PROVISION_VACACIONES_PCT").ConfigureAwait(false);
        if (vacaciones.EsFallo)
        {
            return vacaciones.Error;
        }

        var maxDescuento = await LeerTasaObligatoriaAsync(
            () => parametros.PctMaxDescuentoRol(fecha, ct),
            "PCT_MAX_DESCUENTO_ROL").ConfigureAwait(false);
        if (maxDescuento.EsFallo)
        {
            return maxDescuento.Error;
        }

        return new ParametrosNominaVigentes(
            aportePersonal.Valor,
            aportePatronal.Valor,
            sbu,
            decimoTercero.Valor,
            fondoReserva.Valor,
            mesesCarencia,
            vacaciones.Valor,
            maxDescuento.Valor);
    }

    private static async Task<Resultado<Tasa>> LeerTasaObligatoriaAsync(
        Func<Task<Resultado<Tasa?>>> lector,
        string codigoParametro)
    {
        var resultado = await lector().ConfigureAwait(false);
        if (resultado.EsFallo)
        {
            return resultado.Error;
        }

        return resultado.Valor is { } valor
            ? valor
            : ErrorParametroFaltante(codigoParametro);
    }

    private static Error ErrorParametroFaltante(string codigoParametro) =>
        Error.Funcional(
            "E-REG-PARAMETRO-FALTANTE",
            $"No existe el parámetro normativo vigente {codigoParametro} para la fecha de liquidación.");

    private static RolDePagosDto Proyectar(RolPagos rol, string? numeroAsiento, string? comprobante) =>
        new(
            rol.RolPagosId,
            rol.PeriodoContableId,
            rol.Periodo,
            rol.EstadoCodigo,
            rol.ElaboradoPor,
            rol.AprobadoPor,
            rol.AsientoId,
            rol.TransaccionId,
            numeroAsiento,
            comprobante,
            rol.TotalIngresos().Centavos,
            rol.TotalDescuentos().Centavos,
            rol.NetoAPagar().Centavos,
            rol.TotalCostoPatronal().Centavos,
            [
                .. rol.ResumenPorEmpleado().Select(static e => new ResumenEmpleadoRolDto(
                    e.EmpleadoId,
                    e.Ingresos.Centavos,
                    e.Descuentos.Centavos,
                    e.NetoAPagar.Centavos,
                    e.AportePatronal.Centavos,
                    e.Provisiones.Centavos,
                    e.CostoPatronal.Centavos)),
            ],
            [
                .. rol.Detalles.Select(static d => new DetalleRolPagosDto(
                    d.EmpleadoId,
                    d.ConceptoNominaId,
                    d.CodigoConcepto,
                    d.TipoConcepto,
                    d.Base.Centavos,
                    d.Valor.Centavos)),
            ]);

    private sealed class EstrategiaLiquidar(
        ServicioLiquidarRolDePagos servicio,
        LiquidarRolComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<RolDePagosDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => "D8.LiquidarRolDePagos";

        public string EntidadTabla => TablaRolPagos;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarContadorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<RolDePagosDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarLiquidacionAsync(transaccion, comando, actorId, ct);
    }

    private sealed class EstrategiaAprobar(
        ServicioLiquidarRolDePagos servicio,
        AprobarRolComando comando,
        Guid actorId) : IEstrategiaComandoIdempotente<RolDePagosDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => "D8.AprobarRolDePagos";

        public string EntidadTabla => TablaRolPagos;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarContadorAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<RolDePagosDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarAprobacionYPagoAsync(transaccion, comando, actorId, ct);
    }
}
