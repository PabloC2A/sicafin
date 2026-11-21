using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Avalonia;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Common;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Desktop.Controls.Forms;
using SICAFIN.Desktop.Controls.Wizard;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Shell;
using SICAFIN.Desktop.ViewModels.Configuracion;
using SICAFIN.Desktop.ViewModels.Creditos;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Desktop.ViewModels.Socios;
using SICAFIN.Desktop.Views.Creditos;
using SICAFIN.Desktop.Views.Configuracion;
using SICAFIN.Desktop.Views.Dialogs;
using SICAFIN.Desktop.Views.Seguridad;
using SICAFIN.Desktop.Views.Socios;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Infrastructure.Persistence;

using SICAFIN.Tests.Soporte;

using SICAFIN.Tests.E2E;

namespace SICAFIN.Tests.Desktop;

/// <summary>Vistas XAML, bindings, acciones de controles y navegación reales sobre SQLite temporal.</summary>
public sealed class E2EUiJourneysTests : E2EJourneyTest
{
    private const string Password = "E2E-admin-local-2026";
    private static readonly string[] AccionesLibreta = ["Ajustes", "Depositar", "Retirar", "Depositar", "Ajustes"];
    private static readonly (string Accion, decimal Monto, decimal Saldo)[] MovimientosLibreta = [("Depositar", 100m, 100m), ("Retirar", 20m, 80m)];
    private sealed class Fecha : IFechaOperativa
    {
        public DateOnly Hoy => new(2026, 10, 3);
        public DateTime Ahora => new(2026, 10, 3, 12, 0, 0);
    }

    private BootstrapResult Start(bool aislarAtajos = false)
    {
        var dir = Path.Combine(CarpetasPrueba.Raiz, "sicafin-e2e-ui-" + Guid.NewGuid().ToString("N"));
        return Own(PlanContablePrueba.Con(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "ui.db"), claveDbOverride: "E2E-ui-local",
            claveAdminOverride: Password, rutaLogsOverride: dir,
            configureServicesOverride: s =>
            {
                s.AddSingleton<IFechaOperativa, Fecha>();
                if (aislarAtajos)
                    s.AddSingleton<IServicioAtajosTeclado>(_ => new ServicioAtajosTeclado(Path.Combine(dir, "atajos.json")));
            })), dir);
    }

    private static T Control<T>(Visual root, string name) where T : Control =>
        root.GetVisualDescendants().OfType<T>().Single(c => AutomationProperties.GetName(c) == name);

    private static async Task Click(Button button)
    {
        Assert.True(button.IsEffectivelyEnabled);
        var command = button.Command;
        ((IInvokeProvider)new ButtonAutomationPeer(button)).Invoke();
        Dispatcher.UIThread.RunJobs();
        if (command is IAsyncRelayCommand { ExecutionTask: { } task })
            await task.WaitAsync(TimeSpan.FromSeconds(15));
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task Wait(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (!condition() && DateTime.UtcNow < deadline) await Task.Delay(10);
        Assert.True(condition(), "La interfaz no alcanzó el estado esperado en 15 segundos.");
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task SelectMenu(Window window, MenuFlyout flyout, MenuItem item)
    {
        var parent = flyout.Items.OfType<MenuItem>().Single(p => p.Items.Contains(item));
        parent.IsSubMenuOpen = true;
        Dispatcher.UIThread.RunJobs();
        Assert.True(item.Focus());
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Dispatcher.UIThread.RunJobs();
        if (item.Command is IAsyncRelayCommand { ExecutionTask: { } task })
            await task.WaitAsync(TimeSpan.FromSeconds(15));
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task<MainShellViewModel> Login(Window window, string password = Password)
    {
        var view = Assert.IsType<LoginView>(window.Content);
        view.FindControl<TextBox>("UsuarioInput")!.SetCurrentValue(TextBox.TextProperty, "admin");
        view.FindControl<PasswordField>("LoginPassword")!.SetCurrentValue(PasswordField.TextProperty, password);
        await Click(Control<Button>(view, "Entrar al sistema"));
        return Assert.IsType<MainShellViewModel>(Assert.IsType<MainShellView>(window.Content).DataContext);
    }

    [Fact]
    public Task Journey_UI_AtajoDeCaja_EnfocaLaPaginaYTabEntraEnSuContenido() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start(aislarAtajos: true);
        var window = new Window { Width = 1150, Height = 760 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin();
            window.Show();
            var shell = await Login(window);
            await Wait(() => !shell.IsBusy);
            Assert.True(shell.PuedeNavegarA(Rutas.TurnoCaja));
            var vista = Assert.IsType<MainShellView>(window.Content);
            var pagina = vista.FindControl<ContentControl>("PageContent")!;
            var anterior = shell.CurrentViewModel;
            var origen = vista.GetVisualDescendants().OfType<Button>()
                .First(b => b.IsEffectivelyVisible && AutomationProperties.GetName(b) == "Inicio");
            Assert.True(origen.Focus());

            var modificador = OperatingSystem.IsMacOS() ? RawInputModifiers.Meta : RawInputModifiers.Control;
            var gesto = modificador | RawInputModifiers.Alt;
            window.KeyPress(Key.V, gesto, PhysicalKey.V, null);
            window.KeyRelease(Key.V, gesto, PhysicalKey.V, null);
            await Wait(() => shell.CurrentViewModel is SICAFIN.Desktop.ViewModels.Ventanilla.VentanillaViewModel);
            Assert.NotSame(anterior, shell.CurrentViewModel);
            Assert.Same(pagina, window.FocusManager!.GetFocusedElement());

            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            Assert.Contains(window.FocusManager.GetFocusedElement() as Visual, pagina.GetVisualDescendants());
        }
        finally { window.Close(); }

    });

    [Fact]
    public Task Journey_UI_LoginErrorLoginExitosoYCierreDeSesion() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1200, Height = 900 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin();
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var view = Assert.IsType<LoginView>(window.Content);
            var vm = Assert.IsType<LoginViewModel>(view.DataContext);
            view.FindControl<TextBox>("UsuarioInput")!.SetCurrentValue(TextBox.TextProperty, "admin");
            view.FindControl<PasswordField>("LoginPassword")!.SetCurrentValue(PasswordField.TextProperty, "incorrecta");
            await Click(Control<Button>(view, "Entrar al sistema"));
            Assert.Same(view, window.Content);
            Assert.False(boot.Services.GetRequiredService<SesionActual>().Autenticado);
            Assert.False(string.IsNullOrWhiteSpace(vm.ErrorMessage));
            Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), t => t.IsVisible && t.Text == vm.ErrorMessage);

            var shell = await Login(window);
            Assert.True(boot.Services.GetRequiredService<SesionActual>().Autenticado);
            Assert.Empty(vm.Password);
            shell.LogoutCommand.Execute(null);
            Assert.IsType<LoginView>(window.Content);
            Assert.False(boot.Services.GetRequiredService<SesionActual>().Autenticado);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Journey_UI_CambiarClaveYVolverAEntrar() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1200, Height = 900 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin();
            window.Show();
            var shell = await Login(window);
            shell.NavigateToCommand.Execute(Rutas.CambiarClave);
            Dispatcher.UIThread.RunJobs();
            var shellView = Assert.IsType<MainShellView>(window.Content);
            await Wait(() => shellView.GetVisualDescendants().OfType<ClaveView>().Any());
            var view = shellView.GetVisualDescendants().OfType<ClaveView>().Single();
            view.FindControl<PasswordField>("campoActual")!.SetCurrentValue(PasswordField.TextProperty, Password);
            view.FindControl<PasswordField>("campoNueva")!.SetCurrentValue(PasswordField.TextProperty, "Nueva-clave-E2E-123");
            view.FindControl<PasswordField>("campoConfirmacion")!.SetCurrentValue(PasswordField.TextProperty, "Nueva-clave-E2E-123");
            await Click(Control<Button>(view, "Actualizar contraseña"));
            await Wait(() => window.Content is LoginView);
            var login = Assert.IsType<LoginView>(window.Content);
            Assert.Contains("Clave actualizada", Assert.IsType<LoginViewModel>(login.DataContext).AvisoSesion);
            Dispatcher.UIThread.RunJobs();
            await Wait(() => login.GetVisualDescendants().OfType<Button>()
                .Any(b => AutomationProperties.GetName(b) == "Entrar al sistema"));
            login.FindControl<TextBox>("UsuarioInput")!.SetCurrentValue(TextBox.TextProperty, "admin");
            login.FindControl<PasswordField>("LoginPassword")!.SetCurrentValue(PasswordField.TextProperty, Password);
            await Click(Control<Button>(login, "Entrar al sistema"));
            Assert.IsType<LoginView>(window.Content);
            await Login(window, "Nueva-clave-E2E-123");
            using var scope = boot.Services.CreateScope();
            var auditorias = await scope.ServiceProvider.GetRequiredService<SicafinDbContext>().AuditoriaComandos.AsNoTracking()
                .Where(a => a.Accion == "AutenticarUsuario" || a.Accion == "CambiarClave").ToListAsync();
            Assert.Contains(auditorias, a => a.Accion == "CambiarClave");
            Assert.DoesNotContain(auditorias, a => a.Trama != null &&
                (a.Trama.Contains(Password) || a.Trama.Contains("Nueva-clave-E2E-123")));
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Journey_UI_CuentaRevocadaCierraLaPantallaActiva() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1200, Height = 900 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin();
            window.Show();
            var shell = await Login(window);
            shell.NavigateToCommand.Execute(Rutas.UsuariosSistema);
            Assert.IsType<UsuariosViewModel>(shell.CurrentViewModel);

            using (var otroAmbito = boot.Services.CreateScope())
            {
                var db = otroAmbito.ServiceProvider.GetRequiredService<SicafinDbContext>();
                var cuenta = await db.Usuarios.SingleAsync(u => u.Codigo == "admin");
                cuenta.Bloquear();
                await db.SaveChangesAsync();
            }

            await Wait(() => window.Content is LoginView);
            var login = Assert.IsType<LoginView>(window.Content);
            Assert.Contains("Vuelva a ingresar", Assert.IsType<LoginViewModel>(login.DataContext).AvisoSesion);
            Assert.False(boot.Services.GetRequiredService<SesionActual>().Autenticado);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Journey_UI_RecuperacionCancelaYRevalidaCredenciales() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1200, Height = 900 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin();
            window.Show();
            var shell = await Login(window);
            shell.NavigateToCommand.Execute(Rutas.Respaldos);
            var vm = Assert.IsType<RespaldosViewModel>(shell.CurrentViewModel);
            await Wait(() => window.GetVisualDescendants().OfType<RespaldosView>().Any());
            var view = window.GetVisualDescendants().OfType<RespaldosView>().Single();
            await Click(Control<Button>(view, "Crear respaldo"));
            vm.SeleccionarCommand.Execute(Assert.Single(vm.Respaldos));
            var preparar = Control<Button>(view, "Preparar recuperación");
            await Click(preparar);
            var cancelar = Control<Button>(view, "Cancelar revisión de recuperación");
            Assert.Same(cancelar, window.FocusManager!.GetFocusedElement());
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Dispatcher.UIThread.RunJobs();
            Assert.False(vm.RevisandoRecuperacion);
            Assert.False(vm.RecuperacionPendiente);

            await Click(preparar);
            var clave = view.FindControl<PasswordField>("ClaveRecuperacionInput")!;
            var confirmar = Control<Button>(view, "Confirmar preparación de recuperación");
            clave.SetCurrentValue(PasswordField.TextProperty, "clave-incorrecta");
            await Click(confirmar);
            Assert.True(vm.RevisandoRecuperacion);
            Assert.False(vm.RecuperacionPendiente);
            Assert.Empty(vm.ClaveRecuperacion);

            clave.SetCurrentValue(PasswordField.TextProperty, Password);
            await Click(confirmar);
            Assert.False(vm.RevisandoRecuperacion);
            Assert.True(vm.RecuperacionPendiente);
            Assert.Empty(vm.ClaveRecuperacion);
            await Click(Control<Button>(view, "Cancelar recuperación"));
            Assert.False(vm.RecuperacionPendiente);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Journey_UI_Desbloqueo_RechazaClaveIncorrectaYReautentica() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1200, Height = 900 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin();
            window.Show();
            var shell = await Login(window);
            shell.SesionBloqueada = true;
            Dispatcher.UIThread.RunJobs();
            var shellView = Assert.IsType<MainShellView>(window.Content);
            var password = shellView.FindControl<PasswordField>("SessionUnlockPassword")!;
            password.SetCurrentValue(PasswordField.TextProperty, "incorrecta");
            await Click(Control<Button>(shellView, "Desbloquear sesión"));
            Assert.True(shell.SesionBloqueada);
            Assert.NotEmpty(shell.ErrorDesbloqueo);
            password.SetCurrentValue(PasswordField.TextProperty, Password);
            await Click(Control<Button>(shellView, "Desbloquear sesión"));
            Assert.False(shell.SesionBloqueada);
            Assert.Empty(shell.ClaveDesbloqueo);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Journey_UI_GestorUsuariosPuedeRegistrarSinGestionarRoles() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1400, Height = 1000 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin();
            window.Show();
            var shell = await Login(window);
            using (var setup = boot.Services.CreateScope())
            {
                var mediator = setup.ServiceProvider.GetRequiredService<IMediator>();
                var rol = await mediator.Send(new SICAFIN.Application.Seguridad.Comandos.CrearRol(
                    "Gestor UI", "Prueba", [SICAFIN.Domain.Seguridad.Permisos.AdminUsuarios,
                        SICAFIN.Domain.Seguridad.Permisos.ClientesConsultar], "admin"));
                Assert.True(rol.EsExitoso);
                Assert.True((await mediator.Send(new SICAFIN.Application.Seguridad.Comandos.CrearRol(
                    "Consulta UI", "Prueba", [SICAFIN.Domain.Seguridad.Permisos.ClientesConsultar], "admin"))).EsExitoso);
                var usuario = await mediator.Send(new SICAFIN.Application.Seguridad.Comandos.RegistrarUsuario(
                    "gestorui", "Gestor UI", "Prueba123!", rol.Valor, "admin"));
                Assert.True(usuario.EsExitoso);
            }
            shell.LogoutCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            var login = Assert.IsType<LoginView>(window.Content);
            login.FindControl<TextBox>("UsuarioInput")!.SetCurrentValue(TextBox.TextProperty, "gestorui");
            login.FindControl<PasswordField>("LoginPassword")!.SetCurrentValue(PasswordField.TextProperty, "Prueba123!");
            await Wait(() => login.GetVisualDescendants().OfType<Button>().Any(b => AutomationProperties.GetName(b) == "Entrar al sistema"));
            await Click(Control<Button>(login, "Entrar al sistema"));
            var shellView = Assert.IsType<MainShellView>(window.Content);
            shell = Assert.IsType<MainShellViewModel>(shellView.DataContext);
            shell.NavigateToCommand.Execute(Rutas.UsuariosSistema);
            var vm = Assert.IsType<UsuariosViewModel>(shell.CurrentViewModel);
            await vm.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            Assert.NotEmpty(vm.Roles);
            Assert.DoesNotContain(vm.Roles, rol => rol.Nombre == "Administrador");
            Dispatcher.UIThread.RunJobs();
            var vista = shellView.GetVisualDescendants().OfType<UsuariosView>().Single();
            await Click(Control<Button>(vista, "Nuevo usuario"));
            Dispatcher.UIThread.RunJobs();
            await Wait(() => shellView.GetVisualDescendants().OfType<UsuarioRegistroView>().Any());
            var formulario = shellView.GetVisualDescendants().OfType<UsuarioRegistroView>().Single();
            formulario.FindControl<TextBox>("campoCodigo")!.SetCurrentValue(TextBox.TextProperty, "nuevouitest");
            formulario.FindControl<TextBox>("campoNombres")!.SetCurrentValue(TextBox.TextProperty, "Nuevo usuario UI");
            formulario.FindControl<PasswordField>("campoClave")!.SetCurrentValue(PasswordField.TextProperty, "Prueba123!");
            formulario.FindControl<ComboBox>("campoRol")!.SelectedIndex = 0;
            await Click(Control<Button>(formulario, "Guardar"));
            await Wait(() => vm.Usuarios.Any(u => u.Codigo == "nuevouitest"));
            using var verificar = boot.Services.CreateScope();
            var db = verificar.ServiceProvider.GetRequiredService<SicafinDbContext>();
            var guardado = await db.Usuarios.AsNoTracking().SingleAsync(u => u.Codigo == "nuevouitest");
            Dispatcher.UIThread.RunJobs();
            var lista = vista.GetVisualDescendants().OfType<ListBox>().Single();
            lista.SelectedItem = vm.Usuarios.Single(u => u.Codigo == "admin");
            Dispatcher.UIThread.RunJobs();
            Assert.True(vm.CuentaFueraDeAlcance);
            Assert.False(vm.PuedeAsignarRol);
            Assert.False(vm.PuedeBloquearSeleccionado);
            Assert.False(vm.PuedeDesactivarSeleccionado);
            lista.SelectedItem = vm.Usuarios.Single(u => u.Id == guardado.Id);
            Dispatcher.UIThread.RunJobs();
            var selector = Control<ComboBox>(vista, "Rol a asignar");
            var otroRol = vm.Roles.First(r => r.Id != guardado.RolId);
            selector.SelectedItem = otroRol;
            await Click(Control<Button>(vista, "Asignar rol"));
            Dispatcher.UIThread.RunJobs();
            await Wait(() => shellView.GetVisualDescendants().OfType<ConfirmationDialogView>().Any());
            var confirmar = shellView.GetVisualDescendants().OfType<ConfirmationDialogView>().Single();
            var boton = confirmar.GetVisualDescendants().OfType<Button>()
                .Single(b => b.IsVisible && AutomationProperties.GetName(b) == "Asignar rol");
            await Click(boton);
            await Wait(() => vm.Usuarios.Any(u => u.Id == guardado.Id && u.RolId == otroRol.Id));
            Assert.Equal(otroRol.Id, (await db.Usuarios.AsNoTracking().SingleAsync(u => u.Id == guardado.Id)).RolId);

            async Task Accion(string nombre, string confirmarTexto, Func<bool> terminado)
            {
                lista.SelectedItem = vm.Usuarios.Single(u => u.Id == guardado.Id);
                Dispatcher.UIThread.RunJobs();
                await Click(Control<Button>(vista, nombre));
                Dispatcher.UIThread.RunJobs();
                await Wait(() => shellView.GetVisualDescendants().OfType<ConfirmationDialogView>().Any());
                var dialogo = shellView.GetVisualDescendants().OfType<ConfirmationDialogView>().Single();
                var aceptar = dialogo.GetVisualDescendants().OfType<Button>()
                    .Single(b => b.IsVisible && AutomationProperties.GetName(b) == confirmarTexto);
                await Click(aceptar);
                await Wait(terminado);
            }
            await Accion("Bloquear", "Bloquear", () => vm.Usuarios.Any(u => u.Id == guardado.Id && u.Bloqueado));
            Assert.True((await db.Usuarios.AsNoTracking().SingleAsync(u => u.Id == guardado.Id)).Bloqueado);
            await Accion("Desbloquear", "Desbloquear", () => vm.Usuarios.Any(u => u.Id == guardado.Id && !u.Bloqueado));
            Assert.False((await db.Usuarios.AsNoTracking().SingleAsync(u => u.Id == guardado.Id)).Bloqueado);
            await Accion("Revisar desactivación del usuario", "Desactivar", () => vm.Usuarios.Any(u => u.Id == guardado.Id && !u.Activo));
            Assert.False((await db.Usuarios.AsNoTracking().SingleAsync(u => u.Id == guardado.Id)).Activo);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Journey_UI_InactividadBloqueaYTerminaSesion() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        boot.Configuration["Security:Inactivity:WarningMinutes"] = "0.01";
        boot.Configuration["Security:Inactivity:LockMinutes"] = "0.04";
        boot.Configuration["Security:Inactivity:LogoutAfterLockMinutes"] = "0.04";
        var window = new Window { Width = 1200, Height = 900 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin();
            window.Show();
            var shell = await Login(window);
            await Wait(() => shell.SesionBloqueada);
            Dispatcher.UIThread.RunJobs();
            var view = Assert.IsType<MainShellView>(window.Content);
            var overlay = view.FindControl<Grid>("SessionLockOverlay")!;
            Assert.True(overlay.IsVisible);
            Assert.Null(shell.CurrentViewModel);
            Assert.False(boot.Services.GetRequiredService<SesionActual>().Autenticado);
            var focused = window.FocusManager!.GetFocusedElement() as Visual;
            Assert.NotNull(focused);
            Assert.Contains(overlay.GetVisualDescendants(), v => ReferenceEquals(v, focused));
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            Dispatcher.UIThread.RunJobs();
            var siguiente = window.FocusManager!.GetFocusedElement() as Visual;
            Assert.NotNull(siguiente);
            Assert.Contains(overlay.GetVisualDescendants(), v => ReferenceEquals(v, siguiente));
            await Wait(() => window.Content is LoginView);
            Assert.False(boot.Services.GetRequiredService<SesionActual>().Autenticado);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Journey_UI_CrearYDesactivarRol() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1400, Height = 1000 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin();
            window.Show();
            var shell = await Login(window);
            shell.NavigateToCommand.Execute(Rutas.RolesPermisos);
            var vm = Assert.IsType<RolesViewModel>(shell.CurrentViewModel);
            await vm.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            Dispatcher.UIThread.RunJobs();
            var shellView = Assert.IsType<MainShellView>(window.Content);
            var vista = shellView.GetVisualDescendants().OfType<RolesView>().Single();
            await Click(Control<Button>(vista, "Nuevo rol"));
            vista.FindControl<TextBox>("campoNombre")!.SetCurrentValue(TextBox.TextProperty, "Rol UI prueba");
            var grupo = vista.GetVisualDescendants().OfType<Expander>()
                .First(e => e.DataContext is GrupoPermisos g && g.Opciones.Any(p => p.Nombre == "clientes.consultar"));
            grupo.IsExpanded = true;
            Dispatcher.UIThread.RunJobs();
            var permiso = grupo.GetVisualDescendants().OfType<CheckBox>()
                .Single(c => c.DataContext is PermisoOpcion p && p.Nombre == "clientes.consultar");
            permiso.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            await Click(Control<Button>(vista, "Crear rol"));
            await Wait(() => vm.Roles.Any(r => r.Nombre == "Rol UI prueba"));
            var rol = vm.Roles.Single(r => r.Nombre == "Rol UI prueba");
            var lista = vista.GetVisualDescendants().OfType<ListBox>().Single();
            lista.SelectedItem = rol;
            Dispatcher.UIThread.RunJobs();
            var administrar = vista.GetVisualDescendants().OfType<Expander>().Single(e => Equals(e.Header, "Administrar perfil"));
            administrar.IsExpanded = true;
            Dispatcher.UIThread.RunJobs();
            await Click(Control<Button>(vista, "Desactivar rol"));
            Dispatcher.UIThread.RunJobs();
            await Wait(() => shellView.GetVisualDescendants().OfType<ConfirmationDialogView>().Any());
            var dialogo = shellView.GetVisualDescendants().OfType<ConfirmationDialogView>().Single();
            var boton = dialogo.GetVisualDescendants().OfType<Button>()
                .Single(b => b.IsVisible && AutomationProperties.GetName(b) == "Desactivar");
            await Click(boton);
            await Wait(() => vm.Roles.Any(r => r.Id == rol.Id && !r.Activo));
            using var scope = boot.Services.CreateScope();
            Assert.False((await scope.ServiceProvider.GetRequiredService<SicafinDbContext>().Roles
                .AsNoTracking().SingleAsync(r => r.Id == rol.Id)).Activo);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Journey_UI_SucursalJerarquiaYEquipoDeCaja() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1400, Height = 1000 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin();
            window.Show();
            var shell = await Login(window);
            shell.NavigateToCommand.Execute(Rutas.Sucursales);
            var sucursales = Assert.IsType<SICAFIN.Desktop.ViewModels.Configuracion.Sucursales.SucursalesViewModel>(shell.CurrentViewModel);
            await sucursales.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            Dispatcher.UIThread.RunJobs();
            var shellView = Assert.IsType<MainShellView>(window.Content);
            var vista = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Sucursales.SucursalesView>().Single();
            await Click(Control<Button>(vista, "Nueva sucursal"));
            Dispatcher.UIThread.RunJobs();
            await Wait(() => shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Sucursales.SucursalDialogView>().Any());
            var dialogo = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Sucursales.SucursalDialogView>().Single();
            Control<TextBox>(dialogo, "Nombre").SetCurrentValue(TextBox.TextProperty, "Sucursal UI");
            Control<TextBox>(dialogo, "Código").SetCurrentValue(TextBox.TextProperty, "09");
            await Click(Control<Button>(dialogo, "Crear sucursal"));
            await Wait(() => sucursales.Sucursales.Any(s => s.Sucursal.Codigo == "09"));
            using var scope = boot.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            var sucursal = await db.Sucursales.AsNoTracking().SingleAsync(s => s.Codigo == "09");
            Assert.Equal("Sucursal UI", sucursal.Nombre);
            var matriz = sucursales.Sucursales.Single(s => s.Sucursal.Codigo == "01");
            await Click(Control<Button>(vista, "Cambiar jerarquía"));
            await Wait(() => shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Sucursales.SucursalDialogView>().Any());
            var jerarquia = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Sucursales.SucursalDialogView>().Single();
            Control<ComboBox>(jerarquia, "Sucursal").SelectedItem = sucursales.Sucursales.Single(s => s.Sucursal.Id == sucursal.Id);
            Control<ComboBox>(jerarquia, "Nueva oficina principal (vacío = es principal)").SelectedItem = matriz;
            await Click(Control<Button>(jerarquia, "Aplicar"));
            await Wait(() => sucursales.Sucursales.Any(s => s.Sucursal.Id == sucursal.Id && s.Sucursal.PadreId == matriz.Sucursal.Id));
            Assert.Equal(matriz.Sucursal.Id, (await db.Sucursales.AsNoTracking().SingleAsync(s => s.Id == sucursal.Id)).PadreId);

            shell.NavigateToCommand.Execute(Rutas.TerminalesCaja);
            var cajas = Assert.IsType<SICAFIN.Desktop.ViewModels.Configuracion.Cajas.ConfiguracionCajasViewModel>(shell.CurrentViewModel);
            await cajas.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            Dispatcher.UIThread.RunJobs();
            var vistaCajas = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Cajas.ConfiguracionCajasView>().Single();
            await Click(Control<Button>(vistaCajas, "Nuevo equipo"));
            Dispatcher.UIThread.RunJobs();
            await Wait(() => shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Cajas.EquipoRegistroView>().Any());
            var equipo = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Cajas.EquipoRegistroView>().Single();
            Control<TextBox>(equipo, "Nombre del equipo").SetCurrentValue(TextBox.TextProperty, "Caja UI");
            Control<ComboBox>(equipo, "Sucursal").SelectedItem = cajas.Sucursales.Single(s => s.Id == sucursal.Id);
            await Click(Control<Button>(equipo, "Guardar"));
            await Wait(() => cajas.Cajas.Any(c => c.Nombre == "Caja UI"));
            var caja = await db.Cajas.AsNoTracking().SingleAsync(c => c.Nombre == "Caja UI" && c.SucursalId == sucursal.Id);
            Dispatcher.UIThread.RunJobs();
            var desactivar = vistaCajas.GetVisualDescendants().OfType<Button>().Single(b =>
                b.IsVisible && AutomationProperties.GetName(b) == "Desactivar equipo"
                && b.CommandParameter is SICAFIN.Application.Caja.Dtos.CajaDto dto && dto.Id == caja.Id);
            await Click(desactivar);
            await Wait(() => shellView.GetVisualDescendants().OfType<ConfirmationDialogView>().Any());
            var confirmacion = shellView.GetVisualDescendants().OfType<ConfirmationDialogView>().Single();
            await Click(confirmacion.GetVisualDescendants().OfType<Button>().Single(b =>
                b.IsVisible && AutomationProperties.GetName(b) == "Desactivar"));
            await Wait(() => cajas.Cajas.Any(c => c.Id == caja.Id && !c.Activa));
            Assert.False((await db.Cajas.AsNoTracking().SingleAsync(c => c.Id == caja.Id)).Activa);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Journey_UI_AsociarYQuitarCargoProductoAhorro() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1400, Height = 1000 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin();
            window.Show();
            var shell = await Login(window);
            Guid productoId, cargoId;
            using (var setup = boot.Services.CreateScope())
            {
                var mediator = setup.ServiceProvider.GetRequiredService<IMediator>();
                var producto = await mediator.Send(new CrearProductoAhorro("Ahorro cargos UI", "Vista", 2m, "admin", RetieneImpuesto: false, NombreCorto: "CARG"));
                var cargo = await mediator.Send(new SICAFIN.Application.Catalogos.Comandos.CrearCargo("Cargo apertura UI", 2m, "Ahorro", "ActivacionCuenta", "admin"));
                Assert.True(producto.EsExitoso);
                Assert.True(cargo.EsExitoso);
                productoId = producto.Valor;
                cargoId = cargo.Valor;
            }
            shell.NavigateToCommand.Execute(Rutas.ProductosAhorro);
            var productos = Assert.IsType<SICAFIN.Desktop.ViewModels.Configuracion.Productos.ProductosViewModel>(shell.CurrentViewModel);
            await productos.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            Dispatcher.UIThread.RunJobs();
            var shellView = Assert.IsType<MainShellView>(window.Content);
            var vista = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Productos.ProductosView>().Single();
            var abrir = vista.GetVisualDescendants().OfType<Button>().Single(b =>
                AutomationProperties.GetName(b) == "Configurar cargos del producto"
                && b.CommandParameter is SICAFIN.Application.Productos.Dtos.ProductoAhorroDto p && p.Id == productoId);
            await Click(abrir);
            var vm = Assert.IsType<SICAFIN.Desktop.ViewModels.Configuracion.Productos.CargosProductoAhorroViewModel>(shell.CurrentModalViewModel);
            await vm.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            Dispatcher.UIThread.RunJobs();
            var form = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Productos.CargosProductoAhorroView>().Single();
            Control<ComboBox>(form, "Cargo disponible").SelectedItem = vm.CargosDisponibles.Single(c => c.Id == cargoId);
            await Click(Control<Button>(form, "Asociar cargo"));
            Assert.Contains(vm.CargosAsociados, c => c.Id == cargoId);
            using var scope = boot.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            Assert.Contains((await db.ProductosAhorro.Include(p => p.Cargos).AsNoTracking().SingleAsync(p => p.Id == productoId)).Cargos, c => c.CargoId == cargoId);
            Dispatcher.UIThread.RunJobs();
            await Click(Control<Button>(form, "Quitar cargo"));
            await Wait(() => shellView.GetVisualDescendants().OfType<ConfirmationDialogView>().Any());
            var confirmacion = shellView.GetVisualDescendants().OfType<ConfirmationDialogView>().Single();
            await Click(confirmacion.GetVisualDescendants().OfType<Button>().Single(b =>
                b.IsVisible && AutomationProperties.GetName(b) == "Quitar"));
            await Wait(() => !vm.CargosAsociados.Any(c => c.Id == cargoId));
            Assert.DoesNotContain((await db.ProductosAhorro.Include(p => p.Cargos).AsNoTracking().SingleAsync(p => p.Id == productoId)).Cargos, c => c.CargoId == cargoId);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Journey_UI_RegistrarYDesactivarPersonal() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1400, Height = 1000 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin();
            window.Show();
            var shell = await Login(window);
            shell.NavigateToCommand.Execute(Rutas.Personal);
            var vm = Assert.IsType<SICAFIN.Desktop.ViewModels.Personal.PersonalViewModel>(shell.CurrentViewModel);
            await vm.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            Dispatcher.UIThread.RunJobs();
            var shellView = Assert.IsType<MainShellView>(window.Content);
            var vista = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Personal.PersonalView>().Single();
            await Click(Control<Button>(vista, "Nuevo integrante"));
            Dispatcher.UIThread.RunJobs();
            await Wait(() => shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Personal.PersonalDialogView>().Any());
            var form = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Personal.PersonalDialogView>().Single();
            Control<TextBox>(form, "Nombres").SetCurrentValue(TextBox.TextProperty, "Persona");
            Control<TextBox>(form, "Apellidos").SetCurrentValue(TextBox.TextProperty, "Prueba");
            Control<TextBox>(form, "Cédula").SetCurrentValue(TextBox.TextProperty, "1710034065");
            Control<TextBox>(form, "Celular").SetCurrentValue(TextBox.TextProperty, "0999999999");
            Control<ComboBox>(form, "Sucursal").SelectedIndex = 0;
            await Click(Control<Button>(form, "Crear"));
            await Wait(() => vm.Filas.Any(f => f.Cedula == "1710034065"));
            using var scope = boot.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            var persona = await db.Personal.AsNoTracking().SingleAsync(p => p.Cedula == "1710034065");
            Assert.True(persona.Activo);
            Dispatcher.UIThread.RunJobs();
            var desactivar = vista.GetVisualDescendants().OfType<Button>()
                .Single(b => b.IsVisible && AutomationProperties.GetName(b) == "Desactivar"
                    && b.CommandParameter is Guid id && id == persona.Id);
            await Click(desactivar);
            Dispatcher.UIThread.RunJobs();
            await Wait(() => shellView.GetVisualDescendants().OfType<ConfirmationDialogView>().Any());
            var dialogo = shellView.GetVisualDescendants().OfType<ConfirmationDialogView>().Single();
            await Click(dialogo.GetVisualDescendants().OfType<Button>()
                .Single(b => b.IsVisible && AutomationProperties.GetName(b) == "Desactivar"));
            await Wait(() => vm.Filas.All(f => f.Id != persona.Id));
            Assert.False((await db.Personal.AsNoTracking().SingleAsync(p => p.Id == persona.Id)).Activo);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Journey_UI_EditarProductoAhorro_GuardaDescripcionYRetencion() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1400, Height = 1000 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin();
            window.Show();
            var shell = await Login(window);
            Guid id;
            using (var setup = boot.Services.CreateScope())
            {
                var mediator = setup.ServiceProvider.GetRequiredService<IMediator>();
                var creado = await mediator.Send(new SICAFIN.Application.Productos.Comandos.CrearProductoAhorro(
                    "Ahorro UI", "Vista", 2m, "admin", Descripcion: "Anterior", RetieneImpuesto: false, NombreCorto: "AUI1"));
                Assert.True(creado.EsExitoso);
                id = creado.Valor;
            }
            shell.NavigateToCommand.Execute(Rutas.ProductosAhorro);
            var vm = Assert.IsType<SICAFIN.Desktop.ViewModels.Configuracion.Productos.ProductosViewModel>(shell.CurrentViewModel);
            await vm.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            Dispatcher.UIThread.RunJobs();
            var shellView = Assert.IsType<MainShellView>(window.Content);
            var vista = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Productos.ProductosView>().Single();
            await Wait(() => vista.GetVisualDescendants().OfType<Button>().Any(b =>
                AutomationProperties.GetName(b) == "Editar producto"
                && b.DataContext is SICAFIN.Application.Productos.Dtos.ProductoAhorroDto p && p.Id == id));
            var editar = vista.GetVisualDescendants().OfType<Button>().Single(b =>
                AutomationProperties.GetName(b) == "Editar producto"
                && b.DataContext is SICAFIN.Application.Productos.Dtos.ProductoAhorroDto p && p.Id == id);
            await Click(editar);
            Dispatcher.UIThread.RunJobs();
            await Wait(() => shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Productos.EditorProductoAhorroView>().Any(v => v.IsEffectivelyVisible));
            var editor = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Productos.EditorProductoAhorroView>()
                .Single(v => v.IsEffectivelyVisible);
            Control<TextBox>(editor, "Nombre").SetCurrentValue(TextBox.TextProperty, "Ahorro UI modificado");
            Control<TextBox>(editor, "Descripción").SetCurrentValue(TextBox.TextProperty, "");
            Control<CheckBox>(editor, "Retener impuesto sobre intereses").SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            var dialogo = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Productos.ProductoDialogView>().Single();
            await Click(Control<Button>(dialogo, "Guardar"));
            await Wait(() => !shell.IsModalOpen);
            using var scope = boot.Services.CreateScope();
            var guardado = await scope.ServiceProvider.GetRequiredService<SicafinDbContext>().ProductosAhorro
                .AsNoTracking().SingleAsync(p => p.Id == id);
            Assert.Equal("Ahorro UI modificado", guardado.Nombre);
            Assert.Null(guardado.Descripcion);
            Assert.True(guardado.RetieneImpuesto);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Journey_UI_CrearYEditarProductosCreditoYAporte() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1400, Height = 1000 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin();
            window.Show();
            var shell = await Login(window);
            var shellView = Assert.IsType<MainShellView>(window.Content);
            shell.NavigateToCommand.Execute(Rutas.ProductosCredito);
            var vm = Assert.IsType<SICAFIN.Desktop.ViewModels.Configuracion.Productos.ProductosViewModel>(shell.CurrentViewModel);
            await vm.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            Dispatcher.UIThread.RunJobs();
            var vista = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Productos.ProductosView>().Single();
            await Click(Control<Button>(vista, "Nueva línea de crédito"));
            Dispatcher.UIThread.RunJobs();
            await Wait(() => shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Productos.EditorProductoCreditoView>().Any(v => v.IsEffectivelyVisible));
            var credito = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Productos.EditorProductoCreditoView>().Single(v => v.IsEffectivelyVisible);
            credito.FindControl<TextBox>("campoNombreCredito")!.SetCurrentValue(TextBox.TextProperty, "Credito UI prueba");
            var dialogo = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Productos.ProductoDialogView>().Single();
            await Click(Control<Button>(dialogo, "Crear"));
            await Wait(() => vm.ProductosCredito.Any(p => p.Nombre == "Credito UI prueba"));
            using var scope = boot.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            var creditoGuardado = await db.ProductosCredito.AsNoTracking().SingleAsync(p => p.Nombre == "Credito UI prueba");
            Dispatcher.UIThread.RunJobs();
            var editarCredito = vista.GetVisualDescendants().OfType<Button>().Single(b =>
                AutomationProperties.GetName(b) == "Editar"
                && b.CommandParameter is SICAFIN.Application.Productos.Dtos.ProductoCreditoDto p && p.Id == creditoGuardado.Id);
            await Click(editarCredito);
            await Wait(() => shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Productos.EditorProductoCreditoView>().Any(v => v.IsEffectivelyVisible));
            credito = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Productos.EditorProductoCreditoView>().Single(v => v.IsEffectivelyVisible);
            Assert.False(credito.FindControl<TextBox>("campoNombreCredito")!.IsEffectivelyEnabled);
            credito.FindControl<NumericUpDown>("campoPlazoCredito")!.SetCurrentValue(NumericUpDown.ValueProperty, 24m);
            dialogo = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Productos.ProductoDialogView>().Single();
            await Click(Control<Button>(dialogo, "Guardar"));
            await Wait(() => !shell.IsModalOpen);
            Assert.Equal(24, (await db.ProductosCredito.AsNoTracking().SingleAsync(p => p.Id == creditoGuardado.Id)).PlazoMaximoMeses);

            shell.NavigateToCommand.Execute(Rutas.ProductosAporte);
            vm = Assert.IsType<SICAFIN.Desktop.ViewModels.Configuracion.Productos.ProductosViewModel>(shell.CurrentViewModel);
            await vm.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            Dispatcher.UIThread.RunJobs();
            vista = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Productos.ProductosView>().Single();
            await Click(Control<Button>(vista, "Nuevo certificado"));
            Dispatcher.UIThread.RunJobs();
            await Wait(() => shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Productos.EditorProductoAporteView>().Any(v => v.IsEffectivelyVisible));
            var aporte = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Productos.EditorProductoAporteView>().Single(v => v.IsEffectivelyVisible);
            aporte.FindControl<TextBox>("campoNombreAporte")!.SetCurrentValue(TextBox.TextProperty, "Aporte UI prueba");
            dialogo = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Productos.ProductoDialogView>().Single();
            await Click(Control<Button>(dialogo, "Crear"));
            await Wait(() => vm.ProductosAporte.Any(p => p.Nombre == "Aporte UI prueba"));
            var aporteGuardado = await db.ProductosAporte.AsNoTracking().SingleAsync(p => p.Nombre == "Aporte UI prueba");
            Dispatcher.UIThread.RunJobs();
            var editarAporte = vista.GetVisualDescendants().OfType<Button>().Single(b =>
                AutomationProperties.GetName(b) == "Editar valor"
                && b.CommandParameter is SICAFIN.Application.Productos.Dtos.ProductoAporteDto p && p.Id == aporteGuardado.Id);
            await Click(editarAporte);
            await Wait(() => shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Productos.EditorProductoAporteView>().Any(v => v.IsEffectivelyVisible));
            aporte = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Productos.EditorProductoAporteView>().Single(v => v.IsEffectivelyVisible);
            Assert.True(aporte.FindControl<TextBox>("campoNombreAporte")!.IsReadOnly);
            aporte.FindControl<AmountInput>("nominalAporteInput")!.SetCurrentValue(AmountInput.AmountProperty, 15m);
            dialogo = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Productos.ProductoDialogView>().Single();
            await Click(Control<Button>(dialogo, "Guardar"));
            await Wait(() => !shell.IsModalOpen);
            Assert.Equal(15m, (await db.ProductosAporte.AsNoTracking().SingleAsync(p => p.Id == aporteGuardado.Id)).ValorNominal);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Journey_UI_ProductosSoloConsulta_NoPermiteGestion() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1400, Height = 1000 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin();
            window.Show();
            var shell = await Login(window);
            using (var setup = boot.Services.CreateScope())
            {
                var mediator = setup.ServiceProvider.GetRequiredService<IMediator>();
                Assert.True((await mediator.Send(new CrearProductoAhorro("Ahorro solo consulta", "Vista", 2m, "admin", RetieneImpuesto: false, NombreCorto: "SOLO"))).EsExitoso);
                Assert.True((await mediator.Send(new CrearProductoCredito("Credito solo consulta", 12m, 100m, 1000m, 12, "admin"))).EsExitoso);
                Assert.True((await mediator.Send(new CrearProductoAporte("Aporte solo consulta", 10m, "admin"))).EsExitoso);
            }
            var sesion = boot.Services.GetRequiredService<SesionActual>();
            sesion.Iniciar(sesion.Sesion! with { Permisos = [SICAFIN.Domain.Seguridad.Permisos.CatalogosConsultar] });
            using var scope = boot.Services.CreateScope();
            var vm = new SICAFIN.Desktop.ViewModels.Configuracion.Productos.ProductosViewModel(
                scope.ServiceProvider.GetRequiredService<IMediator>(), sesion,
                scope.ServiceProvider.GetRequiredService<NavigationStore>(), scope.ServiceProvider.GetRequiredService<IDialogService>());
            await vm.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            var credito = vm.ProductosCredito.Single(p => p.Nombre == "Credito solo consulta");
            var ahorro = vm.ProductosAhorro.Single(p => p.Nombre == "Ahorro solo consulta");
            var aporte = vm.ProductosAporte.Single(p => p.Nombre == "Aporte solo consulta");
            Assert.False(vm.NuevoProductoCreditoCommand.CanExecute(null));
            Assert.False(vm.EditarProductoCreditoCommand.CanExecute(credito));
            Assert.False(vm.DesactivarProductoCreditoCommand.CanExecute(credito.Id));
            Assert.False(vm.NuevoProductoAhorroCommand.CanExecute(null));
            Assert.False(vm.EditarProductoAhorroCommand.CanExecute(ahorro));
            Assert.False(vm.ConfigurarCargosAhorroCommand.CanExecute(ahorro));
            Assert.False(vm.DesactivarProductoAhorroCommand.CanExecute(ahorro.Id));
            Assert.False(vm.NuevoProductoAporteCommand.CanExecute(null));
            Assert.False(vm.EditarValorAporteCommand.CanExecute(aporte));
            Assert.False(vm.DesactivarProductoAporteCommand.CanExecute(aporte.Id));
            var vista = new SICAFIN.Desktop.Views.Configuracion.Productos.ProductosView { DataContext = vm };
            window.Content = vista;
            Dispatcher.UIThread.RunJobs();
            Assert.False(Control<Button>(vista, "Nueva línea de crédito").IsEffectivelyEnabled);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Journey_UI_AsignarCuentasYHabilitarProductoAhorro() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1400, Height = 1000 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin();
            window.Show();
            var shell = await Login(window);
            Guid id;
            using (var setup = boot.Services.CreateScope())
            {
                var resultado = await setup.ServiceProvider.GetRequiredService<IMediator>().Send(
                    new SICAFIN.Application.Productos.Comandos.CrearProductoAhorro(
                        "Ahorro cuentas UI", "Vista", 2m, "admin", RetieneImpuesto: false, NombreCorto: "ACU1"));
                Assert.True(resultado.EsExitoso);
                id = resultado.Valor;
            }
            shell.NavigateToCommand.Execute(Rutas.ProductosAhorro);
            var vm = Assert.IsType<SICAFIN.Desktop.ViewModels.Configuracion.Productos.ProductosViewModel>(shell.CurrentViewModel);
            await vm.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            Dispatcher.UIThread.RunJobs();
            var shellView = Assert.IsType<MainShellView>(window.Content);
            var vista = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Productos.ProductosView>().Single();
            var configurar = vista.GetVisualDescendants().OfType<Button>().Single(b =>
                AutomationProperties.GetName(b) == "Configurar cuentas contables"
                && b.DataContext is SICAFIN.Application.Productos.Dtos.ProductoAhorroDto p && p.Id == id);
            await Click(configurar);
            var roles = Assert.IsType<SICAFIN.Desktop.ViewModels.Configuracion.Productos.RolesProductoViewModel>(shell.CurrentModalViewModel);
            await roles.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            Dispatcher.UIThread.RunJobs();
            var form = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Productos.RolesProductoView>().Single();
            var requeridos = roles.Grupos.SelectMany(g => g.Filas).Where(f => f.Rol.Requerido).ToArray();
            Assert.NotEmpty(requeridos);
            foreach (var fila in requeridos)
            {
                Assert.NotEmpty(fila.Compatibles);
                var selector = form.GetVisualDescendants().OfType<ComboBox>().Single(c => ReferenceEquals(c.DataContext, fila));
                selector.SelectedItem = fila.Compatibles[0];
            }
            await Click(Control<Button>(form, "Guardar"));
            Assert.True(roles.PuedeHabilitar);
            await Click(Control<Button>(form, "Habilitar producto"));
            Assert.True(roles.EstaActivo);
            using var scope = boot.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            Assert.True((await db.ProductosAhorro.AsNoTracking().SingleAsync(p => p.Id == id)).Activo);
            Assert.True(await db.MapeosRolProducto.CountAsync(m => m.ProductoId == id) >= requeridos.Length);
        }
        finally { window.Close(); }
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Journey_UI_AsignarCuentasYHabilitarCreditoOAporte(bool credito) => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1400, Height = 1000 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin();
            window.Show();
            var shell = await Login(window);
            Guid id;
            using (var setup = boot.Services.CreateScope())
            {
                var mediator = setup.ServiceProvider.GetRequiredService<IMediator>();
                var creado = credito
                    ? await mediator.Send(new SICAFIN.Application.Productos.Comandos.CrearProductoCredito("Credito contable UI", 12m, 100m, 1000m, 12, "admin"))
                    : await mediator.Send(new SICAFIN.Application.Productos.Comandos.CrearProductoAporte("Aporte contable UI", 10m, "admin"));
                Assert.True(creado.EsExitoso);
                id = creado.Valor;
            }
            shell.NavigateToCommand.Execute(credito ? Rutas.ProductosCredito : Rutas.ProductosAporte);
            var productos = Assert.IsType<SICAFIN.Desktop.ViewModels.Configuracion.Productos.ProductosViewModel>(shell.CurrentViewModel);
            await productos.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            Dispatcher.UIThread.RunJobs();
            var shellView = Assert.IsType<MainShellView>(window.Content);
            var vista = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Productos.ProductosView>().Single();
            var configurar = vista.GetVisualDescendants().OfType<Button>().Single(b =>
                AutomationProperties.GetName(b) == "Configurar cuentas contables"
                && (credito ? b.DataContext is SICAFIN.Application.Productos.Dtos.ProductoCreditoDto c && c.Id == id
                            : b.DataContext is SICAFIN.Application.Productos.Dtos.ProductoAporteDto a && a.Id == id));
            await Click(configurar);
            var roles = Assert.IsType<SICAFIN.Desktop.ViewModels.Configuracion.Productos.RolesProductoViewModel>(shell.CurrentModalViewModel);
            await roles.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            Dispatcher.UIThread.RunJobs();
            var form = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Productos.RolesProductoView>().Single();
            var requeridos = roles.Grupos.SelectMany(g => g.Filas).Where(f => f.Rol.Requerido).ToArray();
            Assert.NotEmpty(requeridos);
            foreach (var fila in requeridos)
            {
                Assert.NotEmpty(fila.Compatibles);
                form.GetVisualDescendants().OfType<ComboBox>().Single(c => ReferenceEquals(c.DataContext, fila))
                    .SelectedItem = fila.Compatibles[0];
            }
            await Click(Control<Button>(form, "Guardar"));
            Assert.True(roles.PuedeHabilitar);
            await Click(Control<Button>(form, "Habilitar producto"));
            Assert.True(roles.EstaActivo);
            using var scope = boot.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            if (credito)
            {
                Assert.True((await db.ProductosCredito.AsNoTracking().SingleAsync(p => p.Id == id)).Activo);
                Assert.True(await db.MapeosRolCredito.CountAsync(m => m.ProductoCreditoId == id) >= requeridos.Length);
            }
            else
            {
                Assert.True((await db.ProductosAporte.AsNoTracking().SingleAsync(p => p.Id == id)).Activo);
                Assert.True(await db.MapeosRolAporte.CountAsync(m => m.ProductoAporteId == id) >= requeridos.Length);
            }
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Journey_UI_ServicioExternoYPropiedadSecreta() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1400, Height = 1000 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin();
            window.Show();
            var shell = await Login(window);
            shell.NavigateToCommand.Execute(Rutas.ServiciosExternos);
            var vm = Assert.IsType<SICAFIN.Desktop.ViewModels.Configuracion.Catalogos.ConfiguracionCatalogosViewModel>(shell.CurrentViewModel);
            await vm.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            Dispatcher.UIThread.RunJobs();
            var shellView = Assert.IsType<MainShellView>(window.Content);
            var vista = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Catalogos.ConfiguracionCatalogosView>().Single();
            await Click(Control<Button>(vista, "Nuevo servicio externo"));
            Dispatcher.UIThread.RunJobs();
            var dialogo = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Catalogos.CatalogoDialogView>().Single();
            Control<TextBox>(dialogo, "Nombre del servicio").SetCurrentValue(TextBox.TextProperty, "Servicio UI prueba");
            Control<TextBox>(dialogo, "Endpoint del servicio").SetCurrentValue(TextBox.TextProperty, "https://example.invalid/api");
            await Click(Control<Button>(dialogo, "Crear"));
            await Wait(() => vm.ServiciosExternos.Any(s => s.Nombre == "Servicio UI prueba"));
            var servicio = vm.ServiciosExternos.Single(s => s.Nombre == "Servicio UI prueba");
            Dispatcher.UIThread.RunJobs();
            var agregar = vista.GetVisualDescendants().OfType<Button>().Single(b =>
                AutomationProperties.GetName(b) == "Agregar propiedad al servicio"
                && b.DataContext is SICAFIN.Application.Catalogos.Dtos.ServicioExternoDto s && s.Id == servicio.Id);
            await Click(agregar);
            Dispatcher.UIThread.RunJobs();
            dialogo = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Catalogos.CatalogoDialogView>().Single();
            Control<TextBox>(dialogo, "Clave de propiedad").SetCurrentValue(TextBox.TextProperty, "TOKEN_PRUEBA");
            Control<TextBox>(dialogo, "Valor de propiedad").SetCurrentValue(TextBox.TextProperty, "secreto-ficticio");
            var secreto = dialogo.GetVisualDescendants().OfType<CheckBox>().Single(c => Equals(c.Content, "Es un valor secreto"));
            secreto.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            await Click(Control<Button>(dialogo, "Guardar propiedad"));
            await Wait(() => vm.ServiciosExternos.Any(s => s.Id == servicio.Id && s.Propiedades.Any(p => p.Clave == "TOKEN_PRUEBA")));
            var propiedad = vm.ServiciosExternos.Single(s => s.Id == servicio.Id).Propiedades.Single(p => p.Clave == "TOKEN_PRUEBA");
            Assert.True(propiedad.EsSecreto);
            Assert.Equal("****", propiedad.Valor);
            using var scope = boot.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            var guardado = await db.ServiciosExternos.AsNoTracking().SingleAsync(s => s.Id == servicio.Id);
            Assert.Equal("https://example.invalid/api", guardado.Endpoint);
            Assert.Equal("secreto-ficticio", guardado.ValorPropiedad("TOKEN_PRUEBA"));
            var auditorias = await db.AuditoriaComandos.AsNoTracking()
                .Where(a => a.Accion == "DefinirPropiedadServicio").ToListAsync();
            Assert.NotEmpty(auditorias);
            Assert.DoesNotContain(auditorias, a => a.Trama != null && a.Trama.Contains("secreto-ficticio"));
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Journey_UI_CrearMonedaFondoYGrupoTributario() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1400, Height = 1000 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin();
            window.Show();
            var shell = await Login(window);
            shell.NavigateToCommand.Execute(Rutas.CatalogosFinancieros);
            var vm = Assert.IsType<SICAFIN.Desktop.ViewModels.Configuracion.Catalogos.ConfiguracionCatalogosViewModel>(shell.CurrentViewModel);
            await vm.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            Dispatcher.UIThread.RunJobs();
            var shellView = Assert.IsType<MainShellView>(window.Content);
            var vista = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Catalogos.FinancierosCatalogosView>().Single();
            var tabs = vista.FindControl<TabControl>("FinancialTabs")!;
            await Click(Control<Button>(vista, "Nueva moneda"));
            var dialogo = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Catalogos.CatalogoDialogView>().Single();
            Control<TextBox>(dialogo, "Código de moneda").SetCurrentValue(TextBox.TextProperty, "XTS");
            Control<TextBox>(dialogo, "Nombre de moneda").SetCurrentValue(TextBox.TextProperty, "Moneda prueba");
            await Click(Control<Button>(dialogo, "Crear"));
            await Wait(() => vm.Monedas.Any(m => m.Codigo == "XTS"));
            tabs.SelectedIndex = 1;
            Dispatcher.UIThread.RunJobs();
            await Click(Control<Button>(vista, "Nuevo fondo"));
            dialogo = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Catalogos.CatalogoDialogView>().Single();
            Control<TextBox>(dialogo, "Nombre del fondo").SetCurrentValue(TextBox.TextProperty, "Fondo prueba UI");
            await Click(Control<Button>(dialogo, "Crear"));
            await Wait(() => vm.Fondos.Any(f => f.Nombre == "Fondo prueba UI"));
            tabs.SelectedIndex = 2;
            Dispatcher.UIThread.RunJobs();
            await Click(Control<Button>(vista, "Nuevo grupo tributario"));
            dialogo = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Catalogos.CatalogoDialogView>().Single();
            Control<TextBox>(dialogo, "Nombre del grupo tributario").SetCurrentValue(TextBox.TextProperty, "Grupo prueba UI");
            await Click(Control<Button>(dialogo, "Crear"));
            await Wait(() => vm.GruposImpuestos.Any(g => g.Nombre == "Grupo prueba UI"));
            Dispatcher.UIThread.RunJobs();
            var grupo = vm.GruposImpuestos.Single(g => g.Nombre == "Grupo prueba UI");
            var gestionar = vista.GetVisualDescendants().OfType<Button>().Single(b =>
                AutomationProperties.GetName(b) == "Gestionar tarifa tributaria"
                && b.CommandParameter is SICAFIN.Application.Catalogos.Dtos.GrupoImpuestoDto g && g.Id == grupo.Id);
            await Click(gestionar);
            dialogo = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Catalogos.CatalogoDialogView>().Single();
            Control<TextBox>(dialogo, "Nombre de tarifa").SetCurrentValue(TextBox.TextProperty, "Tarifa prueba UI");
            dialogo.GetVisualDescendants().OfType<AmountInput>().Single(a => a.Label == "Porcentaje")
                .SetCurrentValue(AmountInput.AmountProperty, 12m);
            Control<ComboBox>(dialogo, "Cuenta debe de la tarifa").SelectedItem = vm.CuentasImpuesto.First(c => c.Codigo == "1.1.01.05.05");
            Control<ComboBox>(dialogo, "Cuenta haber de la tarifa").SelectedItem = vm.CuentasImpuesto.First(c => c.Codigo == "2.5.05.05");
            await Click(Control<Button>(dialogo, "Registrar tarifa"));
            await Wait(() => shellView.GetVisualDescendants().OfType<ConfirmationDialogView>().Any());
            var confirmacion = shellView.GetVisualDescendants().OfType<ConfirmationDialogView>().Single();
            await Click(confirmacion.GetVisualDescendants().OfType<Button>().Single(b => b.IsVisible && AutomationProperties.GetName(b) == "Registrar"));
            await Wait(() => vm.GruposImpuestos.Any(g => g.Id == grupo.Id && g.Tramos.Any(t => t.Nombre == "Tarifa prueba UI")));
            using var scope = boot.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            Assert.True(await db.Monedas.AsNoTracking().AnyAsync(m => m.Codigo == "XTS"));
            Assert.True(await db.Fondos.AsNoTracking().AnyAsync(f => f.Nombre == "Fondo prueba UI"));
            var grupoPersistido = await db.GruposImpuestos.Include(g => g.Tramos).AsNoTracking().SingleAsync(g => g.Id == grupo.Id);
            Assert.Contains(grupoPersistido.Tramos, t => t.Nombre == "Tarifa prueba UI" && t.Porcentaje == 12m);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Journey_UI_ParametroGeneral_ValidaYGuarda() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1400, Height = 1000 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin();
            window.Show();
            var shell = await Login(window);
            shell.NavigateToCommand.Execute(Rutas.ConfiguracionGeneral);
            var vm = Assert.IsType<SICAFIN.Desktop.ViewModels.Configuracion.Catalogos.ConfiguracionCatalogosViewModel>(shell.CurrentViewModel);
            await vm.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            Dispatcher.UIThread.RunJobs();
            var shellView = Assert.IsType<MainShellView>(window.Content);
            var vista = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Catalogos.GeneralCatalogosView>().Single();
            var editar = vista.GetVisualDescendants().OfType<Button>().Single(b =>
                b.DataContext is SICAFIN.Desktop.ViewModels.Configuracion.Catalogos.ConfiguracionPresentacion c
                && c.Configuracion.Clave == "DIAS_GRACIA_MORA");
            await Click(editar);
            Dispatcher.UIThread.RunJobs();
            var dialogo = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Catalogos.CatalogoDialogView>().Single();
            var valor = dialogo.FindControl<TextBox>("campoValorConfiguracion")!;
            valor.SetCurrentValue(TextBox.TextProperty, "-1");
            await Click(Control<Button>(dialogo, "Guardar"));
            await Wait(() => !string.IsNullOrEmpty(vm.ErrorConfiguracion));
            Assert.True(shell.IsModalOpen);
            valor.SetCurrentValue(TextBox.TextProperty, "7");
            await Click(Control<Button>(dialogo, "Guardar"));
            await Wait(() => vm.ConfiguracionesGenerales.Any(c => c.Configuracion.Clave == "DIAS_GRACIA_MORA" && c.Configuracion.Valor == "7"));
            using var scope = boot.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            Assert.Equal("7", (await db.Configuraciones.AsNoTracking().SingleAsync(c => c.Clave == "DIAS_GRACIA_MORA")).Valor);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Journey_UI_CrearYDesactivarMedioPago() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1400, Height = 1000 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin();
            window.Show();
            var shell = await Login(window);
            shell.NavigateToCommand.Execute(Rutas.CatalogosMediosPago);
            var vm = Assert.IsType<SICAFIN.Desktop.ViewModels.Configuracion.Catalogos.ConfiguracionCatalogosViewModel>(shell.CurrentViewModel);
            await vm.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            Dispatcher.UIThread.RunJobs();
            var shellView = Assert.IsType<MainShellView>(window.Content);
            var vista = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Catalogos.ConfiguracionCatalogosView>().Single();
            await Click(Control<Button>(vista, "Nueva forma de pago"));
            Dispatcher.UIThread.RunJobs();
            var dialogo = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Catalogos.CatalogoDialogView>().Single();
            Control<TextBox>(dialogo, "Nombre de la forma de pago").SetCurrentValue(TextBox.TextProperty, "Medio UI prueba");
            Control<TextBox>(dialogo, "Descripción de la forma de pago").SetCurrentValue(TextBox.TextProperty, "Descripción de prueba");
            await Click(Control<Button>(dialogo, "Crear"));
            await Wait(() => vm.MediosPago.Any(m => m.Nombre == "Medio UI prueba"));
            var medio = vm.MediosPago.Single(m => m.Nombre == "Medio UI prueba");
            vm.SearchText = "Medio UI prueba";
            Dispatcher.UIThread.RunJobs();
            var desactivar = vista.GetVisualDescendants().OfType<Button>().Single(b =>
                AutomationProperties.GetName(b) == "Desactivar forma de pago"
                && b.DataContext is SICAFIN.Application.Catalogos.Dtos.MedioPagoDto m && m.Id == medio.Id);
            await Click(desactivar);
            Dispatcher.UIThread.RunJobs();
            await Wait(() => shellView.GetVisualDescendants().OfType<ConfirmationDialogView>().Any());
            var confirmar = shellView.GetVisualDescendants().OfType<ConfirmationDialogView>().Single();
            await Click(confirmar.GetVisualDescendants().OfType<Button>().Single(b =>
                b.IsVisible && AutomationProperties.GetName(b) == "Desactivar"));
            await Wait(() => vm.MediosPago.Any(m => m.Id == medio.Id && !m.Activo));
            using var scope = boot.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            var guardado = await db.MediosPago.AsNoTracking().SingleAsync(m => m.Id == medio.Id);
            Assert.False(guardado.Activo);
            Assert.Equal("Descripción de prueba", guardado.Descripcion);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Journey_UI_CrearCanastaYRangoDeMora() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1400, Height = 1000 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin(); window.Show();
            var shell = await Login(window);
            shell.NavigateToCommand.Execute(Rutas.CatalogosRiesgo);
            var vm = Assert.IsType<SICAFIN.Desktop.ViewModels.Configuracion.Catalogos.ConfiguracionCatalogosViewModel>(shell.CurrentViewModel);
            await vm.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            Dispatcher.UIThread.RunJobs();
            var shellView = Assert.IsType<MainShellView>(window.Content);
            var vista = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Catalogos.RiesgoCatalogosView>().Single();
            await Click(Control<Button>(vista, "Nueva canasta de mora"));
            Dispatcher.UIThread.RunJobs();
            var dialogo = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Catalogos.CatalogoDialogView>().Single();
            Control<TextBox>(dialogo, "Código de canasta").SetCurrentValue(TextBox.TextProperty, "CAN-UI");
            Control<TextBox>(dialogo, "Nombre de canasta").SetCurrentValue(TextBox.TextProperty, "Canasta UI");
            await Click(Control<Button>(dialogo, "Crear"));
            await Wait(() => vm.CanastasMora.Any(c => c.Codigo == "CAN-UI"));
            var canasta = vm.CanastasMora.Single(c => c.Codigo == "CAN-UI");
            Dispatcher.UIThread.RunJobs();
            await Click(Control<Button>(vista, "Nuevo rango de atraso"));
            Dispatcher.UIThread.RunJobs();
            dialogo = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Catalogos.CatalogoDialogView>().Single();
            Control<TextBox>(dialogo, "Código del rango").SetCurrentValue(TextBox.TextProperty, "RAN-UI");
            Control<TextBox>(dialogo, "Nombre del rango").SetCurrentValue(TextBox.TextProperty, "Rango UI");
            Control<ComboBox>(dialogo, "Canasta del rango").SelectedItem = canasta;
            Control<NumericUpDown>(dialogo, "Días desde").SetCurrentValue(NumericUpDown.ValueProperty, 10m);
            Control<NumericUpDown>(dialogo, "Días hasta").SetCurrentValue(NumericUpDown.ValueProperty, 20m);
            dialogo.GetVisualDescendants().OfType<AmountInput>().Single(a => a.Label == "Porcentaje de provisión")
                .SetCurrentValue(AmountInput.AmountProperty, 5m);
            await Click(Control<Button>(dialogo, "Crear"));
            await Wait(() => vm.RangosMora.Any(r => r.Codigo == "RAN-UI"));
            using var scope = boot.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            var rango = await db.RangosMora.AsNoTracking().SingleAsync(r => r.Codigo == "RAN-UI");
            Assert.Equal(canasta.Id, rango.CanastaId);
            Assert.Equal(5m, rango.ProvisionPorcentaje);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Journey_UI_FeriadoActivacionYDesactivacion() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1400, Height = 1000 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin(); window.Show();
            var shell = await Login(window);
            shell.NavigateToCommand.Execute(Rutas.CatalogosCalendario);
            var vm = Assert.IsType<SICAFIN.Desktop.ViewModels.Configuracion.Catalogos.ConfiguracionCatalogosViewModel>(shell.CurrentViewModel);
            await vm.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            Dispatcher.UIThread.RunJobs();
            var shellView = Assert.IsType<MainShellView>(window.Content);
            var vista = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Catalogos.ConfiguracionCatalogosView>().Single();
            await Click(Control<Button>(vista, "Nuevo feriado"));
            Dispatcher.UIThread.RunJobs();
            var dialogo = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Catalogos.CatalogoDialogView>().Single();
            dialogo.FindControl<TextBox>("campoNombreFeriado")!.SetCurrentValue(TextBox.TextProperty, "Feriado UI prueba");
            dialogo.FindControl<DateField>("desdeInput")!.SetCurrentValue(DateField.SelectedDateProperty, new DateTime(2030, 3, 10));
            dialogo.FindControl<DateField>("hastaInput")!.SetCurrentValue(DateField.SelectedDateProperty, new DateTime(2030, 3, 11));
            await Click(Control<Button>(dialogo, "Crear"));
            await Wait(() => vm.Feriados.Any(f => f.Nombre == "Feriado UI prueba"));
            var feriado = vm.Feriados.Single(f => f.Nombre == "Feriado UI prueba");
            vm.SearchText = "Feriado UI prueba";
            async Task Cambiar(string accion, string confirmar, bool activo)
            {
                Dispatcher.UIThread.RunJobs();
                var boton = vista.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible
                    && AutomationProperties.GetName(b) == accion
                    && b.DataContext is SICAFIN.Application.Catalogos.Dtos.FeriadoDto f && f.Id == feriado.Id);
                await Click(boton);
                Dispatcher.UIThread.RunJobs();
                var modal = shellView.GetVisualDescendants().OfType<ConfirmationDialogView>().Single();
                await Click(modal.GetVisualDescendants().OfType<Button>().Single(b => b.IsVisible && AutomationProperties.GetName(b) == confirmar));
                await Wait(() => vm.Feriados.Any(f => f.Id == feriado.Id && f.Activo == activo));
            }
            await Cambiar("Desactivar feriado", "Desactivar", false);
            await Cambiar("Reactivar feriado", "Reactivar", true);
            using var scope = boot.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            var guardado = await db.Feriados.AsNoTracking().SingleAsync(f => f.Id == feriado.Id);
            Assert.True(guardado.Activo);
            Assert.Equal(new DateOnly(2030, 3, 10), guardado.Desde);
            Assert.Equal(new DateOnly(2030, 3, 11), guardado.Hasta);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Journey_UI_CrearYEditarProcesoProgramado() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1400, Height = 1000 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin(); window.Show();
            var shell = await Login(window);
            shell.NavigateToCommand.Execute(Rutas.CatalogosProcesos);
            var vm = Assert.IsType<SICAFIN.Desktop.ViewModels.Configuracion.Catalogos.ConfiguracionCatalogosViewModel>(shell.CurrentViewModel);
            await vm.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            Dispatcher.UIThread.RunJobs();
            var shellView = Assert.IsType<MainShellView>(window.Content);
            var vista = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Catalogos.ConfiguracionCatalogosView>().Single();
            await Click(Control<Button>(vista, "Nuevo proceso programado"));
            Dispatcher.UIThread.RunJobs();
            var dialogo = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Catalogos.CatalogoDialogView>().Single();
            Control<TextBox>(dialogo, "Nombre del proceso").SetCurrentValue(TextBox.TextProperty, "Proceso UI prueba");
            Control<TextBox>(dialogo, "Expresión CRON").SetCurrentValue(TextBox.TextProperty, "0 6 * * *");
            await Click(Control<Button>(dialogo, "Crear"));
            await Wait(() => vm.Procesos.Any(p => p.Nombre == "PROCESO UI PRUEBA"));
            var proceso = vm.Procesos.Single(p => p.Nombre == "PROCESO UI PRUEBA");
            vm.SearchText = "Proceso UI prueba";
            Dispatcher.UIThread.RunJobs();
            var editar = vista.GetVisualDescendants().OfType<Button>().Single(b =>
                AutomationProperties.GetName(b) == $"Editar programación de {proceso.Nombre}"
                && b.DataContext is SICAFIN.Application.Catalogos.Dtos.ProcesoProgramadoDto p && p.Id == proceso.Id);
            await Click(editar);
            Dispatcher.UIThread.RunJobs();
            dialogo = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Configuracion.Catalogos.CatalogoDialogView>().Single();
            Control<TextBox>(dialogo, "Expresión CRON").SetCurrentValue(TextBox.TextProperty, "30 8 * * *");
            await Click(Control<Button>(dialogo, "Guardar"));
            await Wait(() => vm.Procesos.Any(p => p.Id == proceso.Id && p.ExpresionCron == "30 8 * * *"));
            using var scope = boot.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
            Assert.Equal("30 8 * * *", (await db.ProcesosProgramados.AsNoTracking().SingleAsync(p => p.Id == proceso.Id)).ExpresionCron);
        }
        finally { window.Close(); }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Journey_UI_EscapeCierraCalendarioAntesDelDialogo(bool dentroDeDialogo) => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1400, Height = 1000 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin();
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var shell = await Login(window);
            shell.NavigateToCommand.Execute(dentroDeDialogo ? Rutas.CatalogosCalendario : Rutas.LibroDiario);
            await Assert.IsAssignableFrom<SICAFIN.Desktop.Presentation.Lifecycle.ViewModelBase>(shell.CurrentViewModel)
                .CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            if (dentroDeDialogo)
            {
                Assert.IsType<SICAFIN.Desktop.ViewModels.Configuracion.Catalogos.ConfiguracionCatalogosViewModel>(shell.CurrentViewModel)
                    .AbrirFeriadoCommand.Execute(null);
            }
            Dispatcher.UIThread.RunJobs();
            var shellView = Assert.IsType<MainShellView>(window.Content);
            Visual surface = dentroDeDialogo ? shellView.FindControl<Grid>("ModalOverlay")! : shellView;
            var calendar = surface.GetVisualDescendants().OfType<CalendarDatePicker>().First(c => c.IsEffectivelyVisible);
            var input = calendar.GetVisualDescendants().OfType<TextBox>().First(t => t.Name == "PART_TextBox");
            Assert.True(input.Focus());
            calendar.IsDropDownOpen = true;
            Dispatcher.UIThread.RunJobs();
            Assert.True(calendar.IsDropDownOpen);
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Dispatcher.UIThread.RunJobs();
            Assert.False(calendar.IsDropDownOpen);
            Assert.Equal(dentroDeDialogo, shell.IsModalOpen);
            Assert.Same(input, window.FocusManager!.GetFocusedElement());
            if (dentroDeDialogo)
            {
                window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
                window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
                Dispatcher.UIThread.RunJobs();
                Assert.False(shell.IsModalOpen);
            }
        }
        finally { window.Close(); }
    });


    [Fact]
    public Task Journey_UI_ReabrirOperacionesYAjustesDeLibreta() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1400, Height = 1000 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin();
            window.Show();
            var shell = await Login(window);
            string numero;
            using (var setup = boot.Services.CreateScope())
            {
                var mediator = setup.ServiceProvider.GetRequiredService<IMediator>();
                var db = setup.ServiceProvider.GetRequiredService<SicafinDbContext>();
                var sucursal = await db.Sucursales.FirstAsync();
                var producto = await mediator.Send(new CrearProductoAhorro("Ahorro navegación UI", "Vista", 2m, "admin", RetieneImpuesto: false, NombreCorto: "NAV1"));
                Assert.True(producto.EsExitoso);
                foreach (var (rol, cuenta) in PlanContablePrueba.RolesAhorro)
                    Assert.True((await mediator.Send(new SICAFIN.Application.Contabilidad.Comandos.CrearMapeoRolProducto(producto.Valor, rol, cuenta, null, "admin"))).EsExitoso);
                Assert.True((await mediator.Send(new HabilitarProductoAhorro(producto.Valor, "admin"))).EsExitoso);
                var socio = await mediator.Send(new SICAFIN.Application.Clientes.Comandos.RegistrarCliente("1101010104", "Cedula", "Prueba", "Navegacion", sucursal.Id, "admin"));
                Assert.True(socio.EsExitoso);
                Assert.True((await mediator.Send(new SICAFIN.Application.Clientes.Comandos.AprobarCliente(socio.Valor, "admin"))).EsExitoso);
                var cuentaAhorro = await mediator.Send(new SICAFIN.Application.Ahorros.Comandos.AbrirCuentaAhorro(socio.Valor, producto.Valor, "admin"));
                Assert.True(cuentaAhorro.EsExitoso);
                numero = (await db.CuentasAhorro.AsNoTracking().SingleAsync(c => c.Id == cuentaAhorro.Valor)).NumeroCuenta;
                var caja = SICAFIN.Domain.Caja.Caja.Crear("Caja navegación", sucursal.Id);
                var cajero = SICAFIN.Domain.Personal.Personal.Crear("Cajero", "Prueba", "1710034065", "0999999999", sucursal.Id, false);
                db.Cajas.Add(caja);
                db.Personal.Add(cajero);
                await db.SaveChangesAsync();
                Assert.True((await mediator.Send(new SICAFIN.Application.Caja.Comandos.AbrirTurno(caja.Id, cajero.Id, 5000m, "admin"))).EsExitoso);
            }
            shell.NavigateToCommand.Execute(Rutas.Ahorros);
            var ficha = Assert.IsType<SICAFIN.Desktop.ViewModels.Captaciones.Ahorros.AhorroFichaViewModel>(shell.CurrentViewModel);
            ficha.CargarPorNumero(numero);
            await ficha.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            var shellView = Assert.IsType<MainShellView>(window.Content);
            foreach (var accion in AccionesLibreta)
            {
                Dispatcher.UIThread.RunJobs();
                var fichaVista = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Captaciones.Ahorros.AhorroFichaView>().Single();
                await Click(Control<Button>(fichaVista, accion));
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                if (accion == "Ajustes")
                {
                    var destino = Assert.IsType<SICAFIN.Desktop.ViewModels.Captaciones.Ahorros.AhorroMantenimientoViewModel>(shell.CurrentViewModel);
                    await destino.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
                    window.UpdateLayout();
                    Assert.Equal(numero, destino.Cuenta?.NumeroCuenta);
                    Dispatcher.UIThread.RunJobs();
                    await Wait(() => shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Captaciones.Ahorros.AhorroMantenimientoView>().Any());
                    var vista = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Captaciones.Ahorros.AhorroMantenimientoView>().Single();
                    Assert.True(vista.IsEffectivelyVisible);
                    await Click(vista.GetVisualDescendants().OfType<SICAFIN.Desktop.Controls.Layout.PageHeader>().Single().FindControl<Button>("SecondaryButton")!);
                }
                else
                {
                    var destino = Assert.IsType<SICAFIN.Desktop.ViewModels.Captaciones.Ahorros.AhorroOperacionViewModel>(shell.CurrentViewModel);
                    await destino.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
                    window.UpdateLayout();
                    Assert.Equal(numero, destino.Cuenta?.NumeroCuenta);
                    Assert.Equal(accion == "Depositar", destino.EsDeposito);
                    Dispatcher.UIThread.RunJobs();
                    await Wait(() => shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Captaciones.Ahorros.AhorroOperacionView>().Any());
                    var vista = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Captaciones.Ahorros.AhorroOperacionView>().Single();
                    Assert.True(vista.IsEffectivelyVisible);
                    await Click(vista.GetVisualDescendants().OfType<SICAFIN.Desktop.Controls.Layout.PageHeader>().Single().FindControl<Button>("SecondaryButton")!);
                }
                ficha = Assert.IsType<SICAFIN.Desktop.ViewModels.Captaciones.Ahorros.AhorroFichaViewModel>(shell.CurrentViewModel);
                await ficha.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
                Assert.Equal(numero, ficha.Cuenta?.NumeroCuenta);
            }

            foreach (var (accion, monto, saldo) in MovimientosLibreta)
            {
                Dispatcher.UIThread.RunJobs();
                var fichaVista = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Captaciones.Ahorros.AhorroFichaView>().Single();
                await Click(Control<Button>(fichaVista, accion));
                var operacion = Assert.IsType<SICAFIN.Desktop.ViewModels.Captaciones.Ahorros.AhorroOperacionViewModel>(shell.CurrentViewModel);
                await operacion.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
                window.UpdateLayout();
                var vista = shellView.GetVisualDescendants().OfType<SICAFIN.Desktop.Views.Captaciones.Ahorros.AhorroOperacionView>().Single();
                vista.FindControl<AmountInput>("montoInput")!.SetCurrentValue(AmountInput.AmountProperty, monto);
                await Click(Control<Button>(vista, accion == "Depositar" ? "Revisar depósito" : "Revisar retiro"));
                await Wait(() => shellView.GetVisualDescendants().OfType<ConfirmationDialogView>().Any());
                var confirmacion = shellView.GetVisualDescendants().OfType<ConfirmationDialogView>().Single();
                await Click(confirmacion.GetVisualDescendants().OfType<Button>().Single(b =>
                    b.IsVisible && AutomationProperties.GetName(b) == (accion == "Depositar" ? "Sí, depositar" : "Sí, retirar")));
                await Wait(() => operacion.MostrarRecibo && !operacion.IsBusy);
                Assert.True(operacion.DatosReciboDisponibles);
                Assert.Equal(saldo, operacion.Cuenta?.Saldo);
                Assert.Equal(accion == "Depositar" ? 0m : 100m, operacion.SaldoAnterior);
                Assert.Equal(monto, operacion.UltimoMovimiento?.Monto);
                Assert.NotEmpty(operacion.CodigoRecibo);
                using (var check = boot.Services.CreateScope())
                {
                    var db = check.ServiceProvider.GetRequiredService<SicafinDbContext>();
                    Assert.Equal(saldo, (await db.CuentasAhorro.AsNoTracking().SingleAsync(c => c.NumeroCuenta == numero)).Saldo);
                }
                var recibo = vista.GetVisualDescendants().OfType<SICAFIN.Desktop.Controls.Layout.ReciboOperacion>().Single();
                await Click(Control<Button>(recibo, "Volver a la cuenta"));
                ficha = Assert.IsType<SICAFIN.Desktop.ViewModels.Captaciones.Ahorros.AhorroFichaViewModel>(shell.CurrentViewModel);
                await ficha.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            }
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task Journey_UI_RegistrarAprobarSocioYSolicitarCredito() => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var boot = Start();
        var window = new Window { Width = 1400, Height = 1000 };
        using var root = new RootNavigator(window, boot.Services);
        try
        {
            root.ShowLogin();
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var shell = await Login(window);
            using (var setup = boot.Services.CreateScope())
            {
                var product = await setup.ServiceProvider.GetRequiredService<IMediator>().Send(
                    new CrearProductoCredito("E2E UI", 12m, 100m, 10000m, 24, "admin"));
                Assert.True(product.EsExitoso);
                // Un producto de crédito no opera sin sus roles contables ni habilitado: lo configura el contador.
                var mediador = setup.ServiceProvider.GetRequiredService<IMediator>();
                foreach (var (rol, cuenta) in PlanContablePrueba.RolesCredito)
                    Assert.True((await mediador.Send(new SICAFIN.Application.Contabilidad.Comandos.CrearMapeoRolCredito(
                        product.Valor, rol, cuenta, null, "admin"))).EsExitoso);
                Assert.True((await mediador.Send(new SICAFIN.Application.Productos.Comandos.HabilitarProductoCredito(
                    product.Valor, "admin"))).EsExitoso);
            }
            shell.NavigateToCommand.Execute(Rutas.RegistrarSocio);
            var vm = Assert.IsType<SocioRegistroViewModel>(shell.CurrentViewModel);
            await vm.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            Dispatcher.UIThread.RunJobs();
            var shellView = Assert.IsType<MainShellView>(window.Content);
            var form = shellView.GetVisualDescendants().OfType<SocioRegistroView>().Single();
            var wizard = form.GetVisualDescendants().OfType<StepperWizard>().Single();
            // La validación visible bloquea avanzar con identidad vacía.
            await Click(wizard.FindControl<Button>("NextButton")!);
            Assert.Equal(0, wizard.CurrentStepIndex);
            form.FindControl<TextBox>("campoDocumento")!.SetCurrentValue(TextBox.TextProperty, "1101010104");
            form.FindControl<TextBox>("campoNombres")!.SetCurrentValue(TextBox.TextProperty, "Juana");
            form.FindControl<TextBox>("campoApellidos")!.SetCurrentValue(TextBox.TextProperty, "Prueba");
            form.GetVisualDescendants().OfType<DateField>().Single().SetCurrentValue(DateField.SelectedDateProperty, new DateTime(1990, 1, 1));
            await Click(wizard.FindControl<Button>("NextButton")!);
            await Wait(() => wizard.CurrentStepIndex == 1);
            form.FindControl<ComboBox>("campoSucursal")!.SelectedIndex = 0;
            Control<TextBox>(form, "Ciudad / Cantón").SetCurrentValue(TextBox.TextProperty, "Quito");
            Control<TextBox>(form, "Provincia").SetCurrentValue(TextBox.TextProperty, "Pichincha");
            await Click(wizard.FindControl<Button>("NextButton")!);
            await Wait(() => wizard.CurrentStepIndex == 2);
            await Click(wizard.FindControl<Button>("FinishButton")!);
            var ficha = Assert.IsType<SocioFichaViewModel>(shell.CurrentViewModel);
            await ficha.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            Assert.NotNull(ficha.Detalle);
            var socioId = ficha.Detalle.Id;
            Dispatcher.UIThread.RunJobs();
            var fichaView = shellView.GetVisualDescendants().OfType<SocioFichaView>().Single();
            var menuButton = Control<Button>(fichaView, "Acciones del socio");
            var flyout = Assert.IsType<MenuFlyout>(menuButton.Flyout);
            await Click(menuButton);
            var menus = flyout.Items.OfType<MenuItem>().SelectMany(m => m.Items.OfType<MenuItem>()).ToArray();
            var aprobar = menus.Single(m => Equals(m.Header, "Aprobar socio"));
            Assert.True(aprobar.IsVisible);
            Assert.Same(ficha.AprobarCommand, aprobar.Command);
            await SelectMenu(window, flyout, aprobar);
            await Wait(() => shell.IsModalOpen);
            var confirmacion = shellView.GetVisualDescendants().OfType<ConfirmationDialogView>().Single();
            var confirmarAprobacion = confirmacion.GetVisualDescendants().OfType<Button>()
                .Single(b => AutomationProperties.GetName(b) == "Aprobar socio" && b.IsEffectivelyVisible);
            await Click(confirmarAprobacion);
            await Wait(() => ficha.Detalle?.Estado == "Activo");
            flyout.Hide();

            // La acción del menú lleva el socio a la pantalla real de solicitud.
            await Click(menuButton);
            var nuevo = menus.Single(m => Equals(m.Header, "Nueva solicitud de crédito"));
            await SelectMenu(window, flyout, nuevo);
            var solicitud = Assert.IsType<CreditoSolicitudViewModel>(shell.CurrentViewModel);
            await solicitud.CargaActual.WaitAsync(TimeSpan.FromSeconds(15));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(socioId, solicitud.SocioSolicitante!.Id);
            var creditoView = shellView.GetVisualDescendants().OfType<CreditoSolicitudView>().Single();
            creditoView.FindControl<ComboBox>("campoProducto")!.SelectedItem = solicitud.Productos.Single(p => p.Nombre == "E2E UI");
            creditoView.FindControl<AmountInput>("montoInput")!.SetCurrentValue(AmountInput.AmountProperty, 1200m);
            creditoView.FindControl<NumericUpDown>("campoPlazo")!.Value = 12;
            await Click(Control<Button>(creditoView, "Registrar solicitud"));
            using var check = boot.Services.CreateScope();
            var db = check.ServiceProvider.GetRequiredService<SicafinDbContext>();
            Assert.Equal(EstadoCliente.Activo, (await db.Clientes.SingleAsync(c => c.Id == socioId)).Estado);
            var credito = await db.Creditos.SingleAsync(c => c.ClienteId == socioId);
            Assert.Equal(EstadoCredito.Solicitado, credito.Estado);
            Assert.Equal(1200m, credito.MontoSolicitado);
        }
        finally { window.Close(); }
    });
}
