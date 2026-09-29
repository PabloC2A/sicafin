using MediatR;
using NSubstitute;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Home;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

/// <summary>
/// P4 tablero: dona de socios por estado y barras de mora por tramo.
/// </summary>
public sealed class HomeTableroTests
{
    private static ClienteDto Cliente(string nombreCompleto, string estado) => new(
        Id: Guid.NewGuid(),
        NumeroCliente: "CLI-01-000001",
        NumeroDocumento: "1710034065",
        TipoDocumento: "Cédula",
        Nombres: nombreCompleto,
        Apellidos: string.Empty,
        NombreCompleto: nombreCompleto,
        FechaNacimiento: null,
        Genero: null,
        Estado: estado,
        Calle: null,
        Numero: null,
        Ciudad: null,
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

    private static FilaCarteraDto FilaMora(string rango, decimal total) => new(
        CreditoId: Guid.NewGuid(),
        NumeroCredito: "CRE-001",
        ClienteId: Guid.NewGuid(),
        SaldoCapital: total,
        DiasMora: 10,
        Rango: rango,
        TotalAdeudado: total);

    [Fact]
    public async Task Cargar_Tablero_AgrupaSociosPorEstadoYMoraPorTramo()
    {
        var mediador = Substitute.For<IMediator>();
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(new DateOnly(2026, 9, 28));
        mediador.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<TurnoCajaDto?>.Exitoso(null));
        var socios = new[]
        {
            Cliente("Ana Aguilar", "Activo"),
            Cliente("Bruno Mora", "Activo"),
            Cliente("Carlos Zambrano", "Pendiente"),
        };
        mediador.Send(Arg.Any<ListarClientes>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<ListaPaginada<ClienteDto>>.Exitoso(
                new ListaPaginada<ClienteDto>(socios, 3, 1, 12, 1)));
        mediador.Send(Arg.Any<ListarCarteraVencida>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<FilaCarteraDto>>.Exitoso(
                [FilaMora("1-30", 100m), FilaMora("1-30", 50m), FilaMora("31-60", 200m)]));
        using var navigationStore = new NavigationStore();
        var vm = new HomeViewModel(mediador, navigationStore, fecha);
        await vm.RecargarCommand.ExecuteAsync(null);

        Assert.Equal(2, vm.SegmentosSocios.Length);
        Assert.Equal("Activo", vm.SegmentosSocios[0].Etiqueta);
        Assert.Equal(2, vm.SegmentosSocios[0].Valor);
        Assert.Equal("3", vm.TotalSociosTablero);

        Assert.Equal(2, vm.BarrasMora.Length);
        Assert.Equal("1-30", vm.BarrasMora[0].Etiqueta);
        Assert.Equal(150, vm.BarrasMora[0].Valor);
        Assert.Equal("$150", vm.BarrasMora[0].TextoValor);
        Assert.Equal(200, vm.MaxMora);
        Assert.Equal("$350", vm.TotalMoraTablero);
    }
}
