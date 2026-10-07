using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Application.Notificaciones;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Personal;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Desktop;

/// <summary>
/// Integración de journeys (parte 19): buzón de notificaciones, lecturas de cartera y ciclo de usuario.
/// </summary>
[Collection("BootstrapLifecycle")]
public sealed class E2EJourneys19Tests : E2EJourneyTest
{
    private sealed class FechaPrueba : IFechaOperativa
    {
        public DateOnly Hoy => new(2026, 10, 3);
        public DateTime Ahora => new(2026, 10, 3, 12, 0, 0);
    }

    private const string ClaveAdmin = "E2E-admin-local-2026";

    private sealed class Mundo(BootstrapResult boot)
    {
        public BootstrapResult Boot { get; } = boot;
        public SesionDto Sesion { get; set; } = null!;
        public string Usuario => Sesion.Codigo;
    }

    private BootstrapResult Arrancar(string nombre)
    {
        var dir = Path.Combine(Path.GetTempPath(), $"sicafin-e2e19-{nombre}-" + Guid.NewGuid().ToString("N"));
        return Own(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "e2e.db"),
            claveDbOverride: $"E2E19-{nombre}-local",
            claveAdminOverride: ClaveAdmin,
            rutaLogsOverride: dir,
            configureServicesOverride: s => s.AddSingleton<IFechaOperativa, FechaPrueba>()), dir);
    }

    private async Task<Mundo> MundoLogueadoAsync(string nombre)
    {
        var mundo = new Mundo(Arrancar(nombre));
        using (var login = mundo.Boot.Services.CreateScope())
        {
            var mediador = login.ServiceProvider.GetRequiredService<IMediator>();
            var sesion = login.ServiceProvider.GetRequiredService<SesionActual>();
            var vm = new LoginViewModel(mediador, sesion) { CodigoCajero = "admin", Password = ClaveAdmin };
            SesionDto? dto = null;
            vm.LoginSucceeded += d => dto = d;
            await vm.LoginCommand.ExecuteAsync(null);
            Assert.NotNull(dto);
            mundo.Sesion = dto!;
        }
        return mundo;
    }

    private static async Task<Resultado<T>> Send<T>(Mundo mundo, IRequest<Resultado<T>> mensaje)
    {
        using var scope = mundo.Boot.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<SesionActual>().Iniciar(mundo.Sesion);
        return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(mensaje);
    }

    private static async Task<T> Db<T>(Mundo mundo, Func<SicafinDbContext, Task<T>> leer)
    {
        using var scope = mundo.Boot.Services.CreateScope();
        return await leer(scope.ServiceProvider.GetRequiredService<SicafinDbContext>());
    }

    private static void Exitoso<T>(Resultado<T> r, string paso) =>
        Assert.True(r.EsExitoso, $"{paso}: " + string.Join(" | ", r.Errores.Select(e => e.Mensaje)));

    private static async Task<(Guid SocioId, Guid CreditoId)> SocioConCreditoActivoAsync(Mundo mundo, string doc)
    {
        var usuario = mundo.Usuario;
        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));
        var socio = await Send(mundo, new RegistrarCliente(doc, "Cedula", "E2E", "Cartera", sucursalId, usuario));
        Exitoso(socio, "RegistrarCliente");
        Exitoso(await Send(mundo, new AprobarCliente(socio.Valor, usuario)), "AprobarCliente");

        Guid productoId, cajaId, personalId, efectivoId;
        using (var scope = mundo.Boot.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            var prod = SICAFIN.Domain.Productos.ProductoCredito.Crear("E2E", 12m, 100m, 10000m, 24, 24m, false);
            var caja = Caja.Crear("E2E", sucursalId);
            var personal = Personal.Crear("E2E", "Cajero", "1710034065", "0999999999", sucursalId, false);
            db.ProductosCredito.Add(prod);
            db.Cajas.Add(caja);
            db.Personal.Add(personal);
            await db.SaveChangesAsync();
            productoId = prod.Id; cajaId = caja.Id; personalId = personal.Id;
            efectivoId = db.MediosPago.First(m => m.EsEfectivo).Id;
        }
        var solicitud = await Send(mundo, new SolicitarCredito(socio.Valor, productoId, 1200m, 12, usuario));
        Exitoso(solicitud, "SolicitarCredito");
        Exitoso(await Send(mundo, new AprobarCredito(solicitud.Valor, usuario)), "AprobarCredito");
        var turno = await Send(mundo, new AbrirTurno(cajaId, personalId, 20000m, usuario));
        Exitoso(turno, "AbrirTurno");
        Exitoso(await Send(mundo, new DesembolsarCredito(solicitud.Valor, efectivoId, usuario, turno.Valor)),
            "DesembolsarCredito");
        return (socio.Valor, solicitud.Valor);
    }

    [Fact]
    public async Task Journey_Buzon_LeerYMarcarLeida_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("buzon");
        var usuario = mundo.Usuario;
        Guid sucursalId = await Db(mundo, db => Task.FromResult(db.Sucursales.First().Id));

        var (_, creditoId) = await SocioConCreditoActivoAsync(mundo, "1101010112");
        var reest = await Send(mundo, new SolicitarReestructura(creditoId, TipoReestructura.ExtensionPlazo,
            6, 0, null, "Alivio", usuario));
        Exitoso(reest, "SolicitarReestructura");

        var pendientes = await Send(mundo, new ListarPendientes(sucursalId));
        Exitoso(pendientes, "ListarPendientes");
        var aviso = Assert.Single(pendientes.Valor, n => n.ReferenciaId == reest.Valor);
        Assert.Contains("aproba", aviso.Mensaje.ToLowerInvariant());

        Exitoso(await Send(mundo, new MarcarNotificacionLeida(aviso.Id, usuario)), "MarcarNotificacionLeida");

        var restantes = await Send(mundo, new ListarPendientes(sucursalId));
        Exitoso(restantes, "ListarPendientes(2)");
        Assert.DoesNotContain(restantes.Valor, n => n.Id == aviso.Id);
    }

    [Fact]
    public async Task Journey_Cartera_LecturasCoherentes_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("lecturas");

        var (socioId, creditoId) = await SocioConCreditoActivoAsync(mundo, "1701234575");

        var detalle = await Send(mundo, new ObtenerCredito(creditoId));
        Exitoso(detalle, "ObtenerCredito");
        Assert.Equal("Activo", detalle.Valor.Estado);
        Assert.True(detalle.Valor.EstaActivo);
        Assert.Equal(1200m, detalle.Valor.SaldoCapital);
        Assert.NotEmpty(detalle.Valor.Cuotas);

        var lista = await Send(mundo, new ListarCreditos(socioId));
        Exitoso(lista, "ListarCreditos");
        Assert.Contains(lista.Valor, c => c.Id == creditoId);

        var vencida = await Send(mundo, new ListarCarteraVencida());
        Exitoso(vencida, "ListarCarteraVencida");
        Assert.Empty(vencida.Valor);
    }

    [Fact]
    public async Task Journey_Usuario_ClaveYDesactivacion_PuntaAPunta()
    {
        var mundo = await MundoLogueadoAsync("ciclo");
        var admin = mundo.Usuario;

        Guid rolId = await Db(mundo, db => Task.FromResult(db.Roles.First().Id));
        var creado = await Send(mundo, new RegistrarUsuario("e2e.operador", "E2E Operador", "Op12345*", rolId, admin));
        Exitoso(creado, "RegistrarUsuario");

        Exitoso(await Send(mundo, new CambiarClave(creado.Valor, "Op12345*", "Op67890*")), "CambiarClave");

        var loginNuevo = await Send(mundo, new AutenticarUsuario("e2e.operador", "Op67890*"));
        Exitoso(loginNuevo, "AutenticarUsuario(nueva clave)");
        Assert.Equal("e2e.operador", loginNuevo.Valor.Codigo);

        Exitoso(await Send(mundo, new DesactivarUsuario(creado.Valor, admin)), "DesactivarUsuario");

        var loginBloqueado = await Rejected(mundo.Boot, () => Send(mundo, new AutenticarUsuario("e2e.operador", "Op67890*")), "Credenciales inválidas");
        Assert.False(loginBloqueado.EsExitoso, "Usuario desactivado no debe autenticarse");
    }
}
