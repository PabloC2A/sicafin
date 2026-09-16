using System;
using SICAFIN.Desktop;
using SICAFIN.Desktop.Bootstrap;
using Xunit;

namespace SICAFIN.Tests.Desktop;

public sealed class BootstrapFase1Tests
{
    [Fact]
    public void Iniciar_ConArgumentosValidos_TransicionaABootstrappedYEntregaResultadoValido()
    {
        // Act
        var result = Bootstrapper.Iniciar([]);

        // Assert
        Assert.NotNull(result);
        Assert.False(result.Disposed);
    }

    [Fact]
    public void Dispose_InvocacionMultiple_EsIdempotenteYNoLanzaExcepcion()
    {
        // Arrange
        var result = Bootstrapper.Iniciar([]);

        // Act & Assert
        result.Dispose();
        Assert.True(result.Disposed);

        // Segunda llamada no debe arrojar excepción ni modificar el estado final
        result.Dispose();
        Assert.True(result.Disposed);
    }

    [Fact]
    public void UsingScope_AlSalirDelAmbito_GarantizaDisposicionDeterminista()
    {
        BootstrapResult? capturado = null;

        // Act
        using (var bootstrap = Bootstrapper.Iniciar([]))
        {
            capturado = bootstrap;
            Assert.False(capturado.Disposed);
        }

        // Assert - Al salir del scope del using, Dispose() debió ejecutarse
        Assert.NotNull(capturado);
        Assert.True(capturado.Disposed);
    }

    [Fact]
    public void Iniciar_ConSimulacionDeFalloFatal_LanzaFatalBootstrapExceptionYNoProduceResultado()
    {
        // Act & Assert
        Assert.Throws<FatalBootstrapException>(() =>
            Bootstrapper.Iniciar(["--simulate-fatal-bootstrap"]));
    }

    [Fact]
    public void EjecutarArranque_ConFlujoNormal_RetornaCodigoCeroYLiberaRecursos()
    {
        BootstrapResult? capturado = null;

        // Act
        int exitCode = Program.EjecutarArranque([], b =>
        {
            capturado = b;
            Assert.False(b.Disposed);
        });

        // Assert
        Assert.Equal(0, exitCode);
        Assert.NotNull(capturado);
        Assert.True(capturado.Disposed);
    }

    [Fact]
    public void EjecutarArranque_ConFalloFatal_RetornaCodigoUnoYNoContinuaElFlujoPosterior()
    {
        bool hookEjecutado = false;

        // Act
        int exitCode = Program.EjecutarArranque(
            ["--simulate-fatal-bootstrap"],
            _ => hookEjecutado = true);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.False(hookEjecutado);
    }
}
