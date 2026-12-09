using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Regulacion;

namespace SICAFIN.Pruebas.Dominio.RegulacionYLimites;

[Trait("Historia", "SCRUM-96")]
public sealed class ReglaCumplimientoPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-96/CA-1")]
    public void Crear_ReglaValida_NormalizaCamposYRetornaExito()
    {
        var res = ReglaCumplimiento.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "  RGL-UAFE-01  ",
            "Control preventivo de umbral de transacciones en efectivo.",
            TipoControlCumplimiento.Preventivo,
            MomentoControlCumplimiento.Transaccion,
            "monto_efectivo <= umbral_uafe",
            SeveridadReglaCumplimiento.Bloqueo);

        Assert.True(res.EsExito);
        Assert.Equal("RGL-UAFE-01", res.Valor.Codigo);
        Assert.Equal("PREVENTIVO", res.Valor.TipoControlComoTexto());
        Assert.Equal("TRANSACCION", res.Valor.MomentoComoTexto());
        Assert.Equal("BLOQUEO", res.Valor.SeveridadComoTexto());
    }

    [Fact]
    [Trait("Criterio", "SCRUM-96/CA-1")]
    public void Crear_CamposObligatoriosVacios_RechazaConErrorFuncional()
    {
        var sinCodigo = ReglaCumplimiento.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            null,
            "   ",
            "Descripción válida",
            TipoControlCumplimiento.Detectivo,
            MomentoControlCumplimiento.CierreMensual,
            "saldo > 0",
            SeveridadReglaCumplimiento.Alerta);
        Assert.True(sinCodigo.EsFallo);
        Assert.Equal("E-REG-REGLA-CODIGO", sinCodigo.Error.Codigo);

        var sinExpresion = ReglaCumplimiento.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            null,
            "RGL-02",
            "Descripción válida",
            TipoControlCumplimiento.Detectivo,
            MomentoControlCumplimiento.CierreDiario,
            string.Empty,
            SeveridadReglaCumplimiento.Alerta);
        Assert.True(sinExpresion.EsFallo);
        Assert.Equal("E-REG-REGLA-EXPRESION", sinExpresion.Error.Codigo);
    }
}
