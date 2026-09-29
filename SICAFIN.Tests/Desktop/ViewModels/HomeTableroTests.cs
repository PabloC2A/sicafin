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
    private static ClienteDto Cliente(string nombreCompleto, string estado, DateOnly? fechaIngreso = null) => new(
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
        FechaIngreso: fechaIngreso ?? new DateOnly(2026, 1, 5),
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

    private static HomeViewModel CrearTablero(
        IMediator mediador, IFechaOperativa fecha, NavigationStore store, ClienteDto[] socios, FilaCarteraDto[] mora)
    {
        mediador.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<TurnoCajaDto?>.Exitoso(null));
        mediador.Send(Arg.Any<ListarClientes>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<ListaPaginada<ClienteDto>>.Exitoso(
                new ListaPaginada<ClienteDto>(socios, socios.Length, 1, 12, 1)));
        mediador.Send(Arg.Any<ListarCarteraVencida>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<FilaCarteraDto>>.Exitoso(mora));
        return new HomeViewModel(mediador, store, fecha);
    }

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

    [Fact]
    public async Task Periodo_Preset30Dias_CuentaAltasYTendencias()
    {
        var mediador = Substitute.For<IMediator>();
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(new DateOnly(2026, 9, 28));
        var socios = new ClienteDto[]
        {
            Cliente("Ana Aguilar", "Activo", new DateOnly(2026, 9, 10)),
            Cliente("Bruno Mora", "Activo", new DateOnly(2026, 8, 1)),
            Cliente("Carla Cedeño", "Pendiente", new DateOnly(2026, 9, 15)),
            Cliente("David Diaz", "Activo", new DateOnly(2026, 4, 1)),
        };
        using var navigationStore = new NavigationStore();
        var vm = CrearTablero(mediador, fecha, navigationStore, socios, []);
        await vm.RecargarCommand.ExecuteAsync(null);

        vm.PresetSeleccionado = "Últimos 30 días";

        Assert.Equal("3", vm.SociosActivos);
        Assert.Equal("2", vm.AltasPeriodo);
        Assert.Equal("+100% vs anterior", vm.AltasTendencia);
        Assert.Equal("buena", vm.AltasTendenciaKind);
        Assert.Equal("1", vm.Pendientes);
        Assert.Equal("+1 nuevos", vm.PendientesTendencia);
        Assert.Equal("mala", vm.PendientesTendenciaKind);
        Assert.Equal("$0", vm.CarteraRiesgo);
        Assert.Equal("—", vm.DiasMoraProm);
        Assert.Equal("0.0 %", vm.SociosEnMora);
    }

    [Fact]
    public async Task Periodo_FechaManual_CambiaAPersonalizado()
    {
        var mediador = Substitute.For<IMediator>();
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(new DateOnly(2026, 9, 28));
        using var navigationStore = new NavigationStore();
        var vm = CrearTablero(
            mediador, fecha, navigationStore,
            [Cliente("Ana Aguilar", "Activo", new DateOnly(2026, 9, 10))],
            []);
        await vm.RecargarCommand.ExecuteAsync(null);

        vm.Desde = new DateTime(2026, 9, 1);

        Assert.Equal("Personalizado", vm.PresetSeleccionado);
        Assert.Equal("1", vm.AltasPeriodo);
    }
}
