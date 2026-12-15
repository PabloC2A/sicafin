using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.Institucion;

/// <summary>Requisito normativo de un cargo para un grupo y período determinados.</summary>
public sealed record RequisitoCargo(Guid RequisitoId, Guid GrupoId, string Cargo, string Requisito, DateOnly VigenteDesde, DateOnly? VigenteHasta);

/// <summary>Grupo de caja y requisitos normativos asociados.</summary>
public sealed class GrupoCaja
{
    private readonly IReadOnlyList<RequisitoCargo> _requisitos;

    private GrupoCaja(Guid grupoId, string codigo, Dinero activosDesde, Dinero? activosHasta, int vocalesDirectivo, int vocalesControl, Guid regimenPrevencion, IEnumerable<RequisitoCargo> requisitos)
    {
        GrupoId = grupoId;
        Codigo = codigo;
        ActivosDesde = activosDesde;
        ActivosHasta = activosHasta;
        VocalesDirectivo = vocalesDirectivo;
        VocalesControl = vocalesControl;
        RegimenPrevencion = regimenPrevencion;
        _requisitos = requisitos.Where(r => r is null || r.GrupoId == grupoId).ToArray();
    }

    public Guid GrupoId { get; }
    public string Codigo { get; }
    public Dinero ActivosDesde { get; }
    public Dinero? ActivosHasta { get; }
    public int VocalesDirectivo { get; }
    public int VocalesControl { get; }
    public Guid RegimenPrevencion { get; }

    /// <summary>Crea un grupo sin calcular su clasificación normativa.</summary>
    public static Resultado<GrupoCaja> Crear(Guid grupoId, string codigo, Dinero activosDesde, Dinero? activosHasta, int vocalesDirectivo, int vocalesControl, Guid regimenPrevencion, IEnumerable<RequisitoCargo> requisitos)
    {
        ArgumentNullException.ThrowIfNull(requisitos);
        if (grupoId == Guid.Empty || regimenPrevencion == Guid.Empty || codigo is not ("G1" or "G2" or "G3")
            || activosDesde.Centavos is < 0 or > Dinero.MaximoCentavos || activosHasta?.Centavos < activosDesde.Centavos
            || activosHasta is { EstaEnRangoPermitido: false } || vocalesDirectivo < 0 || vocalesControl < 0)
        {
            return Error.Funcional("E-GOB-GRUPO", "Los datos del grupo de caja no son válidos.");
        }

        var requisitosGrupo = requisitos.ToArray();
        if (requisitosGrupo.Any(r => r is null || !new RangoVigencia(r.VigenteDesde, r.VigenteHasta).EsValido))
        {
            return Error.Funcional("E-GOB-GRUPO", "Los requisitos deben corresponder al grupo y tener una vigencia válida.");
        }

        return new GrupoCaja(grupoId, codigo, activosDesde, activosHasta, vocalesDirectivo, vocalesControl, regimenPrevencion, requisitosGrupo);
    }

    /// <summary>Devuelve los requisitos del cargo vigentes en la fecha solicitada.</summary>
    public IReadOnlyList<RequisitoCargo> Requisitos(string cargo, DateOnly fecha) =>
        _requisitos.Where(r => r.GrupoId == GrupoId && r.Cargo == cargo && new RangoVigencia(r.VigenteDesde, r.VigenteHasta).Contiene(fecha)).ToArray();

    /// <summary>Indica si el cargo exige caución en este grupo a la fecha indicada (<c>CAUCION</c> en <c>reg_requisito_cargo</c>).</summary>
    public bool ExigeCaucion(string? cargoNormativo, DateOnly fecha) =>
        !string.IsNullOrWhiteSpace(cargoNormativo)
        && Requisitos(cargoNormativo, fecha).Any(r => string.Equals(r.Requisito, "CAUCION", StringComparison.Ordinal));

    /// <summary>Indica si el total de activos corresponde al rango normativo del grupo.</summary>
    public bool Corresponde(Dinero activosTotales) =>
        activosTotales.Centavos >= ActivosDesde.Centavos
        && (ActivosHasta is not { } hasta || activosTotales.Centavos <= hasta.Centavos);
}
