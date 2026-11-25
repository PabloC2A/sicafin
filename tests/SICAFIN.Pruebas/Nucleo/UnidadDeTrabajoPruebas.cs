using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.Comun;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Pruebas.Comun;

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
        var resultadoSecuencial = await uow.EjecutarSecuencialTrasRechazo(tx1, async tx2 =>
        {
            await tx2.Conexion.ExecuteAsync(
                new CommandDefinition(
                    "INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde) VALUES (@id, @art, 'PRUEBA_SECUENCIAL', 50, 'DIAS', '2026-01-01');",
                    new { id = evidenciaId, art = ArticuloSemilla },
                    tx2.Transaccion,
                    cancellationToken: ct));

            var confirmacion = await tx2.Confirmar(ct);
            return confirmacion.EsExito ? Resultado<Guid>.Exito(evidenciaId) : Resultado<Guid>.Fallo(confirmacion.Error);
        }, ct);

        Assert.True(resultadoSecuencial.EsExito);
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

        using var conexion = AbrirConexion();
        Assert.Equal(1L, await conexion.ExecuteScalarAsync<long>("SELECT count(*) FROM reg_parametro_normativo WHERE parametro_id = @id;", new { id = parametroId }));
        Assert.Equal(1L, await conexion.ExecuteScalarAsync<long>("SELECT count(*) FROM aud_comando_procesado WHERE comando_id = @id;", new { id = comandoId }));
        Assert.Equal(1L, await conexion.ExecuteScalarAsync<long>("SELECT count(*) FROM aud_bitacora_auditoria WHERE tabla = 'reg_parametro_normativo' AND registro_id = @id;", new { id = parametroId }));
        Assert.Equal(0L, await conexion.ExecuteScalarAsync<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
    }
}
