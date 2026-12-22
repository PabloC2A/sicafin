using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Avalonia.Controls;
using Avalonia.Threading;
using Dapper;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Seguridad;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.ControlAcceso;

[CollectionDefinition("Configuracion de institucion y oficinas", DisableParallelization = true)]
public sealed class ColeccionConfiguracionInstitucion { }

[Collection("Configuracion de institucion y oficinas")]
[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-34")]
public sealed class ServicioConfigurarInstitucionYOficinasPruebas : BaseDePrueba
{
    private const string RolAdminId = "a07564e0-6d4c-5561-9aa2-8530b9132c29";
    private const string RolCajeroId = "3a261ac5-b646-55ae-b064-d7fed20997c5";

    /// <summary>Verifica el flujo institucional del escritorio contra el servicio y la base cifrada reales.</summary>
    [Fact]
    [Trait("Criterio", "SCRUM-34/CA-1")]
    [Trait("Criterio", "SCRUM-34/CA-2")]
    [Trait("Criterio", "SCRUM-34/CA-3")]
    [Trait("Criterio", "SCRUM-34/CA-4")]
    [Trait("Criterio", "SCRUM-34/CA-5")]
    [Trait("Criterio", "SCRUM-34/CA-6")]
    public async Task Institucion_EscritorioConServicioReal_ConfiguraActualizaYConservaHistorial()
    {
        var ct = TestContext.Current.CancellationToken;
        const string contrasenia = "Clave!Admin#2026";
        var hash = new DerivadorClaves().Derivar(contrasenia);
        var claveBase = "x'" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)) + "'";
        var (rutaBase, _) = CrearBaseCifradaConUsuario(
            "institucion-escritorio.db", claveBase, "admin.institucion", hash,
            "0102030911", RolAdminId);
        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = rutaBase, ClaveBase = claveBase, Proteccion = ProteccionClave.Ninguna },
            () => SesionActual.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);
        using (var cn = fabrica.Abrir())
        {
            SembrarUsuarioEnConexion(cn, "cajero.institucion", hash, "0102030912", "N", "ACTIVO", RolCajeroId, null);
            cn.Execute("""
                INSERT OR IGNORE INTO reg_provincia (provincia_id, nombre) VALUES ('11', 'Loja');
                INSERT OR IGNORE INTO reg_canton (canton_id, provincia_id, nombre) VALUES ('1101', '11', 'Loja');
                INSERT INTO reg_parroquia (parroquia_id, canton_id, nombre, tipo) VALUES
                    ('110150', '1101', 'El Sagrario', 'URBANA'),
                    ('110151', '1101', 'San Sebastián', 'URBANA');
                """);
        }

        using var rsaCa = RSA.Create(2048);
        using var certCa = CrearCaInterna(rsaCa);
        using var rsaSrv = RSA.Create(2048);
        using var certSrv = CrearCertificadoFirmadoPorCa("CN=localhost", rsaSrv, certCa);
        var rutaPfx = Path.Combine(CarpetaTemporal, "institucion-escritorio.pfx");
        const string clavePfx = "pfx-institucion";
        File.WriteAllBytes(rutaPfx, certSrv.Export(X509ContentType.Pfx, clavePfx));
        await using var aplicacion = SICAFIN.Servicio.Program.CrearAplicacion(
            [
                "--environment=Development",
                "--Kestrel:Endpoints:GrpcTls:Url=https://127.0.0.1:0",
                "--Kestrel:Endpoints:GrpcTls:Protocols=Http2",
                $"--Servidor:Certificado:Ruta={rutaPfx}",
                $"--Servidor:Certificado:Contrasenia={ProtegerParaPrueba(clavePfx)}",
                $"--Datos:RutaBase={rutaBase}",
                $"--Datos:ClaveBase={claveBase}",
                "--Datos:Proteccion=Ninguna",
            ]);
        await aplicacion.StartAsync(ct);
        try
        {
            var direccion = aplicacion.Services.GetRequiredService<IServer>()
                .Features.GetRequiredFeature<IServerAddressesFeature>().Addresses.Single();
            using var manejador = new ManejadorRespuestaVinculoPerdida(certCa, certSrv);
            using var canal = new CanalServicio(manejador, new OpcionesCanalServicio
            {
                DireccionServidor = direccion,
                CertificadoCaInterna = certCa,
                HuellaSpkiCaSha256 = CanalServicio.CalcularHuellaSpki(certCa),
                MaximoIntentosEscritura = 1,
            });
            await VerificarDenegacionSinRolAdministradorAsync(canal, aplicacion.Services, fabrica, contrasenia, ct);

            var login = new PantallaAdministracionViewModel(canal)
            {
                NombreUsuario = "admin.institucion",
                Contrasenia = contrasenia,
            };
            ResultadoInicioSesionCliente? sesion = null;
            login.SesionIniciada += resultado => sesion = resultado;
            await login.IniciarSesionCommand.ExecuteAsync(null);
            Assert.Null(login.MensajeError);
            Assert.NotNull(sesion);
            canal.EstablecerSesion(sesion.TokenSesion);

            await VerificarInstitucionEnInterfaz(canal, fabrica, sesion.UsuarioId, manejador);
        }
        finally
        {
            await aplicacion.StopAsync(ct);
        }
    }
    private static Task VerificarDenegacionSinRolAdministradorAsync(
        CanalServicio canal,
        IServiceProvider servicios,
        FabricaConexiones fabrica,
        string contrasenia,
        CancellationToken ct) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            var catalogo = new CatalogoPantallas(canal);
            using var principal = new MainWindowViewModel(catalogo, canal);
            Assert.Contains(catalogo.Pantallas, pantalla => pantalla is PantallaInstitucionViewModel);

            var login = Assert.IsType<PantallaAdministracionViewModel>(principal.PantallaActiva);
            ResultadoInicioSesionCliente? sesion = null;
            login.SesionIniciada += resultado => sesion = resultado;
            login.NombreUsuario = "cajero.institucion";
            login.Contrasenia = contrasenia;
            await login.IniciarSesionCommand.ExecuteAsync(null);
            Assert.Null(login.MensajeError);
            Assert.NotNull(sesion);
            Assert.Contains("CAJERO", sesion.Roles);
            Assert.DoesNotContain("ADMINISTRADOR_SISTEMA", sesion.Roles);
            Assert.DoesNotContain(ServicioConfigurarInstitucionYOficinas.PermisoConfigurarInstitucion, sesion.Permisos);
            Assert.True(principal.EstaAutenticado);
            Assert.DoesNotContain(principal.Pantallas, pantalla => pantalla is PantallaInstitucionViewModel);

            await using var ambito = servicios.CreateAsyncScope();
            var servicio = ambito.ServiceProvider.GetRequiredService<ServicioConfigurarInstitucionYOficinas>();
            using var contexto = SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionUsuarioId, sesion.Roles);
            var consulta = await servicio.ObtenerConfiguracionInstitucionalParaServicio(ct);
            Assert.False(consulta.Exito);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", consulta.CodigoError);

            var comando = new ConfigurarInstitucionComando(
                Guid.CreateVersion7(),
                new DatosInstitucionSolicitud(
                    "1190001233001", "Caja de Ahorro Productores de Loja", "AHORRO", "SEPS-ROEPS-2026-0148",
                    new DateOnly(2026, 1, 15), "CAT-LOJA-01", "UAFE-LOJA-01", new DateOnly(2026, 2, 1),
                    "ACTIVA", "REGULARIZADA", new DateOnly(2026, 12, 31), false, "072570123",
                    "gerencia@cajaloja.fin.ec", "RECHAZAR_BAJA"),
                new DatosOficinaSolicitud("110150", "OF-LOJA-MATRIZ", "Calle Bernardo Valdivieso", null, true),
                new DatosVinculoComunSolicitud("GREMIO", "Gremio Agrícola", "ACTA-01", new DateOnly(2026, 1, 20)));
            var rechazo = await servicio.ConfigurarInstitucionParaServicio(comando, ct);
            Assert.False(rechazo.Exito);
            Assert.Equal("E-SEG-PERMISO-DENEGADO", rechazo.CodigoError);
            using var cn = fabrica.Abrir();
            Assert.Equal(0L, await cn.ExecuteScalarAsync<long>("SELECT count(*) FROM reg_institucion;"));
        });

    private static async Task VerificarInstitucionEnInterfaz(CanalServicio canal, FabricaConexiones fabrica, Guid usuarioId, ManejadorRespuestaVinculoPerdida manejador)
    {
        await SesionAvalonia.EjecutarAsync(async () =>
        {
            var catalogo = new CatalogoPantallas(canal);
            using var principal = new MainWindowViewModel(catalogo, canal) { EstaAutenticado = true };
            var modelo = Assert.Single(catalogo.Pantallas.OfType<PantallaInstitucionViewModel>());
            Assert.True(modelo.ExigeAprobacionAsiento);
            Assert.True(modelo.ExigeTestigoArqueo);
            modelo.ExigeAprobacionAsiento = false;
            modelo.ExigeTestigoArqueo = false;
            modelo.CambiarUsuario(usuarioId);
            Assert.True(modelo.ExigeAprobacionAsiento);
            Assert.True(modelo.ExigeTestigoArqueo);
            var vista = new PantallaInstitucion { DataContext = modelo };
            var ventana = new Window { Width = 1200, Height = 800, Content = vista };
            ventana.Show();
            Dispatcher.UIThread.RunJobs();
            await modelo.ConsultarCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            Assert.True(modelo.Consultado, modelo.Mensaje);
            Assert.False(modelo.Configurada);
            Assert.Equal("Sin vínculos registrados.", modelo.MensajeHistorial);

            modelo.Ruc = "1190001234001";
            modelo.Denominacion = "Caja de Ahorro Productores de Loja";
            Seleccionar(vista, "TipoEntidadCaja", 1);
            modelo.ResolucionSeps = "SEPS-ROEPS-2026-0148";
            modelo.FechaResolucion = new DateTimeOffset(2026, 1, 15, 0, 0, 0, TimeSpan.Zero);
            modelo.CodigoCatastro = "CAT-LOJA-01";
            modelo.CodigoUafe = "UAFE-LOJA-01";
            modelo.FechaUltimaActualizacionUafe = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
            Seleccionar(vista, "EstadoJuridicoCaja", 0);
            Seleccionar(vista, "EstadoRegularizacionCaja", 2);
            modelo.FechaLimiteRegularizacion = new DateTimeOffset(2026, 12, 31, 0, 0, 0, TimeSpan.Zero);
            modelo.Telefono = "072570123";
            modelo.CorreoElectronico = "gerencia@cajaloja.fin.ec";
            Seleccionar(vista, "ReglaSocioGaranteCaja", 0);
            Assert.True(modelo.ExigeAprobacionAsiento);
            Assert.True(modelo.ExigeTestigoArqueo);
            modelo.ParroquiaId = "110150";
            modelo.CodigoSeps = "OF-LOJA-MATRIZ";
            modelo.Direccion = "Calle Bernardo Valdivieso 08-45 y José Antonio Eguiguren";
            modelo.Referencia = "A dos cuadras del Parque Central";
            modelo.ExhibeAutorizacion = true;
            Seleccionar(vista, "TipoVinculoCaja", 1);
            modelo.EntidadReferencia = "Gremio Agrícola del Cantón Loja";
            modelo.DocumentoLegal = "ACTA-CONSTITUCION-001";
            modelo.VigenteDesde = new DateTimeOffset(2026, 1, 20, 0, 0, 0, TimeSpan.Zero);
            await modelo.ConfigurarCommand.ExecuteAsync(null);
            Assert.False(modelo.Configurada);
            Assert.Equal("El RUC de la institución no es válido o no supera la verificación del dígito comprobador.", modelo.Mensaje);
            using (var cn = fabrica.Abrir())
            {
                Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT count(*) FROM reg_institucion;"));
            }

            modelo.Ruc = "1190001233001";
            await modelo.ConfigurarCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            Assert.True(modelo.Configurada, modelo.Mensaje);
            Assert.Contains("RUC 1190001233001", modelo.ResumenInstitucion, StringComparison.Ordinal);
            Assert.Contains("Gremio", modelo.MensajeHistorial, StringComparison.Ordinal);
            using (var cn = fabrica.Abrir())
            {
                Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT count(*) FROM reg_institucion WHERE ruc = '1190001233001';"));
                Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT count(*) FROM reg_oficina;"));
                Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT count(*) FROM reg_vinculo_comun;"));
            }

            modelo.AbrirOficinaCommand.Execute(null);
            Assert.False(modelo.FormularioFlotanteEsLateral);
            Assert.IsType<FormularioOficinaInstitucional>(modelo.ModeloFormularioFlotante);
            var (parroquias, avisoParroquias) = await ConsultasRapidasCanal.ListarParroquiasAsync(
                canal, canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), TestContext.Current.CancellationToken);
            Assert.Null(avisoParroquias);
            modelo.ParroquiaOficina = Assert.Single(parroquias, opcion => opcion.ParroquiaId == "110151");
            modelo.DireccionOficina = "Av. Emiliano Ortega y Lourdes 15-80";
            modelo.ReferenciaOficina = "Edificio Matriz, planta baja";
            await modelo.ActualizarOficinaCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("Operación confirmada.", modelo.Mensaje);
            Assert.Equal("110151", modelo.ParroquiaId);
            Assert.Equal("Av. Emiliano Ortega y Lourdes 15-80", modelo.Direccion);
            using (var cn = fabrica.Abrir())
            {
                Assert.Equal("Av. Emiliano Ortega y Lourdes 15-80", cn.ExecuteScalar<string>("SELECT direccion FROM reg_oficina;"));
                Assert.Equal("110151", cn.ExecuteScalar<string>("SELECT parroquia_id FROM reg_oficina;"));
            }

            modelo.AbrirCambioVinculoCommand.Execute(null);
            Assert.False(modelo.MostrarCambioVinculo);
            Assert.IsType<FormularioVinculoInstitucional>(modelo.ModeloFormularioFlotante);
            Assert.False(modelo.FormularioFlotanteEsLateral);
            modelo.TipoVinculo = modelo.TiposVinculo[0];
            modelo.EntidadReferencia = "Parroquia El Sagrario";
            modelo.DocumentoLegal = "ACTA-02";
            modelo.FechaCierreAnterior = new DateTimeOffset(2026, 6, 30, 0, 0, 0, TimeSpan.Zero);
            modelo.VigenteDesde = modelo.FechaCierreAnterior;
            await modelo.CambiarVinculoCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            Assert.False(canal.VerificacionPendiente);
            Assert.Equal("Una caja de ahorro requiere vínculo gremial, institucional, laboral, familiar, barrial o cooperativa no AyC (SEPS-2025-0148 Art. 5).", modelo.Mensaje);
            Assert.True(modelo.MostrarFormularioFlotante);
            using (var cn = fabrica.Abrir())
            {
                Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT count(*) FROM reg_vinculo_comun;"));
                Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT count(*) FROM reg_vinculo_comun WHERE tipo = 'GREMIO' AND vigente_hasta IS NULL;"));
            }

            modelo.TipoVinculo = modelo.TiposVinculo[5];
            modelo.EntidadReferencia = "Barrio San Sebastián";
            modelo.DocumentoLegal = "ACTA-ASAMBLEA-002";
            await modelo.CambiarVinculoCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            Assert.True(canal.VerificacionPendiente);
            Assert.False(modelo.PuedeEditar);
            Assert.True(modelo.PuedeVerificar(canal.ComandoPendienteId));
            Assert.Equal(2, manejador.CargasVinculo.Count);
            modelo.CambiarUsuario(Guid.CreateVersion7());
            Assert.False(modelo.PuedeVerificar(canal.ComandoPendienteId));
            modelo.CambiarUsuario(usuarioId);
            Assert.True(modelo.PuedeVerificar(canal.ComandoPendienteId));
            Assert.True(principal.PuedeVerificarCaptura);
            await principal.VerificarCapturaCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            Assert.False(canal.VerificacionPendiente);
            Assert.True(principal.CapturaHabilitada);
            Assert.Equal("Operación confirmada.", principal.MensajeEstado);
            Assert.True(modelo.PuedeEditar);
            Assert.Equal(2, manejador.CargasVinculo.Count);
            Assert.Equal("Operación confirmada.", modelo.Mensaje);
            Assert.Contains("Gremio", modelo.MensajeHistorial, StringComparison.Ordinal);
            Assert.Contains("Barrial", modelo.MensajeHistorial, StringComparison.Ordinal);
            Assert.False(modelo.MostrarFormularioFlotante);
            Assert.Equal(8, modelo.PaginadorHistorial.TamanoPagina);
            Assert.Equal(modelo.Historial.Count, modelo.PaginadorHistorial.TotalRegistros);
            using (var cn = fabrica.Abrir())
            {
                Assert.Equal(2L, cn.ExecuteScalar<long>("SELECT count(*) FROM reg_vinculo_comun;"));
                Assert.Equal("2026-06-30", cn.ExecuteScalar<string>("SELECT vigente_hasta FROM reg_vinculo_comun WHERE tipo = 'GREMIO';"));
                Assert.Equal(1L, cn.ExecuteScalar<long>("SELECT count(*) FROM reg_vinculo_comun WHERE tipo = 'BARRIAL' AND vigente_hasta IS NULL;"));
                Assert.Equal(0L, cn.ExecuteScalar<long>("SELECT count(*) FROM v_aud_cadena_rota;"));
            }
            ventana.Close();
        });
    }

    private static void Seleccionar(PantallaInstitucion vista, string nombre, int indice)
    {
        var control = Assert.IsType<ComboBox>(vista.FindControl<ComboBox>(nombre));
        control.SelectedIndex = indice;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(indice, control.SelectedIndex);
    }
    private sealed class ManejadorRespuestaVinculoPerdida : DelegatingHandler
    {
        public ManejadorRespuestaVinculoPerdida(X509Certificate2 ca, X509Certificate2 servidor)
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

        public List<byte[]> CargasVinculo { get; } = [];

        private bool _fallarConsultaEstado;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage solicitud, CancellationToken cancellationToken)
        {
            var ruta = solicitud.RequestUri!.AbsolutePath;
            if (_fallarConsultaEstado && ruta.EndsWith("/ConsultarEstadoComando", StringComparison.Ordinal))
            {
                _fallarConsultaEstado = false;
                return RespuestaNoDisponible();
            }

            if (!ruta.EndsWith("/CambiarVinculoComun", StringComparison.Ordinal))
            {
                return await base.SendAsync(solicitud, cancellationToken);
            }

            CargasVinculo.Add(await solicitud.Content!.ReadAsByteArrayAsync(cancellationToken));
            var respuesta = await base.SendAsync(solicitud, cancellationToken);
            if (CargasVinculo.Count != 2)
            {
                return respuesta;
            }

            // Leer toda la respuesta confirma que el servidor procesó la solicitud antes de perderla.
            await respuesta.Content.ReadAsByteArrayAsync(cancellationToken);
            respuesta.Dispose();
            _fallarConsultaEstado = true;
            return RespuestaNoDisponible();
        }

        private static HttpResponseMessage RespuestaNoDisponible()
        {
            var perdida = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Version = HttpVersion.Version20,
                Content = new ByteArrayContent([]),
            };
            perdida.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/grpc");
            perdida.Headers.TryAddWithoutValidation("grpc-status", "14");
            return perdida;
        }
    }

    private (string RutaBase, Guid UsuarioId) CrearBaseCifradaConUsuario(
        string nombreArchivo,
        string claveCifrado,
        string nombreUsuario,
        string hashClave,
        string cedula,
        string? rolId = null,
        IReadOnlyList<string>? permisosRol = null)
    {
        var destino = Path.Combine(CarpetaTemporal, nombreArchivo);
        FabricaConexiones.CrearBaseCifradaParaPruebas(destino, claveCifrado);

        var fabrica = new FabricaConexiones(
            new OpcionesConexion { RutaBase = destino, ClaveBase = claveCifrado, Proteccion = ProteccionClave.Ninguna },
            () => SesionActual.SesionTecnicaSistemaId);
        Assert.Equal(EstadoArranque.Operativo, fabrica.VerificarArranque().Estado);

        using var cn = fabrica.Abrir();
        var usuarioId = SembrarUsuarioEnConexion(cn, nombreUsuario, hashClave, cedula, "N", "ACTIVO", rolId, permisosRol);
        return (destino, usuarioId);
    }

    private static Guid SembrarUsuarioEnConexion(
        SqliteConnection cn,
        string nombreUsuario,
        string hashClave,
        string cedula,
        string tipoPersona,
        string estado,
        string? rolId,
        IReadOnlyList<string>? permisosRol)
    {
        var personaId = Guid.CreateVersion7();
        var usuarioId = Guid.CreateVersion7();
        var tipoId = tipoPersona == "J" ? "R" : "C";

        using var tx = cn.BeginTransaction(deferred: false);

        cn.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos, razon_social,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, @tipoPersona, @tipoId, @cedula, 'Usuario', @apellidos, @razonSocial,
                '1990-01-15', 'M', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 100000, 0, '2026-11-26T08:00:00.000Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, @nombreUsuario, @hashClave, 0, @estado, '2026-01-01'
            );
            """,
            new
            {
                personaId = personaId.ToString("D"),
                tipoPersona,
                tipoId,
                cedula,
                apellidos = tipoPersona == "N" ? "Prueba" : null,
                razonSocial = tipoPersona == "J" ? "Entidad Prueba" : null,
                usuarioId = usuarioId.ToString("D"),
                nombreUsuario,
                hashClave,
                estado,
            },
            tx);

        if (rolId is not null)
        {
            cn.Execute(
                """
                INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por)
                VALUES (@usuarioId, @rolId, '2026-01-01', NULL, @asignadoPor);
                """,
                new
                {
                    usuarioId = usuarioId.ToString("D"),
                    rolId,
                    asignadoPor = SesionActual.UsuarioSistemaId.ToString("D"),
                },
                tx);

            if (permisosRol is not null)
            {
                foreach (var permiso in permisosRol)
                {
                    cn.Execute(
                        """
                        INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite)
                        VALUES (@rolId, @permiso, 0);
                        """,
                        new { rolId, permiso },
                        tx);
                }
            }
        }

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

    [Fact]
    public Task ConsultarYCambiarVinculo_PueblaFichaRealYCierraModalAlConfirmar() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteFichaYVinculo();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-institucion");
            using var modelo = new PantallaInstitucionViewModel(canal);
            modelo.CambiarUsuario(Guid.CreateVersion7());

            await modelo.ConsultarCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            Assert.True(modelo.Consultado);
            Assert.True(modelo.Configurada);
            Assert.Equal("Caja de ahorro", modelo.TipoEntidad?.Texto);
            Assert.Equal("Activa", modelo.EstadoJuridico?.Texto);
            Assert.Equal("Regularizada", modelo.EstadoRegularizacion?.Texto);
            Assert.Equal("Av. Universitaria 10-20", modelo.TextoOficinaFicha);
            Assert.Equal("OFI-001", modelo.TextoCodigoSepsOficinaFicha);
            Assert.Equal("Gremio", modelo.TextoVinculoVigenteFicha);

            modelo.AbrirCambioVinculoCommand.Execute(null);
            Assert.True(modelo.MostrarFormularioFlotante);
            Assert.False(modelo.FormularioFlotanteEsLateral);
            modelo.TipoVinculo = modelo.TiposVinculo.First(v => v.Valor == TipoVinculoComunContrato.TipoVinculoComunBarrial);
            modelo.EntidadReferencia = "Barrio San Sebastián";
            modelo.DocumentoLegal = "ACTA-2026-09";
            modelo.FechaCierreAnterior = new DateTimeOffset(2026, 12, 31, 0, 0, 0, TimeSpan.Zero);
            modelo.VigenteDesde = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);

            await modelo.CambiarVinculoCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            Assert.False(modelo.MostrarFormularioFlotante);
            Assert.Equal("Barrial", modelo.TextoVinculoVigenteFicha);
        });

    private sealed class TransporteFichaYVinculo : HttpMessageHandler
    {
        private readonly string _institucionId = Guid.CreateVersion7().ToString("D");
        private readonly string _oficinaId = Guid.CreateVersion7().ToString("D");
        private TipoVinculoComunContrato _vinculoActual = TipoVinculoComunContrato.TipoVinculoComunGremio;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var ruta = request.RequestUri!.AbsolutePath;
            if (ruta.EndsWith("/CambiarVinculoComun", StringComparison.Ordinal))
            {
                _vinculoActual = TipoVinculoComunContrato.TipoVinculoComunBarrial;
                return Task.FromResult(ContratosGrpcPrueba.Enmarcar(new CambiarVinculoComunRespuesta
                {
                    Exito = true,
                }));
            }

            if (ruta.EndsWith("/ObtenerConfiguracionInstitucional", StringComparison.Ordinal))
            {
                return Task.FromResult(ContratosGrpcPrueba.Enmarcar(new ObtenerConfiguracionInstitucionalRespuesta
                {
                    Exito = true,
                    Configurada = true,
                    Institucion = new InstitucionDatosContrato
                    {
                        InstitucionId = _institucionId,
                        Ruc = "1190000001001",
                        Denominacion = "Caja Loja Solidaria",
                        TipoEntidad = TipoEntidadInstitucionContrato.TipoEntidadInstitucionAhorro,
                        ResolucionSeps = "SEPS-RES-2026-01",
                        EstadoJuridico = EstadoJuridicoInstitucionContrato.EstadoJuridicoInstitucionActiva,
                        EstadoRegularizacion = EstadoRegularizacionInstitucionContrato.EstadoRegularizacionRegularizada,
                        ReglaSocioGarante = ReglaSocioGaranteContrato.ReglaSocioGaranteRechazarBaja,
                        FechaResolucion = "2026-01-15",
                        FechaLimiteRegularizacion = "2027-01-15",
                    },
                    Oficina = new OficinaDatosContrato
                    {
                        OficinaId = _oficinaId,
                        InstitucionId = _institucionId,
                        ParroquiaId = "110150",
                        CodigoSeps = "OFI-001",
                        Direccion = "Av. Universitaria 10-20",
                    },
                    VinculoVigente = new VinculoComunDatosContrato
                    {
                        Tipo = _vinculoActual,
                        EntidadReferencia = "Gremio Docente",
                        DocumentoLegal = "ACTA-2026-01",
                        VigenteDesde = "2026-01-15",
                    },
                }));
            }

            throw new InvalidOperationException($"Ruta inesperada en prueba: {ruta}");
        }
    }

}
