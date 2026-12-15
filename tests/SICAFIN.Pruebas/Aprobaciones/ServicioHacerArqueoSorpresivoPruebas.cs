using System.Security.Cryptography;
using System.Text;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Aprobaciones;
using SICAFIN.Aplicacion.CajaOperativa;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Aprobaciones;

[Trait("Historia", "SCRUM-52")]
public sealed class ServicioHacerArqueoSorpresivoPruebas : BaseDePrueba
{
    private readonly string _dirArchivos;

    public ServicioHacerArqueoSorpresivoPruebas()
    {
        _dirArchivos = Path.Combine(Path.GetDirectoryName(RutaBase)!, "archivos_d23");
        Directory.CreateDirectory(_dirArchivos);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-52/CA-1")]
    [Trait("Criterio", "SCRUM-52/CA-5")]
    [Trait("Criterio", "SCRUM-52/CA-6")]
    public async Task FlujoPrincipal_ArquearYCerrarSorpresivo_DejaTurnoAbiertoYEsIdempotente()
    {
        var esc = SembrarEscenario(saldoSistemaCentavos: 25000, turnoAbierto: true);
        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.SupervisorId, "sup.d23", esc.SesionSupervisorId, ["SUPERVISOR"]);

        DetalleConteoEntrada[] conteo =
        [
            new(2000, 10),
            new(1000, 5),
        ];

        var previa = await servicio.ArquearSorpresivo(
            new ArquearSorpresivoConsulta(esc.CajaId, null, conteo),
            TestContext.Current.CancellationToken);
        Assert.False(previa.EsFallo, previa.EsFallo ? previa.Error?.Mensaje : null);
        Assert.Equal(25000, previa.Datos!.TotalSistemaCentavos);
        Assert.Equal(25000, previa.Datos.TotalFisicoCentavos);
        Assert.Equal(0, previa.Datos.DiferenciaCentavos);
        Assert.Equal("CUADRA", previa.Datos.Resultado);
        Assert.False(previa.Datos.RequiereJustificacion);

        var comandoId = Guid.CreateVersion7();
        var cmd = new CerrarArqueoSorpresivoComando(
            comandoId,
            esc.CajaId,
            esc.TurnoId,
            conteo,
            TestigoId: esc.TestigoId,
            Justificacion: null,
            Acta: CrearActa(esc.PoliticaRetencionId));

        var cerrado = await servicio.CerrarArqueo(cmd, TestContext.Current.CancellationToken);
        Assert.False(cerrado.EsFallo, cerrado.EsFallo ? cerrado.Error?.Mensaje : null);
        Assert.Equal("SORPRESIVO", cerrado.Datos!.TipoArqueo);
        Assert.Equal("ABIERTO", cerrado.Datos.EstadoTurno);
        Assert.Equal(esc.TestigoId, cerrado.Datos.TestigoId);
        Assert.Equal(esc.SupervisorId, cerrado.Datos.RealizadoPor);

        var repetido = await servicio.CerrarArqueo(cmd, TestContext.Current.CancellationToken);
        Assert.False(repetido.EsFallo, repetido.EsFallo ? repetido.Error?.Mensaje : null);
        Assert.Equal(cerrado.Datos.ArqueoId, repetido.Datos!.ArqueoId);

        using var cn = AbrirConexion();
        Assert.Equal("ABIERTO", cn.ExecuteScalar<string>(
            "SELECT estado FROM tes_turno_caja WHERE turno_id = @id;",
            new { id = esc.TurnoId.ToString("D") }));
        Assert.Equal(1, cn.ExecuteScalar<long>(
            "SELECT COUNT(*) FROM tes_arqueo_caja WHERE turno_id = @id AND tipo = 'SORPRESIVO';",
            new { id = esc.TurnoId.ToString("D") }));
        Assert.Equal(0, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-52/CA-2")]
    public async Task Flujo5a_DiferenciaSinJustificacion_RechazaYCierraConJustificacion()
    {
        var esc = SembrarEscenario(saldoSistemaCentavos: 25000, turnoAbierto: true);
        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.SupervisorId, "sup.d23", esc.SesionSupervisorId, ["SUPERVISOR"]);

        DetalleConteoEntrada[] conteoConFaltante = [new(2000, 12)];
        var sinJust = await servicio.CerrarArqueo(
            new CerrarArqueoSorpresivoComando(
                Guid.CreateVersion7(),
                esc.CajaId,
                esc.TurnoId,
                conteoConFaltante,
                esc.TestigoId,
                Justificacion: null,
                Acta: CrearActa(esc.PoliticaRetencionId)),
            TestContext.Current.CancellationToken);

        Assert.True(sinJust.EsFallo);
        Assert.Equal("E-TES-ARQUEO-JUSTIFICACION-REQUERIDA", sinJust.Error?.Codigo);

        var conJust = await servicio.CerrarArqueo(
            new CerrarArqueoSorpresivoComando(
                Guid.CreateVersion7(),
                esc.CajaId,
                esc.TurnoId,
                conteoConFaltante,
                esc.TestigoId,
                Justificacion: "Faltante de USD 10,00 reconocido por el cajero en acta.",
                Acta: CrearActa(esc.PoliticaRetencionId)),
            TestContext.Current.CancellationToken);

        Assert.False(conJust.EsFallo, conJust.EsFallo ? conJust.Error?.Mensaje : null);
        Assert.Equal("FALTANTE", conJust.Datos!.Resultado);
        Assert.Equal(-1000, conJust.Datos.DiferenciaCentavos);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-52/CA-4")]
    public async Task SinTurnoAbierto_RechazaOperacion()
    {
        var esc = SembrarEscenario(saldoSistemaCentavos: 10000, turnoAbierto: false);
        var servicio = CrearServicio();
        using var sesion = SesionActual.Establecer(esc.SupervisorId, "sup.d23", esc.SesionSupervisorId, ["SUPERVISOR"]);

        var res = await servicio.ArquearSorpresivo(
            new ArquearSorpresivoConsulta(esc.CajaId, null, [new(1000, 10)]),
            TestContext.Current.CancellationToken);

        Assert.True(res.EsFallo);
        Assert.Equal(CodigosError.Tes001, res.Error?.Codigo);
    }

    [Theory]
    [InlineData(true, "E-TES-007")]
    [InlineData(false, "E-TES-011")]
    [Trait("Criterio", "SCRUM-52/CA-3")]
    public void DisparadoresBase_TestigoExigidoYTestigoDistinto_LleganComoErrorFuncional(bool testigoNulo, string codigoEsperado)
    {
        var esc = SembrarEscenario(saldoSistemaCentavos: 10000, turnoAbierto: true);
        SesionDePrueba = esc.SesionSupervisorId;
        using var cn = AbrirConexion();

        var ex = Assert.Throws<SqliteException>(() => cn.Execute(
            """
            INSERT INTO tes_arqueo_caja (
                arqueo_id, caja_id, turno_id, tipo, fecha_hora, total_sistema, total_fisico,
                diferencia, resultado, realizado_por, testigo_id, archivo_id, asiento_id, justificacion
            ) VALUES (
                @id, @caja, @turno, 'SORPRESIVO', '2026-11-26T15:00:00.000Z', 10000, 10000,
                0, 'CUADRA', @cajero, @testigo, NULL, NULL, NULL
            );
            """,
            new
            {
                id = Guid.CreateVersion7().ToString("D"),
                caja = esc.CajaId.ToString("D"),
                turno = esc.TurnoId.ToString("D"),
                cajero = esc.CajeroId.ToString("D"),
                testigo = testigoNulo ? null : esc.CajeroId.ToString("D"),
            }));

        var error = new TraductorErrores().Traducir(ex);
        Assert.Equal(codigoEsperado, error.Codigo);
        Assert.Equal(TipoError.Funcional, error.Tipo);
        Assert.DoesNotContain("SQL", error.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    private ServicioHacerArqueoSorpresivo CrearServicio()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        var traductor = new TraductorErrores();
        var reloj = new FakeTimeProvider(new DateTimeOffset(2026, 11, 26, 10, 5, 0, TimeSpan.Zero));
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var consultaSql = new ConsultaSql(fabrica);
        return new ServicioHacerArqueoSorpresivo(
            new EjecutorComandoIdempotente(uow, traductor),
            uow,
            new SesionActual(),
            new SesionUsuarioRepositorio(),
            new UsuarioRepositorio(consultaSql),
            new TurnoCajaRepositorio(),
            new ArqueoCajaRepositorio(),
            new ArchivoDigitalRepositorio(),
            new AlmacenArchivoDigitalLocal(_dirArchivos),
            traductor,
            reloj);
    }

    private static ActaArqueoEntrada CrearActa(Guid politicaRetencionId) =>
        new(
            "acta-arqueo-sorpresivo.pdf",
            "INTERNA",
            Encoding.UTF8.GetBytes("%PDF-1.4\nActa firmada de arqueo sorpresivo.\n%%EOF"),
            politicaRetencionId);

    private EscenarioD23 SembrarEscenario(long saldoSistemaCentavos, bool turnoAbierto)
    {
        ManejadoresDeTipo.Registrar();
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();

        var supervisorId = Guid.CreateVersion7();
        var sesionSupervisorId = Guid.CreateVersion7();
        var cajeroId = Guid.CreateVersion7();
        var sesionCajeroId = Guid.CreateVersion7();
        var testigoId = Guid.CreateVersion7();
        var sesionTestigoId = Guid.CreateVersion7();
        var institucionId = Guid.CreateVersion7();
        var oficinaId = Guid.CreateVersion7();
        var cajaId = Guid.CreateVersion7();
        var turnoId = Guid.CreateVersion7();
        var politicaId = cn.ExecuteScalar<Guid>("SELECT politica_retencion_id FROM aud_politica_retencion LIMIT 1;");

        var rolSupervisor = cn.ExecuteScalar<Guid>("SELECT rol_id FROM aud_rol WHERE nombre = 'SUPERVISOR' LIMIT 1;");
        var rolCajero = cn.ExecuteScalar<Guid>("SELECT rol_id FROM aud_rol WHERE nombre = 'CAJERO' LIMIT 1;");

        for (var i = 0; i < 3; i++)
        {
            var u = i switch { 0 => supervisorId, 1 => cajeroId, _ => testigoId };
            var s = i switch { 0 => sesionSupervisorId, 1 => sesionCajeroId, _ => sesionTestigoId };
            var rol = i == 0 ? rolSupervisor : rolCajero;
            cn.Execute(
                """
                INSERT INTO per_persona(persona_id,tipo_persona,tipo_identificacion,identificacion,nombres,apellidos,
                    fecha_nacimiento,genero,estado_civil,nacionalidad,pais_nacimiento,nivel_instruccion,
                    actividad_sujeto,actividad_economica,ingreso_mensual,en_registro_emprendimiento,registrado_en)
                VALUES(@p,'N','C',@id,'Persona','D23','1990-01-01','M','SOLTERO','ECU','ECU','SUPERIOR',
                    'EMPLEADO','SERVICIOS',100000,0,'2026-11-26T10:00:00.000Z');
                INSERT INTO aud_usuario(usuario_id,persona_id,nombre_usuario,hash_clave,segundo_factor_activo,estado,fecha_alta)
                VALUES(@u,@p,@nom,'$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA',0,'ACTIVO','2026-01-01');
                INSERT INTO aud_sesion_usuario(sesion_usuario_id,usuario_id,inicio,ip,dispositivo,resultado,huella_token)
                VALUES(@s,@u,'2026-11-26T10:00:00.000Z','127.0.0.1','Caja-1','EXITO',@h);
                INSERT INTO aud_usuario_rol(usuario_id,rol_id,desde,asignado_por) VALUES(@u,@rol,'2026-01-01',@sys);
                """,
                new
                {
                    p = Guid.CreateVersion7(),
                    u,
                    s,
                    rol,
                    sys = SesionActual.UsuarioSistemaId,
                    id = $"175000000{i + 1}",
                    nom = $"usr_d23_{i}",
                    h = Convert.ToHexStringLower(SHA256.HashData(s.ToByteArray())),
                });
        }

        cn.Execute(
            """
            INSERT OR IGNORE INTO aud_rol_permiso(rol_id,permiso,monto_limite)
            VALUES(@rol,@permiso,999999999999999);
            INSERT OR IGNORE INTO reg_provincia(provincia_id,nombre) VALUES('PRV-D23','Pichincha');
            INSERT OR IGNORE INTO reg_canton(canton_id,provincia_id,nombre) VALUES('CAN-D23','PRV-D23','Quito');
            INSERT INTO reg_parroquia(parroquia_id,canton_id,nombre,tipo) VALUES('PAR-D23','CAN-D23','Centro','URBANA');
            INSERT INTO reg_institucion(
                institucion_id,ruc,denominacion,tipo_entidad,resolucion_seps,fecha_resolucion,
                estado_juridico,estado_regularizacion,fecha_limite_regularizacion,seguro_depositos,telefono,correo_electronico,exige_testigo_arqueo)
            VALUES(
                @inst,'1790012345001','Caja Prueba D23','AHORRO','SEPS-D23-001','2020-01-01',
                'ACTIVA','REGULARIZADA','2027-01-01',0,'022000000','caja@prueba.ec',1);
            INSERT INTO reg_oficina(oficina_id,institucion_id,parroquia_id,codigo_seps,direccion,exhibe_autorizacion)
            VALUES(@of,@inst,'PAR-D23','OF-001','Av. Central',1);
            INSERT INTO tes_caja(caja_id,oficina_id,tipo,limite_efectivo)
            VALUES(@caja,@of,'VENTANILLA',500000);
            INSERT INTO tes_turno_caja(turno_id,caja_id,cajero_id,fecha,saldo_inicial,saldo_sistema,estado)
            VALUES(@turno,@caja,@cajero,'2026-11-26',@saldo,@saldo,@estado);
            """,
            new
            {
                rol = rolSupervisor,
                permiso = ServicioHacerArqueoSorpresivo.PermisoHacerArqueoSorpresivo,
                inst = institucionId,
                of = oficinaId,
                caja = cajaId,
                turno = turnoId,
                cajero = cajeroId,
                saldo = saldoSistemaCentavos,
                estado = turnoAbierto ? "ABIERTO" : "CERRADO",
            });

        return new EscenarioD23(supervisorId, sesionSupervisorId, cajeroId, testigoId, cajaId, turnoId, politicaId);
    }

    private sealed record EscenarioD23(
        Guid SupervisorId,
        Guid SesionSupervisorId,
        Guid CajeroId,
        Guid TestigoId,
        Guid CajaId,
        Guid TurnoId,
        Guid PoliticaRetencionId);
}
