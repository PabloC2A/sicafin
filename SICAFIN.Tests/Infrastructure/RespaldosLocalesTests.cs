using System.Text;
using Microsoft.Data.Sqlite;
using NSubstitute;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Respaldo;
using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.Infrastructure;

public sealed class RespaldosLocalesTests : IDisposable
{
    private readonly List<string> _roots = [];

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var root in _roots)
        {
            try
            {
                if (Directory.Exists(root))
                    Directory.Delete(root, recursive: true);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private (GestorRespaldosLocales Service, string Connection, string File) Create(bool authorized = true)
    {
        SQLitePCL.Batteries_V2.Init();
        var root = CarpetasPrueba.NuevoCaso("respaldo");
        _roots.Add(root);
        var file = Path.Combine(root, "sicafin.db");
        var connection = new SqliteConnectionStringBuilder { DataSource = file, Password = "clave-local-del-test", Pooling = false }.ConnectionString;
        using (var db = new SqliteConnection(connection))
        {
            db.Open(); using var cmd = db.CreateCommand();
            cmd.CommandText = "PRAGMA journal_mode=WAL; CREATE TABLE Usuarios(Id TEXT PRIMARY KEY); CREATE TABLE Clientes(Id TEXT PRIMARY KEY); INSERT INTO Clientes VALUES ('original');"; cmd.ExecuteNonQuery();
        }
        var user = Substitute.For<IUsuarioActual>(); user.Autenticado.Returns(authorized); user.Tiene(Permisos.AdminUsuarios).Returns(authorized); user.Codigo.Returns("administrador");
        return (new GestorRespaldosLocales(connection, user), connection, file);
    }
    private static long Count(string connection)
    {
        using var db = new SqliteConnection(connection); db.Open(); using var cmd = db.CreateCommand(); cmd.CommandText = "SELECT count(*) FROM Clientes"; return (long)cmd.ExecuteScalar()!;
    }
    [Fact]
    public async Task RespaldoCifrado_RecuperacionDiferida_ConservaCopiaAnterior_YNoSeRepite()
    {
        var (service, connection, file) = Create(); var backup = await service.CrearAsync();
        Assert.NotEqual("SQLite format 3\0", Encoding.ASCII.GetString(File.ReadAllBytes(backup)[..16]));
        using (var db = new SqliteConnection(connection)) { db.Open(); using var cmd = db.CreateCommand(); cmd.CommandText = "INSERT INTO Clientes VALUES ('posterior')"; cmd.ExecuteNonQuery(); }
        await service.ProgramarRecuperacionAsync(backup); Assert.Equal(2L, Count(connection));
        Assert.True(service.HayRecuperacionPendiente);
        GestorRespaldosLocales.AplicarPendiente(connection);
        Assert.Equal(1L, Count(connection)); Assert.False(service.HayRecuperacionPendiente);
        var previous = Assert.Single(Directory.GetFiles(Path.GetDirectoryName(file)!, "*.antes-recuperar-*.db"));
        Assert.Equal(2L, Count(new SqliteConnectionStringBuilder(connection) { DataSource = previous }.ConnectionString));
        GestorRespaldosLocales.AplicarPendiente(connection); Assert.Equal(1L, Count(connection));
    }
    [Fact]
    public async Task PendienteAlterado_SeRechazaSinImpedirArranqueNiCambiarBase()
    {
        var (service, connection, _) = Create(); var backup = await service.CrearAsync(); await service.ProgramarRecuperacionAsync(backup);
        var staged = Assert.Single(service.Listar(), f => f.Nombre.StartsWith("recuperar-", StringComparison.Ordinal));
        await File.WriteAllTextAsync(staged.Ruta, "contenido alterado");
        GestorRespaldosLocales.AplicarPendiente(connection);
        Assert.Equal(1L, Count(connection)); Assert.False(service.HayRecuperacionPendiente);
        Assert.Contains("No se aplicó", service.UltimoResultado);
    }
    [Fact]
    public async Task SinPermiso_NoPuedeLeerCrearNiPrepararRecuperacion()
    {
        var (service, _, file) = Create(false);
        Assert.Throws<UnauthorizedAccessException>(() => service.Listar());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CrearAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ProgramarRecuperacionAsync(file));
    }
    [Fact]
    public async Task RechazaBaseEnUsoYArchivoQueNoEsBase()
    {
        var (service, _, file) = Create();
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ProgramarRecuperacionAsync(file));
        var invalid = file + ".invalida"; await File.WriteAllTextAsync(invalid, "archivo sin estructura");
        await Assert.ThrowsAsync<SqliteException>(() => service.ProgramarRecuperacionAsync(invalid));
        Assert.False(service.HayRecuperacionPendiente);
    }
}
