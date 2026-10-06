using SICAFIN.Desktop.Controls.Wizard;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class StepperWizardTests
{
    private static StepperWizard CrearWizard(Func<int, bool>? validador)
    {
        var wizard = new StepperWizard();
        wizard.Steps.Add(new WizardStep { Title = "Uno" });
        wizard.Steps.Add(new WizardStep { Title = "Dos" });
        wizard.Steps.Add(new WizardStep { Title = "Tres" });
        wizard.StepValidator = validador;
        return wizard;
    }

    [Fact]
    public void SinValidador_AvanzarLibre()
    {
        int indice = -1;
        HeadlessAvalonia.Ejecutar(() =>
        {
            var wizard = CrearWizard(null);
            wizard.NextCommand.Execute(null);
            indice = wizard.CurrentStepIndex;
        });

        Assert.Equal(1, indice);
    }

    [Fact]
    public void ValidadorFalso_BloqueaAvance()
    {
        int indice = -1;
        HeadlessAvalonia.Ejecutar(() =>
        {
            var wizard = CrearWizard(_ => false);
            wizard.NextCommand.Execute(null);
            indice = wizard.CurrentStepIndex;
        });

        Assert.Equal(0, indice);
    }

    [Fact]
    public void ValidadorVerdadero_PermiteAvance()
    {
        int indice = -1;
        HeadlessAvalonia.Ejecutar(() =>
        {
            var wizard = CrearWizard(_ => true);
            wizard.NextCommand.Execute(null);
            indice = wizard.CurrentStepIndex;
        });

        Assert.Equal(1, indice);
    }

    [Fact]
    public void Validador_RecibeIndiceDelPasoActual()
    {
        int? recibido = null;
        HeadlessAvalonia.Ejecutar(() =>
        {
            var wizard = CrearWizard(paso =>
            {
                recibido = paso;
                return true;
            });
            wizard.NextCommand.Execute(null);
        });

        Assert.Equal(0, recibido);
    }

    [Fact]
    public void Atras_SiemprePermitidoAunqueFalleValidador()
    {
        int indice = -1;
        HeadlessAvalonia.Ejecutar(() =>
        {
            var wizard = CrearWizard(_ => true);
            wizard.NextCommand.Execute(null);
            wizard.NextCommand.Execute(null);
            wizard.StepValidator = _ => false;
            wizard.BackCommand.Execute(null);
            indice = wizard.CurrentStepIndex;
        });

        Assert.Equal(1, indice);
    }

    [Fact]
    public void SaltoAdelante_BloqueadoSiPasoActualInvalido()
    {
        int indice = -1;
        HeadlessAvalonia.Ejecutar(() =>
        {
            var wizard = CrearWizard(_ => false);
            wizard.GoToStepCommand.Execute(2);
            indice = wizard.CurrentStepIndex;
        });

        Assert.Equal(0, indice);
    }

    [Fact]
    public void SaltoAtras_PermitidoAunqueFalleValidador()
    {
        int indice = -1;
        HeadlessAvalonia.Ejecutar(() =>
        {
            var wizard = CrearWizard(_ => true);
            wizard.GoToStepCommand.Execute(2);
            wizard.StepValidator = _ => false;
            wizard.GoToStepCommand.Execute(0);
            indice = wizard.CurrentStepIndex;
        });

        Assert.Equal(0, indice);
    }
    [Fact]
    public void VerificacionAsincrona_EsperaSinSaltarNiDuplicarAvance()
    {
        HeadlessAvalonia.Ejecutar(() =>
        {
            var wizard = CrearWizard(_ => true);
            var consulta = new TaskCompletionSource<bool>();
            wizard.StepValidatorAsync = _ => consulta.Task;
            wizard.NextCommand.Execute(null);
            Assert.Equal(0, wizard.CurrentStepIndex);
            wizard.GoToStepCommand.Execute(1);
            Assert.Equal(0, wizard.CurrentStepIndex);
            consulta.SetResult(true);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.Equal(1, wizard.CurrentStepIndex);
        });
    }
    [Fact]
    public void Vertical_ConservaContenidoYContextoAlVolver()
    {
        HeadlessAvalonia.Ejecutar(() =>
        {
            var datos = new object();
            var wizard = CrearWizard(_ => true); wizard.DataContext = datos; wizard.IsVertical = true;
            var primero = (WizardStep)wizard.Steps[0];
            var campo = new Avalonia.Controls.TextBox { Text = "Dato editado" }; primero.Content = campo;
            wizard.NextCommand.Execute(null);
            Assert.Equal(1, wizard.CurrentStepIndex);
            Assert.Same(datos, primero.DataContext);
            wizard.BackCommand.Execute(null);
            Assert.Equal(0, wizard.CurrentStepIndex);
            Assert.Same(campo, primero.Content); Assert.Equal("Dato editado", campo.Text);
            Assert.Null(wizard.CurrentStepContent);
        });
    }
}
