using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Globalization;
using System.Security.Cryptography;
using Dapper;
using Microsoft.Data.Sqlite;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Carga;

/// <summary>
/// Pruebas de concurrencia sostenida de 5 escritores humanos (SCRUM-26 CA-1) y recuperación tras
/// apagado brusco de proceso durante una transacción <c>BEGIN IMMEDIATE</c> (SCRUM-26 CA-2) sobre
/// base cifrada SQLite3 Multiple Ciphers con clave cruda de 256 bits (<c>ADR-039</c>).
/// </summary>
[Trait("Historia", "SCRUM-26")]
public sealed class VentanillaConcurrentePruebas : IDisposable
{
    private const int CantidadEscritores = 5;
    private const int FilasVolcadoWalCa2 = 120;
    private const string PoliticaRetencionSemilla = "01920000-0000-7000-8000-0000000000b1";

    private const string EnvCargaActiva = "SICAFIN_PRUEBA_CARGA";
    private const string EnvCargaMinutos = "SICAFIN_PRUEBA_CARGA_MINUTOS";

    private const string EnvHijoBase = "SICAFIN_PRUEBA_HIJO";
    private const string EnvHijoClave = "SICAFIN_PRUEBA_HIJO_CLAVE";
    private const string EnvHijoUsuario = "SICAFIN_PRUEBA_HIJO_USUARIO";
    private const string EnvHijoSesion = "SICAFIN_PRUEBA_HIJO_SESION";
    private const string EnvHijoSenal = "SICAFIN_PRUEBA_HIJO_SENAL";

    private readonly List<string> _carpetasTemporales = [];
    private bool _liberada;

    private sealed record ActorHumano(Guid UsuarioId, string NombreUsuario, Guid SesionId);

    [Fact]
    [Trait("Categoria", "Carga")]
    [Trait("Criterio", "SCRUM-26/CA-1")]
    public async Task CincoEscritoresSimultaneos_TreintaMinutos_MantieneP95MenorA500MsYCadenaIntegra()
    {
        Assert.SkipUnless(
            string.Equals(Environment.GetEnvironmentVariable(EnvCargaActiva), "1", StringComparison.Ordinal),
            "Defina SICAFIN_PRUEBA_CARGA=1 para ejecutar la prueba de carga de 30 minutos (SCRUM-26/CA-1).");

        var ct = TestContext.Current.CancellationToken;
        var minutosTexto = Environment.GetEnvironmentVariable(EnvCargaMinutos);
        var duracionMinutos = double.TryParse(minutosTexto, CultureInfo.InvariantCulture, out var parsed) && parsed > 0
            ? parsed
            : 30.0;

        var carpeta = CrearCarpetaTemporal();
        var rutaBase = CrearBaseCifradaConActores(carpeta, "carga-ventanilla.db", CantidadEscritores, out var claveCruda, out var actores);

        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = rutaBase, ClaveBase = claveCruda, Proteccion = ProteccionClave.Ninguna },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var reloj = TimeProvider.System;
        var unidadDeTrabajo = new UnidadDeTrabajo(fabrica, new TraductorErroresRespaldo(), reloj);

        var bloqueoMuestras = new Lock();
        var muestrasEsperaMs = new List<double>(capacity: 4096);
        var midiendo = 0;

        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, meterListener) =>
            {
                if (instrument.Meter.Name == MetricasPersistencia.NombreMedidor
                    && instrument.Name == "sicafin.bd.begin_immediate.espera_ms")
                {
                    meterListener.EnableMeasurementEvents(instrument);
                }
            },
        };
        listener.SetMeasurementEventCallback<double>((_, valor, _, _) =>
        {
            if (Volatile.Read(ref midiendo) == 1)
            {
                lock (bloqueoMuestras)
                {
                    muestrasEsperaMs.Add(valor);
                }
            }
        });
        listener.Start();

        var errores = new ConcurrentQueue<string>();
        long confirmadas = 0;

        using var ctsPlazo = CancellationTokenSource.CreateLinkedTokenSource(ct);
        ctsPlazo.CancelAfter(TimeSpan.FromMinutes(duracionMinutos));

        var inicioCarga = Stopwatch.GetTimestamp();
        Volatile.Write(ref midiendo, 1);

        var tareas = Enumerable.Range(0, CantidadEscritores)
            .Select(indice => Task.Run(async () =>
            {
                var actor = actores[indice];
                using var ambito = SesionActual.Establecer(actor.UsuarioId, actor.NombreUsuario, actor.SesionId, ["CAJERO"]);
                var secuencia = 0L;

                while (!ctsPlazo.IsCancellationRequested)
                {
                    secuencia++;
                    var comandoId = Guid.CreateVersion7();
                    var archivoId = Guid.CreateVersion7();
                    var huella = Convert.ToHexStringLower(SHA256.HashData(archivoId.ToByteArray()));
                    var nombre = $"CARGA-E{indice + 1}-{secuencia}";

                    try
                    {
                        await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
                        await tx.Conexion.ExecuteAsync(
                            new CommandDefinition(
                                """
                                INSERT INTO cmp_archivo_digital (
                                    archivo_id, nombre, tipo_documental, clasificacion, huella,
                                    tamano_bytes, registrado_en, registrado_por, politica_retencion_id
                                ) VALUES (
                                    @archivoId, @nombre, 'EVIDENCIA', 'INTERNA', @huella,
                                    1024, @registradoEn, @registradoPor, @politica
                                );
                                """,
                                new
                                {
                                    archivoId,
                                    nombre,
                                    huella,
                                    registradoEn = reloj.GetUtcNow(),
                                    registradoPor = actor.UsuarioId,
                                    politica = PoliticaRetencionSemilla,
                                },
                                tx.Transaccion,
                                cancellationToken: ct)).ConfigureAwait(false);

                        var resultado = await tx.Confirmar(
                            comandoId,
                            "CargaVentanilla",
                            "cmp_archivo_digital",
                            archivoId.ToString("D"),
                            archivoId,
                            ct).ConfigureAwait(false);

                        if (resultado.EsExito)
                        {
                            Interlocked.Increment(ref confirmadas);
                        }
                        else
                        {
                            errores.Enqueue($"Escritor {indice + 1}: {resultado.Error.Codigo} - {resultado.Error.Mensaje}");
                            break;
                        }
                    }
                    catch (SqliteException ex)
                    {
                        errores.Enqueue($"Escritor {indice + 1}: SQLite {ex.SqliteErrorCode} - {ex.Message}");
                        break;
                    }
                    catch (OperationCanceledException) when (ctsPlazo.IsCancellationRequested && !ct.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        errores.Enqueue($"Escritor {indice + 1}: {ex.GetType().Name} - {ex.Message}");
                        break;
                    }
                }
            }, ct))
            .ToArray();

        await Task.WhenAll(tareas);
        Volatile.Write(ref midiendo, 0);
        var transcurrido = Stopwatch.GetElapsedTime(inicioCarga);

        double[] ordenadas;
        lock (bloqueoMuestras)
        {
            ordenadas = [.. muestrasEsperaMs];
        }

        Array.Sort(ordenadas);
        var p50Ms = Percentil(ordenadas, 0.50);
        var p95Ms = Percentil(ordenadas, 0.95);
        var p99Ms = Percentil(ordenadas, 0.99);
        var maxMs = ordenadas.Length > 0 ? ordenadas[^1] : 0;

        var resumen = string.Create(
            CultureInfo.InvariantCulture,
            $"[SCRUM-26/CA-1] Escritores={CantidadEscritores} | Duracion={transcurrido.TotalSeconds:F1}s | Confirmadas={confirmadas} | Muestras={ordenadas.Length} | p50={p50Ms:F2}ms | p95={p95Ms:F2}ms | p99={p99Ms:F2}ms | max={maxMs:F2}ms | Errores={errores.Count}");
        TestContext.Current.TestOutputHelper?.WriteLine(resumen);
        Console.WriteLine(resumen);

        Assert.True(errores.IsEmpty, "Se produjeron errores de concurrencia o bloqueo: " + string.Join(" | ", errores));
        Assert.True(confirmadas > 0, "Debe confirmarse al menos una transacción durante la carga.");
        Assert.NotEmpty(ordenadas);
        Assert.True(p95Ms < 500.0, $"La espera p95 de BEGIN IMMEDIATE fue {p95Ms:F2} ms y superó el umbral de 500 ms.");

        await using var verificacion = fabrica.Abrir();
        var filasArchivos = await verificacion.ExecuteScalarAsync<long>(
            new CommandDefinition("SELECT count(*) FROM cmp_archivo_digital WHERE nombre LIKE 'CARGA-%';", cancellationToken: ct));
        var filasComandos = await verificacion.ExecuteScalarAsync<long>(
            new CommandDefinition("SELECT count(*) FROM aud_comando_procesado WHERE operacion = 'CargaVentanilla';", cancellationToken: ct));
        var eventosBitacora = await verificacion.ExecuteScalarAsync<long>(
            new CommandDefinition("SELECT count(*) FROM aud_bitacora_auditoria WHERE tabla = 'cmp_archivo_digital';", cancellationToken: ct));
        var cadenaRota = await verificacion.ExecuteScalarAsync<long>(
            new CommandDefinition("SELECT count(*) FROM v_aud_cadena_rota;", cancellationToken: ct));
        var integridad = await verificacion.ExecuteScalarAsync<string>(
            new CommandDefinition("PRAGMA integrity_check;", cancellationToken: ct));

        Assert.Equal(confirmadas, filasArchivos);
        Assert.Equal(confirmadas, filasComandos);
        Assert.Equal(confirmadas, eventosBitacora);
        Assert.Equal(0L, cadenaRota);
        Assert.Equal("ok", integridad);
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-26/CA-2")]
    public async Task ApagadoBruscoDuranteEscritura_DejaBaseIntegraYSinRastroDeTransaccion()
    {
        var ct = TestContext.Current.CancellationToken;
        var carpeta = CrearCarpetaTemporal();
        var rutaBase = CrearBaseCifradaConActores(carpeta, "apagado-brusco.db", 1, out var claveCruda, out var actores);
        var actor = actores[0];

        var carpetaSenal = Path.Combine(carpeta, "senal");
        Directory.CreateDirectory(carpetaSenal);
        var rutaSenal = Path.Combine(carpetaSenal, "listo.txt");

        var tcsListo = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var observador = new FileSystemWatcher(carpetaSenal, "listo.txt")
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.CreationTime | NotifyFilters.LastWrite,
        };
        observador.Created += (_, _) => tcsListo.TrySetResult(true);
        observador.Changed += (_, _) => tcsListo.TrySetResult(true);
        observador.Renamed += (_, _) => tcsListo.TrySetResult(true);
        observador.EnableRaisingEvents = true;

        var rutaDllPruebas = typeof(VentanillaConcurrentePruebas).Assembly.Location;
        var inicio = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        inicio.ArgumentList.Add("exec");
        inicio.ArgumentList.Add(rutaDllPruebas);
        inicio.ArgumentList.Add("-method");
        inicio.ArgumentList.Add("SICAFIN.Pruebas.Carga.VentanillaConcurrentePruebas.ProcesoHijoEscrituraSinConfirmar");

        inicio.Environment[EnvHijoBase] = rutaBase;
        inicio.Environment[EnvHijoClave] = claveCruda;
        inicio.Environment[EnvHijoUsuario] = actor.UsuarioId.ToString("D");
        inicio.Environment[EnvHijoSesion] = actor.SesionId.ToString("D");
        inicio.Environment[EnvHijoSenal] = rutaSenal;

        using var proceso = Process.Start(inicio)
            ?? throw new InvalidOperationException("No se pudo iniciar el proceso hijo de prueba.");

        var tareaStdout = proceso.StandardOutput.ReadToEndAsync(ct);
        var tareaStderr = proceso.StandardError.ReadToEndAsync(ct);

        try
        {
            if (File.Exists(rutaSenal))
            {
                tcsListo.TrySetResult(true);
            }

            var tareaSalida = proceso.WaitForExitAsync(ct);
            var completada = await Task.WhenAny(tcsListo.Task, tareaSalida).WaitAsync(TimeSpan.FromSeconds(30), ct);
            if (!ReferenceEquals(completada, tcsListo.Task) && !File.Exists(rutaSenal))
            {
                var stdout = await tareaStdout;
                var stderr = await tareaStderr;
                Assert.Fail($"El proceso hijo terminó prematuramente (código {proceso.ExitCode}).\nSTDOUT:\n{stdout}\nSTDERR:\n{stderr}");
            }

            Assert.False(proceso.HasExited, "El proceso hijo debía permanecer bloqueado antes del COMMIT.");
        }
        finally
        {
            if (!proceso.HasExited)
            {
                proceso.Kill(entireProcessTree: true);
            }

            await proceso.WaitForExitAsync(ct);
        }

        var senal = LeerSenalHijo(await File.ReadAllTextAsync(rutaSenal, ct));
        var archivoIdInterrumpido = Guid.ParseExact(senal["archivoId"], "D");
        var filasVolcadas = long.Parse(senal["filas"], CultureInfo.InvariantCulture);
        var walInicial = long.Parse(senal["walInicial"], CultureInfo.InvariantCulture);
        var walAntesDelCorte = long.Parse(senal["walActual"], CultureInfo.InvariantCulture);

        Assert.Equal(FilasVolcadoWalCa2, filasVolcadas);
        Assert.True(
            walAntesDelCorte > walInicial && walAntesDelCorte > 0,
            $"Las páginas sin confirmar debían crecer el archivo -wal antes del corte (inicial={walInicial}, antesDelCorte={walAntesDelCorte}).");
        TestContext.Current.TestOutputHelper?.WriteLine(
            $"[SCRUM-26/CA-2] Filas sin confirmar={filasVolcadas} | WAL inicial={walInicial} B | WAL antes de Process.Kill={walAntesDelCorte} B");

        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = rutaBase, ClaveBase = claveCruda, Proteccion = ProteccionClave.Ninguna },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        await using (var conexion = fabrica.Abrir())
        {
            var integridad = await conexion.ExecuteScalarAsync<string>(
                new CommandDefinition("PRAGMA integrity_check;", cancellationToken: ct));
            var filasTotales = await conexion.ExecuteScalarAsync<long>(
                new CommandDefinition("SELECT count(*) FROM cmp_archivo_digital;", cancellationToken: ct));
            var filaInterrumpida = await conexion.ExecuteScalarAsync<long>(
                new CommandDefinition("SELECT count(*) FROM cmp_archivo_digital WHERE archivo_id = @id;", new { id = archivoIdInterrumpido }, cancellationToken: ct));
            var eventosBitacora = await conexion.ExecuteScalarAsync<long>(
                new CommandDefinition("SELECT count(*) FROM aud_bitacora_auditoria WHERE tabla = 'cmp_archivo_digital';", cancellationToken: ct));
            var cadenaRota = await conexion.ExecuteScalarAsync<long>(
                new CommandDefinition("SELECT count(*) FROM v_aud_cadena_rota;", cancellationToken: ct));

            Assert.Equal("ok", integridad);
            Assert.Equal(0L, filasTotales);
            Assert.Equal(0L, filaInterrumpida);
            Assert.Equal(0L, eventosBitacora);
            Assert.Equal(0L, cadenaRota);
        }

        // Comprobar además que el WAL quedó despejado permitiendo escribir de inmediato.
        var uow = new UnidadDeTrabajo(fabrica, new TraductorErroresRespaldo(), TimeProvider.System);
        using var ambito = SesionActual.Establecer(actor.UsuarioId, actor.NombreUsuario, actor.SesionId, ["CAJERO"]);
        var posteriorId = Guid.CreateVersion7();
        await using (var tx = await uow.Iniciar(ct))
        {
            await tx.Conexion.ExecuteAsync(
                new CommandDefinition(
                    """
                    INSERT INTO cmp_archivo_digital (
                        archivo_id, nombre, tipo_documental, clasificacion, huella,
                        tamano_bytes, registrado_en, registrado_por, politica_retencion_id
                    ) VALUES (
                        @archivoId, 'POST-RECUPERACION', 'EVIDENCIA', 'INTERNA', @huella,
                        512, @registradoEn, @registradoPor, @politica
                    );
                    """,
                    new
                    {
                        archivoId = posteriorId,
                        huella = Convert.ToHexStringLower(SHA256.HashData(posteriorId.ToByteArray())),
                        registradoEn = TimeProvider.System.GetUtcNow(),
                        registradoPor = actor.UsuarioId,
                        politica = PoliticaRetencionSemilla,
                    },
                    tx.Transaccion,
                    cancellationToken: ct));

            var confirmado = await tx.Confirmar(
                Guid.CreateVersion7(),
                "RecuperacionApagadoBrusco",
                "cmp_archivo_digital",
                posteriorId.ToString("D"),
                posteriorId,
                ct);
            Assert.True(confirmado.EsExito);
        }

        await using var verificacionFinal = fabrica.Abrir();
        Assert.Equal(1L, await verificacionFinal.ExecuteScalarAsync<long>("SELECT count(*) FROM cmp_archivo_digital;"));
        Assert.Equal(0L, await verificacionFinal.ExecuteScalarAsync<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-26/CA-2")]
    public async Task ProcesoHijoEscrituraSinConfirmar()
    {
        var rutaBase = Environment.GetEnvironmentVariable(EnvHijoBase);
        if (string.IsNullOrWhiteSpace(rutaBase))
        {
            Assert.Skip("Solo se ejecuta como proceso hijo de CA-2.");
        }

        var claveCruda = Environment.GetEnvironmentVariable(EnvHijoClave)
            ?? throw new InvalidOperationException("Falta SICAFIN_PRUEBA_HIJO_CLAVE.");
        var usuarioId = Guid.ParseExact(
            Environment.GetEnvironmentVariable(EnvHijoUsuario) ?? throw new InvalidOperationException("Falta SICAFIN_PRUEBA_HIJO_USUARIO."),
            "D");
        var sesionId = Guid.ParseExact(
            Environment.GetEnvironmentVariable(EnvHijoSesion) ?? throw new InvalidOperationException("Falta SICAFIN_PRUEBA_HIJO_SESION."),
            "D");
        var rutaSenal = Environment.GetEnvironmentVariable(EnvHijoSenal)
            ?? throw new InvalidOperationException("Falta SICAFIN_PRUEBA_HIJO_SENAL.");

        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = rutaBase, ClaveBase = claveCruda, Proteccion = ProteccionClave.Ninguna },
            SesionActual.ObtenerSesionSql);
        if (fabrica.VerificarArranque().Estado != EstadoArranque.Operativo)
        {
            throw new InvalidOperationException("La base cifrada no está operativa en el proceso hijo.");
        }

        var rutaWal = rutaBase + "-wal";
        var tamanoWalInicial = ObtenerTamanoArchivo(rutaWal);

        var ct = TestContext.Current.CancellationToken;
        var uow = new UnidadDeTrabajo(fabrica, new TraductorErroresRespaldo(), TimeProvider.System);
        using var ambito = SesionActual.Establecer(usuarioId, "cajero.hijo", sesionId, ["CAJERO"]);

        var tx = await uow.Iniciar(ct);

        // Reduce la caché de páginas de esta conexión a 1 página para forzar el volcado de páginas
        // sucias sin confirmar al archivo -wal antes del corte brusco.
        await tx.Conexion.ExecuteAsync(
            new CommandDefinition("PRAGMA cache_size = 1;", transaction: tx.Transaccion, cancellationToken: ct));

        Guid primerArchivoId = default;
        var rellenoNombre = new string('W', 150);
        for (var i = 0; i < FilasVolcadoWalCa2; i++)
        {
            var archivoId = Guid.CreateVersion7();
            if (i == 0)
            {
                primerArchivoId = archivoId;
            }

            await tx.Conexion.ExecuteAsync(
                new CommandDefinition(
                    """
                    INSERT INTO cmp_archivo_digital (
                        archivo_id, nombre, tipo_documental, clasificacion, huella,
                        tamano_bytes, registrado_en, registrado_por, politica_retencion_id
                    ) VALUES (
                        @archivoId, @nombre, 'EVIDENCIA', 'INTERNA', @huella,
                        4096, @registradoEn, @registradoPor, @politica
                    );
                    """,
                    new
                    {
                        archivoId,
                        nombre = string.Create(CultureInfo.InvariantCulture, $"TX-INTERRUMPIDA-{i:000}-{rellenoNombre}"),
                        huella = Convert.ToHexStringLower(SHA256.HashData(archivoId.ToByteArray())),
                        registradoEn = TimeProvider.System.GetUtcNow(),
                        registradoPor = usuarioId,
                        politica = PoliticaRetencionSemilla,
                    },
                    tx.Transaccion,
                    cancellationToken: ct));
        }

        // Confirma que las escrituras y sus eventos de bitácora existen dentro de la transacción
        // y que las páginas sin confirmar ya crecieron físicamente el archivo -wal.
        var visiblesEnTx = await tx.Conexion.ExecuteScalarAsync<long>(
            new CommandDefinition("SELECT count(*) FROM cmp_archivo_digital;", transaction: tx.Transaccion, cancellationToken: ct));
        if (visiblesEnTx != FilasVolcadoWalCa2)
        {
            throw new InvalidOperationException(
                $"Las inserciones no se reflejaron en la transacción abierta (esperadas={FilasVolcadoWalCa2}, reales={visiblesEnTx}).");
        }

        var tamanoWalActual = ObtenerTamanoArchivo(rutaWal);
        if (tamanoWalActual <= tamanoWalInicial)
        {
            throw new InvalidOperationException(
                $"El archivo -wal no creció tras forzar el volcado de páginas sin confirmar (inicial={tamanoWalInicial}, actual={tamanoWalActual}).");
        }

        var contenidoSenal = string.Create(
            CultureInfo.InvariantCulture,
            $"archivoId={primerArchivoId:D}\nfilas={FilasVolcadoWalCa2}\nwalInicial={tamanoWalInicial}\nwalActual={tamanoWalActual}\n");
        var rutaTemporal = rutaSenal + ".tmp";
        await File.WriteAllTextAsync(rutaTemporal, contenidoSenal, ct);
        File.Move(rutaTemporal, rutaSenal, overwrite: true);

        // Permanece bloqueado manteniendo BEGIN IMMEDIATE abierto hasta que el padre ejecute Process.Kill.
        await Task.Delay(Timeout.InfiniteTimeSpan, ct);
    }

    public void Dispose()
    {
        if (_liberada)
        {
            return;
        }

        foreach (var carpeta in _carpetasTemporales)
        {
            try
            {
                if (Directory.Exists(carpeta))
                {
                    Directory.Delete(carpeta, recursive: true);
                }
            }
            catch (IOException)
            {
                // Archivo WAL liberado de forma asíncrona por el SO; la carpeta está en temp.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        _liberada = true;
    }

    private string CrearCarpetaTemporal()
    {
        var carpeta = Path.Combine(Path.GetTempPath(), "sicafin-scrum26", Guid.CreateVersion7().ToString("N"));
        Directory.CreateDirectory(carpeta);
        _carpetasTemporales.Add(carpeta);
        return carpeta;
    }

    private static string CrearBaseCifradaConActores(
        string carpeta,
        string nombreArchivo,
        int cantidadActores,
        out string claveCruda,
        out ActorHumano[] actores)
    {
        var rutaBase = Path.Combine(carpeta, nombreArchivo);
        claveCruda = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";

        var cadena = new SqliteConnectionStringBuilder(FabricaConexiones.CadenaConexion(rutaBase, claveCruda))
        {
            Mode = SqliteOpenMode.ReadWriteCreate,
        }.ToString();

        using (var conexionCreacion = new SqliteConnection(cadena))
        {
            conexionCreacion.Open();
            FuncionesSql.Registrar(conexionCreacion, () => SesionActual.SesionTecnicaSistemaId);
            EjecutarSql(conexionCreacion, "PRAGMA application_id = 1129463873; PRAGMA foreign_keys = ON;");
            EjecutarSql(conexionCreacion, $"PRAGMA user_version = {FabricaConexiones.VersionEsquemaActual.ToString(CultureInfo.InvariantCulture)};");

            using (var txSchema = conexionCreacion.BeginTransaction(deferred: false))
            using (var cmdSchema = conexionCreacion.CreateCommand())
            {
                cmdSchema.Transaction = txSchema;
                cmdSchema.CommandText = File.ReadAllText(RutasRepositorio.Ruta("03_datos", "modelo-fisico-sqlite", "schema_completo.sql"));
                cmdSchema.ExecuteNonQuery();
                txSchema.Commit();
            }

            EjecutarSql(conexionCreacion, File.ReadAllText(RutasRepositorio.Ruta("03_datos", "modelo-fisico-sqlite", "05_semilla.sql")));
            EjecutarSql(conexionCreacion, "PRAGMA auto_vacuum = INCREMENTAL;");
            EjecutarSql(conexionCreacion, "VACUUM;");
            EjecutarSql(conexionCreacion, "PRAGMA journal_mode = WAL;");
        }

        Assert.False(VerificacionArranque.CabeceraEsTextoPlano(rutaBase), "La base de prueba de SCRUM-26 debe quedar cifrada.");

        var fabricaSiembra = new FabricaConexiones(
            new OpcionesConexion { RutaBase = rutaBase, ClaveBase = claveCruda, Proteccion = ProteccionClave.Ninguna },
            () => SesionActual.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabricaSiembra.VerificarArranque().Estado);

        ManejadoresDeTipo.Registrar();
        actores = new ActorHumano[cantidadActores];

        using var conexion = fabricaSiembra.Abrir();
        using var tx = conexion.BeginTransaction(deferred: false);
        for (var i = 0; i < cantidadActores; i++)
        {
            var personaId = Guid.CreateVersion7();
            var usuarioId = Guid.CreateVersion7();
            var sesionId = Guid.CreateVersion7();
            var nombreUsuario = string.Create(CultureInfo.InvariantCulture, $"cajero.carga.{i + 1}");
            var cedula = string.Create(CultureInfo.InvariantCulture, $"0900000{i + 1:000}");
            var huellaToken = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco());

            conexion.Execute(
                """
                INSERT INTO per_persona (
                    persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                    fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                    actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
                ) VALUES (
                    @personaId, 'N', 'C', @cedula, @nombres, 'Ventanilla',
                    '1990-01-15', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                    'EMPLEADO', 'SERVICIOS', 85000, 0, '2026-11-25T10:00:00.000Z'
                );
                INSERT INTO aud_usuario (
                    usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
                ) VALUES (
                    @usuarioId, @personaId, @nombreUsuario,
                    '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',
                    0, 'ACTIVO', '2026-01-01'
                );
                INSERT INTO aud_sesion_usuario (
                    sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token
                ) VALUES (
                    @sesionId, @usuarioId, '2026-11-25T10:00:00.000Z', '192.168.1.50', @dispositivo, 'EXITO', @huellaToken
                );
                """,
                new
                {
                    personaId,
                    cedula,
                    nombres = string.Create(CultureInfo.InvariantCulture, $"Operador {i + 1}"),
                    usuarioId,
                    nombreUsuario,
                    sesionId,
                    dispositivo = string.Create(CultureInfo.InvariantCulture, $"Ventanilla-{i + 1}"),
                    huellaToken,
                },
                tx);

            actores[i] = new ActorHumano(usuarioId, nombreUsuario, sesionId);
        }

        tx.Commit();
        return rutaBase;
    }

    private static double Percentil(double[] valoresOrdenados, double fraccion)
    {
        if (valoresOrdenados.Length == 0)
        {
            return 0;
        }

        var indice = (int)Math.Ceiling(valoresOrdenados.Length * fraccion) - 1;
        return valoresOrdenados[Math.Clamp(indice, 0, valoresOrdenados.Length - 1)];
    }

    private static long ObtenerTamanoArchivo(string ruta)
    {
        if (!File.Exists(ruta))
        {
            return 0L;
        }

        using var flujo = new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return flujo.Length;
    }

    private static Dictionary<string, string> LeerSenalHijo(string contenido)
    {
        var datos = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var linea in contenido.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var separador = linea.IndexOf('=', StringComparison.Ordinal);
            if (separador > 0)
            {
                datos[linea[..separador]] = linea[(separador + 1)..];
            }
        }

        return datos;
    }

    private static void EjecutarSql(SqliteConnection conexion, string sql)
    {
        using var cmd = conexion.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
}
