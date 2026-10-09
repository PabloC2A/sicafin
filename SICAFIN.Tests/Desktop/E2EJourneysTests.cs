using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Desktop.ViewModels.Socios;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Personal;
using SICAFIN.Domain.Productos;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (journeys headless): arranca la app real con DB temporal y
/// recorre login, registro de socio y flujo de crédito como un usuario.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneysTests : E2EJourneyTest
{
    private sealed class FechaPrueba : IFechaOperativa
    {
        public DateOnly Hoy => new(2026, 10, 3);
        public DateTime Ahora => new(2026, 10, 3, 12, 0, 0);
    }

    private const string ClaveAdmin = "E2E-admin-local-2026";

    private BootstrapResult Arrancar(string nombre)
    {
        var dir = Path.Combine(Path.GetTempPath(), $"sicafin-e2e-{nombre}-" + Guid.NewGuid().ToString("N"));
        return Own(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"E2E-{nombre}-local",
            claveAdminOverride: ClaveAdmin,
            rutaLogsOverride: dir,
            configureServicesOverride: s => s.AddSingleton<IFechaOperativa, FechaPrueba>()), dir);
    }

    private static async Task<SesionDto> LoginConViewModelAsync(IMediator mediador, SesionActual sesion)
    {
        var vm = new LoginViewModel(mediador, sesion)
        {
            CodigoCajero = "admin",
            Password = ClaveAdmin
        };
        SesionDto? capturada = null;
        vm.LoginSucceeded += dto => capturada = dto;
        await vm.LoginCommand.ExecuteAsync(null);
        Assert.NotNull(capturada);
        Assert.NotNull(sesion.Sesion);
        Assert.Equal("admin", sesion.Sesion!.Codigo);
        Assert.Empty(vm.Password); // la clave se limpia antes de navegar
        return capturada!;
    }

    private static async Task EsperarSucursalesAsync(SocioRegistroViewModel vm)
    {
        await vm.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
        Assert.NotEmpty(vm.Sucursales);
    }

    [Fact]
    public async Task Journey_Login_AdminEntraYSesionQuedaActiva()
    {
        using var boot = Arrancar("login");
        using var scope = boot.Services.CreateScope();
        var mediador = scope.ServiceProvider.GetRequiredService<IMediator>();
        var sesion = scope.ServiceProvider.GetRequiredService<SesionActual>();

        var dto = await LoginConViewModelAsync(mediador, sesion);

        Assert.True(sesion.Autenticado);
        Assert.NotEmpty(dto.Permisos);
    }

    [Fact]
    public async Task Journey_Socio_RegistroYAprobacion_PuntaAPunta()
    {
        using var boot = Arrancar("socio");
        SesionDto dto;
        using (var login = boot.Services.CreateScope())
        {
            dto = await LoginConViewModelAsync(
                login.ServiceProvider.GetRequiredService<IMediator>(),
                login.ServiceProvider.GetRequiredService<SesionActual>());
        }

        using var scope = boot.Services.CreateScope();
        var mediador = scope.ServiceProvider.GetRequiredService<IMediator>();
        var sesion = scope.ServiceProvider.GetRequiredService<SesionActual>();
        sesion.Iniciar(dto);
        using var store = new NavigationStore();

        (string Ruta, object? Parametro)? navegacion = null;
        store.NavegacionSolicitada += (ruta, parametro) => navegacion = (ruta, parametro);

        var vm = new SocioRegistroViewModel(mediador, sesion, store);
        await EsperarSucursalesAsync(vm);

        vm.TipoDocumento = "Cedula";
        vm.NumeroDocumento = "1101010104";
        vm.Nombres = "Juan";
        vm.Apellidos = "Perez";
        vm.SucursalId = vm.Sucursales[0].Id;
        vm.FechaNacimiento = new DateOnly(1990, 1, 1);
        vm.Ciudad = "Quito";
        vm.Provincia = "Pichincha";

        await vm.RegistrarCommand.ExecuteAsync(null);

        // 1. La app navega a la ficha del socio creado.
        Assert.NotNull(navegacion);
        Assert.Equal(Rutas.FichaSocio, navegacion!.Value.Ruta);
        var socioId = Assert.IsType<Guid>(navegacion.Value.Parametro);
        Assert.Equal("Operación exitosa", store.TituloNotificacion);

        // 2. El socio quedó Pendiente en la DB real.
        using (var check = boot.Services.CreateScope())
        {
            var db = check.ServiceProvider.GetRequiredService<SicafinDbContext>();
            var guardado = await db.Clientes.SingleAsync(c => c.Id == socioId);
            Assert.Equal("1101010104", guardado.NumeroDocumento);
            Assert.Equal(SICAFIN.Domain.Clientes.EstadoCliente.Pendiente, guardado.Estado);
        }

        // 3. Aprobar deja al socio Activo (mismo flujo que el operador).
        var aprobado = await mediador.Send(new AprobarCliente(socioId, sesion.UsuarioId));
        Assert.True(aprobado.EsExitoso);

        using (var check = boot.Services.CreateScope())
        {
            var db = check.ServiceProvider.GetRequiredService<SicafinDbContext>();
            var guardado = await db.Clientes.SingleAsync(c => c.Id == socioId);
            Assert.Equal(SICAFIN.Domain.Clientes.EstadoCliente.Activo, guardado.Estado);
        }
    }

    [Fact]
    public async Task Journey_Credito_SesionDeLogin_AutorizaLaCadenaCompleta()
    {
        using var boot = Arrancar("credito");
        SesionDto dto;
        using (var login = boot.Services.CreateScope())
        {
            dto = await LoginConViewModelAsync(
                login.ServiceProvider.GetRequiredService<IMediator>(),
                login.ServiceProvider.GetRequiredService<SesionActual>());
        }

        // La sesión NO se inyecta con Permisos.Todos(): son los permisos
        // reales del rol admin devueltos por el login. Si el login no
        // autorizara, cada Send fallaría en AutorizacionBehavior.
        async Task<Resultado<T>> Send<T>(IRequest<Resultado<T>> comando)
        {
            using var scope = boot.Services.CreateScope();
            scope.ServiceProvider.GetRequiredService<SesionActual>().Iniciar(dto);
            return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(comando);
        }

        Guid sucursalId, productoId, cajaId, personalId, efectivoId;
        var usuario = dto.Codigo;
        using (var scope = boot.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            sucursalId = db.Sucursales.First().Id;
            var producto = ProductoCredito.Crear("E2E", 12m, 100m, 10000m, 24, 24m, false);
            var caja = SICAFIN.Domain.Caja.Caja.Crear("E2E", sucursalId);
            var personal = Personal.Crear("E2E", "Cajero", "1710034065", "0999999999", sucursalId, false);
            db.ProductosCredito.Add(producto);
            db.Cajas.Add(caja);
            db.Personal.Add(personal);
            await db.SaveChangesAsync();
            productoId = producto.Id; cajaId = caja.Id; personalId = personal.Id;
            efectivoId = db.MediosPago.First(m => m.EsEfectivo).Id;
        }

        var socio = await Send(new RegistrarCliente("1710034065", "Cedula", "E2E", "Credito", sucursalId, usuario));
        Assert.True(socio.EsExitoso, "RegistrarCliente: " + string.Join(" | ", socio.Errores.Select(e => e.Mensaje)));
        Assert.True((await Send(new AprobarCliente(socio.Valor, usuario))).EsExitoso);
        var turnoAbierto = await Send(new AbrirTurno(cajaId, personalId, 10000m, usuario));
        Assert.True(turnoAbierto.EsExitoso);

        var solicitud = await Send(new SolicitarCredito(socio.Valor, productoId, 1200m, 12, usuario));
        Assert.True(solicitud.EsExitoso);
        var creditoId = solicitud.Valor;
        Assert.True((await Send(new AprobarCredito(creditoId, usuario))).EsExitoso);
        Assert.True((await Send(new DesembolsarCredito(creditoId, efectivoId, usuario, turnoAbierto.Valor))).EsExitoso);
        Assert.True((await Send(new PagarCuota(creditoId, 100m, efectivoId, usuario, turnoAbierto.Valor))).EsExitoso);

        var ficha = (await Send(new ObtenerCredito(creditoId))).Valor;
        Assert.Equal(1112m, ficha.SaldoCapital);

        using (var scope = boot.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            var asientos = await db.AsientosContables.Include(a => a.Partidas).ToListAsync();
            Assert.Equal(2, asientos.Count);
            Assert.All(asientos, a => Assert.Equal(a.TotalDebe, a.TotalHaber));
            Assert.Contains(asientos, a => a.TotalDebe == 1200m);
            Assert.Contains(asientos, a => a.TotalDebe == 100m);
            var turno = await db.TurnosCaja.SingleAsync(t => t.Id == turnoAbierto.Valor);
            Assert.Equal(8900m, turno.SaldoSistema);
        }
    }
}
