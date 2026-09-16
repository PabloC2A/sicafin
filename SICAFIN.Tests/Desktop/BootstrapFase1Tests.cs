using System;
using SICAFIN.Desktop;
using SICAFIN.Desktop.Bootstrap;
using Xunit;

namespace SICAFIN.Tests.Desktop;

[Collection("BootstrapLifecycle")]
public sealed class BootstrapFase1Tests
{
    [Fact]
    public void Iniciar_ConArgumentosValidos_TransicionaABootstrappedYEntregaResultadoValido()
    {
        // Act
        using var result = Bootstrapper.Iniciar([]);

        // Assert
        Assert.NotNull(result);
        Assert.False(result.Disposed);
    }

    [Fact]
    public void Dispose_InvocacionMultiple_EsIdempotenteYNoLanzaExcepcion()
    {
        // Arrange
        using var result = Bootstrapper.Iniciar([]);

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
        // Act & Assert — Migrado F2: fallo real por ambiente inválido (antes --simulate-fatal-bootstrap).
        Assert.Throws<FatalBootstrapException>(() =>
            Bootstrapper.Iniciar(["--environment", "Testing"]));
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

        // Act — Migrado F2: fallo real por ambiente inválido (antes --simulate-fatal-bootstrap).
        int exitCode = Program.EjecutarArranque(
            ["--environment", "Testing"],
            _ => hookEjecutado = true);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.False(hookEjecutado);
    }
}
