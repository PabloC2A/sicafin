using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.PrevencionLavado;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Dominio.Regulacion;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Pruebas.Regulacion;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.PrevencionLavado;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.PrevencionLavado;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-84")]
public sealed class ServicioControlLavadoEnEfectivoPruebas : BaseDePrueba
{
    private static readonly Guid SesionSistema = SesionActual.SesionTecnicaSistemaId;
    private static readonly Guid UsuarioSistema = AsientoContable.UsuarioSistemaId;
    private static readonly DateOnly FechaOperativaSemilla = new(2026, 11, 26);
    private static readonly DateTimeOffset AhoraUtc = new(2026, 11, 26, 16, 0, 0, TimeSpan.Zero);

    private static readonly Guid IdRolCajero = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly Guid IdRolOficial = Guid.Parse("3907235b-8e5f-5c1a-9303-cf24aa7c4dbd");

    private static readonly Guid TipoEgresoGasto = Guid.Parse("feb4477b-2052-5dc9-b28f-dacf70522cfb");
    private static readonly Guid SenalRechazoEfectivoMaximoId = Guid.Parse("f973cade-c36e-505c-9849-6ae29eedfc74");
    private static readonly Guid SenalFraccionamientoId = Guid.Parse("a22cd7c5-c567-53e6-a963-92fb117b3bb0");

    public ServicioControlLavadoEnEfectivoPruebas()
    {
        SesionDePrueba = SesionSistema;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-84/CA-1")]
    public async Task EvaluarControlEfectivo_SinParametroVigente_RechazaConErrorDeParametro()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario(incluirOficialVigente: true);
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                "UPDATE reg_parametro_normativo SET vigente_hasta = '2026-11-25' WHERE codigo = 'EFECTIVO_MAXIMO';");
        }

        var (servicio, _, _, _) = CrearServicio();
        using var _ = EstablecerSesion(esc.Cajero);

        var res = await servicio.EvaluarControlEfectivo(
            new EvaluarControlEfectivoComando(
                Guid.CreateVersion7(),
                esc.SocioId,
                PersonaId: null,
                SemillaContablePrueba.TipoDepositoAhorro,
                CodigoTipoTransaccion: null,
                Dinero.DeDolares(1_000m).Centavos),
            ct);

        Assert.True(res.EsFallo);
        Assert.Equal(MotorPla.CodigoErrorParametroNoVigente, res.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-84/CA-2")]
    public async Task EvaluarControlEfectivo_RechazoPorEfectivoMaximo_AplicaRegistroSecuencialYGuardaAlertaPendiente()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario(incluirOficialVigente: true);
        var (servicio, unidad, _, _) = CrearServicio();
        using var _ = EstablecerSesion(esc.Cajero);

        var comandoId = Guid.CreateVersion7();
        var comando = new EvaluarControlEfectivoComando(
            comandoId,
            esc.SocioId,
            PersonaId: null,
            SemillaContablePrueba.TipoDepositoAhorro,
            CodigoTipoTransaccion: null,
            Dinero.DeDolares(10_000m).Centavos,
            "Depósito en ventanilla en efectivo");

        var resultado = await servicio.EvaluarControlEfectivo(comando, ct);

        Assert.True(resultado.EsExito, resultado.EsFallo ? resultado.Error.Mensaje : string.Empty);
        Assert.False(resultado.Valor.Permitida);
        Assert.False(resultado.Valor.RequiereFormularioLicitud);
        Assert.Equal(MotorPla.CodigoErrorEfectivoMaximo, resultado.Valor.CodigoRechazo);
        Assert.Equal(MotorPla.CodigoSenalRechazoEfectivoMaximo, resultado.Valor.CodigoSenalPla);
        Assert.NotNull(resultado.Valor.AlertaLavadoId);

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM con_asiento_contable;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM tes_transaccion;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_formulario_licitud;"));

        var alerta = cn.QuerySingle<(string Estado, string SenalId, string OficialId, string? ContraparteId, string? TransaccionId, long Monto, string Motivo)>(
            """
            SELECT estado, senal_id, oficial_id, contraparte_id, transaccion_id, monto, motivo
            FROM pla_alerta_lavado
            WHERE alerta_lavado_id = @id;
            """,
            new { id = resultado.Valor.AlertaLavadoId.Value.ToString("D") });

        Assert.Equal(AlertaLavado.EstadoPendiente, alerta.Estado);
        Assert.Equal(SenalRechazoEfectivoMaximoId.ToString("D"), alerta.SenalId);
        Assert.Equal(esc.OficialVigenteId!.Value.ToString("D"), alerta.OficialId);
        Assert.Equal(esc.ContraparteSocioId.ToString("D"), alerta.ContraparteId);
        Assert.Null(alerta.TransaccionId);
        Assert.Equal(1_000_000L, alerta.Monto);
        Assert.Contains("Depósito en ventanilla en efectivo", alerta.Motivo, StringComparison.Ordinal);

        // Idempotencia del rechazo: mismo ComandoId devuelve la misma alerta sin duplicar filas.
        var reintento = await servicio.EvaluarControlEfectivo(comando, ct);
        Assert.True(reintento.EsExito);
        Assert.Equal(resultado.Valor.AlertaLavadoId, reintento.Valor.AlertaLavadoId);
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_alerta_lavado;"));

        // Conflicto de idempotencia con distinto monto.
        var conflicto = await servicio.EvaluarControlEfectivo(
            comando with { MontoCentavos = Dinero.DeDolares(11_000m).Centavos },
            ct);
        Assert.True(conflicto.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflicto.Error.Codigo);

        AssertCadenaIntegra(cn);
        Assert.NotNull(unidad);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-84/CA-2")]
    public async Task EvaluarControlEfectivo_SinOficialVigente_DevuelveErrorTecnicoRecuperableYClienteConservaComandoId()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario(incluirOficialVigente: false, incluirOficialSeparado: true);
        var (servicio, _, _, _) = CrearServicio();
        using var _ = EstablecerSesion(esc.Cajero);

        var comandoId = Guid.CreateVersion7();
        var comando = new EvaluarControlEfectivoComando(
            comandoId,
            esc.SocioId,
            PersonaId: null,
            SemillaContablePrueba.TipoDepositoAhorro,
            CodigoTipoTransaccion: null,
            Dinero.DeDolares(10_000m).Centavos,
            "Intento sin oficial vigente");

        var fallo = await servicio.EvaluarControlEfectivo(comando, ct);

        Assert.True(fallo.EsFallo);
        Assert.Equal(TipoError.Tecnico, fallo.Error.Tipo);
        Assert.Equal("E-PLA-OFICIAL-NO-VIGENTE", fallo.Error.Codigo);

        using (var cn = AbrirConexion())
        {
            Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_alerta_lavado;"));
            Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM aud_comando_procesado WHERE comando_id = @id;", new { id = comandoId.ToString("D") }));

            // Verificar que el disparador E-PLA-001 también protege contra oficial separado.
            using var txDirecta = cn.BeginTransaction(deferred: false);
            var sqlEx = Assert.Throws<SqliteException>(() => cn.Execute(
                """
                INSERT INTO pla_alerta_lavado (
                    alerta_lavado_id, contraparte_id, senal_id, transaccion_id, fecha, monto, motivo, estado, oficial_id
                ) VALUES (
                    @id, @contraparteId, @senalId, NULL, '2026-11-26', 1000000, 'Prueba trigger', 'PENDIENTE', @oficialSeparado
                );
                """,
                new
                {
                    id = Guid.CreateVersion7().ToString("D"),
                    contraparteId = esc.ContraparteSocioId.ToString("D"),
                    senalId = SenalRechazoEfectivoMaximoId.ToString("D"),
                    oficialSeparado = esc.OficialSeparadoId!.Value.ToString("D"),
                },
                txDirecta));
            var traducido = new TraductorErrores().Traducir(sqlEx);
            Assert.Equal("E-PLA-001", traducido.Codigo);
            txDirecta.Rollback();
        }

        // Tras designar un oficial vigente, el cliente reintenta con el mismo ComandoId y se registra la alerta.
        DesignarOficialVigente(esc.ResolucionId, esc.ContraparteOficialId);

        var recuperado = await servicio.EvaluarControlEfectivo(comando, ct);
        Assert.True(recuperado.EsExito, recuperado.EsFallo ? recuperado.Error.Mensaje : string.Empty);
        Assert.False(recuperado.Valor.Permitida);
        Assert.NotNull(recuperado.Valor.AlertaLavadoId);

        using var cnFinal = AbrirConexion();
        Assert.Equal(1L, cnFinal.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_alerta_lavado;"));
        AssertCadenaIntegra(cnFinal);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-84/CA-3")]
    public async Task EvaluarControlEfectivo_BordesEfectivoMaximoVentanaYTipos_CumpleReglasExactas()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario(incluirOficialVigente: true);
        var (servicio, _, _, _) = CrearServicio();
        using var _ = EstablecerSesion(esc.Cajero);

        // 1. USD 9.999,99 en efectivo -> se permite.
        var permitido = await servicio.EvaluarControlEfectivo(
            new EvaluarControlEfectivoComando(
                Guid.CreateVersion7(),
                esc.SocioId,
                null,
                SemillaContablePrueba.TipoDepositoAhorro,
                null,
                Dinero.DeDolares(9_999.99m).Centavos),
            ct);
        Assert.True(permitido.EsExito);
        Assert.True(permitido.Valor.Permitida);

        // 2. Movimiento hace exactamente 30 días (2026-10-27 <= date('2026-11-26', '-30 days')) de USD 6.000 no suma;
        //    tampoco suma una transacción reversada ('R') de USD 6.000 dentro de la ventana;
        //    tampoco suma una transacción sin efectivo (afecta_efectivo = 0) de USD 15.000.
        SembrarTransaccion(esc, SemillaContablePrueba.TipoDepositoAhorro, Dinero.DeDolares(6_000m).Centavos, new DateOnly(2026, 10, 27));
        SembrarTransaccion(esc, SemillaContablePrueba.TipoDepositoAhorro, Dinero.DeDolares(6_000m).Centavos, new DateOnly(2026, 11, 20), estado: "R");
        SembrarTransaccion(esc, SemillaContablePrueba.TipoOrdenPago, Dinero.DeDolares(15_000m).Centavos, new DateOnly(2026, 11, 21));

        var sinSumarFueraVentana = await servicio.EvaluarControlEfectivo(
            new EvaluarControlEfectivoComando(
                Guid.CreateVersion7(),
                esc.SocioId,
                null,
                SemillaContablePrueba.TipoRetiroAhorro,
                null,
                Dinero.DeDolares(4_000m).Centavos),
            ct);
        Assert.True(sinSumarFueraVentana.EsExito);
        Assert.True(sinSumarFueraVentana.Valor.Permitida);

        // 3. Operación actual sin efectivo (ORDEN_PAGO, afecta_efectivo = 0) por USD 15.000 -> permitida sin licitud.
        var sinEfectivo = await servicio.EvaluarControlEfectivo(
            new EvaluarControlEfectivoComando(
                Guid.CreateVersion7(),
                esc.SocioId,
                null,
                SemillaContablePrueba.TipoOrdenPago,
                null,
                Dinero.DeDolares(15_000m).Centavos),
            ct);
        Assert.True(sinEfectivo.EsExito);
        Assert.True(sinEfectivo.Valor.Permitida);
        Assert.False(sinEfectivo.Valor.RequiereFormularioLicitud);

        // 4. Movimiento de USD 6.000 dentro de la ventana (2026-10-28 > 2026-10-27) + egreso en efectivo RET_AHO USD 4.000
        //    -> rechaza el segundo por FRACCIONAMIENTO y genera la alerta PENDIENTE.
        SembrarTransaccion(esc, SemillaContablePrueba.TipoDepositoAhorro, Dinero.DeDolares(6_000m).Centavos, new DateOnly(2026, 10, 28));

        var fraccionado = await servicio.EvaluarControlEfectivo(
            new EvaluarControlEfectivoComando(
                Guid.CreateVersion7(),
                esc.SocioId,
                null,
                SemillaContablePrueba.TipoRetiroAhorro,
                null,
                Dinero.DeDolares(4_000m).Centavos,
                "Retiro fraccionado en ventanilla"),
            ct);
        Assert.True(fraccionado.EsExito);
        Assert.False(fraccionado.Valor.Permitida);
        Assert.Equal(MotorPla.CodigoErrorFraccionamiento, fraccionado.Valor.CodigoRechazo);
        Assert.Equal(MotorPla.CodigoSenalFraccionamiento, fraccionado.Valor.CodigoSenalPla);
        Assert.NotNull(fraccionado.Valor.AlertaLavadoId);

        using var cn = AbrirConexion();
        var senalRegistrada = cn.QuerySingle<string>(
            "SELECT senal_id FROM pla_alerta_lavado WHERE alerta_lavado_id = @id;",
            new { id = fraccionado.Valor.AlertaLavadoId.Value.ToString("D") });
        Assert.Equal(SenalFraccionamientoId.ToString("D"), senalRegistrada);

        // 5. Otros egresos en efectivo (EGRESO_GASTO con afecta_efectivo = 1) también computan.
        var egresoGasto = await servicio.EvaluarControlEfectivo(
            new EvaluarControlEfectivoComando(
                Guid.CreateVersion7(),
                esc.SocioId,
                null,
                TipoEgresoGasto,
                null,
                Dinero.DeDolares(4_000m).Centavos),
            ct);
        Assert.True(egresoGasto.EsExito);
        Assert.False(egresoGasto.Valor.Permitida);
        Assert.Equal(MotorPla.CodigoSenalFraccionamiento, egresoGasto.Valor.CodigoSenalPla);
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-84/CA-4")]
    public async Task UmbralLicitud_BordesYPersistenciaEnMismaTransaccion_CumpleReglasYEncadenaBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario(incluirOficialVigente: true);
        var (servicio, unidad, _, _) = CrearServicio();
        using var _ = EstablecerSesion(esc.Cajero);

        // Movimiento de octubre (mes anterior, dentro de los 30 días pero otro mes calendario) no cuenta para noviembre.
        SembrarTransaccion(esc, SemillaContablePrueba.TipoDepositoAhorro, Dinero.DeDolares(4_500m).Centavos, new DateOnly(2026, 10, 31));

        // En noviembre: USD 4.999,99 -> no exige formulario de licitud.
        var bajoUmbral = await servicio.EvaluarControlEfectivo(
            new EvaluarControlEfectivoComando(
                Guid.CreateVersion7(),
                esc.SocioId,
                null,
                SemillaContablePrueba.TipoDepositoAhorro,
                null,
                Dinero.DeDolares(4_999.99m).Centavos),
            ct);
        Assert.True(bajoUmbral.EsExito);
        Assert.True(bajoUmbral.Valor.Permitida);
        Assert.False(bajoUmbral.Valor.RequiereFormularioLicitud);

        // Depósito previo de USD 3.000 en noviembre + retiro actual RET_AHO de USD 2.000 => USD 5.000,00 -> exige formulario.
        SembrarTransaccion(esc, SemillaContablePrueba.TipoDepositoAhorro, Dinero.DeDolares(3_000m).Centavos, new DateOnly(2026, 11, 10));

        await using (var tx = await unidad.Iniciar(ct))
        {
            var evalTx = await servicio.EvaluarEnTransaccion(
                tx,
                new EvaluarControlEfectivoComando(
                    null,
                    esc.SocioId,
                    null,
                    SemillaContablePrueba.TipoRetiroAhorro,
                    null,
                    Dinero.DeDolares(2_000m).Centavos),
                ct);
            Assert.True(evalTx.EsExito);
            Assert.True(evalTx.Valor.Permitida);
            Assert.True(evalTx.Valor.RequiereFormularioLicitud);
            Assert.Equal(500_000L, evalTx.Valor.EfectivoAcumuladoMesCentavos);

            // Insertar tes_transaccion y enseguida pla_formulario_licitud en la misma unidad de trabajo.
            var txFinId = InsertarTransaccionEnTx(
                tx,
                esc,
                SemillaContablePrueba.TipoRetiroAhorro,
                Dinero.DeDolares(2_000m).Centavos,
                FechaOperativaSemilla);

            var licitudTx = await servicio.RegistrarFormularioLicitudEnTransaccion(
                tx,
                new RegistrarFormularioLicitudEnTransaccionComando(
                    txFinId,
                    esc.ContraparteSocioId,
                    FechaOperativaSemilla,
                    evalTx.Valor.EfectivoAcumuladoMesCentavos,
                    new DatosFormularioLicitudEntrada(
                        "Luis Socio",
                        "Ahorros personales",
                        "Compra de insumos agrícolas",
                        "EFECTIVO")),
                ct);
            Assert.True(licitudTx.EsExito, licitudTx.EsFallo ? licitudTx.Error.Mensaje : string.Empty);

            var confirmacion = await tx.Confirmar(ct);
            Assert.True(confirmacion.EsExito);
        }

        // Flujo autónomo con EjecutorComandoIdempotente sobre una segunda transacción de noviembre.
        var txAutonomaId = SembrarTransaccion(esc, SemillaContablePrueba.TipoDepositoAhorro, Dinero.DeDolares(1_000m).Centavos, FechaOperativaSemilla);
        var comandoLicitudId = Guid.CreateVersion7();
        var cmdLicitud = new RegistrarFormularioLicitudComando(
            comandoLicitudId,
            txAutonomaId,
            ContraparteId: null,
            new DatosFormularioLicitudEntrada(
                "Luis Socio",
                "Venta de ganado",
                "Ahorro programado",
                "EFECTIVO"));

        var resLicitud = await servicio.RegistrarFormularioLicitud(cmdLicitud, ct);
        Assert.True(resLicitud.EsExito, resLicitud.EsFallo ? resLicitud.Error.Mensaje : string.Empty);
        Assert.Equal("2026-11", resLicitud.Valor.Periodo);
        Assert.Equal(600_000L, resLicitud.Valor.EfectivoAcumuladoMesCentavos);

        // Idempotencia al reenviar mismo ComandoId.
        var reintento = await servicio.RegistrarFormularioLicitud(cmdLicitud, ct);
        Assert.True(reintento.EsExito);
        Assert.Equal(resLicitud.Valor.LicitudId, reintento.Valor.LicitudId);

        // Rechazo por formulario duplicado sobre la misma transacción con distinto ComandoId.
        var duplicado = await servicio.RegistrarFormularioLicitud(
            cmdLicitud with { ComandoId = Guid.CreateVersion7() },
            ct);
        Assert.True(duplicado.EsFallo);
        Assert.Equal("E-PLA-LICITUD-DUPLICADA", duplicado.Error.Codigo);

        using var cn = AbrirConexion();
        Assert.Equal(2L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM pla_formulario_licitud;"));
        AssertCadenaIntegra(cn);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-84/CA-5")]
    public async Task EvaluarControlEfectivo_DelimitacionLimitesResu_DelegaResuSinDuplicarLogica()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario(incluirOficialVigente: true, incluirCuentaAhorro: true);
        var (servicio, _, _, _) = CrearServicio();
        using var _ = EstablecerSesion(esc.Cajero);

        // Depósito de USD 7.000 + retiro RET_AHO de USD 6.000 -> saldo = USD 1.000, créditos ventana = USD 7.000.
        // En RESU los retiros no suman (7.000 + 2.500 = 9.500 < 10.000), pero en el retiro sí suma
        // para licitud y efectivo máximo -> 7.000 + 6.000 + 2.500 = 15.500 >= 10.000 (FRACCIONAMIENTO).
        // Primero probamos saldo USD 7.000 + nuevo depósito USD 3.000 con EvaluarTopeResu = true (y EFECTIVO_MAXIMO subido a 20.000)
        // para verificar la delegación explícita a VerificarLimites (RECHAZO_TOPE_RESU).
        SembrarMovimientoAhorro(esc, SemillaContablePrueba.TipoDepositoAhorro, "C", Dinero.DeDolares(7_000m).Centavos, new DateOnly(2026, 11, 20));
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                """
                UPDATE reg_parametro_normativo
                SET vigente_hasta = '2026-11-25'
                WHERE codigo = 'EFECTIVO_MAXIMO'
                  AND vigente_hasta IS NULL;

                INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, registrado_en)
                VALUES (@paramId, '63de6f27-0642-5725-9478-c712345972af', 'EFECTIVO_MAXIMO', 2000000, 'USD_CENTAVOS', '2026-11-26', '2026-11-26T00:00:00.000Z');
                """,
                new { paramId = Guid.CreateVersion7().ToString("D") });
        }

        var rechazoResu = await servicio.EvaluarControlEfectivo(
            new EvaluarControlEfectivoComando(
                Guid.CreateVersion7(),
                esc.SocioId,
                null,
                SemillaContablePrueba.TipoDepositoAhorro,
                null,
                Dinero.DeDolares(3_000m).Centavos,
                "Depósito que alcanza tope RESU",
                esc.CuentaAhorroId,
                EvaluarTopeResu: true),
            ct);

        Assert.True(rechazoResu.EsExito, rechazoResu.EsFallo ? rechazoResu.Error.Mensaje : string.Empty);
        Assert.False(rechazoResu.Valor.Permitida);
        Assert.Equal(ValidadorLimites.CodigoErrorTopeResu, rechazoResu.Valor.CodigoRechazo);
        Assert.Equal(ValidadorLimites.CodigoSenalRechazoTopeResu, rechazoResu.Valor.CodigoSenalPla);
        Assert.NotNull(rechazoResu.Valor.AlertaLavadoId);

        using var cnFinal = AbrirConexion();
        AssertCadenaIntegra(cnFinal);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-84/CA-6")]
    public async Task EvaluarControlEfectivo_CambioParametrosEnBase_AplicaSinModificarCodigo()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario(incluirOficialVigente: true);
        var (servicio, _, _, _) = CrearServicio();
        using var _ = EstablecerSesion(esc.Cajero);

        // Con semilla inicial (EFECTIVO_MAXIMO=10.000, UMBRAL_LICITUD=5.000, DIAS=30):
        // USD 2.500 no exige licitud; USD 6.000 se permite.
        var antesLicitud = await servicio.EvaluarControlEfectivo(
            new EvaluarControlEfectivoComando(
                Guid.CreateVersion7(), esc.SocioId, null, SemillaContablePrueba.TipoDepositoAhorro, null,
                Dinero.DeDolares(2_500m).Centavos),
            ct);
        Assert.True(antesLicitud.EsExito);
        Assert.True(antesLicitud.Valor.Permitida);
        Assert.False(antesLicitud.Valor.RequiereFormularioLicitud);

        // Se cierran parámetros vigentes y se insertan nuevas versiones vigentes:
        // EFECTIVO_MAXIMO = 6.000, UMBRAL_LICITUD = 2.500, DIAS_ACUMULADO_UMBRAL = 7.
        using (var cn = AbrirConexion())
        {
            cn.Execute(
                """
                UPDATE reg_parametro_normativo
                SET vigente_hasta = '2026-11-25'
                WHERE codigo IN ('EFECTIVO_MAXIMO', 'UMBRAL_LICITUD', 'DIAS_ACUMULADO_UMBRAL')
                  AND vigente_hasta IS NULL;

                INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, registrado_en)
                VALUES
                    (@p1, '63de6f27-0642-5725-9478-c712345972af', 'EFECTIVO_MAXIMO', 600000, 'USD_CENTAVOS', '2026-11-26', '2026-11-26T00:00:00.000Z'),
                    (@p2, '8f70ea1a-3f48-5e0c-8d35-57e03da78cef', 'UMBRAL_LICITUD', 250000, 'USD_CENTAVOS', '2026-11-26', '2026-11-26T00:00:00.000Z'),
                    (@p3, '4f13bc79-cd9c-57fa-81b1-bc9732fca909', 'DIAS_ACUMULADO_UMBRAL', 7, 'DIAS', '2026-11-26', '2026-11-26T00:00:00.000Z');
                """,
                new
                {
                    p1 = Guid.CreateVersion7().ToString("D"),
                    p2 = Guid.CreateVersion7().ToString("D"),
                    p3 = Guid.CreateVersion7().ToString("D"),
                });
        }

        // Movimiento hace 10 días (2026-11-16) queda fuera de la nueva ventana de 7 días.
        SembrarTransaccion(esc, SemillaContablePrueba.TipoDepositoAhorro, Dinero.DeDolares(4_000m).Centavos, new DateOnly(2026, 11, 16));

        var despuesLicitud = await servicio.EvaluarControlEfectivo(
            new EvaluarControlEfectivoComando(
                Guid.CreateVersion7(), esc.SocioId, null, SemillaContablePrueba.TipoDepositoAhorro, null,
                Dinero.DeDolares(2_500m).Centavos),
            ct);
        Assert.True(despuesLicitud.EsExito);
        Assert.True(despuesLicitud.Valor.Permitida);
        Assert.True(despuesLicitud.Valor.RequiereFormularioLicitud);
        Assert.Equal(600_000L, despuesLicitud.Valor.EfectivoMaximoVigenteCentavos);
        Assert.Equal(250_000L, despuesLicitud.Valor.UmbralLicitudVigenteCentavos);
        Assert.Equal(7, despuesLicitud.Valor.DiasAcumuladoUmbral);

        var despuesMaximo = await servicio.EvaluarControlEfectivo(
            new EvaluarControlEfectivoComando(
                Guid.CreateVersion7(), esc.SocioId, null, SemillaContablePrueba.TipoDepositoAhorro, null,
                Dinero.DeDolares(6_000m).Centavos),
            ct);
        Assert.True(despuesMaximo.EsExito);
        Assert.False(despuesMaximo.Valor.Permitida);
        Assert.Equal(MotorPla.CodigoSenalRechazoEfectivoMaximo, despuesMaximo.Valor.CodigoSenalPla);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-84/CA-2")]
    [Trait("Criterio", "SCRUM-84/CA-4")]
    public async Task ModuloPrevencionDeLavadoYGrpc_RegistraServiciosYExponeControlLavado()
    {
        var ct = TestContext.Current.CancellationToken;
        var esc = SembrarEscenario(incluirOficialVigente: true);
        var (_, _, fabrica, _) = CrearServicio();
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        using var configuracion = new ConfigurationManager();
        var modulos = RegistroServicios.Registrar(servicios, configuracion);
        Assert.Contains(modulos, static m => m is ModuloPrevencionDeLavado);
        servicios.AddSingleton(fabrica);

        await using var proveedor = servicios.BuildServiceProvider();
        await using var alcance = proveedor.CreateAsyncScope();
        var controlServicio = alcance.ServiceProvider.GetRequiredService<ServicioControlLavadoEnEfectivo>();
        Assert.NotNull(controlServicio);
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<IAlertaLavadoRepositorio>());
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<IFormularioLicitudRepositorio>());
        Assert.NotNull(alcance.ServiceProvider.GetRequiredService<IControlLavadoRepositorio>());

        var grpc = ActivatorUtilities.CreateInstance<PrevencionDeLavadoGrpc>(alcance.ServiceProvider);

        using var _ = EstablecerSesion(esc.Cajero);
        var contextoGrpc = new ContextoGrpcPrueba(ct);

        var solicitudEval = CrearContratoPrevencionLavado(
            "EvaluarControlEfectivoSolicitud",
            ("comando_id", CrearContratoComun("ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
            ("socio_id", esc.SocioId.ToString("D")),
            ("codigo_tipo_transaccion", "DEP_AHO"),
            ("monto_operacion", CrearContratoComun("Dinero", ("centavos", Dinero.DeDolares(10_000m).Centavos))),
            ("descripcion_operacion", "Evaluación gRPC efectivo máximo"));

        var respEval = await InvocarGrpc(grpc, nameof(PrevencionDeLavadoGrpc.EvaluarControlEfectivo), solicitudEval, contextoGrpc);
        Assert.True(LeerCampo<bool>(respEval, "exito"));
        Assert.False(LeerCampo<bool>(respEval, "permitida"));
        Assert.Equal(MotorPla.CodigoSenalRechazoEfectivoMaximo, LeerCampo<string>(respEval, "codigo_senal_pla"));
        Assert.False(string.IsNullOrWhiteSpace(LeerCampo<string>(respEval, "alerta_lavado_id")));

        var txId = SembrarTransaccion(esc, SemillaContablePrueba.TipoDepositoAhorro, Dinero.DeDolares(5_000m).Centavos, FechaOperativaSemilla);
        var formularioContrato = CrearContratoPrevencionLavado(
            "DatosFormularioLicitudContrato",
            ("beneficiario_final", "Luis Socio"),
            ("origen_fondos", "Venta de producción agrícola"),
            ("destino_fondos", "Depósito en cuenta a la vista"),
            ("forma", 1));
        var solicitudLicitud = CrearContratoPrevencionLavado(
            "RegistrarFormularioLicitudSolicitud",
            ("comando_id", CrearContratoComun("ComandoId", ("valor", Guid.CreateVersion7().ToString("D")))),
            ("transaccion_id", txId.ToString("D")),
            ("contraparte_id", esc.ContraparteSocioId.ToString("D")),
            ("formulario", formularioContrato));

        var respLicitud = await InvocarGrpc(grpc, nameof(PrevencionDeLavadoGrpc.RegistrarFormularioLicitud), solicitudLicitud, contextoGrpc);
        Assert.True(LeerCampo<bool>(respLicitud, "exito"));
        Assert.Equal("2026-11", LeerCampo<string>(respLicitud, "periodo"));
        Assert.Equal("EFECTIVO", LeerCampo<string>(respLicitud, "forma"));
    }

    private (ServicioControlLavadoEnEfectivo Servicio, UnidadDeTrabajo Unidad, FabricaConexiones Fabrica, List<string> LogsMotor) CrearServicio(
        TimeProvider? reloj = null)
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var logsMotor = new List<string>();
        var relojReal = reloj ?? new FakeTimeProvider(AhoraUtc);
        var traductor = new TraductorErrores((c, m, d) => logsMotor.Add($"{c} ({m}): {d}"));
        var unidad = new UnidadDeTrabajo(fabrica, traductor, relojReal);
        var parametros = new ParametrosVigentes(new ConsultaSql(fabrica));
        var limites = new VerificarLimites(unidad, parametros, new LimitesNormativosRepositorio(), traductor);
        var ejecutor = new EjecutorComandoIdempotente(unidad, traductor);

        var servicio = new ServicioControlLavadoEnEfectivo(
            ejecutor,
            unidad,
            parametros,
            new ControlLavadoRepositorio(),
            new AlertaLavadoRepositorio(),
            new FormularioLicitudRepositorio(),
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            traductor,
            relojReal,
            limites);

        return (servicio, unidad, fabrica, logsMotor);
    }

    private EscenarioSembrado SembrarEscenario(
        bool incluirOficialVigente,
        bool incluirOficialSeparado = false,
        bool incluirCuentaAhorro = false)
    {
        var personaCajeroId = Guid.CreateVersion7();
        var cajeroUsuarioId = Guid.CreateVersion7();
        var cajeroSesionId = Guid.CreateVersion7();
        var personaSocioId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var contraparteSocioId = Guid.CreateVersion7();
        var organoId = Guid.CreateVersion7();
        var sesionOrganoId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();
        var personaOficialId = Guid.CreateVersion7();
        var contraparteOficialId = Guid.CreateVersion7();
        var oficialVigenteId = Guid.CreateVersion7();
        var oficialSeparadoId = Guid.CreateVersion7();
        var institucionId = Guid.CreateVersion7();
        var oficinaId = Guid.CreateVersion7();
        var cajaId = Guid.CreateVersion7();
        var turnoId = Guid.CreateVersion7();
        var ejercicioId = Guid.CreateVersion7();
        var periodoOctubreId = Guid.CreateVersion7();
        var periodoNoviembreId = Guid.CreateVersion7();
        var productoAhorroId = Guid.CreateVersion7();
        var versionProductoId = Guid.CreateVersion7();
        var cuentaAhorroId = Guid.CreateVersion7();

        var previa = SesionDePrueba;
        SesionDePrueba = SesionSistema;
        try
        {
            using var cn = AbrirConexion();
            using var tx = cn.BeginTransaction(deferred: false);
            var ahoraUtc = "2026-11-26T08:00:00.000Z";
            var sufijo = Random.Shared.Next(100_000, 999_999).ToString(CultureInfo.InvariantCulture);

            cn.Execute(
                """
                INSERT INTO per_persona (
                    persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                    fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                    actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
                ) VALUES (
                    @personaCajeroId, 'N', 'C', @cedulaCajero, 'Carlos', 'Cajero',
                    '1990-02-10', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                    'EMPLEADO', 'SERVICIOS', 90000, 0, @ahoraUtc
                ), (
                    @personaSocioId, 'N', 'C', @cedulaSocio, 'Luis', 'Socio',
                    '1988-07-15', 'M', 'CASADO', 'ECU', 'ECU', 'SECUNDARIA',
                    'AGRICULTOR', 'AGRICULTURA', 60000, 0, @ahoraUtc
                );

                INSERT INTO aud_usuario (
                    usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
                ) VALUES (
                    @cajeroUsuarioId, @personaCajeroId, @nombreCajero,
                    '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',
                    0, 'ACTIVO', '2026-01-01'
                );

                INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
                VALUES (@cajeroUsuarioId, @rolCajeroId, '2026-01-01', @usuarioSistema);

                INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
                VALUES (@cajeroSesionId, @cajeroUsuarioId, @ahoraUtc, '127.0.0.1', 'Caja-1', 'EXITO', @huellaToken);

                INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
                VALUES (@socioId, @personaSocioId, @numeroSocio, '2024-01-15', 'ACTIVO', 0);

                INSERT INTO pla_contraparte (
                    contraparte_id, persona_id, tipo_rol, nivel_riesgo_actual,
                    frecuencia_actualizacion_meses, ultima_actualizacion, desde, hasta
                ) VALUES (
                    @contraparteSocioId, @personaSocioId, 'SOCIO', 'BAJO', 12, '2026-11-01', '2024-01-15', NULL
                );

                INSERT OR IGNORE INTO reg_provincia (provincia_id, nombre) VALUES ('17', 'Pichincha');
                INSERT OR IGNORE INTO reg_canton (canton_id, provincia_id, nombre) VALUES ('1701', '17', 'Quito');
                INSERT OR IGNORE INTO reg_parroquia (parroquia_id, canton_id, nombre, tipo) VALUES ('170101', '1701', 'Centro', 'URBANA');

                INSERT INTO reg_institucion (
                    institucion_id, ruc, denominacion, tipo_entidad, resolucion_seps, fecha_resolucion,
                    estado_juridico, estado_regularizacion, fecha_limite_regularizacion, telefono, correo_electronico
                ) VALUES (
                    @institucionId, @ruc, 'Caja Comunal Prueba', 'COMUNAL', 'SEPS-001', '2020-01-01',
                    'ACTIVA', 'REGULARIZADA', '2026-12-31', '022000000', 'caja@ejemplo.ec'
                );

                INSERT INTO reg_oficina (oficina_id, institucion_id, parroquia_id, codigo_seps, direccion, exhibe_autorizacion)
                VALUES (@oficinaId, @institucionId, '170101', 'OF-001', 'Av. Principal 100', 1);

                INSERT INTO tes_caja (caja_id, oficina_id, tipo, limite_efectivo)
                VALUES (@cajaId, @oficinaId, 'VENTANILLA', 1000000);

                INSERT INTO tes_turno_caja (
                    turno_id, caja_id, cajero_id, fecha, saldo_inicial, saldo_sistema, estado
                ) VALUES (
                    @turnoId, @cajaId, @cajeroUsuarioId, '2026-11-26', 100000, 100000, 'ABIERTO'
                );

                INSERT INTO con_ejercicio (ejercicio_id, anio, estado)
                VALUES (@ejercicioId, 2026, 'ABIERTO');

                INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado, cerrado_por, fecha_cierre)
                VALUES
                    (@periodoOctubreId, @ejercicioId, 10, 'ABIERTO', NULL, NULL),
                    (@periodoNoviembreId, @ejercicioId, 11, 'ABIERTO', NULL, NULL);
                """,
                new
                {
                    personaCajeroId = personaCajeroId.ToString("D"),
                    cedulaCajero = $"1711{sufijo}",
                    personaSocioId = personaSocioId.ToString("D"),
                    cedulaSocio = $"1712{sufijo}",
                    ahoraUtc,
                    cajeroUsuarioId = cajeroUsuarioId.ToString("D"),
                    nombreCajero = $"cajero.{sufijo}",
                    rolCajeroId = IdRolCajero.ToString("D"),
                    usuarioSistema = UsuarioSistema.ToString("D"),
                    cajeroSesionId = cajeroSesionId.ToString("D"),
                    huellaToken = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
                    socioId = socioId.ToString("D"),
                    numeroSocio = $"SOC-{sufijo}",
                    contraparteSocioId = contraparteSocioId.ToString("D"),
                    institucionId = institucionId.ToString("D"),
                    ruc = $"1790{sufijo}001",
                    oficinaId = oficinaId.ToString("D"),
                    cajaId = cajaId.ToString("D"),
                    turnoId = turnoId.ToString("D"),
                    ejercicioId = ejercicioId.ToString("D"),
                    periodoOctubreId = periodoOctubreId.ToString("D"),
                    periodoNoviembreId = periodoNoviembreId.ToString("D"),
                },
                tx);

            cn.Execute(
                """
                INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
                VALUES (@organoId, 'GOBIERNO', 0, 'SOCIOS');

                INSERT INTO gob_sesion (
                    sesion_id, organo_id, clase, modalidad, inicio, fin,
                    socios_habilitados, presentes, quorum, convocatoria_numero
                ) VALUES (
                    @sesionOrganoId, @organoId, 'ORDINARIA', 'PRESENCIAL',
                    '2026-01-10T15:00:00.000Z', '2026-01-10T17:00:00.000Z',
                    20, 16, 1, 1
                );

                INSERT INTO gob_resolucion_organo (
                    resolucion_id, sesion_id, numero, materia, texto,
                    votos_favor, votos_contra, abstenciones, voto_secreto
                ) VALUES (
                    @resolucionId, @sesionOrganoId, 'RES-OC-001', 'OTRA',
                    'Designación oficial de cumplimiento', 16, 0, 0, 0
                );

                INSERT INTO per_persona (
                    persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                    fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                    actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
                ) VALUES (
                    @personaOficialId, 'N', 'C', @cedulaOficial, 'Elena', 'Oficial',
                    '1985-05-20', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                    'EMPLEADO', 'FINANZAS', 150000, 0, @ahoraUtc
                );

                INSERT INTO pla_contraparte (
                    contraparte_id, persona_id, tipo_rol, nivel_riesgo_actual,
                    frecuencia_actualizacion_meses, ultima_actualizacion, desde, hasta
                ) VALUES (
                    @contraparteOficialId, @personaOficialId, 'EMPLEADO', 'BAJO', 12, '2026-11-01', '2026-01-15', NULL
                );
                """,
                new
                {
                    organoId = organoId.ToString("D"),
                    sesionOrganoId = sesionOrganoId.ToString("D"),
                    resolucionId = resolucionId.ToString("D"),
                    personaOficialId = personaOficialId.ToString("D"),
                    cedulaOficial = $"1713{sufijo}",
                    ahoraUtc,
                    contraparteOficialId = contraparteOficialId.ToString("D"),
                },
                tx);

            if (incluirOficialSeparado)
            {
                cn.Execute(
                    """
                    INSERT INTO pla_oficial_cumplimiento (
                        oficial_id, contraparte_id, modalidad, calidad, resolucion_designacion_id,
                        numero_calificacion_seps, fecha_calificacion, vigencia_hasta, codigo_uafe,
                        horas_capacitacion_pla, fecha_separacion
                    ) VALUES (
                        @oficialSeparadoId, @contraparteOficialId, 'INTERNO', 'TITULAR', @resolucionId,
                        'SEPS-OC-OLD', '2025-01-15', '2027-01-15', 'UAFE-OLD', 40, '2026-10-01'
                    );
                    """,
                    new
                    {
                        oficialSeparadoId = oficialSeparadoId.ToString("D"),
                        contraparteOficialId = contraparteOficialId.ToString("D"),
                        resolucionId = resolucionId.ToString("D"),
                    },
                    tx);
            }

            if (incluirOficialVigente)
            {
                cn.Execute(
                    """
                    INSERT INTO pla_oficial_cumplimiento (
                        oficial_id, contraparte_id, modalidad, calidad, resolucion_designacion_id,
                        numero_calificacion_seps, fecha_calificacion, vigencia_hasta, codigo_uafe,
                        horas_capacitacion_pla, fecha_separacion
                    ) VALUES (
                        @oficialVigenteId, @contraparteOficialId, 'INTERNO', 'TITULAR', @resolucionId,
                        'SEPS-OC-2026', '2026-01-15', '2028-01-15', 'UAFE-001', 40, NULL
                    );
                    """,
                    new
                    {
                        oficialVigenteId = oficialVigenteId.ToString("D"),
                        contraparteOficialId = contraparteOficialId.ToString("D"),
                        resolucionId = resolucionId.ToString("D"),
                    },
                    tx);
            }

            if (incluirCuentaAhorro)
            {
                cn.Execute(
                    """
                    INSERT INTO cmp_producto_financiero (
                        producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, vigente_desde
                    ) VALUES (
                        @productoAhorroId, 'AHORRO', @codigoProducto, 'Ahorro Vista Prueba', 'EN_EVALUACION', 0, '2026-01-01'
                    );
                    INSERT INTO pla_evaluacion_riesgo_producto(evaluacion_riesgo_id,producto_id,riesgos_identificados,nivel_riesgo,controles,fecha)
                    VALUES(@productoAhorroId,@productoAhorroId,'Riesgo','BAJO','Control','2025-01-01');
                    UPDATE cmp_producto_financiero SET estado='ACTIVO', evaluacion_riesgo_id=@productoAhorroId WHERE producto_id=@productoAhorroId;

                    INSERT INTO aho_version_producto (
                        version_producto_id, producto_id, codigo, activo, retirable, saldo_minimo
                    ) VALUES (
                        @versionProductoId, @productoAhorroId, 'VISTA', 1, 1, 0
                    );

                    INSERT INTO aho_cuenta_ahorro (
                        cuenta_ahorro_id, socio_id, numero_cuenta, tipo_cuenta, tipo_deposito, fecha_apertura,
                        saldo_contable, saldo_bloqueado, interes_acumulado, saldo_promedio_mes, estado
                    ) VALUES (
                        @cuentaAhorroId, @socioId, @numeroCuenta, 'V', 'DA', '2026-01-20',
                        0, 0, 0, 0, 'ACTIVA'
                    );

                    INSERT INTO aho_contrato_ahorro (cuenta_ahorro_id, version_producto_id) VALUES (@cuentaAhorroId, @versionProductoId);
                    """,
                    new
                    {
                        productoAhorroId = productoAhorroId.ToString("D"),
                        codigoProducto = $"AHO-{sufijo}",
                        versionProductoId = versionProductoId.ToString("D"),
                        cuentaAhorroId = cuentaAhorroId.ToString("D"),
                        socioId = socioId.ToString("D"),
                        numeroCuenta = $"CTA-{sufijo}",
                    },
                    tx);
            }

            tx.Commit();
            return new EscenarioSembrado(
                new UsuarioSembrado(cajeroUsuarioId, cajeroSesionId, $"cajero.{sufijo}"),
                personaSocioId,
                socioId,
                contraparteSocioId,
                turnoId,
                periodoOctubreId,
                periodoNoviembreId,
                resolucionId,
                contraparteOficialId,
                incluirOficialVigente ? oficialVigenteId : null,
                incluirOficialSeparado ? oficialSeparadoId : null,
                incluirCuentaAhorro ? cuentaAhorroId : null,
                incluirCuentaAhorro ? versionProductoId : null);
        }
        finally
        {
            SesionDePrueba = previa;
        }
    }

    private void DesignarOficialVigente(Guid resolucionId, Guid contraparteOficialId)
    {
        var previa = SesionDePrueba;
        SesionDePrueba = SesionSistema;
        try
        {
            using var cn = AbrirConexion();
            using var tx = cn.BeginTransaction(deferred: false);
            cn.Execute(
                """
                INSERT INTO pla_oficial_cumplimiento (
                    oficial_id, contraparte_id, modalidad, calidad, resolucion_designacion_id,
                    numero_calificacion_seps, fecha_calificacion, vigencia_hasta, codigo_uafe,
                    horas_capacitacion_pla, fecha_separacion
                ) VALUES (
                    @oficialId, @contraparteId, 'INTERNO', 'TITULAR', @resolucionId,
                    'SEPS-OC-NEW', '2026-11-26', '2028-11-26', 'UAFE-002', 40, NULL
                );
                """,
                new
                {
                    oficialId = Guid.CreateVersion7().ToString("D"),
                    contraparteId = contraparteOficialId.ToString("D"),
                    resolucionId = resolucionId.ToString("D"),
                },
                tx);
            tx.Commit();
        }
        finally
        {
            SesionDePrueba = previa;
        }
    }

    private Guid SembrarTransaccion(
        EscenarioSembrado esc,
        Guid tipoId,
        long valorCentavos,
        DateOnly fechaContable,
        string estado = "V")
    {
        var previa = SesionDePrueba;
        SesionDePrueba = SesionSistema;
        try
        {
            using var cn = AbrirConexion();
            using var tx = cn.BeginTransaction(deferred: false);

            var asientoId = Guid.CreateVersion7();
            var txId = Guid.CreateVersion7();
            var periodoId = fechaContable.Month == 10 ? esc.PeriodoOctubreId : esc.PeriodoNoviembreId;
            var fechaTexto = fechaContable.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var afectaEfectivo = cn.ExecuteScalar<long>(
                "SELECT afecta_efectivo FROM tes_tipo_transaccion WHERE tipo_id = @tipoId;",
                new { tipoId = tipoId.ToString("D") },
                tx) != 0;

            cn.Execute(
                """
                INSERT INTO con_asiento_contable (
                    asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                    total_debe, total_haber, estado, elaborado_por, aprobado_por, hash_registro
                ) VALUES (
                    @asientoId, @numeroAsiento, @periodoId, @fecha, 'DIARIO', 'AUTOMATICO',
                    'Transacción sembrada prueba PLA', @valor, @valor, 'BORRADOR',
                    @usuarioSistema, NULL, @hashAsiento
                );

                INSERT INTO con_asiento_detalle (
                    detalle_id, asiento_id, cuenta_contable_id, socio_id, debe, haber, referencia
                ) VALUES
                    (@d1, @asientoId, @ctaDebe, @socioId, @valor, 0, 'Debe'),
                    (@d2, @asientoId, @ctaHaber, @socioId, 0, @valor, 'Haber');

                UPDATE con_asiento_contable
                SET estado = 'APROBADO', aprobado_por = @usuarioSistema
                WHERE asiento_id = @asientoId;

                INSERT INTO tes_transaccion (
                    transaccion_id, comprobante, turno_id, tipo_id, socio_id, proveedor_id,
                    documento_soporte, fecha_contable, fecha_hora_real, valor, estado,
                    reversa_de_id, motivo_reverso, registrado_por, aprobado_por, asiento_id, hash_registro
                ) VALUES (
                    @txId, @comprobante, @turnoId, @tipoId, @socioId, NULL,
                    'DOC-PLA', @fecha, @fechaHora, @valor, 'V',
                    NULL, NULL, @usuarioSistema, NULL, @asientoId, @hashTx
                );
                """,
                new
                {
                    asientoId = asientoId.ToString("D"),
                    numeroAsiento = "ASI-" + asientoId.ToString("N")[^12..],
                    periodoId = periodoId.ToString("D"),
                    fecha = fechaTexto,
                    valor = valorCentavos,
                    usuarioSistema = UsuarioSistema.ToString("D"),
                    hashAsiento = Convert.ToHexStringLower(SHA256.HashData(asientoId.ToByteArray())),
                    d1 = Guid.CreateVersion7().ToString("D"),
                    d2 = Guid.CreateVersion7().ToString("D"),
                    ctaDebe = SemillaContablePrueba.CuentaEfectivo110105.ToString("D"),
                    ctaHaber = SemillaContablePrueba.CuentaDepositosAhorro210135.ToString("D"),
                    socioId = esc.SocioId.ToString("D"),
                    txId = txId.ToString("D"),
                    comprobante = "CMP-" + txId.ToString("N")[^12..],
                    turnoId = afectaEfectivo ? esc.TurnoId.ToString("D") : null,
                    tipoId = tipoId.ToString("D"),
                    fechaHora = fechaTexto + "T10:00:00.000Z",
                    hashTx = Convert.ToHexStringLower(SHA256.HashData(txId.ToByteArray())),
                },
                tx);

            if (estado == "R")
            {
                var asientoRevId = Guid.CreateVersion7();
                var txRevId = Guid.CreateVersion7();
                cn.Execute(
                    """
                    INSERT INTO con_asiento_contable (
                        asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                        total_debe, total_haber, estado, elaborado_por, aprobado_por, revierte_asiento_id, motivo_reverso, hash_registro
                    ) VALUES (
                        @asientoRevId, @numeroAsientoRev, @periodoId, @fecha, 'REVERSO', 'AUTOMATICO',
                        'Reverso transacción prueba PLA', @valor, @valor, 'BORRADOR',
                        @usuarioSistema, NULL, @asientoId, 'Reverso de prueba', @hashAsientoRev
                    );

                    INSERT INTO con_asiento_detalle (
                        detalle_id, asiento_id, cuenta_contable_id, socio_id, debe, haber, referencia
                    ) VALUES
                        (@d1, @asientoRevId, @ctaDebe, @socioId, 0, @valor, 'Reverso debe'),
                        (@d2, @asientoRevId, @ctaHaber, @socioId, @valor, 0, 'Reverso haber');

                    UPDATE con_asiento_contable
                    SET estado = 'APROBADO', aprobado_por = @usuarioSistema
                    WHERE asiento_id = @asientoRevId;

                    INSERT INTO tes_transaccion (
                        transaccion_id, comprobante, turno_id, tipo_id, socio_id, proveedor_id,
                        documento_soporte, fecha_contable, fecha_hora_real, valor, estado,
                        reversa_de_id, motivo_reverso, registrado_por, aprobado_por, asiento_id, hash_registro
                    ) VALUES (
                        @txRevId, @comprobanteRev, @turnoId, @tipoId, @socioId, NULL,
                        'REV-PLA', @fecha, @fechaHora, @valor, 'V',
                        @txId, 'Reverso de prueba', @usuarioSistema, NULL, @asientoRevId, @hashTxRev
                    );

                    UPDATE tes_transaccion SET estado = 'R' WHERE transaccion_id = @txId;
                    """,
                    new
                    {
                        asientoRevId = asientoRevId.ToString("D"),
                        numeroAsientoRev = "ASI-" + asientoRevId.ToString("N")[^12..],
                        periodoId = periodoId.ToString("D"),
                        fecha = fechaTexto,
                        valor = valorCentavos,
                        usuarioSistema = UsuarioSistema.ToString("D"),
                        asientoId = asientoId.ToString("D"),
                        hashAsientoRev = Convert.ToHexStringLower(SHA256.HashData(asientoRevId.ToByteArray())),
                        d1 = Guid.CreateVersion7().ToString("D"),
                        d2 = Guid.CreateVersion7().ToString("D"),
                        ctaDebe = SemillaContablePrueba.CuentaEfectivo110105.ToString("D"),
                        ctaHaber = SemillaContablePrueba.CuentaDepositosAhorro210135.ToString("D"),
                        socioId = esc.SocioId.ToString("D"),
                        txRevId = txRevId.ToString("D"),
                        comprobanteRev = "CMP-" + txRevId.ToString("N")[^12..],
                        turnoId = afectaEfectivo ? esc.TurnoId.ToString("D") : null,
                        tipoId = tipoId.ToString("D"),
                        fechaHora = fechaTexto + "T10:05:00.000Z",
                        txId = txId.ToString("D"),
                        hashTxRev = Convert.ToHexStringLower(SHA256.HashData(txRevId.ToByteArray())),
                    },
                    tx);
            }

            tx.Commit();
            return txId;
        }
        finally
        {
            SesionDePrueba = previa;
        }
    }

    private static Guid InsertarTransaccionEnTx(
        ITransaccionUnidadDeTrabajo tx,
        EscenarioSembrado esc,
        Guid tipoId,
        long valorCentavos,
        DateOnly fechaContable)
    {
        var asientoId = Guid.CreateVersion7();
        var txId = Guid.CreateVersion7();
        var periodoId = fechaContable.Month == 10 ? esc.PeriodoOctubreId : esc.PeriodoNoviembreId;
        var fechaTexto = fechaContable.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        using (new SesionActual().AmbitoSistema())
        {
            tx.Conexion.Execute(
                """
                INSERT INTO con_asiento_contable (
                    asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                    total_debe, total_haber, estado, elaborado_por, aprobado_por, hash_registro
                ) VALUES (
                    @asientoId, @numeroAsiento, @periodoId, @fecha, 'DIARIO', 'AUTOMATICO',
                    'Transacción en tx para licitud', @valor, @valor, 'BORRADOR',
                    @usuarioSistema, NULL, @hashAsiento
                );

                INSERT INTO con_asiento_detalle (
                    detalle_id, asiento_id, cuenta_contable_id, socio_id, debe, haber, referencia
                ) VALUES
                    (@d1, @asientoId, @ctaDebe, @socioId, @valor, 0, 'Debe'),
                    (@d2, @asientoId, @ctaHaber, @socioId, 0, @valor, 'Haber');

                UPDATE con_asiento_contable
                SET estado = 'APROBADO', aprobado_por = @usuarioSistema
                WHERE asiento_id = @asientoId;
                """,
                new
                {
                    asientoId = asientoId.ToString("D"),
                    numeroAsiento = "ASI-" + asientoId.ToString("N")[^12..],
                    periodoId = periodoId.ToString("D"),
                    fecha = fechaTexto,
                    valor = valorCentavos,
                    usuarioSistema = UsuarioSistema.ToString("D"),
                    hashAsiento = Convert.ToHexStringLower(SHA256.HashData(asientoId.ToByteArray())),
                    d1 = Guid.CreateVersion7().ToString("D"),
                    d2 = Guid.CreateVersion7().ToString("D"),
                    ctaDebe = SemillaContablePrueba.CuentaEfectivo110105.ToString("D"),
                    ctaHaber = SemillaContablePrueba.CuentaDepositosAhorro210135.ToString("D"),
                    socioId = esc.SocioId.ToString("D"),
                },
                tx.Transaccion);
        }

        tx.Conexion.Execute(
            """
            INSERT INTO tes_transaccion (
                transaccion_id, comprobante, turno_id, tipo_id, socio_id, proveedor_id,
                documento_soporte, fecha_contable, fecha_hora_real, valor, estado,
                reversa_de_id, motivo_reverso, registrado_por, aprobado_por, asiento_id, hash_registro
            ) VALUES (
                @txId, @comprobante, @turnoId, @tipoId, @socioId, NULL,
                'DOC-TX', @fecha, @fechaHora, @valor, 'V',
                NULL, NULL, @cajeroId, NULL, @asientoId, @hashTx
            );
            """,
            new
            {
                asientoId = asientoId.ToString("D"),
                fecha = fechaTexto,
                valor = valorCentavos,
                cajeroId = esc.Cajero.UsuarioId.ToString("D"),
                socioId = esc.SocioId.ToString("D"),
                txId = txId.ToString("D"),
                comprobante = "CMP-" + txId.ToString("N")[^12..],
                turnoId = esc.TurnoId.ToString("D"),
                tipoId = tipoId.ToString("D"),
                fechaHora = fechaTexto + "T11:00:00.000Z",
                hashTx = Convert.ToHexStringLower(SHA256.HashData(txId.ToByteArray())),
            },
            tx.Transaccion);

        return txId;
    }

    private void SembrarMovimientoAhorro(
        EscenarioSembrado esc,
        Guid tipoId,
        string naturaleza,
        long valorCentavos,
        DateOnly fechaValor)
    {
        var previa = SesionDePrueba;
        SesionDePrueba = SesionSistema;
        try
        {
            using var cn = AbrirConexion();
            using var tx = cn.BeginTransaction(deferred: false);

            var asientoId = Guid.CreateVersion7();
            var txId = Guid.CreateVersion7();
            var movId = Guid.CreateVersion7();
            var fechaTexto = fechaValor.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var cuentaId = esc.CuentaAhorroId!.Value.ToString("D");
            var versionProductoId = esc.VersionProductoId!.Value.ToString("D");

            var ultimaSecuencia = cn.ExecuteScalar<long>(
                "SELECT COALESCE(MAX(secuencia_movimiento), 0) FROM aho_movimiento_ahorro WHERE cuenta_ahorro_id = @cuentaId;",
                new { cuentaId },
                tx);
            var saldoAnterior = cn.ExecuteScalar<long>(
                """
                SELECT COALESCE(
                    (SELECT saldo_resultante
                     FROM aho_movimiento_ahorro
                     WHERE cuenta_ahorro_id = @cuentaId AND version_producto_id = @versionProductoId
                     ORDER BY secuencia_movimiento DESC
                     LIMIT 1),
                    0);
                """,
                new { cuentaId, versionProductoId },
                tx);
            var nuevoSaldo = naturaleza == "C" ? saldoAnterior + valorCentavos : saldoAnterior - valorCentavos;

            cn.Execute(
                """
                INSERT INTO con_asiento_contable (
                    asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                    total_debe, total_haber, estado, elaborado_por, aprobado_por, hash_registro
                ) VALUES (
                    @asientoId, @numeroAsiento, @periodoId, @fecha, 'DIARIO', 'AUTOMATICO',
                    'Movimiento ahorro prueba RESU', @valor, @valor, 'BORRADOR',
                    @usuarioSistema, NULL, @hashAsiento
                );

                INSERT INTO con_asiento_detalle (
                    detalle_id, asiento_id, cuenta_contable_id, socio_id, debe, haber, referencia
                ) VALUES
                    (@d1, @asientoId, @ctaDebe, @socioId, @valor, 0, 'Debe'),
                    (@d2, @asientoId, @ctaHaber, @socioId, 0, @valor, 'Haber');

                UPDATE con_asiento_contable
                SET estado = 'APROBADO', aprobado_por = @usuarioSistema
                WHERE asiento_id = @asientoId;

                INSERT INTO tes_transaccion (
                    transaccion_id, comprobante, turno_id, tipo_id, socio_id, proveedor_id,
                    documento_soporte, fecha_contable, fecha_hora_real, valor, estado,
                    reversa_de_id, motivo_reverso, registrado_por, aprobado_por, asiento_id, hash_registro
                ) VALUES (
                    @txId, @comprobante, @turnoId, @tipoId, @socioId, NULL,
                    'DOC-AHO', @fecha, @fechaHora, @valor, 'V',
                    NULL, NULL, @usuarioSistema, NULL, @asientoId, @hashTx
                );

                INSERT INTO aho_movimiento_ahorro (
                    movimiento_id, transaccion_id, cuenta_ahorro_id, version_producto_id,
                    naturaleza, valor, saldo_resultante, fecha_valor, secuencia_movimiento
                ) VALUES (
                    @movId, @txId, @cuentaId, @versionProductoId,
                    @naturaleza, @valor, @saldoResultante, @fecha, @secuencia
                );


                UPDATE aho_cuenta_ahorro
                SET saldo_contable = @saldoResultante,
                    fecha_ultimo_movimiento = @fecha
                WHERE cuenta_ahorro_id = @cuentaId;
                """,
                new
                {
                    asientoId = asientoId.ToString("D"),
                    numeroAsiento = "ASI-" + asientoId.ToString("N")[^12..],
                    periodoId = esc.PeriodoNoviembreId.ToString("D"),
                    fecha = fechaTexto,
                    valor = valorCentavos,
                    usuarioSistema = UsuarioSistema.ToString("D"),
                    hashAsiento = Convert.ToHexStringLower(SHA256.HashData(asientoId.ToByteArray())),
                    d1 = Guid.CreateVersion7().ToString("D"),
                    d2 = Guid.CreateVersion7().ToString("D"),
                    ctaDebe = SemillaContablePrueba.CuentaEfectivo110105.ToString("D"),
                    ctaHaber = SemillaContablePrueba.CuentaDepositosAhorro210135.ToString("D"),
                    socioId = esc.SocioId.ToString("D"),
                    txId = txId.ToString("D"),
                    comprobante = "CMP-" + txId.ToString("N")[^12..],
                    turnoId = esc.TurnoId.ToString("D"),
                    tipoId = tipoId.ToString("D"),
                    fechaHora = fechaTexto + "T10:00:00.000Z",
                    hashTx = Convert.ToHexStringLower(SHA256.HashData(txId.ToByteArray())),
                    movId = movId.ToString("D"),
                    cuentaId,
                    versionProductoId,
                    naturaleza,
                    saldoResultante = nuevoSaldo,
                    secuencia = ultimaSecuencia + 1,
                },
                tx);

            tx.Commit();
        }
        finally
        {
            SesionDePrueba = previa;
        }
    }

    private static IDisposable EstablecerSesion(UsuarioSembrado usuario) =>
        SesionActual.Establecer(
            usuario.UsuarioId,
            usuario.NombreUsuario,
            usuario.SesionId,
            ["CAJERO"]);

    private static void AssertCadenaIntegra(SqliteConnection conexion) =>
        Assert.Equal(0L, conexion.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));

    private static IMessage CrearContratoPrevencionLavado(string nombre, params (string Campo, object Valor)[] valores) =>
        ServicioDefinirProductoDeAhorroPruebas.CrearContrato("PrevencionLavado." + nombre, valores);

    private static IMessage CrearContratoComun(string nombre, params (string Campo, object Valor)[] valores) =>
        ServicioDefinirProductoDeAhorroPruebas.CrearContrato("Comun." + nombre, valores);

    private static T LeerCampo<T>(IMessage mensaje, string campo)
    {
        var descriptor = mensaje.Descriptor.FindFieldByName(campo)
            ?? throw new InvalidOperationException($"No existe el campo '{campo}' en '{mensaje.Descriptor.FullName}'.");
        return (T)descriptor.Accessor.GetValue(mensaje);
    }

    private static async Task<IMessage> InvocarGrpc(
        PrevencionDeLavadoGrpc grpc,
        string metodoNombre,
        IMessage solicitud,
        ServerCallContext llamada)
    {
        var metodo = typeof(PrevencionDeLavadoGrpc).GetMethod(metodoNombre)!;
        dynamic tarea = metodo.Invoke(grpc, [solicitud, llamada])!;
        return (IMessage)await tarea;
    }

    private sealed record UsuarioSembrado(Guid UsuarioId, Guid SesionId, string NombreUsuario);

    private sealed record EscenarioSembrado(
        UsuarioSembrado Cajero,
        Guid PersonaSocioId,
        Guid SocioId,
        Guid ContraparteSocioId,
        Guid TurnoId,
        Guid PeriodoOctubreId,
        Guid PeriodoNoviembreId,
        Guid ResolucionId,
        Guid ContraparteOficialId,
        Guid? OficialVigenteId,
        Guid? OficialSeparadoId,
        Guid? CuentaAhorroId,
        Guid? VersionProductoId);

    private sealed class EntornoPrueba : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "SICAFIN.Pruebas";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }

    private sealed class ContextoGrpcPrueba(CancellationToken cancellationToken) : ServerCallContext
    {
        private readonly Metadata _requestHeaders = [];
        private readonly Metadata _responseTrailers = [];
        private readonly AuthContext _authContext = new("prueba", []);

        protected override string MethodCore => "/sicafin.prevencion_lavado.v1.ServicioPrevencionDeLavado/Prueba";
        protected override string HostCore => "localhost";
        protected override string PeerCore => "ipv4:127.0.0.1";
        protected override DateTime DeadlineCore => DateTime.UtcNow.AddMinutes(5);
        protected override Metadata RequestHeadersCore => _requestHeaders;
        protected override CancellationToken CancellationTokenCore => cancellationToken;
        protected override Metadata ResponseTrailersCore => _responseTrailers;
        protected override Status StatusCore { get; set; }
        protected override WriteOptions? WriteOptionsCore { get; set; }
        protected override AuthContext AuthContextCore => _authContext;

        protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) =>
            throw new NotSupportedException();

        protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) => Task.CompletedTask;
    }
}
