using System.Globalization;
using System.Security.Cryptography;
using Dapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Contabilidad;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Reportes;
using SICAFIN.Aplicacion.Tesoreria;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Reportes;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Contabilidad;

[Trait("Categoria", "Integracion")]
[Trait("Modulo", "ContabilidadYReportes")]
public sealed class RemediacionOla1ContabilidadYReportesPruebas : BaseDePrueba
{
    private static readonly Guid IdRolCajero = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly Guid IdRolContador = Guid.Parse("7e3ef10a-5e2a-5c21-9b30-2d8d5e9613aa");
    private static readonly Guid IdRolSupervisor = Guid.Parse("6a31bf94-9685-5d93-bf99-96592be6a4ce");
    private static readonly DateOnly FechaOperativa = new(2026, 11, 26);

    private static int _sec;

    [Fact]
    public async Task CorregirAsiento_AutomaticoVinculadoATesTransaccion_BloqueaReversoPuroYPermiteNoVinculado()
    {
        ManejadoresDeTipo.Registrar();
        var ct = TestContext.Current.CancellationToken;
        var esc = PrepararEscenario();

        using var provider = CrearProveedor();
        using var scope = provider.CreateScope();
        var servCorregir = scope.ServiceProvider.GetRequiredService<ServicioCorregirAsiento>();

        using (SesionActual.Establecer(esc.ContadorId, "cont.s6a", esc.SesionContadorId, ["CONTADOR"]))
        {
            // 1) Asiento AUTOMATICO vinculado a tes_transaccion debe bloquear reverso contable puro.
            var bloqueado = await servCorregir.CorregirAsiento(
                new CorregirAsientoComando(Guid.CreateVersion7(), esc.AsientoAutomaticoConTxId, "Intento reverso directo sobre asiento con tes_transaccion"),
                ct);
            Assert.True(bloqueado.EsFallo);
            Assert.Equal("E-CON-ASIENTO-AUTOMATICO-TES", bloqueado.Error!.Codigo);

            // 2) Asiento AUTOMATICO sin tes_transaccion (p. ej. asiento automático interno sin flujo de caja) sigue permitiéndose.
            var permitido = await servCorregir.CorregirAsiento(
                new CorregirAsientoComando(Guid.CreateVersion7(), esc.AsientoAutomaticoSinTxId, "Corrección contable automática sin transacción"),
                ct);
            Assert.True(permitido.Exito, permitido.EsFallo ? $"{permitido.Error!.Codigo}: {permitido.Error.Mensaje}" : null);
        }
    }

    [Theory]
    [InlineData("640405", true, true)]
    [InlineData("6.4.04.01", true, true)]
    [InlineData("6404", false, true)]
    [InlineData("1401", true, false)]
    [InlineData("140105", true, false)]
    [InlineData("140305", false, false)]
    [InlineData("210110", true, false)]
    [InlineData("21011005", true, false)]
    [InlineData("210205", true, false)]
    [InlineData("210305", false, false)]
    [InlineData("310105", true, false)]
    [InlineData("310305", false, false)]
    public void CuentaContable_AlineadaConArt316_ValidaPrefijosBloqueadosYSubcuentas6404(
        string codigo,
        bool movimiento,
        bool debePermitirse)
    {
        var resultado = CuentaContable.ValidarCodigoYMovimiento(codigo, movimiento, tieneSubcuentas: false);
        if (debePermitirse)
        {
            Assert.True(resultado.EsExito, resultado.EsFallo ? resultado.Error.Mensaje : null);
        }
        else
        {
            Assert.True(resultado.EsFallo);
            Assert.Equal("E-CON-010", resultado.Error.Codigo);
        }
    }

    [Fact]
    public async Task PresentarReporte_Y_MayorGeneral_EjecutanValidacionDeTotalesYMayorGeneral()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 15, 0, 0, TimeSpan.Zero));
        using var exportador = new ExportadorReporte(reloj: reloj);

        // 1) BalanceGeneral descuadrado en PresentarReporte debe rechazarse con E-REP-NO-CUADRA.
        var balanceDescuadrado = new TablaReporte(
            "Balance General",
            FechaOperativa,
            EsPreliminar: true,
            [new("codigo", "Código"), new("nivel", "Nivel"), new("saldo", "Saldo")],
            [
                new Dictionary<string, object?>(StringComparer.Ordinal) { ["codigo"] = "1", ["nivel"] = 1, ["saldo"] = Dinero.DeCentavos(10_000L) },
                new Dictionary<string, object?>(StringComparer.Ordinal) { ["codigo"] = "2", ["nivel"] = 1, ["saldo"] = Dinero.DeCentavos(4_000L) },
            ]);
        var presBalance = new PresentarReporte(new StubConsultasS6(balanceDescuadrado), exportador, reloj: reloj);
        var resBal = await presBalance.Presentar(new SolicitudReporteContable(TipoReporteContable.BalanceGeneral, FechaOperativa), ct);
        Assert.True(resBal.EsFallo);
        Assert.Equal("E-REP-NO-CUADRA", resBal.Error.Codigo);

        // 2) BalanceComprobacion descuadrado en PresentarReporte debe rechazarse con E-REP-NO-CUADRA.
        var compDescuadrado = new TablaReporte(
            "Balance de Comprobación",
            FechaOperativa,
            EsPreliminar: true,
            [new("codigo", "Código"), new("suma_debe", "Debe"), new("suma_haber", "Haber"), new("saldo_deudor", "Deudor"), new("saldo_acreedor", "Acreedor")],
            [
                new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["codigo"] = "110105",
                    ["suma_debe"] = Dinero.DeCentavos(10_000L),
                    ["suma_haber"] = Dinero.DeCentavos(5_000L),
                    ["saldo_deudor"] = Dinero.DeCentavos(5_000L),
                    ["saldo_acreedor"] = Dinero.Cero,
                },
            ]);
        var presComp = new PresentarReporte(new StubConsultasS6(compDescuadrado), exportador, reloj: reloj);
        var resComp = await presComp.ConsultarReporteContable(new SolicitudReporteContable(TipoReporteContable.BalanceComprobacion, FechaOperativa), ct);
        Assert.True(resComp.EsFallo);
        Assert.Equal("E-REP-NO-CUADRA", resComp.Error.Codigo);

        // 3) MayorGeneral con saldo corrido inconsistente debe rechazarse tanto en PresentarReporte como en ServicioConsultarReportesContablesBasicos.
        var mayorDescuadrado = new TablaReporte(
            "Mayor General",
            FechaOperativa,
            EsPreliminar: true,
            [new("codigo", "Código"), new("numero", "Número"), new("debe", "Debe"), new("haber", "Haber"), new("saldo", "Saldo")],
            [
                new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["codigo"] = "110105",
                    ["numero"] = "AS-001",
                    ["debe"] = Dinero.DeCentavos(10_000L),
                    ["haber"] = Dinero.Cero,
                    ["saldo"] = Dinero.DeCentavos(99_999L),
                },
            ]);
        var presMayor = new PresentarReporte(new StubConsultasS6(mayorDescuadrado), exportador, reloj: reloj);
        var resMayorPres = await presMayor.ConsultarReporteContable(new SolicitudReporteContable(TipoReporteContable.MayorGeneral, FechaOperativa), ct);
        Assert.True(resMayorPres.EsFallo);
        Assert.Equal("E-REP-NO-CUADRA", resMayorPres.Error.Codigo);

        var resMayorBasico = ServicioConsultarReportesContablesBasicos.ValidarTotalesDeControl(
            TipoReporteContableBasico.MayorGeneral,
            mayorDescuadrado);
        Assert.True(resMayorBasico.EsFallo);
        Assert.Equal("E-REP-NO-CUADRA", resMayorBasico.Error.Codigo);
    }

    [Fact]
    public async Task OrdenesPagoEIngreso_ConCodigoCuentaContableValido_HonranLaCuentaYRechazanInvalida()
    {
        ManejadoresDeTipo.Registrar();
        var ct = TestContext.Current.CancellationToken;
        var esc = PrepararEscenario();

        using var provider = CrearProveedor();
        using var scope = provider.CreateScope();
        var servPago = scope.ServiceProvider.GetRequiredService<ServicioRegistrarOrdenDePago>();
        var servIng = scope.ServiceProvider.GetRequiredService<ServicioRegistrarOrdenDeIngreso>();

        // 1) Orden de Ingreso con CodigoCuentaContable = "510450" debe acreditar la cuenta 510450.
        Guid asientoIngId;
        using (SesionActual.Establecer(esc.CajeroId, "caj.s6a", esc.SesionCajeroId, ["CAJERO"]))
        {
            var ingOk = await servIng.RegistrarOrdenIngreso(
                new RegistrarOrdenDeIngresoComando(
                    Guid.CreateVersion7(),
                    esc.TurnoId,
                    esc.PersonaTerceroId,
                    SocioId: null,
                    "Tercero S6",
                    "Ingreso por mora explícita",
                    1_500L,
                    DocumentoSoporte: "ING-S6-01",
                    CodigoCuentaContable: "510450"),
                ct);
            Assert.True(ingOk.Exito, ingOk.EsFallo ? $"{ingOk.Error!.Codigo}: {ingOk.Error.Mensaje}" : null);
            asientoIngId = ingOk.Datos!.AsientoId!.Value;

            // Código inexistente o cuenta grupo no hoja debe rechazarse explícitamente.
            var ingNoExiste = await servIng.RegistrarOrdenIngreso(
                new RegistrarOrdenDeIngresoComando(
                    Guid.CreateVersion7(),
                    esc.TurnoId,
                    esc.PersonaTerceroId,
                    SocioId: null,
                    "Tercero S6",
                    "Cuenta inexistente",
                    1_000L,
                    DocumentoSoporte: "ING-S6-ERR",
                    CodigoCuentaContable: "999999"),
                ct);
            Assert.True(ingNoExiste.EsFallo);
            Assert.Equal("E-CON-CUENTA-NO-ENCONTRADA", ingNoExiste.Error!.Codigo);
        }

        // 2) Orden de Pago con CodigoCuentaContable = "410115" debe debitar la cuenta 410115.
        Guid? solicitudPagoId;
        var cmdPagoBase = new RegistrarOrdenDePagoComando(
            Guid.CreateVersion7(),
            esc.TurnoId,
            esc.PersonaTerceroId,
            ProveedorId: null,
            "Beneficiario S6",
            "Gasto explícito intereses",
            1_200L,
            "DOC-S6-PAG-01",
            CodigoCuentaContable: "410115");

        using (SesionActual.Establecer(esc.CajeroId, "caj.s6a", esc.SesionCajeroId, ["CAJERO"]))
        {
            var pend = await servPago.RegistrarOrdenPago(cmdPagoBase, ct);
            Assert.True(pend.Exito, pend.EsFallo ? $"{pend.Error!.Codigo}: {pend.Error.Mensaje}" : null);
            solicitudPagoId = pend.Datos!.SolicitudAprobacionId;
        }

        AprobarSolicitud(solicitudPagoId!.Value, esc.SupervisorId, esc.SesionSupervisorId);

        Guid asientoPagId;
        using (SesionActual.Establecer(esc.CajeroId, "caj.s6a", esc.SesionCajeroId, ["CAJERO"]))
        {
            var pagOk = await servPago.RegistrarOrdenPago(
                cmdPagoBase with { ComandoId = Guid.CreateVersion7(), SolicitudAprobacionId = solicitudPagoId, AprobadoPor = esc.SupervisorId },
                ct);
            Assert.True(pagOk.Exito, pagOk.EsFallo ? $"{pagOk.Error!.Codigo}: {pagOk.Error.Mensaje}" : null);
            asientoPagId = pagOk.Datos!.AsientoId!.Value;
        }

        using var cn = AbrirConexion();
        var haberIngCodigo = cn.ExecuteScalar<string>(
            "SELECT p.codigo FROM con_asiento_detalle d JOIN con_plan_cuenta p ON p.cuenta_contable_id = d.cuenta_contable_id WHERE d.asiento_id = @id AND d.haber > 0 LIMIT 1;",
            new { id = asientoIngId });
        Assert.Equal("510450", haberIngCodigo);

        var debePagCodigo = cn.ExecuteScalar<string>(
            "SELECT p.codigo FROM con_asiento_detalle d JOIN con_plan_cuenta p ON p.cuenta_contable_id = d.cuenta_contable_id WHERE d.asiento_id = @id AND d.debe > 0 LIMIT 1;",
            new { id = asientoPagId });
        Assert.Equal("410115", debePagCodigo);
    }

    private ServiceProvider CrearProveedor()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        using var configuracion = new ConfigurationManager();
        RegistroServicios.Registrar(servicios, configuracion);
        servicios.RemoveAll<FabricaConexiones>();
        servicios.AddSingleton(fabrica);
        servicios.RemoveAll<TimeProvider>();
        servicios.AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 15, 0, 0, TimeSpan.Zero)));
        return servicios.BuildServiceProvider();
    }

    private EscenarioS6 PrepararEscenario()
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);
        SemillaContablePrueba.AsegurarTodoBase(tx.Connection!, tx);

        var n1 = Interlocked.Increment(ref _sec);
        var n2 = Interlocked.Increment(ref _sec);
        var n3 = Interlocked.Increment(ref _sec);
        var tag = Guid.CreateVersion7().ToString("N")[^6..];

        var contadorId = Guid.CreateVersion7();
        var sesContId = Guid.CreateVersion7();
        var cajeroId = Guid.CreateVersion7();
        var sesCajId = Guid.CreateVersion7();
        var supervisorId = Guid.CreateVersion7();
        var sesSupId = Guid.CreateVersion7();
        var rolContador = cn.ExecuteScalar<Guid?>("SELECT rol_id FROM aud_rol WHERE nombre = 'CONTADOR' LIMIT 1;", transaction: tx) ?? IdRolContador;

        InsertarUsuario(cn, tx, contadorId, sesContId, $"con_{tag}", $"181{n1:D7}", rolContador);
        InsertarUsuario(cn, tx, cajeroId, sesCajId, $"caj_{tag}", $"182{n2:D7}", IdRolCajero);
        InsertarUsuario(cn, tx, supervisorId, sesSupId, $"sup_{tag}", $"183{n3:D7}", IdRolSupervisor);

        var personaTerceroId = Guid.CreateVersion7();
        var asConTxId = Guid.CreateVersion7();
        var asSinTxId = Guid.CreateVersion7();
        var turnoId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT OR IGNORE INTO aud_rol_permiso(rol_id,permiso,monto_limite)
            VALUES
              (@rolCont,'d8.corregir_asiento',999999999999999),
              (@rolCaj,'d9.registrar_orden_de_ingreso',999999999999999),
              (@rolCaj,'d9.registrar_orden_de_pago',999999999999999);

            INSERT INTO con_ejercicio(ejercicio_id,anio,estado)
            SELECT @ej,2026,'ABIERTO' WHERE NOT EXISTS (SELECT 1 FROM con_ejercicio WHERE anio = 2026);
            INSERT INTO con_periodo_contable(periodo_contable_id,ejercicio_id,mes,estado)
            SELECT @per,(SELECT ejercicio_id FROM con_ejercicio WHERE anio = 2026 LIMIT 1),11,'ABIERTO'
            WHERE NOT EXISTS (SELECT 1 FROM con_periodo_contable p JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id WHERE e.anio = 2026 AND p.mes = 11);

            INSERT OR IGNORE INTO reg_provincia(provincia_id,nombre) VALUES(@prv,'Pichincha');
            INSERT OR IGNORE INTO reg_canton(canton_id,provincia_id,nombre) VALUES(@can,@prv,'Quito');
            INSERT INTO reg_parroquia(parroquia_id,canton_id,nombre,tipo) VALUES(@par,@can,'Centro','URBANA');
            INSERT INTO reg_institucion(institucion_id,ruc,denominacion,tipo_entidad,resolucion_seps,fecha_resolucion,
                estado_juridico,estado_regularizacion,fecha_limite_regularizacion,seguro_depositos,telefono,correo_electronico)
            SELECT @instId,@ruc,'Caja S6','AHORRO','SEPS-S6','2020-01-01','ACTIVA','REGULARIZADA','2027-01-01',0,'022000006','s6@caja.ec'
            WHERE NOT EXISTS (SELECT 1 FROM reg_institucion);
            INSERT INTO reg_oficina(oficina_id,institucion_id,parroquia_id,codigo_seps,direccion,exhibe_autorizacion)
            SELECT @ofId,(SELECT institucion_id FROM reg_institucion LIMIT 1),@par,@codOf,'Av S6',1
            WHERE NOT EXISTS (SELECT 1 FROM reg_oficina);
            INSERT INTO tes_caja(caja_id,oficina_id,tipo,limite_efectivo) VALUES(@cajaId,(SELECT oficina_id FROM reg_oficina LIMIT 1),'VENTANILLA',5000000);
            INSERT INTO tes_turno_caja(turno_id,caja_id,cajero_id,fecha,saldo_inicial,saldo_sistema,estado)
            VALUES(@turnoId,@cajaId,@cajeroId,'2026-11-26',50000,50000,'ABIERTO');

            INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
            VALUES(@pTer,'N','C',@idTer,'Carlos','Vera','1989-01-01','M','SOLTERO','ECU','ECU','SUPERIOR','PRIVADO','COMERCIO',120000,0,'2026-01-01T00:00:00.000Z');
            """,
            new
            {
                rolCont = rolContador,
                rolCaj = IdRolCajero,
                ej = Guid.CreateVersion7(),
                per = Guid.CreateVersion7(),
                prv = $"PRV-{tag}",
                can = $"CAN-{tag}",
                par = $"PAR-{tag}",
                instId = Guid.CreateVersion7(),
                ruc = $"17966{n1:D8}",
                ofId = Guid.CreateVersion7(),
                codOf = $"OF-{tag}",
                cajaId = Guid.CreateVersion7(),
                turnoId,
                cajeroId,
                pTer = personaTerceroId,
                idTer = $"184{n1:D7}",
            },
            tx);

        var perRealId = cn.ExecuteScalar<Guid>(
            "SELECT p.periodo_contable_id FROM con_periodo_contable p JOIN con_ejercicio e ON e.ejercicio_id=p.ejercicio_id WHERE e.anio=2026 AND p.mes=11 LIMIT 1;",
            transaction: tx);
        cn.Execute(
            """
            INSERT INTO con_asiento_contable(asiento_id,numero,periodo_contable_id,fecha,tipo,origen,glosa,elaborado_por,hash_registro,estado,total_debe,total_haber)
            VALUES
              (@as1,@num1,@per,'2026-11-26','DIARIO','AUTOMATICO','Asiento con tx',@sys,@h,'BORRADOR',1000,1000),
              (@as2,@num2,@per,'2026-11-26','DIARIO','AUTOMATICO','Asiento interno sin tx',@sys,@h,'BORRADOR',1000,1000);
            INSERT INTO con_asiento_detalle(detalle_id,asiento_id,cuenta_contable_id,debe,haber)
            VALUES
              (@d1,@as1,@cta1,1000,0),(@d2,@as1,@cta2,0,1000),
              (@d3,@as2,@cta1,1000,0),(@d4,@as2,@cta2,0,1000);
            UPDATE con_asiento_contable SET estado='APROBADO', aprobado_por=@sys WHERE asiento_id IN (@as1, @as2);
            INSERT INTO tes_transaccion(transaccion_id,comprobante,turno_id,tipo_id,fecha_contable,fecha_hora_real,valor,estado,registrado_por,asiento_id,hash_registro)
            VALUES(@tx1,@cmp1,@turnoId,@tipoDep,'2026-11-26','2026-11-26T09:00:00.000Z',1000,'V',@sys,@as1,@h);
            """,
            new
            {
                as1 = asConTxId,
                as2 = asSinTxId,
                num1 = $"AS-S6A-{tag}",
                num2 = $"AS-S6B-{tag}",
                per = perRealId,
                sys = SesionActual.UsuarioSistemaId,
                h = new string('b', 64),
                d1 = Guid.CreateVersion7(),
                d2 = Guid.CreateVersion7(),
                d3 = Guid.CreateVersion7(),
                d4 = Guid.CreateVersion7(),
                cta1 = SemillaContablePrueba.CuentaEfectivo110105,
                cta2 = SemillaContablePrueba.CuentaDepositosAhorro210135,
                tx1 = Guid.CreateVersion7(),
                cmp1 = $"CMP-S6-{tag}",
                turnoId,
                tipoDep = SemillaContablePrueba.TipoDepositoAhorro,
            },
            tx);

        tx.Commit();
        return new EscenarioS6(contadorId, sesContId, cajeroId, sesCajId, supervisorId, sesSupId, personaTerceroId, asConTxId, asSinTxId, turnoId);
    }

    private void AprobarSolicitud(Guid solicitudId, Guid supervisorId, Guid sesionSupId)
    {
        using var cn = AbrirConexion();
        SesionDePrueba = sesionSupId;
        try
        {
            cn.Execute(
                "UPDATE aud_solicitud_aprobacion SET estado='APROBADA', aprobador_id=@sup, fecha_resolucion='2026-11-26T15:30:00.000Z' WHERE solicitud_aprobacion_id=@id;",
                new { sup = supervisorId, id = solicitudId });
        }
        finally
        {
            SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        }
    }

    private static void InsertarUsuario(
        System.Data.IDbConnection cn,
        System.Data.IDbTransaction tx,
        Guid usuarioId,
        Guid sesionId,
        string nombre,
        string ident,
        Guid rolId)
    {
        var personaId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
            VALUES(@personaId,'N','C',@ident,'Usuario',@nombre,'1990-01-01','M','SOLTERO','ECU','ECU','SUPERIOR','EMPLEADO','SERVICIOS',100000,0,'2026-01-01T00:00:00.000Z');
            INSERT INTO aud_usuario(usuario_id,persona_id,nombre_usuario,hash_clave,segundo_factor_activo,estado,fecha_alta)
            VALUES(@usuarioId,@personaId,@nombre,'$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',0,'ACTIVO','2026-01-01');
            INSERT INTO aud_usuario_rol(usuario_id,rol_id,desde,asignado_por) VALUES(@usuarioId,@rol,'2026-01-01',@sys);
            INSERT INTO aud_sesion_usuario(sesion_usuario_id,usuario_id,inicio,ip,dispositivo,resultado,huella_token)
            VALUES(@sesionId,@usuarioId,'2026-11-26T08:00:00.000Z','127.0.0.1','TEST-S6','EXITO',@hash);
            """,
            new
            {
                personaId,
                ident = ident.Length > 10 ? ident[^10..] : ident,
                usuarioId,
                nombre,
                rol = rolId,
                sys = SesionActual.UsuarioSistemaId,
                sesionId,
                hash = Convert.ToHexStringLower(SHA256.HashData(sesionId.ToByteArray())),
            },
            tx);
    }

    private sealed class StubConsultasS6(TablaReporte tabla) : IConsultasContables
    {
        public Task<Resultado<TablaReporte>> BalanceGeneral(DateOnly corte, int? nivel = null, CancellationToken ct = default) => Task.FromResult(Resultado<TablaReporte>.Exito(tabla));
        public Task<Resultado<TablaReporte>> EstadoResultados(DateOnly corte, int? nivel = null, CancellationToken ct = default) => Task.FromResult(Resultado<TablaReporte>.Exito(tabla));
        public Task<Resultado<TablaReporte>> BalanceComprobacion(DateOnly corte, int? nivel = null, CancellationToken ct = default) => Task.FromResult(Resultado<TablaReporte>.Exito(tabla));
        public Task<Resultado<TablaReporte>> MayorGeneral(Guid? cuentaContableId, DateOnly desde, DateOnly corte, CancellationToken ct = default) => Task.FromResult(Resultado<TablaReporte>.Exito(tabla));
        public Task<Resultado<TablaReporte>> DiarioGeneral(DateOnly desde, DateOnly hasta, CancellationToken ct = default) => Task.FromResult(Resultado<TablaReporte>.Exito(tabla));
        public Task<Resultado<TablaReporte>> SaldosAlCorte(DateOnly corte, IReadOnlyList<string> grupos, CancellationToken ct = default) => Task.FromResult(Resultado<TablaReporte>.Exito(tabla));
        public Task<Resultado<TablaReporte>> FlujoEfectivo(DateOnly corte, CancellationToken ct = default) => Task.FromResult(Resultado<TablaReporte>.Exito(tabla));
        public Task<Resultado<TablaReporte>> PresupuestoContraReal(Guid ejercicioId, CancellationToken ct = default) => Task.FromResult(Resultado<TablaReporte>.Exito(tabla));
        public Task<Resultado<TablaReporte>> PlanDeCuentas(CancellationToken ct = default) => Task.FromResult(Resultado<TablaReporte>.Exito(tabla));
    }

    private sealed record EscenarioS6(
        Guid ContadorId,
        Guid SesionContadorId,
        Guid CajeroId,
        Guid SesionCajeroId,
        Guid SupervisorId,
        Guid SesionSupervisorId,
        Guid PersonaTerceroId,
        Guid AsientoAutomaticoConTxId,
        Guid AsientoAutomaticoSinTxId,
        Guid TurnoId);
}
