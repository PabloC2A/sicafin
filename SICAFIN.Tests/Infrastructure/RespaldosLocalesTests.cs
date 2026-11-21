using System.Text;
using Microsoft.Data.Sqlite;
using NSubstitute;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Respaldo;
using SICAFIN.Tests.Soporte;

namespace SICAFIN.Tests.Infrastructure;

public sealed class RespaldosLocalesTests : IDisposable
{
    private readonly List<string> _roots = [];

    public void Dispose()
    {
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
        var id = Guid.CreateVersion7();
        var rol = Guid.CreateVersion7();
        using (var db = new SqliteConnection(connection))
        {
            db.Open(); using var cmd = db.CreateCommand();
            cmd.CommandText = """
                PRAGMA journal_mode=WAL;
                CREATE TABLE Roles(Id TEXT PRIMARY KEY, Activo INTEGER, Permisos TEXT);
                CREATE TABLE Usuarios(Id TEXT PRIMARY KEY, Codigo TEXT, RolId TEXT, RevisionSeguridad TEXT, Activo INTEGER, Bloqueado INTEGER);
                CREATE TABLE Clientes(Id TEXT PRIMARY KEY);
                CREATE TABLE TurnosCaja(Estado TEXT);
                INSERT INTO Roles VALUES ($rol, 1, '["admin.usuarios"]');
                INSERT INTO Usuarios VALUES ($id, 'administrador', $rol, $revision, 1, 0);
                INSERT INTO Clientes VALUES ('original');
                """;
            cmd.Parameters.AddWithValue("$id", id);
            cmd.Parameters.AddWithValue("$rol", rol);
            cmd.Parameters.AddWithValue("$revision", Guid.Empty);
            cmd.ExecuteNonQuery();
        }
        var user = Substitute.For<IUsuarioActual>(); user.Autenticado.Returns(authorized); user.Tiene(Permisos.AdminUsuarios).Returns(authorized); user.Codigo.Returns("administrador");
        Task<Resultado<SesionDto>> Autenticar(string codigo, string clave, CancellationToken ct) =>
            Task.FromResult(clave == "actual-prueba"
                ? Resultado<SesionDto>.Exitoso(new(id, codigo, "Usuario de prueba", rol, "Administrador", [Permisos.AdminUsuarios], DateTime.UtcNow))
                : Resultado<SesionDto>.Fallido(DomainError.Invalid("Credenciales inválidas.")));
        return (new GestorRespaldosLocales(connection, user, Autenticar), connection, file);
    }

    private static void Ejecutar(string connection, string sql)
    {
        using var db = new SqliteConnection(connection);
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
    private static long Count(string connection)
    {
        using var db = new SqliteConnection(connection); db.Open(); using var cmd = db.CreateCommand(); cmd.CommandText = "SELECT count(*) FROM Clientes"; return (long)cmd.ExecuteScalar()!;
    }

    private static void AplicarDesdeArranque(string connection)
    {
        using var acceso = AccesoExclusivoBase.Adquirir(new SqliteConnectionStringBuilder(connection).DataSource);
        GestorRespaldosLocales.AplicarPendiente(connection, acceso);
    }
    [Fact]
    public async Task RespaldoCifrado_RecuperacionDiferida_ConservaCopiaAnterior_YNoSeRepite()
    {
        var (service, connection, file) = Create(); var backup = await service.CrearAsync();
        Assert.NotEqual("SQLite format 3\0", Encoding.ASCII.GetString(File.ReadAllBytes(backup)[..16]));
        using (var db = new SqliteConnection(connection)) { db.Open(); using var cmd = db.CreateCommand(); cmd.CommandText = "INSERT INTO Clientes VALUES ('posterior')"; cmd.ExecuteNonQuery(); }
        await service.ProgramarRecuperacionAsync(backup, "actual-prueba"); Assert.Equal(2L, Count(connection));
        Assert.True(service.HayRecuperacionPendiente);
        AplicarDesdeArranque(connection);
        Assert.Equal(1L, Count(connection)); Assert.False(service.HayRecuperacionPendiente);
        var previous = Assert.Single(Directory.GetFiles(Path.GetDirectoryName(file)!, "*.antes-recuperar-*.db"));
        Assert.Equal(2L, Count(new SqliteConnectionStringBuilder(connection) { DataSource = previous }.ConnectionString));
        AplicarDesdeArranque(connection); Assert.Equal(1L, Count(connection));
    }
    [Fact]
    public async Task PendienteAlterado_SeRechazaSinImpedirArranqueNiCambiarBase()
    {
        var (service, connection, _) = Create(); var backup = await service.CrearAsync(); await service.ProgramarRecuperacionAsync(backup, "actual-prueba");
        Assert.Single(service.Listar());
        var staged = Assert.Single(Directory.GetFiles(service.Carpeta, "recuperar-*.db"));
        await File.WriteAllTextAsync(staged, "contenido alterado");
        AplicarDesdeArranque(connection);
        Assert.Equal(1L, Count(connection)); Assert.False(service.HayRecuperacionPendiente);
        Assert.Contains("No se aplicó", service.UltimoResultado);
    }
    [Fact]
    public async Task SinPermiso_NoPuedeLeerCrearNiPrepararRecuperacion()
    {
        var (service, _, file) = Create(false);
        Assert.Throws<UnauthorizedAccessException>(() => service.Listar());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.CrearAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ProgramarRecuperacionAsync(file, "actual-prueba"));
    }
    [Fact]
    public async Task RechazaBaseEnUsoYArchivoQueNoEsBase()
    {
        var (service, _, file) = Create();
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ProgramarRecuperacionAsync(file, "actual-prueba"));
        var invalid = file + ".invalida"; await File.WriteAllTextAsync(invalid, "archivo sin estructura");
        await Assert.ThrowsAsync<SqliteException>(() => service.ProgramarRecuperacionAsync(invalid, "actual-prueba"));
        Assert.False(service.HayRecuperacionPendiente);
    }

    [Fact]
    public async Task Preparar_ExigeClaveActualYCajaCerradaYConservaLaPrimeraConfirmacion()
    {
        var (service, connection, file) = Create();
        var backup = await service.CrearAsync();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.ProgramarRecuperacionAsync(backup, "incorrecta"));
        Assert.False(service.HayRecuperacionPendiente);

        Ejecutar(connection, "INSERT INTO TurnosCaja VALUES ('Abierto');");
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ProgramarRecuperacionAsync(backup, "actual-prueba"));
        Assert.False(service.HayRecuperacionPendiente);
        Ejecutar(connection, "DELETE FROM TurnosCaja;");

        await service.ProgramarRecuperacionAsync(backup, "actual-prueba");
        var manifest = file + ".recuperacion.json";
        var original = await File.ReadAllTextAsync(manifest);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ProgramarRecuperacionAsync(backup, "actual-prueba"));
        Assert.Equal(original, await File.ReadAllTextAsync(manifest));
    }

    [Theory]
    [InlineData("turno")]
    [InlineData("cuenta")]
    [InlineData("firma")]
    public async Task Aplicar_ConservaBaseSiCambioLaAutorizacionOElEstadoDeCaja(string cambio)
    {
        var (service, connection, file) = Create();
        var backup = await service.CrearAsync();
        Ejecutar(connection, "INSERT INTO Clientes VALUES ('posterior');");
        await service.ProgramarRecuperacionAsync(backup, "actual-prueba");
        switch (cambio)
        {
            case "turno": Ejecutar(connection, "INSERT INTO TurnosCaja VALUES ('Abierto');"); break;
            case "cuenta": Ejecutar(connection, "UPDATE Usuarios SET Bloqueado = 1;"); break;
            case "firma":
                var manifest = file + ".recuperacion.json";
                var original = await File.ReadAllTextAsync(manifest);
                await File.WriteAllTextAsync(manifest, original.Replace("administrador", "otra-cuenta", StringComparison.Ordinal));
                break;
        }

        AplicarDesdeArranque(connection);

        Assert.Equal(2L, Count(connection));
        Assert.False(service.HayRecuperacionPendiente);
        Assert.Contains("No se aplicó", service.UltimoResultado);
    }

    [Fact]
    public async Task Aplicar_FalloAlGuardarAvisoNoCambiaElResultadoDeLaRestauracion()
    {
        var (service, connection, file) = Create();
        var backup = await service.CrearAsync();
        Ejecutar(connection, "INSERT INTO Clientes VALUES ('posterior');");
        await service.ProgramarRecuperacionAsync(backup, "actual-prueba");
        Directory.CreateDirectory(file + ".recuperacion-resultado.txt");

        AplicarDesdeArranque(connection);

        Assert.Equal(1L, Count(connection));
        Assert.False(service.HayRecuperacionPendiente);
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(file)!, "*.recuperacion.json.aplicada-*"));
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(file)!, "*.recuperacion.json.rechazada-*"));
    }

    [Fact]
    public async Task UnIndiceDeRendimientoNoInvalidaUnaCopiaConElMismoEsquemaDeDatos()
    {
        var (service, connection, _) = Create();
        Ejecutar(connection, "ALTER TABLE Clientes ADD COLUMN FechaIngreso TEXT; ALTER TABLE Clientes ADD COLUMN Estado TEXT;");
        var backup = await service.CrearAsync();
        Ejecutar(connection, """
            CREATE INDEX IX_Clientes_FechaIngreso_Estado ON Clientes(FechaIngreso, Estado);
            INSERT INTO Clientes(Id) VALUES ('posterior');
            """);

        await service.ProgramarRecuperacionAsync(backup, "actual-prueba");
        AplicarDesdeArranque(connection);

        Assert.Equal(1L, Count(connection));
        Assert.False(service.HayRecuperacionPendiente);
        Assert.Contains("aplicada correctamente", service.UltimoResultado);
    }
}
