using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Contabilidad.Eventos;

namespace SICAFIN.Tests.Domain;

public class ContabilidadTests
{
    [Theory]
    [InlineData("2.1.01.35.05", true, TipoCuenta.Pasivo, 5)]
    [InlineData("1.", true, TipoCuenta.Activo, 1)]
    [InlineData("4.5.03.20.10.05", true, TipoCuenta.Gastos, 6)]
    [InlineData("8.1.01", false, TipoCuenta.Activo, 0)]
    [InlineData("2.1.01.35.05.05.05", false, TipoCuenta.Activo, 0)]
    [InlineData("ABC", false, TipoCuenta.Activo, 0)]
    [InlineData("", false, TipoCuenta.Activo, 0)]
    public void CuentaCodigo_ValidaFormato(string codigo, bool valido, TipoCuenta tipo, int nivel)
    {
        Assert.Equal(valido, CuentaContable.EsCodigoValido(codigo));

        if (valido)
        {
            var cuenta = CuentaContable.Crear(codigo, "Prueba", true);
            Assert.Equal(tipo, cuenta.Tipo);
            Assert.Equal(nivel, cuenta.Nivel);
        }
    }

    [Fact]
    public void Cuenta_DescripcionOpcional()
    {
        var sinDescripcion = CuentaContable.Crear("1.1.01.05.05", "Efectivo", true);
        Assert.Null(sinDescripcion.Descripcion);

        var conDescripcion = CuentaContable.Crear("2.1.01.35.05", "Ahorro", true, "Vista socios");
        Assert.Equal("Vista socios", conDescripcion.Descripcion);

        conDescripcion.ActualizarNombre("Ahorro vista", null);
        Assert.Equal("Vista socios", conDescripcion.Descripcion);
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

    private static AsientoContable AsientoBalanceado()
    {
        var asiento = AsientoContable.Crear(1, TipoAsiento.Ingresos, new DateOnly(2025, 10, 26), "Depósito");
        asiento.AgregarPartida("1.1.01.05.05", 100, 0);
        asiento.AgregarPartida("2.1.01.35.05", 0, 100);
        return asiento;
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
    public void Periodo_CerrarDosVecesLanzaExcepcion()
    {
        var periodo = PeriodoContable.Crear(2025, 10);

        periodo.Cerrar("admin");

        Assert.False(periodo.Abierto);
        Assert.Contains("ya está cerrado", Assert.Throws<DomainException>(() => periodo.Cerrar("admin")).Message);
    }

    [Fact]
    public void Partida_TresDecimales_Lanza()
    {
        Assert.Contains("Los importes admiten máximo", Assert.Throws<DomainException>(() => new Partida("1.1.01.05.05", 100.001m, 0m)).Message);
    }

}
