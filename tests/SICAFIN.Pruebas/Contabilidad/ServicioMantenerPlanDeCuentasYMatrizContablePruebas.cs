using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Dapper;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Aplicacion.Contabilidad;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Dominio.Nomina;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Controles.Diseno;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Infraestructura.Operacion;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.Comun;
using SICAFIN.Servicio.Modulos.Contabilidad;
using SICAFIN.Servicio.Modulos.ControlAcceso;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Contabilidad;

[Trait("Historia", "SCRUM-37")]
public sealed class ServicioMantenerPlanDeCuentasYMatrizContablePruebas : BaseDePrueba
{
    private const string Cabecera =
        "codigo,nombre,nivel,codigo_padre,naturaleza,movimiento,reportable_seps,usada_por_caja,vigente_desde\n";

    [Fact]
    [Trait("Criterio", "SCRUM-37/CA-2")]
    public void Plantilla_DevuelveTodasLasFilasInvalidasYConservaLasValidasParaValidacion()
    {
        var csv = Cabecera + """
            110199,"Caja, oficina",4,1101,D,1,1,1,2026-11-27
            110198,Sin nivel,no,1101,D,1,1,1,2026-11-27
            110197,Fecha inválida,4,1101,D,1,1,1,2026-02-30
            """;
        var lote = new ImportadorApertura().LeerPlanCuentas(Encoding.UTF8.GetBytes(csv), TestContext.Current.CancellationToken);

        var fila = Assert.Single(lote.Filas);
        Assert.Equal(2, fila.Numero);
        Assert.Equal("Caja, oficina", fila.Cuenta.Nombre);
        Assert.Equal(new long[] { 3, 4 }, lote.Errores.Select(error => error.Fila));
        Assert.All(lote.Errores, error => Assert.Equal(TipoError.Funcional, error.Error.Tipo));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-37/CA-2")]
    public void Plantilla_RechazaUtf8Invalido()
    {
        var lote = new ImportadorApertura().LeerPlanCuentas(new byte[] { 0xFF }, TestContext.Current.CancellationToken);

        Assert.Empty(lote.Filas);
        Assert.Equal("E-CON-CSV", Assert.Single(lote.Errores).Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-37/CA-1")]
    [Trait("Criterio", "SCRUM-37/CA-2")]
    [Trait("Criterio", "SCRUM-37/CA-5")]
    [Trait("Criterio", "SCRUM-37/CA-7")]
    [Trait("Criterio", "SCRUM-37/CA-8")]
    public async Task CargarPlan_OrdenaJerarquiaYConfirmaActaEIdempotenciaEnLaMismaTransaccion()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        const string alcanceAprobado = "110199,4,1101,D,0,1,2026-11-27\n11019901,5,110199,D,1,1,2026-11-27";
        var prueba = await PrepararContador(conexion, ct, alcanceAprobado);
        using var contexto = SesionActual.Establecer(prueba.UsuarioId, "contabilidad-prueba", prueba.SesionId, ["CONTADOR"]);
        using var proveedor = CrearProveedor();
        using var alcance = proveedor.CreateScope();
        var servicio = alcance.ServiceProvider.GetRequiredService<ServicioMantenerPlanDeCuentasYMatrizContable>();
        var comando = Guid.CreateVersion7();
        var csv = Encoding.UTF8.GetBytes(Cabecera + """
            11019901,Subcuenta nueva,5,110199,D,1,1,1,2026-11-27
            110199,Grupo nuevo,4,1101,D,0,1,1,2026-11-27
            """);

        var primero = await servicio.CargarPlanCuentas(comando, prueba.ResolucionId, csv, ct);
        Assert.True(primero.EsExito, primero.EsFallo ? primero.Error.Mensaje : "");
        Assert.Empty(primero.Valor.Errores);
        Assert.Equal(2, primero.Valor.RegistrosId.Length);
        Assert.Equal(new AprobacionPlanCuentas(prueba.ResolucionId, prueba.ActaId, new DateOnly(2026, 11, 27)), primero.Valor.Aprobacion);

        var repetido = await servicio.CargarPlanCuentas(comando, prueba.ResolucionId, csv, ct);
        Assert.True(repetido.EsExito);
        Assert.Equal(primero.Valor.RegistrosId, repetido.Valor.RegistrosId);
        Assert.Equal(primero.Valor.Aprobacion, repetido.Valor.Aprobacion);

        var otraCuenta = new CuentaPlan("110198", "Fuera del alcance", 4, "1101", "D", true, true, true, new(2026, 11, 27));
        var fueraDelAlcance = await servicio.Mantener(Guid.CreateVersion7(), prueba.ResolucionId, otraCuenta, ct);
        Assert.True(fueraDelAlcance.EsFallo);
        Assert.Equal("E-CON-ACTA", fueraDelAlcance.Error.Codigo);
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM con_plan_cuenta WHERE codigo = '110198';", cancellationToken: ct)));
        Assert.Equal(1L, await conexion.QuerySingleAsync<long>(new CommandDefinition("""
            SELECT count(*) FROM con_plan_cuenta hija JOIN con_plan_cuenta padre ON hija.padre_id = padre.cuenta_contable_id
            WHERE hija.codigo = '11019901' AND padre.codigo = '110199';
            """, cancellationToken: ct)));
        Assert.Equal(1L, await conexion.QuerySingleAsync<long>(new CommandDefinition("""
            SELECT count(*) FROM aud_comando_procesado
            WHERE comando_id = @comando AND sesion_usuario_id = @sesion AND json_extract(resultado_json, '$.aprobacion.actaId') = @acta;
            """, new { comando = comando.ToString("D"), sesion = prueba.SesionId.ToString("D"), acta = prueba.ActaId.ToString("D") },
            cancellationToken: ct)));
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition("SELECT count(*) FROM v_aud_cadena_rota", cancellationToken: ct)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-37/CA-2")]
    [Trait("Criterio", "SCRUM-37/CA-6")]
    public async Task CargarPlan_RechazoDeDisparadorRevierteLaPrimeraFilaYProyectaSoloElErrorSeguro()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var prueba = await PrepararContador(conexion, ct, "1999,1,,D,0,1,2026-11-27");
        using var contexto = SesionActual.Establecer(prueba.UsuarioId, "contabilidad-prueba", prueba.SesionId, ["CONTADOR"]);
        var comando = Guid.CreateVersion7();
        var csv = Encoding.UTF8.GetBytes(Cabecera + """
            1999,Cuenta previa al rechazo,1,,D,0,1,1,2026-11-27
            1401,Cuenta que rechaza el esquema,1,,D,0,1,0,2026-11-27
            2102,Otra cuenta que rechaza el esquema,1,,D,0,1,0,2026-11-27
            1998,Fecha inválida,1,,D,0,1,0,2026-02-30
            """);

        using var proveedor = CrearProveedor();
        using var alcance = proveedor.CreateScope();
        var servicio = alcance.ServiceProvider.GetRequiredService<ServicioMantenerPlanDeCuentasYMatrizContable>();
        var resultado = await servicio.CargarPlanCuentas(comando, prueba.ResolucionId, csv, ct);

        Assert.True(resultado.EsExito);
        Assert.Empty(resultado.Valor.RegistrosId);
        Assert.Equal(new long[] { 3, 4, 5 }, resultado.Valor.Errores.Select(error => error.Fila));
        Assert.All(resultado.Valor.Errores, rechazo =>
        {
            Assert.Equal(TipoError.Funcional, rechazo.Error.Tipo);
            Assert.Equal(rechazo.Fila == 5 ? "E-CON-CSV" : "E-CON-010", rechazo.Error.Codigo);
            Assert.DoesNotContain("con_plan_cuenta", rechazo.Error.Mensaje, StringComparison.Ordinal);
        });
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition("""
            SELECT count(*) FROM con_plan_cuenta WHERE codigo = '1999';
            """, cancellationToken: ct)));
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition("""
            SELECT count(*) FROM aud_comando_procesado WHERE comando_id = @comando;
            """, new { comando = comando.ToString("D") }, cancellationToken: ct)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Criterio", "SCRUM-37/CA-2")]
    [Trait("Criterio", "SCRUM-37/CA-5")]
    public async Task CargarPlan_SinResolucionAplicable_PriorizaActaAntesDeEvaluarFilas(bool usarResolucionAjena)
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var prueba = await PrepararContador(conexion, ct);
        using var contexto = SesionActual.Establecer(prueba.UsuarioId, "contabilidad-prueba", prueba.SesionId, ["CONTADOR"]);
        using var proveedor = CrearProveedor();
        using var alcance = proveedor.CreateScope();
        var servicio = alcance.ServiceProvider.GetRequiredService<ServicioMantenerPlanDeCuentasYMatrizContable>();
        var comando = Guid.CreateVersion7();
        var csv = Encoding.UTF8.GetBytes(Cabecera + """
            1999,Cuenta activa,1,,D,0,1,1,2026-11-27
            1401,Cuenta que rechaza el esquema,1,,D,0,1,0,2026-11-27
            """);

        var resultado = await servicio.CargarPlanCuentas(comando,
            usarResolucionAjena ? prueba.ResolucionId : null, csv, ct);

        Assert.True(resultado.EsFallo);
        Assert.Equal(TipoError.Funcional, resultado.Error.Tipo);
        Assert.Equal("E-CON-ACTA", resultado.Error.Codigo);
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition("""
            SELECT count(*) FROM con_plan_cuenta WHERE codigo IN ('1999', '1401');
            """, cancellationToken: ct)));
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition("""
            SELECT count(*) FROM aud_comando_procesado WHERE comando_id = @comando;
            """, new { comando = comando.ToString("D") }, cancellationToken: ct)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-37/CA-5")]
    public async Task MantenerCuentaActiva_ExigeActaYRolContador()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var prueba = await PrepararContador(conexion, ct);
        var cuenta = new CuentaPlan("110199", "Cuenta activa", 4, "1101", "D", true, true, true, new(2026, 11, 27));
        using var proveedor = CrearProveedor();
        using var alcance = proveedor.CreateScope();
        var servicio = alcance.ServiceProvider.GetRequiredService<ServicioMantenerPlanDeCuentasYMatrizContable>();
        using (SesionActual.Establecer(prueba.UsuarioId, "contabilidad-prueba", prueba.SesionId, ["CAJERO"]))
        {
            var sinPermiso = await servicio.Mantener(Guid.CreateVersion7(), prueba.ResolucionId, cuenta, ct);
            Assert.Equal("E-SEG-PERMISO", sinPermiso.Error.Codigo);
        }

        using var contexto = SesionActual.Establecer(prueba.UsuarioId, "contabilidad-prueba", prueba.SesionId, ["CONTADOR"]);
        var sinActa = await servicio.Mantener(Guid.CreateVersion7(), Guid.CreateVersion7(), cuenta, ct);
        Assert.Equal("E-CON-ACTA", sinActa.Error.Codigo);
        var actaAjena = await servicio.Mantener(Guid.CreateVersion7(), prueba.ResolucionId, cuenta, ct);
        Assert.Equal("E-CON-ACTA", actaAjena.Error.Codigo);
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition("""
            SELECT count(*) FROM con_plan_cuenta WHERE codigo = '110199';
            """, cancellationToken: ct)));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [Trait("Criterio", "SCRUM-37/CA-5")]
    public async Task Comandos_RechazanSinRolOPermisoVigente(bool concederPermiso, bool asignarContador)
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var prueba = await PrepararContador(conexion, ct, concederPermiso: concederPermiso, asignarContador: asignarContador);
        using var contexto = SesionActual.Establecer(prueba.UsuarioId, "contabilidad-prueba", prueba.SesionId, ["CONTADOR"]);
        using var proveedor = CrearProveedor();
        using var alcance = proveedor.CreateScope();
        var servicio = alcance.ServiceProvider.GetRequiredService<ServicioMantenerPlanDeCuentasYMatrizContable>();
        var cuenta = new CuentaPlan("1999", "Prueba", 1, "", "D", false, true, false, new(2026, 11, 27));
        var matriz = new MatrizContable(Guid.CreateVersion7(), null, null, null, null, Guid.CreateVersion7(), Guid.CreateVersion7(), new(2026, 11, 27));
        var concepto = new ConceptoNomina("PRUEBA", "Prueba", "INGRESO", "FIJO", null, Guid.CreateVersion7(), Guid.CreateVersion7(), null, new(2026, 11, 27));
        var comandos = Enumerable.Range(0, 4).Select(_ => Guid.CreateVersion7()).ToArray();

        var resultados = new[]
        {
            await servicio.Mantener(comandos[0], null, cuenta, ct),
            await servicio.Mantener(comandos[1], matriz, ct),
            await servicio.Mantener(comandos[2], concepto, ct),
            await servicio.CargarPlanCuentas(comandos[3], null, Encoding.UTF8.GetBytes(Cabecera), ct),
        };

        Assert.All(resultados, resultado => Assert.Equal("E-SEG-PERMISO", resultado.Error.Codigo));
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT count(*) FROM aud_comando_procesado WHERE sesion_usuario_id = @sesion;",
            new { sesion = prueba.SesionId.ToString("D") }, cancellationToken: ct)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-37/CA-1")]
    public async Task Mantener_GuardaMatrizYVersionaConceptoSinPerderElAnterior()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var prueba = await PrepararContador(conexion, ct);
        using var contexto = SesionActual.Establecer(prueba.UsuarioId, "contabilidad-prueba", prueba.SesionId, ["CONTADOR"]);
        using var proveedor = CrearProveedor();
        using var alcance = proveedor.CreateScope();
        var servicio = alcance.ServiceProvider.GetRequiredService<ServicioMantenerPlanDeCuentasYMatrizContable>();
        var debe = Guid.Parse(await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '110105'", cancellationToken: ct)));
        var haber = Guid.Parse(await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '3603'", cancellationToken: ct)));
        var tipo = Guid.Parse(await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'DEP_AHO'", cancellationToken: ct)));

        var regla = new MatrizContable(tipo, "CAPITAL", null, null, null, debe, haber, new(2026, 11, 27));
        var matriz = await servicio.Mantener(Guid.CreateVersion7(), regla, ct);
        Assert.True(matriz.EsExito, matriz.EsFallo ? matriz.Error.Mensaje : "");
        var concepto = new ConceptoNomina("PRB-APORTE", "Concepto de prueba", "INGRESO", "FIJO", null,
            debe, haber, null, new(2026, 11, 27));
        var primera = await servicio.Mantener(Guid.CreateVersion7(), concepto, ct);
        Assert.True(primera.EsExito, primera.EsFallo ? primera.Error.Mensaje : "");
        var segunda = await servicio.Mantener(Guid.CreateVersion7(), concepto with
        {
            Nombre = "Concepto corregido",
            VigenteDesde = new(2026, 11, 29),
        }, ct);
        Assert.True(segunda.EsExito, segunda.EsFallo ? segunda.Error.Mensaje : "");
        Assert.Equal("2026-11-28", await conexion.QuerySingleAsync<string>(new CommandDefinition("""
            SELECT vigente_hasta FROM con_concepto_nomina WHERE concepto_nomina_id = @id;
            """, new { id = Assert.Single(primera.Valor.RegistrosId).ToString("D") }, cancellationToken: ct)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-37/CA-3")]
    public async Task MantenerCuentaConSubcuentas_RechazaLaActivacionDeMovimiento()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var prueba = await PrepararContador(conexion, ct);
        using var contexto = SesionActual.Establecer(prueba.UsuarioId, "contabilidad-prueba", prueba.SesionId, ["CONTADOR"]);
        using var proveedor = CrearProveedor();
        using var alcance = proveedor.CreateScope();
        var servicio = alcance.ServiceProvider.GetRequiredService<ServicioMantenerPlanDeCuentasYMatrizContable>();
        var cuenta = new CuentaPlan("1101", "Caja", 3, "11", "D", true, true, true, new(2026, 11, 27));

        var resultado = await servicio.Mantener(Guid.CreateVersion7(), prueba.ResolucionId, cuenta, ct);

        Assert.Empty(resultado.Valor.RegistrosId);
        var rechazo = Assert.Single(resultado.Valor.Errores);
        Assert.Equal("E-CON-012", rechazo.Error.Codigo);
        Assert.Equal(0L, await conexion.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT movimiento FROM con_plan_cuenta WHERE codigo = '1101' AND vigente_hasta IS NULL;", cancellationToken: ct)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-37/CA-6")]
    public async Task JerarquiaSqlite_UsaElCodigoDelCatalogoSinExponerElDisparador()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var proveedor = CrearProveedor();
        var traductor = proveedor.GetRequiredService<ITraductorErrores>();
        var id = Guid.CreateVersion7().ToString("D");

        var excepcion = await Assert.ThrowsAsync<Microsoft.Data.Sqlite.SqliteException>(() =>
            conexion.ExecuteAsync(new CommandDefinition("""
                INSERT INTO con_plan_cuenta
                    (cuenta_contable_id, codigo, nombre, nivel, padre_id, naturaleza, movimiento,
                    reportable_seps, usada_por_caja, vigente_desde)
                SELECT @id, '1199', 'Cuenta de prueba', 4, cuenta_contable_id, 'D', 0, 0, 0, '2026-11-27'
                FROM con_plan_cuenta WHERE codigo = '1101' AND vigente_hasta IS NULL;
                """, new { id }, cancellationToken: ct)));
        var error = traductor.Traducir(excepcion);

        Assert.Equal(TipoError.Funcional, error.Tipo);
        Assert.Equal("E-CON-011", error.Codigo);
        Assert.DoesNotContain("con_plan_cuenta", error.Mensaje, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("DELETE FROM con_plan_cuenta WHERE codigo = '1101';", "E-DAT-001")]
    [InlineData("UPDATE con_plan_cuenta SET movimiento = movimiento WHERE codigo = '1101';", "E-DAT-003")]
    [InlineData("""
        UPDATE con_plan_cuenta SET vigente_hasta = '2026-11-27' WHERE codigo = '1101';
        UPDATE con_plan_cuenta SET vigente_hasta = '2026-11-28' WHERE codigo = '1101';
        """, "E-DAT-004")]
    [Trait("Criterio", "SCRUM-37/CA-6")]
    public async Task IntegridadDelCatalogo_ConservaElCodigoEstable(string sentencia, string codigo)
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var proveedor = CrearProveedor();
        var traductor = proveedor.GetRequiredService<ITraductorErrores>();

        var excepcion = await Assert.ThrowsAsync<Microsoft.Data.Sqlite.SqliteException>(() =>
            conexion.ExecuteAsync(new CommandDefinition(sentencia, cancellationToken: ct)));
        var rechazo = traductor.Traducir(excepcion);

        Assert.Equal(TipoError.Funcional, rechazo.Tipo);
        Assert.Equal(codigo, rechazo.Codigo);
        Assert.DoesNotContain("con_plan_cuenta", rechazo.Mensaje, StringComparison.Ordinal);
    }

    private ServiceProvider CrearProveedor()
    {
        var fabrica = new FabricaConexiones(new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        using var configuracion = new ConfigurationManager();
        new ModuloComun().RegistrarServicios(servicios, configuracion);
        servicios.AddSingleton(fabrica);
        new ModuloContabilidadYCierre().RegistrarServicios(servicios, configuracion);
        new ModuloSeguridadYAdministracion().RegistrarServicios(servicios, configuracion);
        return servicios.BuildServiceProvider();
    }

    private async Task<(Guid UsuarioId, Guid SesionId, Guid ResolucionId, Guid ActaId)> PrepararContador(
        Microsoft.Data.Sqlite.SqliteConnection conexion, CancellationToken ct, string? alcanceAprobado = null, bool concederPermiso = true, bool asignarContador = true)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        var persona = Guid.CreateVersion7();
        var usuario = Guid.CreateVersion7();
        var sesion = Guid.CreateVersion7();
        var organo = Guid.CreateVersion7();
        var reunion = Guid.CreateVersion7();
        var acta = Guid.CreateVersion7();
        var resolucion = Guid.CreateVersion7();
        var textoResolucion = alcanceAprobado is null
            ? "Aprobar otro asunto del órgano directivo"
            : "Aprobar el plan de cuentas de prueba\nPLAN_CUENTAS_SHA256=" +
              Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(alcanceAprobado)));
        await conexion.ExecuteAsync(new CommandDefinition("""
            INSERT INTO per_persona (persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, fecha_nacimiento,
                genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion, actividad_sujeto, actividad_economica,
                ingreso_mensual, en_registro_emprendimiento)
            VALUES (@persona, 'N', 'C', '1720000001', 'Persona de prueba', 'Contable', '1990-01-01',
                'NA', 'SOLTERO', 'ECU', 'ECU', 'NA', 'NA', 'NA', 0, 0);
            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta)
            VALUES (@usuario, @persona, 'contabilidad-prueba', '$argon2id$v=19$m=1,t=1,p=1$c2FsdA$aGFzaA', 0, 'ACTIVO', '2026-01-01');
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesion, @usuario, '2026-11-27T12:00:00.000Z', '127.0.0.1', 'QA', 'EXITO', @huella);
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea)
            VALUES (@organo, 'DIRECTIVO', 0, 'SOCIOS');
            INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, socios_habilitados, presentes, quorum, convocatoria_numero)
            VALUES (@reunion, @organo, 'ORDINARIA', 'PRESENCIAL', '2026-11-27T13:00:00.000Z', 3, 3, 1, 1);
            INSERT INTO cmp_archivo_digital (archivo_id, nombre, tipo_documental, clasificacion, huella, tamano_bytes,
                registrado_por, politica_retencion_id)
            VALUES (@acta, 'Acta de prueba', 'ACTA', 'INTERNA', @huella, 100, @sistema,
                (SELECT politica_retencion_id FROM aud_politica_retencion WHERE tipo_registro = 'CONTABLE' AND soporte = 'DIGITAL'));
            INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto,
                votos_favor, votos_contra, abstenciones, voto_secreto, archivo_id)
            VALUES (@resolucion, @reunion, '1', 'OTRA', @textoResolucion, 3, 0, 0, 0, @acta);
            """, new
        {
            persona = persona.ToString("D"),
            usuario = usuario.ToString("D"),
            sesion = sesion.ToString("D"),
            sistema = SesionActual.UsuarioSistemaId.ToString("D"),
            organo = organo.ToString("D"),
            reunion = reunion.ToString("D"),
            acta = acta.ToString("D"),
            resolucion = resolucion.ToString("D"),
            textoResolucion,
            huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
        }, cancellationToken: ct));
        var rol = await conexion.QuerySingleAsync<string>(new CommandDefinition(
            "SELECT rol_id FROM aud_rol WHERE nombre = @nombre;",
            new { nombre = asignarContador ? "CONTADOR" : "SECRETARIO" }, cancellationToken: ct));
        await conexion.ExecuteAsync(new CommandDefinition("""
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@usuario, @rol, '2026-01-01', NULL, @sistema);
            """, new { usuario = usuario.ToString("D"), rol, sistema = SesionActual.UsuarioSistemaId.ToString("D") }, cancellationToken: ct));
        if (concederPermiso)
        {
            await conexion.ExecuteAsync(new CommandDefinition("""
                INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rol, @permiso, 0);
                """, new { rol, permiso = ServicioMantenerPlanDeCuentasYMatrizContable.PermisoMantenerPlanDeCuentas }, cancellationToken: ct));
        }
        return (usuario, sesion, resolucion, acta);
    }
}


[Collection(Socios.ColeccionAccesoEscritorioConServidor.Nombre)]
[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-37")]
public sealed class PlanCuentasEscritorioPruebas : BaseDePrueba
{
    [Fact]
    [Trait("Criterio", "SCRUM-37/CA-1")]
    [Trait("Criterio", "SCRUM-37/CA-2")]
    [Trait("Criterio", "SCRUM-37/CA-3")]
    [Trait("Criterio", "SCRUM-37/CA-4")]
    [Trait("Criterio", "SCRUM-37/CA-5")]
    public async Task PlanCuentasEscritorio_AltaYLotesAprobados_ConservanEvidenciaYRevierteErrores()
    {
        var ct = TestContext.Current.CancellationToken;
        const string clave = "Clave!Contador#2026";
        const string rolContador = "8478405f-5c9c-57f9-a00f-b3926dd687fd";
        const string rolSecretario = "9ebd01bb-dc09-51e1-a43c-21ce36f442ea";
        const string permisoContabilidad = "d8.mantener_plan_de_cuentas_y_matriz_contable";
        var hash = new DerivadorClaves().Derivar(clave);
        const string cabecera = "codigo,nombre,nivel,codigo_padre,naturaleza,movimiento,reportable_seps,usada_por_caja,vigente_desde\n";
        var claveBase = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";
        var (rutaBase, usuarioId) = CrearBaseCifradaConUsuario("plan-escritorio.db", claveBase,
            "contador.plan", hash, "0102030882", rolContador);
        var fabrica = new FabricaConexiones(new OpcionesConexion
        {
            RutaBase = rutaBase,
            ClaveBase = claveBase,
            Proteccion = ProteccionClave.Ninguna,
        }, () => SesionActual.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        Guid resolucionAlta, actaAlta, resolucionLote, actaLote, resolucionMixto;
        string debe, haber, tipo;
        using (var cn = fabrica.Abrir())
        {
            SembrarUsuarioContable(cn, "secretario.plan", hash, "0102030883", rolSecretario);
            cn.Execute("INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rol, @permiso, 0);",
                new { rol = rolSecretario, permiso = permisoContabilidad });
            debe = cn.ExecuteScalar<string>("SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '110105'")!;
            haber = cn.ExecuteScalar<string>("SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '3603'")!;
            tipo = cn.ExecuteScalar<string>("SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'DEP_AHO'")!;
            (resolucionAlta, actaAlta) = CrearActaPlanEscritorio(cn, "110198,4,1101,D,1,1,2026-11-27");
            (resolucionLote, actaLote) = CrearActaPlanEscritorio(cn, "110199,4,1101,D,0,1,2026-11-27\n11019901,5,110199,D,1,1,2026-11-27");
            (resolucionMixto, _) = CrearActaPlanEscritorio(cn, "1999,1,,D,0,1,2026-11-27");
        }
        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa);
        using var rsaSrv = RSA.Create(2048);
        using var certSrv = CrearCertificadoFirmadoPorCa("CN=localhost", rsaSrv, certCa);
        var rutaPfx = Path.Combine(CarpetaTemporal, "plan-escritorio.pfx");
        const string clavePfx = "pfx-plan";
        File.WriteAllBytes(rutaPfx, certSrv.Export(X509ContentType.Pfx, clavePfx));
        await using var aplicacion = SICAFIN.Servicio.Program.CrearAplicacion(
        [
            "--environment=Development", "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
            "--Kestrel:Endpoints:GrpcTls:Protocols=Http2", $"--Servidor:Certificado:Ruta={rutaPfx}",
            $"--Servidor:Certificado:Contrasenia={ProtegerParaPrueba(clavePfx)}", $"--Datos:RutaBase={rutaBase}",
            $"--Datos:ClaveBase={claveBase}", "--Datos:Proteccion=Ninguna",
        ]);
        await aplicacion.StartAsync(ct);
        try
        {
            var direccion = aplicacion.Services.GetRequiredService<IServer>().Features
                .GetRequiredFeature<IServerAddressesFeature>().Addresses.Single();
            using var transporte = new TransporteAltaPlanInterrumpida(certCa, certSrv);
            using var canal = new CanalServicio(transporte, new OpcionesCanalServicio
            {
                DireccionServidor = direccion,
                CertificadoCaInterna = certCa,
                MaximoIntentosEscritura = 1,
                HuellaSpkiCaSha256 = CanalServicio.CalcularHuellaSpki(certCa),
            });
            await SesionAvalonia.EjecutarAsync(async () =>
            {
                using var principal = new MainWindowViewModel(new CatalogoPantallas(canal), canal);
                var soloRol = await AutenticarYSeleccionarMenuAsync(principal, "contador.plan", clave);
                Assert.Contains("CONTADOR", soloRol.Roles);
                Assert.DoesNotContain(permisoContabilidad, soloRol.Permisos);
                Assert.DoesNotContain(principal.Pantallas, pantalla => pantalla is PantallaContabilidadViewModel);

                principal.ManejarErrorSesion("E-SEG-SESION");
                var soloPermiso = await AutenticarYSeleccionarMenuAsync(principal, "secretario.plan", clave);
                Assert.DoesNotContain("CONTADOR", soloPermiso.Roles);
                Assert.Contains(permisoContabilidad, soloPermiso.Permisos);
                Assert.DoesNotContain(principal.Pantallas, pantalla => pantalla is PantallaContabilidadViewModel);

                using (var cn = fabrica.Abrir())
                {
                    cn.Execute("INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rol, @permiso, 0);",
                        new { rol = rolContador, permiso = permisoContabilidad });
                }

                principal.ManejarErrorSesion("E-SEG-SESION");
                var habilitada = await AutenticarYSeleccionarMenuAsync(principal, "contador.plan", clave);
                Assert.Equal(usuarioId, habilitada.UsuarioId);
                Assert.Contains("CONTADOR", habilitada.Roles);
                Assert.Contains(permisoContabilidad, habilitada.Permisos);
                var vm = Assert.Single(principal.Pantallas.OfType<PantallaContabilidadViewModel>());
                var vista = new PantallaContabilidad { DataContext = vm };
                var ventana = new Window { Content = vista, Width = 1280, Height = 850 };
                try
                {
                    ventana.Show();
                    Dispatcher.UIThread.RunJobs();
                    var formulario = Assert.IsType<Border>(vista.FindControl<Border>("FormularioCuenta"));
                    var grillas = formulario.GetVisualDescendants().OfType<GrillaCamposAdaptativa>().ToArray();
                    var campos = grillas[0];
                    var opciones = Assert.Single(grillas, grilla => grilla.Children.OfType<CheckBox>().Count() == 3);
                    Assert.Equal(3, campos.ColumnDefinitions.Count);
                    Assert.Equal(3, opciones.ColumnDefinitions.Count);
                    Assert.Equal(2, Grid.GetColumn(opciones.Children[2]));
                    ventana.Width = 640;
                    Dispatcher.UIThread.RunJobs();
                    Assert.Equal(2, campos.ColumnDefinitions.Count);
                    Assert.Equal(2, opciones.ColumnDefinitions.Count);
                    Assert.Equal(1, Grid.GetRow(opciones.Children[2]));
                    ventana.Width = 480;
                    Dispatcher.UIThread.RunJobs();
                    Assert.Single(campos.ColumnDefinitions);
                    Assert.Single(opciones.ColumnDefinitions);
                    Assert.Equal(2, Grid.GetRow(opciones.Children[2]));
                    var codigo = Assert.IsType<TextBox>(vista.FindControl<TextBox>("CodigoCuenta"));
                    codigo.Text = "110198";
                    var naturaleza = Assert.IsType<ComboBox>(vista.FindControl<ComboBox>("NaturalezaCuenta"));
                    naturaleza.SelectedIndex = 0;
                    Dispatcher.UIThread.RunJobs();
                    Assert.Equal("110198", vm.Cuenta.Codigo);
                    Assert.Equal("D", vm.Cuenta.Naturaleza);
                    vm.Cuenta.Nombre = "Cuenta individual";
                    vm.Cuenta.Nivel = "4";
                    vm.Cuenta.CodigoPadre = "1101";
                    vm.Cuenta.Movimiento = true;
                    vm.Cuenta.ReportableSeps = true;
                    vm.Cuenta.UsadaPorCaja = true;
                    vm.Cuenta.VigenteDesde = new DateTimeOffset(2026, 11, 27, 0, 0, 0, TimeSpan.Zero);
                    vm.Cuenta.ResolucionId = resolucionAlta.ToString("D");
                    await vm.GuardarCuentaCommand.ExecuteAsync(null);
                    Assert.Empty(vm.Errores);
                    Assert.Single(vm.RegistrosId);
                    Assert.Contains(actaAlta.ToString("D"), vm.EvidenciaAprobacion, StringComparison.OrdinalIgnoreCase);
                    Assert.Contains("27/11/2026", vm.EvidenciaAprobacion, StringComparison.Ordinal);
                    Assert.True(transporte.RespuestaDescartada);
                    Assert.Equal(1, transporte.LlamadasMantener);
                    vm.Matriz.TipoId = tipo;
                    vm.Matriz.Componente = "CAPITAL";
                    vm.Matriz.CuentaDebeId = debe;
                    vm.Matriz.CuentaHaberId = haber;
                    vm.Matriz.VigenteDesde = new DateTimeOffset(2026, 11, 27, 0, 0, 0, TimeSpan.Zero);
                    await vm.GuardarMatrizCommand.ExecuteAsync(null);
                    Assert.Empty(vm.Errores);
                    Assert.Single(vm.RegistrosId);
                    vm.Concepto.Codigo = "PRB-APORTE";
                    vm.Concepto.Nombre = "Concepto de prueba";
                    vm.Concepto.Tipo = "INGRESO";
                    vm.Concepto.Calculo = "FIJO";
                    vm.Concepto.CuentaDebeId = debe;
                    vm.Concepto.CuentaHaberId = haber;
                    vm.Concepto.VigenteDesde = new DateTimeOffset(2026, 11, 27, 0, 0, 0, TimeSpan.Zero);
                    await vm.GuardarConceptoCommand.ExecuteAsync(null);
                    Assert.Empty(vm.Errores);
                    Assert.Single(vm.RegistrosId);
                    vm.ResolucionCsvId = resolucionLote.ToString("D");
                    using (var csv = new MemoryStream(Encoding.UTF8.GetBytes(cabecera + "11019901,Subcuenta nueva,5,110199,D,1,1,1,2026-11-27\n110199,Grupo nuevo,4,1101,D,0,1,1,2026-11-27\n")))
                    {
                        await vm.CargarCsvAsync("aprobado.csv", csv, ct);
                    }
                    await vm.ImportarCommand.ExecuteAsync(null);
                    Assert.Empty(vm.Errores);
                    Assert.Equal(2, vm.RegistrosId.Count);
                    Assert.Contains(actaLote.ToString("D"), vm.EvidenciaAprobacion, StringComparison.OrdinalIgnoreCase);
                    vm.Cuenta.Codigo = "110199";
                    vm.Cuenta.Movimiento = true;
                    vm.Cuenta.UsadaPorCaja = false;
                    vm.Cuenta.ResolucionId = string.Empty;
                    await vm.GuardarCuentaCommand.ExecuteAsync(null);
                    Assert.Empty(vm.RegistrosId);
                    Assert.Equal("E-CON-012", Assert.Single(vm.Errores).Codigo);

                    vm.Cuenta.Codigo = "2990";
                    vm.Cuenta.Nivel = "1";
                    vm.Cuenta.CodigoPadre = string.Empty;
                    await vm.GuardarCuentaCommand.ExecuteAsync(null);
                    Assert.Empty(vm.RegistrosId);
                    Assert.Contains("fondos de terceros", Assert.Single(vm.Errores).Mensaje, StringComparison.Ordinal);

                    vm.ResolucionCsvId = resolucionMixto.ToString("D");
                    using (var csv = new MemoryStream(Encoding.UTF8.GetBytes(cabecera + "1999,Cuenta previa al rechazo,1,,D,0,1,1,2026-11-27\n1401,Cuenta que rechaza el esquema,1,,D,0,1,0,2026-11-27\n2102,Otra cuenta que rechaza el esquema,1,,D,0,1,0,2026-11-27\n1998,Fecha inválida,1,,D,0,1,0,2026-02-30\n")))
                    {
                        await vm.CargarCsvAsync("mixto.csv", csv, ct);
                    }
                    await vm.ImportarCommand.ExecuteAsync(null);
                    Assert.Empty(vm.RegistrosId);
                    Assert.Equal(new long[] { 3, 4, 5 }, vm.Errores.Select(e => e.Fila));
                    Assert.Collection(vm.Errores,
                        e => Assert.Equal("E-CON-010", e.Codigo),
                        e => Assert.Equal("E-CON-010", e.Codigo),
                        e => Assert.Equal("E-CON-CSV", e.Codigo));
                    Assert.All(vm.Errores, e => Assert.DoesNotContain("con_plan_cuenta", e.Mensaje, StringComparison.Ordinal));
                }
                finally
                {
                    ventana.Close();
                }
            });
            using var verificacion = fabrica.Abrir();
            Assert.Equal(1L, verificacion.ExecuteScalar<long>("SELECT count(*) FROM con_plan_cuenta WHERE codigo = '110198'"));
            Assert.Equal(1L, verificacion.ExecuteScalar<long>("SELECT count(*) FROM con_plan_cuenta hija JOIN con_plan_cuenta padre ON hija.padre_id = padre.cuenta_contable_id WHERE hija.codigo = '11019901' AND padre.codigo = '110199'"));
            Assert.Equal(0L, verificacion.ExecuteScalar<long>("SELECT count(*) FROM con_plan_cuenta WHERE codigo IN ('110199', '2990') AND movimiento = 1;"));
            Assert.Equal(0L, verificacion.ExecuteScalar<long>("SELECT count(*) FROM con_plan_cuenta WHERE codigo IN ('1999', '1401', '2102', '1998') AND nombre LIKE '%rechazo%'"));
            Assert.Equal(1L, verificacion.ExecuteScalar<long>("SELECT count(*) FROM con_matriz_contable WHERE tipo_id = @tipo AND componente = 'CAPITAL' AND cuenta_debe_id = @debe AND cuenta_haber_id = @haber AND vigente_desde = '2026-11-27'", new { tipo, debe, haber }));
            Assert.Equal(1L, verificacion.ExecuteScalar<long>("SELECT count(*) FROM con_concepto_nomina WHERE codigo = 'PRB-APORTE' AND nombre = 'Concepto de prueba' AND tipo = 'INGRESO' AND calculo = 'FIJO' AND cuenta_debe_id = @debe AND cuenta_haber_id = @haber AND vigente_desde = '2026-11-27'", new { debe, haber }));
            Assert.Equal(0L, verificacion.ExecuteScalar<long>("SELECT count(*) FROM v_aud_cadena_rota"));
        }
        finally
        {
            await aplicacion.StopAsync(ct);
        }
    }

    private static async Task<ResultadoInicioSesionCliente> AutenticarYSeleccionarMenuAsync(
        MainWindowViewModel principal, string usuario, string clave)
    {
        var login = Assert.IsType<PantallaAdministracionViewModel>(principal.PantallaActiva);
        ResultadoInicioSesionCliente? sesion = null;
        void RecibirSesion(ResultadoInicioSesionCliente resultado) => sesion = resultado;
        login.SesionIniciada += RecibirSesion;
        try
        {
            login.NombreUsuario = usuario;
            login.Contrasenia = clave;
            await login.IniciarSesionCommand.ExecuteAsync(null);
        }
        finally
        {
            login.SesionIniciada -= RecibirSesion;
        }

        Assert.Null(login.MensajeError);
        Assert.True(principal.EstaAutenticado);
        return Assert.IsType<ResultadoInicioSesionCliente>(sesion);
    }

    private (string RutaBase, Guid UsuarioId) CrearBaseCifradaConUsuario(
        string nombreArchivo,
        string claveCifrado,
        string nombreUsuario,
        string hashClave,
        string cedula,
        string rolId)
    {
        var destino = Path.Combine(CarpetaTemporal, nombreArchivo);
        File.Move(RutaBase, destino);
        using (var copia = new SqliteConnection(FabricaConexiones.CadenaConexion(destino, clave: null, cifrada: false)))
        {
            copia.Open();
            EjecutarSqlDirecto(copia, "PRAGMA journal_mode = DELETE;");
            EjecutarSqlDirecto(copia, "PRAGMA cipher = 'sqlcipher'; PRAGMA legacy = 4;");
            var claveSql = claveCifrado.Replace("'", "''", StringComparison.Ordinal);
            EjecutarSqlDirecto(copia, $"PRAGMA rekey = '{claveSql}';");
        }

        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = destino, ClaveBase = claveCifrado, Proteccion = ProteccionClave.Ninguna },
            () => SesionActual.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        using var cn = fabrica.Abrir();
        var usuarioId = SembrarUsuarioContable(cn, nombreUsuario, hashClave, cedula, rolId);
        return (destino, usuarioId);
    }

    private static Guid SembrarUsuarioContable(
        SqliteConnection cn,
        string nombreUsuario,
        string hashClave,
        string cedula,
        string rolId)
    {
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();

        using var tx = cn.BeginTransaction(deferred: false);

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @cedula, 'Usuario', 'Prueba', NULL,
                '1990-01-15', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-11-26T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, @hashClave, 0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', NULL, @asignadoPor);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                cedula,
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario,
                hashClave,
                rolId,
                asignadoPor = SesionActual.UsuarioSistemaId.ToString("D"),
            },
            tx);

        tx.Commit();
        return usuarioId;
    }

    private static void EjecutarSqlDirecto(SqliteConnection conexion, string sql)
    {
        using var cmd = conexion.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private static string ProtegerParaPrueba(string contrasenia) =>
        OperatingSystem.IsWindows()
            ? ServidorGrpc.ProtegerContraseniaCertificado(contrasenia)
            : throw new PlatformNotSupportedException("DPAPI solo se prueba en Windows.");

    private static X509Certificate2 CrearCaInterna(RSA rsaCa)
    {
        var req = new CertificateRequest("CN=SICAFIN CA Prueba", rsaCa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        return req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(60));
    }

    private static X509Certificate2 CrearCertificadoFirmadoPorCa(string sujeto, RSA rsaSrv, X509Certificate2 certCa)
    {
        var req = new CertificateRequest(sujeto, rsaSrv, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, false));
        req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));

        var san = new SubjectAlternativeNameBuilder();
        san.AddDnsName("localhost");
        san.AddIpAddress(IPAddress.Loopback);
        req.CertificateExtensions.Add(san.Build());

        using var soloPublico = req.Create(
            certCa,
            DateTimeOffset.UtcNow.AddMinutes(-5),
            DateTimeOffset.UtcNow.AddDays(30),
            BitConverter.GetBytes(Random.Shared.NextInt64()));
        return soloPublico.CopyWithPrivateKey(rsaSrv);
    }

    private static (Guid Resolucion, Guid Acta) CrearActaPlanEscritorio(Microsoft.Data.Sqlite.SqliteConnection cn, string alcance)
    {
        var organo = Guid.CreateVersion7(); var reunion = Guid.CreateVersion7();
        var acta = Guid.CreateVersion7(); var resolucion = Guid.CreateVersion7();
        var texto = "Aprobar el plan de cuentas de prueba\nPLAN_CUENTAS_SHA256=" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(alcance)));
        cn.Execute("""
            INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea) VALUES (@organo, 'DIRECTIVO', 0, 'SOCIOS');
            INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, socios_habilitados, presentes, quorum, convocatoria_numero)
            VALUES (@reunion, @organo, 'ORDINARIA', 'PRESENCIAL', '2026-11-27T13:00:00.000Z', 3, 3, 1, 1);
            INSERT INTO cmp_archivo_digital (archivo_id, nombre, tipo_documental, clasificacion, huella, tamano_bytes, registrado_por, politica_retencion_id)
            VALUES (@acta, 'Acta de prueba', 'ACTA', 'INTERNA', @huella, 100, @sistema,
                (SELECT politica_retencion_id FROM aud_politica_retencion WHERE tipo_registro = 'CONTABLE' AND soporte = 'DIGITAL'));
            INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto, archivo_id)
            VALUES (@resolucion, @reunion, '1', 'OTRA', @texto, 3, 0, 0, 0, @acta);
            """, new
        {
            organo = organo.ToString("D"),
            reunion = reunion.ToString("D"),
            acta = acta.ToString("D"),
            resolucion = resolucion.ToString("D"),
            texto,
            sistema = SesionActual.UsuarioSistemaId.ToString("D"),
            huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco())
        });
        return (resolucion, acta);
    }
    private sealed class TransporteAltaPlanInterrumpida : DelegatingHandler
    {
        public TransporteAltaPlanInterrumpida(X509Certificate2 ca, X509Certificate2 servidor)
        {
            var huella = CanalServicio.CalcularHuellaSpki(servidor);
            InnerHandler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = (_, certificado, _, errores) =>
                {
                    if (certificado is null || (errores & ~SslPolicyErrors.RemoteCertificateChainErrors) != SslPolicyErrors.None)
                    {
                        return false;
                    }
                    using var cadena = new X509Chain();
                    cadena.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
                    cadena.ChainPolicy.CustomTrustStore.Add(ca);
                    cadena.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
                    return cadena.Build(certificado)
                        && CanalServicio.ValidarPinningSpki(certificado, cadena, SslPolicyErrors.None, huella);
                },
            };
        }

        public int LlamadasMantener { get; private set; }
        public bool RespuestaDescartada { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage solicitud, CancellationToken cancellationToken)
        {
            var mantener = solicitud.RequestUri!.AbsolutePath.EndsWith("/Mantener", StringComparison.Ordinal);
            if (mantener)
            {
                LlamadasMantener++;
            }
            var respuesta = await base.SendAsync(solicitud, cancellationToken);
            if (!mantener || RespuestaDescartada)
            {
                return respuesta;
            }
            // Consumir el cuerpo asegura que el servidor completó el comando antes de simular la pérdida.
            await respuesta.Content.LoadIntoBufferAsync(cancellationToken);
            respuesta.Dispose();
            RespuestaDescartada = true;
            var interrumpida = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Version = HttpVersion.Version20,
                Content = new ByteArrayContent([]),
            };
            interrumpida.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/grpc");
            interrumpida.Headers.TryAddWithoutValidation("grpc-status", "14");
            return interrumpida;
        }
    }

}
