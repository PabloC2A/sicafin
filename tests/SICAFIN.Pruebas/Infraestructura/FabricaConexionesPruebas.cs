using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Infraestructura;

/// <summary>
/// Fábrica de conexiones y verificación de arranque (SCRUM-80, ADR-031, ADR-039). Las bases
/// cifradas se crean en la carpeta temporal de cada prueba con una clave generada en la propia
/// prueba, copiando <c>caja-inicial.db</c> con la API de respaldo hacia un destino ya cifrado.
/// </summary>
[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-80")]
public sealed partial class FabricaConexionesPruebas : BaseDePrueba
{
    private readonly ITestOutputHelper _salida = TestContext.Current.TestOutputHelper!;

    // ---------- CA-1 ----------

    [Fact]
    [Trait("Criterio", "SCRUM-80/CA-1")]
    public void SoloLaFabrica_CreaConexiones()
    {
        var carpetaFabrica = Path.Combine("src", "SICAFIN.Infraestructura.Datos", "Conexion") + Path.DirectorySeparatorChar;
        var infractores = Directory.EnumerateFiles(RutasRepositorio.Ruta("src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Split(Path.DirectorySeparatorChar).Any(s => s is "bin" or "obj"))
            .Where(f => !Path.GetRelativePath(RutasRepositorio.Raiz, f).StartsWith(carpetaFabrica, StringComparison.OrdinalIgnoreCase))
            .Where(f => CreaConexion().IsMatch(File.ReadAllText(f)))
            .Select(f => Path.GetRelativePath(RutasRepositorio.Raiz, f))
            .ToArray();

        Assert.True(infractores.Length == 0, "Código que abre conexiones fuera de FabricaConexiones: " + string.Join(", ", infractores));
    }

    // ---------- CA-2 ----------

    [Fact]
    [Trait("Criterio", "SCRUM-80/CA-2")]
    public void BaseCifrada_ArrancaOperativa()
    {
        var clave = ClaveAleatoria();
        var ruta = CrearCopiaCifrada("operativa.db", clave);

        var fabrica = Fabrica(ruta, clave);
        var arranque = fabrica.VerificarArranque();

        Assert.True(arranque.Estado == EstadoArranque.Operativo, string.Join(" | ", arranque.Fallas));
        Assert.Equal(FabricaConexiones.VersionEsquemaActual, arranque.VersionEsquema);
        Assert.False(VerificacionArranque.CabeceraEsTextoPlano(ruta));
        using var conexion = fabrica.Abrir();
        Assert.Equal("ok", Escalar(conexion, "PRAGMA integrity_check;"));
        Assert.True((long)Escalar(conexion, "SELECT count(*) FROM reg_norma;")! > 0, "La copia cifrada debe contener la semilla de reg_norma.");
        Assert.True((long)Escalar(conexion, "SELECT count(*) FROM reg_parametro_normativo;")! > 0, "La copia cifrada debe contener la semilla de reg_parametro_normativo.");
    }

    [Fact]
    [Trait("Criterio", "SCRUM-80/CA-2")]
    public void CadenaDeConexion_UsaSqlcipherV4ClaveEnPasswordYSinPool()
    {
        var clave = ClaveAleatoria();
        var cadena = new SqliteConnectionStringBuilder(FabricaConexiones.CadenaConexion(RutaBase, clave));

        Assert.EndsWith("?cipher=sqlcipher&legacy=4", cadena.DataSource, StringComparison.Ordinal);
        Assert.StartsWith("file:", cadena.DataSource, StringComparison.Ordinal);
        Assert.DoesNotContain(clave, cadena.DataSource, StringComparison.Ordinal);
        Assert.Equal(clave, cadena.Password);
        Assert.False(cadena.Pooling);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-80/CA-2")]
    public void BaseCifrada_EnRutaConNumeral_ArrancaOperativaYPasaIntegridad()
    {
        var clave = ClaveAleatoria();
        var ruta = CrearCopiaCifrada(Path.Combine("dir#prueba", "caja#1.db"), clave);
        var cadena = new SqliteConnectionStringBuilder(FabricaConexiones.CadenaConexion(ruta, clave));

        Assert.StartsWith("file:", cadena.DataSource, StringComparison.Ordinal);
        Assert.EndsWith("?cipher=sqlcipher&legacy=4", cadena.DataSource, StringComparison.Ordinal);
        Assert.DoesNotContain("#", cadena.DataSource, StringComparison.Ordinal);
        Assert.Contains("%23", cadena.DataSource, StringComparison.Ordinal);

        var fabrica = Fabrica(ruta, clave);
        var arranque = fabrica.VerificarArranque();

        Assert.True(arranque.Estado == EstadoArranque.Operativo, string.Join(" | ", arranque.Fallas));
        Assert.False(VerificacionArranque.CabeceraEsTextoPlano(ruta));
        using var conexion = fabrica.Abrir();
        Assert.Equal("ok", Escalar(conexion, "PRAGMA integrity_check;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-80/CA-2")]
    public void BaseSinCifrar_NoOpera()
    {
        // La copia de BaseDePrueba está sin cifrar: con las opciones de producción no arranca.
        var fabrica = Fabrica(RutaBase, ClaveAleatoria());

        var arranque = fabrica.VerificarArranque();

        Assert.Equal(EstadoArranque.Fallido, arranque.Estado);
        Assert.Contains(arranque.Fallas, f => f.Contains("SQLite format 3", StringComparison.Ordinal));
        Assert.Throws<ErrorConexion>(fabrica.Abrir);
        Assert.Throws<ErrorConexion>(fabrica.AbrirAdministracionTecnica);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-80/CA-2")]
    public void SinVerificarArranque_NoEntregaConexiones()
    {
        var clave = ClaveAleatoria();
        var fabrica = Fabrica(CrearCopiaCifrada("sin-verificar.db", clave), clave);

        Assert.Throws<ErrorConexion>(fabrica.Abrir);
        Assert.Throws<ErrorConexion>(fabrica.AbrirAdministracionTecnica);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-80/CA-2")]
    public void EsquemaAnterior_ArrancaEnModoRestringido()
    {
        var clave = ClaveAleatoria();
        var ruta = CrearCopiaCifrada("anterior.db", clave, versionEsquema: FabricaConexiones.VersionEsquemaActual - 1);
        var fabrica = Fabrica(ruta, clave);

        var arranque = fabrica.VerificarArranque();

        Assert.Equal(EstadoArranque.Restringido, arranque.Estado);
        var error = Assert.Throws<ErrorConexion>(fabrica.Abrir);
        Assert.Contains("administración técnica", error.Message, StringComparison.Ordinal);
        using var tecnica = fabrica.AbrirAdministracionTecnica();
        Assert.Equal((long)(FabricaConexiones.VersionEsquemaActual - 1), Escalar(tecnica, "PRAGMA user_version;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-80/CA-2")]
    public void EsquemaPosterior_NoOpera()
    {
        var clave = ClaveAleatoria();
        var ruta = CrearCopiaCifrada("posterior.db", clave, versionEsquema: FabricaConexiones.VersionEsquemaActual + 1);

        var arranque = Fabrica(ruta, clave).VerificarArranque();

        Assert.Equal(EstadoArranque.Fallido, arranque.Estado);
        Assert.Contains(arranque.Fallas, f => f.Contains("posterior", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-80/CA-2")]
    public void Pragmas_CoincidenConLaFuenteUnicaDelEsquema()
    {
        var fuente = File.ReadAllLines(RutasRepositorio.Pragmas)
            .Select(l => l.Split("--", 2)[0].Trim())
            .Where(l => l.StartsWith("PRAGMA", StringComparison.OrdinalIgnoreCase))
            .Select(Normalizar)
            .ToArray();

        Assert.Equal(fuente, FabricaConexiones.Pragmas.Select(Normalizar).ToArray());

        static string Normalizar(string pragma) => Espacios().Replace(pragma, " ").Trim().TrimEnd(';').ToUpperInvariant();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-80/CA-2")]
    public void Funciones_Sha256YCtxSesionRegistradas()
    {
        var sesion = Guid.CreateVersion7();
        SesionDePrueba = sesion;
        using var conexion = AbrirConexion();

        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData("SICAFIN"u8)), Escalar(conexion, "SELECT sha256('SICAFIN');"));
        Assert.Equal(DBNull.Value, Escalar(conexion, "SELECT sha256(NULL);"));
        Assert.Equal(sesion.ToString("D", CultureInfo.InvariantCulture), Escalar(conexion, "SELECT ctx_sesion();"));

        // La sesión se lee en cada llamada: al cambiar la operación cambia sin reabrir.
        SesionDePrueba = null;
        Assert.Equal(DBNull.Value, Escalar(conexion, "SELECT ctx_sesion();"));
    }

    // ---------- CA-3 ----------

    [Fact]
    [Trait("Criterio", "SCRUM-80/CA-3")]
    public void SinClave_NoAbre()
    {
        var ruta = CrearCopiaCifrada("sin-clave.db", ClaveAleatoria());
        var fabrica = new FabricaConexiones(new OpcionesConexion { RutaBase = ruta, Proteccion = ProteccionClave.Ninguna }, () => null);

        var error = Assert.Throws<ErrorConexion>(fabrica.AbrirSinVerificar);

        Assert.Contains("Falta la clave", error.Message, StringComparison.Ordinal);
        Assert.True(fabrica.AbreSinClave() is false);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-80/CA-3")]
    public void ClaveErronea_DaErrorLimpioSinMostrarLaClave()
    {
        var ruta = CrearCopiaCifrada("clave-erronea.db", ClaveAleatoria());
        var otraClave = ClaveAleatoria();

        var error = Assert.Throws<ErrorConexion>(Fabrica(ruta, otraClave).AbrirSinVerificar);

        Assert.Contains("SQLite Error 26", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(otraClave, error.ToString(), StringComparison.Ordinal);
        Assert.Equal(26, Assert.IsType<SqliteException>(error.InnerException).SqliteErrorCode);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-80/CA-3")]
    public void ClaveProtegidaConDpapi_AbreLaBase()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("DPAPI solo existe en Windows.");
            return;
        }

        var clave = ClaveAleatoria();
        var ruta = CrearCopiaCifrada("dpapi.db", clave);
        var protegida = FabricaConexiones.ProtegerClave(clave);

        var fabrica = new FabricaConexiones(new OpcionesConexion { RutaBase = ruta, ClaveBase = protegida, Proteccion = ProteccionClave.Dpapi }, () => null);

        Assert.DoesNotContain(clave, protegida, StringComparison.Ordinal);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-80/CA-3")]
    public void RotarClave_ConRespaldoVerificado_CambiaLaClaveYRechazaLaAnterior()
    {
        var claveAnterior = ClaveAleatoria();
        var ruta = CrearCopiaCifrada("rotacion.db", claveAnterior);
        var respaldo = Path.Combine(CarpetaTemporal, "rotacion-respaldo.db");
        File.Copy(ruta, respaldo);
        var claveNueva = ClaveAleatoria();

        var nuevas = Fabrica(ruta, claveAnterior).RotarClave(claveNueva, respaldo);

        Assert.Equal(EstadoArranque.Operativo, new FabricaConexiones(nuevas, () => null).VerificarArranque().Estado);
        Assert.Throws<ErrorConexion>(Fabrica(ruta, claveAnterior).AbrirSinVerificar);
        Assert.False(VerificacionArranque.CabeceraEsTextoPlano(ruta));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-80/CA-3")]
    public void RotarClave_SinRespaldo_NoTocaLaBase()
    {
        var clave = ClaveAleatoria();
        var ruta = CrearCopiaCifrada("rotacion-sin-respaldo.db", clave);

        Assert.Throws<ErrorConexion>(() => Fabrica(ruta, clave).RotarClave(ClaveAleatoria(), Path.Combine(CarpetaTemporal, "no-existe.db")));

        Assert.Equal(EstadoArranque.Operativo, Fabrica(ruta, clave).VerificarArranque().Estado);
    }

    // ---------- CA-4 ----------

    [Fact]
    [Trait("Criterio", "SCRUM-80/CA-4")]
    public void BaseCifradaEnPrueba_AbreConSuClaveYNoConOtra()
    {
        var clave = ClaveAleatoria();
        var ruta = CrearCopiaCifrada("ca4.db", clave);

        Assert.Equal(EstadoArranque.Operativo, Fabrica(ruta, clave).VerificarArranque().Estado);
        Assert.Equal(EstadoArranque.Fallido, Fabrica(ruta, ClaveAleatoria()).VerificarArranque().Estado);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-80/CA-4")]
    public void OpcionSinCifrado_NoEsPublica()
    {
        var propiedad = typeof(OpcionesConexion).GetProperty(nameof(OpcionesConexion.SinCifradoParaPruebas), BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!;

        Assert.False(propiedad.GetMethod!.IsPublic);
        Assert.False(propiedad.SetMethod!.IsPublic);
        Assert.Null(typeof(OpcionesConexion).GetProperty(nameof(OpcionesConexion.SinCifradoParaPruebas), BindingFlags.Instance | BindingFlags.Public));
    }

    // ---------- CA-5 ----------

    [Fact]
    [Trait("Criterio", "SCRUM-80/CA-5")]
    public void CompactacionIncremental_SobreBaseCifrada_LiberaPaginasYConservaElCifrado()
    {
        var clave = ClaveAleatoria();
        var ruta = CrearCopiaCifrada("compactacion.db", clave);
        var fabrica = Fabrica(ruta, clave);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        using (var conexion = fabrica.Abrir())
        {
            Assert.Equal(2L, Escalar(conexion, "PRAGMA auto_vacuum;")); // INCREMENTAL
            Ejecutar(conexion, "CREATE TABLE prueba_compactacion (id INTEGER PRIMARY KEY, relleno BLOB NOT NULL) STRICT;");
            Ejecutar(conexion, "WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < 3000) INSERT INTO prueba_compactacion SELECT i, randomblob(2000) FROM n;");
            Ejecutar(conexion, "PRAGMA wal_checkpoint(TRUNCATE);");
        }

        var tamanoLleno = new FileInfo(ruta).Length;
        long paginasLibres;
        using (var conexion = fabrica.Abrir())
        {
            Ejecutar(conexion, "DELETE FROM prueba_compactacion;");
            paginasLibres = (long)Escalar(conexion, "PRAGMA freelist_count;")!;
            Assert.True(paginasLibres > 0, "El borrado no generó páginas libres.");

            Ejecutar(conexion, "PRAGMA incremental_vacuum;");
            Ejecutar(conexion, "PRAGMA wal_checkpoint(TRUNCATE);");

            Assert.Equal(0L, Escalar(conexion, "PRAGMA freelist_count;"));
            Assert.Equal("ok", Escalar(conexion, "PRAGMA integrity_check;"));
        }

        var tamanoCompactado = new FileInfo(ruta).Length;
        _salida.WriteLine($"Compactación: {paginasLibres} páginas libres; {tamanoLleno:N0} → {tamanoCompactado:N0} bytes.");
        Assert.True(tamanoCompactado < tamanoLleno, $"El archivo no se redujo ({tamanoLleno} → {tamanoCompactado}).");
        Assert.False(VerificacionArranque.CabeceraEsTextoPlano(ruta));
        Assert.Equal(EstadoArranque.Operativo, Fabrica(ruta, clave).VerificarArranque().Estado);
    }

    // ---------- CA-6 · ADR-039 ----------

    [Fact]
    [Trait("Criterio", "SCRUM-80/CA-6")]
    public void BaseCifradaConClaveCruda_AbreYRechazaOtraClave()
    {
        var claveCruda = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";
        var rutaCruda = CrearCopiaCifrada("clave-cruda.db", claveCruda);

        Assert.Equal(EstadoArranque.Operativo, Fabrica(rutaCruda, claveCruda).VerificarArranque().Estado);
        Assert.False(VerificacionArranque.CabeceraEsTextoPlano(rutaCruda));
        Assert.Throws<ErrorConexion>(Fabrica(rutaCruda, "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'").AbrirSinVerificar);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-80/CA-6")]
    [Trait("Categoria", "Medicion")]
    public void CostoDeApertura_ClaveDerivadaFrenteAClaveCruda()
    {
        const int Aperturas = 100;
        var claveDerivada = ClaveAleatoria();
        var claveCruda = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";
        var rutaDerivada = CrearCopiaCifrada("costo-derivada.db", claveDerivada);
        var rutaCruda = CrearCopiaCifrada("costo-cruda.db", claveCruda);

        var derivada = MedirAperturas(Fabrica(rutaDerivada, claveDerivada), Aperturas);
        var cruda = MedirAperturas(Fabrica(rutaCruda, claveCruda), Aperturas);
        var plana = MedirAperturas(new FabricaConexiones(new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true }, () => null), Aperturas);

        _salida.WriteLine($"ADR-039 · {Aperturas} aperturas por modalidad (Pooling=False, pragmas y funciones incluidos):");
        _salida.WriteLine($"  Clave derivada (PBKDF2, legacy=4): media {derivada.Media:F2} ms · mediana {derivada.Mediana:F2} ms · p95 {derivada.P95:F2} ms · total {derivada.Total:F0} ms");
        _salida.WriteLine($"  Clave cruda de 256 bits (x'…'):    media {cruda.Media:F2} ms · mediana {cruda.Mediana:F2} ms · p95 {cruda.P95:F2} ms · total {cruda.Total:F0} ms");
        _salida.WriteLine($"  Referencia sin cifrar (solo pruebas): media {plana.Media:F2} ms · mediana {plana.Mediana:F2} ms · p95 {plana.P95:F2} ms · total {plana.Total:F0} ms");
        Assert.True(cruda.Media < derivada.Media, "Se esperaba que la clave cruda evitara la derivación de la clave.");
    }

    // ---------- Apoyo ----------

    private sealed record Medicion(double Media, double Mediana, double P95, double Total);

    private static Medicion MedirAperturas(FabricaConexiones fabrica, int veces)
    {
        using (fabrica.AbrirSinVerificar())
        {
            // Calentamiento: carga de la biblioteca nativa y del archivo.
        }

        var tiempos = new double[veces];
        for (var i = 0; i < veces; i++)
        {
            var reloj = Stopwatch.StartNew();
            using (fabrica.AbrirSinVerificar())
            {
            }

            tiempos[i] = reloj.Elapsed.TotalMilliseconds;
        }

        var ordenados = tiempos.Order().ToArray();
        return new Medicion(tiempos.Average(), ordenados[veces / 2], ordenados[(int)Math.Ceiling(veces * 0.95) - 1], tiempos.Sum());
    }

    private static FabricaConexiones Fabrica(string ruta, string clave) =>
        new(new OpcionesConexion { RutaBase = ruta, ClaveBase = clave, Proteccion = ProteccionClave.Ninguna }, () => null);

    private static string ClaveAleatoria() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    /// <summary>Sesión de instalación con que se carga la semilla (05_semilla.sql).</summary>
    private static readonly Guid SesionInstalacion = Guid.Parse("01920000-0000-7000-8000-000000000001");

    /// <summary>
    /// Reconstruye <c>caja-inicial.db</c> directamente cifrada (CA-4): crea la base vacía con la clave,
    /// fija <c>application_id</c> y <c>user_version</c>, ejecuta <c>schema_completo.sql</c> y luego
    /// <c>05_semilla.sql</c> con la sesión de instalación y, después del esquema,
    /// <c>PRAGMA auto_vacuum = INCREMENTAL; VACUUM;</c> (orden del LEEME del modelo físico). No hay
    /// copia intermedia sin cifrar.
    /// Hallazgos (25/11/2026, SQLite3MC 2.7.1): la API de respaldo rechaza copiar una base sin cifrar
    /// a una cifrada (SQLCipher v4 reserva bytes en cada página), y fijar <c>auto_vacuum</c> antes de
    /// crear las tablas deja la base cifrada malformada (SQLite Error 11).
    /// </summary>
    private string CrearCopiaCifrada(string nombre, string clave, int? versionEsquema = null)
    {
        var destino = Path.Combine(CarpetaTemporal, nombre);
        Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
        var cadena = new SqliteConnectionStringBuilder(FabricaConexiones.CadenaConexion(destino, clave)) { Mode = SqliteOpenMode.ReadWriteCreate }.ToString();
        using var conexion = new SqliteConnection(cadena);
        conexion.Open();
        FuncionesSql.Registrar(conexion, () => SesionInstalacion);
        Ejecutar(conexion, "PRAGMA application_id = 1129463873; PRAGMA foreign_keys = ON;");
        Ejecutar(conexion, $"PRAGMA user_version = {(versionEsquema ?? FabricaConexiones.VersionEsquemaActual).ToString(CultureInfo.InvariantCulture)};");
        using (var transaccion = conexion.BeginTransaction(deferred: false))
        using (var comando = conexion.CreateCommand())
        {
            comando.Transaction = transaccion;
            comando.CommandText = File.ReadAllText(RutasRepositorio.Ruta("database", "sqlite", "schema_completo.sql"));
            comando.ExecuteNonQuery();
            transaccion.Commit();
        }

        Ejecutar(conexion, File.ReadAllText(RutasRepositorio.Ruta("database", "sqlite", "05_semilla.sql")));
        Ejecutar(conexion, "PRAGMA auto_vacuum = INCREMENTAL;");
        Ejecutar(conexion, "VACUUM;");
        Ejecutar(conexion, "PRAGMA journal_mode = WAL;");
        return destino;
    }

    private static object? Escalar(SqliteConnection conexion, string sql)
    {
        using var comando = conexion.CreateCommand();
        comando.CommandText = sql;
        return comando.ExecuteScalar();
    }

    private static void Ejecutar(SqliteConnection conexion, string sql)
    {
        using var comando = conexion.CreateCommand();
        comando.CommandText = sql;
        comando.ExecuteNonQuery();
    }

    [GeneratedRegex(@"new\s+SqliteConnection\s*\(|SqliteConnection\s+\w+\s*=\s*new\s*\(")]
    private static partial Regex CreaConexion();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Espacios();
}
