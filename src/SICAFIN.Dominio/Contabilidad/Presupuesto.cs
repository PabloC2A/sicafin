using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Gobierno;


namespace SICAFIN.Dominio.Contabilidad;

/// <summary>Estado del ciclo de vida de una partida o presupuesto anual.</summary>
public enum EstadoPresupuesto
{
    Borrador,
    Aprobado,
}

/// <summary>Resolución del órgano competente que aprueba o reforma el presupuesto.</summary>
public sealed record ResolucionAprobacionPresupuesto(
    Guid ResolucionId,
    string TipoOrgano,
    bool ConQuorum,
    int VotosFavor,
    int VotosContra)
{
    /// <summary>Valida que la resolución provenga de un órgano competente con quórum y mayoría.</summary>
    public Resultado ValidarCompetencia()
    {
        if (ResolucionId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "La resolución de aprobación del presupuesto es obligatoria.");
        }

        if (TipoOrgano is not ("DIRECTIVO" or "GOBIERNO"))
        {
            return Error.Funcional(
                "E-CON-PRESUPUESTO-ORGANO",
                "El presupuesto solo puede ser aprobado por el órgano directivo o la asamblea general.");
        }

        if (!ConQuorum)
        {
            return Error.Funcional(
                CodigosError.Gob001,
                "La sesión del órgano que aprueba el presupuesto no contó con quórum válido.");
        }

        if (VotosFavor <= VotosContra)
        {
            return Error.Funcional(
                "E-CON-PRESUPUESTO-VOTACION",
                "La resolución presupuestaria no obtuvo mayoría de votos a favor.");
        }

        return Resultado.Exito();
    }
}

/// <summary>Registro de una reforma presupuestaria versionada sobre una partida existente.</summary>
public sealed record ReformaPresupuesto(
    int Version,
    Guid ResolucionId,
    Dinero ValorAnterior,
    Dinero ValorNuevo,
    string Motivo);

/// <summary>Resultado comparativo de ejecución presupuestaria frente a contabilidad real para una partida.</summary>
public sealed record EjecucionPartidaPresupuesto(
    Guid CuentaContableId,
    string CodigoCuenta,
    string NombreCuenta,
    int Mes,
    Dinero Presupuestado,
    Dinero Ejecutado,
    Dinero Variacion,
    Tasa PorcentajeEjecucion);

/// <summary>Resumen agregado de ejecución presupuestaria del ejercicio.</summary>
public sealed record ResumenEjecucionPresupuesto(
    Guid EjercicioId,
    int Anio,
    bool EsPreliminar,
    Dinero TotalPresupuestado,
    Dinero TotalEjecutado,
    Dinero TotalVariacion,
    Tasa PorcentajeEjecucionTotal,
    IReadOnlyList<EjecucionPartidaPresupuesto> Partidas);

/// <summary>Datos de entrada validados para registrar o reformar una partida presupuestaria.</summary>
public sealed record DatosPartidaPresupuesto(
    Guid CuentaContableId,
    string CodigoCuenta,
    string NombreCuenta,
    int Mes,
    Dinero Valor);

/// <summary>
/// Entidad de partida presupuestaria mensual por cuenta contable (<c>con_presupuesto</c>, <c>SCRUM-126</c>).
/// </summary>
public sealed class PartidaPresupuesto
{
    private const long ValorMaximoCentavos = Dinero.MaximoCentavos;

    private PartidaPresupuesto(
        Guid presupuestoId,
        Guid ejercicioId,
        Guid cuentaContableId,
        string codigoCuenta,
        string nombreCuenta,
        int mes,
        Dinero valor,
        Guid? resolucionId,
        int version)
    {
        PresupuestoId = presupuestoId;
        EjercicioId = ejercicioId;
        CuentaContableId = cuentaContableId;
        CodigoCuenta = codigoCuenta;
        NombreCuenta = nombreCuenta;
        Mes = mes;
        Valor = valor;
        ResolucionId = resolucionId;
        Version = version;
    }

    /// <summary>Identificador único de la partida en <c>con_presupuesto</c>.</summary>
    public Guid PresupuestoId { get; }

    /// <summary>Identificador del ejercicio contable anual.</summary>
    public Guid EjercicioId { get; }

    /// <summary>Identificador de la cuenta contable de movimiento.</summary>
    public Guid CuentaContableId { get; }

    /// <summary>Código contable de la cuenta.</summary>
    public string CodigoCuenta { get; }

    /// <summary>Nombre descriptivo de la cuenta.</summary>
    public string NombreCuenta { get; }

    /// <summary>Mes calendario de la partida (<c>1</c> a <c>12</c>).</summary>
    public int Mes { get; }

    /// <summary>Monto presupuestado en centavos exactos.</summary>
    public Dinero Valor { get; private set; }

    /// <summary>Resolución vigente que aprobó o reformó la partida.</summary>
    public Guid? ResolucionId { get; private set; }

    /// <summary>Número de versión presupuestaria de la partida.</summary>
    public int Version { get; private set; }

    /// <summary>Estado de aprobación de la partida.</summary>
    public EstadoPresupuesto Estado => ResolucionId is not null
        ? EstadoPresupuesto.Aprobado
        : EstadoPresupuesto.Borrador;

    /// <summary>Crea una nueva partida presupuestaria aprobada por resolución competente.</summary>
    public static Resultado<PartidaPresupuesto> Crear(
        Guid ejercicioId,
        Guid cuentaContableId,
        string codigoCuenta,
        string nombreCuenta,
        int mes,
        Dinero valor,
        ResolucionAprobacionPresupuesto resolucion,
        Guid? presupuestoId = null)
    {
        ArgumentNullException.ThrowIfNull(resolucion);

        var validacionCampos = ValidarCampos(ejercicioId, cuentaContableId, codigoCuenta, nombreCuenta, mes, valor);
        if (validacionCampos.EsFallo)
        {
            return validacionCampos.Error;
        }

        var validacionResolucion = resolucion.ValidarCompetencia();
        if (validacionResolucion.EsFallo)
        {
            return validacionResolucion.Error;
        }

        var id = presupuestoId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El identificador de la partida presupuestaria no es válido.");
        }

        return new PartidaPresupuesto(
            id,
            ejercicioId,
            cuentaContableId,
            codigoCuenta.Trim(),
            nombreCuenta.Trim(),
            mes,
            valor,
            resolucion.ResolucionId,
            version: 1);
    }

    /// <summary>Rehidrata una partida presupuestaria desde persistencia.</summary>
    public static Resultado<PartidaPresupuesto> Rehidratar(
        Guid presupuestoId,
        Guid ejercicioId,
        Guid cuentaContableId,
        string codigoCuenta,
        string nombreCuenta,
        int mes,
        Dinero valor,
        Guid? resolucionId,
        int version = 1)
    {
        if (presupuestoId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El identificador de la partida presupuestaria no es válido.");
        }

        var validacionCampos = ValidarCampos(ejercicioId, cuentaContableId, codigoCuenta, nombreCuenta, mes, valor);
        if (validacionCampos.EsFallo)
        {
            return validacionCampos.Error;
        }

        if (resolucionId is { } resId && resId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El identificador de resolución no es válido.");
        }

        if (version < 1)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "La versión de la partida presupuestaria debe ser al menos 1.");
        }

        return new PartidaPresupuesto(
            presupuestoId,
            ejercicioId,
            cuentaContableId,
            codigoCuenta.Trim(),
            nombreCuenta.Trim(),
            mes,
            valor,
            resolucionId,
            version);
    }

    /// <summary>Aplica una reforma presupuestaria versionada aprobada por órgano competente.</summary>
    public Resultado<ReformaPresupuesto> Reformar(
        Dinero nuevoValor,
        ResolucionAprobacionPresupuesto resolucion,
        string motivo)
    {
        ArgumentNullException.ThrowIfNull(resolucion);

        if (nuevoValor.Centavos < 0 || nuevoValor.Centavos > ValorMaximoCentavos)
        {
            return Error.Funcional(
                "E-CON-PRESUPUESTO-VALOR",
                "El valor reformado de la partida presupuestaria debe ser mayor o igual a cero.");
        }

        if (string.IsNullOrWhiteSpace(motivo) || motivo.Trim().Length > 500)
        {
            return Error.Funcional(
                "E-CON-PRESUPUESTO-MOTIVO",
                "Indique un motivo válido de hasta 500 caracteres para la reforma presupuestaria.");
        }

        var validacionResolucion = resolucion.ValidarCompetencia();
        if (validacionResolucion.EsFallo)
        {
            return validacionResolucion.Error;
        }

        var valorAnterior = Valor;
        Version = checked(Version + 1);
        Valor = nuevoValor;
        ResolucionId = resolucion.ResolucionId;

        return new ReformaPresupuesto(
            Version,
            resolucion.ResolucionId,
            valorAnterior,
            nuevoValor,
            motivo.Trim());
    }

    /// <summary>Compara el monto presupuestado con lo ejecutado y calcula la variación y el porcentaje exacto.</summary>
    public EjecucionPartidaPresupuesto Ejecucion(Dinero ejecutado)
    {
        var variacion = Valor.Restar(ejecutado);
        var porcentaje = CalcularPorcentaje(Valor, ejecutado);
        return new EjecucionPartidaPresupuesto(
            CuentaContableId,
            CodigoCuenta,
            NombreCuenta,
            Mes,
            Valor,
            ejecutado,
            variacion,
            porcentaje);
    }

    internal static Tasa CalcularPorcentaje(Dinero presupuestado, Dinero ejecutado)
    {
        if (presupuestado.Centavos <= 0)
        {
            return Tasa.Cero;
        }

        var proporcion = (decimal)ejecutado.Centavos / presupuestado.Centavos;
        return Tasa.DeProporcion(proporcion);
    }

    private static Resultado ValidarCampos(
        Guid ejercicioId,
        Guid cuentaContableId,
        string codigoCuenta,
        string nombreCuenta,
        int mes,
        Dinero valor)
    {
        if (ejercicioId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El ejercicio contable es obligatorio.");
        }

        if (cuentaContableId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "La cuenta contable de la partida es obligatoria.");
        }

        if (string.IsNullOrWhiteSpace(codigoCuenta) || string.IsNullOrWhiteSpace(nombreCuenta))
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El código y nombre de la cuenta contable son obligatorios.");
        }

        if (mes is < 1 or > 12)
        {
            return Error.Funcional(
                "E-CON-PRESUPUESTO-MES",
                "El mes de la partida presupuestaria debe estar entre 1 y 12.");
        }

        if (valor.Centavos < 0 || valor.Centavos > ValorMaximoCentavos)
        {
            return Error.Funcional(
                "E-CON-PRESUPUESTO-VALOR",
                "El monto de la partida presupuestaria no puede ser negativo ni superar el límite permitido.");
        }

        return Resultado.Exito();
    }
}

/// <summary>
/// Agregado raíz del presupuesto anual por cuenta y mes (<c>con_presupuesto</c>, <c>SCRUM-126</c>).
/// Coordina aprobación por órgano competente, reformas versionadas y cálculo de ejecución contra contabilidad real.
/// </summary>
public sealed class Presupuesto
{
    private readonly List<PartidaPresupuesto> _partidas;
    private readonly List<ReformaPresupuesto> _reformas = [];

    private Presupuesto(
        Guid ejercicioId,
        int anio,
        bool ejercicioAbierto,
        List<PartidaPresupuesto> partidas)
    {
        EjercicioId = ejercicioId;
        Anio = anio;
        EjercicioAbierto = ejercicioAbierto;
        _partidas = partidas;
    }

    /// <summary>Identificador del ejercicio contable anual.</summary>
    public Guid EjercicioId { get; }

    /// <summary>Año calendario del ejercicio contable.</summary>
    public int Anio { get; }

    /// <summary>Indica si el ejercicio contable permanece abierto para registrar o reformar partidas.</summary>
    public bool EjercicioAbierto { get; }

    /// <summary>Partidas presupuestarias registradas para el ejercicio.</summary>
    public IReadOnlyList<PartidaPresupuesto> Partidas => _partidas.AsReadOnly();

    /// <summary>Reformas versionadas aplicadas durante la operación actual.</summary>
    public IReadOnlyList<ReformaPresupuesto> Reformas => _reformas.AsReadOnly();

    /// <summary>Suma total presupuestada del ejercicio en centavos exactos.</summary>
    public Dinero TotalPresupuestado()
    {
        var total = Dinero.Cero;
        foreach (var partida in _partidas)
        {
            total = total.Sumar(partida.Valor);
        }

        return total;
    }

    /// <summary>Construye o reconstruye el agregado presupuestario de un ejercicio contable.</summary>
    public static Resultado<Presupuesto> Cargar(
        Ejercicio ejercicio,
        IEnumerable<PartidaPresupuesto>? partidasExistentes = null)
    {
        ArgumentNullException.ThrowIfNull(ejercicio);

        var lista = partidasExistentes?.ToList() ?? [];
        var claves = new HashSet<(Guid CuentaContableId, int Mes)>();
        foreach (var partida in lista)
        {
            if (partida.EjercicioId != ejercicio.EjercicioId)
            {
                return Error.Funcional(
                    CodigosError.PersistenciaValidacion,
                    "Todas las partidas del presupuesto deben pertenecer al mismo ejercicio.");
            }

            if (!claves.Add((partida.CuentaContableId, partida.Mes)))
            {
                return Error.Funcional(
                    "E-CON-PRESUPUESTO-DUPLICADO",
                    $"Existe una partida duplicada para la cuenta {partida.CodigoCuenta} en el mes {partida.Mes}.");
            }
        }

        return new Presupuesto(
            ejercicio.EjercicioId,
            ejercicio.Anio,
            ejercicio.Estado == EstadoEjercicio.Abierto,
            lista);
    }

    /// <summary>Registra nuevas partidas presupuestarias aprobadas por resolución competente.</summary>
    public Resultado<IReadOnlyList<PartidaPresupuesto>> RegistrarPartidas(
        IReadOnlyList<DatosPartidaPresupuesto> entradas,
        ResolucionAprobacionPresupuesto resolucion)
    {
        ArgumentNullException.ThrowIfNull(entradas);
        ArgumentNullException.ThrowIfNull(resolucion);

        if (!EjercicioAbierto)
        {
            return Error.Funcional(
                CodigosError.Con015,
                "No se puede elaborar o modificar el presupuesto de un ejercicio contable cerrado.");
        }

        if (entradas.Count == 0)
        {
            return Error.Funcional(
                "E-CON-PRESUPUESTO-VACIO",
                "Debe ingresar al menos una partida presupuestaria para registrar.");
        }

        var validacionResolucion = resolucion.ValidarCompetencia();
        if (validacionResolucion.EsFallo)
        {
            return validacionResolucion.Error;
        }

        var clavesExistentes = _partidas
            .Select(static p => (p.CuentaContableId, p.Mes))
            .ToHashSet();

        var nuevas = new List<PartidaPresupuesto>(entradas.Count);
        foreach (var entrada in entradas)
        {
            if (!clavesExistentes.Add((entrada.CuentaContableId, entrada.Mes)))
            {
                return Error.Funcional(
                    "E-CON-PRESUPUESTO-DUPLICADO",
                    $"Ya existe una partida presupuestaria para la cuenta {entrada.CodigoCuenta} en el mes {entrada.Mes}; utilice una reforma presupuestaria.");
            }

            var creada = PartidaPresupuesto.Crear(
                EjercicioId,
                entrada.CuentaContableId,
                entrada.CodigoCuenta,
                entrada.NombreCuenta,
                entrada.Mes,
                entrada.Valor,
                resolucion);

            if (creada.EsFallo)
            {
                return creada.Error;
            }

            nuevas.Add(creada.Valor);
        }

        _partidas.AddRange(nuevas);
        return nuevas;
    }

    /// <summary>Reforma una partida presupuestaria existente incrementando su versión bajo resolución competente.</summary>
    public Resultado<PartidaPresupuesto> ReformarPartida(
        Guid cuentaContableId,
        int mes,
        Dinero nuevoValor,
        ResolucionAprobacionPresupuesto resolucion,
        string motivo)
    {
        ArgumentNullException.ThrowIfNull(resolucion);

        if (!EjercicioAbierto)
        {
            return Error.Funcional(
                CodigosError.Con015,
                "No se puede reformar el presupuesto de un ejercicio contable cerrado.");
        }

        var partida = _partidas.FirstOrDefault(p => p.CuentaContableId == cuentaContableId && p.Mes == mes);
        if (partida is null)
        {
            return Error.Funcional(
                "E-CON-PRESUPUESTO-NO-EXISTE",
                "No existe una partida presupuestaria registrada para la cuenta y el mes indicados.");
        }

        var reforma = partida.Reformar(nuevoValor, resolucion, motivo);
        if (reforma.EsFallo)
        {
            return reforma.Error;
        }

        _reformas.Add(reforma.Valor);
        return partida;
    }

    /// <summary>Calcula la ejecución presupuestaria comparando lo presupuestado contra la contabilidad real.</summary>
    public ResumenEjecucionPresupuesto CalcularEjecucion(
        IReadOnlyDictionary<(Guid CuentaContableId, int Mes), Dinero> ejecutadosPorCuentaYMes,
        int? mesFiltro = null,
        Guid? cuentaFiltro = null)
    {
        ArgumentNullException.ThrowIfNull(ejecutadosPorCuentaYMes);

        var detalles = new List<EjecucionPartidaPresupuesto>();
        var totalPresupuestado = Dinero.Cero;
        var totalEjecutado = Dinero.Cero;

        foreach (var partida in _partidas
            .Where(p => (!mesFiltro.HasValue || p.Mes == mesFiltro.Value) &&
                        (!cuentaFiltro.HasValue || p.CuentaContableId == cuentaFiltro.Value))
            .OrderBy(static p => p.Mes)
            .ThenBy(static p => p.CodigoCuenta, StringComparer.Ordinal))
        {
            var ejecutado = ejecutadosPorCuentaYMes.TryGetValue((partida.CuentaContableId, partida.Mes), out var valor)
                ? valor
                : Dinero.Cero;

            var ejecucion = partida.Ejecucion(ejecutado);
            detalles.Add(ejecucion);
            totalPresupuestado = totalPresupuestado.Sumar(ejecucion.Presupuestado);
            totalEjecutado = totalEjecutado.Sumar(ejecucion.Ejecutado);
        }

        var totalVariacion = totalPresupuestado.Restar(totalEjecutado);
        var porcentajeTotal = PartidaPresupuesto.CalcularPorcentaje(totalPresupuestado, totalEjecutado);

        return new ResumenEjecucionPresupuesto(
            EjercicioId,
            Anio,
            EsPreliminar: EjercicioAbierto,
            totalPresupuestado,
            totalEjecutado,
            totalVariacion,
            porcentajeTotal,
            detalles);
    }
}
