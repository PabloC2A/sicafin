using System;
using System.IO;
using SICAFIN.Desktop;
using SICAFIN.Desktop.Bootstrap;
using Xunit;

using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.Arranque;

[Collection("BootstrapLifecycle")]
public sealed class BootstrapperTests
{
    [Fact]
    public void Iniciar_MismaBaseImpideOtraInstanciaHastaLiberarElArranque()
    {
        string dirLogs = CrearDirTemporal();
        string dbPath = Path.Combine(dirLogs, "sicafin-exclusion.db");
        try
        {
            using (var primera = Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, rutaDbOverride: dbPath))
            {
                var error = Assert.Throws<FatalBootstrapException>(() =>
                    Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, rutaDbOverride: dbPath));
                Assert.Contains("acceso exclusivo", error.Message, StringComparison.Ordinal);
            }

            using var siguiente = Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, rutaDbOverride: dbPath);
            Assert.True(siguiente.DatabaseReady);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void Iniciar_ConArgumentosValidos_TransicionaABootstrappedYEntregaResultadoValido()
    {
        string dirLogs = CrearDirTemporal();
        string dbPath = Path.Combine(dirLogs, "sicafin-isolated.db");
        try
        {
            // Act
            using var result = Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, rutaDbOverride: dbPath);

            // Assert
            Assert.NotNull(result);
            Assert.False(result.Disposed);
            Assert.NotNull(result.Logger);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void Dispose_InvocacionMultiple_EsIdempotenteYNoLanzaExcepcion()
    {
        string dirLogs = CrearDirTemporal();
        string dbPath = Path.Combine(dirLogs, "sicafin-isolated.db");
        try
        {
            // Arrange
            using var result = Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, rutaDbOverride: dbPath);

            // Act & Assert
            result.Dispose();
            Assert.True(result.Disposed);

            // Segunda llamada no debe arrojar excepción ni modificar el estado final
            result.Dispose();
            Assert.True(result.Disposed);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void UsingScope_AlSalirDelAmbito_GarantizaDisposicionDeterminista()
    {
        string dirLogs = CrearDirTemporal();
        string dbPath = Path.Combine(dirLogs, "sicafin-isolated.db");
        try
        {
            BootstrapResult? capturado = null;

            // Act
            using (var bootstrap = Bootstrapper.Iniciar(["--environment", "Development"], dirLogs, rutaDbOverride: dbPath))
            {
                capturado = bootstrap;
                Assert.False(capturado.Disposed);
            }

            // Assert - Al salir del scope del using, Dispose() debió ejecutarse
            Assert.NotNull(capturado);
            Assert.True(capturado.Disposed);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void Iniciar_ConAmbienteInvalido_LanzaFatalBootstrapExceptionYNoProduceResultado()
    {
        string dirLogs = CrearDirTemporal();
        try
        {
            // Act & Assert — Migrado F2: fallo real por ambiente inválido.
            Assert.Throws<FatalBootstrapException>(() =>
                Bootstrapper.Iniciar(["--environment", "Testing"], dirLogs));
        }
        finally
        {
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void EjecutarArranque_ConFlujoNormal_RetornaCodigoCeroYLiberaRecursos()
    {
        string dirLogs = CrearDirTemporal();
        string dbPath = Path.Combine(dirLogs, "sicafin-isolated.db");
        try
        {
            BootstrapResult? capturado = null;

            // Act
            int exitCode = Program.EjecutarArranque(["--environment", "Development", "--Database:Path", dbPath], b =>
            {
                capturado = b;
                Assert.False(b.Disposed);
            }, dirLogs);

            // Assert
            Assert.Equal(0, exitCode);
            Assert.NotNull(capturado);
            Assert.True(capturado.Disposed);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            EliminarDirTemporal(dirLogs);
        }
    }

    [Fact]
    public void EjecutarArranque_ConFalloFatal_RetornaCodigoUnoYNoContinuaElFlujoPosterior()
    {
        string dirLogs = CrearDirTemporal();
        try
        {
            bool hookEjecutado = false;

            // Act — Migrado F2: fallo real por ambiente inválido.
            int exitCode = Program.EjecutarArranque(
                ["--environment", "Testing"],
                _ => hookEjecutado = true,
                dirLogs);

            // Assert
            Assert.Equal(1, exitCode);
            Assert.False(hookEjecutado);
        }
        finally
        {
            EliminarDirTemporal(dirLogs);
        }
    }

    private static string CrearDirTemporal()
    {
        string path = Path.Combine(CarpetasPrueba.Raiz, "SICAFIN_F1_L_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void EliminarDirTemporal(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
