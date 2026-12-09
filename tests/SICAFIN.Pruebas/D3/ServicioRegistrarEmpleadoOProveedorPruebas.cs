using System.Reflection;
using Dapper;
using Grpc.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Aplicacion.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;
using SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.D3;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.D3;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-109")]
public sealed class ServicioRegistrarEmpleadoOProveedorPruebas : BaseDePrueba
{
    private static readonly Guid RolSecretarioId = Guid.Parse("9ebd01bb-dc09-51e1-a43c-21ce36f442ea");
    private static readonly Guid RolCajeroId = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly DateTimeOffset AhoraBaseUtc = new(2026, 11, 26, 16, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly FechaOperativaSemilla = new(2026, 11, 26);

    [Fact]
    [Trait("Criterio", "SCRUM-109/CA-1")]
    [Trait("Criterio", "SCRUM-109/CA-3")]
    [Trait("Criterio", "SCRUM-109/CA-4")]
    public async Task RegistrarRol_EmpleadoYProveedorFlujoPrincipalEIdempotencia_RegistraPendienteDiligenciaYCadenaIntegra()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Secretario#2026");

        var esc = PrepararEscenario(hashClave);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicio(reloj);

        var sesion = await IniciarSesionAsync(servicioLogin, "secretario.roles", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles))
        {
            // Precondición: persona inexistente es rechazada.
            var respNoExiste = await servicio.RegistrarRolParaServicio(
                new RegistrarRolComando(
                    Guid.CreateVersion7(),
                    Guid.CreateVersion7(),
                    ServicioRegistrarEmpleadoOProveedor.RolEmpleado,
                    Cargo: "Analista",
                    SueldoMensualCentavos: 75000),
                ct);
            Assert.True(respNoExiste.EsFallo);
            Assert.Equal("E-PER-NO-ENCONTRADA", respNoExiste.Error.Codigo);

            // Regla de dominio: empleado exige persona natural.
            var respJuridicaEmp = await servicio.RegistrarRolParaServicio(
                new RegistrarRolComando(
                    Guid.CreateVersion7(),
                    esc.PersonaJuridicaId,
                    ServicioRegistrarEmpleadoOProveedor.RolEmpleado,
                    Cargo: "Asistente",
                    SueldoMensualCentavos: 60000),
                ct);
            Assert.True(respJuridicaEmp.EsFallo);
            Assert.Equal("E-PER-EMPLEADO-PERSONA-NATURAL", respJuridicaEmp.Error.Codigo);

            // CA-1: registrar empleado sobre persona natural -> pendiente de debida diligencia (CU-D11.1).
            var cmdEmpleado = new RegistrarRolComando(
                Guid.CreateVersion7(),
                esc.PersonaNaturalId,
                ServicioRegistrarEmpleadoOProveedor.RolEmpleado,
                Cargo: "Oficial de Crédito",
                SueldoMensualCentavos: 85000,
                AfiliadoIess: true);
            var respEmp = await servicio.RegistrarRolParaServicio(cmdEmpleado, ct);
            Assert.True(respEmp.Exito, respEmp.EsFallo ? respEmp.Error.Mensaje : string.Empty);

            var datosEmp = respEmp.Datos!;
            Assert.Equal("EMPLEADO", datosEmp.TipoRol);
            Assert.True(datosEmp.PendienteDebidaDiligencia);
            Assert.Contains("CU-D11.1", datosEmp.AvisoOficialCumplimiento, StringComparison.Ordinal);
            Assert.NotNull(datosEmp.Empleado);
            Assert.Null(datosEmp.Proveedor);
            Assert.Equal(esc.PersonaNaturalId, datosEmp.Empleado!.PersonaId);
            Assert.Equal("Oficial de Crédito", datosEmp.Empleado.Cargo);
            Assert.Equal(85000L, datosEmp.Empleado.SueldoMensualCentavos);
            Assert.True(datosEmp.Empleado.AfiliadoIess);
            Assert.Equal(FechaOperativaSemilla, datosEmp.Empleado.FechaIngreso);
            Assert.Null(datosEmp.Empleado.FechaSalida);
            Assert.True(datosEmp.Empleado.Activo);

            // CA-3: comando repetido con mismo ComandoId devuelve resultado original y no duplica filas.
            var reenvioEmp = await servicio.RegistrarRolParaServicio(cmdEmpleado, ct);
            Assert.True(reenvioEmp.Exito, reenvioEmp.EsFallo ? reenvioEmp.Error.Mensaje : string.Empty);
            Assert.Equal(datosEmp.Empleado.EmpleadoId, reenvioEmp.Datos!.Empleado!.EmpleadoId);

            // CA-3: mismo ComandoId con carga distinta provoca conflicto de idempotencia.
            var conflictoEmp = await servicio.RegistrarRolParaServicio(
                cmdEmpleado with { Cargo = "Otro Cargo" },
                ct);
            Assert.True(conflictoEmp.EsFallo);
            Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflictoEmp.Error.Codigo);

            // Duplicado activo para la misma persona con distinto ComandoId -> rechazado.
            var dupEmp = await servicio.RegistrarRolParaServicio(
                cmdEmpleado with { ComandoId = Guid.CreateVersion7() },
                ct);
            Assert.True(dupEmp.EsFallo);
            Assert.Equal("E-PER-EMPLEADO-ACTIVO-DUPLICADO", dupEmp.Error.Codigo);

            // CA-1: registrar proveedor sobre persona jurídica -> ACTIVO, pendiente de debida diligencia.
            var cmdProveedor = new RegistrarRolComando(
                Guid.CreateVersion7(),
                esc.PersonaJuridicaId,
                ServicioRegistrarEmpleadoOProveedor.RolProveedor,
                BienOServicio: "Servicios de auditoría externa",
                EsFondeador: true);
            var respProv = await servicio.RegistrarRolParaServicio(cmdProveedor, ct);
            Assert.True(respProv.Exito, respProv.EsFallo ? respProv.Error.Mensaje : string.Empty);

            var datosProv = respProv.Datos!;
            Assert.Equal("PROVEEDOR", datosProv.TipoRol);
            Assert.True(datosProv.PendienteDebidaDiligencia);
            Assert.Contains("CU-D11.1", datosProv.AvisoOficialCumplimiento, StringComparison.Ordinal);
            Assert.Null(datosProv.Empleado);
            Assert.NotNull(datosProv.Proveedor);
            Assert.Equal(esc.PersonaJuridicaId, datosProv.Proveedor!.PersonaId);
            Assert.Equal("Servicios de auditoría externa", datosProv.Proveedor.BienOServicio);
            Assert.True(datosProv.Proveedor.EsFondeador);
            Assert.Equal("ACTIVO", datosProv.Proveedor.Estado);

            // CA-3: reenvío de proveedor con mismo ComandoId devuelve resultado original.
            var reenvioProv = await servicio.RegistrarRolParaServicio(cmdProveedor, ct);
            Assert.True(reenvioProv.Exito);
            Assert.Equal(datosProv.Proveedor.ProveedorId, reenvioProv.Datos!.Proveedor!.ProveedorId);
        }

        Assert.Equal(1L, ContarFilas($"per_empleado WHERE persona_id = '{esc.PersonaNaturalId:D}' AND fecha_salida IS NULL"));
        Assert.Equal(1L, ContarFilas($"per_proveedor WHERE persona_id = '{esc.PersonaJuridicaId:D}' AND estado = 'ACTIVO'"));
        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-109/CA-2")]
    [Trait("Criterio", "SCRUM-109/CA-3")]
    [Trait("Criterio", "SCRUM-109/CA-4")]
    public async Task TerminarRol_DesvincularEmpleadoYCambiarEstadoProveedor_PersisteYValidaGrpc()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Secretario#2026");

        var esc = PrepararEscenario(hashClave);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicio(reloj);

        var sesion = await IniciarSesionAsync(servicioLogin, "secretario.roles", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles))
        {
            var regEmp = await servicio.RegistrarRol(
                new RegistrarRolComando(
                    Guid.CreateVersion7(),
                    esc.PersonaNaturalId,
                    ServicioRegistrarEmpleadoOProveedor.RolEmpleado,
                    Cargo: "Auxiliar Contable",
                    SueldoMensualCentavos: 65000,
                    AfiliadoIess: true,
                    FechaIngreso: new DateOnly(2026, 11, 1)),
                ct);
            Assert.True(regEmp.EsExito, regEmp.EsFallo ? regEmp.Error.Mensaje : string.Empty);
            var empleadoId = regEmp.Valor.Empleado!.EmpleadoId;

            var regProv = await servicio.RegistrarRol(
                new RegistrarRolComando(
                    Guid.CreateVersion7(),
                    esc.PersonaJuridicaId,
                    ServicioRegistrarEmpleadoOProveedor.RolProveedor,
                    BienOServicio: "Mantenimiento de equipos",
                    EsFondeador: false),
                ct);
            Assert.True(regProv.EsExito, regProv.EsFallo ? regProv.Error.Mensaje : string.Empty);
            var proveedorId = regProv.Valor.Proveedor!.ProveedorId;

            // CA-2: desvincular empleado (Flujo 1a) con idempotencia (CA-3).
            var cmdDesv = new TerminarRolComando(
                Guid.CreateVersion7(),
                ServicioRegistrarEmpleadoOProveedor.RolEmpleado,
                empleadoId,
                FechaSalida: FechaOperativaSemilla);
            var respDesv = await servicio.TerminarRol(cmdDesv, ct);
            Assert.True(respDesv.EsExito, respDesv.EsFallo ? respDesv.Error.Mensaje : string.Empty);
            Assert.False(respDesv.Valor.Empleado!.Activo);
            Assert.Equal(FechaOperativaSemilla, respDesv.Valor.Empleado.FechaSalida);
            Assert.False(respDesv.Valor.PendienteDebidaDiligencia);

            var reenvioDesv = await servicio.TerminarRol(cmdDesv, ct);
            Assert.True(reenvioDesv.EsExito);
            Assert.Equal(FechaOperativaSemilla, reenvioDesv.Valor.Empleado!.FechaSalida);

            // CA-2: cambiar estado de proveedor a INACTIVO vía adaptador gRPC (sin using SICAFIN.Contratos).
            var grpc = new SociosGrpc(
                CrearServicioConsentimientos(reloj),
                CrearServicioRegistrarPersona(reloj),
                servicioRegistrarEmpleadoOProveedor: servicio);

            var reqTerminarProv = CrearMensajeContrato("SICAFIN.Contratos.D3.TerminarRolEmpleadoOProveedorSolicitud");
            FijarPropiedad(reqTerminarProv, "ComandoId", CrearComandoIdContrato(Guid.CreateVersion7()));
            FijarPropiedad(reqTerminarProv, "TipoRol", "PROVEEDOR");
            FijarPropiedad(reqTerminarProv, "RolId", proveedorId.ToString("D"));
            FijarPropiedad(reqTerminarProv, "NuevoEstadoProveedor", "INACTIVO");

            var respGrpc = await InvocarGrpcAsync(
                grpc,
                nameof(SociosGrpc.TerminarRolEmpleadoOProveedor),
                reqTerminarProv,
                new ContextoLlamadaGrpcPrueba(ct));
            Assert.True((bool)ObtenerPropiedad(respGrpc, "Exito")!);
            var provGrpc = ObtenerPropiedad(respGrpc, "Proveedor")!;
            Assert.Equal("INACTIVO", (string)ObtenerPropiedad(provGrpc, "Estado")!);

            // Reactivar proveedor (ES-22) también soportado.
            var reactivar = await servicio.TerminarRolParaServicio(
                new TerminarRolComando(
                    Guid.CreateVersion7(),
                    ServicioRegistrarEmpleadoOProveedor.RolProveedor,
                    proveedorId,
                    NuevoEstadoProveedor: "ACTIVO"),
                ct);
            Assert.True(reactivar.Exito, reactivar.EsFallo ? reactivar.Error.Mensaje : string.Empty);
            Assert.Equal("ACTIVO", reactivar.Datos!.Proveedor!.Estado);

            // Validar también RegistrarRolEmpleadoOProveedor por gRPC (persona natural como proveedor).
            var reqRegGrpc = CrearMensajeContrato("SICAFIN.Contratos.D3.RegistrarRolEmpleadoOProveedorSolicitud");
            FijarPropiedad(reqRegGrpc, "ComandoId", CrearComandoIdContrato(Guid.CreateVersion7()));
            FijarPropiedad(reqRegGrpc, "PersonaId", esc.PersonaNaturalId.ToString("D"));
            FijarPropiedad(reqRegGrpc, "TipoRol", "PROVEEDOR");
            FijarPropiedad(reqRegGrpc, "BienOServicio", "Capacitación cooperativa");
            FijarPropiedad(reqRegGrpc, "EsFondeador", false);

            var respRegGrpc = await InvocarGrpcAsync(
                grpc,
                nameof(SociosGrpc.RegistrarRolEmpleadoOProveedor),
                reqRegGrpc,
                new ContextoLlamadaGrpcPrueba(ct));
            Assert.True((bool)ObtenerPropiedad(respRegGrpc, "Exito")!);
            Assert.True((bool)ObtenerPropiedad(respRegGrpc, "PendienteDebidaDiligencia")!);
        }

        Assert.Equal(1L, ContarFilas($"per_empleado WHERE persona_id = '{esc.PersonaNaturalId:D}' AND fecha_salida = '2026-11-26'"));
        Assert.Equal(1L, ContarFilas($"per_proveedor WHERE persona_id = '{esc.PersonaJuridicaId:D}' AND estado = 'ACTIVO'"));
        Assert.Equal(1L, ContarFilas($"per_proveedor WHERE persona_id = '{esc.PersonaNaturalId:D}' AND estado = 'ACTIVO'"));
        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-109/CA-1")]
    [Trait("Criterio", "SCRUM-109/CA-4")]
    public async Task RegistrarRol_SinPermisoORolSecretario_RechazaYModuloSociosResuelveServicioEnDI()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Cajero#2026");

        var esc = PrepararEscenario(hashClave, otorgarPermisoSecretario: false);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicio(reloj);

        var sesionCajero = await IniciarSesionAsync(servicioLogin, "cajero.roles", "Clave!Cajero#2026", ct);
        using (SesionActual.Establecer(sesionCajero.UsuarioId, sesionCajero.NombreUsuario, sesionCajero.SesionUsuarioId, sesionCajero.Roles))
        {
            var resp = await servicio.RegistrarRolParaServicio(
                new RegistrarRolComando(
                    Guid.CreateVersion7(),
                    esc.PersonaNaturalId,
                    ServicioRegistrarEmpleadoOProveedor.RolEmpleado,
                    Cargo: "Mensajero",
                    SueldoMensualCentavos: 50000),
                ct);
            Assert.True(resp.EsFallo);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", resp.Error.Codigo);
        }

        // Verificar registro DI en ModuloSocios sin tocar Program.cs / RegistroServicios.cs.
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Datos:RutaBase"] = RutaBase,
                ["Datos:Proteccion"] = "Ninguna",
            })
            .Build();
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton<IHostEnvironment>(new EntornoDesarrolloPrueba());
        RegistroServicios.Registrar(servicios, configuracion);
        servicios.AddSingleton(CrearFabrica());
        await using var sp = servicios.BuildServiceProvider();
        using var scope = sp.CreateScope();
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IEmpleadoRepositorio>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IProveedorRepositorio>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ServicioRegistrarEmpleadoOProveedor>());

        Assert.Equal(0L, ContarFilas("per_empleado"));
        Assert.Equal(0L, ContarFilas("per_proveedor"));
        VerificarCadenaBitacoraIntegra();
    }

    private EscenarioRoles PrepararEscenario(string hashClave, bool otorgarPermisoSecretario = true)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var personaSecId = Guid.CreateVersion7();
        var personaCajId = Guid.CreateVersion7();
        var personaNaturalId = Guid.CreateVersion7();
        var personaJuridicaId = Guid.CreateVersion7();
        var usuarioSecId = Guid.CreateVersion7();
        var usuarioCajId = Guid.CreateVersion7();

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @perSecId, 'N', 'C', '0901020391', 'Secretario', 'Roles', NULL,
                '1985-04-10', 'M', 'CASADO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 150000, 0, '2026-01-01T10:00:00.000Z'
            ), (
                @perCajId, 'N', 'C', '0901020392', 'Cajero', 'Roles', NULL,
                '1988-06-12', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-01-01T10:00:00.000Z'
            ), (
                @perNatId, 'N', 'C', '0901020305', 'Lucía', 'Salazar', NULL,
                '1991-09-18', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 110000, 0, '2026-11-20T10:00:00.000Z'
            ), (
                @perJurId, 'J', 'R', '1790012345001', 'Consultores Andinos', NULL, 'Consultores Andinos S.A.',
                '2015-05-01', 'NO_APLICA', 'NO_APLICA', 'ECU', 'ECU', 'NO_APLICA',
                'EMPRESA', 'SERVICIOS', 900000, 0, '2026-11-20T10:00:00.000Z'
            );

            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @secId, @perSecId, 'secretario.roles', @hashClave, 0, 'ACTIVO', '2026-01-01'
            ), (
                @cajId, @perCajId, 'cajero.roles', @hashClave, 0, 'ACTIVO', '2026-01-01'
            );

            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@secId, @rolSecId, '2026-01-01', NULL, @sistemaId),
                   (@cajId, @rolCajId, '2026-01-01', NULL, @sistemaId);
            """,
            new
            {
                perSecId = personaSecId.ToString("D"),
                perCajId = personaCajId.ToString("D"),
                perNatId = personaNaturalId.ToString("D"),
                perJurId = personaJuridicaId.ToString("D"),
                secId = usuarioSecId.ToString("D"),
                cajId = usuarioCajId.ToString("D"),
                hashClave,
                rolSecId = RolSecretarioId.ToString("D"),
                rolCajId = RolCajeroId.ToString("D"),
                sistemaId = SesionActual.UsuarioSistemaId.ToString("D"),
            },
            tx);

        if (otorgarPermisoSecretario)
        {
            cn.Execute(
                "INSERT INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);",
                new
                {
                    rolId = RolSecretarioId.ToString("D"),
                    permiso = ServicioRegistrarEmpleadoOProveedor.PermisoRegistrarEmpleadoOProveedor,
                },
                tx);
        }

        tx.Commit();
        return new EscenarioRoles(personaNaturalId, personaJuridicaId);
    }

    private long ContarFilas(string expresion)
    {
        using var cn = AbrirConexion();
        return cn.ExecuteScalar<long>($"SELECT COUNT(*) FROM {expresion};");
    }

    private void VerificarCadenaBitacoraIntegra()
    {
        using var cn = AbrirConexion();
        Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT COUNT(*) FROM v_aud_cadena_rota;"));
    }

    private static async Task<SesionIniciada> IniciarSesionAsync(
        ServicioIniciarSesion servicioLogin,
        string nombreUsuario,
        string contrasenia,
        CancellationToken ct)
    {
        var login = await servicioLogin.IniciarSesion(
            new IniciarSesionComando(Guid.CreateVersion7(), nombreUsuario, contrasenia, "127.0.0.1", "Estacion-Secretaria"),
            ct);
        Assert.True(login.EsExito, login.EsFallo ? login.Error.Mensaje : string.Empty);
        return login.Valor;
    }

    private FabricaConexiones CrearFabrica()
    {
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = RutaBase, SinCifradoParaPruebas = true },
            SesionActual.ObtenerSesionSql);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        return fabrica;
    }

    private ServicioIniciarSesion CrearServicioIniciarSesion(TimeProvider reloj, DerivadorClaves derivador)
    {
        var fabrica = CrearFabrica();
        return new ServicioIniciarSesion(
            new UnidadDeTrabajo(fabrica, new TraductorErrores(), reloj),
            new UsuarioRepositorio(new ConsultaSql(fabrica)),
            new SesionUsuarioRepositorio(),
            derivador,
            new SesionActual(),
            reloj,
            maxIntentosFallidos: 5);
    }

    private ServicioRegistrarEmpleadoOProveedor CrearServicio(TimeProvider reloj)
    {
        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var consultas = new ConsultaSql(fabrica);
        var consentimientos = new ConsentimientoDatosRepositorio();

        return new ServicioRegistrarEmpleadoOProveedor(
            new EjecutorComandoIdempotente(uow, traductor),
            new SesionActual(),
            new SesionUsuarioRepositorio(),
            new UsuarioRepositorio(consultas),
            new PersonaRepositorio(consentimientos),
            new EmpleadoRepositorio(),
            new ProveedorRepositorio());
    }

    private ServicioRegistrarPersona CrearServicioRegistrarPersona(TimeProvider reloj)
    {
        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var consentimientos = new ConsentimientoDatosRepositorio();
        return new ServicioRegistrarPersona(
            new UnidadDeTrabajo(fabrica, traductor, reloj),
            new PersonaRepositorio(consentimientos),
            new ArchivoDigitalRepositorio(),
            consentimientos,
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            traductor,
            reloj,
            null);
    }

    private ServicioRegistrarConsentimientoDeDatos CrearServicioConsentimientos(TimeProvider reloj)
    {
        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var consentimientos = new ConsentimientoDatosRepositorio();
        return new ServicioRegistrarConsentimientoDeDatos(
            new UnidadDeTrabajo(fabrica, traductor, reloj),
            new PersonaRepositorio(consentimientos),
            consentimientos,
            new ArchivoDigitalRepositorio(),
            new SesionUsuarioRepositorio(),
            new SesionActual(),
            traductor,
            reloj,
            null);
    }

    private sealed record EscenarioRoles(Guid PersonaNaturalId, Guid PersonaJuridicaId);

    private sealed class ContextoLlamadaGrpcPrueba(CancellationToken ct) : ServerCallContext
    {
        protected override string MethodCore => "/sicafin.d3.v1.ServicioSocios/RegistrarRolEmpleadoOProveedor";
        protected override string HostCore => "localhost";
        protected override string PeerCore => "ipv4:127.0.0.1:5001";
        protected override DateTime DeadlineCore => DateTime.UtcNow.AddMinutes(5);
        protected override Metadata RequestHeadersCore { get; } = [];
        protected override CancellationToken CancellationTokenCore => ct;
        protected override Metadata ResponseTrailersCore { get; } = [];
        protected override Status StatusCore { get; set; }
        protected override WriteOptions? WriteOptionsCore { get; set; }
        protected override AuthContext AuthContextCore { get; } = new(null, new Dictionary<string, List<AuthProperty>>());
        protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) =>
            throw new NotSupportedException();
        protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) => Task.CompletedTask;
    }

    private static readonly Assembly EnsambladoContratos = Assembly.Load("SICAFIN.Contratos");

    private static object CrearMensajeContrato(string nombreCompleto)
    {
        var tipo = EnsambladoContratos.GetType(nombreCompleto, throwOnError: true)!;
        return Activator.CreateInstance(tipo)!;
    }

    private static object CrearComandoIdContrato(Guid id)
    {
        var cmd = CrearMensajeContrato("SICAFIN.Contratos.Comun.ComandoId");
        FijarPropiedad(cmd, "Valor", id.ToString("D"));
        return cmd;
    }

    private static void FijarPropiedad(object instancia, string propiedad, object? valor) =>
        instancia.GetType().GetProperty(propiedad)!.SetValue(instancia, valor);

    private static object? ObtenerPropiedad(object instancia, string propiedad) =>
        instancia.GetType().GetProperty(propiedad)!.GetValue(instancia);

    private static async Task<object> InvocarGrpcAsync(
        SociosGrpc grpc,
        string nombreMetodo,
        object solicitud,
        ServerCallContext contexto)
    {
        var metodo = typeof(SociosGrpc).GetMethod(nombreMetodo)!;
        dynamic tarea = metodo.Invoke(grpc, [solicitud, contexto])!;
        return await tarea;
    }

    private sealed class EntornoDesarrolloPrueba : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "SICAFIN.Pruebas";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
