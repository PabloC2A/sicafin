using SICAFIN.Dominio.CajaYTesoreria;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

namespace SICAFIN.Pruebas.Dominio.CajaYTesoreria;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-45")]
public sealed class TurnoCajaPruebas
{
    private static readonly DateOnly FechaOperativa = new(2026, 10, 30);

    [Theory]
    [InlineData(0L)]
    [InlineData(1234L)]
    [InlineData(5000L)]
    [Trait("Criterio", "SCRUM-45/CA-1")]
    public void AbrirTurno_VentanillaConSaldoEnRango_CreaTurnoAbiertoConFechaOperativa(long centavos)
    {
        var caja = CrearCaja(TipoCaja.Ventanilla);
        var cajero = CrearCajero();
        var saldo = Dinero.DeCentavos(centavos);

        var resultado = caja.AbrirTurno(cajero, saldo, FechaOperativa);

        Assert.True(resultado.EsExito);
        Assert.Equal(7, resultado.Valor.TurnoId.Version);
        Assert.Equal(caja.CajaId, resultado.Valor.CajaId);
        Assert.Equal(cajero.UsuarioId, resultado.Valor.CajeroId);
        Assert.Equal(FechaOperativa, resultado.Valor.Fecha);
        Assert.Equal(saldo, resultado.Valor.SaldoInicial);
        Assert.Equal(saldo, resultado.Valor.SaldoSistema);
        Assert.Equal(EstadoTurno.Abierto, resultado.Valor.Estado);
    }

    [Theory]
    [InlineData(-1L)]
    [InlineData(5001L)]
    [Trait("Criterio", "SCRUM-45/CA-7")]
    public void AbrirTurno_SaldoFueraDeRango_RechazaConCodigoFuncional(long centavos)
    {
        var caja = CrearCaja(TipoCaja.Ventanilla);

        var resultado = caja.AbrirTurno(CrearCajero(), Dinero.DeCentavos(centavos), FechaOperativa);

        Assert.True(resultado.EsFallo);
        Assert.Equal(TipoError.Funcional, resultado.Error.Tipo);
        Assert.Equal("E-TES-TURNO-SALDO-INVALIDO", resultado.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-45/CA-8")]
    public void AbrirTurno_CajaFondo_RechazaConCodigoFuncional()
    {
        var caja = CrearCaja(TipoCaja.Fondo);

        var resultado = caja.AbrirTurno(CrearCajero(), Dinero.Cero, FechaOperativa);

        Assert.True(resultado.EsFallo);
        Assert.Equal(TipoError.Funcional, resultado.Error.Tipo);
        Assert.Equal("E-TES-TURNO-CAJA-NO-VENTANILLA", resultado.Error.Codigo);
    }

    [Theory]
    [InlineData(true, false, "E-TES-008")]
    [InlineData(false, true, "E-TES-009")]
    [Trait("Criterio", "SCRUM-45/CA-2")]
    [Trait("Criterio", "SCRUM-45/CA-3")]
    public void ValidarDisponibilidad_TurnoYaAbierto_RechazaConCodigoFuncional(
        bool cajaOcupada, bool cajeroOcupado, string codigo)
    {
        var resultado = TurnoCaja.ValidarDisponibilidad(cajaOcupada, cajeroOcupado);

        Assert.True(resultado.EsFallo);
        Assert.Equal(TipoError.Funcional, resultado.Error.Tipo);
        Assert.Equal(codigo, resultado.Error.Codigo);
    }

    private static Caja CrearCaja(TipoCaja tipo) =>
        Caja.Crear(Guid.CreateVersion7(), Guid.CreateVersion7(), tipo, Dinero.DeCentavos(5000L)).Valor;

    private static Usuario CrearCajero() =>
        Usuario.Crear(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "cajero_prueba", "$argon2id$v=19$fixture",
            FechaOperativa.AddDays(-1)).Valor;
}
