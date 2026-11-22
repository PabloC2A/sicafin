using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Controls.Layout;
using SICAFIN.Desktop.Navigation.Models;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Shell;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.ViewModels.Inicio;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Desktop.Views.Inicio;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.E2E;

public sealed class InicioRolesPersonalizadosTests : E2EJourneyTest
{
    private const string Clave = "Acceso-local-2026!";

    [Fact]
    public async Task RolesInicialesPersistidos_AutenticanYComponenInicioConSuMenu()
    {
        var mundo = await MundoLogueadoAsync("roles-iniciales");
        var socio = await SocioActivoAsync(mundo, "1101010104");
        var titular = await Send(mundo, new ConsultarCliente(socio));
        Exitoso(titular, "leer titular del ahorro");
        var turno = await TurnoAbiertoAsync(mundo, 1000m);
        var efectivo = await Db(mundo, db => db.MediosPago.Where(m => m.EsEfectivo).Select(m => m.Id).FirstAsync());
        var producto = await Send(mundo, new CrearProductoAhorro("Ahorro matriz Inicio", "Vista", 0m,
            mundo.Usuario, RetieneImpuesto: false, NombreCorto: "MIN"));
        Exitoso(producto, "crear producto de ahorro");
        Exitoso(await Send(mundo, new AbrirCuentaAhorro(socio, producto.Valor, mundo.Usuario, 125.25m, efectivo, turno)),
            "registrar saldo sintético del ranking");
        var roles = await Send(mundo, new SICAFIN.Application.Seguridad.Consultas.ListarRoles());
        Exitoso(roles, "leer roles iniciales persistidos");
        foreach (var nombre in new[] { "Administrador", "Gerente", "Contador", "Cajero" })
        {
            var rol = Assert.Single(roles.Valor, r => r.Nombre == nombre);
            var codigo = nombre.ToLowerInvariant();
            if (codigo == "administrador") codigo = "elena.vargas";
            Exitoso(await Send(mundo, new RegistrarUsuario(codigo, "Elena Vargas", Clave, rol.Id, mundo.Usuario)), "registrar perfil inicial");
            var login = await Autenticar(mundo, codigo);
            List<BloqueInicio> bloques = [BloqueInicio.Turno, BloqueInicio.Proyeccion, BloqueInicio.Socios, BloqueInicio.Mora, BloqueInicio.Vencimientos];
            if (nombre != "Cajero") bloques.AddRange([BloqueInicio.Resumen, BloqueInicio.Flujo]);
            if (nombre == "Administrador") bloques.AddRange([BloqueInicio.Ranking, BloqueInicio.SupervisionCaja]);
            await RevisarInicio(mundo, login, [.. bloques], true, true, true, nombre == "Administrador", titular.Valor.NombreCompleto);
        }
    }

    [Fact]
    public async Task RolMixto_CreadoYAsignadoDesdeDesktop_ReautenticaConInicioYMenuEquivalentes()
    {
        var mundo = await MundoLogueadoAsync("rol-mixto");
        string[] permisos = [Permisos.ClientesConsultar, Permisos.AhorrosOperar,
            Permisos.InicioInstitucional, Permisos.ReportesVer];
        Guid mixto;
        using (var scope = mundo.Boot.Services.CreateScope())
        using (var nav = new NavigationStore())
        {
            var servicios = scope.ServiceProvider;
            var sesion = servicios.GetRequiredService<SesionActual>();
            sesion.Iniciar(mundo.Sesion);
            var roles = new RolesViewModel(servicios.GetRequiredService<IMediator>(), sesion, nav);
            try
            {
                await roles.CargaActual;
                roles.NombreRol = "Atención y seguimiento";
                foreach (var opcion in roles.Permisos) opcion.Seleccionado = permisos.Contains(opcion.Nombre);
                await roles.CrearRolCommand.ExecuteAsync(null);
                var creado = Assert.Single(roles.Roles, r => r.Nombre == "Atención y seguimiento");
                Assert.Equal(permisos.Order(), creado.Permisos.Order());
                mixto = creado.Id;
            }
            finally { roles.Desactivar(); }
        }

        var minimo = await Send(mundo, new CrearRol("Lectura de reportes", null, [Permisos.ReportesVer], mundo.Usuario));
        Exitoso(minimo, "crear rol inicial");
        var usuario = await Send(mundo, new RegistrarUsuario("camila.mendoza", "Camila Mendoza", Clave, minimo.Valor, mundo.Usuario));
        Exitoso(usuario, "registrar usuario");
        await AsignarDesdeDesktop(mundo, usuario.Valor, mixto);
        var primera = await Autenticar(mundo, "camila.mendoza");
        Assert.Equal(mixto, primera.RolId);
        var vista = await RevisarInicio(mundo, primera, [BloqueInicio.Turno, BloqueInicio.Proyeccion,
            BloqueInicio.Socios, BloqueInicio.Resumen, BloqueInicio.Flujo], true, true, true);

        // Un nombre coincidente con un rol inicial tampoco concede permisos adicionales.
        var equivalente = await Send(mundo, new CrearRol("Cajero de atención", null, permisos, mundo.Usuario));
        Exitoso(equivalente, "crear rol con otro nombre");
        await AsignarDesdeDesktop(mundo, usuario.Valor, equivalente.Valor);
        var segunda = await Autenticar(mundo, "camila.mendoza");
        Assert.NotEqual(primera.Rol, segunda.Rol);
        Assert.Equal(vista, await RevisarInicio(mundo, segunda, [BloqueInicio.Turno, BloqueInicio.Proyeccion,
            BloqueInicio.Socios, BloqueInicio.Resumen, BloqueInicio.Flujo], true, true, true));

        await AsignarDesdeDesktop(mundo, usuario.Valor, minimo.Valor);
        var reducida = await Autenticar(mundo, "camila.mendoza");
        await RevisarInicio(mundo, reducida, [], false, false, true);
        Assert.False((await Send(mundo, new SICAFIN.Application.Inicio.ObtenerResumenInicio(), reducida)).EsExitoso);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task RolPersonalizado_SeparaLecturaYOperacion_YAceptaCapitalizacion(bool operacion, bool mayusculas)
    {
        var mundo = await MundoLogueadoAsync($"rol-{operacion}-{mayusculas}");
        var permiso = operacion ? Permisos.AhorrosOperar : Permisos.ClientesConsultar;
        if (mayusculas) permiso = permiso.ToUpperInvariant();
        var rol = await Send(mundo, new CrearRol("Operador de atención", null, [permiso], mundo.Usuario));
        Exitoso(rol, "crear rol granular");
        Exitoso(await Send(mundo, new RegistrarUsuario("diego.salas", "Diego Salas", Clave, rol.Valor, mundo.Usuario)), "registrar usuario");
        var login = await Autenticar(mundo, "diego.salas");
        await RevisarInicio(mundo, login, operacion ? [BloqueInicio.Turno, BloqueInicio.Proyeccion] : [BloqueInicio.Socios],
            !operacion, operacion, false);
    }

    private static async Task<SesionDto> Autenticar(Mundo mundo, string codigo)
    {
        var login = await Send(mundo, new AutenticarUsuario(codigo, Clave));
        Exitoso(login, "reautenticar con rol persistido");
        return login.Valor;
    }

    private static async Task AsignarDesdeDesktop(Mundo mundo, Guid usuarioId, Guid rolId)
    {
        using var scope = mundo.Boot.Services.CreateScope();
        using var nav = new NavigationStore();
        var servicios = scope.ServiceProvider;
        var sesion = servicios.GetRequiredService<SesionActual>();
        sesion.Iniciar(mundo.Sesion);
        var usuarios = new UsuariosViewModel(servicios.GetRequiredService<IMediator>(), sesion, nav);
        try
        {
            await usuarios.CargaActual;
            usuarios.UsuarioSeleccionado = Assert.Single(usuarios.Usuarios, u => u.Id == usuarioId);
            usuarios.RolId = rolId;
            await usuarios.AsignarRolCommand.ExecuteAsync(null);
            var confirmacion = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
            var terminada = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            usuarios.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(usuarios.Ocupado) && !usuarios.Ocupado) terminada.TrySetResult();
            };
            confirmacion.ConfirmCommand.Execute(null);
            await terminada.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal(rolId, Assert.Single(usuarios.Usuarios, u => u.Id == usuarioId).RolId);
        }
        finally { usuarios.Desactivar(); }
    }

    private static async Task<string> RevisarInicio(Mundo mundo, SesionDto login, BloqueInicio[] bloques,
        bool socios, bool caja, bool reportes, bool administracion = false, string? titularRanking = null)
    {
        var resultado = string.Empty;
        await HeadlessAvalonia.EjecutarAsync(async () =>
        {
            using var scope = mundo.Boot.Services.CreateScope();
            var servicios = scope.ServiceProvider;
            var sesion = servicios.GetRequiredService<SesionActual>();
            sesion.Iniciar(login);
            using var shell = servicios.GetRequiredService<MainShellViewModel>();
            var vm = Assert.IsType<InicioViewModel>(shell.CurrentViewModel);
            await vm.CargaActual;
            Assert.Null(vm.ErrorConsulta);
            Assert.Empty(vm.ErroresBloques);
            Assert.Equal(bloques.Order(), vm.BloquesVisibles.Order());
            var header = new Header { DataContext = shell };
            var vista = new InicioView { DataContext = vm };
            var ventana = new Window { Width = 1100, Height = 800, Content = new StackPanel { Children = { header, vista } } };
            try
            {
                ventana.Show(); Dispatcher.UIThread.RunJobs(); ventana.UpdateLayout();
                Assert.Equal(caja, vista.FindControl<Control>("CajaGrid")!.IsEffectivelyVisible);
                if (titularRanking is not null)
                {
                    var ranking = vista.FindControl<ItemsControl>("MayoresAhorrosFilas")!;
                    var puedeVerRanking = bloques.Contains(BloqueInicio.Ranking);
                    Assert.Equal(puedeVerRanking, ranking.IsEffectivelyVisible);
                    if (puedeVerRanking)
                    {
                        var fila = Assert.Single(vm.Complementarios.MayoresAhorros);
                        Assert.Equal(titularRanking, fila.Nombre);
                        Assert.Equal("$125.25", fila.SaldoTexto);
                    }
                    else Assert.Empty(vm.Complementarios.MayoresAhorros);
                }
                Assert.Null(vista.FindControl<ItemsControl>("AccesosInicio"));
                Assert.Equal(socios, shell.PuedeNavegarA(Rutas.Socios));
                Assert.Equal(caja, shell.PuedeNavegarA(Rutas.TurnoCaja));
                Assert.Equal(reportes, shell.PuedeNavegarA(Rutas.Reportes));
                var botones = header.GetVisualDescendants().OfType<Button>().ToArray();
                Assert.Equal(reportes, Assert.Single(botones, b => AutomationProperties.GetName(b) == "Reportes").IsEffectivelyVisible);
                // Gerente conserva catálogos; por ello puede abrir Administración sin gestionar roles.
                Assert.Equal(shell.PuedeNavegarA(Rutas.Administracion),
                    Assert.Single(botones, b => AutomationProperties.GetName(b) == "Administración").IsEffectivelyVisible);
                var institucion = header.FindControl<Button>("MenuInstitucion")!;
                Assert.Equal(socios || caja, institucion.IsEffectivelyVisible);
                var opciones = Assert.IsType<MenuFlyout>(institucion.Flyout).Items.OfType<MenuItem>().ToArray();
                Assert.Equal(socios, Assert.Single(opciones, m => Equals(m.Header, "Socios")).IsVisible);
                Assert.Equal(caja, Assert.Single(opciones, m => Equals(m.Header, "Caja")).IsVisible);
                Assert.Equal(administracion, shell.PuedeNavegarA(Rutas.RolesPermisos));
                if (!administracion)
                {
                    shell.NavigateToCommand.Execute(Rutas.RolesPermisos);
                    Assert.Same(vm, shell.CurrentViewModel);
                }
                Assert.All(shell.SidebarViewModel.FlatItems.OfType<NavigationItem>(), i => Assert.True(shell.PuedeNavegarA(i.RouteKey)));
                resultado = string.Join('|', vm.BloquesVisibles.Order())
                    + ";" + string.Join('|', opciones.Where(m => m.IsVisible).Select(m => m.Header));
            }
            finally { ventana.Close(); vm.Desactivar(); }
        });
        return resultado;
    }
}
