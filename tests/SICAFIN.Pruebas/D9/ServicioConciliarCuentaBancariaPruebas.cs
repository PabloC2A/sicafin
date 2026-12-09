using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D9;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.TesoreriaEInversiones;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Tesoreria;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Repositorios.TesoreriaEInversiones;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Modulos.D9;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D9;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-98")]
public sealed class ServicioConciliarCuentaBancariaPruebas : BaseDePrueba
{
    private static readonly Guid SesionSistema = SesionActual.SesionTecnicaSistemaId;
    private static readonly Guid UsuarioSistema = AsientoContable.UsuarioSistemaId;
    private static readonly Guid IdRolContador = Guid.Parse("8478405f-5c9c-57f9-a00f-b3926dd687fd");
    private static readonly Guid IdRolCajero = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly Guid CuentaBancosSemilla = Guid.Parse("203b484e-563c-5c93-84cd-23e9ce5339dc");
    private static readonly Guid TipoDepBanco = Guid.Parse("65a22a78-da7b-5e77-8489-6456ac1f05ef");

    public ServicioConciliarCuentaBancariaPruebas()
    {
        SesionDePrueba = SesionSistema;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-98/CA-1")]
    public void Dominio_ConciliarYActualizarEntidad_AplicaInvariantesYSaldoEnCentavos()
    {
        var personaId = Guid.CreateVersion7();
        var entidadRes = EntidadSfn.Crear(personaId, "banco", "BP-001");
        Assert.True(entidadRes.EsExito);
        Assert.Equal(EntidadSfn.TipoBanco, entidadRes.Valor.Tipo);
        Assert.Equal("BP-001", entidadRes.Valor.CodigoEntidad);

        var actualizadaRes = entidadRes.Valor.Actualizar("cooperativa", "COOP-99");
        Assert.True(actualizadaRes.EsExito);
        Assert.Equal(EntidadSfn.TipoCooperativa, actualizadaRes.Valor.Tipo);
        Assert.Equal("COOP-99", actualizadaRes.Valor.CodigoEntidad);

        var invalidaRes = EntidadSfn.Crear(personaId, "OTRA", "001");
        Assert.True(invalidaRes.EsFallo);

        var cuentaRes = CuentaInstitucional.Crear(
            entidadRes.Valor.EntidadSfnId,
            "2200123456",
            "AHORROS",
            "Presidente y Tesorero",
            CuentaBancosSemilla);
        Assert.True(cuentaRes.EsExito);

        var movVinculado = cuentaRes.Valor.RegistrarMovimiento(
            MovimientoBancario.TipoDeposito,
            new DateOnly(2026, 11, 10),
            Dinero.DeCentavos(50_000L),
            "DEP-01",
            Guid.CreateVersion7());
        var movSinAsiento = cuentaRes.Valor.RegistrarMovimiento(
            MovimientoBancario.TipoNotaDebito,
            new DateOnly(2026, 11, 20),
            Dinero.DeCentavos(250L),
            "COMISION-BCO");
        Assert.True(movVinculado.EsExito);
        Assert.True(movSinAsiento.EsExito);

        var asientoId = Guid.CreateVersion7();
        var libros = new[]
        {
            new MovimientoContableCuenta(
                asientoId,
                movVinculado.Valor.TransaccionId,
                new DateOnly(2026, 11, 10),
                Dinero.DeCentavos(50_000L),
                Dinero.Cero,
                "Depósito en banco",
                "D"),
        };

        var elaborador = Guid.CreateVersion7();
        var segregacionFallo = cuentaRes.Valor.Conciliar(
            "2026-11",
            Dinero.DeCentavos(49_750L),
            Dinero.DeCentavos(50_000L),
            elaborador,
            [movVinculado.Valor, movSinAsiento.Valor],
            libros,
            revisadoPor: elaborador);
        Assert.True(segregacionFallo.EsFallo);
        Assert.Equal(ConciliacionBancaria.CodigoErrorSegregacion, segregacionFallo.Error.Codigo);

        var conciliacionRes = cuentaRes.Valor.Conciliar(
            "2026-11",
            Dinero.DeCentavos(49_750L),
            Dinero.DeCentavos(50_000L),
            elaborador,
            [movVinculado.Valor, movSinAsiento.Valor],
            libros);
        Assert.True(conciliacionRes.EsExito);
        Assert.Equal(-250L, conciliacionRes.Valor.Diferencia.Centavos);
        Assert.False(conciliacionRes.Valor.EstaCuadrada);
        var partida = Assert.Single(conciliacionRes.Valor.Partidas);
        Assert.Equal(PartidaConciliatoria.CategoriaEnBancoNoContabilizado, partida.Categoria);
        Assert.Equal(250L, partida.Valor.Centavos);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-98/CA-1")]
    [Trait("Criterio", "SCRUM-98/CA-5")]
    public async Task FlujoPrincipal_CuentaRegistrada_ConciliaMesYExponePartidasEncadenandoBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var (entidadId, cuentaId) = SembrarBancoYCuenta(esc.PersonaBancoId, "BANCO", "BP-01", "220100200");
        var txBancoId = SembrarAsientoYTransaccionBanco(new DateOnly(2026, 11, 5), 100_000L);

        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.Contador, [ServicioConciliarCuentaBancaria.RolContador]);

        var loteRes = await servicio.RegistrarMovimientos(
            new RegistrarMovimientosBancariosComando(
                Guid.CreateVersion7(),
                cuentaId,
                [
                    new MovimientoBancarioEntradaComando(
                        MovimientoBancario.TipoDeposito,
                        new DateOnly(2026, 11, 5),
                        100_000L,
                        "DEP-2026-001",
                        txBancoId),
                    new MovimientoBancarioEntradaComando(
                        MovimientoBancario.TipoNotaDebito,
                        new DateOnly(2026, 11, 28),
                        350L,
                        "COMISION-MANTENIMIENTO"),
                ]),
            ct);

        Assert.True(loteRes.Exito);
        Assert.NotNull(loteRes.Datos);
        Assert.Equal(entidadId, loteRes.Datos.EntidadSfnId);
        Assert.False(loteRes.Datos.CuentaRegistradaEnOperacion);
        Assert.Equal(2, loteRes.Datos.Movimientos.Count);

        var concilRes = await servicio.Conciliar(
            new ConciliarCuentaBancariaComando(
                Guid.CreateVersion7(),
                cuentaId,
                "2026-11",
                99_650L),
            ct);

        Assert.True(concilRes.Exito);
        Assert.NotNull(concilRes.Datos);
        Assert.Equal(100_000L, concilRes.Datos.SaldoLibrosCentavos);
        Assert.Equal(99_650L, concilRes.Datos.SaldoEstadoCuentaCentavos);
        Assert.Equal(-350L, concilRes.Datos.DiferenciaCentavos);
        Assert.False(concilRes.Datos.EstaCuadrada);
        var partida = Assert.Single(concilRes.Datos.Partidas);
        Assert.Equal(PartidaConciliatoria.CategoriaEnBancoNoContabilizado, partida.Categoria);
        Assert.Equal(350L, partida.ValorCentavos);

        var consultaRes = await servicio.ConsultarConciliacion(concilRes.Datos.ConciliacionId, ct);
        Assert.True(consultaRes.Exito);
        Assert.NotNull(consultaRes.Datos);
        Assert.Equal(concilRes.Datos.ConciliacionId, consultaRes.Datos.ConciliacionId);
        Assert.Single(consultaRes.Datos.Partidas);

        using var cn = AbrirConexion();
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-98/CA-2")]
    [Trait("Criterio", "SCRUM-98/CA-5")]
    public async Task Flujo1a_BancoOCuentaNoRegistrados_LosRegistraAlIncorporarMovimientos()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.Contador, [ServicioConciliarCuentaBancaria.RolContador]);

        var loteRes = await servicio.RegistrarMovimientos(
            new RegistrarMovimientosBancariosComando(
                Guid.CreateVersion7(),
                CuentaInstId: null,
                [
                    new MovimientoBancarioEntradaComando(
                        MovimientoBancario.TipoTransferenciaEntrante,
                        new DateOnly(2026, 11, 12),
                        25_000L,
                        "TRF-9988"),
                ],
                EntidadSfnId: null,
                PersonaEntidadId: esc.PersonaBancoId,
                TipoEntidad: EntidadSfn.TipoBanco,
                CodigoEntidad: "BGR-02",
                NumeroCuenta: "4400556677",
                TipoCuenta: CuentaInstitucional.TipoAhorros,
                FirmasAutorizadas: "Gerente y Contador",
                CuentaContableId: CuentaBancosSemilla),
            ct);

        Assert.True(loteRes.Exito);
        Assert.NotNull(loteRes.Datos);
        Assert.True(loteRes.Datos.EntidadRegistradaEnOperacion);
        Assert.True(loteRes.Datos.CuentaRegistradaEnOperacion);
        Assert.Single(loteRes.Datos.Movimientos);

        var concilRes = await servicio.Conciliar(
            new ConciliarCuentaBancariaComando(
                Guid.CreateVersion7(),
                loteRes.Datos.CuentaInstId,
                "2026-11",
                25_000L),
            ct);

        Assert.True(concilRes.Exito);
        Assert.NotNull(concilRes.Datos);
        Assert.Equal(0L, concilRes.Datos.SaldoLibrosCentavos);
        Assert.Equal(25_000L, concilRes.Datos.DiferenciaCentavos);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_entidad_sfn WHERE entidad_sfn_id = @id;", new { id = loteRes.Datos.EntidadSfnId.ToString("D") }));
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_cuenta_institucional WHERE cuenta_inst_id = @id;", new { id = loteRes.Datos.CuentaInstId.ToString("D") }));
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-98/CA-3")]
    [Trait("Criterio", "SCRUM-98/CA-5")]
    public async Task Flujo1b_BancoCambioTipoOCodigo_ActualizaEntidadYRegistraBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var (entidadId, _) = SembrarBancoYCuenta(esc.PersonaBancoId, "BANCO", "BCO-01", "100200300");

        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.Contador, [ServicioConciliarCuentaBancaria.RolContador]);

        var actRes = await servicio.RegistrarOActualizarEntidadSfn(
            new RegistrarOActualizarEntidadSfnComando(
                Guid.CreateVersion7(),
                esc.PersonaBancoId,
                EntidadSfn.TipoCooperativa,
                "COOP-77",
                entidadId),
            ct);

        Assert.True(actRes.Exito);
        Assert.NotNull(actRes.Datos);
        Assert.True(actRes.Datos.FueActualizada);
        Assert.Equal(EntidadSfn.TipoCooperativa, actRes.Datos.Tipo);
        Assert.Equal("COOP-77", actRes.Datos.CodigoEntidad);

        using var cn = AbrirConexion();
        var fila = cn.QuerySingle<(string Tipo, string Codigo)>(
            "SELECT tipo, codigo_entidad FROM tes_entidad_sfn WHERE entidad_sfn_id = @id;",
            new { id = entidadId.ToString("D") });
        Assert.Equal(EntidadSfn.TipoCooperativa, fila.Tipo);
        Assert.Equal("COOP-77", fila.Codigo);
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-98/CA-4")]
    public async Task ComandoRepetido_MismoIdentificador_DevuelveResultadoOriginalSinDuplicarYDetectaConflicto()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var (_, cuentaId) = SembrarBancoYCuenta(esc.PersonaBancoId, "BANCO", "BP-04", "33001122");

        var servicio = CrearServicio();
        using var _ = EstablecerSesion(esc.Contador, [ServicioConciliarCuentaBancaria.RolContador]);

        var cmdMovId = Guid.CreateVersion7();
        var cmdMov = new RegistrarMovimientosBancariosComando(
            cmdMovId,
            cuentaId,
            [new MovimientoBancarioEntradaComando(MovimientoBancario.TipoDeposito, new DateOnly(2026, 11, 15), 10_000L, "DEP-IDEM")]);

        var mov1 = await servicio.RegistrarMovimientos(cmdMov, ct);
        var mov2 = await servicio.RegistrarMovimientos(cmdMov, ct);
        Assert.True(mov1.Exito);
        Assert.True(mov2.Exito);
        Assert.Equal(mov1.Datos!.Movimientos[0].MovBancoId, mov2.Datos!.Movimientos[0].MovBancoId);

        var cmdConcilId = Guid.CreateVersion7();
        var cmdConcil = new ConciliarCuentaBancariaComando(cmdConcilId, cuentaId, "2026-11", 10_000L);
        var concil1 = await servicio.Conciliar(cmdConcil, ct);
        var concil2 = await servicio.Conciliar(cmdConcil, ct);
        Assert.True(concil1.Exito);
        Assert.True(concil2.Exito);
        Assert.Equal(concil1.Datos!.ConciliacionId, concil2.Datos!.ConciliacionId);

        var conflicto = await servicio.Conciliar(
            new ConciliarCuentaBancariaComando(cmdConcilId, cuentaId, "2026-11", 99_999L),
            ct);
        Assert.True(conflicto.EsFallo);
        Assert.Equal(ServicioConciliarCuentaBancaria.CodigoErrorIdempotenciaConflicto, conflicto.Error!.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_movimiento_bancario WHERE cuenta_inst_id = @id;", new { id = cuentaId.ToString("D") }));
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_conciliacion_bancaria WHERE cuenta_inst_id = @id;", new { id = cuentaId.ToString("D") }));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-98/CA-1")]
    [Trait("Criterio", "SCRUM-98/CA-5")]
    public async Task DisparadoresYSeguridad_RechazanSinPermisoYProtegenInmutabilidadYSesion()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario();
        var (_, cuentaId) = SembrarBancoYCuenta(esc.PersonaBancoId, "BANCO", "BP-05", "44009988");

        var servicio = CrearServicio();
        using (EstablecerSesion(esc.Cajero, ["CAJERO"]))
        {
            var sinPermiso = await servicio.Conciliar(
                new ConciliarCuentaBancariaComando(Guid.CreateVersion7(), cuentaId, "2026-11", 0L),
                ct);
            Assert.True(sinPermiso.EsFallo);
            Assert.Equal(ServicioConciliarCuentaBancaria.CodigoErrorPermiso, sinPermiso.Error!.Codigo);
        }

        using (EstablecerSesion(esc.Contador, [ServicioConciliarCuentaBancaria.RolContador]))
        {
            var movRes = await servicio.RegistrarMovimientos(
                new RegistrarMovimientosBancariosComando(
                    Guid.CreateVersion7(),
                    cuentaId,
                    [new MovimientoBancarioEntradaComando(MovimientoBancario.TipoNotaCredito, new DateOnly(2026, 11, 18), 500L, "INT-NOV")]),
                ct);
            Assert.True(movRes.Exito);

            var concilRes = await servicio.Conciliar(
                new ConciliarCuentaBancariaComando(Guid.CreateVersion7(), cuentaId, "2026-11", 500L),
                ct);
            Assert.True(concilRes.Exito);

            using var cn = AbrirConexion();
            var traductor = new TraductorErrores();

            var exDelMov = Assert.Throws<SqliteException>(() =>
                cn.Execute("DELETE FROM tes_movimiento_bancario WHERE mov_banco_id = @id;", new { id = movRes.Datos!.Movimientos[0].MovBancoId.ToString("D") }));
            Assert.Equal("E-DAT-001", traductor.Traducir(exDelMov).Codigo);

            var exUpdConcil = Assert.Throws<SqliteException>(() =>
                cn.Execute("UPDATE tes_conciliacion_bancaria SET saldo_estado_cuenta = 0 WHERE conciliacion_id = @id;", new { id = concilRes.Datos!.ConciliacionId.ToString("D") }));
            Assert.Equal("E-DAT-002", traductor.Traducir(exUpdConcil).Codigo);

            var exDelConcil = Assert.Throws<SqliteException>(() =>
                cn.Execute("DELETE FROM tes_conciliacion_bancaria WHERE conciliacion_id = @id;", new { id = concilRes.Datos!.ConciliacionId.ToString("D") }));
            Assert.Equal("E-DAT-001", traductor.Traducir(exDelConcil).Codigo);

            var exSeg = Assert.Throws<SqliteException>(() =>
                cn.Execute(
                    """
                    INSERT INTO tes_conciliacion_bancaria (
                        conciliacion_id, cuenta_inst_id, periodo, saldo_estado_cuenta, saldo_libros, diferencia, elaborado_por
                    ) VALUES (
                        @id, @cuentaId, '2026-11', 0, 0, 0, @otroUsuario
                    );
                    """,
                    new
                    {
                        id = Guid.CreateVersion7().ToString("D"),
                        cuentaId = cuentaId.ToString("D"),
                        otroUsuario = esc.Cajero.UsuarioId.ToString("D"),
                    }));
            Assert.Equal("E-SEG-001", traductor.Traducir(exSeg).Codigo);
            AssertCadenaIntegra(cn);
        }

        // Verifica que ModuloTesoreriaEInversiones registra los servicios de D9 en DI.
        var servicios = new ServiceCollection();
        var config = new ConfigurationBuilder().Build();
        servicios.AddSingleton<ISesion, SesionActual>();
        servicios.AddSingleton<ITraductorErrores, TraductorErrores>();
        servicios.AddSingleton(TimeProvider.System);
        servicios.AddSingleton<Func<Guid?>>(_ => SesionActual.ObtenerSesionSql);
        servicios.AddSingleton(new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true });
        servicios.AddSingleton<FabricaConexiones>();
        servicios.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajo>();
        var modulo = new ModuloTesoreriaEInversiones();
        modulo.RegistrarServicios(servicios, config);
        using var sp = servicios.BuildServiceProvider();
        using var scope = sp.CreateScope();
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ServicioConciliarCuentaBancaria>());
    }

    private ServicioConciliarCuentaBancaria CrearServicio()
    {
        var traductor = new TraductorErrores();
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var sesion = new SesionActual();
        var uow = new UnidadDeTrabajo(fabrica, traductor, TimeProvider.System);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);

        return new ServicioConciliarCuentaBancaria(
            ejecutor,
            uow,
            new EntidadSfnRepositorio(),
            new CuentaInstitucionalRepositorio(),
            new SesionUsuarioRepositorio(),
            sesion,
            traductor);
    }

    private EscenarioSembrado SembrarEscenario()
    {
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var (contador, _) = SembrarUsuario(
            cn,
            tx,
            "1720000011",
            "contador.d9",
            IdRolContador,
            ServicioConciliarCuentaBancaria.PermisoConciliarCuentaBancaria);

        var (cajero, _) = SembrarUsuario(
            cn,
            tx,
            "1720000022",
            "cajero.d9",
            IdRolCajero,
            permiso: null);

        var personaBancoId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'J', 'R', '1790011223001', 'Banco', 'Institucional', 'Banco del Austro S.A.',
                '1980-01-01', 'NO_APLICA', 'NO_APLICA', 'ECU', 'ECU', 'NO_APLICA',
                'FINANCIERA', 'BANCA', 0, 0, '2026-11-01T08:00:00.000Z'
            );
            """,
            new { personaId = personaBancoId.ToString("D") },
            tx);

        tx.Commit();
        return new EscenarioSembrado(contador, cajero, personaBancoId);
    }

    private (Guid EntidadId, Guid CuentaId) SembrarBancoYCuenta(
        Guid personaBancoId,
        string tipoEntidad,
        string codigoEntidad,
        string numeroCuenta)
    {
        var entidadId = Guid.CreateVersion7();
        var cuentaId = Guid.CreateVersion7();
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        cn.Execute(
            """
            INSERT INTO tes_entidad_sfn (entidad_sfn_id, persona_id, tipo, codigo_entidad)
            VALUES (@entidadId, @personaId, @tipo, @codigo);
            """,
            new
            {
                entidadId = entidadId.ToString("D"),
                personaId = personaBancoId.ToString("D"),
                tipo = tipoEntidad,
                codigo = codigoEntidad,
            },
            tx);

        cn.Execute(
            """
            INSERT INTO tes_cuenta_institucional (
                cuenta_inst_id, entidad_sfn_id, numero, tipo, firmas_autorizadas, cuenta_contable_id
            ) VALUES (
                @cuentaId, @entidadId, @numero, 'AHORROS', 'Presidente y Tesorero', @cuentaContableId
            );
            """,
            new
            {
                cuentaId = cuentaId.ToString("D"),
                entidadId = entidadId.ToString("D"),
                numero = numeroCuenta,
                cuentaContableId = CuentaBancosSemilla.ToString("D"),
            },
            tx);

        tx.Commit();
        return (entidadId, cuentaId);
    }

    private Guid SembrarAsientoYTransaccionBanco(DateOnly fecha, long valorCentavos)
    {
        using var cn = AbrirConexion();
        var ejercicioId = cn.QuerySingleOrDefault<string?>(
            "SELECT ejercicio_id FROM con_ejercicio WHERE anio = @anio LIMIT 1;",
            new { anio = fecha.Year });
        if (ejercicioId is null)
        {
            ejercicioId = Guid.CreateVersion7().ToString("D");
            cn.Execute(
                "INSERT INTO con_ejercicio (ejercicio_id, anio, estado) VALUES (@id, @anio, 'ABIERTO');",
                new { id = ejercicioId, anio = fecha.Year });
        }

        var periodoId = cn.QuerySingleOrDefault<string?>(
            "SELECT periodo_contable_id FROM con_periodo_contable WHERE ejercicio_id = @ejercicioId AND mes = @mes LIMIT 1;",
            new { ejercicioId, mes = fecha.Month });
        if (periodoId is null)
        {
            periodoId = Guid.CreateVersion7().ToString("D");
            cn.Execute(
                "INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado) VALUES (@id, @ejercicioId, @mes, 'ABIERTO');",
                new { id = periodoId, ejercicioId, mes = fecha.Month });
        }

        var cuentaCajaId = cn.QuerySingle<string>(
            "SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '110105' LIMIT 1;");

        var asientoId = Guid.CreateVersion7().ToString("D");
        var transaccionId = Guid.CreateVersion7();

        var fechaTexto = fecha.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var sistema = UsuarioSistema.ToString("D");

        cn.Execute(
            """
            INSERT INTO con_asiento_contable (
                asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                total_debe, total_haber, estado, elaborado_por, hash_registro
            ) VALUES (
                @asientoId, @numero, @periodoId, @fecha, 'DIARIO', 'AUTOMATICO', 'Depósito bancario de prueba',
                @valor, @valor, 'BORRADOR', @sistema, sha256(@asientoId)
            );
            """,
            new
            {
                asientoId,
                numero = $"AS-D9-{fecha:yyyyMMdd}-{asientoId[..6]}",
                periodoId,
                fecha = fechaTexto,
                valor = valorCentavos,
                sistema,
            });

        cn.Execute(
            """
            INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, socio_id, debe, haber, referencia)
            VALUES
                (@det1, @asientoId, @cuentaBanco, NULL, @valor, 0, 'Ingreso banco'),
                (@det2, @asientoId, @cuentaCaja, NULL, 0, @valor, 'Salida caja');
            """,
            new
            {
                det1 = Guid.CreateVersion7().ToString("D"),
                det2 = Guid.CreateVersion7().ToString("D"),
                asientoId,
                cuentaBanco = CuentaBancosSemilla.ToString("D"),
                cuentaCaja = cuentaCajaId,
                valor = valorCentavos,
            });

        cn.Execute(
            """
            UPDATE con_asiento_contable
            SET estado = 'APROBADO',
                aprobado_por = @sistema
            WHERE asiento_id = @asientoId;
            """,
            new { asientoId, sistema });

        cn.Execute(
            """
            INSERT INTO tes_transaccion (
                transaccion_id, comprobante, turno_id, tipo_id, socio_id, proveedor_id,
                documento_soporte, fecha_contable, fecha_hora_real, valor, estado,
                reversa_de_id, motivo_reverso, registrado_por, aprobado_por,
                asiento_id, hash_registro, solicitud_aprobacion_id
            ) VALUES (
                @txId, @comprobante, NULL, @tipoId, NULL, NULL,
                'BOL-001', @fecha, '2026-11-05T15:00:00.000Z', @valor, 'V',
                NULL, NULL, @sistema, NULL,
                @asientoId, sha256(@txId), NULL
            );
            """,
            new
            {
                txId = transaccionId.ToString("D"),
                comprobante = $"CMP-D9-{transaccionId.ToString("N")[..8]}",
                tipoId = TipoDepBanco.ToString("D"),
                fecha = fechaTexto,
                valor = valorCentavos,
                sistema,
                asientoId,
            });

        return transaccionId;
    }

    private static (UsuarioSembrado Usuario, Guid PersonaId) SembrarUsuario(
        SqliteConnection cn,
        SqliteTransaction tx,
        string identificacion,
        string nombreUsuario,
        Guid rolId,
        string? permiso)
    {
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, @nombre, 'Prueba', NULL,
                '1990-02-10', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-11-26T08:00:00.000Z'
            );

            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta)
            VALUES (@usuarioId, @personaId, @nombre, '$argon2id$v=19$m=65536,t=3,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA', 0, 'ACTIVO', '2025-01-01');

            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2025-01-01', @usuarioSistema);

            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, '2026-11-26T09:00:00.000Z', '127.0.0.1', 'ESTACION-CONTABILIDAD', 'EXITO', @huellaToken);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                identificacion,
                usuarioId = usuarioId.ToString("D"),
                nombre = nombreUsuario,
                rolId = rolId.ToString("D"),
                usuarioSistema = UsuarioSistema.ToString("D"),
                sesionId = sesionId.ToString("D"),
                huellaToken = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            },
            tx);

        if (!string.IsNullOrWhiteSpace(permiso))
        {
            cn.Execute(
                """
                INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
                VALUES (@rolId, @permiso, 0);
                """,
                new { rolId = rolId.ToString("D"), permiso },
                tx);
        }

        return (new UsuarioSembrado(usuarioId, sesionId, nombreUsuario), personaId);
    }

    private static IDisposable EstablecerSesion(UsuarioSembrado usuario, IReadOnlyList<string> roles) =>
        SesionActual.Establecer(usuario.UsuarioId, usuario.NombreUsuario, usuario.SesionId, roles);

    private static void AssertCadenaIntegra(SqliteConnection conexion) =>
        Assert.Equal(0L, conexion.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));

    private sealed record UsuarioSembrado(Guid UsuarioId, Guid SesionId, string NombreUsuario);

    private sealed record EscenarioSembrado(
        UsuarioSembrado Contador,
        UsuarioSembrado Cajero,
        Guid PersonaBancoId);
}
