using SICAFIN.Domain.Seguridad;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Ahorros;
using System.Reflection;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad.Eventos;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Domain;

/// <summary>Asiento contable: partidas, publicación balanceada, reverso y grupo de transacción.</summary>
public sealed class AsientoContableTests
{

    private static AsientoContable AsientoBalanceado()
    {
        var asiento = AsientoContable.Crear(1, TipoAsiento.Ingresos, new DateOnly(2025, 10, 26), "Depósito");
        asiento.AgregarPartida("1.1.01.05.05", 100, 0);
        asiento.AgregarPartida("2.1.01.35.05", 0, 100);
        return asiento;
    }

    [Fact]
    public void Partida_ExigeSoloDebeOSoloHaber()
    {
        Assert.Contains("Cada partida debe ser solo debe o solo haber", Assert.Throws<DomainException>(() => new Partida("1.1.01.05.05", 100, 50)).Message);
        Assert.Contains("Cada partida debe ser solo debe o solo haber", Assert.Throws<DomainException>(() => new Partida("1.1.01.05.05", 0, 0)).Message);
        Assert.Contains("Los importes no pueden ser negativos", Assert.Throws<DomainException>(() => new Partida("1.1.01.05.05", -10, 0)).Message);

        var debe = new Partida("1.1.01.05.05", 100, 0);
        Assert.Equal(100, debe.Invertida().Haber);
    }

    [Fact]
    public void Publicar_DesbalanceadoLanzaExcepcion()
    {
        var asiento = AsientoContable.Crear(1, TipoAsiento.Diario, new DateOnly(2025, 10, 26), "Malo");
        asiento.AgregarPartida("1.1.01.05.05", 100, 0);

        Assert.Contains("El asiento debe tener al menos una partida al debe y una al haber", Assert.Throws<DomainException>(() => asiento.Publicar()).Message);
    }

    [Fact]
    public void Publicar_BalanceadoMarcaPublicadoYEvento()
    {
        var asiento = AsientoBalanceado();

        asiento.Publicar();

        Assert.Equal(EstadoAsiento.Publicado, asiento.Estado);
        Assert.NotNull(asiento.FechaPublicacion);
        Assert.Contains(asiento.Eventos, e => e is AsientoPublicado);
    }

    [Fact]
    public void AgregarPartida_TrasPublicarLanzaExcepcion()
    {
        var asiento = AsientoBalanceado();
        asiento.Publicar();

        Assert.Contains("El asiento publicado es inmutable; use un reverso para corregir", Assert.Throws<DomainException>(() => asiento.AgregarPartida("1.1.01.05.05", 10, 0)).Message);
    }

    [Fact]
    public void Reversar_InviertePartidas()
    {
        var asiento = AsientoBalanceado();
        asiento.Publicar();

        var reverso = asiento.Reversar(2, "Error de digitación", asiento.Fecha);

        Assert.True(reverso.EsReverso);
        Assert.Equal(asiento.Id, reverso.AsientoOrigenId);
        Assert.Equal(EstadoAsiento.Publicado, reverso.Estado);
        Assert.Equal(100, reverso.Partidas.First(p => p.CuentaCodigo == "1.1.01.05.05").Haber);
        Assert.Equal(100, reverso.Partidas.First(p => p.CuentaCodigo == "2.1.01.35.05").Debe);
    }

    [Fact]
    public void Reversar_BorradorLanzaExcepcion()
    {
        var asiento = AsientoBalanceado();

        Assert.Contains("Solo se pueden reversar asientos publicados", Assert.Throws<DomainException>(() => asiento.Reversar(2, "X", asiento.Fecha)).Message);
    }

    [Fact]
    public void Reversar_LlevaLaFechaOperativaYLaAgenciaYLaReferenciaDelOriginal()
    {
        // Un libro cerrado no se reescribe: el reverso se asienta el día en que se corrige y referencia al original.
        var agencia = Guid.CreateVersion7();
        var asiento = AsientoContable.Crear(
            1, TipoAsiento.Diario, new DateOnly(2025, 10, 3), "Manual", sucursalId: agencia);
        asiento.AgregarPartida("1.1.01.05.05", 100, 0);
        asiento.AgregarPartida("2.1.01.35.05", 0, 100);
        asiento.Publicar();

        var reverso = asiento.Reversar(2, "Error de digitación", new DateOnly(2025, 11, 12));

        Assert.Equal(new DateOnly(2025, 11, 12), reverso.Fecha);
        Assert.Equal(new DateOnly(2025, 10, 3), asiento.Fecha);
        Assert.Equal(asiento.Id, reverso.AsientoOrigenId);
        Assert.Equal(agencia, reverso.SucursalId);
        Assert.True(reverso.EsManual);
    }

    [Fact]
    public void Reversar_ConFechaAnteriorAlOriginal_Lanza()
    {
        var asiento = AsientoBalanceado();
        asiento.Publicar();

        var ex = Assert.Throws<DomainException>(() =>
            asiento.Reversar(2, "Error", asiento.Fecha.AddDays(-1)));

        Assert.Contains("no puede fecharse antes del asiento", ex.Message);
        Assert.False(asiento.EsReversado);
    }

    [Fact]
    public void Reversar_UnAsientoDeOperacion_Lanza()
    {
        // Solo se reversan los asientos manuales: el de una operación se corrige deshaciéndola.
        var asiento = AsientoContable.Crear(
            1, TipoAsiento.Diario, new DateOnly(2025, 10, 26), "Depósito", origen: "DEAH", origenId: Guid.CreateVersion7());
        asiento.AgregarPartida("1.1.01.05.05", 100, 0);
        asiento.AgregarPartida("2.1.01.35.05", 0, 100);
        asiento.Publicar();

        var ex = Assert.Throws<DomainException>(() => asiento.Reversar(2, "Error", asiento.Fecha));

        Assert.Contains("solo se reversan los asientos manuales", ex.Message);
        Assert.False(asiento.EsReversado);
    }

    [Fact]
    public void Reversar_ElMismoAsientoDosVeces_Lanza()
    {
        var asiento = AsientoBalanceado();
        asiento.Publicar();
        asiento.Reversar(2, "Primero", asiento.Fecha);

        Assert.Contains("ya ha sido reversado", Assert.Throws<DomainException>(() => asiento.Reversar(3, "Segundo", asiento.Fecha)).Message);
    }

    [Fact]
    public void Partida_TresDecimales_Lanza()
    {
        Assert.Contains("Los importes admiten máximo", Assert.Throws<DomainException>(() => new Partida("1.1.01.05.05", 100.001m, 0m)).Message);
    }

    private static readonly DateOnly F0 = new(2026, 1, 1);

    [Fact]
    public void AsientoContable_ElReversoSeReversaYElOriginalNoDosVeces()
    {
        // El reverso es un asiento manual sin reversar, así que se puede deshacer un reverso hecho
        // por error; lo que no se puede es reversar dos veces el mismo asiento.
        var a = AsientoContable.Crear(1, TipoAsiento.Diario, F0, "Asiento original");
        a.AgregarPartida("1.1.01", 100m, 0m);
        a.AgregarPartida("2.1.01", 0m, 100m);
        a.Publicar();

        var r1 = a.Reversar(2, "Corrección", a.Fecha);
        Assert.True(a.EsReversado);
        Assert.Equal(r1.Id, a.AsientoReversoId);

        var exDoble = Assert.Throws<DomainException>(() => a.Reversar(3, "Intento duplicado", a.Fecha));
        Assert.Contains("reversado", exDoble.Message, StringComparison.OrdinalIgnoreCase);

        var r2 = r1.Reversar(4, "El reverso fue un error", r1.Fecha);
        Assert.True(r1.EsReversado);
        Assert.Equal(r1.Id, r2.AsientoOrigenId);
        Assert.Equal(100m, r2.Partidas.Single(p => p.CuentaCodigo == "1.1.01").Debe);
        Assert.Equal(100m, r2.Partidas.Single(p => p.CuentaCodigo == "2.1.01").Haber);
    }

    [Fact]
    public void Asientos_MismoHechoEconomico_CompartenGrupoTransaccion()
    {
        var grupo = Guid.CreateVersion7();
        var a1 = AsientoContable.Crear(1, TipoAsiento.Diario, F0, "Interés", grupoTransaccionId: grupo);
        var a2 = AsientoContable.Crear(2, TipoAsiento.Diario, F0, "Retención", grupoTransaccionId: grupo);
        var a3 = AsientoContable.Crear(3, TipoAsiento.Diario, F0, "Otro");

        Assert.Equal(grupo, a1.GrupoTransaccionId);
        Assert.Equal(a1.GrupoTransaccionId, a2.GrupoTransaccionId);
        Assert.NotEqual(a1.GrupoTransaccionId, a3.GrupoTransaccionId);
    }
}
