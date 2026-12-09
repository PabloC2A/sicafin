using System.Globalization;
using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Regulacion;


namespace SICAFIN.Dominio.Institucion;

/// <summary>Cargo normativo evaluable en <c>reg_requisito_cargo</c>.</summary>
public enum CargoRequisito
{
    RepresentanteLegal,
    Vocal,
}

/// <summary>Catálogo cerrado de tipos de requisito normativo de <c>reg_requisito_cargo</c>.</summary>
public enum TipoRequisitoCargo
{
    SerSocio,
    AlDia,
    TituloTercerNivel,
    Capacitacion20H2Anios,
    SinParentescoVocales,
    Caucion,
    Antiguedad1Anio,
    Antiguedad2Anios,
    NoReelegido,
    SinImpedimentoComyf258,
    SinParentescoVocalesGerente,
    SerRepresentante,
    Capacitacion20HPosesion,
}

/// <summary>Resultado de versionar un requisito de cargo: nueva versión y versión previa cerrada.</summary>
public sealed record ResultadoVersionRequisitoCargo(
    VersionRequisitoCargo NuevaVersion,
    VersionRequisitoCargo? VersionAnteriorCerrada);

/// <summary>
/// Versión inmutable de un requisito normativo de cargo por grupo de caja (<c>reg_requisito_cargo</c>,
/// <c>CU-D12.5</c>, <c>SCRUM-63</c>, <c>DEC-65</c>).
/// </summary>
public sealed class VersionRequisitoCargo
{
    private VersionRequisitoCargo(
        Guid requisitoId,
        Guid grupoId,
        CargoRequisito cargo,
        TipoRequisitoCargo requisito,
        Guid articuloId,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        DateTimeOffset registradoEn)
    {
        RequisitoId = requisitoId;
        GrupoId = grupoId;
        Cargo = cargo;
        Requisito = requisito;
        ArticuloId = articuloId;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
        RegistradoEn = registradoEn;
    }

    public Guid RequisitoId { get; }
    public Guid GrupoId { get; }
    public CargoRequisito Cargo { get; }
    public TipoRequisitoCargo Requisito { get; }
    public Guid ArticuloId { get; }
    public DateOnly VigenteDesde { get; }
    public DateOnly? VigenteHasta { get; private set; }
    public DateTimeOffset RegistradoEn { get; }

    /// <summary>Crea una versión de requisito de cargo validando fundamento vigente y rango de fechas.</summary>
    public static Resultado<VersionRequisitoCargo> Crear(
        Guid requisitoId,
        Guid grupoId,
        CargoRequisito cargo,
        TipoRequisitoCargo requisito,
        Guid articuloId,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        DateTimeOffset registradoEn,
        EstadoVigenciaArticulo estadoArticulo = EstadoVigenciaArticulo.Vigente,
        DateOnly? normaVigenteDesde = null)
    {
        if (requisitoId == Guid.Empty || grupoId == Guid.Empty || articuloId == Guid.Empty)
        {
            return Error.Funcional(
                "E-REG-IDENTIFICADOR",
                "El requisito de cargo requiere identificadores válidos de requisito, grupo y artículo.");
        }

        if (estadoArticulo == EstadoVigenciaArticulo.Derogado)
        {
            return Error.Funcional(
                CodigosError.Reg003,
                "El artículo que respalda el requisito está derogado. Seleccione un fundamento vigente.");
        }

        if (!Enum.IsDefined(cargo))
        {
            return Error.Funcional(
                "E-REG-REQUISITO-CARGO",
                "El cargo normativo debe ser REPRESENTANTE_LEGAL o VOCAL.");
        }

        if (!Enum.IsDefined(requisito))
        {
            return Error.Funcional(
                "E-REG-REQUISITO-TIPO",
                "El tipo de requisito normativo indicado no es válido.");
        }

        if (vigenteDesde == default)
        {
            return Error.Funcional("E-REG-VIGENCIA", "La fecha de inicio de vigencia del requisito es obligatoria.");
        }

        if (normaVigenteDesde is { } inicioNorma && vigenteDesde < inicioNorma)
        {
            return Error.Funcional(
                CodigosError.Reg010,
                "El requisito no puede entrar en vigor antes que su norma. Ajuste la fecha de inicio.");
        }

        if (vigenteHasta is { } hasta && hasta < vigenteDesde)
        {
            return Error.Funcional(
                "E-REG-VIGENCIA",
                "La fecha de fin de vigencia no puede ser anterior al inicio.");
        }

        return new VersionRequisitoCargo(
            requisitoId,
            grupoId,
            cargo,
            requisito,
            articuloId,
            vigenteDesde,
            vigenteHasta,
            registradoEn.ToUniversalTime());
    }

    /// <summary>Rehidrata un requisito de cargo desde <c>reg_requisito_cargo</c>.</summary>
    public static VersionRequisitoCargo Rehidratar(
        Guid requisitoId,
        Guid grupoId,
        CargoRequisito cargo,
        TipoRequisitoCargo requisito,
        Guid articuloId,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        DateTimeOffset registradoEn) =>
        new(
            requisitoId,
            grupoId,
            cargo,
            requisito,
            articuloId,
            vigenteDesde,
            vigenteHasta,
            registradoEn.ToUniversalTime());

    /// <summary>
    /// Crea una nueva versión del requisito de cargo para el mismo grupo, cargo y tipo de requisito
    /// sin sobrescribir ni solapar versiones anteriores.
    /// </summary>
    public static Resultado<ResultadoVersionRequisitoCargo> NuevaVersion(
        Guid nuevoRequisitoId,
        Guid grupoId,
        CargoRequisito cargo,
        TipoRequisitoCargo requisito,
        Guid articuloId,
        DateOnly desde,
        DateTimeOffset registradoEn,
        EstadoVigenciaArticulo estadoArticulo,
        DateOnly normaVigenteDesde,
        IEnumerable<VersionRequisitoCargo> versionesExistentes)
    {
        ArgumentNullException.ThrowIfNull(versionesExistentes);

        var creacion = Crear(
            nuevoRequisitoId,
            grupoId,
            cargo,
            requisito,
            articuloId,
            desde,
            vigenteHasta: null,
            registradoEn,
            estadoArticulo,
            normaVigenteDesde);
        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        var nuevo = creacion.Valor;
        var equivalentes = versionesExistentes
            .Where(r => r.GrupoId == grupoId && r.Cargo == cargo && r.Requisito == requisito)
            .OrderBy(static r => r.VigenteDesde)
            .ToArray();

        VersionRequisitoCargo? abiertaParaCerrar = null;
        foreach (var existente in equivalentes)
        {
            if (existente.VigenteHasta is null && desde > existente.VigenteDesde && abiertaParaCerrar is null)
            {
                abiertaParaCerrar = existente;
                continue;
            }

            if (existente.SeSolapaCon(desde, null))
            {
                return Error.Funcional(
                    CodigosError.Dat006,
                    "La vigencia del requisito de cargo se superpone con una versión existente.");
            }
        }

        if (abiertaParaCerrar is not null)
        {
            var cierre = abiertaParaCerrar.CerrarVigencia(desde.AddDays(-1));
            if (cierre.EsFallo)
            {
                return cierre.Error;
            }
        }

        return new ResultadoVersionRequisitoCargo(nuevo, abiertaParaCerrar);
    }

    /// <summary>Cierra la vigencia de la versión abierta.</summary>
    public Resultado CerrarVigencia(DateOnly fechaCierre)
    {
        if (VigenteHasta is not null)
        {
            return Error.Funcional(
                CodigosError.Dat004,
                "La vigencia del requisito de cargo ya está cerrada.");
        }

        if (fechaCierre < VigenteDesde)
        {
            return Error.Funcional(
                "E-REG-VIGENCIA",
                "La fecha de cierre no puede preceder al inicio de vigencia del requisito.");
        }

        VigenteHasta = fechaCierre;
        return Resultado.Exito();
    }

    /// <summary>Proyecta a <see cref="RequisitoCargo"/> para interoperar con <see cref="GrupoCaja"/>.</summary>
    public RequisitoCargo ARequisitoCargo() =>
        new(RequisitoId, GrupoId, CargoATexto(Cargo), RequisitoATexto(Requisito), VigenteDesde, VigenteHasta);

    /// <summary>Indica si el requisito se solapa con el intervalo indicado.</summary>
    public bool SeSolapaCon(DateOnly desde, DateOnly? hasta)
    {
        var finNuevo = hasta ?? DateOnly.MaxValue;
        var finExistente = VigenteHasta ?? DateOnly.MaxValue;
        return VigenteDesde <= finNuevo && desde <= finExistente;
    }

    /// <summary>Convierte texto de cargo normativo a <see cref="CargoRequisito"/>.</summary>
    public static Resultado<CargoRequisito> ParsearCargo(string? texto) =>
        (texto ?? string.Empty).Trim().ToUpper(CultureInfo.InvariantCulture) switch
        {
            "REPRESENTANTE_LEGAL" => CargoRequisito.RepresentanteLegal,
            "VOCAL" => CargoRequisito.Vocal,
            _ => Error.Funcional(
                "E-REG-REQUISITO-CARGO",
                "El cargo normativo debe ser REPRESENTANTE_LEGAL o VOCAL."),
        };

    /// <summary>Serializa <see cref="CargoRequisito"/> al texto de <c>reg_requisito_cargo.cargo</c>.</summary>
    public static string CargoATexto(CargoRequisito cargo) => cargo switch
    {
        CargoRequisito.RepresentanteLegal => "REPRESENTANTE_LEGAL",
        CargoRequisito.Vocal => "VOCAL",
        _ => throw new ArgumentOutOfRangeException(nameof(cargo), cargo, null),
    };

    /// <summary>Convierte texto de tipo de requisito a <see cref="TipoRequisitoCargo"/>.</summary>
    public static Resultado<TipoRequisitoCargo> ParsearRequisito(string? texto) =>
        (texto ?? string.Empty).Trim().ToUpper(CultureInfo.InvariantCulture) switch
        {
            "SER_SOCIO" => TipoRequisitoCargo.SerSocio,
            "AL_DIA" => TipoRequisitoCargo.AlDia,
            "TITULO_TERCER_NIVEL" => TipoRequisitoCargo.TituloTercerNivel,
            "CAPACITACION_20H_2_ANIOS" => TipoRequisitoCargo.Capacitacion20H2Anios,
            "SIN_PARENTESCO_VOCALES" => TipoRequisitoCargo.SinParentescoVocales,
            "CAUCION" => TipoRequisitoCargo.Caucion,
            "ANTIGUEDAD_1_ANIO" => TipoRequisitoCargo.Antiguedad1Anio,
            "ANTIGUEDAD_2_ANIOS" => TipoRequisitoCargo.Antiguedad2Anios,
            "NO_REELEGIDO" => TipoRequisitoCargo.NoReelegido,
            "SIN_IMPEDIMENTO_COMYF_258" => TipoRequisitoCargo.SinImpedimentoComyf258,
            "SIN_PARENTESCO_VOCALES_GERENTE" => TipoRequisitoCargo.SinParentescoVocalesGerente,
            "SER_REPRESENTANTE" => TipoRequisitoCargo.SerRepresentante,
            "CAPACITACION_20H_POSESION" => TipoRequisitoCargo.Capacitacion20HPosesion,
            _ => Error.Funcional("E-REG-REQUISITO-TIPO", "El tipo de requisito normativo indicado no es válido."),
        };

    /// <summary>Serializa <see cref="TipoRequisitoCargo"/> al texto de <c>reg_requisito_cargo.requisito</c>.</summary>
    public static string RequisitoATexto(TipoRequisitoCargo requisito) => requisito switch
    {
        TipoRequisitoCargo.SerSocio => "SER_SOCIO",
        TipoRequisitoCargo.AlDia => "AL_DIA",
        TipoRequisitoCargo.TituloTercerNivel => "TITULO_TERCER_NIVEL",
        TipoRequisitoCargo.Capacitacion20H2Anios => "CAPACITACION_20H_2_ANIOS",
        TipoRequisitoCargo.SinParentescoVocales => "SIN_PARENTESCO_VOCALES",
        TipoRequisitoCargo.Caucion => "CAUCION",
        TipoRequisitoCargo.Antiguedad1Anio => "ANTIGUEDAD_1_ANIO",
        TipoRequisitoCargo.Antiguedad2Anios => "ANTIGUEDAD_2_ANIOS",
        TipoRequisitoCargo.NoReelegido => "NO_REELEGIDO",
        TipoRequisitoCargo.SinImpedimentoComyf258 => "SIN_IMPEDIMENTO_COMYF_258",
        TipoRequisitoCargo.SinParentescoVocalesGerente => "SIN_PARENTESCO_VOCALES_GERENTE",
        TipoRequisitoCargo.SerRepresentante => "SER_REPRESENTANTE",
        TipoRequisitoCargo.Capacitacion20HPosesion => "CAPACITACION_20H_POSESION",
        _ => throw new ArgumentOutOfRangeException(nameof(requisito), requisito, null),
    };
}
