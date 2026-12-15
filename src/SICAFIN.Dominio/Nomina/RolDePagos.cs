using System.Globalization;
using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Contabilidad;


using SICAFIN.Dominio.Identidad;


namespace SICAFIN.Dominio.Nomina;

/// <summary>Estado del ciclo de vida del rol de pagos (<c>con_rol_pagos.estado</c>).</summary>
public enum EstadoRolPagos
{
    Borrador,
    Aprobado,
    Pagado,
}

/// <summary>
/// Parámetros normativos vigentes para el cálculo laboral ecuatoriano del rol de pagos,
/// leídos desde <c>reg_parametro_normativo</c>.
/// </summary>
public sealed record ParametrosNominaVigentes(
    Tasa AportePersonalIess,
    Tasa AportePatronalIess,
    Dinero SalarioBasicoUnificado,
    Tasa DecimoTercero,
    Tasa FondoReserva,
    int MesesCarenciaFondoReserva,
    Tasa ProvisionVacaciones,
    Tasa MaximoDescuentoRol);

/// <summary>Concepto de nómina vigente aplicable en la liquidación (<c>con_concepto_nomina</c>).</summary>
public sealed record ConceptoNominaVigente(
    Guid ConceptoNominaId,
    string Codigo,
    string Nombre,
    string Tipo,
    string Calculo,
    long? PorcentajeMillonesimas);

/// <summary>Valor manual o fijo informado para un empleado y concepto específico.</summary>
public sealed record AjusteManualConcepto(
    Guid EmpleadoId,
    Guid ConceptoNominaId,
    Dinero Valor);

/// <summary>Línea liquidada del detalle del rol de pagos (<c>con_rol_pagos_detalle</c>).</summary>
public sealed record DetalleRolPagos(
    Guid RolPagosId,
    Guid EmpleadoId,
    Guid ConceptoNominaId,
    string CodigoConcepto,
    string TipoConcepto,
    Dinero Base,
    Dinero Valor);

/// <summary>Resumen calculado de haberes, descuentos, neto y carga patronal por empleado.</summary>
public sealed record ResumenEmpleadoRol(
    Guid EmpleadoId,
    Dinero Ingresos,
    Dinero Descuentos,
    Dinero NetoAPagar,
    Dinero AportePatronal,
    Dinero Provisiones,
    Dinero CostoPatronal);

/// <summary>
/// Raíz de agregado <c>RolPagos</c> (<c>con_rol_pagos</c>).
/// Modela la liquidación mensual de nómina ecuatoriana en centavos exactos (<see cref="Dinero"/>) y
/// millonésimas (<see cref="Tasa"/>), la aprobación por segunda persona y el pago contabilizado.
/// </summary>
public sealed class RolPagos
{
    private const int MesesAnio = 12;

    private readonly List<DetalleRolPagos> _detalles = [];

    private RolPagos(
        Guid rolPagosId,
        Guid periodoContableId,
        string periodo,
        EstadoRolPagos estado,
        Guid elaboradoPor,
        Guid? aprobadoPor,
        Guid? asientoId,
        Guid? transaccionId,
        IEnumerable<DetalleRolPagos> detalles)
    {
        RolPagosId = rolPagosId;
        PeriodoContableId = periodoContableId;
        Periodo = periodo;
        Estado = estado;
        ElaboradoPor = elaboradoPor;
        AprobadoPor = aprobadoPor;
        AsientoId = asientoId;
        TransaccionId = transaccionId;
        _detalles.AddRange(detalles);
    }

    /// <summary>Identificador único del rol de pagos (<c>con_rol_pagos.rol_pagos_id</c>).</summary>
    public Guid RolPagosId { get; }

    /// <summary>Periodo contable mensual asociado (<c>con_rol_pagos.periodo_contable_id</c>).</summary>
    public Guid PeriodoContableId { get; }

    /// <summary>Periodo textual <c>AAAA-MM</c> (<c>con_rol_pagos.periodo</c>).</summary>
    public string Periodo { get; }

    /// <summary>Estado actual del ciclo de vida.</summary>
    public EstadoRolPagos Estado { get; private set; }

    /// <summary>Código textual de <see cref="Estado"/> para persistencia SQLite.</summary>
    public string EstadoCodigo => Estado switch
    {
        EstadoRolPagos.Borrador => "BORRADOR",
        EstadoRolPagos.Aprobado => "APROBADO",
        EstadoRolPagos.Pagado => "PAGADO",
        _ => throw new InvalidOperationException("Estado de rol de pagos no reconocido."),
    };

    /// <summary>Usuario contador que elaboró y liquidó el borrador del rol.</summary>
    public Guid ElaboradoPor { get; }

    /// <summary>Usuario distinto del elaborador que aprobó el rol.</summary>
    public Guid? AprobadoPor { get; private set; }

    /// <summary>Identificador del asiento contable aprobado vinculado al pago del rol.</summary>
    public Guid? AsientoId { get; private set; }

    /// <summary>Identificador de la transacción de tesorería vinculada al pago del rol.</summary>
    public Guid? TransaccionId { get; private set; }

    /// <summary>Líneas liquidadas de ingresos, descuentos, aportes patronales y provisiones.</summary>
    public IReadOnlyList<DetalleRolPagos> Detalles => _detalles.AsReadOnly();

    /// <summary>
    /// Crea y liquida el borrador del rol de pagos para los empleados activos del periodo,
    /// aplicando los parámetros normativos vigentes y redondeo <see cref="MidpointRounding.AwayFromZero"/>.
    /// </summary>
    public static Resultado<RolPagos> Liquidar(
        Guid rolPagosId,
        PeriodoContableContexto periodo,
        Guid elaboradoPor,
        IReadOnlyList<Empleado> empleados,
        IReadOnlyList<ConceptoNominaVigente> conceptos,
        ParametrosNominaVigentes parametros,
        IReadOnlyList<AjusteManualConcepto>? ajustesManuales = null)
    {
        ArgumentNullException.ThrowIfNull(periodo);
        ArgumentNullException.ThrowIfNull(empleados);
        ArgumentNullException.ThrowIfNull(conceptos);
        ArgumentNullException.ThrowIfNull(parametros);

        if (rolPagosId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El identificador del rol de pagos es obligatorio.");
        }

        if (!periodo.EstaAbierto)
        {
            return Error.Funcional(CodigosError.Con008, "El periodo contable no está abierto para liquidar el rol de pagos.");
        }

        if (elaboradoPor == Guid.Empty)
        {
            return Error.Funcional(CodigosError.Seg001, "Se requiere un usuario autenticado para elaborar el rol de pagos.");
        }

        var validacionParametros = ValidarParametros(parametros);
        if (validacionParametros.EsFallo)
        {
            return validacionParametros.Error;
        }

        if (periodo.Anio is < 1 or > 9999 || periodo.Mes is < 1 or > 12)
        {
            return Error.Funcional(CodigosError.Con008, "El periodo de nómina no es válido.");
        }

        var fechaInicioPeriodo = new DateOnly(periodo.Anio, periodo.Mes, 1);
        var fechaFinPeriodo = new DateOnly(periodo.Anio, periodo.Mes, DateTime.DaysInMonth(periodo.Anio, periodo.Mes));
        var empleadosActivos = empleados
            .Where(e => e.FechaIngreso <= fechaFinPeriodo && (e.FechaSalida is null || e.FechaSalida.Value >= fechaInicioPeriodo))
            .OrderBy(static e => e.FechaIngreso)
            .ThenBy(static e => e.EmpleadoId)
            .ToArray();

        if (empleadosActivos.Length == 0)
        {
            return Error.Funcional(
                "E-CON-ROL-SIN-EMPLEADOS",
                "No existen empleados activos en el periodo para liquidar el rol de pagos.");
        }

        if (conceptos.Count == 0 || !conceptos.Any(static c => string.Equals(c.Tipo, "INGRESO", StringComparison.Ordinal)))
        {
            return Error.Funcional(
                "E-CON-ROL-SIN-CONCEPTOS",
                "Deben existir conceptos de nómina vigentes de ingreso para liquidar el rol de pagos.");
        }

        var mapaAjustes = IndexarAjustes(ajustesManuales, empleadosActivos, conceptos);
        if (mapaAjustes.EsFallo)
        {
            return mapaAjustes.Error;
        }

        var detalles = new List<DetalleRolPagos>();
        foreach (var empleado in empleadosActivos)
        {
            var mesParcial = empleado.FechaIngreso > fechaInicioPeriodo || empleado.FechaSalida < fechaFinPeriodo;
            if (mesParcial && conceptos.Any(c => string.Equals(c.Codigo, "SUELDO", StringComparison.OrdinalIgnoreCase)
                && !mapaAjustes.Valor.ContainsKey((empleado.EmpleadoId, c.ConceptoNominaId))))
            {
                return Error.Funcional("E-CON-ROL-MES-PARCIAL", "Indique el sueldo proporcional del empleado para el mes parcial.");
            }

            var resultadoEmpleado = LiquidarEmpleado(
                rolPagosId,
                empleado,
                fechaFinPeriodo,
                conceptos,
                parametros,
                mapaAjustes.Valor,
                detalles);
            if (resultadoEmpleado.EsFallo)
            {
                return resultadoEmpleado.Error;
            }
        }

        if (detalles.Count == 0)
        {
            return Error.Funcional(
                "E-CON-ROL-SIN-DETALLES",
                "La liquidación del rol no produjo valores positivos para registrar.");
        }

        var codigoPeriodo = string.Create(CultureInfo.InvariantCulture, $"{periodo.Anio:D4}-{periodo.Mes:D2}");
        var rol = new RolPagos(
            rolPagosId,
            periodo.PeriodoContableId,
            codigoPeriodo,
            EstadoRolPagos.Borrador,
            elaboradoPor,
            aprobadoPor: null,
            asientoId: null,
            transaccionId: null,
            detalles);

        if (rol.NetoAPagar().Centavos <= 0)
        {
            return Error.Funcional(
                "E-CON-ROL-NETO-NEGATIVO",
                "El neto total a pagar del rol de pagos debe ser mayor a cero.");
        }

        return rol;
    }

    /// <summary>Reconstruye un agregado <see cref="RolPagos"/> desde almacenamiento confiable.</summary>
    public static RolPagos Reconstruir(
        Guid rolPagosId,
        Guid periodoContableId,
        string periodo,
        EstadoRolPagos estado,
        Guid elaboradoPor,
        Guid? aprobadoPor,
        Guid? asientoId,
        Guid? transaccionId,
        IEnumerable<DetalleRolPagos> detalles) =>
        new(
            rolPagosId,
            periodoContableId,
            periodo,
            estado,
            elaboradoPor,
            aprobadoPor,
            asientoId,
            transaccionId,
            detalles);

    /// <summary>Convierte el texto de estado persistido en <see cref="EstadoRolPagos"/>.</summary>
    public static Resultado<EstadoRolPagos> ParsearEstado(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "BORRADOR" => EstadoRolPagos.Borrador,
            "APROBADO" => EstadoRolPagos.Aprobado,
            "PAGADO" => EstadoRolPagos.Pagado,
            _ => Error.Funcional(CodigosError.Con018, "El estado del rol de pagos no es válido."),
        };

    /// <summary>Calcula el total de ingresos de todos los empleados del rol.</summary>
    public Dinero TotalIngresos() => SumarPorTipo("INGRESO");

    /// <summary>Calcula el total de descuentos aplicados en el rol.</summary>
    public Dinero TotalDescuentos() => SumarPorTipo("DESCUENTO");

    /// <summary>Calcula el neto total a pagar del rol (<c>ingresos - descuentos</c>).</summary>
    public Dinero NetoAPagar() => TotalIngresos() - TotalDescuentos();

    /// <summary>Calcula el costo patronal total (<c>APORTE_PATRONAL + PROVISION</c>).</summary>
    public Dinero TotalCostoPatronal() => SumarPorTipo("APORTE_PATRONAL") + SumarPorTipo("PROVISION");

    /// <summary>Agrupa los totales liquidados por empleado.</summary>
    public IReadOnlyList<ResumenEmpleadoRol> ResumenPorEmpleado() =>
    [
        .. _detalles
            .GroupBy(static d => d.EmpleadoId)
            .Select(static grupo =>
            {
                var ingresos = SumarGrupo(grupo, "INGRESO");
                var descuentos = SumarGrupo(grupo, "DESCUENTO");
                var aportePatronal = SumarGrupo(grupo, "APORTE_PATRONAL");
                var provisiones = SumarGrupo(grupo, "PROVISION");
                return new ResumenEmpleadoRol(
                    grupo.Key,
                    ingresos,
                    descuentos,
                    ingresos - descuentos,
                    aportePatronal,
                    provisiones,
                    aportePatronal + provisiones);
            }),
    ];

    /// <summary>Aprueba el rol de pagos exigiendo segregación de funciones respecto a quien lo elaboró.</summary>
    public Resultado Aprobar(Guid aprobadoPor)
    {
        if (Estado != EstadoRolPagos.Borrador)
        {
            return Error.Funcional(
                CodigosError.Con018,
                "Solo se puede aprobar un rol de pagos que se encuentre en estado borrador.");
        }

        if (aprobadoPor == Guid.Empty)
        {
            return Error.Funcional(CodigosError.Seg001, "Se requiere un usuario autenticado para aprobar el rol de pagos.");
        }

        if (aprobadoPor == ElaboradoPor)
        {
            return Error.Funcional(
                CodigosError.Con006,
                "El rol de pagos debe ser aprobado por un usuario distinto del que lo elaboró.");
        }

        if (NetoAPagar().Centavos <= 0)
        {
            return Error.Funcional(
                "E-CON-ROL-NETO-NEGATIVO",
                "El neto a pagar del rol debe ser mayor a cero para aprobarlo.");
        }

        Estado = EstadoRolPagos.Aprobado;
        AprobadoPor = aprobadoPor;
        return Resultado.Exito();
    }

    /// <summary>Vincula el asiento contable aprobado generado para el rol de pagos.</summary>
    public Resultado Contabilizar(Guid asientoId)
    {
        if (Estado != EstadoRolPagos.Aprobado)
        {
            return Error.Funcional(
                CodigosError.Con018,
                "El rol de pagos debe estar aprobado antes de vincular su asiento contable.");
        }

        if (asientoId == Guid.Empty)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "El identificador del asiento contable es obligatorio.");
        }

        if (AsientoId.HasValue)
        {
            return Error.Funcional(CodigosError.Con018, "El rol de pagos ya tiene un asiento vinculado.");
        }

        AsientoId = asientoId;
        return Resultado.Exito();
    }

    /// <summary>Registra la transacción de pago y marca el rol como <see cref="EstadoRolPagos.Pagado"/>.</summary>
    public Resultado Pagar(Guid transaccionId)
    {
        if (Estado != EstadoRolPagos.Aprobado)
        {
            return Error.Funcional(
                CodigosError.Con018,
                "El rol de pagos debe estar aprobado antes de marcarse como pagado.");
        }

        if (AsientoId is null || AsientoId == Guid.Empty)
        {
            return Error.Funcional(
                CodigosError.Tes005,
                "El rol de pagos requiere un asiento contable aprobado antes de pagarse.");
        }

        if (transaccionId == Guid.Empty)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "El identificador de la transacción de pago es obligatorio.");
        }

        TransaccionId = transaccionId;
        Estado = EstadoRolPagos.Pagado;
        return Resultado.Exito();
    }

    private Dinero SumarPorTipo(string tipo)
    {
        long total = 0;
        foreach (var detalle in _detalles)
        {
            if (string.Equals(detalle.TipoConcepto, tipo, StringComparison.Ordinal))
            {
                total = checked(total + detalle.Valor.Centavos);
            }
        }

        return Dinero.DeCentavos(total);
    }

    private static Dinero SumarGrupo(IGrouping<Guid, DetalleRolPagos> grupo, string tipo)
    {
        long total = 0;
        foreach (var detalle in grupo)
        {
            if (string.Equals(detalle.TipoConcepto, tipo, StringComparison.Ordinal))
            {
                total = checked(total + detalle.Valor.Centavos);
            }
        }

        return Dinero.DeCentavos(total);
    }

    private static Resultado ValidarParametros(ParametrosNominaVigentes parametros)
    {
        if (parametros.AportePersonalIess.Millonesimas < 0 ||
            parametros.AportePatronalIess.Millonesimas < 0 ||
            parametros.DecimoTercero.Millonesimas < 0 ||
            parametros.FondoReserva.Millonesimas < 0 ||
            parametros.ProvisionVacaciones.Millonesimas < 0 ||
            parametros.MaximoDescuentoRol.Millonesimas < 0 ||
            parametros.SalarioBasicoUnificado.Centavos <= 0 ||
            parametros.MesesCarenciaFondoReserva < 0)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "Los parámetros normativos de nómina vigentes contienen valores inválidos.");
        }

        return Resultado.Exito();
    }

    private static Resultado<Dictionary<(Guid EmpleadoId, Guid ConceptoId), Dinero>> IndexarAjustes(
        IReadOnlyList<AjusteManualConcepto>? ajustesManuales,
        IReadOnlyList<Empleado> empleadosActivos,
        IReadOnlyList<ConceptoNominaVigente> conceptos)
    {
        var mapa = new Dictionary<(Guid EmpleadoId, Guid ConceptoId), Dinero>();
        if (ajustesManuales is null || ajustesManuales.Count == 0)
        {
            return mapa;
        }

        var empleadosIds = empleadosActivos.Select(static e => e.EmpleadoId).ToHashSet();
        var conceptosIds = conceptos.Select(static c => c.ConceptoNominaId).ToHashSet();

        foreach (var ajuste in ajustesManuales)
        {
            if (ajuste is null || ajuste.Valor.Centavos <= 0)
            {
                return Error.Funcional(
                    CodigosError.PersistenciaValidacion,
                    "Cada ajuste de nómina debe registrar un valor positivo en centavos.");
            }

            if (!empleadosIds.Contains(ajuste.EmpleadoId) || !conceptosIds.Contains(ajuste.ConceptoNominaId))
            {
                return Error.Funcional(
                    CodigosError.PersistenciaReferencia,
                    "El ajuste manual hace referencia a un empleado o concepto de nómina no vigente.");
            }

            if (!mapa.TryAdd((ajuste.EmpleadoId, ajuste.ConceptoNominaId), ajuste.Valor))
            {
                return Error.Funcional(
                    CodigosError.PersistenciaDuplicado,
                    "Existe más de un ajuste manual para el mismo empleado y concepto de nómina.");
            }
        }

        return mapa;
    }

    private static Resultado LiquidarEmpleado(
        Guid rolPagosId,
        Empleado empleado,
        DateOnly fechaFinPeriodo,
        IReadOnlyList<ConceptoNominaVigente> conceptos,
        ParametrosNominaVigentes parametros,
        Dictionary<(Guid EmpleadoId, Guid ConceptoId), Dinero> ajustes,
        List<DetalleRolPagos> destino)
    {
        var ingresos = Dinero.Cero;
        foreach (var concepto in conceptos.Where(static c => string.Equals(c.Tipo, "INGRESO", StringComparison.Ordinal)))
        {
            var valor = CalcularIngreso(empleado, concepto, ajustes);
            if (valor.Centavos > 0)
            {
                ingresos += valor;
                destino.Add(new DetalleRolPagos(
                    rolPagosId,
                    empleado.EmpleadoId,
                    concepto.ConceptoNominaId,
                    concepto.Codigo,
                    concepto.Tipo,
                    empleado.SueldoMensual,
                    valor));
            }
        }

        if (ingresos.Centavos <= 0)
        {
            return Error.Funcional(
                "E-CON-ROL-SUELDO-CERO",
                "Cada empleado activo incluido en el rol de pagos debe registrar ingresos positivos.");
        }

        var descuentosIess = Dinero.Cero;
        var descuentosVoluntarios = Dinero.Cero;
        foreach (var concepto in conceptos.Where(static c => string.Equals(c.Tipo, "DESCUENTO", StringComparison.Ordinal)))
        {
            var (baseCalculo, valor, esAporteIess) = CalcularDescuento(empleado, ingresos, concepto, parametros, ajustes);
            if (valor.Centavos > 0)
            {
                if (esAporteIess)
                {
                    descuentosIess += valor;
                }
                else
                {
                    descuentosVoluntarios += valor;
                }

                destino.Add(new DetalleRolPagos(
                    rolPagosId,
                    empleado.EmpleadoId,
                    concepto.ConceptoNominaId,
                    concepto.Codigo,
                    concepto.Tipo,
                    baseCalculo,
                    valor));
            }
        }

        var topeDescuentoVoluntario = ingresos.AplicarTasa(parametros.MaximoDescuentoRol);
        if (descuentosVoluntarios > topeDescuentoVoluntario)
        {
            return Error.Funcional(
                "E-CON-ROL-TOPE-DESCUENTO",
                "Los descuentos aplicados al empleado superan el porcentaje máximo normativo permitido en rol de pagos.");
        }

        if (descuentosIess + descuentosVoluntarios > ingresos)
        {
            return Error.Funcional(
                "E-CON-ROL-NETO-NEGATIVO",
                "Los descuentos totales superan los ingresos del empleado en el rol de pagos.");
        }

        foreach (var concepto in conceptos.Where(static c =>
            string.Equals(c.Tipo, "APORTE_PATRONAL", StringComparison.Ordinal) ||
            string.Equals(c.Tipo, "PROVISION", StringComparison.Ordinal)))
        {
            var (baseCalculo, valor) = CalcularCargaPatronal(
                empleado,
                ingresos,
                fechaFinPeriodo,
                concepto,
                parametros,
                ajustes);
            if (valor.Centavos > 0)
            {
                destino.Add(new DetalleRolPagos(
                    rolPagosId,
                    empleado.EmpleadoId,
                    concepto.ConceptoNominaId,
                    concepto.Codigo,
                    concepto.Tipo,
                    baseCalculo,
                    valor));
            }
        }

        return Resultado.Exito();
    }

    private static Dinero CalcularIngreso(
        Empleado empleado,
        ConceptoNominaVigente concepto,
        Dictionary<(Guid EmpleadoId, Guid ConceptoId), Dinero> ajustes)
    {
        if (ajustes.TryGetValue((empleado.EmpleadoId, concepto.ConceptoNominaId), out var manual))
        {
            return manual;
        }

        if (string.Equals(concepto.Codigo, "SUELDO", StringComparison.OrdinalIgnoreCase))
        {
            return empleado.SueldoMensual;
        }

        return string.Equals(concepto.Calculo, "PORCENTAJE", StringComparison.Ordinal) &&
               concepto.PorcentajeMillonesimas is { } pct
            ? empleado.SueldoMensual.AplicarTasa(Tasa.DeMillonesimas(pct))
            : Dinero.Cero;
    }

    private static (Dinero Base, Dinero Valor, bool EsAporteIess) CalcularDescuento(
        Empleado empleado,
        Dinero baseIngresos,
        ConceptoNominaVigente concepto,
        ParametrosNominaVigentes parametros,
        Dictionary<(Guid EmpleadoId, Guid ConceptoId), Dinero> ajustes)
    {
        if (string.Equals(concepto.Codigo, "APORTE_PERSONAL_IESS", StringComparison.OrdinalIgnoreCase))
        {
            var valorIess = empleado.AfiliadoIess
                ? baseIngresos.AplicarTasa(parametros.AportePersonalIess)
                : Dinero.Cero;
            return (baseIngresos, valorIess, true);
        }

        if (ajustes.TryGetValue((empleado.EmpleadoId, concepto.ConceptoNominaId), out var manual))
        {
            return (baseIngresos, manual, false);
        }

        if (string.Equals(concepto.Calculo, "PORCENTAJE", StringComparison.Ordinal) &&
            concepto.PorcentajeMillonesimas is { } pct)
        {
            return (baseIngresos, baseIngresos.AplicarTasa(Tasa.DeMillonesimas(pct)), false);
        }

        return (baseIngresos, Dinero.Cero, false);
    }

    private static (Dinero Base, Dinero Valor) CalcularCargaPatronal(
        Empleado empleado,
        Dinero baseIngresos,
        DateOnly fechaFinPeriodo,
        ConceptoNominaVigente concepto,
        ParametrosNominaVigentes parametros,
        Dictionary<(Guid EmpleadoId, Guid ConceptoId), Dinero> ajustes)
    {
        var codigo = concepto.Codigo.Trim().ToUpperInvariant();
        switch (codigo)
        {
            case "APORTE_PATRONAL_IESS":
                return (
                    baseIngresos,
                    empleado.AfiliadoIess
                        ? baseIngresos.AplicarTasa(parametros.AportePatronalIess)
                        : Dinero.Cero);

            case "DECIMO_TERCERO":
                return (baseIngresos, baseIngresos.AplicarTasa(parametros.DecimoTercero));

            case "DECIMO_CUARTO":
                return (parametros.SalarioBasicoUnificado, parametros.SalarioBasicoUnificado.Dividir(MesesAnio));

            case "FONDO_RESERVA":
                var cumpleCarencia = empleado.AfiliadoIess &&
                    empleado.FechaIngreso.AddMonths(parametros.MesesCarenciaFondoReserva) <= fechaFinPeriodo;
                return (
                    baseIngresos,
                    cumpleCarencia
                        ? baseIngresos.AplicarTasa(parametros.FondoReserva)
                        : Dinero.Cero);

            case "PROVISION_VACACIONES":
                return (baseIngresos, baseIngresos.AplicarTasa(parametros.ProvisionVacaciones));

            default:
                if (ajustes.TryGetValue((empleado.EmpleadoId, concepto.ConceptoNominaId), out var manual))
                {
                    return (baseIngresos, manual);
                }

                if (string.Equals(concepto.Calculo, "PORCENTAJE", StringComparison.Ordinal) &&
                    concepto.PorcentajeMillonesimas is { } pct)
                {
                    return (baseIngresos, baseIngresos.AplicarTasa(Tasa.DeMillonesimas(pct)));
                }

                return (baseIngresos, Dinero.Cero);
        }
    }
}
