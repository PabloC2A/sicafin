using System.Globalization;
using Avalonia.Media;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Socios;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

/// <summary>
/// P1 entity-list: converters de avatar/rail/orden y orden client-side del padrón.
/// </summary>
public sealed class SociosEntityListTests
{
    private static ClienteDto Cliente(string nombres, string apellidos, string numeroCliente) => new(
        Id: Guid.NewGuid(),
        NumeroCliente: numeroCliente,
        NumeroDocumento: "1710034065",
        TipoDocumento: "Cédula",
        Nombres: nombres,
        Apellidos: apellidos,
        NombreCompleto: $"{nombres} {apellidos}",
        FechaNacimiento: new DateOnly(1990, 5, 12),
        Genero: null,
        Estado: "Activo",
        Calle: null,
        Numero: null,
        Ciudad: "Cuenca",
        Provincia: null,
        Telefono: null,
        Email: null,
        Celular: null,
        SucursalId: Guid.NewGuid(),
        OficialId: null,
        FechaIngreso: new DateOnly(2026, 1, 5),
        Observaciones: null,
        FechaAprobacion: null,
        AprobadoPorUsuarioId: null,
        FechaRechazo: null,
        RechazadoPorUsuarioId: null,
        MotivoRechazo: null,
        FechaCierre: null,
        CerradoPorUsuarioId: null,
        MotivoCierre: null,
        Historial: [],
        Identificadores: [],
        Direcciones: [],
        Familiares: [],
        CreadoEn: DateTime.UtcNow);

    [Fact]
    public void Iniciales_NombreCompleto_DevuelveDosLetras()
    {
        var resultado = InicialesConverter.Instancia.Convert("María Pérez", typeof(string), null, CultureInfo.InvariantCulture);

        Assert.Equal("MP", resultado);
    }

    [Fact]
    public void Iniciales_Vacio_DevuelveInterrogante()
    {
        var resultado = InicialesConverter.Instancia.Convert("   ", typeof(string), null, CultureInfo.InvariantCulture);

        Assert.Equal("?", resultado);
    }

    [Fact]
    public void Rail_Activo_UsaVerdeExito()
    {
        var resultado = EstadoARailConverter.Instancia.Convert("Activo", typeof(object), null, CultureInfo.InvariantCulture);

        var pincel = Assert.IsType<SolidColorBrush>(resultado);
        Assert.Equal(Color.Parse("#2E8B57"), pincel.Color);
    }

    [Fact]
    public void Rail_EstadoDesconocido_UsaGrisNeutro()
    {
        var resultado = EstadoARailConverter.Instancia.Convert("Otro", typeof(object), null, CultureInfo.InvariantCulture);

        var pincel = Assert.IsType<SolidColorBrush>(resultado);
        Assert.Equal(Color.Parse("#8FA5BC"), pincel.Color);
    }

    [Fact]
    public void OrdenColumna_MismaColumnaAscendente_MuestraFlechaArriba()
    {
        var resultado = OrdenColumnaConverter.Instancia.Convert(
            ["NombreCompleto", true], typeof(bool), "NombreCompleto:Asc", CultureInfo.InvariantCulture);

        Assert.Equal(true, resultado);
    }

    [Fact]
    public void OrdenColumna_OtraColumna_OcultaFlecha()
    {
        var resultado = OrdenColumnaConverter.Instancia.Convert(
            ["NumeroCliente", true], typeof(bool), "NombreCompleto:Asc", CultureInfo.InvariantCulture);

        Assert.Equal(false, resultado);
    }

    [Fact]
    public async Task OrdenarPor_Nombre_OrdenaPaginaAscendenteYDescendente()
    {
        var mediador = Substitute.For<IMediator>();
        var socios = new[]
        {
            Cliente("Carlos", "Zambrano", "CLI-01-000003"),
            Cliente("Ana", "Aguilar", "CLI-01-000001"),
            Cliente("Bruno", "Mora", "CLI-01-000002"),
        };
        mediador.Send(Arg.Any<ListarClientes>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<ListaPaginada<ClienteDto>>.Exitoso(
                new ListaPaginada<ClienteDto>(socios, 3, 1, 12, 1)));
        using var navigationStore = new NavigationStore();
        var vm = new SociosListViewModel(mediador, new SesionActual(), navigationStore);
        await vm.BuscarCommand.ExecuteAsync(null);

        vm.OrdenarPorCommand.Execute("NombreCompleto");

        Assert.Equal("Ana Aguilar", vm.Socios[0].NombreCompleto);
        Assert.Equal("Bruno Mora", vm.Socios[1].NombreCompleto);

        vm.OrdenarPorCommand.Execute("NombreCompleto");

        Assert.Equal("Carlos Zambrano", vm.Socios[0].NombreCompleto);
        Assert.False(vm.OrdenAscendente);
    }
}
