using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Desktop.Controls.Accounting;
using SICAFIN.Desktop.Controls.Forms;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Contabilidad;
using SICAFIN.Desktop.Views.Contabilidad;
using SICAFIN.Tests.Desktop.ViewModels;
using System.Collections.ObjectModel;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class ContabilidadCalidadFase11LayoutTests
{
    [Fact]
    public void Partidas_TabYEnterMantienenElFocoAlQuitarOAgregarUnaLinea()
        => HeadlessAvalonia.Ejecutar(() =>
        {
            var primera = new JournalEntryLine();
            var segunda = new JournalEntryLine();
            var lineas = new ObservableCollection<JournalEntryLine> { primera, segunda };
            var tabla = new JournalEntryTable { Lines = lineas };
            var ventana = new Window { Width = 560, Height = 420, Content = tabla };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                ventana.UpdateLayout();
                var codigo = tabla.GetVisualDescendants().OfType<TextBox>()
                    .First(c => ReferenceEquals(c.DataContext, primera) && c.Classes.Contains("entry-code"));
                Assert.True(codigo.Focus(NavigationMethod.Tab));

                Tab();
                VerificarFoco("entry-debit", primera);
                Tab();
                VerificarFoco("entry-credit", primera);
                Tab();
                VerificarFoco("row-action", primera);
                Pulsar(Key.Enter, PhysicalKey.Enter);
                Assert.Same(segunda, Assert.Single(lineas));
                VerificarFoco("entry-code", segunda);

                Tab(); Tab(); Tab(); Tab();
                var agregar = Assert.IsType<Button>(tabla.FindControl<Button>("AddLineButton"));
                Assert.Same(agregar, ventana.FocusManager!.GetFocusedElement());
                Tab(RawInputModifiers.Shift);
                VerificarFoco("row-action", segunda);
                Pulsar(Key.Enter, PhysicalKey.Enter);
                Assert.Empty(lineas);
                Assert.Same(agregar, ventana.FocusManager!.GetFocusedElement());

                Pulsar(Key.Enter, PhysicalKey.Enter);
                var nueva = Assert.Single(lineas);
                VerificarFoco("entry-code", nueva);
            }
            finally { ventana.Close(); }

            void Tab(RawInputModifiers modificadores = RawInputModifiers.None) => Pulsar(Key.Tab, PhysicalKey.Tab, modificadores);

            void Pulsar(Key tecla, PhysicalKey fisica, RawInputModifiers modificadores = RawInputModifiers.None)
            {
                ventana.KeyPress(tecla, modificadores, fisica, null);
                ventana.KeyRelease(tecla, modificadores, fisica, null);
                Dispatcher.UIThread.RunJobs();
                ventana.UpdateLayout();
            }

            void VerificarFoco(string clase, JournalEntryLine linea)
            {
                var enfocado = Assert.IsAssignableFrom<Control>(ventana.FocusManager!.GetFocusedElement());
                Assert.Contains(clase, enfocado.Classes);
                Assert.Same(linea, enfocado.DataContext);
            }
        });

    [Theory]
    [InlineData(720, false)] [InlineData(1280, false)]
    [InlineData(720, true)] [InlineData(1280, true)]
    public Task EditorYMedios_ReutilizanControlesConImportesYSeleccionConservados(int ancho, bool oscuro)
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var m = Substitute.For<IMediator>(); ContabilidadCalidadFase11Datos.Plan(m); using var nav = new NavigationStore(); var sesion = ContabilidadFase8Datos.Sesion();
        var asiento = new AsientoManualViewModel(m, sesion, nav, FechaFija.Defecto); await asiento.CargaActual;
        asiento.Lineas[0].AccountCode = "1.1.01.05"; asiento.Lineas[0].Debit = 125m; asiento.Lineas[1].AccountCode = "2.1.01.05"; asiento.Lineas[1].Credit = 125m;
        Verificar(new AsientoManualView { DataContext = asiento }, vista =>
        {
            var tabla = Assert.Single(vista.GetVisualDescendants().OfType<JournalEntryTable>());
            Assert.Same(asiento.Lineas, tabla.Lines); Assert.Equal(125m, tabla.TotalDebit); Assert.Equal(125m, tabla.TotalCredit); Assert.True(tabla.IsBalanced);
        });
        var plan = new PlanCuentasViewModel(m, sesion, nav); await plan.CargaActual; plan.SelectedTabIndex = 1;
        var medio = Assert.Single(plan.MediosPago); var otro = medio with { Id = Guid.NewGuid(), Nombre = "Cheque certificado" }; plan.MediosPago.Add(otro);
        Verificar(new PlanCuentasView { DataContext = plan }, vista =>
        {
            var selector = Assert.Single(vista.GetVisualDescendants().OfType<MedioPagoSelector>(), s => s.IsEffectivelyVisible);
            Assert.Equal(medio.Id, selector.SelectedValue); selector.SelectedItem = otro; Dispatcher.UIThread.RunJobs(); Assert.Equal(otro.Id, plan.NuevoMapeoMedioId);
            Assert.True(selector.Bounds.Height >= 42);
        });

        void Verificar(Control vista, Action<Control> comprobar)
        {
            var ventana = new Window { Width = ancho, Height = 1100, RequestedThemeVariant = oscuro ? ThemeVariant.Dark : ThemeVariant.Light, Content = new ScrollViewer { Content = vista } };
            try { ventana.Show(); Dispatcher.UIThread.RunJobs(); ventana.UpdateLayout(); comprobar(vista); Assert.InRange(vista.Bounds.Width, 1, ventana.ClientSize.Width + 1); }
            finally { ventana.Close(); }
        }
    });
}
