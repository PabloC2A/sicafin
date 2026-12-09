using System.Collections;
using System.Globalization;
using System.Security.Cryptography;
using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Gobierno;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Institucion;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Gobierno;
using SICAFIN.Infraestructura.Datos.Repositorios.Regulacion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.Gobierno;
using SICAFIN.Servicio.Sesion;
using static SICAFIN.Pruebas.Regulacion.ServicioDefinirProductoDeAhorroPruebas;

namespace SICAFIN.Pruebas.Gobierno;

[Trait("Historia", "SCRUM-107")]
public sealed class ServicioVerificarRequisitosDelCargoPruebas : BaseDePrueba
{
    private static readonly Guid IdRolSecretario = Guid.Parse("9ebd01bb-dc09-51e1-a43c-21ce36f442ea");
    private static readonly Guid IdRolAuditor = Guid.Parse("52eb93ee-18da-5c06-bc11-6359f09e6550");
    private static readonly Guid IdRolCajero = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly Guid IdPoliticaContableDigital = Guid.Parse("fb769658-1589-5c5f-bd83-02cc332c02f8");
    private static readonly DateTimeOffset AhoraBaseUtc = new(2026, 11, 26, 15, 30, 0, TimeSpan.Zero);
    private static readonly DateOnly FechaOperativaSemilla = new(2026, 11, 26);

    [Fact]
    public async Task ConsultaRequisitosVigentesIncluyeExtremosYFiltraCargo()
    {
        var id = Guid.CreateVersion7();
        var fecha = new DateOnly(2025, 1, 1);
        var requisitos = new[]
        {
            new RequisitoCargo(Guid.CreateVersion7(), id, "VOCAL", "SER_SOCIO", fecha, fecha),
            new RequisitoCargo(Guid.CreateVersion7(), id, "VOCAL", "AL_DIA", fecha.AddDays(1), null),
            new RequisitoCargo(Guid.CreateVersion7(), id, "REPRESENTANTE_LEGAL", "CAUCION", fecha, null),
        };
        var grupo = GrupoCaja.Crear(id, "G1", Dinero.Cero, null, 1, 1, Guid.CreateVersion7(), requisitos).Valor;
        var servicio = new ServicioVerificarRequisitosDelCargo(new Repositorio(grupo));
        var resultado = await servicio.ConsultarRequisitos(id, "VOCAL", fecha, TestContext.Current.CancellationToken);
        Assert.True(resultado.EsExito);
        Assert.Equal("SER_SOCIO", Assert.Single(resultado.Valor).Requisito);
    }

    [Fact]
    public async Task RechazaDatosInvalidosYGrupoAusente()
    {
        var servicio = new ServicioVerificarRequisitosDelCargo(new Repositorio(null));
        Assert.Equal(TipoError.Funcional, (await servicio.ConsultarRequisitos(Guid.Empty, "VOCAL", new DateOnly(2025, 1, 1), TestContext.Current.CancellationToken)).Error.Tipo);
        Assert.Equal(TipoError.Funcional, (await servicio.ConsultarRequisitos(Guid.CreateVersion7(), "INVALIDO", new DateOnly(2025, 1, 1), TestContext.Current.CancellationToken)).Error.Tipo);
        Assert.Equal(TipoError.Funcional, (await servicio.ConsultarRequisitos(Guid.CreateVersion7(), "VOCAL", new DateOnly(2025, 1, 1), TestContext.Current.CancellationToken)).Error.Tipo);
    }

    [Fact]
    public async Task RepositorioMaterializaGrupoYRequisitosDeSemilla()
    {
        using var conexion = AbrirConexion();
        using var comando = conexion.CreateCommand();
        comando.CommandText = "SELECT grupo_id FROM reg_requisito_cargo LIMIT 1";
        var id = Guid.Parse((string)comando.ExecuteScalar()!);
        var fabrica = new FabricaConexiones(new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true }, () => null);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var repositorio = new GrupoCajaRepositorio(new ConsultaSql(fabrica));
        var resultado = await repositorio.Obtener(id, TestContext.Current.CancellationToken);
        Assert.True(resultado.EsExito);
        Assert.NotNull(resultado.Valor);
        Assert.Equal(id, resultado.Valor.GrupoId);
        comando.CommandText = "SELECT COUNT(*) FROM reg_requisito_cargo WHERE grupo_id = $id AND cargo = 'VOCAL' AND vigente_desde <= '2025-01-01' AND (vigente_hasta IS NULL OR vigente_hasta >= '2025-01-01')";
        comando.Parameters.AddWithValue("$id", id.ToString());
        var esperado = Convert.ToInt64(comando.ExecuteScalar(), CultureInfo.InvariantCulture);
        Assert.Equal(esperado, resultado.Valor.Requisitos("VOCAL", new DateOnly(2025, 1, 1)).Count);
    }

    [Fact]
    public async Task RepositorioConservaGrupoSinRequisitos()
    {
        SesionDePrueba = SesionUsuario.SesionTecnicaSistemaId;
        var fabrica = new FabricaConexiones(new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true }, () => null);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        using var conexion = AbrirConexion();
        using var comando = conexion.CreateCommand();
        var id = Guid.CreateVersion7();
        comando.CommandText = """
            INSERT INTO reg_grupo_caja (grupo_id, codigo, activos_desde, activos_hasta, vocales_directivo, vocales_control, regimen_prevencion, articulo_id)
            SELECT $id, codigo, activos_desde, activos_hasta, vocales_directivo, vocales_control, regimen_prevencion, articulo_id
            FROM reg_grupo_caja LIMIT 1;
            """;
        comando.Parameters.AddWithValue("$id", id.ToString());
        comando.ExecuteNonQuery();
        var repositorio = new GrupoCajaRepositorio(new ConsultaSql(fabrica));
        var resultado = await repositorio.Obtener(id, TestContext.Current.CancellationToken);
        Assert.True(resultado.EsExito);
        Assert.NotNull(resultado.Valor);
        Assert.Equal(id, resultado.Valor.GrupoId);
        Assert.Empty(resultado.Valor.Requisitos("VOCAL", new DateOnly(2025, 1, 1)));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-107/CA-1")]
    [Trait("Criterio", "SCRUM-107/CA-5")]
    public async Task FlujoPrincipal_ConsultaYVerificaConRespaldoYEvaluaComposicionYBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();
        var (servicio, almacenDir) = CrearServicio();
        using var sesion = Establecer(escenario.Secretario);

        var consultaInicial = await servicio.ConsultarRequisitosDignatarioParaServicio(escenario.DignatarioVocalId, ct);
        Assert.True(consultaInicial.Exito, consultaInicial.Error?.Mensaje);
        var datosConsulta = Assert.IsType<RequisitosDignatarioDto>(consultaInicial.Datos);
        Assert.Equal("G1", datosConsulta.CodigoGrupo);
        Assert.Equal(FechaOperativaSemilla, datosConsulta.FechaOperativa);
        Assert.NotEmpty(datosConsulta.RequisitosVigentes);
        Assert.Equal(datosConsulta.RequisitosVigentes.Count, datosConsulta.RequisitosPendientes.Count);
        Assert.True(datosConsulta.ComposicionOrgano.Evaluable);
        Assert.False(datosConsulta.ComposicionOrgano.Cumple);
        Assert.Equal((1, 1, 0), (datosConsulta.ComposicionOrgano.Exigidos, datosConsulta.ComposicionOrgano.Principales, datosConsulta.ComposicionOrgano.Suplentes));

        var requisito = datosConsulta.RequisitosPendientes[0];
        var bytesRespaldo = "CERTIFICADO_SOCIO_G1_PDF"u8.ToArray();
        var huellaEsperada = Convert.ToHexStringLower(SHA256.HashData(bytesRespaldo));
        var comando = new VerificarRequisitoComando(
            Guid.CreateVersion7(),
            escenario.DignatarioVocalId,
            requisito.RequisitoId,
            Cumple: true,
            Observacion: "Documentación completa",
            new RespaldoRequisitoEntrada(
                "certificado-socio.pdf",
                "CONFIDENCIAL",
                bytesRespaldo,
                IdPoliticaContableDigital,
                huellaEsperada,
                bytesRespaldo.LongLength));

        var respuesta = await servicio.VerificarRequisitoParaServicio(comando, ct);
        Assert.True(respuesta.Exito, respuesta.Error?.Mensaje);
        var verif = Assert.IsType<VerificacionRequisitoDto>(respuesta.Datos);
        Assert.Equal(7, verif.VerificacionId.Version);
        Assert.Equal(escenario.DignatarioVocalId, verif.DignatarioId);
        Assert.Equal(requisito.RequisitoId, verif.RequisitoId);
        Assert.Equal("G1", verif.CodigoGrupo);
        Assert.Equal(FechaOperativaSemilla, verif.Fecha);
        Assert.True(verif.Cumple);
        Assert.Equal(huellaEsperada, verif.HuellaRespaldoSha256);
        Assert.Equal(bytesRespaldo.LongLength, verif.TamanoRespaldoBytes);
        Assert.DoesNotContain(verif.RequisitosPendientes, r => r.RequisitoId == requisito.RequisitoId);
        Assert.Equal(datosConsulta.RequisitosPendientes.Count - 1, verif.RequisitosPendientes.Count);
        Assert.False(verif.ComposicionOrgano.Cumple);

        // Se incorpora el vocal suplente exigido por G1 (1 principal + 1 suplente).
        SembrarDignatarioAdicional(escenario.OrganoDirectivoId, "VOCAL", "SUPLENTE", "SOC-SUP-001", "1790000101");

        var consultaCompleta = await servicio.ConsultarRequisitosDignatarioParaServicio(escenario.DignatarioVocalId, ct);
        Assert.True(consultaCompleta.Exito, consultaCompleta.Error?.Mensaje);
        Assert.True(consultaCompleta.Datos!.ComposicionOrgano.Cumple);
        Assert.Equal((1, 1, 1), (
            consultaCompleta.Datos.ComposicionOrgano.Exigidos,
            consultaCompleta.Datos.ComposicionOrgano.Principales,
            consultaCompleta.Datos.ComposicionOrgano.Suplentes));

        var almacen = new AlmacenArchivoDigitalLocal(almacenDir);
        var archivoLeido = await almacen.Leer(verif.ArchivoId, ct);
        Assert.Equal(bytesRespaldo, archivoLeido);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM gob_verificacion_requisito WHERE verificacion_id = @id AND cumple = 1;",
            new { id = verif.VerificacionId.ToString("D") }));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM cmp_archivo_digital WHERE archivo_id = @id AND tipo_documental = 'EVIDENCIA';",
            new { id = verif.ArchivoId.ToString("D") }));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_bitacora_auditoria WHERE tabla = 'gob_verificacion_requisito' AND registro_id = @id;",
            new { id = verif.VerificacionId.ToString("D") }));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-107/CA-1")]
    public async Task CambiarDeGrupo_EnHistorial_ActualizaRequisitosYComposicionExigida()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();
        var (servicio, _) = CrearServicio();
        using var sesion = Establecer(escenario.Secretario);

        var enG1 = await servicio.ConsultarRequisitosDignatarioParaServicio(escenario.DignatarioVocalId, ct);
        Assert.True(enG1.Exito, enG1.Error?.Mensaje);
        Assert.Equal("G1", enG1.Datos!.CodigoGrupo);
        Assert.Equal(1, enG1.Datos.ComposicionOrgano.Exigidos);

        // Reclasifica la caja al grupo G3 (exige 3 vocales y requisitos adicionales como CAPACITACION_20H_POSESION).
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using (var cn = AbrirConexion())
        using (var tx = cn.BeginTransaction(deferred: false))
        {
            cn.Execute(
                """
                INSERT INTO reg_institucion (
                    institucion_id, ruc, denominacion, tipo_entidad, resolucion_seps, fecha_resolucion,
                    estado_juridico, estado_regularizacion, fecha_limite_regularizacion, telefono, correo_electronico
                ) VALUES (
                    @institucionId, '1790000000099', 'Caja Comunal D4', 'COMUNAL', 'SEPS-D4-001', '2025-01-01',
                    'ACTIVA', 'REGULARIZADA', '2026-12-31', '022000099', 'd4@ejemplo.ec'
                );
                INSERT INTO reg_historial_grupo (institucion_id, fecha_corte, grupo_id, activos_totales, segmento_sfps)
                VALUES (
                    @institucionId,
                    @fecha,
                    (SELECT grupo_id FROM reg_grupo_caja WHERE codigo = 'G3' LIMIT 1),
                    45000000,
                    '5'
                );
                """,
                new
                {
                    institucionId = Guid.CreateVersion7().ToString("D"),
                    fecha = FechaOperativaSemilla.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                },
                tx);
            tx.Commit();
        }

        var enG3 = await servicio.ConsultarRequisitosDignatarioParaServicio(escenario.DignatarioVocalId, ct);
        Assert.True(enG3.Exito, enG3.Error?.Mensaje);
        Assert.Equal("G3", enG3.Datos!.CodigoGrupo);
        Assert.Equal(3, enG3.Datos.ComposicionOrgano.Exigidos);
        Assert.False(enG3.Datos.ComposicionOrgano.Cumple);
        Assert.True(enG3.Datos.RequisitosVigentes.Count > enG1.Datos.RequisitosVigentes.Count);
        Assert.Contains(enG3.Datos.RequisitosPendientes, r => r.Requisito == "CAPACITACION_20H_POSESION");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-107/CA-2")]
    public async Task VerificarRequisito_NoCumpleSinObservacion_RechazaYNoRegistraNada(string? observacion)
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();
        var (servicio, almacenDir) = CrearServicio();
        using var sesion = Establecer(escenario.Secretario);

        var comando = new VerificarRequisitoComando(
            Guid.CreateVersion7(),
            escenario.DignatarioVocalId,
            escenario.RequisitoVocalG1Id,
            Cumple: false,
            observacion,
            CrearRespaldo("respaldo-no-cumple.pdf"));

        var respuesta = await servicio.VerificarRequisitoParaServicio(comando, ct);

        VerificarRechazo(respuesta, "E-GOB-OBSERVACION");
        VerificarSinPersistencia(comando.ComandoId, almacenDir);
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-107/CA-2")]
    public async Task VerificarRequisito_NoCumpleConObservacion_RegistraYMantienePendiente()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();
        var (servicio, _) = CrearServicio();
        using var sesion = Establecer(escenario.Secretario);

        var comando = new VerificarRequisitoComando(
            Guid.CreateVersion7(),
            escenario.DignatarioVocalId,
            escenario.RequisitoVocalG1Id,
            Cumple: false,
            "Certificado vencido hace 15 días.",
            CrearRespaldo("respaldo-observado.pdf"));

        var respuesta = await servicio.VerificarRequisitoParaServicio(comando, ct);

        Assert.True(respuesta.Exito, respuesta.Error?.Mensaje);
        Assert.False(respuesta.Datos!.Cumple);
        Assert.Equal("Certificado vencido hace 15 días.", respuesta.Datos.Observacion);
        Assert.Contains(respuesta.Datos.RequisitosPendientes, r => r.RequisitoId == escenario.RequisitoVocalG1Id);
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-107/CA-3")]
    public async Task VerificarRequisito_CargoIncompatibleOVigenciaInvalida_RechazaConEGob001SinTextoSql()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();
        var (servicio, almacenDir) = CrearServicio();
        using var sesion = Establecer(escenario.Secretario);

        var comandoCargoIncompatible = new VerificarRequisitoComando(
            Guid.CreateVersion7(),
            escenario.DignatarioVocalId,
            escenario.RequisitoRepresentanteLegalG1Id,
            Cumple: true,
            Observacion: null,
            CrearRespaldo("respaldo-incompatible.pdf"));

        var rechazoCargo = await servicio.VerificarRequisitoParaServicio(comandoCargoIncompatible, ct);
        VerificarRechazo(rechazoCargo, "E-GOB-001");
        Assert.DoesNotContain("gob_verificacion_requisito", rechazoCargo.Error!.Mensaje, StringComparison.OrdinalIgnoreCase);
        VerificarSinPersistencia(comandoCargoIncompatible.ComandoId, almacenDir);
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-107/CA-3")]
    public async Task CandadoSql_DisparadoresDeVerificacion_TraducenACodigoFuncionalSinTextoSql()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();
        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var ejecutor = new EjecutorComandoIdempotente(new UnidadDeTrabajo(fabrica, traductor, new FakeTimeProvider(AhoraBaseUtc)), traductor);
        var archivos = new ArchivoDigitalRepositorio();
        var verificaciones = new VerificacionRequisitoRepositorio();

        using var sesion = Establecer(escenario.Secretario);

        // 1. Disparador trg_gob_verificacion_requisito__cargo -> E-GOB-001
        var comandoCargo = Guid.CreateVersion7();
        var rechazoCargo = await ejecutor.EjecutarParaServicio<Guid>(
            comandoCargo,
            "Gobierno.CandadoCargo",
            "gob_verificacion_requisito",
            async (tx, token) =>
            {
                var respaldo = CrearArchivoValido(escenario.Secretario.Id);
                await archivos.Insertar(tx, respaldo, token);
                var verifId = Guid.CreateVersion7();
                var verificacion = new SICAFIN.Dominio.Gobierno.VerificacionRequisito(
                    escenario.DignatarioVocalId,
                    escenario.RequisitoRepresentanteLegalG1Id,
                    FechaOperativaSemilla,
                    true,
                    respaldo.ArchivoId,
                    escenario.Secretario.Id,
                    null);
                await verificaciones.Insertar(tx, verifId, verificacion, token);
                return new SalidaComando<Guid>(verifId.ToString("D"), verifId);
            },
            ct: ct);

        VerificarRechazo(rechazoCargo, "E-GOB-001");
        Assert.DoesNotContain("gob_verificacion_requisito", rechazoCargo.Error!.Mensaje, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("TRIGGER", rechazoCargo.Error.Mensaje, StringComparison.OrdinalIgnoreCase);

        // 2. Inserta una verificación válida y luego ejercita E-DAT-002 (inmutable) y E-DAT-001 (sin borrado).
        var verificacionValidaId = Guid.CreateVersion7();
        var comandoValido = Guid.CreateVersion7();
        var alta = await ejecutor.EjecutarParaServicio<Guid>(
            comandoValido,
            "Gobierno.CandadoAlta",
            "gob_verificacion_requisito",
            async (tx, token) =>
            {
                var respaldo = CrearArchivoValido(escenario.Secretario.Id);
                await archivos.Insertar(tx, respaldo, token);
                var verificacion = new SICAFIN.Dominio.Gobierno.VerificacionRequisito(
                    escenario.DignatarioVocalId,
                    escenario.RequisitoVocalG1Id,
                    FechaOperativaSemilla,
                    true,
                    respaldo.ArchivoId,
                    escenario.Secretario.Id,
                    null);
                await verificaciones.Insertar(tx, verificacionValidaId, verificacion, token);
                return new SalidaComando<Guid>(verificacionValidaId.ToString("D"), verificacionValidaId);
            },
            ct: ct);
        Assert.True(alta.Exito, alta.Error?.Mensaje);

        var rechazoUpdate = await ejecutor.EjecutarParaServicio<Guid>(
            Guid.CreateVersion7(),
            "Gobierno.CandadoUpdate",
            "gob_verificacion_requisito",
            async (tx, token) =>
            {
                await tx.Conexion.ExecuteAsync(new CommandDefinition(
                    "UPDATE gob_verificacion_requisito SET observacion = 'Alterado' WHERE verificacion_id = @id;",
                    new { id = verificacionValidaId.ToString("D") },
                    tx.Transaccion,
                    cancellationToken: token));
                return new SalidaComando<Guid>(verificacionValidaId.ToString("D"), verificacionValidaId);
            },
            ct: ct);
        VerificarRechazo(rechazoUpdate, "E-DAT-002");
        Assert.DoesNotContain("gob_verificacion_requisito", rechazoUpdate.Error!.Mensaje, StringComparison.OrdinalIgnoreCase);

        var rechazoDelete = await ejecutor.EjecutarParaServicio<Guid>(
            Guid.CreateVersion7(),
            "Gobierno.CandadoDelete",
            "gob_verificacion_requisito",
            async (tx, token) =>
            {
                await tx.Conexion.ExecuteAsync(new CommandDefinition(
                    "DELETE FROM gob_verificacion_requisito WHERE verificacion_id = @id;",
                    new { id = verificacionValidaId.ToString("D") },
                    tx.Transaccion,
                    cancellationToken: token));
                return new SalidaComando<Guid>(verificacionValidaId.ToString("D"), verificacionValidaId);
            },
            ct: ct);
        VerificarRechazo(rechazoDelete, "E-DAT-001");
        Assert.DoesNotContain("gob_verificacion_requisito", rechazoDelete.Error!.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-107/CA-4")]
    public async Task VerificarRequisito_MismoComandoYParametros_DevuelveOriginalSinDuplicar()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();
        var (servicio, _) = CrearServicio();
        using var sesion = Establecer(escenario.Secretario);

        var comando = new VerificarRequisitoComando(
            Guid.CreateVersion7(),
            escenario.DignatarioVocalId,
            escenario.RequisitoVocalG1Id,
            Cumple: true,
            Observacion: "  Verificado completo  ",
            CrearRespaldo("respaldo-idem.pdf"));

        var primera = await servicio.VerificarRequisitoParaServicio(comando, ct);
        var segunda = await servicio.VerificarRequisitoParaServicio(comando, ct);

        Assert.True(primera.Exito, primera.Error?.Mensaje);
        Assert.True(segunda.Exito, segunda.Error?.Mensaje);
        Assert.Equal(primera.Datos!.VerificacionId, segunda.Datos!.VerificacionId);
        Assert.Equal(primera.Datos.ArchivoId, segunda.Datos.ArchivoId);
        Assert.Equal(primera.Datos.HuellaRespaldoSha256, segunda.Datos.HuellaRespaldoSha256);

        using var cn = AbrirConexion();
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM gob_verificacion_requisito;"));
        Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cmp_archivo_digital;"));
        Assert.Equal(1L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_comando_procesado WHERE comando_id = @id;",
            new { id = comando.ComandoId.ToString("D") }));
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-107/CA-4")]
    public async Task VerificarRequisito_ConflictoIdempotenciaYPermisoRevocado_NoDuplicaNiExponeResultado()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();
        var (servicio, _) = CrearServicio();
        var comandoId = Guid.CreateVersion7();

        var comandoOriginal = new VerificarRequisitoComando(
            comandoId,
            escenario.DignatarioVocalId,
            escenario.RequisitoVocalG1Id,
            Cumple: true,
            Observacion: "Original",
            CrearRespaldo("respaldo-orig.pdf"));

        using (Establecer(escenario.Secretario))
        {
            var alta = await servicio.VerificarRequisitoParaServicio(comandoOriginal, ct);
            Assert.True(alta.Exito, alta.Error?.Mensaje);

            var conflictoDatos = comandoOriginal with { Observacion = "Observación distinta" };
            VerificarRechazo(await servicio.VerificarRequisitoParaServicio(conflictoDatos, ct), "E-COM-IDEMPOTENCIA-CONFLICTO");

            var conflictoArchivo = comandoOriginal with { Respaldo = CrearRespaldo("respaldo-otro.pdf", "CONTENIDO_DISTINTO"u8.ToArray()) };
            VerificarRechazo(await servicio.VerificarRequisitoParaServicio(conflictoArchivo, ct), "E-COM-IDEMPOTENCIA-CONFLICTO");
        }

        // Otro secretario autorizado no puede recibir la respuesta de un comando ajeno.
        using (Establecer(escenario.OtroSecretario))
        {
            VerificarRechazo(await servicio.VerificarRequisitoParaServicio(comandoOriginal, ct), "E-COM-IDEMPOTENCIA-CONFLICTO");
        }

        // Si se revoca el permiso del secretario original, el reintento tampoco devuelve el resultado guardado.
        using (var cn = AbrirConexion())
        {
            Assert.Equal(1, cn.Execute(
                "UPDATE aud_rol_permiso SET permiso = 'd4.otro_permiso' WHERE rol_id = @rol AND permiso = @permiso;",
                new { rol = IdRolSecretario.ToString("D"), permiso = ServicioVerificarRequisitosDelCargo.PermisoVerificarRequisitosDelCargo }));
        }

        using (Establecer(escenario.Secretario))
        {
            VerificarRechazo(await servicio.VerificarRequisitoParaServicio(comandoOriginal, ct), "E-SEG-PERMISO-DENEGADO");
        }

        using var verificacionCn = AbrirConexion();
        Assert.Equal(1L, verificacionCn.ExecuteScalar<long>("SELECT COUNT(*) FROM gob_verificacion_requisito;"));
    }

    [Theory]
    [InlineData("SIN_SESION", "E-SEG-SESION")]
    [InlineData("CAJERO", "E-SEG-PERMISO-DENEGADO")]
    [InlineData("AUDITOR", "E-SEG-AUDITOR-SOLO-LECTURA")]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-107/CA-1")]
    public async Task VerificarRequisito_AutorizacionInvalida_RechazaSinPersistir(string modo, string codigoEsperado)
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();
        var (servicio, almacenDir) = CrearServicio();
        var comando = new VerificarRequisitoComando(
            Guid.CreateVersion7(),
            escenario.DignatarioVocalId,
            escenario.RequisitoVocalG1Id,
            Cumple: true,
            Observacion: null,
            CrearRespaldo("respaldo-auth.pdf"));

        using var sesion = modo switch
        {
            "CAJERO" => Establecer(escenario.Cajero),
            "AUDITOR" => Establecer(escenario.Auditor),
            _ => null,
        };

        var respuesta = await servicio.VerificarRequisitoParaServicio(comando, ct);
        VerificarRechazo(respuesta, codigoEsperado);
        VerificarSinPersistencia(comando.ComandoId, almacenDir);
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-107/CA-1")]
    public async Task VerificarRequisito_DignatarioCesadoOSinFechaAbierta_RechazaSinPersistir()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();
        var (servicio, almacenDir) = CrearServicio();
        using var sesion = Establecer(escenario.Secretario);

        var cmdCesado = new VerificarRequisitoComando(
            Guid.CreateVersion7(),
            escenario.DignatarioCesadoId,
            escenario.RequisitoVocalG1Id,
            Cumple: true,
            Observacion: null,
            CrearRespaldo("respaldo-cesado.pdf"));

        VerificarRechazo(await servicio.VerificarRequisitoParaServicio(cmdCesado, ct), "E-GOB-DIGNATARIO-CESADO");
        VerificarSinPersistencia(cmdCesado.ComandoId, almacenDir);

        using (var cn = AbrirConexion())
        {
            cn.Execute(
                "UPDATE reg_fecha_operativa SET estado = 'EN_CIERRE' WHERE fecha_negocio = @fecha;",
                new { fecha = FechaOperativaSemilla.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) });
        }

        var cmdSinFecha = new VerificarRequisitoComando(
            Guid.CreateVersion7(),
            escenario.DignatarioVocalId,
            escenario.RequisitoVocalG1Id,
            Cumple: true,
            Observacion: null,
            CrearRespaldo("respaldo-sin-fecha.pdf"));

        VerificarRechazo(await servicio.VerificarRequisitoParaServicio(cmdSinFecha, ct), "E-OP-FECHA-NO-ABIERTA");
        VerificarSinPersistencia(cmdSinFecha.ComandoId, almacenDir);
    }

    [Fact]
    [Trait("Categoria", "Integracion")]
    [Trait("Criterio", "SCRUM-107/CA-1")]
    [Trait("Criterio", "SCRUM-107/CA-5")]
    public async Task AdaptadorGrpcYRegistroHost_MapeaYEjecutaConsultaYVerificacion()
    {
        var ct = TestContext.Current.CancellationToken;
        var escenario = PrepararEscenario();
        var almacenDir = Path.Combine(CarpetaTemporal, "almacen_grpc");

        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            Args = [],
            ContentRootPath = CarpetaTemporal,
            EnvironmentName = "Development",
        });
        builder.Configuration["AlmacenArchivos:Directorio"] = almacenDir;
        builder.Services.AddGrpc();
        var modulos = RegistroServicios.Registrar(builder.Services, builder.Configuration);
        builder.Services.AddSingleton(CrearFabrica());
        await using var aplicacion = builder.Build();
        RegistroServicios.Mapear(aplicacion, modulos);

        Assert.Contains(modulos, modulo => modulo is ModuloGobierno);
        var rutas = ((IEndpointRouteBuilder)aplicacion).DataSources.SelectMany(fuente => fuente.Endpoints).OfType<RouteEndpoint>().ToArray();
        Assert.Single(rutas, r => r.RoutePattern.RawText == "/sicafin.gobierno.v1.ServicioGobierno/ConsultarRequisitosDignatario");
        Assert.Single(rutas, r => r.RoutePattern.RawText == "/sicafin.gobierno.v1.ServicioGobierno/VerificarRequisito");

        await using var ambito = aplicacion.Services.CreateAsyncScope();
        var grpc = ActivatorUtilities.CreateInstance<GobiernoGrpc>(ambito.ServiceProvider);
        var contexto = new ContextoGrpc(ct);

        using var sesion = Establecer(escenario.Secretario);

        var consultaInvalida = await InvocarGrpcAsync(
            grpc,
            nameof(GobiernoGrpc.ConsultarRequisitosDignatario),
            CrearContrato("Gobierno.ConsultarRequisitosDignatarioSolicitud", ("dignatario_id", "no-uuid")),
            contexto);
        Assert.False(LeerCampo<bool>(consultaInvalida, "exito"));
        Assert.Equal("E-GOB-DIGNATARIO", LeerCampo<string>(LeerCampo<IMessage>(consultaInvalida, "error"), "codigo"));

        var consultaOk = await InvocarGrpcAsync(
            grpc,
            nameof(GobiernoGrpc.ConsultarRequisitosDignatario),
            CrearContrato("Gobierno.ConsultarRequisitosDignatarioSolicitud", ("dignatario_id", escenario.DignatarioVocalId.ToString("D"))),
            contexto);
        Assert.True(LeerCampo<bool>(consultaOk, "exito"));
        Assert.Equal("G1", LeerCampo<string>(consultaOk, "codigo_grupo"));
        var pendientesAntes = ((IList)consultaOk.Descriptor.FindFieldByName("requisitos_pendientes").Accessor.GetValue(consultaOk)).Count;
        Assert.True(pendientesAntes > 0);

        var bytes = "RESPALDO_GRPC_D4_2"u8.ToArray();
        var huella = Convert.ToHexStringLower(SHA256.HashData(bytes));
        var respaldoContrato = CrearContrato(
            "Gobierno.RespaldoRequisitoContrato",
            ("nombre_archivo", "respaldo-grpc.pdf"),
            ("contenido", ByteString.CopyFrom(bytes)),
            ("politica_retencion_id", IdPoliticaContableDigital.ToString("D")),
            ("huella_sha256_esperada", huella),
            ("tamano_bytes_declarado", bytes.LongLength));
        var campoClasificacion = respaldoContrato.Descriptor.FindFieldByName("clasificacion");
        campoClasificacion.Accessor.SetValue(respaldoContrato, Enum.ToObject(campoClasificacion.EnumType.ClrType, 2));

        var comandoId = Guid.CreateVersion7();
        var respVerif = await InvocarGrpcAsync(
            grpc,
            nameof(GobiernoGrpc.VerificarRequisito),
            CrearContrato(
                "Gobierno.VerificarRequisitoSolicitud",
                ("comando_id", CrearContrato("Comun.ComandoId", ("valor", comandoId.ToString("D")))),
                ("dignatario_id", escenario.DignatarioVocalId.ToString("D")),
                ("requisito_id", escenario.RequisitoVocalG1Id.ToString("D")),
                ("cumple", true),
                ("respaldo", respaldoContrato)),
            contexto);

        Assert.True(LeerCampo<bool>(respVerif, "exito"));
        var verificacionMsg = LeerCampo<IMessage>(respVerif, "verificacion");
        Assert.Equal(huella, LeerCampo<string>(verificacionMsg, "huella_respaldo_sha256"));
        var pendientesDespues = ((IList)verificacionMsg.Descriptor.FindFieldByName("requisitos_pendientes").Accessor.GetValue(verificacionMsg)).Count;
        Assert.Equal(pendientesAntes - 1, pendientesDespues);

        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    private (ServicioVerificarRequisitosDelCargo Servicio, string AlmacenDir) CrearServicio()
    {
        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var ejecutor = new EjecutorComandoIdempotente(uow, traductor);
        var almacenDir = Path.Combine(CarpetaTemporal, "almacen_archivos");
        var servicio = new ServicioVerificarRequisitosDelCargo(
            ejecutor,
            uow,
            traductor,
            new VerificacionRequisitoRepositorio(),
            new GrupoCajaRepositorio(new ConsultaSql(fabrica)),
            new ArchivoDigitalRepositorio(),
            new AlmacenArchivoDigitalLocal(almacenDir),
            new UsuarioRepositorio(new ConsultaSql(fabrica)),
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            reloj);
        return (servicio, almacenDir);
    }

    private FabricaConexiones CrearFabrica()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return fabrica;
    }

    private EscenarioD42 PrepararEscenario()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var secretario = SembrarUsuario(cn, tx, "secretario.d42", "1720000001", IdRolSecretario, "SECRETARIO");
        var otroSecretario = SembrarUsuario(cn, tx, "otro.secretario.d42", "1720000002", IdRolSecretario, "SECRETARIO");
        var auditor = SembrarUsuario(cn, tx, "auditor.d42", "1720000003", IdRolAuditor, "AUDITOR");
        var cajero = SembrarUsuario(cn, tx, "cajero.d42", "1720000004", IdRolCajero, "CAJERO");

        cn.Execute(
            "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rol, @permiso, 0);",
            new { rol = IdRolSecretario.ToString("D"), permiso = ServicioVerificarRequisitosDelCargo.PermisoVerificarRequisitosDelCargo },
            tx);

        var organoDirectivoId = Guid.CreateVersion7();
        cn.Execute(
            "INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea) VALUES (@id, 'DIRECTIVO', 0, 'SOCIOS');",
            new { id = organoDirectivoId.ToString("D") },
            tx);

        var dignatarioVocalId = InsertarSocioYDignatario(cn, tx, organoDirectivoId, "PRESIDENTE", "PRINCIPAL", "SOC-D42-001", "1730000001", cese: null);
        var dignatarioCesadoId = InsertarSocioYDignatario(cn, tx, organoDirectivoId, "VOCAL", "SUPLENTE", "SOC-D42-002", "1730000002", cese: "2026-11-20");

        var reqVocalG1 = cn.QuerySingle<Guid>(
            """
            SELECT r.requisito_id
            FROM reg_requisito_cargo r
            JOIN reg_grupo_caja g ON g.grupo_id = r.grupo_id
            WHERE g.codigo = 'G1' AND r.cargo = 'VOCAL'
            ORDER BY r.requisito ASC
            LIMIT 1;
            """,
            transaction: tx);

        var reqRepLegalG1 = cn.QuerySingle<Guid>(
            """
            SELECT r.requisito_id
            FROM reg_requisito_cargo r
            JOIN reg_grupo_caja g ON g.grupo_id = r.grupo_id
            WHERE g.codigo = 'G1' AND r.cargo = 'REPRESENTANTE_LEGAL'
            ORDER BY r.requisito ASC
            LIMIT 1;
            """,
            transaction: tx);

        tx.Commit();
        return new EscenarioD42(
            secretario,
            otroSecretario,
            auditor,
            cajero,
            organoDirectivoId,
            dignatarioVocalId,
            dignatarioCesadoId,
            reqVocalG1,
            reqRepLegalG1);
    }

    private void SembrarDignatarioAdicional(Guid organoId, string cargo, string calidad, string numeroSocio, string identificacion)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);
        InsertarSocioYDignatario(cn, tx, organoId, cargo, calidad, numeroSocio, identificacion, cese: null);
        tx.Commit();
    }

    private static Guid InsertarSocioYDignatario(
        SqliteConnection cn,
        SqliteTransaction tx,
        Guid organoId,
        string cargo,
        string calidad,
        string numeroSocio,
        string identificacion,
        string? cese)
    {
        var personaId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var dignatarioId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, @numeroSocio, 'Dignatario',
                '1988-05-10', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-01-01T00:00:00.000Z'
            );
            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioId, @personaId, @numeroSocio, '2024-01-01', 'ACTIVO', 1);
            INSERT INTO gob_dignatario (
                dignatario_id, organo_id, socio_id, cargo, calidad, posesion, cese, motivo_cese
            ) VALUES (
                @dignatarioId, @organoId, @socioId, @cargo, @calidad, '2026-01-01', @cese, @motivoCese
            );
            """,
            new
            {
                personaId = personaId.ToString("D"),
                identificacion,
                numeroSocio,
                socioId = socioId.ToString("D"),
                dignatarioId = dignatarioId.ToString("D"),
                organoId = organoId.ToString("D"),
                cargo,
                calidad,
                cese,
                motivoCese = cese is null ? null : "RENUNCIA",
            },
            tx);
        return dignatarioId;
    }

    private static UsuarioPrueba SembrarUsuario(
        SqliteConnection cn,
        SqliteTransaction tx,
        string nombre,
        string identificacion,
        Guid rolId,
        string nombreRol)
    {
        var usuario = new UsuarioPrueba(Guid.CreateVersion7(), Guid.CreateVersion7(), nombre, nombreRol);
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, @nombre, 'Usuario',
                '1990-01-15', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-01-01T00:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombre, '$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',
                0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', @sistema);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, @ahora, '127.0.0.1', 'Prueba D4.2', 'EXITO', @huella);
            """,
            new
            {
                personaId = Guid.CreateVersion7().ToString("D"),
                identificacion,
                nombre,
                usuarioId = usuario.Id.ToString("D"),
                rolId = rolId.ToString("D"),
                sistema = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = usuario.SesionId.ToString("D"),
                ahora = AhoraBaseUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                huella = Convert.ToHexStringLower(SHA256.HashData(usuario.SesionId.ToByteArray())),
            },
            tx);
        return usuario;
    }

    private static IDisposable Establecer(UsuarioPrueba usuario) =>
        SesionActual.Establecer(usuario.Id, usuario.Nombre, usuario.SesionId, [usuario.Rol]);

    private static RespaldoRequisitoEntrada CrearRespaldo(string nombreArchivo, byte[]? contenido = null)
    {
        var bytes = contenido ?? "RESPALDO_EVIDENCIA_D42_PDF"u8.ToArray();
        var huella = Convert.ToHexStringLower(SHA256.HashData(bytes));
        return new RespaldoRequisitoEntrada(
            nombreArchivo,
            "INTERNA",
            bytes,
            IdPoliticaContableDigital,
            huella,
            bytes.LongLength);
    }

    private static SICAFIN.Dominio.GestionDocumental.ArchivoDigital CrearArchivoValido(Guid actorId) =>
        SICAFIN.Dominio.GestionDocumental.ArchivoDigital.RegistrarEvidencia(
            Guid.CreateVersion7(),
            "respaldo-candado.pdf",
            SICAFIN.Dominio.GestionDocumental.ClasificacionArchivo.Interna,
            "EVIDENCIA_CANDADO"u8,
            AhoraBaseUtc,
            actorId,
            IdPoliticaContableDigital).Valor;

    private static void VerificarRechazo<T>(RespuestaAplicacion<T> respuesta, string codigoEsperado)
    {
        Assert.True(respuesta.EsFallo);
        Assert.Equal(default, respuesta.Datos);
        Assert.False(respuesta.Error!.EsTecnico);
        Assert.Equal(codigoEsperado, respuesta.Error.Codigo);
    }

    private void VerificarSinPersistencia(Guid comandoId, string almacenDir)
    {
        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM gob_verificacion_requisito;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM cmp_archivo_digital;"));
        Assert.Equal(0L, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM aud_comando_procesado WHERE comando_id = @id;",
            new { id = comandoId.ToString("D") }));
        if (Directory.Exists(almacenDir))
        {
            Assert.Empty(Directory.GetFiles(almacenDir));
        }
    }

    private static async Task<IMessage> InvocarGrpcAsync(
        object grpc,
        string nombreMetodo,
        IMessage solicitud,
        ServerCallContext contexto)
    {
        var metodo = grpc.GetType().GetMethod(nombreMetodo, [solicitud.GetType(), typeof(ServerCallContext)])!;
        dynamic tarea = metodo.Invoke(grpc, [solicitud, contexto])!;
        return (IMessage)await tarea;
    }

    private sealed class Repositorio(GrupoCaja? grupo) : IGrupoCajaRepositorio
    {
        public Task<Resultado<GrupoCaja?>> Obtener(Guid grupoId, CancellationToken ct = default) =>
            Task.FromResult(Resultado<GrupoCaja?>.Exito(grupo));

        public Task<Resultado<GrupoCaja?>> ObtenerVigente(SICAFIN.Aplicacion.Puertos.ITransaccionUnidadDeTrabajo transaccion, CancellationToken ct = default) =>
            Task.FromResult(Resultado<GrupoCaja?>.Exito(grupo));

        public Task<Resultado<RequisitoCargo?>> ObtenerRequisitoPorId(
            SICAFIN.Aplicacion.Puertos.ITransaccionUnidadDeTrabajo transaccion,
            Guid requisitoId,
            CancellationToken ct = default) =>
            Task.FromResult(Resultado<RequisitoCargo?>.Exito(null));
    }

    private sealed class ContextoGrpc(CancellationToken token) : ServerCallContext
    {
        protected override string MethodCore => "/sicafin.gobierno.v1.ServicioGobierno/VerificarRequisito";
        protected override string HostCore => "localhost";
        protected override string PeerCore => "ipv4:127.0.0.1";
        protected override DateTime DeadlineCore => DateTime.MaxValue;
        protected override Metadata RequestHeadersCore { get; } = [];
        protected override CancellationToken CancellationTokenCore => token;
        protected override Metadata ResponseTrailersCore { get; } = [];
        protected override Status StatusCore { get; set; }
        protected override WriteOptions? WriteOptionsCore { get; set; }
        protected override AuthContext AuthContextCore { get; } = new("prueba", []);

        protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) =>
            throw new NotSupportedException();

        protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) => Task.CompletedTask;
    }

    private sealed record UsuarioPrueba(Guid Id, Guid SesionId, string Nombre, string Rol);

    private sealed record EscenarioD42(
        UsuarioPrueba Secretario,
        UsuarioPrueba OtroSecretario,
        UsuarioPrueba Auditor,
        UsuarioPrueba Cajero,
        Guid OrganoDirectivoId,
        Guid DignatarioVocalId,
        Guid DignatarioCesadoId,
        Guid RequisitoVocalG1Id,
        Guid RequisitoRepresentanteLegalG1Id);
}
