using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Ahorros;
using System.Reflection;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Arquitectura;

/// <summary>
/// Pruebas de invariantes de arquitectura del dominio: inmutabilidad de colecciones,
/// auditoría de entidades sin set público, constructores y contratos de Resultado y Auditoría.
/// </summary>
public sealed class ArquitecturaDominioTests
{
    [Fact]
    public void Resultado_Exitoso_NulableAceptaNulo()
    {
        var r = Resultado<int?>.Exitoso(null);
        Assert.True(r.EsExitoso);
        Assert.Null(r.Valor);
    }

    [Fact]
    public void Resultado_Fallido_SinErroresLanza()
    {
        Assert.Contains("El resultado fallido exige al menos un error", Assert.Throws<DomainException>(() => Resultado<string>.Fallido()).Message);
        Assert.Contains("El resultado fallido exige al menos un error", Assert.Throws<DomainException>(() => Resultado<string>.Fallido([])).Message);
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

    [Fact]
    public void HijosDelCliente_SinConstructorPublico()
    {
        Assert.Empty(typeof(FamiliarCliente).GetConstructors());
        Assert.Empty(typeof(IdentificadorCliente).GetConstructors());
    }

    [Fact]
    public void Auditoria_ExitoConErrorYFalloSinError_Lanzan()
    {
        Assert.Contains("El éxito auditado no lleva error", Assert.Throws<DomainException>(() => AuditoriaComando.Registrar(
            "ADMIN", "X.Crear", "X", new DateOnly(2026, 1, 5), true, error: "ups")).Message);
        Assert.Contains("El fallo auditado exige el error", Assert.Throws<DomainException>(() => AuditoriaComando.Registrar(
            "ADMIN", "X.Crear", "X", new DateOnly(2026, 1, 5), false)).Message);
    }

    [Fact]
    public void ValueObjects_PropiedadesEncapsuladas_NoPermitenInitPublicoArbitrario()
    {
        var propMontoCaja = typeof(MovimientoCaja).GetProperty(nameof(MovimientoCaja.Monto));
        Assert.NotNull(propMontoCaja);
        Assert.True(propMontoCaja.SetMethod == null || !propMontoCaja.SetMethod.IsPublic);

        var propMontoAhorro = typeof(MovimientoAhorro).GetProperty(nameof(MovimientoAhorro.Monto));
        Assert.NotNull(propMontoAhorro);
        Assert.True(propMontoAhorro.SetMethod == null || !propMontoAhorro.SetMethod.IsPublic);

        var propTotalAporte = typeof(MovimientoAporte).GetProperty(nameof(MovimientoAporte.Total));
        Assert.NotNull(propTotalAporte);
        Assert.True(propTotalAporte.SetMethod == null || !propTotalAporte.SetMethod.IsPublic);

        var propMontoCargo = typeof(AbonoCargo).GetProperty(nameof(AbonoCargo.Monto));
        Assert.NotNull(propMontoCargo);
        Assert.True(propMontoCargo.SetMethod == null || !propMontoCargo.SetMethod.IsPublic);
    }

    [Fact]
    public void HijosFinancieros_MutadoresSonInternos_ProtegenEncapsulamiento()
    {
        Assert.Null(typeof(GaranteCredito).GetMethod(nameof(GaranteCredito.Ejecutar), BindingFlags.Public | BindingFlags.Instance));
        Assert.Null(typeof(GaranteCredito).GetMethod(nameof(GaranteCredito.Liberar), BindingFlags.Public | BindingFlags.Instance));
        Assert.Null(typeof(TransaccionCredito).GetMethod(nameof(TransaccionCredito.DefinirDesglose), BindingFlags.Public | BindingFlags.Instance));
        Assert.Null(typeof(CargoCredito).GetMethod(nameof(CargoCredito.AplicarAbono), BindingFlags.Public | BindingFlags.Instance));
        Assert.Null(typeof(IdentificadorCliente).GetMethod(nameof(IdentificadorCliente.Desactivar), BindingFlags.Public | BindingFlags.Instance));

        var mEjecutar = typeof(GaranteCredito).GetMethod(nameof(GaranteCredito.Ejecutar), BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.NotNull(mEjecutar);
        Assert.True(mEjecutar.IsAssembly);
    }
}
