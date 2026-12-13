using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.RiesgoCrediticio;

/// <summary>Estados de la máquina de estados del informe de calificación.</summary>
public enum EstadoInformeCalificacion
{
    Borrador,
    Aprobado,
    Presentado,
}

/// <summary>Renglón inmutable del informe trimestral de calificación (<c>cre_informe_calificacion_linea</c>).</summary>
public sealed record LineaInformeCalificacion(
    int Renglon,
    string TipoActivo,
    Guid? SegmentoId,
    string? Categoria,
    string Agrupacion,
    Dinero Saldo,
    Dinero ProvisionRequerida,
    Dinero ProvisionMinima,
    Dinero ProvisionConstituida,
    Dinero AjusteRequerido,
    Dinero Diferencia);

/// <summary>
/// Raíz de agregado del informe trimestral de calificación de activos de riesgo
/// (<c>cre_informe_calificacion</c>).
/// </summary>
public sealed class InformeCalificacion
{
    public const string AgrupacionCategoria = "CATEGORIA";
    public const string AgrupacionGarantiaAutoliquidable = "GARANTIA_AUTOLIQUIDABLE";
    public const string AgrupacionGarantiaHipotecaria = "GARANTIA_HIPOTECARIA";
    public const string AgrupacionMasDe1080Dias = "MAS_DE_1080_DIAS";

    private readonly List<LineaInformeCalificacion> _renglones = [];

    private InformeCalificacion(
        Guid informeCalificacionId,
        Guid periodoContableId,
        DateOnly fechaCorte,
        Guid elaboradoPor,
        EstadoInformeCalificacion estado,
        Guid? firmadoRepresentante,
        Guid? resolucionDirectivoId,
        Guid? resolucionControlId,
        Guid? archivoId,
        Guid? asientoId,
        DateOnly? fechaPresentacion,
        string? recomendaciones,
        IEnumerable<LineaInformeCalificacion> renglones)
    {
        InformeCalificacionId = informeCalificacionId;
        PeriodoContableId = periodoContableId;
        FechaCorte = fechaCorte;
        ElaboradoPor = elaboradoPor;
        Estado = estado;
        FirmadoRepresentante = firmadoRepresentante;
        ResolucionDirectivoId = resolucionDirectivoId;
        ResolucionControlId = resolucionControlId;
        ArchivoId = archivoId;
        AsientoId = asientoId;
        FechaPresentacion = fechaPresentacion;
        Recomendaciones = recomendaciones;
        _renglones.AddRange(renglones);
    }

    public Guid InformeCalificacionId { get; }
    public Guid PeriodoContableId { get; }
    public DateOnly FechaCorte { get; }
    public Guid ElaboradoPor { get; }
    public EstadoInformeCalificacion Estado { get; private set; }
    public Guid? FirmadoRepresentante { get; private set; }
    public Guid? ResolucionDirectivoId { get; private set; }
    public Guid? ResolucionControlId { get; private set; }
    public Guid? ArchivoId { get; private set; }
    public Guid? AsientoId { get; private set; }
    public DateOnly? FechaPresentacion { get; private set; }
    public string? Recomendaciones { get; private set; }
    public IReadOnlyList<LineaInformeCalificacion> Renglones => _renglones.AsReadOnly();

    /// <summary>Suma de los ajustes requeridos de todos los renglones sin compensar excedentes.</summary>
    public Dinero TotalAjusteRequerido =>
        Dinero.DeCentavos(_renglones.Aggregate(0L, static (acc, r) => checked(acc + r.AjusteRequerido.Centavos)));

    /// <summary>Crea un nuevo informe trimestral en estado <c>BORRADOR</c> (<c>E-CRE-010</c>).</summary>
    public static Resultado<InformeCalificacion> CrearBorrador(
        Guid periodoContableId,
        DateOnly fechaCorte,
        Guid elaboradoPor,
        Guid? informeCalificacionId = null)
    {
        if (periodoContableId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El periodo contable es obligatorio.");
        }

        if (!MotorCalificacion.EsFinDeTrimestre(fechaCorte))
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "La fecha de corte del informe debe corresponder a fin de trimestre (03-31, 06-30, 09-30 o 12-31).");
        }

        if (elaboradoPor == Guid.Empty)
        {
            return Error.Funcional(CodigosError.Seg001, "El usuario elaborador del informe es obligatorio.");
        }

        var id = informeCalificacionId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El identificador del informe no es válido.");
        }

        return new InformeCalificacion(
            id,
            periodoContableId,
            fechaCorte,
            elaboradoPor,
            EstadoInformeCalificacion.Borrador,
            firmadoRepresentante: null,
            resolucionDirectivoId: null,
            resolucionControlId: null,
            archivoId: null,
            asientoId: null,
            fechaPresentacion: null,
            recomendaciones: null,
            renglones: []);
    }

    /// <summary>Rehidrata un informe persistido con sus renglones.</summary>
    public static InformeCalificacion Rehidratar(
        Guid informeCalificacionId,
        Guid periodoContableId,
        DateOnly fechaCorte,
        Guid elaboradoPor,
        EstadoInformeCalificacion estado,
        Guid? firmadoRepresentante,
        Guid? resolucionDirectivoId,
        Guid? resolucionControlId,
        Guid? archivoId,
        Guid? asientoId,
        DateOnly? fechaPresentacion,
        string? recomendaciones,
        IEnumerable<LineaInformeCalificacion> renglones) =>
        new(
            informeCalificacionId,
            periodoContableId,
            fechaCorte,
            elaboradoPor,
            estado,
            firmadoRepresentante,
            resolucionDirectivoId,
            resolucionControlId,
            archivoId,
            asientoId,
            fechaPresentacion,
            recomendaciones,
            renglones);

    /// <summary>Agrega un renglón mientras el informe permanece en estado <c>BORRADOR</c> (<c>E-CRE-016</c>).</summary>
    public Resultado<LineaInformeCalificacion> AgregarRenglon(
        string tipoActivo,
        Guid? segmentoId,
        string? categoria,
        string agrupacion,
        Dinero saldo,
        Dinero provisionRequerida,
        Dinero provisionMinima,
        Dinero provisionConstituida)
    {
        if (Estado != EstadoInformeCalificacion.Borrador)
        {
            return Error.Funcional(
                CodigosError.Cre016,
                "Solo se agregan renglones a un informe de calificación en estado borrador.");
        }

        var tipoNorm = tipoActivo?.Trim().ToUpperInvariant() ?? string.Empty;
        var agrNorm = agrupacion?.Trim().ToUpperInvariant() ?? string.Empty;
        var catNorm = string.IsNullOrWhiteSpace(categoria) ? null : categoria.Trim().ToUpperInvariant();

        if (tipoNorm != MotorCalificacion.TipoActivoCartera && segmentoId is not null)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "Solo los renglones de CARTERA pueden tener segmento de crédito.");
        }

        if (agrNorm == AgrupacionCategoria && catNorm is null)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "Los renglones agrupados por CATEGORIA requieren la categoría asignada.");
        }

        if (provisionMinima.Centavos > provisionRequerida.Centavos)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "La provisión mínima no puede superar la provisión requerida.");
        }

        var ajuste = CalculadorProvision.AjusteRequerido(provisionMinima, provisionConstituida);
        var diferencia = provisionConstituida - provisionRequerida;
        var linea = new LineaInformeCalificacion(
            _renglones.Count + 1,
            tipoNorm,
            segmentoId,
            catNorm,
            agrNorm,
            saldo,
            provisionRequerida,
            provisionMinima,
            provisionConstituida,
            ajuste,
            diferencia);
        _renglones.Add(linea);
        return linea;
    }

    /// <summary>Vincula el asiento de ajuste de provisión antes de aprobar el informe (<c>E-CRE-012</c>).</summary>
    public Resultado RegistrarAjuste(Guid asientoId)
    {
        if (Estado != EstadoInformeCalificacion.Borrador)
        {
            return Error.Funcional(CodigosError.Cre012, "Un informe aprobado o presentado no se puede modificar.");
        }

        if (asientoId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El identificador del asiento de ajuste es obligatorio.");
        }

        if (AsientoId is { } registrado && registrado != asientoId)
        {
            return Error.Funcional(CodigosError.Cre014, "El informe ya tiene un asiento de ajuste vinculado.");
        }

        AsientoId = asientoId;
        return Resultado.Exito();
    }

    /// <summary>
    /// Aprueba el informe verificando firmas, resoluciones de órganos directivo y de control, archivo,
    /// recomendaciones y cobertura del 100 % por banda (<c>E-CRE-011</c>, <c>E-CRE-013</c>, <c>E-CRE-014</c>).
    /// </summary>
    public Resultado Aprobar(
        Guid firmadoRepresentante,
        Guid resolucionDirectivoId,
        string? tipoOrganoDirectivo,
        Guid resolucionControlId,
        string? tipoOrganoControl,
        Guid archivoId,
        string recomendaciones,
        Dinero? montoAsientoProvisionAprobado)
    {
        if (Estado != EstadoInformeCalificacion.Borrador)
        {
            return Error.Funcional(CodigosError.Cre011, "Solo se puede aprobar un informe que se encuentra en estado borrador.");
        }

        if (firmadoRepresentante == Guid.Empty ||
            resolucionDirectivoId == Guid.Empty ||
            resolucionControlId == Guid.Empty ||
            archivoId == Guid.Empty ||
            string.IsNullOrWhiteSpace(recomendaciones))
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "Para aprobar el informe se requieren la firma del representante legal, ambas resoluciones, el archivo y las recomendaciones.");
        }

        if (resolucionDirectivoId == resolucionControlId)
        {
            return Error.Funcional(
                CodigosError.Cre013,
                "Las resoluciones del órgano directivo y del órgano de control deben ser distintas.");
        }

        if (!string.Equals(tipoOrganoDirectivo, "DIRECTIVO", StringComparison.Ordinal) ||
            !string.Equals(tipoOrganoControl, "CONTROL", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigosError.Cre013,
                "Cada resolución debe corresponder al órgano directivo y al órgano de control respectivamente.");
        }

        var renglonesCobertura = _renglones
            .Select(static r => new RenglonCoberturaProvision(
                r.TipoActivo,
                r.Categoria,
                r.Agrupacion,
                r.ProvisionRequerida,
                r.ProvisionMinima,
                r.ProvisionConstituida))
            .ToArray();

        var cobertura = CalculadorProvision.ValidarCoberturaCienPorCiento(renglonesCobertura,
            AsientoId is { } id && id != Guid.Empty ? montoAsientoProvisionAprobado : null);
        if (cobertura.EsFallo)
        {
            return cobertura.Error;
        }

        FirmadoRepresentante = firmadoRepresentante;
        ResolucionDirectivoId = resolucionDirectivoId;
        ResolucionControlId = resolucionControlId;
        ArchivoId = archivoId;
        Recomendaciones = recomendaciones.Trim();
        Estado = EstadoInformeCalificacion.Aprobado;
        return Resultado.Exito();
    }

    /// <summary>Marca el informe aprobado como <c>PRESENTADO</c> ante la SEPS (<c>E-CRE-011</c>).</summary>
    public Resultado Presentar(DateOnly fechaPresentacion)
    {
        if (Estado != EstadoInformeCalificacion.Aprobado)
        {
            return Error.Funcional(
                CodigosError.Cre011,
                "Solo se puede presentar ante la SEPS un informe previamente aprobado.");
        }

        if (fechaPresentacion < FechaCorte)
        {
            return Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "La fecha de presentación no puede ser anterior a la fecha de corte del informe.");
        }

        FechaPresentacion = fechaPresentacion;
        Estado = EstadoInformeCalificacion.Presentado;
        return Resultado.Exito();
    }

    public string EstadoComoTexto() => Estado switch
    {
        EstadoInformeCalificacion.Borrador => "BORRADOR",
        EstadoInformeCalificacion.Aprobado => "APROBADO",
        EstadoInformeCalificacion.Presentado => "PRESENTADO",
        _ => "BORRADOR",
    };

    public static EstadoInformeCalificacion ParsearEstado(string? estado) =>
        (estado?.Trim().ToUpperInvariant()) switch
        {
            "APROBADO" => EstadoInformeCalificacion.Aprobado,
            "PRESENTADO" => EstadoInformeCalificacion.Presentado,
            _ => EstadoInformeCalificacion.Borrador,
        };
}
