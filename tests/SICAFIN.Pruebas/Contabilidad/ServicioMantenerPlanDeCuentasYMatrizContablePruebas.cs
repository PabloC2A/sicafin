using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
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
        var cajeroId = Guid.CreateVersion7();
        var sesionCajeroId = Guid.CreateVersion7();
        await conexion.ExecuteAsync(new CommandDefinition("""
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @pid, 'N', 'C', '1710034999', 'Cajero', 'SinPermiso',
                '1990-05-10', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-11-27T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (usuario_id, persona_id, nombre_usuario, hash_clave, estado, segundo_factor_activo, fecha_alta)
            VALUES (@uid, @pid, 'cajero.sinpermiso.plan', '$argon2id$v=19$m=65536,t=3,p=4$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNo', 'ACTIVO', 0, '2026-11-27');
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@uid, (SELECT rol_id FROM aud_rol WHERE nombre = 'CAJERO'), '2026-11-27', @sys);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sid, @uid, '2026-11-27T08:00:00.000Z', '127.0.0.1', 'Caja', 'EXITO', @huella);
            """,
            new
            {
                pid = Guid.CreateVersion7().ToString("D"),
                uid = cajeroId.ToString("D"),
                sys = SesionActual.UsuarioSistemaId.ToString("D"),
                sid = sesionCajeroId.ToString("D"),
                huella = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            },
            cancellationToken: ct));

        using (SesionActual.Establecer(cajeroId, "cajero.sinpermiso.plan", sesionCajeroId, ["CAJERO"]))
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
    [InlineData("CAJERO")]
    [InlineData("AUDITOR")]
    [Trait("Criterio", "SCRUM-37/CA-5")]
    public async Task Comandos_RechazanSinPermisoVigenteOSoloLectura(string rolSinPermiso)
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var prueba = await PrepararContador(conexion, ct, concederPermiso: false, asignarContador: false, rolEspecifico: rolSinPermiso);
        using var contexto = SesionActual.Establecer(prueba.UsuarioId, "contabilidad-prueba", prueba.SesionId, [rolSinPermiso]);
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
        Microsoft.Data.Sqlite.SqliteConnection conexion, CancellationToken ct, string? alcanceAprobado = null, bool concederPermiso = true, bool asignarContador = true, string? rolEspecifico = null)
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
            new { nombre = rolEspecifico ?? (asignarContador ? "CONTADOR" : "SECRETARIO") }, cancellationToken: ct));
        await conexion.ExecuteAsync(new CommandDefinition("""
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@usuario, @rol, '2026-01-01', NULL, @sistema);
            """, new { usuario = usuario.ToString("D"), rol, sistema = SesionActual.UsuarioSistemaId.ToString("D") }, cancellationToken: ct));
        if (concederPermiso)
        {
            await conexion.ExecuteAsync(new CommandDefinition("""
                INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rol, @permiso, 0);
                """, new { rol, permiso = ServicioMantenerPlanDeCuentasYMatrizContable.PermisoMantenerPlanDeCuentas }, cancellationToken: ct));
        }
        return (usuario, sesion, resolucion, acta);
    }
}
