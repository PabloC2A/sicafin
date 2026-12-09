using Dapper;
using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Regulacion;

using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Dominio.Regulacion;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-85")]
public sealed class ValidadorLimitesArranquePruebas
{
    private static ParametrosLimitesNormativos CrearParametrosArranque(
        bool? regimenArranque = true,
        int? minSocios = 20,
        long? minDepositosCentavos = 5_000_000L,
        long pctAhorroCentesimas = 500L) =>
        new(
            PctAhorroSocio: Tasa.DeCentesimasDePorcentaje(pctAhorroCentesimas),
            Lim5RegimenArranque: regimenArranque,
            Lim5MinSociosConSaldo: minSocios,
            Lim5MinTotalDepositos: minDepositosCentavos is { } c ? Dinero.DeCentavos(c) : null);

    [Fact]
    [Trait("Criterio", "DEC-72")]
    public void AhorroPorSocio_RegimenArranqueActivoConSociosBajoMinimo_PermiteSinBloquear()
    {
        var parametros = CrearParametrosArranque(regimenArranque: true, minSocios: 20, minDepositosCentavos: 5_000_000L);
        var contexto = new ContextoLimitesPrudenciales(
            AhorroSocioProyectado: Dinero.DeDolares(15_000m),
            DepositosTotales: Dinero.DeDolares(60_000m),
            SociosConSaldoActuales: 19,
            TotalDepositosActuales: Dinero.DeDolares(60_000m));

        var resultado = ValidadorLimites.EvaluarLimitesPrudenciales(contexto, parametros);

        Assert.True(resultado.EsExito);
        Assert.True(resultado.Valor.Permitida);
        var evaluacion = Assert.Single(resultado.Valor.Evaluaciones);
        Assert.Equal(TipoLimiteNormativo.AhorroPorSocio, evaluacion.Tipo);
        Assert.Equal(NivelEvaluacionLimite.Permitido, evaluacion.Nivel);
        Assert.True(evaluacion.ExcepcionArranqueAplicada);
        Assert.True(evaluacion.AlertaRepresentanteLegal);
        Assert.False(evaluacion.AlertaOficialCumplimiento);
        Assert.True(resultado.Valor.AlertaRepresentanteLegal);
        Assert.False(resultado.Valor.AlertaOficialCumplimiento);
        Assert.Null(evaluacion.CodigoError);
        Assert.Contains("régimen de arranque", evaluacion.Mensaje, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "DEC-72")]
    public void AhorroPorSocio_RegimenArranqueActivoConDepositosBajoMinimo_PermiteSinBloquear()
    {
        var parametros = CrearParametrosArranque(regimenArranque: true, minSocios: 20, minDepositosCentavos: 5_000_000L);
        var contexto = new ContextoLimitesPrudenciales(
            AhorroSocioProyectado: Dinero.DeDolares(10_000m),
            DepositosTotales: Dinero.DeDolares(40_000m),
            SociosConSaldoActuales: 25);

        var resultado = ValidadorLimites.EvaluarLimitesPrudenciales(contexto, parametros);

        Assert.True(resultado.EsExito);
        Assert.True(resultado.Valor.Permitida);
        var evaluacion = Assert.Single(resultado.Valor.Evaluaciones);
        Assert.Equal(NivelEvaluacionLimite.Permitido, evaluacion.Nivel);
        Assert.True(evaluacion.ExcepcionArranqueAplicada);
        Assert.True(evaluacion.AlertaRepresentanteLegal);
        Assert.False(evaluacion.AlertaOficialCumplimiento);
        Assert.Null(evaluacion.CodigoError);
    }

    [Fact]
    [Trait("Criterio", "DEC-72")]
    public void AhorroPorSocio_RegimenArranqueConMinimoDepositosCeroEnSemilla_PermiteSinBloquear()
    {
        var parametros = CrearParametrosArranque(regimenArranque: true, minSocios: 20, minDepositosCentavos: 0L);
        var contexto = new ContextoLimitesPrudenciales(
            AhorroSocioProyectado: Dinero.DeDolares(5_000m),
            DepositosTotales: Dinero.DeDolares(10_000m),
            SociosConSaldoActuales: 30,
            TotalDepositosActuales: Dinero.DeDolares(10_000m));

        var resultado = ValidadorLimites.EvaluarLimitesPrudenciales(contexto, parametros);

        Assert.True(resultado.EsExito);
        Assert.True(resultado.Valor.Permitida);
        var evaluacion = Assert.Single(resultado.Valor.Evaluaciones);
        Assert.Equal(NivelEvaluacionLimite.Permitido, evaluacion.Nivel);
        Assert.True(evaluacion.ExcepcionArranqueAplicada);
        Assert.True(evaluacion.AlertaRepresentanteLegal);
        Assert.False(evaluacion.AlertaOficialCumplimiento);
    }

    [Fact]
    [Trait("Criterio", "DEC-72")]
    public void AhorroPorSocio_RegimenArranqueConAmbosMinimosAlcanzados_BloqueaConCodigoAhorroSocio()
    {
        var parametros = CrearParametrosArranque(regimenArranque: true, minSocios: 20, minDepositosCentavos: 5_000_000L);
        var contexto = new ContextoLimitesPrudenciales(
            AhorroSocioProyectado: Dinero.DeDolares(3_000m),
            DepositosTotales: Dinero.DeDolares(50_000m),
            SociosConSaldoActuales: 20,
            TotalDepositosActuales: Dinero.DeDolares(50_000m));

        var resultado = ValidadorLimites.EvaluarLimitesPrudenciales(contexto, parametros);

        Assert.True(resultado.EsExito);
        Assert.False(resultado.Valor.Permitida);
        Assert.NotNull(resultado.Valor.Bloqueo);
        Assert.Equal(TipoLimiteNormativo.AhorroPorSocio, resultado.Valor.Bloqueo.Tipo);
        Assert.Equal(ValidadorLimites.CodigoErrorLimiteAhorroSocio, resultado.Valor.Bloqueo.CodigoError);
        Assert.False(resultado.Valor.Bloqueo.ExcepcionArranqueAplicada);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(null)]
    [Trait("Criterio", "DEC-72")]
    public void AhorroPorSocio_SinRegimenArranque_MantieneBloqueoAunqueHayaPocosSocios(bool? regimenArranque)
    {
        var parametros = CrearParametrosArranque(regimenArranque: regimenArranque, minSocios: 20, minDepositosCentavos: 5_000_000L);
        var contexto = new ContextoLimitesPrudenciales(
            AhorroSocioProyectado: Dinero.DeDolares(5_000m),
            DepositosTotales: Dinero.DeDolares(20_000m),
            SociosConSaldoActuales: 3,
            TotalDepositosActuales: Dinero.DeDolares(20_000m));

        var resultado = ValidadorLimites.EvaluarLimitesPrudenciales(contexto, parametros);

        Assert.True(resultado.EsExito);
        Assert.False(resultado.Valor.Permitida);
        Assert.Equal(ValidadorLimites.CodigoErrorLimiteAhorroSocio, resultado.Valor.Bloqueo!.CodigoError);
    }

    [Fact]
    [Trait("Criterio", "DEC-72")]
    public void AhorroPorSocio_RegimenArranqueDentroDelLimite_ConservaAlertaNoventaPorCiento()
    {
        var parametros = CrearParametrosArranque(regimenArranque: true, minSocios: 20, minDepositosCentavos: 5_000_000L);
        var contexto = new ContextoLimitesPrudenciales(
            AhorroSocioProyectado: Dinero.DeDolares(450m),
            DepositosTotales: Dinero.DeDolares(10_000m),
            SociosConSaldoActuales: 5,
            TotalDepositosActuales: Dinero.DeDolares(10_000m));

        var resultado = ValidadorLimites.EvaluarLimitesPrudenciales(contexto, parametros);

        Assert.True(resultado.EsExito);
        Assert.True(resultado.Valor.Permitida);
        var evaluacion = Assert.Single(resultado.Valor.Evaluaciones);
        Assert.Equal(NivelEvaluacionLimite.AlertaNoventaPorCiento, evaluacion.Nivel);
        Assert.False(evaluacion.ExcepcionArranqueAplicada);
        Assert.True(resultado.Valor.AlertaRepresentanteLegal);
    }

    [Fact]
    [Trait("Criterio", "DEC-72")]
    public void AhorroPorSocio_ValoresNegativosEnContextoOParametrosArranque_DevuelveErrorFuncional()
    {
        var contextoNegativo = new ContextoLimitesPrudenciales(
            AhorroSocioProyectado: Dinero.DeDolares(1_000m),
            DepositosTotales: Dinero.DeDolares(10_000m),
            SociosConSaldoActuales: -1);
        var resContexto = ValidadorLimites.EvaluarLimitesPrudenciales(contextoNegativo, CrearParametrosArranque());

        Assert.True(resContexto.EsFallo);
        Assert.Equal(ValidadorLimites.CodigoErrorContextoInvalido, resContexto.Error.Codigo);

        var resParametro = ValidadorLimites.EvaluarLimitesPrudenciales(
            new ContextoLimitesPrudenciales(
                AhorroSocioProyectado: Dinero.DeDolares(1_000m),
                DepositosTotales: Dinero.DeDolares(10_000m),
                SociosConSaldoActuales: 5),
            CrearParametrosArranque(minSocios: -1));

        Assert.True(resParametro.EsFallo);
        Assert.Equal(ValidadorLimites.CodigoErrorParametroInvalido, resParametro.Error.Codigo);
    }
}

[Trait("Categoria", "Integracion")]
[Trait("Historia", "U-01")]
public sealed class ParametrosArranqueIntegracionPruebas : BaseDePrueba
{
    private ParametrosVigentes CrearRepositorio()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            () => SesionDePrueba);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return new ParametrosVigentes(new ConsultaSql(fabrica));
    }

    [Fact]
    [Trait("Criterio", "DEC-72")]
    public async Task LectoresArranqueSembrados_DevuelvenValoresTipadosDeSemilla()
    {
        var ct = TestContext.Current.CancellationToken;
        var parametros = CrearRepositorio();
        var fecha = new DateOnly(2026, 11, 26);

        var regimen = await parametros.Lim5RegimenArranque(fecha, ct);
        var minSocios = await parametros.Lim5MinSociosConSaldo(fecha, ct);
        var minDepositos = await parametros.Lim5MinTotalDepositos(fecha, ct);
        var moraJudicial = await parametros.DiasMoraJudicial(fecha, ct);
        var suspensionDatos = await parametros.PlazoSuspensionDatos(fecha, ct);

        Assert.True(regimen.EsExito);
        Assert.True(regimen.Valor);
        Assert.True(minSocios.EsExito);
        Assert.Equal(20, minSocios.Valor);
        Assert.True(minDepositos.EsExito);
        Assert.Equal(Dinero.Cero, minDepositos.Valor);
        Assert.True(moraJudicial.EsExito);
        Assert.Equal(180, moraJudicial.Valor);
        Assert.True(suspensionDatos.EsExito);
        Assert.Equal(3, suspensionDatos.Valor);

        var paramSuspension = await parametros.ObtenerVigente("PLAZO_SUSPENSION_DATOS", fecha, ct);
        Assert.NotNull(paramSuspension);
        Assert.Equal("DIAS_TERMINO", paramSuspension.Unidad);

        var paramRegistroDignatario = await parametros.ObtenerVigente("PLAZO_REGISTRO_DIGNATARIO_SEPS", fecha, ct);
        Assert.NotNull(paramRegistroDignatario);
        Assert.Equal(5L, paramRegistroDignatario.Valor);
        Assert.Equal("DIAS_TERMINO", paramRegistroDignatario.Unidad);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-8")]
    public async Task SemillaContablePrueba_AseguraMatrizYParametrosDeFormaIdempotente()
    {
        var ct = TestContext.Current.CancellationToken;
        SesionDePrueba = SemillaContablePrueba.SesionSistemaId;
        var parametros = CrearRepositorio();
        var fecha = new DateOnly(2026, 11, 26);

        using (var cn = AbrirConexion())
        {
            SemillaContablePrueba.AsegurarTodoBase(cn);
            using var tx = cn.BeginTransaction(deferred: false);
            SemillaContablePrueba.AsegurarTodoBase(tx);
            tx.Commit();

            var filasMatriz = await cn.ExecuteScalarAsync<long>(
                new CommandDefinition("SELECT count(*) FROM con_matriz_contable;", cancellationToken: ct));
            Assert.Equal(41L, filasMatriz);

            var cadenaRota = await cn.ExecuteScalarAsync<long>(
                new CommandDefinition("SELECT count(*) FROM v_aud_cadena_rota;", cancellationToken: ct));
            Assert.Equal(0L, cadenaRota);
        }

        var moraJudicial = await parametros.DiasMoraJudicial(fecha, ct);
        var suspensionDatos = await parametros.PlazoSuspensionDatos(fecha, ct);
        Assert.True(moraJudicial.EsExito);
        Assert.Equal(180, moraJudicial.Valor);
        Assert.True(suspensionDatos.EsExito);
        Assert.Equal(3, suspensionDatos.Valor);

        var paramSuspension = await parametros.ObtenerVigente("PLAZO_SUSPENSION_DATOS", fecha, ct);
        Assert.NotNull(paramSuspension);
        Assert.Equal("DIAS_TERMINO", paramSuspension.Unidad);

        var paramRegistroDignatario = await parametros.ObtenerVigente("PLAZO_REGISTRO_DIGNATARIO_SEPS", fecha, ct);
        Assert.NotNull(paramRegistroDignatario);
        Assert.Equal(5L, paramRegistroDignatario.Valor);
        Assert.Equal("DIAS_TERMINO", paramRegistroDignatario.Unidad);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-8")]
    public async Task NuevosLectores_UnidadIncompatible_DevuelvenErrorTecnico()
    {
        var ct = TestContext.Current.CancellationToken;
        SesionDePrueba = SemillaContablePrueba.SesionSistemaId;
        var parametros = CrearRepositorio();
        var fechaIncompatible = new DateOnly(2027, 2, 1);

        using (var cn = AbrirConexion())
        {
            await CerrarYInsertar(cn, "LIM5_REGIMEN_ARRANQUE", 1, "DIAS");
            await CerrarYInsertar(cn, "LIM5_MIN_SOCIOS_CON_SALDO", 20, "DIAS");
            await CerrarYInsertar(cn, "LIM5_MIN_TOTAL_DEPOSITOS", 0, "DIAS");
            await CerrarYInsertar(cn, "DIAS_MORA_JUDICIAL", 90, "MESES");
            await CerrarYInsertar(cn, "PLAZO_SUSPENSION_DATOS", 3, "MESES", SemillaContablePrueba.ArticuloLopdp1316Id);
        }

        ExigirErrorUnidad(await parametros.Lim5RegimenArranque(fechaIncompatible, ct));
        ExigirErrorUnidad(await parametros.Lim5MinSociosConSaldo(fechaIncompatible, ct));
        ExigirErrorUnidad(await parametros.Lim5MinTotalDepositos(fechaIncompatible, ct));
        ExigirErrorUnidad(await parametros.DiasMoraJudicial(fechaIncompatible, ct));
        ExigirErrorUnidad(await parametros.PlazoSuspensionDatos(fechaIncompatible, ct));
    }

    private static async Task CerrarYInsertar(
        Microsoft.Data.Sqlite.SqliteConnection cn,
        string codigo,
        long valor,
        string unidad,
        Guid? articuloId = null)
    {
        await cn.ExecuteAsync(
            "UPDATE reg_parametro_normativo SET vigente_hasta = '2026-12-31' WHERE codigo = @codigo AND vigente_hasta IS NULL;",
            new { codigo });
        SemillaContablePrueba.AsegurarParametro(cn, codigo, valor, unidad, new DateOnly(2027, 1, 1), articuloId: articuloId);
    }

    private static void ExigirErrorUnidad<T>(Resultado<T> resultado)
    {
        Assert.True(resultado.EsFallo);
        Assert.Equal(TipoError.Tecnico, resultado.Error.Tipo);
        Assert.Equal(ParametrosVigentes.CodigoErrorUnidadIncompatible, resultado.Error.Codigo);
    }
}
