using SICAFIN.Application.Inicio;
using SICAFIN.Domain.Clientes;
using System.Globalization;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Desktop.Controls.Charts;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Converters;
using SICAFIN.Desktop.ViewModels.Inicio;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

/// <summary>
/// P4 tablero: dona de socios por estado y barras de mora por tramo.
/// </summary>
public sealed class InicioTableroTests
{
    [Fact]
    public async Task Recarga_FlujoNoDisponible_OcultaSerieYConservaTotalesPrevios()
    {
        var mediador = Substitute.For<IMediator>();
        var fecha = Substitute.For<IFechaOperativa>();
        var hoy = new DateOnly(2026, 10, 4);
        fecha.Hoy.Returns(hoy);
        using var nav = new NavigationStore();
        var vm = CrearTablero(mediador, fecha, nav, [], [], [Movimiento(hoy, 0m, 150m)]);
        await vm.CargaActual;
        var totalPrevio = vm.FlujoIngresos;
        mediador.Send(Arg.Any<ListarMovimientosCaja>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<MovimientoCajaDto>>.Fallido(new DomainError("PERMISO", "Sin permiso")));
        await vm.RecargarCommand.ExecuteAsync(null);
        Assert.False(vm.TieneFlujo);
        Assert.Empty(vm.PuntosFlujo);
        Assert.Equal(totalPrevio, vm.FlujoIngresos);
        Assert.NotNull(vm.ErrorConsulta);
    }

    [Fact]
    public async Task Recarga_ExcepcionAlConsultarFlujo_ConservaComposicionActualizada()
    {
        var mediador = Substitute.For<IMediator>();
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(new DateOnly(2026, 10, 4));
        using var nav = new NavigationStore();
        var vm = CrearTablero(mediador, fecha, nav, [], []);
        await vm.CargaActual;
        ClienteDto[] socios = [Cliente("Ana", "Activo"), Cliente("Luis", "Pendiente")];
        mediador.Send(Arg.Any<ObtenerAltasSociosInicio>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<GrupoSociosInicioDto>>.Exitoso(Agrupar(socios)));
        mediador.Send(Arg.Any<ListarMovimientosCaja>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<Resultado<IReadOnlyList<MovimientoCajaDto>>>(new InvalidOperationException("Fallo de prueba")));
        await vm.RecargarCommand.ExecuteAsync(null);
        Assert.Equal("2", vm.TotalSociosTablero);
        Assert.Equal(2, vm.SegmentosSocios.Length);
        Assert.NotNull(vm.ErrorConsulta);
        Assert.False(vm.IsBusy);
    }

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

    private static GrupoSociosInicioDto[] Agrupar(IEnumerable<ClienteDto> socios) =>
        socios.GroupBy(s => (s.FechaIngreso, Estado: Enum.Parse<EstadoCliente>(s.Estado)))
            .Select(g => new GrupoSociosInicioDto(g.Key.FechaIngreso, g.Key.Estado, g.Count())).ToArray();

    private static InicioViewModel CrearTablero(
        IMediator mediador, IFechaOperativa fecha, NavigationStore store, ClienteDto[] socios, FilaCarteraDto[] mora, MovimientoCajaDto[]? movimientos = null, bool movimientosFalla = false)
    {
        mediador.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<TurnoCajaDto?>.Exitoso(null));
        mediador.Send(Arg.Any<ObtenerAltasSociosInicio>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<GrupoSociosInicioDto>>.Exitoso(Agrupar(socios)));
        mediador.Send(Arg.Any<ListarCarteraVencida>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<FilaCarteraDto>>.Exitoso(mora));
        mediador.Send(Arg.Any<ListarMovimientosCaja>(), Arg.Any<CancellationToken>())
            .Returns(movimientosFalla
                ? Resultado<IReadOnlyList<MovimientoCajaDto>>.Fallido(new DomainError("PERMISO", "Sin permiso."))
                : Resultado<IReadOnlyList<MovimientoCajaDto>>.Exitoso(movimientos ?? []));
        return new InicioViewModel(mediador, store, fecha, InicioFinancieroViewModelTests.SesionCompleta());
    }

    private static MovimientoCajaDto Movimiento(DateOnly fecha, decimal egresos, decimal ingresos) => new(
        Tipo: ingresos > 0 ? "Entrada" : "Salida",
        Monto: ingresos > 0 ? ingresos : egresos,
        Efecto: ingresos - egresos,
        Fecha: fecha.ToDateTime(TimeOnly.MinValue),
        Descripcion: "Movimiento de prueba",
        UsuarioId: "QA");

    private static FilaCarteraDto FilaMora(string rango, decimal total) => new(
        CreditoId: Guid.NewGuid(),
        NumeroCredito: "CRE-001",
        ClienteId: Guid.NewGuid(),
        SaldoCapital: total,
        DiasMora: 10,
        Rango: rango,
        TotalAdeudado: total);

    [Fact]
    public async Task TramosMora_SeOrdenanPorDiasAunqueSusCodigosNoSeanAlfabeticos()
    {
        var fecha = Substitute.For<IFechaOperativa>(); fecha.Hoy.Returns(new DateOnly(2026, 10, 4));
        using var nav = new NavigationStore();
        var vm = CrearTablero(Substitute.For<IMediator>(), fecha, nav, [],
            [FilaMora("100+", 500m) with { DiasMora = 130 }, FilaMora("31-60", 200m) with { DiasMora = 40 }, FilaMora("1-30", 150m) with { DiasMora = 15 }]);
        await vm.CargaActual;
        Assert.Equal("1–7 días|8–30 días|31–60 días|61–90 días|Más de 90 días", string.Join("|", vm.BarrasMora.Select(b => b.Etiqueta)));
        Assert.Equal("$850.00", vm.TotalMoraTablero);
    }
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
        mediador.Send(Arg.Any<ObtenerAltasSociosInicio>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<GrupoSociosInicioDto>>.Exitoso(Agrupar(socios)));
        mediador.Send(Arg.Any<ListarCarteraVencida>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<FilaCarteraDto>>.Exitoso(
                [FilaMora("1-30", 100m), FilaMora("1-30", 50m), FilaMora("31-60", 200m) with { DiasMora = 40 }]));
        mediador.Send(Arg.Any<ListarMovimientosCaja>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<MovimientoCajaDto>>.Exitoso([]));
        using var navigationStore = new NavigationStore();
        var vm = new InicioViewModel(mediador, navigationStore, fecha, InicioFinancieroViewModelTests.SesionCompleta());
        await vm.RecargarCommand.ExecuteAsync(null);

        Assert.Equal(2, vm.SegmentosSocios.Length);
        Assert.Equal("Activo", vm.SegmentosSocios[0].Etiqueta);
        Assert.Equal(2, vm.SegmentosSocios[0].Valor);
        Assert.Equal("3", vm.TotalSociosTablero);

        Assert.Equal(5, vm.BarrasMora.Length);
        Assert.Equal("8–30 días", vm.BarrasMora[1].Etiqueta);
        Assert.Equal(150, vm.BarrasMora[1].Valor);
        Assert.Equal("$150.00", vm.BarrasMora[1].TextoValor);
        Assert.Equal(350, vm.MaxMora);
        Assert.Equal("$350.00", vm.TotalMoraTablero);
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
        Assert.Equal("Altas activas: 1", vm.SociosActivosTendencia);
        Assert.Equal("2", vm.AltasPeriodo);
        Assert.Equal("+100% vs anterior", vm.AltasTendencia);
        Assert.Equal("buena", vm.AltasTendenciaKind);
        Assert.Equal("1", vm.Pendientes);
        Assert.Equal("+1 nuevos", vm.PendientesTendencia);
        Assert.Equal("mala", vm.PendientesTendenciaKind);
        Assert.Equal("$0.00", vm.CarteraRiesgo);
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

    [Fact]
    public async Task Linea_Y_Flujo_AgrupanPorPeriodo()
    {
        var mediador = Substitute.For<IMediator>();
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(new DateOnly(2026, 9, 28));
        var socios = new[]
        {
            Cliente("Ana Aguilar", "Activo", new DateOnly(2026, 9, 10)),
            Cliente("Bruno Mora", "Activo", new DateOnly(2026, 9, 12)),
            Cliente("Carla Cedeño", "Activo", new DateOnly(2026, 7, 5)),
        };
        var movimientos = new[]
        {
            Movimiento(new DateOnly(2026, 9, 10), 100m, 0m),
            Movimiento(new DateOnly(2026, 9, 10), 0m, 250m),
            Movimiento(new DateOnly(2026, 9, 12), 50m, 0m),
            Movimiento(new DateOnly(2026, 6, 1), 999m, 0m),
        };
        using var navigationStore = new NavigationStore();
        var vm = CrearTablero(mediador, fecha, navigationStore, socios, [], movimientos);
        await vm.RecargarCommand.ExecuteAsync(null);

        Assert.Equal(3, vm.PuntosAltas.Sum(p => p.Valor));
        Assert.Equal(2, vm.PuntosAltas.Max(p => p.Valor));
        Assert.Equal(90, vm.PuntosFlujo.Length);
        Assert.Equal("01/07", vm.PuntosFlujo[0].Etiqueta);
        Assert.Equal(150, vm.PuntosFlujo[71].Valor);
        Assert.Equal(-50, vm.PuntosFlujo[73].Valor);
        Assert.Equal("$250.00", vm.FlujoIngresos);
        Assert.Equal("$150.00", vm.FlujoEgresos);
        Assert.Equal("$100.00", vm.FlujoNeto);
        Assert.True(vm.TieneFlujo);
    }

    [Fact]
    public async Task Flujo_SinPermiso_OcultaElPanel()
    {
        var mediador = Substitute.For<IMediator>();
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(new DateOnly(2026, 9, 28));
        using var navigationStore = new NavigationStore();
        var vm = CrearTablero(mediador, fecha, navigationStore, [], [], movimientosFalla: true);
        await vm.RecargarCommand.ExecuteAsync(null);

        Assert.False(vm.TieneFlujo);
        Assert.Empty(vm.PuntosFlujo);
    }

    [Fact]
    public void Geometria_MapeaValoresACoordenadas()
    {
        var puntos = GeometriaLinea.Mapear([0.0, 50.0, 100.0], 0, 100, 560, 220);

        Assert.Equal(3, puntos.Count);
        Assert.True(puntos[0].Y > puntos[1].Y);
        Assert.True(puntos[1].Y > puntos[2].Y);
        Assert.True(puntos[0].X < puntos[1].X);
        Assert.True(puntos[1].X < puntos[2].X);
    }

    [Fact]
    public async Task Alertas_PendientesYMora_GeneranAcciones()
    {
        var mediador = Substitute.For<IMediator>();
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(new DateOnly(2026, 9, 28));
        var socios = new[]
        {
            Cliente("Carla Cedeño", "Pendiente", new DateOnly(2026, 9, 15)),
        };
        var mora = new[] { FilaMora("31-60", 200m) };
        using var navigationStore = new NavigationStore();
        var vm = CrearTablero(mediador, fecha, navigationStore, socios, mora, []);
        await vm.RecargarCommand.ExecuteAsync(null);

        Assert.False(vm.TodoAlDia);
        Assert.Contains(vm.Alertas, a => a.Titulo == "1 solicitudes pendientes");
        Assert.Contains(vm.Alertas, a => a.Titulo == "$200 en tramo 31-60");
        Assert.Contains(vm.Alertas, a => a.Titulo == "Turno de caja cerrado");
        Assert.All(vm.Alertas, a => Assert.NotNull(a.Accion));
    }

    [Fact]
    public async Task Padron_UnMillonDeSocios_ConsultaUnSoloAgregado()
    {
        var mediador = Substitute.For<IMediator>();
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(new DateOnly(2026, 10, 4));
        using var nav = new NavigationStore();
        var vm = CrearTablero(mediador, fecha, nav, [], []);
        await vm.CargaActual;
        mediador.ClearReceivedCalls();
        mediador.Send(Arg.Any<ObtenerAltasSociosInicio>(), Arg.Any<CancellationToken>()).Returns(
            Resultado<IReadOnlyList<GrupoSociosInicioDto>>.Exitoso(
                [new(new DateOnly(2026, 1, 5), EstadoCliente.Activo, 750_000),
                 new(new DateOnly(2026, 1, 6), EstadoCliente.Pendiente, 250_000)]));
        await vm.RecargarCommand.ExecuteAsync(null);
        Assert.Equal("1,000,000", vm.TotalSociosTablero);
        Assert.Equal("750,000", vm.SociosActivos);
        Assert.Equal(1_000_000, vm.SegmentosSocios.Sum(s => s.Valor));
        await mediador.Received(1).Send(Arg.Any<ObtenerAltasSociosInicio>(), Arg.Any<CancellationToken>());
        await mediador.DidNotReceive().Send(Arg.Any<ListarClientes>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Padron_FallaConsulta_ConservaDatosCompletosPreviosYAvisa()
    {
        var mediador = Substitute.For<IMediator>();
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(new DateOnly(2026, 10, 4));
        using var nav = new NavigationStore();
        var vm = CrearTablero(mediador, fecha, nav, [Cliente("Ana", "Activo")], []);
        await vm.CargaActual;
        mediador.Send(Arg.Any<ObtenerAltasSociosInicio>(), Arg.Any<CancellationToken>()).Returns(
            Resultado<IReadOnlyList<GrupoSociosInicioDto>>.Fallido(new DomainError("FALLO", "No disponible")));
        await vm.RecargarCommand.ExecuteAsync(null);
        Assert.Equal("1", vm.TotalSociosTablero);
        Assert.Equal("Activo", vm.SegmentosSocios.Single().Etiqueta);
        Assert.True(vm.HayErrorConsulta);
    }

    [Fact]
    public async Task AltasMensuales_RespetaLasFechasLimiteDelPeriodo()
    {
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(new DateOnly(2026, 10, 4));
        using var nav = new NavigationStore();
        var vm = CrearTablero(Substitute.For<IMediator>(), fecha, nav,
            [Cliente("Antes", "Activo", new(2026, 1, 1)), Cliente("Dentro", "Activo", new(2026, 3, 1)),
             Cliente("Despues", "Activo", new(2026, 7, 31))], []);
        await vm.CargaActual;
        vm.Desde = new DateTime(2026, 1, 15);
        vm.Hasta = new DateTime(2026, 7, 15);
        Assert.Equal("1", vm.AltasPeriodo);
        Assert.Equal(1, vm.PuntosAltas.Sum(p => p.Valor));
    }

    [Fact]
    public async Task Composicion_ColorDeEstadoEsEstable_YTramosUsanDiasAunqueFalteEtiqueta()
    {
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(new DateOnly(2026, 10, 4));
        using var nav = new NavigationStore();
        var vm = CrearTablero(Substitute.For<IMediator>(), fecha, nav,
            [Cliente("Ana", "Activo"), Cliente("Luis", "Pendiente"), Cliente("Eva", "Pendiente")], [FilaMora("—", 200m)]);
        await vm.CargaActual;
        Assert.Equal("#2E8B57", vm.SegmentosSocios.Single(s => s.Etiqueta == "Activo").ColorHex);
        Assert.Equal("8–30 días", vm.BarrasMora.Single(b => b.Valor > 0).Etiqueta);
        Assert.Equal("1 crédito · 100.0 %", vm.BarrasMora.Single(b => b.Valor > 0).Detalle);
    }

    [Fact]
    public async Task Flujo_ConCentavos_LosTotalesVisiblesCuadran()
    {
        var fecha = Substitute.For<IFechaOperativa>();
        var hoy = new DateOnly(2026, 10, 4);
        fecha.Hoy.Returns(hoy);
        using var nav = new NavigationStore();
        var vm = CrearTablero(Substitute.For<IMediator>(), fecha, nav, [], [],
            [Movimiento(hoy, 0, 18213.51m), Movimiento(hoy, 8833.49m, 0)]);
        await vm.CargaActual;
        Assert.Equal("$18,213.51", vm.FlujoIngresos);
        Assert.Equal("$8,833.49", vm.FlujoEgresos);
        Assert.Equal("$9,380.02", vm.FlujoNeto);
    }

    [Fact]
    public async Task FlujoComparativo_AgrupaSinPerderCentavos_NiConfundirEntradasYSalidas()
    {
        var fecha = Substitute.For<IFechaOperativa>();
        var hoy = new DateOnly(2026, 10, 4);
        fecha.Hoy.Returns(hoy);
        using var nav = new NavigationStore();
        var vm = CrearTablero(Substitute.For<IMediator>(), fecha, nav, [], [],
            [Movimiento(hoy, 0, 18213.51m), Movimiento(hoy, 8833.49m, 0),
             Movimiento(hoy.AddDays(-35), 0, 200m)]);
        await vm.CargaActual;

        Assert.Equal("Agrupación semanal", vm.AgrupacionFlujo);
        Assert.Equal(13, vm.FlujoComparativo.Length);
        Assert.Equal(18413.51m, vm.FlujoComparativo.Sum(p => p.Entradas));
        Assert.Equal(8833.49m, vm.FlujoComparativo.Sum(p => p.Salidas));
        Assert.Equal(9580.02m, vm.FlujoComparativo.Sum(p => p.Neto));
        Assert.Equal("$9,580.02", vm.FlujoNeto);

        vm.PresetSeleccionado = "Últimos 30 días";
        Assert.Equal("Agrupación diaria", vm.AgrupacionFlujo);
        Assert.Equal(30, vm.FlujoComparativo.Length);
        Assert.Equal(9380.02m, vm.FlujoComparativo.Sum(p => p.Neto));

        vm.PresetSeleccionado = "Año actual";
        Assert.Equal("Agrupación mensual", vm.AgrupacionFlujo);
        Assert.Equal(18413.51m, vm.FlujoComparativo.Sum(p => p.Entradas));
        Assert.Equal(8833.49m, vm.FlujoComparativo.Sum(p => p.Salidas));
    }

    [Fact]
    public void FlujoComparativo_PeriodosFueraDeCoberturaNoSePresentanComoCero()
    {
        var hoy = new DateOnly(2026, 10, 4);
        var movimientos = new[] { Movimiento(hoy, 0, 150m) };
        var fuera = TableroInicioCalculado.Calcular([], [], movimientos, hoy, true, "Personalizado",
            new DateTime(2024, 1, 1), new DateTime(2024, 12, 31));
        Assert.False(fuera.HayCoberturaFlujo);
        Assert.Empty(fuera.FlujoComparativo);
        Assert.Contains("No hay movimientos de caja disponibles", fuera.NotaCoberturaFlujo);

        var parcial = TableroInicioCalculado.Calcular([], [], movimientos, hoy, true, "Personalizado",
            new DateTime(2024, 1, 1), hoy.ToDateTime(TimeOnly.MinValue));
        Assert.True(parcial.HayCoberturaFlujo);
        Assert.Contains("Período parcial", parcial.NotaCoberturaFlujo);
        Assert.Equal(150m, parcial.FlujoComparativo.Sum(p => p.Entradas));

        var futuro = TableroInicioCalculado.Calcular([], [], movimientos, hoy, true, "Personalizado",
            hoy.AddDays(1).ToDateTime(TimeOnly.MinValue), hoy.AddDays(5).ToDateTime(TimeOnly.MinValue));
        Assert.False(futuro.HayCoberturaFlujo);
        Assert.Empty(futuro.FlujoComparativo);

        var parcialmenteFuturo = TableroInicioCalculado.Calcular([], [], movimientos, hoy, true, "Personalizado",
            hoy.ToDateTime(TimeOnly.MinValue), hoy.AddDays(5).ToDateTime(TimeOnly.MinValue));
        Assert.True(parcialmenteFuturo.HayCoberturaFlujo);
        Assert.Contains("hasta 04/10/2026", parcialmenteFuturo.NotaCoberturaFlujo);
        Assert.Single(parcialmenteFuturo.FlujoComparativo);
    }

    [Fact]
    public async Task Resumen_UsaDatosActualesYCuentaSociosUnicosEnMora()
    {
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(new DateOnly(2026, 10, 4));
        using var nav = new NavigationStore();
        var cliente = Guid.NewGuid();
        var vm = CrearTablero(Substitute.For<IMediator>(), fecha, nav, [],
            [FilaMora("1-30", 100m) with { ClienteId = cliente }, FilaMora("1-30", 20m) with { ClienteId = cliente }]);
        await vm.CargaActual;
        Assert.Equal("1", vm.SociosMoraCantidad);
        Assert.Contains("2 créditos", vm.ResumenMora);
        Assert.Contains("$120.00", vm.ResumenMora);
        Assert.Equal("$120.00 en créditos con atraso", vm.CreditosMoraSub);
        Assert.Equal("Su usuario no tiene un turno abierto asignado. Otras cajas pueden estar ocupadas por sus operadores.", vm.ResumenTurno);
    }

    [Fact]
    public async Task Mora_LimitesDeTramos_NoPierdeNiDuplicaCreditos()
    {
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(new DateOnly(2026, 10, 4));
        using var nav = new NavigationStore();
        int[] dias = [1, 7, 8, 30, 31, 60, 61, 90, 91, 150];
        var vm = CrearTablero(Substitute.For<IMediator>(), fecha, nav, [],
            dias.Select(d => FilaMora("—", 10.25m) with { DiasMora = d }).ToArray());
        await vm.CargaActual;
        Assert.All(vm.BarrasMora, b => Assert.Equal(20.5, b.Valor));
        Assert.All(vm.BarrasMora, b => Assert.Equal(2, b.Cantidad));
        Assert.All(vm.BarrasMora, b => Assert.Equal(20, b.Porcentaje));
        Assert.Equal(102.5, vm.BarrasMora.Sum(b => b.Valor));
        Assert.Equal("$102.50", vm.TotalMoraTablero);
    }

    private static readonly string[] UnElemento = ["x"];

    [Fact]
    public void ColeccionVacia_DetectaVaciaYConElementos()
    {
        Assert.Equal(true, ColeccionVaciaConverter.Instancia.Convert(
            Array.Empty<string>(), typeof(bool), null, CultureInfo.InvariantCulture));
        Assert.Equal(false, ColeccionVaciaConverter.Instancia.Convert(
            UnElemento, typeof(bool), null, CultureInfo.InvariantCulture));
    }
}
