using System.Globalization;
using Microsoft.Data.Sqlite;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.Comun;

using SICAFIN.Infraestructura.Datos.Conexion;

namespace SICAFIN.Infraestructura.Operacion;

/// <summary>
/// Consultor y ejecutor incremental de migraciones físicas de SQLite3MC fijando
/// <c>PRAGMA user_version</c>.
/// </summary>
public sealed class ActualizadorBase : IActualizadorBase
{
    private readonly FabricaConexiones _fabrica;
    private readonly IRespaldoBase? _respaldo;
    private readonly IReadOnlyDictionary<int, string> _scriptsPorVersion;

    /// <summary>Crea el actualizador sin scripts externos adicionales.</summary>
    /// <param name="fabrica">Fábrica de conexiones con soporte de administración técnica.</param>
    public ActualizadorBase(FabricaConexiones fabrica)
        : this(fabrica, MigracionesIncluidas(), null)
    {
    }

    /// <summary>Crea el actualizador con comprobación de respaldo vigente.</summary>
    public ActualizadorBase(FabricaConexiones fabrica, IRespaldoBase respaldo)
        : this(fabrica, MigracionesIncluidas(), respaldo ?? throw new ArgumentNullException(nameof(respaldo)))
    {
    }

    private static Dictionary<int, string> MigracionesIncluidas()
    {
        return new Dictionary<int, string>
        {
            [5] = LeerRecurso("SICAFIN.Migraciones.ContratosAhorro.sql"),
            [6] = LeerRecurso("SICAFIN.Migraciones.PagosMultifuente.sql"),
            [7] = LeerRecurso("SICAFIN.Migraciones.AportacionesPatrimoniales.sql"),
            [8] = LeerRecurso("SICAFIN.Migraciones.FondosYRecaudacion.sql"),
            [9] = LeerRecurso("SICAFIN.Migraciones.MedidaAlivioTerritorioAmbito.sql"),
            [10] = LeerRecurso("SICAFIN.Migraciones.MatrizContableComponentesRecaudacion.sql"),
            [11] = LeerRecurso("SICAFIN.Migraciones.TriggersAuditoriaAportacionesFondosRecaudacion.sql"),
            [12] = LeerRecurso("SICAFIN.Migraciones.CapacidadesInstitucionales.sql"),
            [13] = LeerRecurso("SICAFIN.Migraciones.AutorizacionesExternasYHistorialAuditoria.sql"),
            [14] = LeerRecurso("SICAFIN.Migraciones.ParametrosPoliticasYDocumentos.sql"),
            [15] = LeerRecurso("SICAFIN.Migraciones.DesacopleCreditoPoliticaYAuditoria.sql"),
            [16] = LeerRecurso("SICAFIN.Migraciones.ConsolidarXorYAuditoriaSolicitudCredito.sql"),
            [17] = LeerRecurso("SICAFIN.Migraciones.RemediacionOla1IntegridadYSemilla.sql"),
        };
    }

    private static string LeerRecurso(string nombre)
    {
        using var recurso = typeof(ActualizadorBase).Assembly.GetManifestResourceStream(nombre)
            ?? throw new InvalidOperationException($"Falta la migración embebida {nombre}.");
        using var lector = new StreamReader(recurso);
        return lector.ReadToEnd();
    }

    public static ActualizadorBase ConMigracionesIncluidas(FabricaConexiones fabrica,
        IReadOnlyDictionary<int, string> adicionales, IRespaldoBase respaldo)
    {
        var scripts = MigracionesIncluidas();
        foreach (var (version, sql) in adicionales)
        {
            if (!scripts.TryAdd(version, sql))
            {
                throw new InvalidOperationException($"La migración {version} ya forma parte de la aplicación.");
            }
        }

        return new ActualizadorBase(fabrica, scripts, respaldo);
    }

    private ActualizadorBase(FabricaConexiones fabrica, IReadOnlyDictionary<int, string> scriptsPorVersion, IRespaldoBase? respaldo)
    {
        ArgumentNullException.ThrowIfNull(fabrica);
        ArgumentNullException.ThrowIfNull(scriptsPorVersion);
        _fabrica = fabrica;
        _respaldo = respaldo;
        _scriptsPorVersion = scriptsPorVersion;
    }

    /// <summary>
    /// Crea un actualizador con scripts SQL indexados por su versión destino (<c>user_version</c>).
    /// </summary>
    public static ActualizadorBase ConMigraciones(
        FabricaConexiones fabrica,
        IReadOnlyDictionary<int, string> scriptsPorVersion,
        IRespaldoBase? respaldo = null)
    {
        ArgumentNullException.ThrowIfNull(scriptsPorVersion);
        var copia = new Dictionary<int, string>(scriptsPorVersion);
        return new ActualizadorBase(fabrica, copia, respaldo);
    }

    /// <inheritdoc />
    public Task<int> ObtenerVersionActual(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        using var conexion = _fabrica.AbrirAdministracionTecnica();
        var version = VerificacionArranque.ObtenerVersionEsquema(conexion);
        return Task.FromResult(version);
    }

    /// <summary>Resultado desacoplado de migración para la capa de servicio/CLI.</summary>
    public sealed record ResultadoMigracionBase(
        bool Exito,
        bool AplicoCambios,
        string? RutaRespaldoPrevio = null,
        string? CodigoError = null,
        string? MensajeError = null);

    /// <summary>
    /// Genera automáticamente un respaldo cifrado verificado previo y ejecuta <see cref="AplicarMigraciones"/>
    /// sin exponer tipos de dominio a la capa Servicio.
    /// </summary>
    public static async Task<ResultadoMigracionBase> MigrarConRespaldoPrevioParaServicio(
        FabricaConexiones fabrica,
        int versionObjetivo,
        string carpetaRespaldos,
        TimeProvider reloj,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(fabrica);
        ArgumentException.ThrowIfNullOrWhiteSpace(carpetaRespaldos);
        ArgumentNullException.ThrowIfNull(reloj);

        var respaldo = new RespaldoBase(fabrica, reloj);
        var actualizador = new ActualizadorBase(fabrica, respaldo);
        var versionActual = await actualizador.ObtenerVersionActual(ct).ConfigureAwait(false);
        if (versionActual >= versionObjetivo)
        {
            return new ResultadoMigracionBase(true, false);
        }

        var sello = reloj.GetUtcNow().ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        var rutaRespaldo = Path.Combine(
            Path.GetFullPath(carpetaRespaldos),
            $"pre-migracion-v{versionActual}-a-v{versionObjetivo}-{sello}.db");

        var copia = await respaldo.GenerarCopia(rutaRespaldo, ct).ConfigureAwait(false);
        if (copia.EsFallo)
        {
            return new ResultadoMigracionBase(false, false, null, copia.Error.Codigo, copia.Error.Mensaje);
        }

        var r = await actualizador.AplicarMigraciones(versionObjetivo, ct).ConfigureAwait(false);
        return r.EsExito
            ? new ResultadoMigracionBase(true, r.Valor, copia.Valor.Ruta)
            : new ResultadoMigracionBase(false, false, copia.Valor.Ruta, r.Error.Codigo, r.Error.Mensaje);
    }

    /// <inheritdoc />
    public async Task<Resultado<bool>> AplicarMigraciones(int versionObjetivo, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (versionObjetivo <= 0)
        {
            return
                Error.Funcional("E-OPE-MIGRACION-VERSION", "La versión objetivo de migración debe ser mayor que cero.");
        }

        try
        {
            int versionObservada;
            using (var lectura = _fabrica.AbrirAdministracionTecnica())
            {
                versionObservada = VerificacionArranque.ObtenerVersionEsquema(lectura);
            }

            for (var version = versionObservada + 1; version <= versionObjetivo; version++)
            {
                if (!_scriptsPorVersion.TryGetValue(version, out var sql) || string.IsNullOrWhiteSpace(sql))
                {
                    return Error.Funcional(
                        "E-OPE-MIGRACION-FALTA",
                        $"No existe un script de migración para la versión {version}.");
                }
            }

            using (var exclusion = versionObservada >= versionObjetivo
                ? _fabrica.AdquirirExclusionCompartida()
                : _fabrica.AdquirirExclusionMantenimiento())
            {
                using var conexion = _fabrica.AbrirDuranteExclusion(exclusion);
                var versionActual = VerificacionArranque.ObtenerVersionEsquema(conexion);

                if (versionActual > versionObjetivo)
                {
                    return
                        Error.Funcional(
                            "E-OPE-MIGRACION-RETROCESO",
                            $"La base tiene la versión {versionActual}, superior a la versión objetivo {versionObjetivo}.");
                }

                var requiereMigracion = versionActual < versionObjetivo;
                if (requiereMigracion)
                {
                    if (!exclusion.EsExclusiva)
                    {
                        return Error.Tecnico("E-OPE-MIGRACION-CONCURRENCIA", "La versión cambió durante la verificación; vuelva a intentar la migración.");
                    }

                    for (var version = versionActual + 1; version <= versionObjetivo; version++)
                    {
                        if (!_scriptsPorVersion.TryGetValue(version, out var sql) || string.IsNullOrWhiteSpace(sql))
                        {
                            return
                                Error.Funcional(
                                    "E-OPE-MIGRACION-FALTA",
                                    $"No existe un script de migración para la versión {version}.");
                        }
                    }

                    if (_respaldo is null || !await _respaldo.HayRespaldoVigente(ct).ConfigureAwait(false))
                    {
                        return Error.Funcional(
                            "E-OPE-MIGRACION-RESPALDO",
                            "Genere un respaldo cifrado verificado vigente antes de actualizar la base.");
                    }

                    try
                    {
                        _fabrica.VaciarWalSiExiste(exclusion);
                    }
                    catch (ErrorConexion)
                    {
                        return Error.Tecnico(
                            "E-OPE-MIGRACION-WAL-OCUPADO",
                            "No se pudo vaciar el registro WAL antes de migrar; detenga las operaciones activas.");
                    }

                    // PRAGMA foreign_keys = OFF debe ejecutarse FUERA de la transacción DDL.
                    Ejecutar(conexion, "PRAGMA foreign_keys = OFF;");
                }

                try
                {
                    using var transaccion = conexion.BeginTransaction(deferred: false);
                    if (requiereMigracion)
                    {
                        for (var version = versionActual + 1; version <= versionObjetivo; version++)
                        {
                            ct.ThrowIfCancellationRequested();
                            var sql = _scriptsPorVersion[version];
                            using (var comandoScript = conexion.CreateCommand())
                            {
                                comandoScript.Transaction = transaccion;
                                comandoScript.CommandText = sql;
                                comandoScript.ExecuteNonQuery();
                            }

                            using var comandoVersion = conexion.CreateCommand();
                            comandoVersion.Transaction = transaccion;
                            comandoVersion.CommandText = $"PRAGMA user_version = {version.ToString(CultureInfo.InvariantCulture)};";
                            comandoVersion.ExecuteNonQuery();
                        }
                    }

                    using (var comandoVersionValidada = conexion.CreateCommand())
                    {
                        comandoVersionValidada.Transaction = transaccion;
                        comandoVersionValidada.CommandText = "PRAGMA user_version;";
                        if (Convert.ToInt32(comandoVersionValidada.ExecuteScalar(), CultureInfo.InvariantCulture) != versionObjetivo)
                        {
                            return
                                Error.Tecnico(
                                    "E-OPE-MIGRACION-VERSION",
                                    "La versión de esquema no coincide con la versión objetivo dentro de la transacción.");
                        }
                    }

                    if (TieneErroresLlaveForanea(conexion, transaccion))
                    {
                        return
                            Error.Tecnico("E-OPE-MIGRACION-FK", "La migración dejó inconsistencias en llaves foráneas (PRAGMA foreign_key_check).");
                    }

                    using (var comandoIntegridad = conexion.CreateCommand())
                    {
                        comandoIntegridad.Transaction = transaccion;
                        comandoIntegridad.CommandText = "PRAGMA integrity_check;";
                        using var lector = comandoIntegridad.ExecuteReader();
                        if (!lector.Read() || !string.Equals(lector.GetString(0), "ok", StringComparison.OrdinalIgnoreCase))
                        {
                            return
                                Error.Tecnico("E-OPE-MIGRACION-INTEGRIDAD", "La base no superó PRAGMA integrity_check tras la migración.");
                        }
                    }

                    if (TieneCadenaBitacoraRota(conexion, transaccion))
                    {
                        return
                            Error.Tecnico("E-OPE-MIGRACION-BITACORA", "La cadena de bitácora presenta inconsistencias tras la migración.");
                    }

                    transaccion.Commit();
                }
                finally
                {
                    if (requiereMigracion)
                    {
                        Ejecutar(conexion, "PRAGMA foreign_keys = ON;");
                    }
                }
            }

            var arranque = _fabrica.VerificarArranque();
            if (arranque.Estado == EstadoArranque.Fallido)
            {
                var detalle = string.Join(" ", arranque.Fallas);
                return Error.Tecnico(
                    "E-OPE-MIGRACION-VALIDACION",
                    string.IsNullOrWhiteSpace(detalle)
                        ? "La verificación posterior a la migración falló."
                        : detalle);
            }

            if (arranque.Estado == EstadoArranque.Restringido
                && versionObjetivo >= _fabrica.Opciones.VersionEsquemaEsperada)
            {
                return Error.Tecnico(
                    "E-OPE-MIGRACION-VALIDACION",
                    "La base permaneció en estado restringido tras migrar a la versión esperada.");
            }

            return Resultado<bool>.Exito(true);
        }
        catch (ErrorConexion error)
        {
            return Error.Tecnico("E-OPE-MIGRACION-CONEXION", error.Message);
        }
        catch (SqliteException error) when (error.SqliteErrorCode == 19 &&
            error.Message.Contains("contrato_unico_y_conciliado", StringComparison.Ordinal))
        {
            return Error.Funcional("E-OPE-MIGRACION-CONTRATO",
                "Hay cuentas sin una asociación única o con saldos sin conciliar. Revise el diario antes de migrar.");
        }
        catch (SqliteException error)
        {
            return
                Error.Tecnico("E-OPE-MIGRACION-MOTOR", $"No se pudo aplicar la migración (SQLite Error {error.SqliteErrorCode}).");
        }
    }
    private static void Ejecutar(SqliteConnection conexion, string sql)
    {
        using var comando = conexion.CreateCommand();
        comando.CommandText = sql;
        comando.ExecuteNonQuery();
    }

    private static bool TieneErroresLlaveForanea(SqliteConnection conexion, SqliteTransaction transaccion)
    {
        using var comando = conexion.CreateCommand();
        comando.Transaction = transaccion;
        comando.CommandText = "PRAGMA foreign_key_check;";
        using var lector = comando.ExecuteReader();
        return lector.Read();
    }

    private static bool TieneCadenaBitacoraRota(SqliteConnection conexion, SqliteTransaction transaccion)
    {
        using var comandoExiste = conexion.CreateCommand();
        comandoExiste.Transaction = transaccion;
        comandoExiste.CommandText = "SELECT count(*) FROM sqlite_master WHERE type = 'view' AND name = 'v_aud_cadena_rota';";
        var existe = Convert.ToInt64(comandoExiste.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
        if (!existe)
        {
            return false;
        }

        using var comandoRota = conexion.CreateCommand();
        comandoRota.Transaction = transaccion;
        comandoRota.CommandText = "SELECT count(*) FROM v_aud_cadena_rota;";
        return Convert.ToInt64(comandoRota.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
    }
}
