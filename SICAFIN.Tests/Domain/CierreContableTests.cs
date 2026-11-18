using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Tests.Domain;

/// <summary>Cierre contable: qué fechas bloquea.</summary>
public sealed class CierreContableTests
{

    [Fact]
    public void CierreContable_BloqueaFechaValor()
    {
        var cierre = CierreContable.Crear(Guid.CreateVersion7(), new DateOnly(2026, 2, 28), "CONTADOR1");
        Assert.True(cierre.Bloquea(new DateOnly(2026, 2, 28)));
        Assert.True(cierre.Bloquea(new DateOnly(2026, 2, 1)));
        Assert.False(cierre.Bloquea(new DateOnly(2026, 3, 1)));
    }

    [Fact]
    public void CierreContable_Crear_ValidaObligatoriosYNormalizaComentario()
    {
        var fecha = new DateOnly(2026, 2, 28);
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() => CierreContable.Crear(Guid.Empty, fecha, "CONTADOR1"));
        Assert.Throws<SICAFIN.Domain.Common.DomainException>(() => CierreContable.Crear(Guid.CreateVersion7(), fecha, "   "));

        var sinComentario = CierreContable.Crear(Guid.CreateVersion7(), fecha, " CONTADOR1 ", "   ");
        Assert.Equal("CONTADOR1", sinComentario.CerradoPor);
        Assert.Null(sinComentario.Comentario);

        var conComentario = CierreContable.Crear(Guid.CreateVersion7(), fecha, "CONTADOR1", " Cierre febrero ");
        Assert.Equal("Cierre febrero", conComentario.Comentario);
    }
}
