using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Contabilidad.Handlers;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

public class AsientoHandlersTests
{
    private static readonly DateOnly Hoy = new(2025, 10, 27);
    private static readonly DateOnly FechaDelAsiento = new(2025, 10, 26);

    private static CuentaContable Cuenta(string codigo) =>
        CuentaContable.Crear(codigo, "Prueba", true);

    /// <summary>Los repositorios de un asiento manual, con una sola matriz, el período de octubre abierto y sin cierre.</summary>
    private sealed class Entorno
    {
        public IAsientoRepositorio Asientos { get; } = Substitute.For<IAsientoRepositorio>();
        public ICuentaContableRepositorio Cuentas { get; } = Substitute.For<ICuentaContableRepositorio>();
        public IPeriodoRepositorio Periodos { get; } = Substitute.For<IPeriodoRepositorio>();
        public ICierreContableRepositorio Cierres { get; } = Substitute.For<ICierreContableRepositorio>();
        public ISucursalRepositorio Sucursales { get; } = Substitute.For<ISucursalRepositorio>();
        public IFechaOperativa Fecha { get; } = Substitute.For<IFechaOperativa>();
        public IUnitOfWork Uow { get; } = Substitute.For<IUnitOfWork>();
        public Sucursal Matriz { get; } = Sucursal.Crear("Matriz", "01");

        public Entorno(bool periodoAbierto = true, bool cuentaExiste = true)
        {
            Asientos.SiguienteNumeroAsync(Arg.Any<CancellationToken>()).Returns(1);

            Cuentas.ObtenerPorCodigoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(call => cuentaExiste ? Cuenta(call.Arg<string>()) : null);

            var periodo = PeriodoContable.Crear(2025, 10);
            if (!periodoAbierto)
                periodo.Cerrar("admin");
            Periodos.ObtenerAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(periodo);

            Sucursales.ObtenerTodasAsync(Arg.Any<CancellationToken>()).Returns([Matriz]);
            Sucursales.ObtenerPorIdAsync(Matriz.Id, Arg.Any<CancellationToken>()).Returns(Matriz);

            Fecha.Hoy.Returns(Hoy);
            Uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        }

        public RegistrarAsientoManualHandler Handler() =>
            new(Asientos, Cuentas, Periodos, Cierres, Sucursales, Fecha, Uow);

        public void CerradoHasta(DateOnly fecha) =>
            Cierres.UltimoCierreAsync(Matriz.Id, Arg.Any<CancellationToken>())
                .Returns(CierreContable.Crear(Matriz.Id, fecha, "admin"));

        public void ConCuenta(CuentaContable cuenta) =>
            Cuentas.ObtenerPorCodigoAsync(cuenta.Codigo, Arg.Any<CancellationToken>()).Returns(cuenta);

        public Task NoSeGuardoNada() =>
            Asientos.DidNotReceive().AgregarAsync(Arg.Any<AsientoContable>(), Arg.Any<CancellationToken>());
    }

    private static RegistrarAsientoManual Comando(DateOnly? fecha = null, Guid? sucursalId = null) => new(
        "Ingresos",
        fecha ?? FechaDelAsiento,
        "Depósito de prueba",
        null,
        "cajero1",
        [
            new PartidaDto("1.1.01.05.05", 100, 0),
            new PartidaDto("2.1.01.35.05", 0, 100)
        ],
        sucursalId);

    [Fact]
    public async Task RegistrarAsiento_Balanceado_PublicaConLaAgenciaYRetornaNumero()
    {
        var e = new Entorno();

        var resultado = await e.Handler().Handle(Comando(), CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        Assert.Equal(1, resultado.Valor);
        await e.Asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a => a.Estado == EstadoAsiento.Publicado
                && a.EsManual && a.SucursalId == e.Matriz.Id),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegistrarAsiento_PeriodoCerrado_BusinessRule()
    {
        var e = new Entorno(periodoAbierto: false);

        var resultado = await e.Handler().Handle(Comando(), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("BUSINESS_RULE", resultado.Errores[0].Codigo);
        await e.NoSeGuardoNada();
    }

    [Fact]
    public async Task RegistrarAsiento_CuentaInexistente_Invalid()
    {
        var e = new Entorno(cuentaExiste: false);

        var resultado = await e.Handler().Handle(Comando(), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("INVALID", resultado.Errores[0].Codigo);
    }

    [Fact]
    public async Task RegistrarAsiento_ConFechaFutura_SeRechaza()
    {
        // Fineract (FUTURE_DATE): un asiento manual no se registra para una fecha que aún no llega.
        var e = new Entorno();

        var resultado = await e.Handler().Handle(Comando(Hoy.AddDays(1)), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("BUSINESS_RULE", resultado.Errores[0].Codigo);
        Assert.Contains("no puede ser futura", resultado.Errores[0].Mensaje);
        await e.NoSeGuardoNada();
    }

    [Fact]
    public async Task RegistrarAsiento_ConFechaDeHoy_SeAcepta()
    {
        var e = new Entorno();

        var resultado = await e.Handler().Handle(Comando(Hoy), CancellationToken.None);

        Assert.True(resultado.EsExitoso);
    }

    [Theory]
    [InlineData(-1)] // un día antes del cierre
    [InlineData(0)]  // el mismo día del cierre: la fecha de cierre está incluida
    public async Task RegistrarAsiento_ConFechaHastaElUltimoCierre_SeRechaza(int diasRespectoAlCierre)
    {
        var e = new Entorno();
        var cierre = new DateOnly(2025, 10, 20);
        e.CerradoHasta(cierre);

        var resultado = await e.Handler().Handle(
            Comando(cierre.AddDays(diasRespectoAlCierre)), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("BUSINESS_RULE", resultado.Errores[0].Codigo);
        Assert.Contains("bloqueada por el cierre contable", resultado.Errores[0].Mensaje);
        await e.NoSeGuardoNada();
    }

    [Fact]
    public async Task RegistrarAsiento_ConFechaPosteriorAlCierre_SeAcepta()
    {
        var e = new Entorno();
        e.CerradoHasta(new DateOnly(2025, 10, 20));

        var resultado = await e.Handler().Handle(Comando(new DateOnly(2025, 10, 21)), CancellationToken.None);

        Assert.True(resultado.EsExitoso);
    }

    [Fact]
    public async Task RegistrarAsiento_ElCierreSeValidaContraLaAgenciaIndicada()
    {
        // El cierre de la matriz no bloquea a otra agencia.
        var e = new Entorno();
        var otra = Sucursal.Crear("Quito", "02");
        e.Sucursales.ObtenerPorIdAsync(otra.Id, Arg.Any<CancellationToken>()).Returns(otra);
        e.CerradoHasta(new DateOnly(2025, 10, 26));

        var resultado = await e.Handler().Handle(Comando(sucursalId: otra.Id), CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        await e.Asientos.Received(1).AgregarAsync(
            Arg.Is<AsientoContable>(a => a.SucursalId == otra.Id), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegistrarAsiento_ConLaFechaFuturaYElCierre_ReportaPrimeroLaFecha()
    {
        // Mismo orden que Fineract: fecha futura, luego cierre.
        var e = new Entorno();
        e.CerradoHasta(new DateOnly(2025, 10, 30));

        var resultado = await e.Handler().Handle(Comando(Hoy.AddDays(1)), CancellationToken.None);

        Assert.Contains("no puede ser futura", resultado.Errores[0].Mensaje);
    }

    [Fact]
    public async Task RegistrarAsiento_CuentaQueNoAdmiteAsientosManuales_SeRechaza()
    {
        var e = new Entorno();
        var control = Cuenta("2.1.01.35.05");
        control.PermitirAsientoManual(false);
        e.ConCuenta(control);

        var resultado = await e.Handler().Handle(Comando(), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("BUSINESS_RULE", resultado.Errores[0].Codigo);
        Assert.Contains("2.1.01.35.05", resultado.Errores[0].Mensaje);
        Assert.Contains("no admite asientos manuales", resultado.Errores[0].Mensaje);
        await e.NoSeGuardoNada();
    }

    [Fact]
    public async Task RegistrarAsiento_CuentaDesactivada_SeRechaza()
    {
        var e = new Entorno();
        var desactivada = Cuenta("1.1.01.05.05");
        desactivada.Desactivar();
        e.ConCuenta(desactivada);

        var resultado = await e.Handler().Handle(Comando(), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Contains("no está activa", resultado.Errores[0].Mensaje);
    }

    [Fact]
    public async Task RegistrarAsiento_AgenciaInexistente_NoEncontrada()
    {
        var e = new Entorno();

        var resultado = await e.Handler().Handle(Comando(sucursalId: Guid.CreateVersion7()), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Equal("NOT_FOUND", resultado.Errores[0].Codigo);
    }

    [Fact]
    public async Task RegistrarAsiento_SinAgenciaYSinMatrizUnica_PideLaAgencia()
    {
        var e = new Entorno();
        e.Sucursales.ObtenerTodasAsync(Arg.Any<CancellationToken>())
            .Returns([Sucursal.Crear("Matriz A", "01"), Sucursal.Crear("Matriz B", "02")]);

        var resultado = await e.Handler().Handle(Comando(), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Contains("Indique la agencia", resultado.Errores[0].Mensaje);
    }

    [Fact]
    public async Task RegistrarAsiento_ConLaMatrizInactiva_NoLaUsaYPideLaAgencia()
    {
        var e = new Entorno();
        var matriz = Sucursal.Crear("Matriz", "01");
        matriz.Desactivar();
        e.Sucursales.ObtenerTodasAsync(Arg.Any<CancellationToken>()).Returns([matriz]);

        var resultado = await e.Handler().Handle(Comando(), CancellationToken.None);

        Assert.False(resultado.EsExitoso);
        Assert.Contains("Indique la agencia", resultado.Errores[0].Mensaje);
    }

    [Fact]
    public async Task ConsultarLibro_TraeAsientoIdParaReverso()
    {
        var asiento = AsientoContable.Crear(7, TipoAsiento.Diario, new DateOnly(2025, 10, 5), "Prueba");
        asiento.AgregarPartida("1.1.01.05.05", 100, 0);
        asiento.AgregarPartida("2.1.01.35.05", 0, 100);
        asiento.Publicar();

        var asientos = Substitute.For<IAsientoRepositorio>();
        asientos.ListarPublicadosAsync(Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(new List<AsientoContable> { asiento });
        var cuentas = Substitute.For<ICuentaContableRepositorio>();
        cuentas.ListarAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new List<CuentaContable>
            {
                Cuenta("1.1.01.05.05"),
                Cuenta("2.1.01.35.05")
            });
        var handler = new ConsultarLibroDiarioHandler(asientos, cuentas);

        var r = await handler.Handle(
            new ConsultarLibroDiario(new DateOnly(2025, 10, 1), new DateOnly(2025, 10, 31)),
            CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(2, r.Valor.Count);
        Assert.All(r.Valor, l => Assert.Equal(asiento.Id, l.AsientoId));
    }

    [Fact]
    public async Task ConsultarLibro_IndicaSiElAsientoEsManualYSiYaFueReversado()
    {
        var fecha = new DateOnly(2025, 10, 5);
        AsientoContable Publicado(int numero, string origen)
        {
            var a = AsientoContable.Crear(numero, TipoAsiento.Diario, fecha, "Prueba", origen: origen);
            a.AgregarPartida("1.1.01.05.05", 100, 0);
            a.AgregarPartida("2.1.01.35.05", 0, 100);
            a.Publicar();
            return a;
        }

        var manual = Publicado(1, AsientoContable.OrigenManual);
        var deOperacion = Publicado(2, "DEAH");
        var reversado = Publicado(3, AsientoContable.OrigenManual);
        reversado.Reversar(4, "Error de digitación");

        var asientos = Substitute.For<IAsientoRepositorio>();
        asientos.ListarPublicadosAsync(Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(new List<AsientoContable> { manual, deOperacion, reversado });
        var cuentas = Substitute.For<ICuentaContableRepositorio>();
        cuentas.ListarAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new List<CuentaContable> { Cuenta("1.1.01.05.05"), Cuenta("2.1.01.35.05") });
        var handler = new ConsultarLibroDiarioHandler(asientos, cuentas);

        var r = await handler.Handle(new ConsultarLibroDiario(fecha, fecha), CancellationToken.None);

        var lineasDe = (int numero) => r.Valor.Where(l => l.Numero == numero).ToList();
        Assert.All(lineasDe(1), l => { Assert.True(l.EsManual); Assert.False(l.EsReversado); });
        Assert.All(lineasDe(2), l => { Assert.False(l.EsManual); Assert.False(l.EsReversado); });
        Assert.All(lineasDe(3), l => { Assert.True(l.EsManual); Assert.True(l.EsReversado); });
    }
}
