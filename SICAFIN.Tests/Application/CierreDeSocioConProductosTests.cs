using NSubstitute;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Cerrar o retirar a un socio con las salvaguardas de <c>closeClient</c> de Fineract: créditos abiertos, por aprobar o
/// por desembolsar, créditos con saldo a favor sin devolver y cuentas vigentes lo impiden; con todo cerrado se puede.
/// </summary>
public sealed class CierreDeSocioConProductosTests
{
    private static readonly DateOnly Fecha = new(2026, 1, 5);
    private static readonly Guid SucursalId = Guid.CreateVersion7();
    private const string Usuario = "GERENTE1";

    private sealed class Entorno
    {
        public Cliente Socio { get; }
        public IClienteRepositorio Clientes { get; } = Substitute.For<IClienteRepositorio>();
        public ICuentaAhorroRepositorio Ahorros { get; } = Substitute.For<ICuentaAhorroRepositorio>();
        public ICreditoRepositorio Creditos { get; } = Substitute.For<ICreditoRepositorio>();
        public ICuentaAporteRepositorio Aportes { get; } = Substitute.For<ICuentaAporteRepositorio>();
        public IUnitOfWork Uow { get; } = Substitute.For<IUnitOfWork>();

        public Entorno()
        {
            Socio = Cliente.Crear("CLI-01-000001", "1101010104", TipoDocumento.Cedula, "Juan", "Perez",
                SucursalId, Fecha, Usuario);
            Socio.Aprobar(Usuario);

            Clientes.ObtenerPorIdAsync(Socio.Id, Arg.Any<CancellationToken>()).Returns(Socio);
            Ahorros.ListarPorClienteAsync(Socio.Id, Arg.Any<CancellationToken>()).Returns(new List<CuentaAhorro>());
            Creditos.ListarPorClienteAsync(Socio.Id, Arg.Any<CancellationToken>()).Returns(new List<Credito>());
            Aportes.ListarPorClienteAsync(Socio.Id, Arg.Any<CancellationToken>()).Returns(new List<CuentaAporte>());
            Uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        }

        public CerrarClienteHandler Cerrar() => new(Clientes, Ahorros, Creditos, Aportes, Uow);

        public RetirarClienteHandler Retirar() => new(Clientes, Ahorros, Creditos, Aportes, Uow);

        public void ConAhorro(CuentaAhorro cuenta) =>
            Ahorros.ListarPorClienteAsync(Socio.Id, Arg.Any<CancellationToken>()).Returns(new List<CuentaAhorro> { cuenta });

        public void ConCredito(Credito credito) =>
            Creditos.ListarPorClienteAsync(Socio.Id, Arg.Any<CancellationToken>()).Returns(new List<Credito> { credito });

        public void ConAporte(CuentaAporte cuenta) =>
            Aportes.ListarPorClienteAsync(Socio.Id, Arg.Any<CancellationToken>()).Returns(new List<CuentaAporte> { cuenta });

        public CuentaAhorro NuevaCuentaDeAhorro(string numero = "AHO-01-000001") =>
            CuentaAhorro.Abrir(numero, Socio.Id, Guid.CreateVersion7(), SucursalId, 2m, Fecha);

        public Credito NuevoCredito(string numero = "CRE-01-000001") =>
            Credito.Solicitar(numero, Socio.Id, Guid.CreateVersion7(), SucursalId, null, 12m, 20m, 1m, 100000m, 360,
                false, 1000m, 12, Fecha);
    }

    private static CerrarCliente Cierre(Cliente socio) => new(socio.Id, Usuario, "A su solicitud");

    private static RetirarCliente Retiro(Cliente socio) => new(socio.Id, Usuario, "A su solicitud");

    private static void ExigirRechazo(Resultado<Guid> r, params string[] fragmentos)
    {
        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        foreach (var fragmento in fragmentos)
            Assert.Contains(fragmento, r.Errores[0].Mensaje);
    }

    [Fact]
    public async Task Cerrar_SinProductos_Cierra()
    {
        var e = new Entorno();

        var r = await e.Cerrar().Handle(Cierre(e.Socio), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(EstadoCliente.Cerrado, e.Socio.Estado);
        await e.Uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Cerrar_ConUnaCuentaDeAhorroAbierta_SeRechazaYNoCambiaElSocio()
    {
        var e = new Entorno();
        e.ConAhorro(e.NuevaCuentaDeAhorro());

        var r = await e.Cerrar().Handle(Cierre(e.Socio), CancellationToken.None);

        ExigirRechazo(r, "No se puede cerrar al socio", "cuentas de ahorro abiertas", "AHO-01-000001");
        Assert.Equal(EstadoCliente.Activo, e.Socio.Estado);
        await e.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Cerrar_ConLaCuentaDeAhorroYaCerrada_Cierra()
    {
        var e = new Entorno();
        var cuenta = e.NuevaCuentaDeAhorro();
        cuenta.Cerrar(cuenta.FechaApertura, Usuario);
        e.ConAhorro(cuenta);

        var r = await e.Cerrar().Handle(Cierre(e.Socio), CancellationToken.None);

        Assert.True(r.EsExitoso);
    }

    [Theory]
    [InlineData(EstadoCredito.Solicitado)]
    [InlineData(EstadoCredito.Aprobado)]
    [InlineData(EstadoCredito.Activo)]
    public async Task Cerrar_ConUnCreditoPorAprobarPorDesembolsarOAbierto_SeRechaza(EstadoCredito estado)
    {
        var e = new Entorno();
        var credito = e.NuevoCredito();
        if (estado >= EstadoCredito.Aprobado)
            credito.Aprobar("OTRO_GERENTE", Fecha);
        if (estado == EstadoCredito.Activo)
            credito.Desembolsar("CAJERO1", Fecha);
        Assert.Equal(estado, credito.Estado);
        e.ConCredito(credito);

        var r = await e.Cerrar().Handle(Cierre(e.Socio), CancellationToken.None);

        ExigirRechazo(r, "créditos abiertos, por aprobar o por desembolsar", "CRE-01-000001");
        Assert.Equal(EstadoCliente.Activo, e.Socio.Estado);
    }

    [Fact]
    public async Task Cerrar_ConUnCreditoRechazado_Cierra()
    {
        var e = new Entorno();
        var credito = e.NuevoCredito();
        credito.Rechazar("Sin capacidad de pago", "OTRO_GERENTE");
        e.ConCredito(credito);

        var r = await e.Cerrar().Handle(Cierre(e.Socio), CancellationToken.None);

        Assert.True(r.EsExitoso);
    }

    [Fact]
    public async Task Cerrar_ConUnCreditoPagadoConSaldoAFavor_SeRechaza()
    {
        // Fineract (isOverpaid): el socio pagó de más y todavía se le debe devolver.
        var e = new Entorno();
        var credito = e.NuevoCredito();
        credito.Aprobar("OTRO_GERENTE", Fecha);
        credito.Desembolsar("CAJERO1", Fecha);
        credito.AplicarPagoConCargos(credito.TotalAdeudado(Fecha) + 10m, Fecha, Guid.CreateVersion7(), "CAJERO1",
            permiteExcedente: true);
        Assert.Equal(EstadoCredito.Pagado, credito.Estado);
        Assert.Equal(10m, credito.SaldoAFavor);
        e.ConCredito(credito);

        var r = await e.Cerrar().Handle(Cierre(e.Socio), CancellationToken.None);

        ExigirRechazo(r, "créditos con saldo a favor del socio sin devolver", "CRE-01-000001");
    }

    [Fact]
    public async Task Cerrar_ConUnaCuentaDeAportesAbierta_SeRechaza()
    {
        var e = new Entorno();
        e.ConAporte(CuentaAporte.Abrir("APO-01-000001", e.Socio.Id, Guid.CreateVersion7(), SucursalId, 10m, Fecha));

        var r = await e.Cerrar().Handle(Cierre(e.Socio), CancellationToken.None);

        ExigirRechazo(r, "cuentas de aportes abiertas", "APO-01-000001");
    }

    [Fact]
    public async Task Cerrar_ConVariosImpedimentos_LosNombraTodos()
    {
        var e = new Entorno();
        e.ConAhorro(e.NuevaCuentaDeAhorro());
        e.ConCredito(e.NuevoCredito());

        var r = await e.Cerrar().Handle(Cierre(e.Socio), CancellationToken.None);

        ExigirRechazo(r, "cuentas de ahorro abiertas", "créditos abiertos, por aprobar o por desembolsar");
    }

    [Fact]
    public async Task Cerrar_ConMuchasCuentas_ResumeLosNumeros()
    {
        var e = new Entorno();
        var cuentas = Enumerable.Range(1, 8).Select(n => e.NuevaCuentaDeAhorro($"AHO-01-{n:D6}")).ToList();
        e.Ahorros.ListarPorClienteAsync(e.Socio.Id, Arg.Any<CancellationToken>()).Returns(cuentas);

        var r = await e.Cerrar().Handle(Cierre(e.Socio), CancellationToken.None);

        ExigirRechazo(r, "AHO-01-000005", "y 3 más");
        Assert.DoesNotContain("AHO-01-000006", r.Errores[0].Mensaje);
    }

    [Fact]
    public async Task Cerrar_UnSocioQueYaNoEstaVigente_SeRechazaPorSuEstadoSinMirarSusProductos()
    {
        var e = new Entorno();
        e.Socio.Cerrar(Usuario, "Ya cerrado");
        e.ConAhorro(e.NuevaCuentaDeAhorro());

        var r = await e.Cerrar().Handle(Cierre(e.Socio), CancellationToken.None);

        ExigirRechazo(r, "Solo se pueden cerrar clientes activos o suspendidos");
    }

    [Fact]
    public async Task Cerrar_UnSocioSuspendidoSinProductos_Cierra()
    {
        var e = new Entorno();
        e.Socio.Suspender(Usuario, "Mora");

        var r = await e.Cerrar().Handle(Cierre(e.Socio), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(EstadoCliente.Cerrado, e.Socio.Estado);
    }

    [Fact]
    public async Task Retirar_SinProductos_Retira()
    {
        var e = new Entorno();

        var r = await e.Retirar().Handle(Retiro(e.Socio), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(EstadoCliente.Retirado, e.Socio.Estado);
    }

    [Fact]
    public async Task Retirar_ConUnaCuentaAbierta_SeRechazaIgualQueCerrar()
    {
        // Sin esta guarda bastaría retirar al socio para esquivar la regla de cerrarlo.
        var e = new Entorno();
        e.ConAhorro(e.NuevaCuentaDeAhorro());

        var r = await e.Retirar().Handle(Retiro(e.Socio), CancellationToken.None);

        ExigirRechazo(r, "No se puede retirar al socio", "cuentas de ahorro abiertas");
        Assert.Equal(EstadoCliente.Activo, e.Socio.Estado);
        await e.Uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }
}
