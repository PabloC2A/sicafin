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
}
