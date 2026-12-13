using System.Reflection;
using Dapper;
using Grpc.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Socios;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Persistencia;
using SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;
using SICAFIN.Infraestructura.Datos.Repositorios.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Repositorios.Catalogos;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.Socios;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.Socios;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.Socios;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-42")]
public sealed class ServicioAbrirCuentaDeAhorroPruebas : BaseDePrueba
{
    private static readonly Guid RolSecretarioId = Guid.Parse("9ebd01bb-dc09-51e1-a43c-21ce36f442ea");
    private static readonly Guid RolCajeroId = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly DateTimeOffset AhoraBaseUtc = new(2026, 11, 26, 16, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly FechaOperativaSemilla = new(2026, 11, 26);

    [Fact]
    [Trait("Criterio", "SCRUM-42/CA-1")]
    [Trait("Criterio", "SCRUM-42/CA-5")]
    [Trait("Criterio", "SCRUM-42/CA-6")]
    public async Task AbrirCuenta_SocioActivoFlujoPrincipalEIdempotencia_AbreActivaConSaldoCeroYCadenaIntegra()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Secretario#2026");

        var esc = PrepararEscenario(hashClave, montoMinimoAperturaCentavos: 0);
        var socioInactivoId = InsertarSocio("0901020313", "SOC-000002", "RETIRADO");

        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioAbrirCuenta(reloj);

        var sesion = await IniciarSesionAsync(servicioLogin, "secretario.ahorro", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles))
        {
            // Precondición: socio no activo es rechazado.
            var respInactivo = await servicio.AbrirCuentaParaServicio(
                new AbrirCuentaDeAhorroComando(Guid.CreateVersion7(), socioInactivoId),
                ct);
            Assert.True(respInactivo.EsFallo);
            Assert.Equal("E-PER-SOCIO-NO-ACTIVO", respInactivo.Error.Codigo);

            var ofertas = await servicio.ListarOfertasParaServicio(ct);
            var oferta = Assert.Single(ofertas.Datos!);
            Assert.Equal(esc.ProductoId, oferta.ProductoId);
            var comando = new AbrirCuentaDeAhorroComando(Guid.CreateVersion7(), esc.SocioActivoId,
                ProductoId: oferta.ProductoId, VersionEsperadaId: oferta.VersionProductoId);
            var anterior = await servicio.AbrirCuentaParaServicio(comando with { VersionEsperadaId = Guid.CreateVersion7() }, ct);
            Assert.Equal("E-AHO-VERSION-OBSOLETA", anterior.Error!.Codigo);
            Assert.Equal(0L, ContarFilas("aho_cuenta_ahorro"));
            var resp = await servicio.AbrirCuentaParaServicio(comando, ct);
            Assert.True(resp.Exito, resp.EsFallo ? resp.Error.Mensaje : string.Empty);

            var datos = resp.Datos!;
            Assert.False(datos.YaExistia);
            Assert.Null(datos.DepositoInicial);
            Assert.Equal(esc.SocioActivoId, datos.Cuenta.SocioId);
            Assert.Equal("AHO-000001", datos.Cuenta.NumeroCuenta);
            Assert.Equal("V", datos.Cuenta.TipoCuenta);
            Assert.Equal("DA", datos.Cuenta.TipoDeposito);
            Assert.Equal("ACTIVA", datos.Cuenta.Estado);
            Assert.Equal(0L, datos.Cuenta.SaldoContableCentavos);
            Assert.Equal(0L, datos.Cuenta.SaldoDisponibleCentavos);
            Assert.Equal(FechaOperativaSemilla, datos.Cuenta.FechaApertura);
            Assert.Equal(esc.ProductoId, datos.Cuenta.ProductoId);

            // comando repetido con mismo ComandoId devuelve resultado original y no duplica filas.
            var reenvio = await servicio.AbrirCuentaParaServicio(comando, ct);
            Assert.True(reenvio.Exito, reenvio.EsFallo ? reenvio.Error.Mensaje : string.Empty);
            Assert.Equal(datos.Cuenta.CuentaAhorroId, reenvio.Datos!.Cuenta.CuentaAhorroId);
            Assert.Equal(datos.Cuenta.NumeroCuenta, reenvio.Datos.Cuenta.NumeroCuenta);

            // mismo ComandoId con carga distinta produce conflicto de idempotencia.
            var conflicto = await servicio.AbrirCuentaParaServicio(
                comando with { SocioId = socioInactivoId },
                ct);
            Assert.True(conflicto.EsFallo);
            Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", conflicto.Error.Codigo);
        }

        Assert.Equal(1L, ContarFilas($"aho_cuenta_ahorro WHERE socio_id = '{esc.SocioActivoId:D}' AND estado = 'ACTIVA' AND saldo_contable = 0"));
        Assert.Equal(1L, ContarFilas($"aho_contrato_ahorro JOIN aho_cuenta_ahorro USING (cuenta_ahorro_id) WHERE saldo_contable = 0"));
        Assert.Equal(0L, ContarFilas("aho_movimiento_ahorro"));
        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-42/CA-2")]
    [Trait("Criterio", "SCRUM-42/CA-6")]
    public async Task AbrirCuenta_SocioYaTieneCuenta_MuestraExistenteYNoDuplica()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Secretario#2026");

        var esc = PrepararEscenario(hashClave, montoMinimoAperturaCentavos: 0);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioAbrirCuenta(reloj);

        var sesion = await IniciarSesionAsync(servicioLogin, "secretario.ahorro", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles))
        {
            var primera = await servicio.AbrirCuentaParaServicio(
                new AbrirCuentaDeAhorroComando(Guid.CreateVersion7(), esc.SocioActivoId),
                ct);
            Assert.True(primera.Exito, primera.EsFallo ? primera.Error.Mensaje : string.Empty);
            Assert.False(primera.Datos!.YaExistia);

            // segundo comando distinto para el mismo socio devuelve la cuenta existente.
            var segunda = await servicio.AbrirCuentaParaServicio(
                new AbrirCuentaDeAhorroComando(Guid.CreateVersion7(), esc.SocioActivoId),
                ct);
            Assert.True(segunda.Exito, segunda.EsFallo ? segunda.Error.Mensaje : string.Empty);
            Assert.True(segunda.Datos!.YaExistia);
            Assert.Equal(primera.Datos.Cuenta.CuentaAhorroId, segunda.Datos.Cuenta.CuentaAhorroId);
            Assert.Equal(primera.Datos.Cuenta.NumeroCuenta, segunda.Datos.Cuenta.NumeroCuenta);

            var distinta = await servicio.AbrirCuentaParaServicio(
                new AbrirCuentaDeAhorroComando(Guid.CreateVersion7(), esc.SocioActivoId, ProductoId: Guid.CreateVersion7()), ct);
            Assert.True(distinta.EsFallo);
            Assert.Equal("E-AHO-CONTRATO-DISTINTO", distinta.Error.Codigo);

            // Validación del adaptador gRPC (sin using SICAFIN.Contratos)
            var grpc = new SociosGrpc(
                CrearServicioConsentimientos(reloj),
                CrearServicioRegistrarPersona(reloj),
                servicioAbrirCuentaDeAhorro: servicio);
            var reqGrpc = CrearMensajeContrato("SICAFIN.Contratos.Socios.AbrirCuentaDeAhorroSolicitud");
            FijarPropiedad(reqGrpc, "ComandoId", CrearComandoIdContrato(Guid.CreateVersion7()));
            FijarPropiedad(reqGrpc, "SocioId", esc.SocioActivoId.ToString("D"));

            var respGrpc = await InvocarGrpcAsync(grpc, nameof(SociosGrpc.AbrirCuentaDeAhorro), reqGrpc, new ContextoLlamadaGrpcPrueba(ct));
            Assert.True((bool)ObtenerPropiedad(respGrpc, "Exito")!);
            Assert.True((bool)ObtenerPropiedad(respGrpc, "YaExistia")!);
            var cuentaGrpc = ObtenerPropiedad(respGrpc, "Cuenta")!;
            Assert.Equal("AHO-000001", (string)ObtenerPropiedad(cuentaGrpc, "NumeroCuenta")!);
        }

        Assert.Equal(1L, ContarFilas($"aho_cuenta_ahorro WHERE socio_id = '{esc.SocioActivoId:D}'"));
        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-42/CA-3")]
    [Trait("Criterio", "SCRUM-42/CA-6")]
    public async Task AbrirCuenta_MontoMinimoAperturaExigido_IndicaRequisitoYRechazaSinDepositoSuficiente()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Secretario#2026");

        var esc = PrepararEscenario(hashClave, montoMinimoAperturaCentavos: 2000); // USD 20.00
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioAbrirCuenta(reloj);

        var sesion = await IniciarSesionAsync(servicioLogin, "secretario.ahorro", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles))
        {
            // Sin depósito inicial -> indica monto mínimo y solicita registro en ventanilla.
            var sinDeposito = await servicio.AbrirCuentaParaServicio(
                new AbrirCuentaDeAhorroComando(Guid.CreateVersion7(), esc.SocioActivoId),
                ct);
            Assert.True(sinDeposito.EsFallo);
            Assert.Equal("E-AHO-MONTO-MINIMO-APERTURA", sinDeposito.Error.Codigo);
            Assert.Contains("depósito inicial", sinDeposito.Error.Mensaje, StringComparison.Ordinal);

            // Depósito inferior al mínimo -> rechazado.
            var depositoMenor = await servicio.AbrirCuentaParaServicio(
                new AbrirCuentaDeAhorroComando(Guid.CreateVersion7(), esc.SocioActivoId, DepositoInicialCentavos: 1000, TurnoId: esc.TurnoAbiertoId),
                ct);
            Assert.True(depositoMenor.EsFallo);
            Assert.Equal("E-AHO-MONTO-MINIMO-APERTURA", depositoMenor.Error.Codigo);
        }

        Assert.Equal(0L, ContarFilas("aho_cuenta_ahorro"));
        Assert.Equal(0L, ContarFilas("tes_transaccion"));
        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-42/CA-4")]
    [Trait("Criterio", "SCRUM-42/CA-6")]
    public async Task AbrirCuenta_ConDepositoInicial_RegistraAtomicamenteYRevierteTodoAnteFallo()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Secretario#2026");

        var esc = PrepararEscenario(hashClave, montoMinimoAperturaCentavos: 2000);
        var socioRollbackId = InsertarSocio("0901020339", "SOC-000003", "ACTIVO");
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioAbrirCuenta(reloj);

        var sesion = await IniciarSesionAsync(servicioLogin, "secretario.ahorro", "Clave!Secretario#2026", ct);
        using (SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles))
        {
            // 1. Fallo en el depósito (turno inexistente) revierte la apertura completa.
            var falloTurno = await servicio.AbrirCuentaParaServicio(
                new AbrirCuentaDeAhorroComando(
                    Guid.CreateVersion7(),
                    esc.SocioActivoId,
                    DepositoInicialCentavos: 2500,
                    TurnoId: Guid.CreateVersion7()),
                ct);
            Assert.True(falloTurno.EsFallo);
            Assert.Equal("E-TES-TURNO-NO-ABIERTO", falloTurno.Error.Codigo);
            Assert.Equal(0L, ContarFilas("aho_cuenta_ahorro"));
            Assert.Equal(0L, ContarFilas("aho_movimiento_ahorro"));
            Assert.Equal(0L, ContarFilas("tes_transaccion"));

            // 2. Apertura + depósito inicial confirmados atómicamente en la misma unidad de trabajo.
            var exito = await servicio.AbrirCuentaParaServicio(
                new AbrirCuentaDeAhorroComando(
                    Guid.CreateVersion7(),
                    esc.SocioActivoId,
                    DepositoInicialCentavos: 2500,
                    TurnoId: esc.TurnoAbiertoId,
                    DocumentoSoporte: "COMP-001"),
                ct);
            Assert.True(exito.Exito, exito.EsFallo ? exito.Error.Mensaje : string.Empty);

            var datos = exito.Datos!;
            Assert.False(datos.YaExistia);
            Assert.Equal("ACTIVA", datos.Cuenta.Estado);
            Assert.Equal(2500L, datos.Cuenta.SaldoContableCentavos);
            Assert.Equal(2500L, datos.Cuenta.SaldoDisponibleCentavos);
            Assert.NotNull(datos.DepositoInicial);
            Assert.Equal(2500L, datos.DepositoInicial!.MontoCentavos);
            Assert.False(datos.DepositoInicial.RequiereFormularioLicitud);
            Assert.NotEqual(Guid.Empty, datos.DepositoInicial.MovimientoId);
            Assert.NotEqual(Guid.Empty, datos.DepositoInicial.TransaccionId);
            Assert.NotEqual(Guid.Empty, datos.DepositoInicial.AsientoId);

            // 3. Fallo contable (período contable cerrado) revierte apertura y depósito de otro socio sin dejar nada a medias.
            CerrarPeriodoContable(esc.PeriodoContableId);
            var falloContable = await servicio.AbrirCuentaParaServicio(
                new AbrirCuentaDeAhorroComando(
                    Guid.CreateVersion7(),
                    socioRollbackId,
                    DepositoInicialCentavos: 2500,
                    TurnoId: esc.TurnoAbiertoId,
                    DocumentoSoporte: "COMP-002"),
                ct);
            Assert.True(falloContable.EsFallo);
            Assert.Equal(0L, ContarFilas($"aho_cuenta_ahorro WHERE socio_id = '{socioRollbackId:D}'"));
            Assert.Equal(1L, ContarFilas("aho_cuenta_ahorro"));
            Assert.Equal(1L, ContarFilas("aho_contrato_ahorro"));
            Assert.Equal(1L, ContarFilas("aho_movimiento_ahorro"));
            Assert.Equal(1L, ContarFilas("tes_transaccion"));
            Assert.Equal(1L, ContarFilas("con_asiento_contable"));
            Assert.Equal(12500L, ObtenerSaldoSistemaTurno(esc.TurnoAbiertoId));
        }

        Assert.Equal(1L, ContarFilas($"aho_cuenta_ahorro WHERE socio_id = '{esc.SocioActivoId:D}' AND saldo_contable = 2500"));
        Assert.Equal(1L, ContarFilas("aho_contrato_ahorro JOIN aho_cuenta_ahorro USING (cuenta_ahorro_id) WHERE saldo_contable = 2500"));
        Assert.Equal(1L, ContarFilas("aho_movimiento_ahorro WHERE naturaleza = 'C' AND valor = 2500 AND saldo_resultante = 2500"));
        Assert.Equal(1L, ContarFilas("tes_transaccion WHERE valor = 2500 AND estado = 'V'"));
        Assert.Equal(1L, ContarFilas("con_asiento_contable WHERE estado = 'APROBADO'"));
        Assert.Equal(12500L, ObtenerSaldoSistemaTurno(esc.TurnoAbiertoId));
        VerificarCadenaBitacoraIntegra();
    }

    [Fact]
    [Trait("Criterio", "SCRUM-42/CA-1")]
    [Trait("Criterio", "SCRUM-42/CA-6")]
    public async Task AbrirCuenta_SinPermisoORolSecretario_RechazaYModuloSociosResuelveServicioEnDI()
    {
        var ct = TestContext.Current.CancellationToken;
        var reloj = new FakeTimeProvider(AhoraBaseUtc);
        var derivador = new DerivadorClaves();
        var hashClave = derivador.Derivar("Clave!Cajero#2026");

        var esc = PrepararEscenario(hashClave, montoMinimoAperturaCentavos: 0, otorgarPermisoSecretario: false);
        var servicioLogin = CrearServicioIniciarSesion(reloj, derivador);
        var servicio = CrearServicioAbrirCuenta(reloj);

        // Cajero sin rol SECRETARIO -> rechazado.
        var sesionCajero = await IniciarSesionAsync(servicioLogin, "cajero.ahorro", "Clave!Cajero#2026", ct);
        using (SesionActual.Establecer(sesionCajero.UsuarioId, sesionCajero.NombreUsuario, sesionCajero.SesionUsuarioId, sesionCajero.Roles))
        {
            var resp = await servicio.AbrirCuentaParaServicio(
                new AbrirCuentaDeAhorroComando(Guid.CreateVersion7(), esc.SocioActivoId),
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
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ICuentaAhorroRepositorio>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ServicioAbrirCuentaDeAhorro>());

        Assert.Equal(0L, ContarFilas("aho_cuenta_ahorro"));
        VerificarCadenaBitacoraIntegra();
    }

    private EscenarioAhorro PrepararEscenario(
        string hashClave,
        long montoMinimoAperturaCentavos,
        bool otorgarPermisoSecretario = true)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var personaSecId = Guid.CreateVersion7();
        var personaCajId = Guid.CreateVersion7();
        var usuarioSecId = Guid.CreateVersion7();
        var usuarioCajId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @perSecId, 'N', 'C', '0901020391', 'Secretario', 'Ahorro',
                '1985-04-10', 'M', 'CASADO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 150000, 0, '2026-01-01T10:00:00.000Z'
            ), (
                @perCajId, 'N', 'C', '0901020392', 'Cajero', 'Ahorro',
                '1988-06-12', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-01-01T10:00:00.000Z'
            );

            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @secId, @perSecId, 'secretario.ahorro', @hashClave, 0, 'ACTIVO', '2026-01-01'
            ), (
                @cajId, @perCajId, 'cajero.ahorro', @hashClave, 0, 'ACTIVO', '2026-01-01'
            );

            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
            VALUES (@secId, @rolSecId, '2026-01-01', NULL, @sistemaId),
                   (@cajId, @rolCajId, '2026-01-01', NULL, @sistemaId);
            """,
            new
            {
                perSecId = personaSecId.ToString("D"),
                perCajId = personaCajId.ToString("D"),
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
                new { rolId = RolSecretarioId.ToString("D"), permiso = ServicioAbrirCuentaDeAhorro.PermisoAbrirCuentaDeAhorro },
                tx);
        }

        var institucionId = Guid.CreateVersion7();
        var oficinaId = Guid.CreateVersion7();
        const string parroquiaId = "170101";
        cn.Execute(
            """
            INSERT OR IGNORE INTO reg_provincia (provincia_id, nombre) VALUES ('17', 'Pichincha');
            INSERT OR IGNORE INTO reg_canton (canton_id, provincia_id, nombre) VALUES ('1701', '17', 'Quito');
            INSERT OR IGNORE INTO reg_parroquia (parroquia_id, canton_id, nombre, tipo) VALUES ('170101', '1701', 'Centro Histórico', 'URBANA');

            INSERT INTO reg_institucion (
                institucion_id, ruc, denominacion, tipo_entidad, resolucion_seps, fecha_resolucion,
                estado_juridico, estado_regularizacion, fecha_limite_regularizacion, seguro_depositos,
                telefono, correo_electronico
            ) VALUES (
                @institucionId, '1790012345001', 'Caja de Ahorro Prueba', 'AHORRO', 'SEPS-2020-001', '2020-01-15',
                'ACTIVA', 'REGULARIZADA', '2026-12-31', 0,
                '0991234567', 'contacto@cajaprueba.ec'
            );

            INSERT INTO reg_oficina (oficina_id, institucion_id, parroquia_id, codigo_seps, direccion, exhibe_autorizacion)
            VALUES (@oficinaId, @institucionId, @parroquiaId, 'OF-001', 'Av. Principal 123', 1);
            """,
            new
            {
                institucionId = institucionId.ToString("D"),
                oficinaId = oficinaId.ToString("D"),
                parroquiaId,
            },
            tx);

        var cajaId = Guid.CreateVersion7();
        var turnoId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO tes_caja (caja_id, oficina_id, tipo, limite_efectivo)
            VALUES (@cajaId, @oficinaId, 'VENTANILLA', 5000000);

            INSERT INTO tes_turno_caja (turno_id, caja_id, cajero_id, fecha, saldo_inicial, saldo_sistema, estado)
            VALUES (@turnoId, @cajaId, @cajId, '2026-11-26', 10000, 10000, 'ABIERTO');
            """,
            new
            {
                cajaId = cajaId.ToString("D"),
                oficinaId = oficinaId.ToString("D"),
                turnoId = turnoId.ToString("D"),
                cajId = usuarioCajId.ToString("D"),
            },
            tx);

        var ejercicioId = Guid.CreateVersion7();
        var periodoId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO con_ejercicio (ejercicio_id, anio, estado)
            VALUES (@ejercicioId, 2026, 'ABIERTO');

            INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado)
            VALUES (@periodoId, @ejercicioId, 11, 'ABIERTO');
            """,
            new
            {
                ejercicioId = ejercicioId.ToString("D"),
                periodoId = periodoId.ToString("D"),
            },
            tx);

        var productoId = Guid.CreateVersion7();
        var evaluacionId = Guid.CreateVersion7();
        var versionProductoId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO cmp_producto_financiero (
                producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, evaluacion_riesgo_id, vigente_desde
            ) VALUES (
                @productoId, 'AHORRO', 'AHO-VISTA', 'Ahorro a la Vista', 'ACTIVO', @montoMinimo, @evaluacionId, '2026-01-01'
            );

            INSERT INTO pla_evaluacion_riesgo_producto (
                evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, fecha
            ) VALUES (
                @evaluacionId, @productoId, 'Riesgo operativo básico', 'BAJO', 'Control de montos y listas', '2026-01-01'
            );

            INSERT INTO aho_version_producto (
                version_producto_id, producto_id, codigo, activo, retirable, saldo_minimo
            ) VALUES (
                @versionProductoId, @productoId, 'VISTA', 1, 1, 0
            );
            """,
            new
            {
                productoId = productoId.ToString("D"),
                evaluacionId = evaluacionId.ToString("D"),
                versionProductoId = versionProductoId.ToString("D"),
                montoMinimo = montoMinimoAperturaCentavos,
            },
            tx);

        tx.Commit();

        var socioActivoId = InsertarSocio("0901020305", "SOC-000001", "ACTIVO");
        return new EscenarioAhorro(socioActivoId, productoId, versionProductoId, turnoId, periodoId);
    }

    private Guid InsertarSocio(string identificacion, string numeroSocio, string estado)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);

        var personaId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, 'Socio', 'Prueba',
                '1990-05-14', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-11-20T10:00:00.000Z'
            );

            INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador)
            VALUES (@socioId, @personaId, @numeroSocio, '2026-11-20', @estado, 0);
            """,
            new
            {
                personaId = personaId.ToString("D"),
                socioId = socioId.ToString("D"),
                identificacion,
                numeroSocio,
                estado,
            },
            tx);

        tx.Commit();
        return socioId;
    }

    private void CerrarPeriodoContable(Guid periodoId)
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
        using var cn = AbrirConexion();
        using var tx = cn.BeginTransaction(deferred: false);
        cn.Execute(
            """
            UPDATE con_periodo_contable
            SET estado = 'CERRADO', cerrado_por = @usuarioId, fecha_cierre = '2026-11-26T15:00:00.000Z'
            WHERE periodo_contable_id = @periodoId;
            """,
            new { periodoId = periodoId.ToString("D"), usuarioId = SesionActual.UsuarioSistemaId.ToString("D") },
            tx);
        tx.Commit();
    }

    private long ObtenerSaldoSistemaTurno(Guid turnoId)
    {
        using var cn = AbrirConexion();
        return cn.ExecuteScalar<long>(
            "SELECT saldo_sistema FROM tes_turno_caja WHERE turno_id = @turnoId;",
            new { turnoId = turnoId.ToString("D") });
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

    private ServicioAbrirCuentaDeAhorro CrearServicioAbrirCuenta(TimeProvider reloj)
    {
        var fabrica = CrearFabrica();
        var traductor = new TraductorErrores();
        var uow = new UnidadDeTrabajo(fabrica, traductor, reloj);
        var consultas = new ConsultaSql(fabrica);
        var sesion = new SesionActual();
        var contabilizar = new Contabilizar(
            uow,
            sesion,
            traductor,
            reloj,
            new AsientoContableRepositorio(),
            new TransaccionRepositorio());

        return new ServicioAbrirCuentaDeAhorro(
            new EjecutorComandoIdempotente(uow, traductor),
            sesion,
            new SesionUsuarioRepositorio(),
            new UsuarioRepositorio(consultas),
            new SocioRepositorio(),
            new CuentaAhorroRepositorio(),
            new ParametrosVigentes(consultas),
            contabilizar, uow, traductor);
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

    private sealed record EscenarioAhorro(
        Guid SocioActivoId,
        Guid ProductoId,
        Guid VersionProductoId,
        Guid TurnoAbiertoId,
        Guid PeriodoContableId);

    private sealed class ContextoLlamadaGrpcPrueba(CancellationToken ct) : ServerCallContext
    {
        protected override string MethodCore => "/sicafin.socios.v1.ServicioSocios/AbrirCuentaDeAhorro";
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
