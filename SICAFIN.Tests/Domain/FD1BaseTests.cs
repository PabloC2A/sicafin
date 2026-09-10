using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// F-D1 Base: auditables sin set público, Resultado sin estados inválidos
/// y colecciones de agregados como IReadOnlyList.
/// </summary>
public sealed class FD1BaseTests
{
    [Fact]
    public void Resultado_Exitoso_NulableAceptaNulo()
    {
        // int? null es éxito legítimo: tolerancia del Contabilizador (sin asiento).
        var r = Resultado<int?>.Exitoso(null);

        Assert.True(r.EsExitoso);
        Assert.Null(r.Valor);
    }

    [Fact]
    public void Resultado_Fallido_SinErroresLanza()
    {
        Assert.Throws<DomainException>(() => Resultado<string>.Fallido());
        Assert.Throws<DomainException>(() => Resultado<string>.Fallido([]));
    }

    [Fact]
    public void EntidadBase_Auditoria_SinSetPublico()
    {
        foreach (var nombre in new[] { "CreadoEn", "CreadoPor", "ModificadoEn", "ModificadoPor" })
        {
            var set = typeof(Credito).GetProperty(nombre)!.SetMethod;
            Assert.NotNull(set);
            Assert.False(set.IsPublic);
        }
    }

    [Fact]
    public void Credito_Colecciones_SoloLectura()
    {
        var credito = Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 18m, 6m, 100m, 5000m, 24, false,
            1200m, 12, new DateOnly(2026, 1, 5));

        Assert.IsAssignableFrom<IReadOnlyList<CuotaCredito>>(credito.Cuotas);
        Assert.IsAssignableFrom<IReadOnlyList<CargoCredito>>(credito.Cargos);
        Assert.IsNotType<List<CuotaCredito>>(credito.Cuotas);
    }

    [Fact]
    public void Asiento_Partidas_SoloLectura()
    {
        var asiento = AsientoContable.Crear(1, TipoAsiento.Diario, new DateOnly(2026, 1, 5), "Prueba");
        asiento.AgregarPartida("1.1.01.05.05", 100m, 0m);
        asiento.AgregarPartida("2.1.01.35.05", 0m, 100m);

        Assert.IsAssignableFrom<IReadOnlyList<Partida>>(asiento.Partidas);
        Assert.IsNotType<List<Partida>>(asiento.Partidas);
        Assert.True(asiento.EstaBalanceado);
    }

    [Fact]
    public void Rol_Permisos_SoloLecturaYCatalogo()
    {
        var rol = Rol.Crear("Cajero", [Permisos.ClientesConsultar, Permisos.AhorrosOperar], "Ventanilla");

        Assert.IsAssignableFrom<IReadOnlyList<string>>(rol.Permisos);
        Assert.IsNotType<List<string>>(rol.Permisos);
        Assert.Equal(new[] { Permisos.ClientesConsultar, Permisos.AhorrosOperar }, rol.Permisos);
    }
}
