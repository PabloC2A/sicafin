using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Pruebas.Comun;

/// <summary>
/// Constructores livianos de datos de prueba orientados a legibilidad de negocio (DAMP sobre DRY).
/// </summary>
internal sealed class ConstructorTipoTransaccion
{
    private Guid _tipoId = Guid.CreateVersion7();
    private string _codigo = "DEP";
    private ModuloTransaccion _modulo = ModuloTransaccion.Aho;
    private NaturalezaTransaccion _naturaleza = NaturalezaTransaccion.Ingreso;
    private bool _afectaEfectivo = true;
    private bool _permitidaNorma = true;
    private bool _requiereDobleFirma;
    private Dinero _montoDobleFirma = Dinero.Cero;

    public static ConstructorTipoTransaccion Deposito() => new();

    public static ConstructorTipoTransaccion Retiro() => new ConstructorTipoTransaccion()
        .ConCodigo("RET")
        .ConNaturaleza(NaturalezaTransaccion.Egreso);

    public ConstructorTipoTransaccion ConId(Guid tipoId)
    {
        _tipoId = tipoId;
        return this;
    }

    public ConstructorTipoTransaccion ConCodigo(string codigo)
    {
        _codigo = codigo;
        return this;
    }

    public ConstructorTipoTransaccion ConNaturaleza(NaturalezaTransaccion naturaleza)
    {
        _naturaleza = naturaleza;
        return this;
    }

    public ConstructorTipoTransaccion ConDobleFirmaDesde(long montoCentavos)
    {
        _requiereDobleFirma = true;
        _montoDobleFirma = Dinero.DeCentavos(montoCentavos);
        return this;
    }

    public TipoTransaccion Construir() => TipoTransaccion.Reconstruir(
        _tipoId,
        _codigo,
        _modulo,
        _naturaleza,
        _afectaEfectivo,
        _permitidaNorma,
        _requiereDobleFirma,
        _montoDobleFirma);
}
