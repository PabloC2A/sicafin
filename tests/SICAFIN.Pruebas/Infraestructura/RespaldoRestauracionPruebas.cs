using System.Globalization;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.Comun;

using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Operacion;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Infraestructura;

/// <summary>
/// Pruebas reales con SQLite3 Multiple Ciphers de respaldo cifrado, restauración, custodia en dos
/// custodios, rotación de clave con WAL y actualización física del esquema
///
/// </summary>
[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-87")]
public sealed class RespaldoRestauracionPruebas : BaseDePrueba
{
    private static readonly Guid SesionInstalacion = Guid.Parse("01920000-0000-7000-8000-000000000001");

    [Fact]
    public async Task GenerarCopia_CuandoNoPuedeCrearDirectorio_DevuelveErrorTecnico()
    {
        var clave = ClaveAleatoria();
        var fabrica = Fabrica(CrearCopiaCifrada("origen-directorio.db", clave), clave);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var archivo = Path.Combine(CarpetaTemporal, "archivo-existente");
        await File.WriteAllTextAsync(archivo, "ocupado", TestContext.Current.CancellationToken);

        var resultado = await new RespaldoBase(fabrica, TimeProvider.System).GenerarCopia(Path.Combine(archivo, "respaldo.db"), TestContext.Current.CancellationToken);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-OPE-RESPALDO-IO", resultado.Error.Codigo);
        Assert.False(File.Exists(Path.Combine(archivo, "respaldo.db")));
    }
    [Fact]
    [Trait("Criterio", "SCRUM-87/CA-1")]
    public async Task RespaldoYRestauracionEnOtraPc_ConservaDatosIntegridadYBitacora()
    {
        var clave = ClaveAleatoria();
        var rutaOrigen = CrearCopiaCifrada("origen.db", clave);
        var fabricaOrigen = Fabrica(rutaOrigen, clave);
        Assert.Equal(EstadoArranque.Operativo, fabricaOrigen.VerificarArranque().Estado);

        using (var conexion = fabricaOrigen.Abrir())
        {
            Ejecutar(conexion, "CREATE TABLE prueba_respaldo_wal (id INTEGER PRIMARY KEY, nota TEXT NOT NULL) STRICT;");
            Ejecutar(conexion, "INSERT INTO prueba_respaldo_wal (id, nota) VALUES (1, 'registrado en WAL antes del respaldo');");
        }

        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 4, 15, 0, 0, TimeSpan.Zero));
        var servicioOrigen = new RespaldoBase(fabricaOrigen, reloj);
        var rutaRespaldo = Path.Combine(CarpetaTemporal, "medio-externo", "respaldo.db");

        var resultadoCopia = await servicioOrigen.GenerarCopia(rutaRespaldo, TestContext.Current.CancellationToken);
        Assert.True(resultadoCopia.EsExito, resultadoCopia.EsFallo ? resultadoCopia.Error.Mensaje : string.Empty);
        Assert.True(resultadoCopia.Valor.CabeceraCifradaVerificada);
        Assert.Equal(64, resultadoCopia.Valor.HuellaSha256.Length);
        Assert.Equal(resultadoCopia.Valor.HuellaSha256, resultadoCopia.Valor.HuellaSha256.ToLowerInvariant());

        // Simula restauración en otra PC donde aún no existe caja.db.
        var rutaOtraPc = Path.Combine(CarpetaTemporal, "otra-pc", "caja.db");
        var fabricaOtraPc = Fabrica(rutaOtraPc, clave);
        var servicioOtraPc = new RespaldoBase(fabricaOtraPc, reloj);

        var resultadoRestauracion = await servicioOtraPc.Restaurar(
            rutaRespaldo,
            resultadoCopia.Valor.HuellaSha256,
            TestContext.Current.CancellationToken);

        Assert.True(resultadoRestauracion.EsExito, resultadoRestauracion.EsFallo ? resultadoRestauracion.Error.Mensaje : string.Empty);
        Assert.Equal(EstadoArranque.Operativo, fabricaOtraPc.Arranque?.Estado);
        Assert.False(VerificacionArranque.CabeceraEsTextoPlano(rutaOtraPc));

        using var conexionOtraPc = fabricaOtraPc.Abrir();
        Assert.Equal("ok", Escalar(conexionOtraPc, "PRAGMA integrity_check;"));
        Assert.Equal((long)FabricaConexiones.VersionEsquemaActual, Escalar(conexionOtraPc, "PRAGMA user_version;"));
        Assert.Equal(0L, Escalar(conexionOtraPc, "SELECT count(*) FROM v_aud_cadena_rota;"));
        Assert.Equal("registrado en WAL antes del respaldo", Escalar(conexionOtraPc, "SELECT nota FROM prueba_respaldo_wal WHERE id = 1;"));
        Assert.True((long)Escalar(conexionOtraPc, "SELECT count(*) FROM reg_norma;")! > 0);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-87/CA-5")]
    public async Task RespaldoCifrado_NoExponeClaveRechazaOtraClaveYSoportaDosCustodios()
    {
        var clave = ClaveAleatoria();
        var rutaOrigen = CrearCopiaCifrada("ca5-origen.db", clave);
        var fabricaOrigen = Fabrica(rutaOrigen, clave);
        Assert.Equal(EstadoArranque.Operativo, fabricaOrigen.VerificarArranque().Estado);

        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 4, 15, 0, 0, TimeSpan.Zero));
        var respaldo = new RespaldoBase(fabricaOrigen, reloj);
        var rutaCopia = Path.Combine(CarpetaTemporal, "ca5-copia.db");

        var resultadoCopia = await respaldo.GenerarCopia(rutaCopia, TestContext.Current.CancellationToken);
        Assert.True(resultadoCopia.EsExito);

        // El archivo de respaldo no tiene cabecera en texto plano ni contiene la clave.
        Assert.False(VerificacionArranque.CabeceraEsTextoPlano(rutaCopia));
        var contenidoCrudo = File.ReadAllBytes(rutaCopia);
        var bytesClave = Encoding.UTF8.GetBytes(clave);
        Assert.Equal(-1, contenidoCrudo.AsSpan().IndexOf(bytesClave));

        // Con otra clave distinta debe fallar con ErrorConexion (SQLite Error 26).
        var otraClave = ClaveAleatoria();
        var errorOtraClave = Assert.Throws<ErrorConexion>(() => FabricaConexiones.IntentarAbrirConClave(rutaCopia, otraClave));
        Assert.Contains("SQLite Error 26", errorOtraClave.Message, StringComparison.Ordinal);

        var verificacionOtraFabrica = await new RespaldoBase(Fabrica(rutaCopia, otraClave), reloj)
            .VerificarCopia(rutaCopia, resultadoCopia.Valor.HuellaSha256, TestContext.Current.CancellationToken);
        Assert.True(verificacionOtraFabrica.EsFallo);

        // Copia sin cifrar debe ser rechazada.
        var verificacionPlana = await respaldo.VerificarCopia(
            RutaBase,
            Huella(RutaBase).ToLowerInvariant(),
            TestContext.Current.CancellationToken);
        Assert.True(verificacionPlana.EsFallo);
        Assert.Equal("E-OPE-RESPALDO-TEXTO-PLANO", verificacionPlana.Error.Codigo);

        // Custodia dual XOR con prefijo versionado SICAFIN-K1: y validación SHA-256.
        var (custodio1, custodio2) = RespaldoBase.PartirClaveEnDosCustodios(clave);
        Assert.StartsWith(RespaldoBase.PrefijoCustodia, custodio1, StringComparison.Ordinal);
        Assert.StartsWith(RespaldoBase.PrefijoCustodia, custodio2, StringComparison.Ordinal);
        Assert.NotEqual(clave, custodio1);
        Assert.NotEqual(clave, custodio2);

        var claveReconstruida = RespaldoBase.ReconstruirClaveDesdeCustodios(custodio1, custodio2);
        Assert.Equal(clave, claveReconstruida);
        Assert.Equal(clave, RespaldoBase.ReconstruirClaveDesdeCustodios(custodio2, custodio1));

        var fabricaReconstruida = Fabrica(rutaCopia, claveReconstruida);
        Assert.Equal(EstadoArranque.Operativo, fabricaReconstruida.VerificarArranque().Estado);

        // Rechaza fragmentos duplicados, alterados o sin prefijo.
        Assert.Throws<CryptographicException>(() => RespaldoBase.ReconstruirClaveDesdeCustodios(custodio1, custodio1));
        Assert.Throws<FormatException>(() => RespaldoBase.ReconstruirClaveDesdeCustodios("SIN-PREFIJO", custodio2));

        var fragmentoAlterado = Convert.FromBase64String(custodio2[RespaldoBase.PrefijoCustodia.Length..]);
        fragmentoAlterado[^1] ^= 1;
        var custodioAlterado = RespaldoBase.PrefijoCustodia + Convert.ToBase64String(fragmentoAlterado);
        Assert.Throws<CryptographicException>(() => RespaldoBase.ReconstruirClaveDesdeCustodios(custodio1, custodioAlterado));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-87/CA-6")]
    public async Task PoliticaRetencionNormativa_ConservaPlazos10Y15AniosYBloqueaBorrado()
    {
        var clave = ClaveAleatoria();
        var rutaOrigen = CrearCopiaCifrada("ca6-origen.db", clave);
        var fabricaOrigen = Fabrica(rutaOrigen, clave, () => SesionInstalacion);
        Assert.Equal(EstadoArranque.Operativo, fabricaOrigen.VerificarArranque().Estado);

        var archivoId = Guid.CreateVersion7().ToString("D", CultureInfo.InvariantCulture);
        var huellaEvidencia = Convert.ToHexStringLower(SHA256.HashData("evidencia-respaldo"u8));
        using (var conexionOrigen = fabricaOrigen.Abrir())
        {
            Ejecutar(
                conexionOrigen,
                $"""
                INSERT INTO cmp_archivo_digital (
                    archivo_id, nombre, tipo_documental, clasificacion, huella, tamano_bytes,
                    registrado_en, registrado_por, politica_retencion_id, conservar_hasta
                ) VALUES (
                    '{archivoId}', 'respaldo-cierre-2026.db', 'EVIDENCIA', 'CONFIDENCIAL', '{huellaEvidencia}', 4096,
                    '2026-12-04T16:00:00.000Z', '4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1', 'fb769658-1589-5c5f-bd83-02cc332c02f8', '2041-12-04'
                );
                """);
        }

        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 4, 15, 0, 0, TimeSpan.Zero));
        var respaldo = new RespaldoBase(fabricaOrigen, reloj);
        var rutaCopia = Path.Combine(CarpetaTemporal, "ca6-copia.db");
        var copia = await respaldo.GenerarCopia(rutaCopia, TestContext.Current.CancellationToken);
        Assert.True(copia.EsExito);

        var rutaRestaurada = Path.Combine(CarpetaTemporal, "ca6-restaurada", "caja.db");
        var fabricaRestaurada = Fabrica(rutaRestaurada, clave, () => SesionInstalacion);
        var restauracion = await new RespaldoBase(fabricaRestaurada, reloj)
            .Restaurar(rutaCopia, copia.Valor.HuellaSha256, TestContext.Current.CancellationToken);
        Assert.True(restauracion.EsExito);

        using var conexion = fabricaRestaurada.Abrir();
        Assert.Equal(10L, Escalar(conexion, "SELECT anios FROM aud_politica_retencion WHERE tipo_registro = 'CONTABLE' AND soporte = 'FISICO';"));
        Assert.Equal(15L, Escalar(conexion, "SELECT anios FROM aud_politica_retencion WHERE tipo_registro = 'CONTABLE' AND soporte = 'DIGITAL';"));
        Assert.Equal(10L, Escalar(conexion, "SELECT anios FROM aud_politica_retencion WHERE tipo_registro = 'PLA' AND soporte = 'FISICO';"));
        Assert.Equal(15L, Escalar(conexion, "SELECT anios FROM aud_politica_retencion WHERE tipo_registro = 'PLA' AND soporte = 'DIGITAL';"));
        Assert.Equal(15L, Escalar(conexion, "SELECT anios FROM aud_politica_retencion WHERE tipo_registro = 'BITACORA' AND soporte = 'DIGITAL';"));
        Assert.Equal("2041-12-04", Escalar(conexion, $"SELECT conservar_hasta FROM cmp_archivo_digital WHERE archivo_id = '{archivoId}';"));
        Assert.Equal(0L, Escalar(conexion, "SELECT count(*) FROM v_aud_cadena_rota;"));

        // Los disparadores impiden eliminar políticas de retención o archivos digitales archivados.
        var errPolitica = Assert.Throws<SqliteException>(() => Ejecutar(conexion, "DELETE FROM aud_politica_retencion;"));
        Assert.Contains("E-DAT-001", errPolitica.Message, StringComparison.Ordinal);

        var errArchivo = Assert.Throws<SqliteException>(() => Ejecutar(conexion, $"DELETE FROM cmp_archivo_digital WHERE archivo_id = '{archivoId}';"));
        Assert.Contains("E-DAT-001", errArchivo.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Historia", "SCRUM-87")]
    [Trait("Criterio", "SCRUM-87/CA-7")]
    public async Task VerificarCopia_RechazaRespaldoConLlaveForaneaRotaYHuellaCorrecta()
    {
        var clave = ClaveAleatoria();
        var rutaBase = CrearCopiaCifrada("fk-rota-base.db", clave);
        var fabrica = Fabrica(rutaBase, clave);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var servicio = new RespaldoBase(fabrica, TimeProvider.System);
        var rutaRespaldo = Path.Combine(CarpetaTemporal, "fk-rota-respaldo.db");
        var copia = await servicio.GenerarCopia(rutaRespaldo, TestContext.Current.CancellationToken);
        Assert.True(copia.EsExito, copia.EsFallo ? copia.Error.Mensaje : string.Empty);

        var fabricaRespaldo = Fabrica(rutaRespaldo, clave);
        Assert.Equal(EstadoArranque.Operativo, fabricaRespaldo.VerificarArranque().Estado);
        using (var conexion = fabricaRespaldo.Abrir())
        {
            Ejecutar(conexion, """
                PRAGMA foreign_keys = OFF;
                CREATE TABLE prueba_padre_fk (id INTEGER PRIMARY KEY) STRICT;
                CREATE TABLE prueba_hija_fk (
                    id INTEGER PRIMARY KEY,
                    padre_id INTEGER NOT NULL REFERENCES prueba_padre_fk (id)
                ) STRICT;
                INSERT INTO prueba_padre_fk (id) VALUES (1);
                INSERT INTO prueba_hija_fk (id, padre_id) VALUES (1, 1);
                DELETE FROM prueba_padre_fk WHERE id = 1;
                """);
            Assert.Equal("delete", Escalar(conexion, "PRAGMA journal_mode = DELETE;"));
        }

        Assert.False(File.Exists(rutaRespaldo + "-wal"));
        Assert.False(File.Exists(rutaRespaldo + "-journal"));

        var verificacion = await new RespaldoBase(Fabrica(rutaRespaldo, clave), TimeProvider.System)
            .VerificarCopia(rutaRespaldo, Huella(rutaRespaldo), TestContext.Current.CancellationToken);

        Assert.True(verificacion.EsFallo);
        Assert.Equal("E-OPE-RESPALDO-INTEGRIDAD", verificacion.Error.Codigo);
    }
    [Fact]
    [Trait("Historia", "SCRUM-87")]
    [Trait("Criterio", "SCRUM-87/CA-7")]
    public async Task HayRespaldoVigente_RechazaContenidoAlteradoAunqueConserveCabecera()
    {
        var clave = ClaveAleatoria();
        var rutaBase = CrearCopiaCifrada("vigencia-base.db", clave);
        var fabrica = Fabrica(rutaBase, clave);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 4, 16, 0, 0, TimeSpan.Zero));
        var servicio = new RespaldoBase(fabrica, reloj);
        var rutaRespaldo = Path.Combine(CarpetaTemporal, "vigencia-respaldo.db");
        var copia = await servicio.GenerarCopia(rutaRespaldo, TestContext.Current.CancellationToken);
        Assert.True(copia.EsExito);
        Assert.True(await servicio.HayRespaldoVigente(TestContext.Current.CancellationToken));
        await using (var flujo = new FileStream(rutaRespaldo, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            flujo.Position = flujo.Length - 1;
            var original = flujo.ReadByte();
            flujo.Position = flujo.Length - 1;
            flujo.WriteByte((byte)(original ^ 0x01));
        }
        Assert.False(await servicio.HayRespaldoVigente(TestContext.Current.CancellationToken));
    }
    [Fact]
    [Trait("Criterio", "SCRUM-87/CA-7")]
    public async Task FlujoRespaldoBase_ValidaHuellaVentanaRpoYCheckpointWalAlRestaurar()
    {
        var clave = ClaveAleatoria();
        var rutaBase = CrearCopiaCifrada("ca7-base.db", clave);
        var fabrica = Fabrica(rutaBase, clave);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        using (var conexion = fabrica.Abrir())
        {
            Ejecutar(conexion, "CREATE TABLE marca_estado (valor INTEGER NOT NULL) STRICT;");
            Ejecutar(conexion, "INSERT INTO marca_estado (valor) VALUES (100);");
        }

        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 4, 16, 0, 0, TimeSpan.Zero));
        var servicio = new RespaldoBase(fabrica, reloj);
        Assert.False(await servicio.HayRespaldoVigente(TestContext.Current.CancellationToken));

        var rutaRespaldo = Path.Combine(CarpetaTemporal, "ca7-respaldo.db");
        var copia = await servicio.GenerarCopia(rutaRespaldo, TestContext.Current.CancellationToken);
        Assert.True(copia.EsExito);
        Assert.True(await servicio.HayRespaldoVigente(TestContext.Current.CancellationToken));

        reloj.Advance(TimeSpan.FromMinutes(29));
        Assert.True(await servicio.HayRespaldoVigente(TestContext.Current.CancellationToken));

        reloj.Advance(TimeSpan.FromMinutes(2));
        Assert.False(await servicio.HayRespaldoVigente(TestContext.Current.CancellationToken));

        // Modifica la base activa en WAL después del respaldo.
        using (var conexion = fabrica.Abrir())
        {
            Ejecutar(conexion, "UPDATE marca_estado SET valor = 999;");
        }

        // Huella errónea no restaura ni pisa el estado actual.
        var baseAntesDelRechazo = File.ReadAllBytes(rutaBase);
        var falloHuella = await servicio.Restaurar(rutaRespaldo, new string('0', 64), TestContext.Current.CancellationToken);
        Assert.True(falloHuella.EsFallo);
        Assert.Equal("E-OPE-RESPALDO-HUELLA", falloHuella.Error.Codigo);
        Assert.Equal(baseAntesDelRechazo, File.ReadAllBytes(rutaBase));
        using (var conexion = fabrica.Abrir())
        {
            Assert.Equal(999L, Escalar(conexion, "SELECT valor FROM marca_estado;"));
        }

        // Restauración válida revierte al estado respaldado (100) ejecutando wal_checkpoint(TRUNCATE).
        var restaurado = await servicio.Restaurar(rutaRespaldo, copia.Valor.HuellaSha256, TestContext.Current.CancellationToken);
        Assert.True(restaurado.EsExito, restaurado.EsFallo ? restaurado.Error.Mensaje : string.Empty);

        using (var conexion = fabrica.Abrir())
        {
            Assert.Equal(100L, Escalar(conexion, "SELECT valor FROM marca_estado;"));
            Assert.Equal("ok", Escalar(conexion, "PRAGMA integrity_check;"));
        }
    }

    [Fact]
    [Trait("Historia", "SCRUM-140")]
    [Trait("Criterio", "SCRUM-140/CA-1")]
    public async Task ActualizadorBase_SinCambiosPermiteConexionActiva()
    {
        var clave = ClaveAleatoria();
        var ruta = CrearCopiaCifrada("migracion-sin-cambios.db", clave);
        var fabrica = Fabrica(ruta, clave);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        using var conexion = fabrica.Abrir();
        var actualizador = new ActualizadorBase(fabrica);

        var resultado = await actualizador.AplicarMigraciones(FabricaConexiones.VersionEsquemaActual, TestContext.Current.CancellationToken);

        Assert.True(resultado.EsExito, resultado.EsFallo ? resultado.Error.Mensaje : string.Empty);
        Assert.Equal(1L, Escalar(conexion, "SELECT 1;"));
    }

    [Fact]
    [Trait("Historia", "SCRUM-140")]
    [Trait("Criterio", "SCRUM-140/CA-2")]
    public async Task ActualizadorBase_RespaldoCaducadoNoAlteraBaseNiVersion()
    {
        var clave = ClaveAleatoria();
        var versionInicial = FabricaConexiones.VersionEsquemaActual - 1;
        var ruta = CrearCopiaCifrada("migracion-respaldo-caducado.db", clave, versionInicial);
        var fabrica = Fabrica(ruta, clave);
        Assert.Equal(EstadoArranque.Restringido, fabrica.VerificarArranque().Estado);
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 12, 4, 15, 0, 0, TimeSpan.Zero));
        var respaldo = new RespaldoBase(fabrica, reloj);
        var copia = await respaldo.GenerarCopia(Path.Combine(CarpetaTemporal, "migracion-caducada-copia.db"), TestContext.Current.CancellationToken);
        Assert.True(copia.EsExito, copia.EsFallo ? copia.Error.Mensaje : string.Empty);
        reloj.Advance(TimeSpan.FromMinutes(31));
        var actualizador = ActualizadorBase.ConMigraciones(fabrica, new Dictionary<int, string>
        {
            [FabricaConexiones.VersionEsquemaActual] = "CREATE TABLE migracion_caducada (id INTEGER) STRICT;",
        }, respaldo);
        var bytesAntes = await File.ReadAllBytesAsync(ruta, TestContext.Current.CancellationToken);

        var resultado = await actualizador.AplicarMigraciones(FabricaConexiones.VersionEsquemaActual, TestContext.Current.CancellationToken);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-OPE-MIGRACION-RESPALDO", resultado.Error.Codigo);
        Assert.Equal(versionInicial, await actualizador.ObtenerVersionActual(TestContext.Current.CancellationToken));
        Assert.Equal(bytesAntes, await File.ReadAllBytesAsync(ruta, TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Historia", "SCRUM-140")]
    [Trait("Criterio", "SCRUM-140/CA-2")]
    public async Task ActualizadorBase_MantieneExclusionMientrasEsperaVerificacionDeRespaldo()
    {
        var clave = ClaveAleatoria();
        var versionInicial = FabricaConexiones.VersionEsquemaActual - 1;
        var ruta = CrearCopiaCifrada("migracion-verificacion-espera.db", clave, versionInicial);
        var fabrica = Fabrica(ruta, clave);
        Assert.Equal(EstadoArranque.Restringido, fabrica.VerificarArranque().Estado);
        var respaldo = new RespaldoDemorado();
        var actualizador = ActualizadorBase.ConMigraciones(fabrica, new Dictionary<int, string>
        {
            [FabricaConexiones.VersionEsquemaActual] = "CREATE TABLE migracion_espera (id INTEGER) STRICT;",
        }, respaldo);
        var bytesAntes = await File.ReadAllBytesAsync(ruta, TestContext.Current.CancellationToken);
        var migracion = actualizador.AplicarMigraciones(FabricaConexiones.VersionEsquemaActual, TestContext.Current.CancellationToken);
        try
        {
            await respaldo.Inicio.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.Throws<ErrorConexion>(() => Fabrica(ruta, clave).AbrirAdministracionTecnica());
        }
        finally
        {
            respaldo.Resultado.TrySetResult(false);
        }

        var resultado = await migracion;
        Assert.True(resultado.EsFallo);
        Assert.Equal("E-OPE-MIGRACION-RESPALDO", resultado.Error.Codigo);
        Assert.Equal(versionInicial, await actualizador.ObtenerVersionActual(TestContext.Current.CancellationToken));
        Assert.Equal(bytesAntes, await File.ReadAllBytesAsync(ruta, TestContext.Current.CancellationToken));
    }

    private sealed class RespaldoDemorado : IRespaldoBase
    {
        public TaskCompletionSource<bool> Inicio { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<bool> Resultado { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<bool> HayRespaldoVigente(CancellationToken ct = default)
        {
            Inicio.TrySetResult(true);
            return Resultado.Task.WaitAsync(ct);
        }

        public Task<Resultado<RespaldoVerificado>> GenerarCopia(string destino, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Resultado<bool>> VerificarCopia(string ruta, string huellaEsperada, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Resultado> Restaurar(string ruta, string huellaEsperada, CancellationToken ct = default) => throw new NotSupportedException();
    }

    [Fact]
    [Trait("Historia", "SCRUM-140")]
    [Trait("Criterio", "SCRUM-140/CA-2")]
    public async Task ActualizadorBase_SinRespaldoVigenteNoAlteraBaseNiVersion()
    {
        var clave = ClaveAleatoria();
        var versionInicial = FabricaConexiones.VersionEsquemaActual - 1;
        var ruta = CrearCopiaCifrada("migracion-sin-respaldo.db", clave, versionInicial);
        var fabrica = Fabrica(ruta, clave);
        Assert.Equal(EstadoArranque.Restringido, fabrica.VerificarArranque().Estado);
        var actualizador = ActualizadorBase.ConMigraciones(fabrica, new Dictionary<int, string>
        {
            [FabricaConexiones.VersionEsquemaActual] = "CREATE TABLE migracion_no_autorizada (id INTEGER) STRICT;",
        });
        var bytesAntes = await File.ReadAllBytesAsync(ruta, TestContext.Current.CancellationToken);

        var resultado = await actualizador.AplicarMigraciones(FabricaConexiones.VersionEsquemaActual, TestContext.Current.CancellationToken);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-OPE-MIGRACION-RESPALDO", resultado.Error.Codigo);
        Assert.Equal(versionInicial, await actualizador.ObtenerVersionActual(TestContext.Current.CancellationToken));
        Assert.Equal(bytesAntes, await File.ReadAllBytesAsync(ruta, TestContext.Current.CancellationToken));
    }
    [Fact]
    [Trait("Historia", "SCRUM-140")]
    [Trait("Criterio", "SCRUM-140/CA-2")]
    public void RecuperarRotacionPendiente_SinIntencionRetornaOpcionesSinEscribir()
    {
        var clave = ClaveAleatoria();
        var rutaBase = CrearCopiaCifrada("recuperar-sin-intencion.db", clave);
        var opciones = new OpcionesConexion
        {
            RutaBase = rutaBase,
            ClaveBase = clave,
            Proteccion = ProteccionClave.Ninguna,
        };
        var rutaConfiguracion = Path.Combine(CarpetaTemporal, "appsettings-ausente.json");
        var rutaIntencion = Path.GetFullPath(rutaBase) + ".sicafin.rotacion-pendiente.dpapi";
        var rutaLease = Path.GetFullPath(rutaBase) + ".sicafin.lease";
        Assert.False(File.Exists(rutaIntencion));
        Assert.False(File.Exists(rutaLease));

        var resultado = FabricaConexiones.RecuperarRotacionPendiente(opciones, rutaConfiguracion);

        Assert.Same(opciones, resultado);
        Assert.False(File.Exists(rutaIntencion));
        Assert.False(File.Exists(rutaLease));
        Assert.False(File.Exists(rutaConfiguracion));
    }

    [Fact]
    [Trait("Historia", "SCRUM-140")]
    [Trait("Criterio", "SCRUM-140/CA-2")]
    [SupportedOSPlatform("windows")]
    public async Task RotarClave_DpapiDirectaRechazaSinModificarBaseNiPublicarIntencion()
    {
        var fixture = await CrearFixtureRotacionDurable("dpapi-directa-rechazada");
        var bytesAntes = await File.ReadAllBytesAsync(fixture.RutaBase, TestContext.Current.CancellationToken);
        var marcador = Path.GetFullPath(fixture.RutaBase) + ".sicafin.rotacion-pendiente.dpapi";
        var fabrica = new FabricaConexiones(fixture.Opciones, () => null);

        Assert.Throws<ErrorConexion>(() => fabrica.RotarClave(ClaveAleatoria(), "respaldo-no-usado.db"));

        Assert.Equal(bytesAntes, await File.ReadAllBytesAsync(fixture.RutaBase, TestContext.Current.CancellationToken));
        Assert.False(File.Exists(marcador));
    }

    [Fact]
    [Trait("Historia", "SCRUM-140")]
    [Trait("Criterio", "SCRUM-140/CA-2")]
    public async Task RotarClave_LaboratorioSinJsonNoPublicaMarcadorYPermiteArranqueSinRutaJson()
    {
        var claveAnterior = ClaveAleatoria();
        var claveNueva = ClaveAleatoria();
        var rutaBase = CrearCopiaCifrada("rotacion-directa-sin-marcador.db", claveAnterior);
        var fabrica = Fabrica(rutaBase, claveAnterior);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var rutaRespaldo = Path.Combine(CarpetaTemporal, "rotacion-directa-sin-marcador-respaldo.db");
        var copia = await new RespaldoBase(fabrica, TimeProvider.System)
            .GenerarCopia(rutaRespaldo, TestContext.Current.CancellationToken);
        Assert.True(copia.EsExito, copia.EsFallo ? copia.Error.Mensaje : string.Empty);

        var nuevas = fabrica.RotarClave(claveNueva, rutaRespaldo);
        var marcador = Path.GetFullPath(rutaBase) + ".sicafin.rotacion-pendiente.dpapi";
        Assert.False(File.Exists(marcador));

        var recuperadas = FabricaConexiones.RecuperarRotacionPendiente(nuevas, rutaConfiguracionJson: null);
        Assert.Same(nuevas, recuperadas);
        Assert.Equal(EstadoArranque.Operativo, new FabricaConexiones(recuperadas, () => null).VerificarArranque().Estado);
    }

    [Fact]
    [Trait("Historia", "SCRUM-140")]
    [Trait("Criterio", "SCRUM-140/CA-2")]
    public async Task RotarClave_LaboratorioConInyeccionDurableRechazaAntesDeMutarYSinMarcador()
    {
        var claveAnterior = ClaveAleatoria();
        var rutaBase = CrearCopiaCifrada("rotacion-directa-rechaza-durable.db", claveAnterior);
        var fabrica = Fabrica(rutaBase, claveAnterior);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var rutaRespaldo = Path.Combine(CarpetaTemporal, "rotacion-directa-rechaza-durable-respaldo.db");
        var copia = await new RespaldoBase(fabrica, TimeProvider.System)
            .GenerarCopia(rutaRespaldo, TestContext.Current.CancellationToken);
        Assert.True(copia.EsExito, copia.EsFallo ? copia.Error.Mensaje : string.Empty);

        var bytesAntes = await File.ReadAllBytesAsync(rutaBase, TestContext.Current.CancellationToken);
        var fabricaConInyeccion = new FabricaConexiones(
            new OpcionesConexion
            {
                RutaBase = rutaBase,
                ClaveBase = claveAnterior,
                Proteccion = ProteccionClave.Ninguna,
                InyectarFallaRotacionDurable = static _ => { },
            },
            static () => null);

        Assert.Throws<ErrorConexion>(() => fabricaConInyeccion.RotarClave(ClaveAleatoria(), rutaRespaldo));

        var marcador = Path.GetFullPath(rutaBase) + ".sicafin.rotacion-pendiente.dpapi";
        Assert.False(File.Exists(marcador));
        Assert.Equal(bytesAntes, await File.ReadAllBytesAsync(rutaBase, TestContext.Current.CancellationToken));
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
    }

    [Fact]
    [Trait("Historia", "SCRUM-140")]
    [Trait("Criterio", "SCRUM-140/CA-2")]
    [SupportedOSPlatform("windows")]
    public async Task RotarClave_ConMarcadorPendienteRechazaAntesDeMutarYConservaMarcador()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Requiere Windows.");


            return;
        }

        var fixture = await CrearFixtureRotacionDurable("directa-con-marcador-pendiente");
        var fabricaInterrumpida = new FabricaConexiones(
            new OpcionesConexion
            {
                RutaBase = fixture.RutaBase,
                ClaveBase = fixture.Opciones.ClaveBase,
                Proteccion = ProteccionClave.Dpapi,
                InyectarFallaRotacionDurable = punto =>
                {
                    if (punto == PuntoRotacionDurable.IntencionPublicada)
                    {
                        throw new InvalidOperationException("Interrupción sintética después de publicar la intención.");
                    }
                },
            },
            static () => null);

        Assert.Throws<InvalidOperationException>(() => fabricaInterrumpida.RotarClaveYPersistirConfiguracion(
            fixture.ClaveNueva,
            fixture.RutaRespaldo,
            fixture.RutaConfiguracion));

        var marcador = Path.GetFullPath(fixture.RutaBase) + ".sicafin.rotacion-pendiente.dpapi";
        var bytesMarcadorAntes = await File.ReadAllBytesAsync(marcador, TestContext.Current.CancellationToken);
        var bytesBaseAntes = await File.ReadAllBytesAsync(fixture.RutaBase, TestContext.Current.CancellationToken);

        var fabricaDirecta = Fabrica(fixture.RutaBase, fixture.ClaveAnterior);
        Assert.Throws<ErrorConexion>(() => fabricaDirecta.RotarClave(ClaveAleatoria(), fixture.RutaRespaldo));

        Assert.Equal(bytesMarcadorAntes, await File.ReadAllBytesAsync(marcador, TestContext.Current.CancellationToken));
        Assert.Equal(bytesBaseAntes, await File.ReadAllBytesAsync(fixture.RutaBase, TestContext.Current.CancellationToken));
    }
    [Fact]
    [Trait("Historia", "SCRUM-140")]
    [Trait("Criterio", "SCRUM-140/CA-2")]
    [SupportedOSPlatform("windows")]
    public async Task RotarClaveYPersistirConfiguracion_JsonAjenoCambiadoConservaSnapshotYMarcador()
    {
        var fixture = await CrearFixtureRotacionDurable("json-externo-cambiado");
        var opciones = new OpcionesConexion
        {
            RutaBase = fixture.Opciones.RutaBase,
            ClaveBase = fixture.Opciones.ClaveBase,
            Proteccion = fixture.Opciones.Proteccion,
            InyectarFallaRotacionDurable = punto =>
            {
                if (punto == PuntoRotacionDurable.BaseRekeyeada)
                {
                    var json = JsonNode.Parse(File.ReadAllText(fixture.RutaConfiguracion))!.AsObject();
                    json["ObservacionExterna"] = "cambio concurrente";
                    File.WriteAllText(fixture.RutaConfiguracion, json.ToJsonString());
                }
            },
        };
        var marcador = Path.GetFullPath(fixture.RutaBase) + ".sicafin.rotacion-pendiente.dpapi";
        var fabrica = new FabricaConexiones(opciones, () => null);

        Assert.Throws<ErrorConexion>(() => fabrica.RotarClaveYPersistirConfiguracion(
            fixture.ClaveNueva,
            fixture.RutaRespaldo,
            fixture.RutaConfiguracion));

        var jsonPersistido = JsonNode.Parse(File.ReadAllText(fixture.RutaConfiguracion))!.AsObject();
        Assert.Equal("cambio concurrente", jsonPersistido["ObservacionExterna"]!.GetValue<string>());
        Assert.True(File.Exists(marcador));
        FabricaConexiones.IntentarAbrirConClave(fixture.RutaBase, fixture.ClaveNueva);
    }
    [Fact]
    [Trait("Historia", "SCRUM-140")]
    [Trait("Criterio", "SCRUM-140/CA-2")]
    [SupportedOSPlatform("windows")]
    public async Task RecuperarRotacionPendiente_IntencionAntesDeRekeyConservaLaClaveAnterior()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Requiere Windows.");


            return;
        }

        var fixture = await CrearFixtureRotacionDurable("antes-rekey");
        var opcionesInterrumpidas = new OpcionesConexion
        {
            RutaBase = fixture.RutaBase,
            ClaveBase = fixture.Opciones.ClaveBase,
            Proteccion = ProteccionClave.Dpapi,
            InyectarFallaRotacionDurable = punto =>
            {
                if (punto == PuntoRotacionDurable.IntencionPublicada)
                {
                    throw new InvalidOperationException("Interrupción sintética después de publicar la intención.");
                }
            },
        };
        var fabrica = new FabricaConexiones(opcionesInterrumpidas, () => null);

        Assert.Throws<InvalidOperationException>(() => fabrica.RotarClaveYPersistirConfiguracion(
            fixture.ClaveNueva,
            fixture.RutaRespaldo,
            fixture.RutaConfiguracion));

        var rutaIntencion = Path.GetFullPath(fixture.RutaBase) + ".sicafin.rotacion-pendiente.dpapi";
        Assert.True(File.Exists(rutaIntencion));
        var recuperadas = FabricaConexiones.RecuperarRotacionPendiente(fixture.Opciones, fixture.RutaConfiguracion);

        Assert.Same(fixture.Opciones, recuperadas);
        Assert.False(File.Exists(rutaIntencion));
        Assert.Equal(EstadoArranque.Operativo, new FabricaConexiones(recuperadas, () => null).VerificarArranque().Estado);
    }

    [Fact]
    [Trait("Historia", "SCRUM-140")]
    [Trait("Criterio", "SCRUM-140/CA-2")]
    [SupportedOSPlatform("windows")]
    public async Task RecuperarRotacionPendiente_IntencionDespuesDeRekeyActualizaSoloLaClaveJson()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Requiere Windows.");


            return;
        }

        var fixture = await CrearFixtureRotacionDurable("despues-rekey");
        var opcionesInterrumpidas = new OpcionesConexion
        {
            RutaBase = fixture.RutaBase,
            ClaveBase = fixture.Opciones.ClaveBase,
            Proteccion = ProteccionClave.Dpapi,
            InyectarFallaRotacionDurable = punto =>
            {
                if (punto == PuntoRotacionDurable.BaseRekeyeada)
                {
                    throw new InvalidOperationException("Interrupción sintética después del rekey.");
                }
            },
        };
        var fabrica = new FabricaConexiones(opcionesInterrumpidas, () => null);

        Assert.Throws<InvalidOperationException>(() => fabrica.RotarClaveYPersistirConfiguracion(
            fixture.ClaveNueva,
            fixture.RutaRespaldo,
            fixture.RutaConfiguracion));

        var rutaIntencion = Path.GetFullPath(fixture.RutaBase) + ".sicafin.rotacion-pendiente.dpapi";
        Assert.True(File.Exists(rutaIntencion));
        var recuperadas = FabricaConexiones.RecuperarRotacionPendiente(fixture.Opciones, fixture.RutaConfiguracion);

        Assert.False(File.Exists(rutaIntencion));
        var arranque = new FabricaConexiones(recuperadas, () => null).VerificarArranque();
        Assert.Equal(EstadoArranque.Operativo, arranque.Estado);
        Assert.Throws<ErrorConexion>(() => FabricaConexiones.IntentarAbrirConClave(fixture.RutaBase, fixture.ClaveAnterior));
        var json = JsonNode.Parse(await File.ReadAllTextAsync(fixture.RutaConfiguracion, TestContext.Current.CancellationToken))!.AsObject();
        Assert.Equal(nameof(ProteccionClave.Dpapi), json["Datos"]!["Proteccion"]!.GetValue<string>());
    }

    [Fact]
    [Trait("Historia", "SCRUM-140")]
    [Trait("Criterio", "SCRUM-140/CA-2")]
    [SupportedOSPlatform("windows")]
    public async Task RecuperarRotacionPendiente_ClaveJsonAmbiguaConservaMarcadorBaseYConfiguracion()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Requiere Windows.");


            return;
        }

        var fixture = await CrearFixtureRotacionDurable("clave-json-ajena");
        var fabricaInterrumpida = new FabricaConexiones(
            new OpcionesConexion
            {
                RutaBase = fixture.RutaBase,
                ClaveBase = fixture.Opciones.ClaveBase,
                Proteccion = ProteccionClave.Dpapi,
                InyectarFallaRotacionDurable = punto =>
                {
                    if (punto == PuntoRotacionDurable.IntencionPublicada)
                    {
                        throw new InvalidOperationException("Interrupción sintética después de publicar la intención.");
                    }
                },
            },
            () => null);
        Assert.Throws<InvalidOperationException>(() => fabricaInterrumpida.RotarClaveYPersistirConfiguracion(
            fixture.ClaveNueva,
            fixture.RutaRespaldo,
            fixture.RutaConfiguracion));

        var raiz = JsonNode.Parse(await File.ReadAllTextAsync(fixture.RutaConfiguracion, TestContext.Current.CancellationToken))!.AsObject();
        raiz["Datos"]!["ClaveBase"] = FabricaConexiones.ProtegerClave(ClaveAleatoria());
        await File.WriteAllTextAsync(fixture.RutaConfiguracion, raiz.ToJsonString(), Encoding.UTF8, TestContext.Current.CancellationToken);
        var bytesBaseAntes = await File.ReadAllBytesAsync(fixture.RutaBase, TestContext.Current.CancellationToken);
        var bytesConfiguracionAntes = await File.ReadAllBytesAsync(fixture.RutaConfiguracion, TestContext.Current.CancellationToken);
        var rutaIntencion = Path.GetFullPath(fixture.RutaBase) + ".sicafin.rotacion-pendiente.dpapi";

        Assert.Throws<ErrorConexion>(() => FabricaConexiones.RecuperarRotacionPendiente(fixture.Opciones, fixture.RutaConfiguracion));

        Assert.True(File.Exists(rutaIntencion));
        Assert.Equal(bytesBaseAntes, await File.ReadAllBytesAsync(fixture.RutaBase, TestContext.Current.CancellationToken));
        Assert.Equal(bytesConfiguracionAntes, await File.ReadAllBytesAsync(fixture.RutaConfiguracion, TestContext.Current.CancellationToken));
        Assert.Equal(EstadoArranque.Operativo, new FabricaConexiones(fixture.Opciones, () => null).VerificarArranque().Estado);
    }

    [Fact]
    [Trait("Historia", "SCRUM-140")]
    [Trait("Criterio", "SCRUM-140/CA-2")]
    public async Task RotarClaveConWal_VaciaWalYPersisteConfiguracionDpapiConReversionSiFalla()
    {
        var claveInicial = ClaveAleatoria();
        var rutaBase = CrearCopiaCifrada("rotar-wal.db", claveInicial);
        var fabrica = Fabrica(rutaBase, claveInicial);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        // Genera escrituras pendientes en WAL antes de respaldar y rotar.
        using (var conexion = fabrica.Abrir())
        {
            Ejecutar(conexion, "CREATE TABLE prueba_wal_rekey (id INTEGER PRIMARY KEY, dato TEXT NOT NULL) STRICT;");
            Ejecutar(conexion, "INSERT INTO prueba_wal_rekey (id, dato) VALUES (1, 'pendiente en WAL');");
        }

        var respaldo = new RespaldoBase(fabrica, TimeProvider.System);
        var rutaRespaldo = Path.Combine(CarpetaTemporal, "rotar-wal-respaldo.db");
        var copia = await respaldo.GenerarCopia(rutaRespaldo, TestContext.Current.CancellationToken);
        Assert.True(copia.EsExito);

        var claveSegunda = ClaveAleatoria();
        var opcionesSegunda = fabrica.RotarClave(claveSegunda, rutaRespaldo);
        var fabricaSegunda = new FabricaConexiones(opcionesSegunda, () => null);
        Assert.Equal(EstadoArranque.Operativo, fabricaSegunda.VerificarArranque().Estado);
        Assert.Throws<ErrorConexion>(() => FabricaConexiones.IntentarAbrirConClave(rutaBase, claveInicial));

        using (var conexion = fabricaSegunda.Abrir())
        {
            Assert.Equal("pendiente en WAL", Escalar(conexion, "SELECT dato FROM prueba_wal_rekey WHERE id = 1;"));
        }

        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Requiere Windows.");


            return;
        }

        // Respalda con claveSegunda para la rotación con persistencia JSON DPAPI.
        var rutaRespaldo2 = Path.Combine(CarpetaTemporal, "rotar-wal-respaldo2.db");
        var copia2 = await new RespaldoBase(fabricaSegunda, TimeProvider.System)
            .GenerarCopia(rutaRespaldo2, TestContext.Current.CancellationToken);
        Assert.True(copia2.EsExito);

        var rutaConfig = Path.Combine(CarpetaTemporal, "appsettings.servicio.json");
        var claveSegundaProtegida = FabricaConexiones.ProtegerClave(claveSegunda);
        await File.WriteAllTextAsync(
            rutaConfig,
            $$"""
            {
              "Datos": {
                "RutaBase": "{{rutaBase.Replace("\\", "\\\\", StringComparison.Ordinal)}}",
                "ClaveBase": "{{claveSegundaProtegida}}",
                "Proteccion": "Dpapi"
              }
            }
            """,
            Encoding.UTF8,
            TestContext.Current.CancellationToken);

        var claveTercera = ClaveAleatoria();
        var fabricaDpapi = new FabricaConexiones(
            new OpcionesConexion { RutaBase = rutaBase, ClaveBase = claveSegundaProtegida, Proteccion = ProteccionClave.Dpapi },
            () => null);
        var opcionesTercera = fabricaDpapi.RotarClaveYPersistirConfiguracion(claveTercera, rutaRespaldo2, rutaConfig);

        Assert.Equal(ProteccionClave.Dpapi, opcionesTercera.Proteccion);
        Assert.NotEqual(claveTercera, opcionesTercera.ClaveBase);
        Assert.False(File.Exists(rutaConfig + ".bak"));

        var jsonLeido = JsonNode.Parse(await File.ReadAllTextAsync(rutaConfig, TestContext.Current.CancellationToken))!.AsObject();
        var clavePersistida = jsonLeido["Datos"]!["ClaveBase"]!.GetValue<string>();
        Assert.Equal(opcionesTercera.ClaveBase, clavePersistida);

        var fabricaDesdeJson = new FabricaConexiones(
            new OpcionesConexion { RutaBase = rutaBase, ClaveBase = clavePersistida, Proteccion = ProteccionClave.Dpapi },
            () => null);
        Assert.Equal(EstadoArranque.Operativo, fabricaDesdeJson.VerificarArranque().Estado);

        // Si el archivo de configuración no permite reemplazo, revierte la rotación en la base.
        var respaldo3 = Path.Combine(CarpetaTemporal, "rotar-wal-respaldo3.db");
        var copia3 = await new RespaldoBase(fabricaDesdeJson, TimeProvider.System)
            .GenerarCopia(respaldo3, TestContext.Current.CancellationToken);
        Assert.True(copia3.EsExito);

        var claveCuartaFallida = ClaveAleatoria();
        File.SetAttributes(rutaConfig, FileAttributes.ReadOnly);
        ErrorConexion errorPersistencia;
        try
        {
            errorPersistencia = Assert.Throws<ErrorConexion>(() =>
            {
                if (OperatingSystem.IsWindows())
                {
                    fabricaDesdeJson.RotarClaveYPersistirConfiguracion(claveCuartaFallida, respaldo3, rutaConfig);
                }
            });
        }
        finally
        {
            File.SetAttributes(rutaConfig, FileAttributes.Normal);
        }

        Assert.DoesNotContain("tampoco se pudo revertir", errorPersistencia.Message, StringComparison.Ordinal);

        // La base sigue abriendo con claveTercera (se revirtió la clave tras fallar la escritura).
        var arranqueTrasFallo = fabricaDesdeJson.VerificarArranque();
        Assert.Equal(EstadoArranque.Operativo, arranqueTrasFallo.Estado);
        Assert.Throws<ErrorConexion>(() => FabricaConexiones.IntentarAbrirConClave(rutaBase, claveCuartaFallida));
    }

    [Fact]
    [Trait("Historia", "SCRUM-140")]
    [Trait("Criterio", "SCRUM-140/CA-1")]
    public async Task ActualizadorBase_MigraOrdenadamenteDesdeModoRestringidoYEsIdempotente()
    {
        var clave = ClaveAleatoria();
        var rutaBase = CrearCopiaCifrada("migrar.db", clave, versionEsquema: FabricaConexiones.VersionEsquemaActual - 2);
        var fabrica = Fabrica(rutaBase, clave);
        Assert.Equal(EstadoArranque.Restringido, fabrica.VerificarArranque().Estado);
        Assert.Throws<ErrorConexion>(fabrica.Abrir);

        var scripts = new Dictionary<int, string>
        {
            [FabricaConexiones.VersionEsquemaActual - 1] = """
                CREATE TABLE migracion_padre (
                    id INTEGER PRIMARY KEY
                ) STRICT;
                CREATE TABLE migracion_hija (
                    id INTEGER PRIMARY KEY,
                    padre_id INTEGER NOT NULL,
                    FOREIGN KEY (padre_id) REFERENCES migracion_padre (id) ON DELETE RESTRICT
                ) STRICT;
                INSERT INTO migracion_hija (id, padre_id) VALUES (1, 99);
                INSERT INTO migracion_padre (id) VALUES (99);
                """,
            [FabricaConexiones.VersionEsquemaActual] = """
                ALTER TABLE migracion_hija ADD COLUMN etiqueta TEXT NOT NULL DEFAULT 'v4';
                """,
        };

        var respaldo = new RespaldoBase(fabrica, TimeProvider.System);
        var copia = await respaldo.GenerarCopia(Path.Combine(CarpetaTemporal, "migrar.db-respaldo.db"), TestContext.Current.CancellationToken);
        Assert.True(copia.EsExito, copia.EsFallo ? copia.Error.Mensaje : string.Empty);
        var actualizador = ActualizadorBase.ConMigraciones(fabrica, scripts, respaldo);
        Assert.Equal(FabricaConexiones.VersionEsquemaActual - 2, await actualizador.ObtenerVersionActual(TestContext.Current.CancellationToken));

        var resultado = await actualizador.AplicarMigraciones(FabricaConexiones.VersionEsquemaActual, TestContext.Current.CancellationToken);
        Assert.True(resultado.EsExito, resultado.EsFallo ? resultado.Error.Mensaje : string.Empty);

        Assert.Equal(FabricaConexiones.VersionEsquemaActual, await actualizador.ObtenerVersionActual(TestContext.Current.CancellationToken));
        Assert.Equal(EstadoArranque.Operativo, fabrica.Arranque?.Estado);

        using (var conexion = fabrica.Abrir())
        {
            Assert.Equal(1L, Escalar(conexion, "PRAGMA foreign_keys;"));
            Assert.Equal("v4", Escalar(conexion, "SELECT etiqueta FROM migracion_hija WHERE id = 1;"));
            Assert.Equal("ok", Escalar(conexion, "PRAGMA integrity_check;"));
            Assert.Equal(0L, Escalar(conexion, "SELECT count(*) FROM v_aud_cadena_rota;"));
        }

        // Idempotente al volver a ejecutar sobre la versión ya aplicada.
        var idempotente = await actualizador.AplicarMigraciones(FabricaConexiones.VersionEsquemaActual, TestContext.Current.CancellationToken);
        Assert.True(idempotente.EsExito);

        // Rechaza retroceder de versión.
        var retroceso = await actualizador.AplicarMigraciones(FabricaConexiones.VersionEsquemaActual - 1, TestContext.Current.CancellationToken);
        Assert.True(retroceso.EsFallo);
        Assert.Equal("E-OPE-MIGRACION-RETROCESO", retroceso.Error.Codigo);
    }

    [Fact]
    [Trait("Historia", "SCRUM-140")]
    [Trait("Criterio", "SCRUM-140/CA-1")]
    public async Task ActualizadorBase_SinScriptDeVersionPendienteNoAvanzaNiDeclaraExito()
    {
        var clave = ClaveAleatoria();
        var versionInicial = FabricaConexiones.VersionEsquemaActual - 1;
        var fabrica = Fabrica(CrearCopiaCifrada("migracion-sin-script.db", clave, versionInicial), clave);
        Assert.Equal(EstadoArranque.Restringido, fabrica.VerificarArranque().Estado);
        var actualizador = ActualizadorBase.ConMigraciones(fabrica, new Dictionary<int, string>());

        var resultado = await actualizador.AplicarMigraciones(FabricaConexiones.VersionEsquemaActual, TestContext.Current.CancellationToken);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-OPE-MIGRACION-FALTA", resultado.Error.Codigo);
        Assert.Equal(versionInicial, await actualizador.ObtenerVersionActual(TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Historia", "SCRUM-140")]
    [Trait("Criterio", "SCRUM-140/CA-1")]
    public async Task ActualizadorBase_ValidacionDeLlavesForaneasFallaYRevierteMigracionCompleta()
    {
        var clave = ClaveAleatoria();
        var versionInicial = FabricaConexiones.VersionEsquemaActual - 1;
        var rutaBase = CrearCopiaCifrada("migracion-fk-invalida.db", clave, versionInicial);
        var fabrica = Fabrica(rutaBase, clave);
        Assert.Equal(EstadoArranque.Restringido, fabrica.VerificarArranque().Estado);
        var scripts = new Dictionary<int, string>
        {
            [FabricaConexiones.VersionEsquemaActual] = """
                CREATE TABLE migracion_transaccional (
                    id INTEGER PRIMARY KEY,
                    padre_id TEXT NOT NULL,
                    FOREIGN KEY (padre_id) REFERENCES aud_usuario (usuario_id)
                ) STRICT;
                INSERT INTO migracion_transaccional (id, padre_id) VALUES (1, '00000000-0000-7000-8000-000000000099');
                """,
        };
        var respaldo = new RespaldoBase(fabrica, TimeProvider.System);
        var copia = await respaldo.GenerarCopia(Path.Combine(CarpetaTemporal, "migracion-fk-invalida.db-respaldo.db"), TestContext.Current.CancellationToken);
        Assert.True(copia.EsExito, copia.EsFallo ? copia.Error.Mensaje : string.Empty);
        var actualizador = ActualizadorBase.ConMigraciones(fabrica, scripts, respaldo);

        var resultado = await actualizador.AplicarMigraciones(FabricaConexiones.VersionEsquemaActual, TestContext.Current.CancellationToken);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-OPE-MIGRACION-FK", resultado.Error.Codigo);
        Assert.Equal(versionInicial, await actualizador.ObtenerVersionActual(TestContext.Current.CancellationToken));
        var cadena = new SqliteConnectionStringBuilder(FabricaConexiones.CadenaConexion(rutaBase, clave))
        {
            Mode = SqliteOpenMode.ReadWrite,
        }.ToString();
        using var conexion = new SqliteConnection(cadena);
        conexion.Open();
        FuncionesSql.Registrar(conexion, () => SesionInstalacion);
        Assert.Equal(0L, Escalar(conexion, "SELECT count(*) FROM sqlite_master WHERE type = 'table' AND name = 'migracion_transaccional';"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MigracionContratos_ConservaElDiarioORevierteAnteUnDescuadre(bool descuadrar)
    {
        var ct = TestContext.Current.CancellationToken;
        var clave = ClaveAleatoria();
        var ruta = Path.Combine(CarpetaTemporal, "contratos.db");
        using (var sEsq = typeof(FabricaConexiones).Assembly.GetManifestResourceStream("SICAFIN.Esquema.schema.sql"))
        using (var sSem = typeof(FabricaConexiones).Assembly.GetManifestResourceStream("SICAFIN.Esquema.semilla.sql"))
        using (var rEsq = new StreamReader(sEsq!))
        using (var rSem = new StreamReader(sSem!))
        {
            var esqV4 = ConstruirEsquemaV4DesdeActual(rEsq.ReadToEnd());
            var semV16 = ConstruirSemillaV16DesdeActual(rSem.ReadToEnd());
            FabricaConexiones.CrearBaseCifradaConSqlParaPruebas(ruta, clave, esqV4, semV16, versionEsquema: 4);
        }

        var cadena = FabricaConexiones.CadenaConexion(ruta, clave);
        using (var anterior = new SqliteConnection(cadena))
        {
            anterior.Open();
            FuncionesSql.Registrar(anterior, () => SesionInstalacion);
            Ejecutar(anterior, "PRAGMA foreign_keys = ON;");
            Ejecutar(anterior, File.ReadAllText(RutasRepositorio.Ruta(
                "tests", "SICAFIN.Pruebas", "Infraestructura", "ContratosAhorroV4.sql")));
            if (descuadrar)
            {
                Ejecutar(anterior, "UPDATE aho_saldo_componente SET saldo = saldo - 1;");
            }
        }

        var fabrica = Fabrica(ruta, clave, () => SesionInstalacion);
        Assert.Equal(EstadoArranque.Restringido, fabrica.VerificarArranque().Estado);
        var respaldo = new RespaldoBase(fabrica, TimeProvider.System);
        var copia = await respaldo.GenerarCopia(Path.Combine(CarpetaTemporal, "contratos-respaldo.db"), ct);
        Assert.True(copia.EsExito, copia.EsFallo ? copia.Error.Mensaje : string.Empty);
        var actualizador = ActualizadorBase.ConMigracionesIncluidas(fabrica, new Dictionary<int, string>(), respaldo);
        var resultado = await actualizador.AplicarMigraciones(FabricaConexiones.VersionEsquemaActual, ct);

        using var conexion = new SqliteConnection(cadena);
        conexion.Open();
        FuncionesSql.Registrar(conexion, () => SesionInstalacion);
        Assert.Equal(0L, Escalar(conexion, "SELECT count(*) FROM v_aud_cadena_rota;"));
        Assert.Equal(0L, Escalar(conexion, "SELECT count(*) FROM pragma_foreign_key_check;"));
        Assert.Equal(50000L, Escalar(conexion, "SELECT saldo_contable FROM aho_cuenta_ahorro;"));
        if (descuadrar)
        {
            Assert.True(resultado.EsFallo);
            Assert.Equal("E-OPE-MIGRACION-CONTRATO", resultado.Error.Codigo);
            Assert.Equal(4L, Escalar(conexion, "PRAGMA user_version;"));
            Assert.Equal(49999L, Escalar(conexion, "SELECT saldo FROM aho_saldo_componente;"));
            Assert.Equal(0L, Escalar(conexion, "SELECT count(*) FROM sqlite_master WHERE name = 'aho_contrato_ahorro';"));
            return;
        }

        Assert.True(resultado.EsExito, resultado.EsFallo ? resultado.Error.Mensaje : string.Empty);
        Assert.Equal((long)FabricaConexiones.VersionEsquemaActual, Escalar(conexion, "PRAGMA user_version;"));
        Assert.Equal(1L, Escalar(conexion, "SELECT count(*) FROM sqlite_master WHERE type = 'table' AND name = 'cre_pago_fuente';"));
        Assert.Equal(1L, Escalar(conexion, "SELECT count(*) FROM sqlite_master WHERE type = 'table' AND name = 'apo_cuenta_aportacion';"));
        Assert.Equal(1L, Escalar(conexion, "SELECT count(*) FROM sqlite_master WHERE type = 'view' AND name = 'v_apo_conciliacion_saldos';"));
        Assert.Equal(1L, Escalar(conexion, "SELECT count(*) FROM sqlite_master WHERE type = 'table' AND name = 'fon_fondo_institucional';"));
        Assert.Equal(1L, Escalar(conexion, "SELECT count(*) FROM sqlite_master WHERE type = 'view' AND name = 'v_fon_conciliacion_saldos';"));
        Assert.Equal(1L, Escalar(conexion, "SELECT count(*) FROM sqlite_master WHERE type = 'table' AND name = 'rec_politica_cuota';"));
        Assert.Equal(1L, Escalar(conexion, "SELECT count(*) FROM sqlite_master WHERE type = 'index' AND name = 'uq_cre_medida_alivio_territorio__ambito';"));
        Assert.Equal(1L, Escalar(conexion, "SELECT count(*) FROM pragma_table_info('cre_medida_alivio_territorio') WHERE name = 'territorio_alivio_id' AND pk = 1;"));
        Assert.Equal(0L, Escalar(conexion, "SELECT count(*) FROM v_aho_conciliacion_saldos;"));
        Assert.Equal(1L, Escalar(conexion, """
            SELECT count(*) FROM aho_contrato_ahorro
            JOIN aho_movimiento_ahorro USING (cuenta_ahorro_id, version_producto_id)
            JOIN aho_version_producto USING (version_producto_id)
            JOIN aho_tasa_ahorro USING (version_producto_id)
            WHERE numero_version = 1 AND saldo_resultante = 50000 AND tasa_nominal_anual = 45000
              AND movimiento_id = '00000000-0000-0000-0000-000000000009';
            """));
        Assert.True((long)Escalar(conexion, """
            SELECT count(*) FROM sqlite_master
            WHERE type = 'trigger'
              AND (name LIKE 'trg_apo_%__aud_%' OR name LIKE 'trg_fon_%__aud_%' OR name LIKE 'trg_rec_%__aud_%');
            """)! >= 33L);

        // Verificar que tras migrar desde v4 hasta la versión actual, el alta de un fondo queda auditada
        var fondoAudId = Guid.CreateVersion7().ToString("D");
        Ejecutar(conexion, $"INSERT INTO fon_fondo_institucional (fondo_id, codigo, nombre, saldo_disponible, activo) VALUES ('{fondoAudId}', 'FON_MIG_AUD', 'Fondo Migrado Auditado', 0, 1);");
        Assert.Equal(1L, Escalar(conexion, $"SELECT count(*) FROM aud_bitacora_auditoria WHERE tabla = 'fon_fondo_institucional' AND registro_id = '{fondoAudId}' AND accion = 'INSERT';"));
        Assert.Equal(0L, Escalar(conexion, "SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    internal static string ConstruirEsquemaV4DesdeActual(string sql) =>
        ConstruirEsquemaV16DesdeActual(sql)
            .Replace("    vigente_hasta TEXT CHECK (date(vigente_hasta) IS vigente_hasta),\n    autorizacion_id TEXT CHECK (autorizacion_id IS NULL OR length(autorizacion_id) = 36),\n", "    vigente_hasta TEXT CHECK (date(vigente_hasta) IS vigente_hasta),\n", StringComparison.Ordinal)
            .Replace(",\n    FOREIGN KEY (autorizacion_id) REFERENCES aut_referencia_autorizacion (autorizacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT\n) STRICT;\nCREATE TABLE cmp_archivo_digital", "\n) STRICT;\nCREATE TABLE cmp_archivo_digital", StringComparison.Ordinal)
            .Replace("    es_fundador INTEGER NOT NULL CHECK (es_fundador IN (0, 1)),\n    autorizacion_id TEXT CHECK (autorizacion_id IS NULL OR length(autorizacion_id) = 36),\n", "    es_fundador INTEGER NOT NULL CHECK (es_fundador IN (0, 1)),\n", StringComparison.Ordinal)
            .Replace("    FOREIGN KEY (persona_id) REFERENCES per_persona (persona_id) ON UPDATE RESTRICT ON DELETE RESTRICT,\n    FOREIGN KEY (autorizacion_id) REFERENCES aut_referencia_autorizacion (autorizacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT\n) STRICT;", "    FOREIGN KEY (persona_id) REFERENCES per_persona (persona_id) ON UPDATE RESTRICT ON DELETE RESTRICT\n) STRICT;", StringComparison.Ordinal)
            .Replace("    resolucion_id TEXT CHECK (length(resolucion_id) = 36),\n    autorizacion_id TEXT CHECK (autorizacion_id IS NULL OR length(autorizacion_id) = 36),\n", "    resolucion_id TEXT CHECK (length(resolucion_id) = 36),\n", StringComparison.Ordinal)
            .Replace("    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,\n    FOREIGN KEY (autorizacion_id) REFERENCES aut_referencia_autorizacion (autorizacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT\n) STRICT;\nCREATE TABLE per_concepto_cargo", "    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT\n) STRICT;\nCREATE TABLE per_concepto_cargo", StringComparison.Ordinal)
            .Replace("    estado TEXT NOT NULL DEFAULT 'INGRESADA' CHECK (estado IN ('INGRESADA', 'EN_ANALISIS', 'APROBADA', 'NEGADA', 'DESISTIDA')),\n    autorizacion_id TEXT CHECK (autorizacion_id IS NULL OR length(autorizacion_id) = 36),\n", "    estado TEXT NOT NULL DEFAULT 'INGRESADA' CHECK (estado IN ('INGRESADA', 'EN_ANALISIS', 'APROBADA', 'NEGADA', 'DESISTIDA')),\n", StringComparison.Ordinal)
            .Replace("    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,\n    FOREIGN KEY (autorizacion_id) REFERENCES aut_referencia_autorizacion (autorizacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT\n) STRICT;\nCREATE TABLE cre_credito", "    FOREIGN KEY (resolucion_id) REFERENCES gob_resolucion_organo (resolucion_id) ON UPDATE RESTRICT ON DELETE RESTRICT\n) STRICT;\nCREATE TABLE cre_credito", StringComparison.Ordinal)
            .Replace("    auditoria_control_id TEXT CHECK (length(auditoria_control_id) = 36),\n    autorizacion_id TEXT CHECK (autorizacion_id IS NULL OR length(autorizacion_id) = 36),\n", "    auditoria_control_id TEXT CHECK (length(auditoria_control_id) = 36),\n", StringComparison.Ordinal)
            .Replace("    FOREIGN KEY (auditoria_control_id) REFERENCES aud_auditoria (auditoria_id) ON UPDATE RESTRICT ON DELETE RESTRICT,\n    FOREIGN KEY (autorizacion_id) REFERENCES aut_referencia_autorizacion (autorizacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT\n) STRICT;\nCREATE TABLE con_reserva_legal", "    FOREIGN KEY (auditoria_control_id) REFERENCES aud_auditoria (auditoria_id) ON UPDATE RESTRICT ON DELETE RESTRICT\n) STRICT;\nCREATE TABLE con_reserva_legal", StringComparison.Ordinal)
            .Replace("'resolucion_id', NEW.resolucion_id, 'autorizacion_id', NEW.autorizacion_id", "'resolucion_id', NEW.resolucion_id", StringComparison.Ordinal)
            .Replace("'resolucion_id', OLD.resolucion_id, 'autorizacion_id', OLD.autorizacion_id", "'resolucion_id', OLD.resolucion_id", StringComparison.Ordinal);

    internal static string ConstruirEsquemaV16DesdeActual(string sql) =>
        sql.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace("    solicitud_archivo_id TEXT CHECK (solicitud_archivo_id IS NULL OR length(solicitud_archivo_id) = 36),\n", string.Empty, StringComparison.Ordinal)
            .Replace("    FOREIGN KEY (solicitud_archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT,\n", string.Empty, StringComparison.Ordinal)
            .Replace("    resolucion_id TEXT CHECK (length(resolucion_id) = 36),\n    autorizacion_id TEXT CHECK (autorizacion_id IS NULL OR length(autorizacion_id) = 36),\n    archivo_id TEXT CHECK (archivo_id IS NULL OR length(archivo_id) = 36),\n", "    resolucion_id TEXT CHECK (length(resolucion_id) = 36),\n    autorizacion_id TEXT CHECK (autorizacion_id IS NULL OR length(autorizacion_id) = 36),\n", StringComparison.Ordinal)
            .Replace("    levantamiento_numero TEXT CHECK (length(trim(levantamiento_numero)) > 0 AND length(levantamiento_numero) <= 200),\n    archivo_id TEXT CHECK (archivo_id IS NULL OR length(archivo_id) = 36),\n", "    levantamiento_numero TEXT CHECK (length(trim(levantamiento_numero)) > 0 AND length(levantamiento_numero) <= 200),\n", StringComparison.Ordinal)
            .Replace("    FOREIGN KEY (autorizacion_id) REFERENCES aut_referencia_autorizacion (autorizacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT,\n    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT\n", "    FOREIGN KEY (autorizacion_id) REFERENCES aut_referencia_autorizacion (autorizacion_id) ON UPDATE RESTRICT ON DELETE RESTRICT\n", StringComparison.Ordinal)
            .Replace("    FOREIGN KEY (credito_id) REFERENCES cre_credito (credito_id) ON UPDATE RESTRICT ON DELETE RESTRICT,\n    FOREIGN KEY (archivo_id) REFERENCES cmp_archivo_digital (archivo_id) ON UPDATE RESTRICT ON DELETE RESTRICT\n", "    FOREIGN KEY (credito_id) REFERENCES cre_credito (credito_id) ON UPDATE RESTRICT ON DELETE RESTRICT\n", StringComparison.Ordinal)
            .Replace("    revierte_asiento_id TEXT CHECK (length(revierte_asiento_id) = 36),\n", "    revierte_asiento_id TEXT UNIQUE CHECK (length(revierte_asiento_id) = 36),\n", StringComparison.Ordinal)
            .Replace("    medidas_correctivas TEXT CHECK (medidas_correctivas IS NULL OR (length(trim(medidas_correctivas)) > 0 AND length(medidas_correctivas) <= 2000)),\n", string.Empty, StringComparison.Ordinal)
            .Replace("    cerrado INTEGER NOT NULL DEFAULT 0 CHECK (cerrado IN (0, 1)),\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE INDEX ix_per_verificacion_vinculo__solicitud_archivo_id ON per_verificacion_vinculo (solicitud_archivo_id);\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE INDEX ix_per_verificacion_vinculo__certificado_por_usuario_id ON per_verificacion_vinculo (certificado_por_usuario_id);\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE INDEX ix_per_socio_estado_hist__archivo_id ON per_socio_estado_hist (archivo_id);\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE INDEX ix_aho_bloqueo_ahorro__archivo_id ON aho_bloqueo_ahorro (archivo_id);\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE UNIQUE INDEX uq_con_asiento_contable__revierte_activo ON con_asiento_contable (revierte_asiento_id) WHERE revierte_asiento_id IS NOT NULL AND estado <> 'ANULADO';\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE UNIQUE INDEX uq_rep_reporte_emitido__version_inicial ON rep_reporte_emitido (clase, tipo, COALESCE(estructura_id, ''), COALESCE(tipo_estado, ''), COALESCE(obligacion_id, ''), periodo_contable_id, fecha_corte) WHERE reemplaza_emision_id IS NULL AND estado <> 'GENERADO';\n", string.Empty, StringComparison.Ordinal)
            .Replace(", 'solicitud_archivo_id', NEW.solicitud_archivo_id, 'certificado_por', NEW.certificado_por, 'certificado_por_usuario_id', NEW.certificado_por_usuario_id", ", 'certificado_por', NEW.certificado_por", StringComparison.Ordinal)
            .Replace(", 'solicitud_archivo_id', OLD.solicitud_archivo_id, 'certificado_por', OLD.certificado_por, 'certificado_por_usuario_id', OLD.certificado_por_usuario_id", ", 'certificado_por', OLD.certificado_por", StringComparison.Ordinal)
            .Replace("'resolucion_id', NEW.resolucion_id, 'autorizacion_id', NEW.autorizacion_id, 'archivo_id', NEW.archivo_id", "'resolucion_id', NEW.resolucion_id, 'autorizacion_id', NEW.autorizacion_id", StringComparison.Ordinal)
            .Replace("'resolucion_id', OLD.resolucion_id, 'autorizacion_id', OLD.autorizacion_id, 'archivo_id', OLD.archivo_id", "'resolucion_id', OLD.resolucion_id, 'autorizacion_id', OLD.autorizacion_id", StringComparison.Ordinal)
            .Replace("'levantamiento_numero', NEW.levantamiento_numero, 'archivo_id', NEW.archivo_id", "'levantamiento_numero', NEW.levantamiento_numero", StringComparison.Ordinal)
            .Replace("'levantamiento_numero', OLD.levantamiento_numero, 'archivo_id', OLD.archivo_id", "'levantamiento_numero', OLD.levantamiento_numero", StringComparison.Ordinal)
            .Replace(", 'medidas_correctivas', NEW.medidas_correctivas, 'cerrado', NEW.cerrado", string.Empty, StringComparison.Ordinal)
            .Replace(", 'medidas_correctivas', OLD.medidas_correctivas, 'cerrado', OLD.cerrado", string.Empty, StringComparison.Ordinal)
            .Replace(", solicitud_archivo_id, certificado_por, certificado_por_usuario_id,", ", certificado_por,", StringComparison.Ordinal)
            .Replace(", resolucion_id, autorizacion_id, archivo_id ", ", resolucion_id ", StringComparison.Ordinal)
            .Replace("CREATE TRIGGER trg_aud_incidente_seguridad__inmutable_cerrado BEFORE UPDATE ON aud_incidente_seguridad\nWHEN OLD.cerrado = 1\nBEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_incidente_seguridad: un incidente cerrado es inmutable'); END;\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE TRIGGER trg_aud_solicitud_derecho_datos__respuesta_congelada BEFORE UPDATE OF respondida, resultado ON aud_solicitud_derecho_datos\nWHEN OLD.respondida IS NOT NULL\nBEGIN SELECT RAISE(ABORT, 'E-DAT-002: aud_solicitud_derecho_datos: una solicitud ya respondida no puede modificarse'); END;\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE TRIGGER trg_rep_reporte_emitido__envio_congelado BEFORE UPDATE OF enviado ON rep_reporte_emitido\nWHEN OLD.enviado IS NOT NULL AND NEW.enviado IS NOT OLD.enviado\nBEGIN SELECT RAISE(ABORT, 'E-DAT-002: rep_reporte_emitido: el registro de envio ya fue fijado y es inmutable'); END;\n", string.Empty, StringComparison.Ordinal)
            .Replace("CREATE TRIGGER trg_rep_reporte_emitido__acuse_congelado BEFORE UPDATE OF acuse_recibo, acuse_archivo_id ON rep_reporte_emitido\nWHEN OLD.acuse_recibo IS NOT NULL AND (NEW.acuse_recibo IS NOT OLD.acuse_recibo OR NEW.acuse_archivo_id IS NOT OLD.acuse_archivo_id)\nBEGIN SELECT RAISE(ABORT, 'E-DAT-002: rep_reporte_emitido: el acuse de recibo ya fue registrado y es inmutable'); END;\n", string.Empty, StringComparison.Ordinal);

    internal static string ConstruirSemillaV16DesdeActual(string seed) =>
        string.Join('\n', seed
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n')
            .Where(linea =>
                !linea.Contains("01920000-0000-7000-8000-00000000c1", StringComparison.Ordinal) &&
                !linea.Contains("01920000-0000-7000-8000-00000000d001", StringComparison.Ordinal) &&
                !linea.Contains("01920000-0000-7000-8000-00000000d002", StringComparison.Ordinal) &&
                !linea.Contains("01920000-0000-7000-8000-00000000d003", StringComparison.Ordinal) &&
                !linea.Contains("01920000-0000-7000-8000-00000000d004", StringComparison.Ordinal) &&
                !linea.Contains("01920000-0000-7000-8000-00000000d005", StringComparison.Ordinal) &&
                !linea.Contains("110115000001", StringComparison.Ordinal) &&
                !linea.Contains("250400000001", StringComparison.Ordinal) &&
                !linea.Contains("340000000001", StringComparison.Ordinal) &&
                !linea.Contains("340100000001", StringComparison.Ordinal) &&
                !linea.Contains("450100000001", StringComparison.Ordinal) &&
                !linea.Contains("560500000001", StringComparison.Ordinal)));

    [Fact]
    public async Task MigracionParcialAVersionIntermedia_NoLanzaExcepcionTrasConfirmarUserVersion()
    {
        var ct = TestContext.Current.CancellationToken;
        var clave = "clave-parcial-v5-0123456789abcdef";
        var ruta = CrearCopiaCifrada("parcial-v5.db", clave, versionEsquema: 4);
        var fabrica = Fabrica(ruta, clave);
        Assert.Equal(EstadoArranque.Restringido, fabrica.VerificarArranque().Estado);

        var respaldo = new RespaldoBase(fabrica, TimeProvider.System);
        var copia = await respaldo.GenerarCopia(Path.Combine(CarpetaTemporal, "parcial-v5-respaldo.db"), ct);
        Assert.True(copia.EsExito, copia.EsFallo ? copia.Error.Mensaje : string.Empty);

        var actualizador = ActualizadorBase.ConMigraciones(
            fabrica,
            new Dictionary<int, string> { [5] = "SELECT 1;" },
            respaldo);

        var res = await actualizador.AplicarMigraciones(5, ct);
        Assert.True(res.EsExito, res.EsFallo ? res.Error.Mensaje : string.Empty);
        Assert.Equal(5, await actualizador.ObtenerVersionActual(ct));
    }

    private static FabricaConexiones Fabrica(string ruta, string clave, Func<Guid?>? sesionActual = null) =>
        new(new OpcionesConexion { RutaBase = ruta, ClaveBase = clave, Proteccion = ProteccionClave.Ninguna }, sesionActual ?? (() => null));

    private static string ClaveAleatoria() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    private string CrearCopiaCifrada(string nombre, string clave, int? versionEsquema = null)
    {
        var destino = Path.Combine(CarpetaTemporal, nombre);
        FabricaConexiones.CrearBaseCifradaParaPruebas(destino, clave, versionEsquema);
        return destino;
    }

    [SupportedOSPlatform("windows")]
    private async Task<FixtureRotacionDurable> CrearFixtureRotacionDurable(string nombre)
    {
        var claveAnterior = ClaveAleatoria();
        var claveNueva = ClaveAleatoria();
        var rutaBase = CrearCopiaCifrada($"rotacion-durable-{nombre}.db", claveAnterior);
        var opciones = new OpcionesConexion
        {
            RutaBase = rutaBase,
            ClaveBase = FabricaConexiones.ProtegerClave(claveAnterior),
            Proteccion = ProteccionClave.Dpapi,
        };
        var fabrica = new FabricaConexiones(opciones, () => null);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var rutaRespaldo = Path.Combine(CarpetaTemporal, $"rotacion-durable-{nombre}-respaldo.db");
        var resultadoCopia = await new RespaldoBase(fabrica, TimeProvider.System)
            .GenerarCopia(rutaRespaldo, TestContext.Current.CancellationToken);
        Assert.True(resultadoCopia.EsExito, resultadoCopia.EsFallo ? resultadoCopia.Error.Mensaje : string.Empty);

        var rutaConfiguracion = Path.Combine(CarpetaTemporal, $"rotacion-durable-{nombre}.json");
        await File.WriteAllTextAsync(
            rutaConfiguracion,
            $$"""
            {
              "Datos": {
                "RutaBase": "{{rutaBase.Replace("\\", "\\\\", StringComparison.Ordinal)}}",
                "ClaveBase": "{{opciones.ClaveBase}}",
                "Proteccion": "Dpapi"
              },
              "Marcador": "se conserva"
            }
            """,
            Encoding.UTF8,
            TestContext.Current.CancellationToken);

        return new FixtureRotacionDurable(rutaBase, rutaRespaldo, rutaConfiguracion, claveAnterior, claveNueva, opciones);
    }

    private sealed record FixtureRotacionDurable(
        string RutaBase,
        string RutaRespaldo,
        string RutaConfiguracion,
        string ClaveAnterior,
        string ClaveNueva,
        OpcionesConexion Opciones);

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
    [Fact]
    [Trait("Historia", "SCRUM-139")]
    [Trait("Criterio", "SCRUM-139/CA-4")]
    public async Task Restauracion_RechazaConexionActivaSinAlterarBaseNiWalYPermiteReintento()
    {
        var clave = ClaveAleatoria();
        var rutaBase = CrearCopiaCifrada("restauracion-exclusion.db", clave);
        var fabricaActiva = Fabrica(rutaBase, clave);
        Assert.Equal(EstadoArranque.Operativo, fabricaActiva.VerificarArranque().Estado);
        var rutaRespaldo = Path.Combine(CarpetaTemporal, "restauracion-exclusion-respaldo.db");
        var servicioGenerador = new RespaldoBase(fabricaActiva, TimeProvider.System);
        var copia = await servicioGenerador.GenerarCopia(rutaRespaldo, TestContext.Current.CancellationToken);
        Assert.True(copia.EsExito, copia.EsFallo ? copia.Error.Mensaje : string.Empty);

        using (var conexion = fabricaActiva.Abrir())
        {
            Ejecutar(conexion, "CREATE TABLE estado_exclusion (valor INTEGER NOT NULL) STRICT;");
            Ejecutar(conexion, "INSERT INTO estado_exclusion (valor) VALUES (999);");

            var rutaWal = rutaBase + "-wal";
            Assert.True(File.Exists(rutaBase));
            Assert.True(File.Exists(rutaWal), "La conexión activa debe conservar el WAL abierto.");
            var fabricaRestauracion = Fabrica(rutaBase, clave);
            var servicioRestauracion = new RespaldoBase(fabricaRestauracion, TimeProvider.System);

            var bloqueada = await servicioRestauracion.Restaurar(rutaRespaldo, copia.Valor.HuellaSha256, TestContext.Current.CancellationToken);

            Assert.True(bloqueada.EsFallo);
            Assert.Equal("E-OPE-RESTAURACION-EXCLUSION", bloqueada.Error.Codigo);
            Assert.True(File.Exists(rutaBase), "La restauración rechazada debe conservar la base.");
            Assert.True(File.Exists(rutaWal), "La restauración rechazada debe conservar el WAL activo.");
            Assert.Equal(999L, Escalar(conexion, "SELECT valor FROM estado_exclusion;"));
        }

        var fabricaReintento = Fabrica(rutaBase, clave);
        Assert.Equal(EstadoArranque.Operativo, fabricaReintento.VerificarArranque().Estado);
        var reintento = await new RespaldoBase(fabricaReintento, TimeProvider.System)
            .Restaurar(copia.Valor.Ruta, copia.Valor.HuellaSha256, TestContext.Current.CancellationToken);
        Assert.True(reintento.EsExito, reintento.EsFallo ? reintento.Error.Mensaje : string.Empty);
    }

    [Fact]
    [Trait("Historia", "SCRUM-139")]
    [Trait("Criterio", "SCRUM-139/CA-4")]
    public void ExclusividadMantenimiento_BloqueaAperturasNormalesTecnicasYVerificacionDeArranque()
    {
        var clave = ClaveAleatoria();
        var rutaBase = CrearCopiaCifrada("restauracion-exclusion-admision.db", clave);
        var fabricaOperativa = Fabrica(rutaBase, clave);
        var fabricaIndependiente = Fabrica(rutaBase, clave);
        Assert.Equal(EstadoArranque.Operativo, fabricaOperativa.VerificarArranque().Estado);
        Assert.Equal(EstadoArranque.Operativo, fabricaIndependiente.VerificarArranque().Estado);

        using (var conexion = fabricaOperativa.Abrir())
        {
            conexion.Close();
            Assert.Throws<ErrorConexion>(() =>
            {
                using var exclusionCorta = fabricaIndependiente.AdquirirExclusionMantenimiento();
            });
            conexion.Open();
        }

        using (var exclusion = fabricaOperativa.AdquirirExclusionMantenimiento())
        {
            Assert.Throws<ErrorConexion>(fabricaIndependiente.AbrirSinVerificar);
            Assert.Throws<ErrorConexion>(fabricaIndependiente.Abrir);
            Assert.Throws<ErrorConexion>(fabricaIndependiente.AbrirAdministracionTecnica);
            Assert.Equal(EstadoArranque.Fallido, fabricaIndependiente.VerificarArranque().Estado);
            Assert.Equal(EstadoArranque.Fallido, fabricaOperativa.VerificarArranque().Estado);
            Assert.Equal(EstadoArranque.Operativo, fabricaOperativa.Arranque?.Estado);

            using var conexionMantenimiento = fabricaOperativa.AbrirDuranteMantenimiento(exclusion);
            Assert.Equal("ok", Escalar(conexionMantenimiento, "PRAGMA integrity_check;"));
        }

        Assert.Equal(EstadoArranque.Operativo, fabricaIndependiente.VerificarArranque().Estado);
        Assert.Equal(EstadoArranque.Operativo, fabricaOperativa.Arranque?.Estado);
        using var conexionTrasMantenimiento = fabricaOperativa.Abrir();
        Assert.Equal("ok", Escalar(conexionTrasMantenimiento, "PRAGMA integrity_check;"));
    }

    [Fact]
    [Trait("Historia", "SCRUM-139")]
    [Trait("Criterio", "SCRUM-139/CA-4")]
    public async Task Restauracion_RechazaCheckpointOcupadoYConservaBaseYWal()
    {
        var clave = ClaveAleatoria();
        var rutaBase = CrearCopiaCifrada("restauracion-checkpoint-ocupado.db", clave);
        var fabrica = Fabrica(rutaBase, clave);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        using (var conexion = fabrica.Abrir())
        {
            Ejecutar(conexion, "CREATE TABLE estado_checkpoint (valor INTEGER NOT NULL) STRICT;");
            Ejecutar(conexion, "INSERT INTO estado_checkpoint (valor) VALUES (100);");
        }

        var rutaRespaldo = Path.Combine(CarpetaTemporal, "restauracion-checkpoint-ocupado-respaldo.db");
        var copia = await new RespaldoBase(fabrica, TimeProvider.System)
            .GenerarCopia(rutaRespaldo, TestContext.Current.CancellationToken);
        Assert.True(copia.EsExito, copia.EsFallo ? copia.Error.Mensaje : string.Empty);

        var cadena = new SqliteConnectionStringBuilder(FabricaConexiones.CadenaConexion(rutaBase, clave)).ToString();
        using var lectorExterno = new SqliteConnection(cadena);
        lectorExterno.Open();
        Ejecutar(lectorExterno, "BEGIN;");
        Assert.Equal(100L, Escalar(lectorExterno, "SELECT valor FROM estado_checkpoint;"));

        using (var escritor = fabrica.Abrir())
        {
            Ejecutar(escritor, "UPDATE estado_checkpoint SET valor = 999;");
        }

        var rutaWal = rutaBase + "-wal";
        Assert.True(File.Exists(rutaWal), "El lector externo debe mantener WAL con cambios pendientes de checkpoint.");
        var resultado = await new RespaldoBase(fabrica, TimeProvider.System)
            .Restaurar(rutaRespaldo, copia.Valor.HuellaSha256, TestContext.Current.CancellationToken);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-OPE-RESTAURACION-CHECKPOINT", resultado.Error.Codigo);
        Assert.True(File.Exists(rutaBase));
        Assert.True(File.Exists(rutaWal), "Un checkpoint ocupado no debe retirar el WAL.");
        using var verificacion = fabrica.Abrir();
        Assert.Equal(999L, Escalar(verificacion, "SELECT valor FROM estado_checkpoint;"));
        Ejecutar(lectorExterno, "ROLLBACK;");
    }

}
