using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ContabilidadYNomina;

namespace SICAFIN.Pruebas.Dominio.ContabilidadYNomina;

[Trait("Historia", "SCRUM-83")]
public sealed class AsientoContablePruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-83/CA-1")]
    public void CrearBorradorYAprobarAutomatico_ConPartidaDoble_MantieneHashInmutable()
    {
        var periodoId = Guid.CreateVersion7();
        var creacion = AsientoContable.CrearBorrador(
            "ASI-202611-000001",
            periodoId,
            new DateOnly(2026, 11, 26),
            TipoAsiento.Diario,
            OrigenAsiento.Automatico,
            "Depósito de ahorro",
            AsientoContable.UsuarioSistemaId);

        Assert.True(creacion.EsExito);
        var asiento = creacion.Valor;
        Assert.Equal(EstadoAsiento.Borrador, asiento.Estado);
        Assert.Null(asiento.AprobadoPor);

        Assert.True(asiento.Debitar(Guid.CreateVersion7(), Dinero.DeDolares(100m), referencia: "Caja").EsExito);
        Assert.False(asiento.Cuadra);
        Assert.True(asiento.Acreditar(Guid.CreateVersion7(), Dinero.DeDolares(100m), referencia: "Ahorros").EsExito);
        Assert.True(asiento.Cuadra);

        var hashAntesDeAprobar = asiento.HashRegistro;
        var aprobacion = asiento.Aprobar(AsientoContable.UsuarioSistemaId);

        Assert.True(aprobacion.EsExito);
        Assert.Equal(EstadoAsiento.Aprobado, asiento.Estado);
        Assert.Equal(AsientoContable.UsuarioSistemaId, asiento.AprobadoPor);
        Assert.Equal(hashAntesDeAprobar, asiento.HashRegistro);

        // No se pueden agregar partidas después de aprobar (E-CON-009).
        var lineaTardia = asiento.Debitar(Guid.CreateVersion7(), Dinero.DeDolares(10m));
        Assert.True(lineaTardia.EsFallo);
        Assert.Equal(CodigosError.Con009, lineaTardia.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-83/CA-3")]
    public void CrearBorradorAutomatico_ConUsuarioHumano_RechazaConECon007()
    {
        var humano = Guid.CreateVersion7();
        var creacion = AsientoContable.CrearBorrador(
            "ASI-202611-000002",
            Guid.CreateVersion7(),
            new DateOnly(2026, 11, 26),
            TipoAsiento.Diario,
            OrigenAsiento.Automatico,
            "Intento humano como automático",
            humano);

        Assert.True(creacion.EsFallo);
        Assert.Equal(CodigosError.Con007, creacion.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-83/CA-2")]
    public void Aprobar_DescuadradoOManualAutoaprobado_RechazaConCodigoEsperado()
    {
        var descuadrado = AsientoContable.CrearBorrador(
            "ASI-202611-000003",
            Guid.CreateVersion7(),
            new DateOnly(2026, 11, 26),
            TipoAsiento.Diario,
            OrigenAsiento.Automatico,
            "Descuadrado",
            AsientoContable.UsuarioSistemaId).Valor;
        descuadrado.Debitar(Guid.CreateVersion7(), Dinero.DeDolares(20m));
        descuadrado.Acreditar(Guid.CreateVersion7(), Dinero.DeDolares(10m));

        var errorCuadre = descuadrado.Aprobar(AsientoContable.UsuarioSistemaId);
        Assert.True(errorCuadre.EsFallo);
        Assert.Equal(CodigosError.Con005, errorCuadre.Error.Codigo);

        var elaborador = Guid.CreateVersion7();
        var manual = AsientoContable.CrearBorrador(
            "ASI-202611-000004",
            Guid.CreateVersion7(),
            new DateOnly(2026, 11, 26),
            TipoAsiento.Diario,
            OrigenAsiento.Manual,
            "Asiento manual",
            elaborador).Valor;
        manual.Debitar(Guid.CreateVersion7(), Dinero.DeDolares(20m));
        manual.Acreditar(Guid.CreateVersion7(), Dinero.DeDolares(20m));

        var autoaprobado = manual.Aprobar(elaborador);
        Assert.True(autoaprobado.EsFallo);
        Assert.Equal(CodigosError.Con006, autoaprobado.Error.Codigo);
    }
}
