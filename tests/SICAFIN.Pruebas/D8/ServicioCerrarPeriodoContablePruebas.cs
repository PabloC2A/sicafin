using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Contabilidad;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;
using SICAFIN.Infraestructura.Datos.Repositorios.ProductosYAhorro;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D8;

[Trait("Historia", "SCRUM-57")]
public sealed class ServicioCerrarPeriodoContablePruebas : BaseDePrueba
{
    private static readonly DateTimeOffset InstanteCierre = new(2026, 11, 30, 22, 15, 30, TimeSpan.Zero);

    public ServicioCerrarPeriodoContablePruebas() =>
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;

    [Fact]
    public void DirectorioRespaldos_RechazaRutasDeRedYRelativas()
    {
        Assert.Throws<ArgumentException>(() => new DirectorioRespaldos(@"\\servidor\compartido"));
        Assert.Throws<ArgumentException>(() => new DirectorioRespaldos("respaldos"));
    }
    [Fact]
    public async Task CerrarPeriodo_RechazaDirectorioIndicadoPorCliente()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, mes: 11, ct);
        var respaldo = new RespaldoDePrueba();
        var servicio = CrearServicio(new RelojFijo(InstanteCierre), respaldo);
        using var sesion = SesionActual.Establecer(ctx.Contador.UsuarioId, "contador.cierre", ctx.Contador.SesionId, ["CONTADOR"]);

        var respuesta = await servicio.CerrarPeriodo(new CerrarPeriodoContableComando(Guid.CreateVersion7(), ctx.PeriodoId, @"\\servidor\carpeta"), ct);

        Assert.True(respuesta.EsFallo);
        Assert.Equal("E-OPE-RESPALDO-RUTA", respuesta.Error.Codigo);
        Assert.Equal(0, respaldo.Invocaciones);
    }
    [Fact]
    [Trait("Criterio", "SCRUM-57/CA-1")]
    [Trait("Criterio", "SCRUM-57/CA-3")]
    [Trait("Criterio", "SCRUM-57/CA-5")]
    [Trait("Criterio", "SCRUM-57/CA-6")]
    public async Task CerrarPeriodo_NoviembreCuadrado_CongelaSaldosYCortesGeneraRespaldoAbreDiciembreYEsIdempotente()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, mes: 11, ct);
        await InsertarCuentaAhorroSinSaldoAsync(conexion, new DateOnly(2026, 11, 10), ct);

        var carpetaRespaldos = Path.Combine(Path.GetDirectoryName(RutaBase)!, "respaldos_scrum57_ca1");
        var relojFijo = new RelojFijo(InstanteCierre);
        var respaldoStub = new RespaldoDePrueba(crearArchivoEnDisco: true);
        var servicio = CrearServicio(relojFijo, respaldoStub, directorioRespaldos: carpetaRespaldos);
        var comando = new CerrarPeriodoContableComando(Guid.CreateVersion7(), ctx.PeriodoId);

        CierrePeriodoContableDto primero;
        CierrePeriodoContableDto repetido;
        using (SesionActual.Establecer(ctx.Contador.UsuarioId, "contador.cierre", ctx.Contador.SesionId, ["CONTADOR"]))
        {
            var r1 = await servicio.CerrarPeriodo(comando, ct);
            Assert.True(r1.Exito);
            primero = r1.Datos!;

            // CA-5: comando repetido devuelve el resultado original sin duplicar nada.
            var r2 = await servicio.CerrarPeriodo(comando, ct);
            Assert.True(r2.Exito);
            repetido = r2.Datos!;
        }

        // CA-1: periodo CERRADO, saldos y cortes congelados, diciembre ABIERTO.
        Assert.Equal("CERRADO", primero.Estado);
        Assert.Equal(2026, primero.Anio);
        Assert.Equal(11, primero.Mes);
        Assert.Equal(new DateOnly(2026, 11, 30), primero.FechaCorte);
        Assert.Equal(ctx.Contador.UsuarioId, primero.CerradoPor);
        Assert.True(primero.CantidadSaldosCongelados > 0);
        Assert.True(primero.CantidadCortesAhorroCongelados >= 1);
        Assert.NotNull(primero.SiguientePeriodoContableId);
        Assert.Equal(12, primero.SiguienteMes);

        var estadoPeriodoBd = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT estado FROM con_periodo_contable WHERE periodo_contable_id = @id;",
            new { id = ctx.PeriodoId.ToString("D") },
            cancellationToken: ct));
        Assert.Equal("CERRADO", estadoPeriodoBd);

        var saldosEnBd = await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM con_saldo_contable WHERE periodo_contable_id = @id;",
            new { id = ctx.PeriodoId.ToString("D") },
            cancellationToken: ct));
        Assert.Equal(primero.CantidadSaldosCongelados, saldosEnBd);

        var cortesEnBd = await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM aho_corte_cuenta_ahorro WHERE periodo_contable_id = @id;",
            new { id = ctx.PeriodoId.ToString("D") },
            cancellationToken: ct));
        Assert.Equal(primero.CantidadCortesAhorroCongelados, cortesEnBd);

        var estadoSiguiente = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT estado FROM con_periodo_contable WHERE periodo_contable_id = @id;",
            new { id = primero.SiguientePeriodoContableId!.Value.ToString("D") },
            cancellationToken: ct));
        Assert.Equal("ABIERTO", estadoSiguiente);

        // CA-3: respaldo automático previo con tipo de cierre, fecha y hora en el nombre (RNF-12).
        var nombreRespaldo = Path.GetFileName(primero.RutaRespaldo);
        Assert.Contains("cierre_periodo", nombreRespaldo, StringComparison.Ordinal);
        Assert.Contains("20261130", nombreRespaldo, StringComparison.Ordinal);
        Assert.Contains("221530", nombreRespaldo, StringComparison.Ordinal);
        Assert.True(File.Exists(primero.RutaRespaldo));
        Assert.False(string.IsNullOrWhiteSpace(primero.HuellaRespaldoSha256));

        // CA-5: idempotencia exacta (solo se generó 1 respaldo).
        Assert.Equal(primero, repetido);
        Assert.Equal(1, respaldoStub.Invocaciones);
        Assert.Single(Directory.GetFiles(carpetaRespaldos, "*.db"));

        // CA-6: bitácora encadenada intacta.
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM v_aud_cadena_rota;",
            cancellationToken: ct)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-57/CA-1")]
    [Trait("Criterio", "SCRUM-57/CA-6")]
    public async Task CerrarPeriodo_Diciembre_CierraYNoAbrePeriodoSiguiente()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, mes: 12, ct);

        var relojFijo = new RelojFijo(new DateTimeOffset(2026, 12, 31, 23, 59, 0, TimeSpan.Zero));
        var respaldoStub = new RespaldoDePrueba();
        var servicio = CrearServicio(relojFijo, respaldoStub);

        using (SesionActual.Establecer(ctx.Contador.UsuarioId, "contador.cierre", ctx.Contador.SesionId, ["CONTADOR"]))
        {
            var r = await servicio.CerrarPeriodo(new CerrarPeriodoContableComando(Guid.CreateVersion7(), ctx.PeriodoId), ct);
            Assert.True(r.Exito);
            Assert.Equal("CERRADO", r.Datos!.Estado);
            Assert.Null(r.Datos.SiguientePeriodoContableId);
            Assert.Null(r.Datos.SiguienteMes);
        }

        Assert.Equal(1, respaldoStub.Invocaciones);
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM v_aud_cadena_rota;",
            cancellationToken: ct)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-57/CA-2")]
    public async Task CerrarPeriodo_ConAsientoEnBorrador_NoCierraYRetornaErrorFuncional()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, mes: 11, ct);

        await InsertarAsientoBorradorAsync(conexion, ctx.PeriodoId, SesionActual.UsuarioSistemaId, new DateOnly(2026, 11, 20), ct);

        var respaldoStub = new RespaldoDePrueba();
        var servicio = CrearServicio(new RelojFijo(InstanteCierre), respaldoStub);

        using (SesionActual.Establecer(ctx.Contador.UsuarioId, "contador.cierre", ctx.Contador.SesionId, ["CONTADOR"]))
        {
            var r = await servicio.CerrarPeriodo(new CerrarPeriodoContableComando(Guid.CreateVersion7(), ctx.PeriodoId), ct);
            Assert.True(r.EsFallo);
            Assert.Equal(CodigosError.Con016, r.Error.Codigo);
            Assert.False(r.Error.EsTecnico);
        }

        Assert.Equal(0, respaldoStub.Invocaciones);
        var estado = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT estado FROM con_periodo_contable WHERE periodo_contable_id = @id;",
            new { id = ctx.PeriodoId.ToString("D") },
            cancellationToken: ct));
        Assert.Equal("ABIERTO", estado);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-57/CA-2")]
    public async Task CerrarPeriodo_ConDiferenciaDeCuadre_NoCierraYRetornaErrorFuncional()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, mes: 11, ct);

        // Insertar turno de caja con $50,00 sin asiento contable de caja -> diferencia de cuadre.
        await InsertarTurnoCajaAsync(conexion, ctx.Contador.UsuarioId, new DateOnly(2026, 11, 25), 5_000, ct);

        var respaldoStub = new RespaldoDePrueba();
        var servicio = CrearServicio(new RelojFijo(InstanteCierre), respaldoStub);

        using (SesionActual.Establecer(ctx.Contador.UsuarioId, "contador.cierre", ctx.Contador.SesionId, ["CONTADOR"]))
        {
            var r = await servicio.CerrarPeriodo(new CerrarPeriodoContableComando(Guid.CreateVersion7(), ctx.PeriodoId), ct);
            Assert.True(r.EsFallo);
            Assert.Equal("E-CON-CUADRE", r.Error.Codigo);
            Assert.False(r.Error.EsTecnico);
        }

        Assert.Equal(0, respaldoStub.Invocaciones);
        var estado = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT estado FROM con_periodo_contable WHERE periodo_contable_id = @id;",
            new { id = ctx.PeriodoId.ToString("D") },
            cancellationToken: ct));
        Assert.Equal("ABIERTO", estado);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-57/CA-4")]
    public async Task CerrarPeriodo_DisparadoresDeBase_SeTraducenAErrorFuncionalConCodigoSinSql()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var ctx = await PrepararEscenarioAsync(conexion, mes: 11, ct);

        // 1) Provocar rechazo directo de trg_con_periodo_contable__estado (E-CON-015) a través del servicio.
        var servicioTrgEstado = CrearServicio(
            new RelojFijo(InstanteCierre),
            new RespaldoDePrueba(),
            periodosOverride: new PeriodoRepoQueLanzaDisparador(
                ctx.PeriodoId,
                ctx.EjercicioId,
                "SQLite Error 19: 'E-CON-015: con_periodo_contable: transicion de estado no permitida; un periodo cerrado no se reabre'."));

        using (SesionActual.Establecer(ctx.Contador.UsuarioId, "contador.cierre", ctx.Contador.SesionId, ["CONTADOR"]))
        {
            var rEstado = await servicioTrgEstado.CerrarPeriodo(new CerrarPeriodoContableComando(Guid.CreateVersion7(), ctx.PeriodoId), ct);
            Assert.True(rEstado.EsFallo);
            Assert.Equal(CodigosError.Con015, rEstado.Error.Codigo);
            Assert.False(rEstado.Error.EsTecnico);
            Assert.DoesNotContain("SQLite Error", rEstado.Error.Mensaje, StringComparison.OrdinalIgnoreCase);
        }

        // 2) Provocar rechazo directo de trg_con_periodo_contable__sin_borradores (E-CON-016) en SQLite real.
        await InsertarAsientoBorradorAsync(conexion, ctx.PeriodoId, SesionActual.UsuarioSistemaId, new DateOnly(2026, 11, 20), ct);
        var traductor = new TraductorErrores();
        var exBorradores = await Assert.ThrowsAsync<SqliteException>(() =>
            conexion.ExecuteAsync(new CommandDefinition(
                "UPDATE con_periodo_contable SET estado = 'CERRADO' WHERE periodo_contable_id = @id;",
                new { id = ctx.PeriodoId.ToString("D") },
                cancellationToken: ct)));
        var errorBorradores = traductor.Traducir(exBorradores);
        Assert.Equal(CodigosError.Con016, errorBorradores.Codigo);
        Assert.Equal(TipoError.Funcional, errorBorradores.Tipo);

        // 3) Verificar rechazo de reapertura (E-CON-015) y corte congelado (E-DAT-005) en SQLite real.
        await conexion.ExecuteAsync(new CommandDefinition(
            "UPDATE con_asiento_contable SET estado = 'ANULADO' WHERE periodo_contable_id = @id;",
            new { id = ctx.PeriodoId.ToString("D") },
            cancellationToken: ct));

        var servicioReal = CrearServicio(new RelojFijo(InstanteCierre), new RespaldoDePrueba());
        using (SesionActual.Establecer(ctx.Contador.UsuarioId, "contador.cierre", ctx.Contador.SesionId, ["CONTADOR"]))
        {
            var cerrado = await servicioReal.CerrarPeriodo(new CerrarPeriodoContableComando(Guid.CreateVersion7(), ctx.PeriodoId), ct);
            Assert.True(cerrado.Exito);

            // Intentar cerrar de nuevo un periodo ya cerrado -> E-CON-015.
            var segundoIntento = await servicioReal.CerrarPeriodo(new CerrarPeriodoContableComando(Guid.CreateVersion7(), ctx.PeriodoId), ct);
            Assert.True(segundoIntento.EsFallo);
            Assert.Equal(CodigosError.Con015, segundoIntento.Error.Codigo);
        }

        var exReabrir = await Assert.ThrowsAsync<SqliteException>(() =>
            conexion.ExecuteAsync(new CommandDefinition(
                "UPDATE con_periodo_contable SET estado = 'ABIERTO' WHERE periodo_contable_id = @id;",
                new { id = ctx.PeriodoId.ToString("D") },
                cancellationToken: ct)));
        Assert.Equal(CodigosError.Con015, traductor.Traducir(exReabrir).Codigo);

        var exCongelado = await Assert.ThrowsAsync<SqliteException>(() =>
            conexion.ExecuteAsync(new CommandDefinition(
                "UPDATE con_saldo_contable SET saldo_final = saldo_final + 1 WHERE periodo_contable_id = @id;",
                new { id = ctx.PeriodoId.ToString("D") },
                cancellationToken: ct)));
        Assert.Equal(CodigosError.Dat005, traductor.Traducir(exCongelado).Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-57/CA-1")]
    [Trait("Criterio", "SCRUM-57/CA-2")]
    public void Dominio_EjercicioPeriodoSaldoYCorte_ValidaInvariantesSinBase()
    {
        var ejercicio = Ejercicio.Crear(2026);
        Assert.True(ejercicio.EsExito);

        var nov = ejercicio.Valor.AbrirPeriodo(11);
        Assert.True(nov.EsExito);
        Assert.Equal(new DateOnly(2026, 11, 30), nov.Valor.FechaCorte);
        Assert.Equal(12, nov.Valor.SiguienteMesEnEjercicio());

        var conBorrador = nov.Valor.Cerrar(Guid.CreateVersion7(), InstanteCierre, asientosEnBorrador: 1, integridadAprobada: true, auxiliaresCuadrados: true);
        Assert.True(conBorrador.EsFallo);
        Assert.Equal(CodigosError.Con016, conBorrador.Error.Codigo);

        var descuadrado = nov.Valor.Cerrar(Guid.CreateVersion7(), InstanteCierre, asientosEnBorrador: 0, integridadAprobada: true, auxiliaresCuadrados: false);
        Assert.True(descuadrado.EsFallo);
        Assert.Equal("E-CON-CUADRE", descuadrado.Error.Codigo);

        var ok = nov.Valor.Cerrar(Guid.CreateVersion7(), InstanteCierre, asientosEnBorrador: 0, integridadAprobada: true, auxiliaresCuadrados: true);
        Assert.True(ok.EsExito);
        Assert.Equal(EstadoPeriodoContable.Cerrado, nov.Valor.Estado);

        var reCerrar = nov.Valor.Cerrar(Guid.CreateVersion7(), InstanteCierre, asientosEnBorrador: 0, integridadAprobada: true, auxiliaresCuadrados: true);
        Assert.True(reCerrar.EsFallo);
        Assert.Equal(CodigosError.Con015, reCerrar.Error.Codigo);

        var saldo = SaldoContable.Crear(Guid.CreateVersion7(), nov.Valor.PeriodoContableId, Dinero.DeCentavos(1_000), Dinero.DeCentavos(500), Dinero.DeCentavos(200), "D");
        Assert.True(saldo.EsExito);
        Assert.Equal(1_300L, saldo.Valor.SaldoFinal.Centavos);

        var corte = CorteCuentaAhorro.Crear(
            Guid.CreateVersion7(),
            nov.Valor.FechaCorte,
            nov.Valor.PeriodoContableId,
            Dinero.DeCentavos(2_000),
            Dinero.DeCentavos(500),
            Dinero.DeCentavos(300),
            1,
            1,
            Dinero.DeCentavos(10),
            50_000,
            new DateOnly(2026, 11, 15),
            "VG",
            "ACTIVA");
        Assert.True(corte.EsExito);
        Assert.Equal(2_200L, corte.Valor.SaldoFinal.Centavos);
    }

    private FabricaConexiones CrearFabrica()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return fabrica;
    }

    private ServicioCerrarPeriodoContable CrearServicio(
        TimeProvider reloj,
        IRespaldoBase respaldoBase,
        IPeriodoContableRepositorio? periodosOverride = null,
        string? directorioRespaldos = null)
    {
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(CrearFabrica(), traductor, reloj);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);

        return new ServicioCerrarPeriodoContable(
            ejecutor,
            periodosOverride ?? new PeriodoContableRepositorio(),
            new EjercicioRepositorio(),
            new SaldoContableRepositorio(),
            new CorteCuentaAhorroRepositorio(),
            new CuadreAuxiliaresRepositorio(),
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            reloj,
            respaldoBase,
            directorioRespaldos: new DirectorioRespaldos(directorioRespaldos));
    }

    private static async Task<EscenarioPrueba> PrepararEscenarioAsync(
        SqliteConnection conexion,
        int mes,
        CancellationToken ct)
    {
        var rolContadorId = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT rol_id FROM aud_rol WHERE nombre = 'CONTADOR' LIMIT 1;",
            cancellationToken: ct));

        await conexion.ExecuteAsync(new CommandDefinition(
            "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);",
            new { rolId = rolContadorId, permiso = ServicioCerrarPeriodoContable.PermisoCerrarPeriodoContable },
            cancellationToken: ct));

        var institucionExiste = await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM reg_institucion;",
            cancellationToken: ct));
        if (institucionExiste == 0)
        {
            await conexion.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO reg_institucion (
                    institucion_id, ruc, denominacion, tipo_entidad, resolucion_seps, fecha_resolucion,
                    estado_juridico, estado_regularizacion, fecha_limite_regularizacion, seguro_depositos,
                    telefono, correo_electronico, regla_socio_garante, exige_aprobacion_asiento, exige_testigo_arqueo
                ) VALUES (
                    @id, '1790012345001', 'Caja de Ahorro Prueba', 'AHORRO', 'SEPS-2026-001', '2026-01-01',
                    'ACTIVA', 'REGULARIZADA', '2026-12-31', 0,
                    '022123456', 'contacto@cajaprueba.ec', 'RECHAZAR_BAJA', 1, 1
                );
                """,
                new { id = Guid.CreateVersion7().ToString("D") },
                cancellationToken: ct));
        }

        var contador = await CrearContadorConSesionAsync(conexion, rolContadorId, ct);

        var ejercicioId = await conexion.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
            "SELECT ejercicio_id FROM con_ejercicio WHERE anio = 2026;",
            cancellationToken: ct));
        if (ejercicioId is null)
        {
            ejercicioId = Guid.CreateVersion7().ToString("D");
            await conexion.ExecuteAsync(new CommandDefinition(
                "INSERT INTO con_ejercicio (ejercicio_id, anio, estado) VALUES (@id, 2026, 'ABIERTO');",
                new { id = ejercicioId },
                cancellationToken: ct));
        }

        var periodoId = await conexion.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
            "SELECT periodo_contable_id FROM con_periodo_contable WHERE ejercicio_id = @ejercicioId AND mes = @mes;",
            new { ejercicioId, mes },
            cancellationToken: ct));
        if (periodoId is null)
        {
            periodoId = Guid.CreateVersion7().ToString("D");
            await conexion.ExecuteAsync(new CommandDefinition(
                "INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado) VALUES (@id, @ejercicioId, @mes, 'ABIERTO');",
                new { id = periodoId, ejercicioId, mes },
                cancellationToken: ct));
        }

        return new EscenarioPrueba(contador, Guid.Parse(ejercicioId), Guid.Parse(periodoId));
    }

    private static async Task<ActorPrueba> CrearContadorConSesionAsync(
        SqliteConnection conexion,
        string rolId,
        CancellationToken ct)
    {
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        var huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco());

        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', '1710034065', 'Contador', 'Cierre', NULL,
                '1990-01-15', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-11-01T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, 'contador.cierre', '$argon2id$v=19$m=65536,t=3,p=1$c2FsdHNhbHQ$aGFzaGhhc2g', 0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', NULL, @sistema);
            INSERT INTO aud_sesion_usuario (
                sesion_usuario_id, usuario_id, inicio, fin, ip, dispositivo, resultado, huella_token
            ) VALUES (
                @sesionId, @usuarioId, '2026-11-30T08:00:00.000Z', NULL, '127.0.0.1', 'ESTACION-CON', 'EXITO', @huella
            );
            """,
            new
            {
                personaId = personaId.ToString("D"),
                usuarioId = usuarioId.ToString("D"),
                rolId,
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = sesionId.ToString("D"),
                huella,
            },
            cancellationToken: ct));

        return new ActorPrueba(usuarioId, sesionId);
    }

    private static async Task InsertarCuentaAhorroSinSaldoAsync(
        SqliteConnection conexion,
        DateOnly fechaApertura,
        CancellationToken ct)
    {
        var personaId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var cuentaId = Guid.CreateVersion7();

        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', '1713175071', 'Socio', 'Ahorro', NULL,
                '1992-05-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 80000, 0, '2026-11-01T08:00:00.000Z'
            );
            INSERT INTO per_socio (
                socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador
            ) VALUES (
                @socioId, @personaId, 'SOC-5701', @fechaApertura, 'ACTIVO', 0
            );
            INSERT INTO aho_cuenta_ahorro (
                cuenta_ahorro_id, socio_id, numero_cuenta, tipo_cuenta, tipo_deposito, fecha_apertura,
                saldo_contable, saldo_bloqueado, interes_acumulado, saldo_promedio_mes, estado
            ) VALUES (
                @cuentaId, @socioId, 'AHO-0005701', 'V', 'DA', @fechaApertura,
                0, 0, 0, 0, 'ACTIVA'
            );
            """,
            new
            {
                personaId = personaId.ToString("D"),
                socioId = socioId.ToString("D"),
                cuentaId = cuentaId.ToString("D"),
                fechaApertura = fechaApertura.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            },
            cancellationToken: ct));
    }

    private static async Task InsertarAsientoBorradorAsync(
        SqliteConnection conexion,
        Guid periodoId,
        Guid usuarioId,
        DateOnly fecha,
        CancellationToken ct)
    {
        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO con_asiento_contable (
                asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                total_debe, total_haber, estado, elaborado_por, hash_registro
            ) VALUES (
                @id, 'AS-BORR-57', @periodoId, @fecha, 'DIARIO', 'MANUAL', 'Asiento borrador pendiente',
                0, 0, 'BORRADOR', @usuarioId, sha256(@id)
            );
            """,
            new
            {
                id = Guid.CreateVersion7().ToString("D"),
                periodoId = periodoId.ToString("D"),
                fecha = fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                usuarioId = usuarioId.ToString("D"),
            },
            cancellationToken: ct));
    }

    private static async Task InsertarTurnoCajaAsync(
        SqliteConnection conexion,
        Guid usuarioId,
        DateOnly fecha,
        long saldoSistemaCentavos,
        CancellationToken ct)
    {
        var oficinaId = await conexion.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
            "SELECT oficina_id FROM reg_oficina LIMIT 1;",
            cancellationToken: ct));

        if (oficinaId is null)
        {
            var institucionId = await conexion.QuerySingleAsync<string>(new CommandDefinition(
                "SELECT institucion_id FROM reg_institucion LIMIT 1;",
                cancellationToken: ct));

            await conexion.ExecuteAsync(new CommandDefinition(
                """
                INSERT OR IGNORE INTO reg_provincia (provincia_id, nombre) VALUES ('17', 'Pichincha');
                INSERT OR IGNORE INTO reg_canton (canton_id, provincia_id, nombre) VALUES ('1701', '17', 'Quito');
                INSERT OR IGNORE INTO reg_parroquia (parroquia_id, canton_id, nombre, tipo) VALUES ('170101', '1701', 'Belisario Quevedo', 'URBANA');
                """,
                cancellationToken: ct));

            oficinaId = Guid.CreateVersion7().ToString("D");
            await conexion.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO reg_oficina (oficina_id, institucion_id, parroquia_id, codigo_seps, direccion, referencia, exhibe_autorizacion)
                VALUES (@oficinaId, @institucionId, '170101', 'OF-057', 'Av. Central 57', 'Matriz', 1);
                """,
                new { oficinaId, institucionId },
                cancellationToken: ct));
        }

        var cajaId = Guid.CreateVersion7().ToString("D");
        var turnoId = Guid.CreateVersion7().ToString("D");
        await conexion.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO tes_caja (caja_id, oficina_id, tipo, limite_efectivo)
            VALUES (@cajaId, @oficinaId, 'FONDO', 1000000);
            INSERT INTO tes_turno_caja (turno_id, caja_id, cajero_id, fecha, saldo_inicial, saldo_sistema, estado)
            VALUES (@turnoId, @cajaId, @cajeroId, @fecha, 0, @saldoSistema, 'CERRADO');
            """,
            new
            {
                cajaId,
                oficinaId,
                turnoId,
                cajeroId = usuarioId.ToString("D"),
                fecha = fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                saldoSistema = saldoSistemaCentavos,
            },
            cancellationToken: ct));
    }

    private sealed class RelojFijo(DateTimeOffset instante) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instante;
    }

    private sealed class RespaldoDePrueba(bool crearArchivoEnDisco = false) : IRespaldoBase
    {
        public int Invocaciones { get; private set; }

        public Task<Resultado<RespaldoVerificado>> GenerarCopia(string destino, CancellationToken ct = default)
        {
            Invocaciones++;
            if (crearArchivoEnDisco)
            {
                var carpeta = Path.GetDirectoryName(destino);
                if (!string.IsNullOrEmpty(carpeta))
                {
                    Directory.CreateDirectory(carpeta);
                }

                File.WriteAllBytes(destino, [0xDE, 0xAD, 0xBE, 0xEF]);
            }

            return Task.FromResult(Resultado<RespaldoVerificado>.Exito(
                new RespaldoVerificado(destino, "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", InstanteCierre, true)));
        }

        public Task<Resultado<bool>> VerificarCopia(string ruta, string huellaEsperada, CancellationToken ct = default) =>
            Task.FromResult(Resultado<bool>.Exito(true));

        public Task<Resultado> Restaurar(string ruta, string huellaEsperada, CancellationToken ct = default) =>
            Task.FromResult(Resultado.Exito());

        public Task<bool> HayRespaldoVigente(CancellationToken ct = default) =>
            Task.FromResult(true);
    }

    private sealed class PeriodoRepoQueLanzaDisparador(Guid periodoId, Guid ejercicioId, string mensajeSqlite)
        : IPeriodoContableRepositorio
    {
        public Task<PeriodoContable?> ObtenerPorId(ITransaccionUnidadDeTrabajo transaccion, Guid periodoContableId, CancellationToken ct = default)
        {
            var p = PeriodoContable.CrearAbierto(ejercicioId, 2026, 11, periodoId).Valor;
            return Task.FromResult<PeriodoContable?>(p);
        }

        public Task<PeriodoContable?> ObtenerPorEjercicioYMes(ITransaccionUnidadDeTrabajo transaccion, Guid ejercicio, int mes, CancellationToken ct = default) =>
            Task.FromResult<PeriodoContable?>(null);

        public Task<IReadOnlyList<PeriodoContable>> ListarPorEjercicio(ITransaccionUnidadDeTrabajo transaccion, Guid ejercicioId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PeriodoContable>>([]);

        public Task<int> ContarAsientosEnBorrador(ITransaccionUnidadDeTrabajo transaccion, Guid periodoContableId, CancellationToken ct = default) =>
            Task.FromResult(0);

        public Task Insertar(ITransaccionUnidadDeTrabajo transaccion, PeriodoContable periodo, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task ActualizarCierre(ITransaccionUnidadDeTrabajo transaccion, PeriodoContable periodo, CancellationToken ct = default) =>
            throw new SqliteException(mensajeSqlite, 19);
    }

    private sealed record ActorPrueba(Guid UsuarioId, Guid SesionId);

    private sealed record EscenarioPrueba(ActorPrueba Contador, Guid EjercicioId, Guid PeriodoId);
}
