using NSubstitute;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Handlers;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// F-D5 Padrón: RUC de naturales y jurídicas, provincia 30, generadores
/// coherentes, sucursales sin ciclos y constructores internos.
/// </summary>
public sealed class FD5PadronTests
{
    [Theory]
    [InlineData("1101010104001", true)]
    [InlineData("1792080339001", true)]
    [InlineData("1760001550001", true)]
    [InlineData("1101010104002", false)]
    [InlineData("1770011674001", false)]
    public void EsRucValido_NaturalesYJuridicas(string ruc, bool esperado)
    {
        Assert.Equal(esperado, ValidadorCedula.EsRucValido(ruc));
    }

    [Fact]
    public void EsValida_Provincia30Extranjeros_Acepta()
    {
        Assert.True(ValidadorCedula.EsValida("3001234560"));
    }

    [Fact]
    public void Generadores_CoherentesConValidador()
    {
        Assert.True(GeneradorNumeroCliente.EsValido(GeneradorNumeroCliente.Generar("1", 5)));
        Assert.True(GeneradorNumeroCuenta.EsValido(GeneradorNumeroCuenta.Generar("AHO", "1", 5), "AHO"));
        Assert.Throws<DomainException>(() => GeneradorNumeroCliente.Generar("ABC", 5));
        Assert.Throws<DomainException>(() => GeneradorNumeroCliente.Generar("01", 1000000));
        Assert.Throws<DomainException>(() => GeneradorNumeroCliente.Generar("00", 5));
        Assert.Throws<DomainException>(() => GeneradorNumeroCuenta.Generar("CRE", "00", 5));
        Assert.False(GeneradorNumeroCliente.EsValido("CLI-00-000001"));
    }

    [Fact]
    public async Task Subordinar_CicloAB_Rechaza()
    {
        var matriz = Sucursal.Crear("Matriz", "01");
        var agencia = Sucursal.Crear("Agencia", "02");
        agencia.SubordinarA(matriz.Id);
        matriz.SubordinarA(agencia.Id);

        var repos = Substitute.For<ISucursalRepositorio>();
        repos.ObtenerPorIdAsync(matriz.Id, Arg.Any<CancellationToken>()).Returns(matriz);
        repos.ObtenerPorIdAsync(agencia.Id, Arg.Any<CancellationToken>()).Returns(agencia);
        var uow = Substitute.For<IUnitOfWork>();
        var handler = new SubordinarSucursalHandler(repos, uow);

        var r = await handler.Handle(new SubordinarSucursal(matriz.Id, agencia.Id, "ADMIN"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void HijosDelCliente_SinConstructorPublico()
    {
        Assert.Empty(typeof(FamiliarCliente).GetConstructors());
        Assert.Empty(typeof(IdentificadorCliente).GetConstructors());
    }
}
