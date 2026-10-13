using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Automation;
using Avalonia.Controls;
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
using SICAFIN.Desktop.ViewModels.Creditos;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Desktop.ViewModels.Socios;
using SICAFIN.Desktop.Views.Creditos;
using SICAFIN.Desktop.Views.Dialogs;
using SICAFIN.Desktop.Views.Seguridad;
using SICAFIN.Desktop.Views.Socios;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Infrastructure.Persistence;

using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.Desktop;

/// <summary>Vistas XAML, bindings, acciones de controles y navegación reales sobre SQLite temporal.</summary>
public sealed class E2EUiJourneysTests : E2EJourneyTest
{
    private const string Password = "E2E-admin-local-2026";
    private sealed class Fecha : IFechaOperativa
    {
        public DateOnly Hoy => new(2026, 10, 3);
        public DateTime Ahora => new(2026, 10, 3, 12, 0, 0);
    }

    private BootstrapResult Start()
    {
        var dir = Path.Combine(CarpetasPrueba.Raiz, "sicafin-e2e-ui-" + Guid.NewGuid().ToString("N"));
        return Own(PlanContablePrueba.Con(Bootstrapper.Iniciar(["--environment", "Development"],
            rutaDbOverride: Path.Combine(dir, "ui.db"), claveDbOverride: "E2E-ui-local",
            claveAdminOverride: Password, rutaLogsOverride: dir,
            configureServicesOverride: s => s.AddSingleton<IFechaOperativa, Fecha>())), dir);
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
