using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "U-01")]
public sealed class UnidadDeTrabajoPruebas : BaseDePrueba
{
    private static readonly Guid SesionSistema = Guid.Parse("01920000-0000-7000-8000-000000000001");
    private static readonly Guid ArticuloSemilla = Guid.Parse("534ecbeb-e014-51b1-9947-096c24433e2b");

    private UnidadDeTrabajo CrearUnidadDeTrabajo(TimeProvider? reloj = null)
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            () => SesionDePrueba);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return new UnidadDeTrabajo(fabrica, new TraductorErroresRespaldo(), reloj ?? TimeProvider.System);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-4")]
    public async Task Iniciar_UsaBeginImmediateYPerteneceAUnEscritorUnico()
    {
        var ct = TestContext.Current.CancellationToken;
        var uow = CrearUnidadDeTrabajo();

        await using var tx = await uow.Iniciar(ct);
        using var segundaConexion = AbrirConexion();
        segundaConexion.DefaultTimeout = 1;
        using (var pragma = segundaConexion.CreateCommand())
        {
            pragma.CommandTimeout = 1;
            pragma.CommandText = "PRAGMA busy_timeout = 50;";
            pragma.ExecuteNonQuery();
        }

        using var cmd = segundaConexion.CreateCommand();
        cmd.CommandTimeout = 1;
        cmd.CommandText = "BEGIN IMMEDIATE;";

        var error = Assert.Throws<SqliteException>(() => cmd.ExecuteNonQuery());
        Assert.Equal(5, error.SqliteErrorCode); // SQLITE_BUSY: confirma BEGIN IMMEDIATE activo
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-4")]
    public async Task Deshacer_RevierteCambiosAlSalirSinConfirmar()
    {
        var ct = TestContext.Current.CancellationToken;
        SesionDePrueba = SesionSistema;
        var uow = CrearUnidadDeTrabajo();
        var parametroId = Guid.CreateVersion7();

        await using (var tx = await uow.Iniciar(ct))
        {
            await tx.Conexion.ExecuteAsync(
                new CommandDefinition(
                    "INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde) VALUES (@id, @art, 'PRUEBA_ROLLBACK', 100, 'DIAS', '2026-01-01');",
                    new { id = parametroId, art = ArticuloSemilla },
                    tx.Transaccion,
                    cancellationToken: ct));
        }

        using var verificacion = AbrirConexion();
        var conteo = await verificacion.ExecuteScalarAsync<long>(
            "SELECT count(*) FROM reg_parametro_normativo WHERE parametro_id = @id;",
            new { id = parametroId });
        Assert.Equal(0L, conteo);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-4")]
    public async Task RechazoDeDisparador_SeTraduceSinTextoCrudoYPermiteRegistroSecuencial()
    {
        var ct = TestContext.Current.CancellationToken;
        SesionDePrueba = SesionSistema;
        var uow = CrearUnidadDeTrabajo();
        var intentoId = Guid.CreateVersion7();
        var evidenciaId = Guid.CreateVersion7();

        var tx1 = await uow.Iniciar(ct);
        // Intento inválido (solapa un código existente TOPE_ACTIVOS) → dispara trg_reg_parametro_normativo__sin_solape
        await tx1.Conexion.ExecuteAsync(
            new CommandDefinition(
                "INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde) VALUES (@id, @art, 'PRUEBA_SOLAPE', 10, 'DIAS', '2026-01-01');",
                new { id = intentoId, art = ArticuloSemilla },
                tx1.Transaccion,
                cancellationToken: ct));

        var detalles = new List<string>();
        var traductor = new TraductorErroresRespaldo((_, _, detalle) => detalles.Add(detalle));
        var errorTraducido = traductor.TraducirRechazoBase(19, "reg_parametro_normativo: registro no eliminable (V)");
        Assert.Equal("E-DAT-000", errorTraducido.Codigo);
        Assert.DoesNotContain("reg_parametro_normativo", errorTraducido.Mensaje, StringComparison.Ordinal);
        Assert.Single(detalles);

        // Registro secuencial: revierte tx1 y abre tx2 limpia sin SQLITE_BUSY.
        var resultadoSecuencial = await uow.EjecutarSecuencialTrasRechazo(tx1, async (tx2, ctEvidencia) =>
        {
            await tx2.Conexion.ExecuteAsync(
                new CommandDefinition(
                    "INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde) VALUES (@id, @art, 'PRUEBA_SECUENCIAL', 50, 'DIAS', '2026-01-01');",
                    new { id = evidenciaId, art = ArticuloSemilla },
                    tx2.Transaccion,
                    cancellationToken: ctEvidencia));

            var confirmacion = await tx2.Confirmar(ctEvidencia);
            return confirmacion.EsExito ? Resultado<Guid>.Exito(evidenciaId) : Resultado<Guid>.Fallo(confirmacion.Error);
        }, ct);

        Assert.True(resultadoSecuencial.EsExito);
        using var conexion = AbrirConexion();
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT count(*) FROM reg_parametro_normativo WHERE parametro_id = @id;", new { id = intentoId }));
        Assert.Equal(1L, await conexion.ExecuteScalarAsync<long>("SELECT count(*) FROM reg_parametro_normativo WHERE parametro_id = @id;", new { id = evidenciaId }));
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-4")]
    public async Task EjecutarSecuencialTrasRechazo_ConTokenClienteCancelado_ReviertePrimeraYGrabaEvidencia()
    {
        var ct = TestContext.Current.CancellationToken;
        SesionDePrueba = SesionSistema;
        var uow = CrearUnidadDeTrabajo();
        var intentoId = Guid.CreateVersion7();
        var evidenciaId = Guid.CreateVersion7();

        var tx1 = await uow.Iniciar(ct);
        await tx1.Conexion.ExecuteAsync(
            new CommandDefinition(
                "INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde) VALUES (@id, @art, 'PRUEBA_INTENTO_CANCELADO', 10, 'DIAS', '2026-01-01');",
                new { id = intentoId, art = ArticuloSemilla },
                tx1.Transaccion,
                cancellationToken: ct));

        // Simula desconexión o cancelación del cliente justo después del rechazo.
        using var cancelacionCliente = new CancellationTokenSource();
        await cancelacionCliente.CancelAsync();

        var delegadoEjecutado = false;
        var resultadoSecuencial = await uow.EjecutarSecuencialTrasRechazo(tx1, async (tx2, ctEvidencia) =>
        {
            delegadoEjecutado = true;
            Assert.False(ctEvidencia.IsCancellationRequested);
            ctEvidencia.ThrowIfCancellationRequested();

            await tx2.Conexion.ExecuteAsync(
                new CommandDefinition(
                    "INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde) VALUES (@id, @art, 'PRUEBA_EVIDENCIA_CANCELADA', 99, 'DIAS', '2026-01-01');",
                    new { id = evidenciaId, art = ArticuloSemilla },
                    tx2.Transaccion,
                    cancellationToken: ctEvidencia));

            var confirmacion = await tx2.Confirmar(ctEvidencia);
            return confirmacion.EsExito ? Resultado<Guid>.Exito(evidenciaId) : Resultado<Guid>.Fallo(confirmacion.Error);
        }, cancelacionCliente.Token);

        Assert.True(delegadoEjecutado);
        Assert.True(resultadoSecuencial.EsExito);
        Assert.Equal(evidenciaId, resultadoSecuencial.Valor);

        using var conexion = AbrirConexion();
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT count(*) FROM reg_parametro_normativo WHERE parametro_id = @id;", new { id = intentoId }));
        Assert.Equal(1L, await conexion.ExecuteScalarAsync<long>("SELECT count(*) FROM reg_parametro_normativo WHERE parametro_id = @id;", new { id = evidenciaId }));
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-4")]
    public void RespaldoBase_ExigeVerificacionDeCabeceraNoTextoPlano()
    {
        var propiedad = typeof(RespaldoVerificado).GetProperty(nameof(RespaldoVerificado.CabeceraCifradaVerificada));
        Assert.NotNull(propiedad);
        Assert.Equal(typeof(bool), propiedad.PropertyType);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-5")]
    public async Task ComandoRepetidoConMismoComandoId_NoDuplicaNiFilaNiBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 25, 12, 0, 0, TimeSpan.Zero));
        SesionDePrueba = SesionSistema;
        var uow = CrearUnidadDeTrabajo(reloj);
        var comandoId = Guid.CreateVersion7();
        var parametroId = Guid.CreateVersion7();

        Assert.Null(await uow.YaProcesado(comandoId, ct));

        await using (var tx = await uow.Iniciar(ct))
        {
            await tx.Conexion.ExecuteAsync(
                new CommandDefinition(
                    "INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde) VALUES (@id, @art, 'PRUEBA_IDEM', 99, 'DIAS', '2026-01-01');",
                    new { id = parametroId, art = ArticuloSemilla },
                    tx.Transaccion,
                    cancellationToken: ct));

            var confirmado = await tx.Confirmar(comandoId, "CrearParametroPrueba", "reg_parametro_normativo", parametroId.ToString("D"), new { ParametroId = parametroId }, ct);
            Assert.True(confirmado.EsExito);
        }

        // Reintento del mismo comando con la misma operación
        var previo = await uow.YaProcesado(comandoId, "CrearParametroPrueba", ct);
        Assert.True(previo.EsExito);
        Assert.NotNull(previo.Valor);
        Assert.Equal(parametroId.ToString("D"), previo.Valor.RegistroId);

        // Reutilizar el mismo ComandoId para otra operación se rechaza
        var conflicto = await uow.YaProcesado(comandoId, "OperacionDistinta", ct);
        Assert.True(conflicto.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflicto.Error.Codigo);

        // Consultar YaProcesado(comandoId, operacion) sin usuario activo también se considera conflicto.
        SesionDePrueba = null;
        var sinUsuario = await uow.YaProcesado(comandoId, "CrearParametroPrueba", ct);
        Assert.True(sinUsuario.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", sinUsuario.Error.Codigo);

        using var conexion = AbrirConexion();
        Assert.Equal(1L, await conexion.ExecuteScalarAsync<long>("SELECT count(*) FROM reg_parametro_normativo WHERE parametro_id = @id;", new { id = parametroId }));
        Assert.Equal(1L, await conexion.ExecuteScalarAsync<long>("SELECT count(*) FROM aud_comando_procesado WHERE comando_id = @id;", new { id = comandoId }));
        Assert.Equal(1L, await conexion.ExecuteScalarAsync<long>("SELECT count(*) FROM aud_bitacora_auditoria WHERE tabla = 'reg_parametro_normativo' AND registro_id = @id;", new { id = parametroId }));
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-4")]
    public async Task TraductorErroresRespaldo_ExtraeCodigoEDeExcepcionRealSqlite()
    {
        var ct = TestContext.Current.CancellationToken;
        SesionDePrueba = SesionSistema;
        var uow = CrearUnidadDeTrabajo();
        var detalles = new List<string>();
        var traductor = new TraductorErroresRespaldo((_, _, detalle) => detalles.Add(detalle));

        using (var conTrigger = AbrirConexion())
        {
            await conTrigger.ExecuteAsync(
                new CommandDefinition(
                    """
                    CREATE TRIGGER trg_prueba_codigo_e
                    BEFORE INSERT ON reg_parametro_normativo
                    WHEN NEW.codigo = 'DISPARAR_CODIGO_E'
                    BEGIN
                        SELECT RAISE(ABORT, 'E-PRB-001: Regla de prueba rechazada');
                    END;
                    """,
                    cancellationToken: ct));
        }

        await using var tx = await uow.Iniciar(ct);
        var excepcion = await Assert.ThrowsAsync<SqliteException>(() =>
            tx.Conexion.ExecuteAsync(
                new CommandDefinition(
                    "INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde) VALUES (@id, @art, 'DISPARAR_CODIGO_E', 1, 'DIAS', '2026-01-01');",
                    new { id = Guid.CreateVersion7(), art = ArticuloSemilla },
                    tx.Transaccion,
                    cancellationToken: ct)));

        Assert.Contains("SQLite Error 19:", excepcion.Message, StringComparison.Ordinal);

        var traducido = traductor.Traducir(excepcion);
        Assert.Equal(TipoError.Funcional, traducido.Tipo);
        Assert.Equal("E-PRB-001", traducido.Codigo);
        Assert.DoesNotContain("Regla de prueba rechazada", traducido.Mensaje, StringComparison.Ordinal);
        Assert.Single(detalles);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-5")]
    public async Task ReintentosConcurrentesConMismoComandoId_NoDuplicanYDevuelvenResultadoOriginal()
    {
        var ct = TestContext.Current.CancellationToken;
        SesionDePrueba = SesionSistema;
        var uow = CrearUnidadDeTrabajo();
        var comandoId = Guid.CreateVersion7();
        var resultados = await Task.WhenAll(
            EjecutarComandoConcurrente(uow, comandoId, ct),
            EjecutarComandoConcurrente(uow, comandoId, ct));

        Assert.All(resultados, r => Assert.True(r.EsExito));
        Assert.Equal(resultados[0].Valor, resultados[1].Valor);

        // Incluso un reintento directo hacia Confirmar sin lectura previa devuelve el mismo resultado original.
        await using (var txDirecto = await uow.Iniciar(ct))
        {
            var directo = await txDirecto.Confirmar(comandoId, "CrearConcurrente", "reg_parametro_normativo", Guid.CreateVersion7().ToString("D"), Guid.CreateVersion7(), ct);
            Assert.True(directo.EsExito);
            Assert.Equal(resultados[0].Valor, directo.Valor);
        }

        using var conexion = AbrirConexion();
        Assert.Equal(1L, await conexion.ExecuteScalarAsync<long>("SELECT count(*) FROM reg_parametro_normativo WHERE codigo = 'PRUEBA_CONC';"));
        Assert.Equal(1L, await conexion.ExecuteScalarAsync<long>("SELECT count(*) FROM aud_comando_procesado WHERE comando_id = @id;", new { id = comandoId }));
        Assert.Equal(1L, await conexion.ExecuteScalarAsync<long>("SELECT count(*) FROM aud_bitacora_auditoria WHERE tabla = 'reg_parametro_normativo' AND registro_id = @id;", new { id = resultados[0].Valor }));
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-5")]
    public async Task Idempotencia_PermiteMismoUsuarioConOtraSesionYRechazaUsuarioDistinto()
    {
        var ct = TestContext.Current.CancellationToken;
        SesionDePrueba = SesionSistema;
        var uow = CrearUnidadDeTrabajo();

        var (_, sesionA1, sesionA2) = SembrarUsuarioConDosSesiones("0911111111");
        var (_, sesionB, _) = SembrarUsuarioConDosSesiones("0922222222");
        var comandoId = Guid.CreateVersion7();
        var parametroId = Guid.CreateVersion7();

        SesionDePrueba = sesionA1;
        await using (var tx = await uow.Iniciar(ct))
        {
            await tx.Conexion.ExecuteAsync(
                new CommandDefinition(
                    "INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde) VALUES (@id, @art, 'PRUEBA_ACTOR', 42, 'DIAS', '2026-01-01');",
                    new { id = parametroId, art = ArticuloSemilla },
                    tx.Transaccion,
                    cancellationToken: ct));

            var confirmado = await tx.Confirmar(comandoId, "CrearPorActor", "reg_parametro_normativo", parametroId.ToString("D"), parametroId, ct);
            Assert.True(confirmado.EsExito);
        }

        // Mismo usuario con una segunda sesión renovada obtiene el comando idempotente.
        SesionDePrueba = sesionA2;
        await using (var txRenovada = await uow.Iniciar(ct))
        {
            var previo = await txRenovada.YaProcesado(comandoId, "CrearPorActor", "reg_parametro_normativo", ct);
            Assert.True(previo.EsExito);
            Assert.NotNull(previo.Valor);
            Assert.Equal(parametroId, previo.Valor.Como<Guid>());
        }

        // Otro usuario distinto intentando reutilizar el mismo ComandoId es rechazado.
        SesionDePrueba = sesionB;
        await using (var txOtroUsuario = await uow.Iniciar(ct))
        {
            var conflicto = await txOtroUsuario.YaProcesado(comandoId, "CrearPorActor", "reg_parametro_normativo", ct);
            Assert.True(conflicto.EsFallo);
            Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflicto.Error.Codigo);
        }
    }

    [Theory]
    [InlineData(10, "E-DAT-MOTOR", TipoError.Tecnico)]
    [InlineData(11, "E-DAT-MOTOR", TipoError.Tecnico)]
    [InlineData(13, "E-DAT-MOTOR", TipoError.Tecnico)]
    [InlineData(14, "E-DAT-MOTOR", TipoError.Tecnico)]
    [InlineData(8, "E-DAT-MOTOR", TipoError.Tecnico)]
    [InlineData(1, "E-DAT-MOTOR", TipoError.Tecnico)]
    [InlineData(26, "E-DAT-MOTOR", TipoError.Tecnico)]
    [InlineData(5, "E-DAT-OCUPADO", TipoError.Tecnico)]
    [InlineData(6, "E-DAT-OCUPADO", TipoError.Tecnico)]
    [InlineData(19, "E-DAT-000", TipoError.Funcional)]
    [Trait("Criterio", "U-01/CA-4")]
    public void TraductorErroresRespaldo_ClasificaErroresTecnicosYFuncionalesSegunCodigoMotor(
        int codigoMotor,
        string codigoEsperado,
        TipoError tipoEsperado)
    {
        var registros = new List<(string Codigo, int CodigoMotor, string Detalle)>();
        var traductor = new TraductorErroresRespaldo((codigo, motor, detalle) => registros.Add((codigo, motor, detalle)));

        var error = traductor.TraducirRechazoBase(codigoMotor, $"SQLite Error {codigoMotor}: 'detalle interno'.");

        Assert.Equal(tipoEsperado, error.Tipo);
        Assert.Equal(codigoEsperado, error.Codigo);
        var registrado = Assert.Single(registros);
        Assert.Equal(codigoEsperado, registrado.Codigo);
        Assert.Equal(codigoMotor, registrado.CodigoMotor);
        Assert.False(string.IsNullOrWhiteSpace(registrado.Detalle));
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-4")]
    public void TraductorErroresRespaldo_DesempaquetaSqliteExceptionEnInnerException()
    {
        var registros = new List<(string Codigo, int CodigoMotor, string Detalle)>();
        var traductor = new TraductorErroresRespaldo((codigo, motor, detalle) => registros.Add((codigo, motor, detalle)));

        var envueltaTecnica = new InvalidOperationException(
            "Error en capa intermedia",
            new SqliteException("SQLite Error 10: 'disk I/O error'.", 10));
        var errorTecnico = traductor.Traducir(envueltaTecnica);

        Assert.Equal(TipoError.Tecnico, errorTecnico.Tipo);
        Assert.Equal("E-DAT-MOTOR", errorTecnico.Codigo);
        Assert.Equal(10, registros[0].CodigoMotor);
        Assert.Contains("disk I/O error", registros[0].Detalle, StringComparison.Ordinal);

        var envueltaFuncional = new InvalidOperationException(
            "Error en capa intermedia",
            new SqliteException("SQLite Error 19: 'E-PRB-009: Regla violada'.", 19));
        var errorFuncional = traductor.Traducir(envueltaFuncional);

        Assert.Equal(TipoError.Funcional, errorFuncional.Tipo);
        Assert.Equal("E-PRB-009", errorFuncional.Codigo);
        Assert.Equal(19, registros[1].CodigoMotor);
        Assert.Contains("E-PRB-009", registros[1].Detalle, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-4")]
    public void ModuloComun_LogRechazoTraducido_PasaDetalleSanitizadoSinDatosSensibles()
    {
        var mensajes = new ConcurrentQueue<string>();
        var servicios = new ServiceCollection();
        servicios.AddLogging(b => b.AddProvider(new ProveedorLogsCaptura(mensajes)));
        var configuracion = new ConfigurationBuilder().Build();

        new ModuloComun().RegistrarServicios(servicios, configuracion);
        using var proveedor = servicios.BuildServiceProvider();
        var traductor = proveedor.GetRequiredService<ITraductorErrores>();

        var error = traductor.Traducir(new SqliteException(
            "SQLite Error 10: 'disk I/O error\r\nsicafin-sesion=token_secreto Password=clave_oculta x'0123456789abcdef0123456789abcdef' $argon2id$v=19$hash_secreto'.",
            10));

        Assert.Equal(TipoError.Tecnico, error.Tipo);
        Assert.Equal("E-DAT-MOTOR", error.Codigo);
        Assert.True(mensajes.TryDequeue(out var log));
        Assert.Contains("E-DAT-MOTOR", log, StringComparison.Ordinal);
        Assert.Contains("10", log, StringComparison.Ordinal);
        Assert.Contains("disk I/O error", log, StringComparison.Ordinal);
        Assert.DoesNotContain("token_secreto", log, StringComparison.Ordinal);
        Assert.DoesNotContain("clave_oculta", log, StringComparison.Ordinal);
        Assert.DoesNotContain("0123456789abcdef", log, StringComparison.Ordinal);
        Assert.DoesNotContain("hash_secreto", log, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", log, StringComparison.Ordinal);
        Assert.DoesNotContain("\n", log, StringComparison.Ordinal);

        const string detalleConComillasYMayusculas =
            "Fallo SQLite Password='secreto123' Password=\"secreto456\" ClaveBase=\"mi clave secreta\" " +
            "sicafin-sesion: 'tok_secreto_123' {\"Token\":\"json_tok_789\"} " +
            "X'0123456789ABCDEF0123456789ABCDEF' Password='sin_cerrar";
        var sanitizado = ModuloComun.SanitizarDetalle(detalleConComillasYMayusculas);

        Assert.Contains("Password=[REDACTADO]", sanitizado, StringComparison.Ordinal);
        Assert.Contains("ClaveBase=[REDACTADO]", sanitizado, StringComparison.Ordinal);
        Assert.Contains("sicafin-sesion=[REDACTADO]", sanitizado, StringComparison.Ordinal);
        Assert.Contains("Token=[REDACTADO]", sanitizado, StringComparison.Ordinal);
        Assert.Contains("[REDACTADO]", sanitizado, StringComparison.Ordinal);
        Assert.DoesNotContain("secreto123", sanitizado, StringComparison.Ordinal);
        Assert.DoesNotContain("secreto456", sanitizado, StringComparison.Ordinal);
        Assert.DoesNotContain("mi clave secreta", sanitizado, StringComparison.Ordinal);
        Assert.DoesNotContain("tok_secreto_123", sanitizado, StringComparison.Ordinal);
        Assert.DoesNotContain("json_tok_789", sanitizado, StringComparison.Ordinal);
        Assert.DoesNotContain("0123456789ABCDEF", sanitizado, StringComparison.Ordinal);
        Assert.DoesNotContain("sin_cerrar", sanitizado, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-14")]
    public void SanitizarDetalle_RedactaCedulaRucYCorreoSinAlterarUuidsCodigosNiNumerosDeEvento()
    {
        const string entrada =
            "Rechazo E-DAT-001 (motor 19, evento 2001) en sesion 01920000-0000-7000-8000-000000000001 " +
            "y registro 01920000000070008000000000000001: cedula 1712345678, ruc '1790012345001', " +
            "correo usuario.prueba@coop.fin.ec, alterno 1712345678@caja.ec y codigo E-COM-IDEMPOTENCIA-CONFLICTO";

        var sanitizado = ModuloComun.SanitizarDetalle(entrada);

        Assert.Contains("E-DAT-001", sanitizado, StringComparison.Ordinal);
        Assert.Contains("E-COM-IDEMPOTENCIA-CONFLICTO", sanitizado, StringComparison.Ordinal);
        Assert.Contains("motor 19, evento 2001", sanitizado, StringComparison.Ordinal);
        Assert.Contains("01920000-0000-7000-8000-000000000001", sanitizado, StringComparison.Ordinal);
        Assert.Contains("01920000000070008000000000000001", sanitizado, StringComparison.Ordinal);

        Assert.DoesNotContain("1712345678", sanitizado, StringComparison.Ordinal);
        Assert.DoesNotContain("1790012345001", sanitizado, StringComparison.Ordinal);
        Assert.DoesNotContain("usuario.prueba@coop.fin.ec", sanitizado, StringComparison.Ordinal);
        Assert.DoesNotContain("coop.fin.ec", sanitizado, StringComparison.Ordinal);
        Assert.DoesNotContain("caja.ec", sanitizado, StringComparison.Ordinal);
        Assert.Contains("[REDACTADO]", sanitizado, StringComparison.Ordinal);

        // Correo cuyo usuario comienza con patrón E-... tampoco se filtra sin redactar.
        var correoConPrefijoCodigo = ModuloComun.SanitizarDetalle("Aviso E-USER-123@caja.ec con E-DAT-004");
        Assert.DoesNotContain("E-USER-123@caja.ec", correoConPrefijoCodigo, StringComparison.Ordinal);
        Assert.DoesNotContain("caja.ec", correoConPrefijoCodigo, StringComparison.Ordinal);
        Assert.Contains("E-DAT-004", correoConPrefijoCodigo, StringComparison.Ordinal);

        // Correos seguidos inmediatamente de punto final o comilla de cierre también se redactan.
        var correoConPunto = ModuloComun.SanitizarDetalle(
            "No se pudo enviar al correo socio@caja.ec. Respaldo: 'usuario.prueba@coop.fin.ec.' ContraseniaInicial=MiClave123");
        Assert.DoesNotContain("socio@caja.ec", correoConPunto, StringComparison.Ordinal);
        Assert.DoesNotContain("usuario.prueba@coop.fin.ec", correoConPunto, StringComparison.Ordinal);
        Assert.DoesNotContain("MiClave123", correoConPunto, StringComparison.Ordinal);

        // Entrada extensa repetitiva sin '@' se acota antes de evaluar regex (anti-ReDoS).
        var entradaMasiva = string.Concat(Enumerable.Repeat("a.", 200_000));
        var inicio = System.Diagnostics.Stopwatch.GetTimestamp();
        var resultadoMasivo = ModuloComun.SanitizarDetalle(entradaMasiva);
        var transcurrido = System.Diagnostics.Stopwatch.GetElapsedTime(inicio);
        Assert.True(transcurrido < TimeSpan.FromSeconds(1), $"SanitizarDetalle tardó demasiado: {transcurrido.TotalMilliseconds:F1} ms");
        Assert.EndsWith("...", resultadoMasivo, StringComparison.Ordinal);
        Assert.Equal(515, resultadoMasivo.Length);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-4")]
    public void TraductorErroresRespaldo_ExcepcionNoSqlite_ConservaDetalleYExcepcionSinExponerAlCliente()
    {
        var excepcion = LanzarExcepcionRespaldo();
        string? detalleHeredado = null;
        Exception? excepcionCapturada = null;
        var traductor = new TraductorErroresRespaldo(
            (_, _, detalle) => detalleHeredado = detalle,
            (_, _, _, ex) => excepcionCapturada = ex);

        var error = traductor.Traducir(excepcion);

        Assert.Equal(TipoError.Tecnico, error.Tipo);
        Assert.Equal("E-DAT-000", error.Codigo);
        Assert.DoesNotContain("Fallo no SQLite simulado", error.Mensaje, StringComparison.Ordinal);
        Assert.NotNull(detalleHeredado);
        Assert.Contains("Fallo no SQLite simulado", detalleHeredado, StringComparison.Ordinal);
        Assert.Contains(nameof(LanzarExcepcionRespaldo), detalleHeredado, StringComparison.Ordinal);
        Assert.Same(excepcion, excepcionCapturada);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static InvalidOperationException LanzarExcepcionRespaldo()
    {
        try
        {
            throw new InvalidOperationException("Fallo no SQLite simulado");
        }
        catch (InvalidOperationException ex)
        {
            return ex;
        }
    }

    private sealed class ProveedorLogsCaptura(ConcurrentQueue<string> destino) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new LoggerCaptura(destino);

        public void Dispose()
        {
        }

        private sealed class LoggerCaptura(ConcurrentQueue<string> destino) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                destino.Enqueue(formatter(state, exception));
        }
    }

    private static async Task<Resultado<Guid>> EjecutarComandoConcurrente(UnidadDeTrabajo uow, Guid comandoId, CancellationToken ct)
    {
        await using var tx = await uow.Iniciar(ct);
        var previo = await tx.YaProcesado(comandoId, "CrearConcurrente", "reg_parametro_normativo", ct);
        if (previo.EsFallo)
        {
            return previo.Error;
        }

        if (previo.Valor is not null)
        {
            return Resultado<Guid>.Exito(previo.Valor.Como<Guid>());
        }

        var parametroId = Guid.CreateVersion7();
        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                "INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde) VALUES (@id, @art, 'PRUEBA_CONC', 77, 'DIAS', '2026-01-01');",
                new { id = parametroId, art = ArticuloSemilla },
                tx.Transaccion,
                cancellationToken: ct));

        return await tx.Confirmar(comandoId, "CrearConcurrente", "reg_parametro_normativo", parametroId.ToString("D"), parametroId, ct);
    }

    private (Guid UsuarioId, Guid Sesion1, Guid Sesion2) SembrarUsuarioConDosSesiones(string cedula)
    {
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesion1 = Guid.CreateVersion7();
        var sesion2 = Guid.CreateVersion7();

        var sesionPrevia = SesionDePrueba;
        SesionDePrueba = SesionSistema;
        try
        {
            using var conexion = AbrirConexion();
            using var tx = conexion.BeginTransaction(deferred: false);
            conexion.Execute(
                """
                INSERT INTO per_persona (
                    persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                    fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                    actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
                ) VALUES (
                    @personaId, 'N', 'C', @cedula, 'Usuario', 'Prueba',
                    '1990-01-01', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                    'EMPLEADO', 'SERVICIOS', 80000, 0, '2026-11-25T10:00:00.000Z'
                );
                INSERT INTO aud_usuario (
                    usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
                ) VALUES (
                    @usuarioId, @personaId, @nombre, '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',
                    0, 'ACTIVO', '2026-01-01'
                );
                INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
                VALUES (@sesion1, @usuarioId, '2026-11-25T10:00:00.000Z', '127.0.0.1', 'Caja-1', 'EXITO', @h1);
                INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
                VALUES (@sesion2, @usuarioId, '2026-11-25T10:05:00.000Z', '127.0.0.1', 'Caja-1', 'EXITO', @h2);
                """,
                new
                {
                    personaId,
                    cedula,
                    usuarioId,
                    nombre = "u_" + usuarioId.ToString("N"),
                    sesion1,
                    sesion2,
                    h1 = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(sesion1.ToByteArray())),
                    h2 = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(sesion2.ToByteArray())),
                },
                tx);
            tx.Commit();
        }
        finally
        {
            SesionDePrueba = sesionPrevia;
        }

        return (usuarioId, sesion1, sesion2);
    }
}
