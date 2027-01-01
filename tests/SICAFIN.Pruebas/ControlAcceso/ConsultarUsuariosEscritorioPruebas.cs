using System.Net.Http;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using Google.Protobuf;
using Grpc.Core;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.ControlAcceso;

[Trait("Categoria", "Escritorio")]
public sealed class ConsultarUsuariosEscritorioPruebas
{
    [Fact]
    public Task Buscar_ConsultaServidorYPaginaOchoUsuariosSinCapturasDeEscritura() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteUsuarios();
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var pantalla = new PantallaUsuariosViewModel(canal);
            pantalla.CambiarUsuario(Guid.CreateVersion7());
            pantalla.TextoBusqueda = "  Ana  ";

            var buscar = Assert.IsAssignableFrom<IAsyncRelayCommand>(pantalla.AplicarFiltroCommand);
            await buscar.ExecuteAsync(null);

            Assert.Equal("Ana", ContratosGrpcPrueba.Campo<string>(Assert.Single(transporte.Solicitudes), "filtro_texto"));
            Assert.Equal(8, pantalla.PaginadorUsuarios.Elementos.Count);
            Assert.Equal(2, pantalla.PaginadorUsuarios.TotalPaginas);
            var fila = pantalla.PaginadorUsuarios.Elementos[0];
            Assert.Equal("Ana 0", fila.Nombres);
            Assert.Equal("Contador", fila.Rol);
            Assert.Equal("Bloqueado", fila.Estado);
            Assert.Null(fila.UltimoAcceso);
            pantalla.UsuarioSeleccionado = fila;
            Assert.Equal(fila.UsuarioId, pantalla.UsuarioAccesoId);
            pantalla.PaginadorUsuarios.PaginaActual = 2;
            Assert.Single(pantalla.PaginadorUsuarios.Elementos);

            pantalla.CambiarUsuario(Guid.CreateVersion7());
            Assert.Empty(pantalla.PaginadorUsuarios.Elementos);
            Assert.Null(pantalla.UsuarioSeleccionado);
        });

    [Fact]
    public Task Buscar_DescartaLaRespuestaSiCambiaLaSesion() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteUsuarios { EsperarRespuesta = true };
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var pantalla = new PantallaUsuariosViewModel(canal);
            pantalla.CambiarUsuario(Guid.CreateVersion7());

            var buscar = Assert.IsAssignableFrom<IAsyncRelayCommand>(pantalla.AplicarFiltroCommand);
            var consulta = buscar.ExecuteAsync(null);
            await transporte.SolicitudRecibida.Task.WaitAsync(TimeSpan.FromSeconds(5));
            pantalla.CambiarUsuario(Guid.CreateVersion7());
            transporte.LiberarRespuesta.SetResult();
            await consulta;

            Assert.Empty(pantalla.PaginadorUsuarios.Elementos);
            Assert.Null(pantalla.UsuarioSeleccionado);
            Assert.False(pantalla.Ocupado);
        });

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public Task CrearUsuario_ReconsultaElFiltroSinPerderConfirmacionNiFilas(bool coincidePorPersona, bool fallaRefresco) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransporteUsuarios
            {
                AdmiteAlta = true,
                CoincidePorPersona = coincidePorPersona,
                FallaSegundaConsulta = fallaRefresco,
            };
            using var canal = new CanalServicio(transporte);
            canal.EstablecerSesion("sesion-de-prueba");
            using var pantalla = new PantallaUsuariosViewModel(canal);
            pantalla.CambiarUsuario(Guid.CreateVersion7());
            pantalla.TextoBusqueda = "ana";
            await pantalla.AplicarFiltroCommand.ExecuteAsync(null);
            var primeraFila = pantalla.PaginadorUsuarios.Elementos[0];

            pantalla.PersonaId = Guid.CreateVersion7().ToString("D");
            pantalla.NombreUsuario = "beatriz";
            pantalla.ContraseniaInicial = "clave-de-prueba";
            pantalla.FechaAlta = "2026-12-07";
            pantalla.RolesInicialesTexto = $"{Guid.CreateVersion7():D};2026-12-07;";
            await pantalla.CrearUsuarioCommand.ExecuteAsync(null);

            Assert.Equal(2, transporte.Solicitudes.Count);
            Assert.All(transporte.Solicitudes, solicitud =>
                Assert.Equal("ana", ContratosGrpcPrueba.Campo<string>(solicitud, "filtro_texto")));
            Assert.Equal(transporte.IdCuentaCreada, pantalla.UsuarioId);
            Assert.Contains("Usuario creado", pantalla.Mensaje);
            Assert.Equal(coincidePorPersona, pantalla.PaginadorUsuarios.Elementos.Any(fila => fila.Codigo == "beatriz"));
            if (fallaRefresco)
            {
                Assert.Equal(primeraFila, pantalla.PaginadorUsuarios.Elementos[0]);
                Assert.Contains("Se conservan los resultados anteriores", pantalla.Mensaje);
            }
        });

    [Fact]
    public async Task BuscadorPersonaNuevoUsuario_SeleccionaResuelveTextoLibreYSeLimpiaAlEditar()
    {
        using var transporte = new TransportePersonaUsuario();
        var sesion = new ConstructorSesionEscritorio().ConServidor(transporte);
        using var canal = sesion.ConstruirCanal();
        using var pantalla = sesion.PrepararPantalla(new PantallaUsuariosViewModel(canal));
        var socioId = Guid.CreateVersion7().ToString("D");
        var opcion = new OpcionBusquedaSocio(
            transporte.PersonaIdSocio, socioId, "S-001", "C", "0102030418", "Ana Pérez", "ACTIVO");

        await pantalla.BuscadorPersonaNuevoUsuario.SeleccionarAsync(opcion);

        Assert.Equal(transporte.PersonaIdSocio, pantalla.PersonaId);
        Assert.Equal("0102030418 · Ana Pérez", pantalla.ResumenPersonaSeleccionada);
        Assert.Equal("0102030418", pantalla.IdentificacionPersonaBusqueda);
        Assert.Equal("0102030418", pantalla.BuscadorPersonaNuevoUsuario.Texto);

        pantalla.BuscadorPersonaNuevoUsuario.Texto = "010203041";
        Assert.Empty(pantalla.PersonaId);
        Assert.Empty(pantalla.ResumenPersonaSeleccionada);
        Assert.Equal("010203041", pantalla.IdentificacionPersonaBusqueda);

        await pantalla.BuscadorPersonaNuevoUsuario.BuscarTextoAsync(TransportePersonaUsuario.IdentificacionNoSocio);

        Assert.Equal(1, transporte.ConsultasPersona);
        Assert.Equal(transporte.PersonaIdNoSocio, pantalla.PersonaId);
        Assert.Equal("1710034065 · Luis Mora", pantalla.ResumenPersonaSeleccionada);
        Assert.Equal("1710034065", pantalla.IdentificacionPersonaBusqueda);
        Assert.Equal("1710034065", pantalla.BuscadorPersonaNuevoUsuario.Texto);

        pantalla.BuscadorPersonaNuevoUsuario.Texto = "otra";
        Assert.Empty(pantalla.PersonaId);
        Assert.Empty(pantalla.ResumenPersonaSeleccionada);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task BuscadorPersonaNuevoUsuario_DescartaRespuestaDeTextoOSesionAnterior(bool cambiaSesion) =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransportePersonaUsuario { EsperarRespuesta = true };
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte);
            using var canal = sesion.ConstruirCanal();
            using var pantalla = sesion.PrepararPantalla(new PantallaUsuariosViewModel(canal));
            var buscador = pantalla.BuscadorPersonaNuevoUsuario;
            buscador.Texto = TransportePersonaUsuario.IdentificacionNoSocio;
            var consulta = buscador.BuscarTextoAsync(buscador.Texto);
            await transporte.SolicitudRecibida.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

            try
            {
                if (cambiaSesion)
                {
                    pantalla.CambiarUsuario(Guid.CreateVersion7());
                    buscador.Texto = TransportePersonaUsuario.IdentificacionNoSocio;
                }
                else
                {
                    buscador.Texto = "0102030418";
                }
            }
            finally
            {
                transporte.LiberarRespuesta.TrySetResult();
            }
            await consulta;

            Assert.Equal(1, transporte.ConsultasPersona);
            Assert.Equal(cambiaSesion ? TransportePersonaUsuario.IdentificacionNoSocio : "0102030418", buscador.Texto);
            Assert.Empty(pantalla.PersonaId);
            Assert.Empty(pantalla.ResumenPersonaSeleccionada);
            Assert.Null(pantalla.Mensaje);
        });

    [Fact]
    public Task BuscadorPersonaNuevoUsuario_AplicaResultadoEnElHiloDeInterfaz() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransportePersonaUsuario { EsperarRespuesta = true };
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte);
            using var canal = sesion.ConstruirCanal();
            using var pantalla = sesion.PrepararPantalla(new PantallaUsuariosViewModel(canal));
            var cambioEnInterfaz = false;
            pantalla.PropertyChanged += (_, cambio) =>
            {
                if (cambio.PropertyName == nameof(pantalla.PersonaId))
                {
                    cambioEnInterfaz = Dispatcher.UIThread.CheckAccess();
                }
            };
            var consulta = pantalla.BuscadorPersonaNuevoUsuario.BuscarTextoAsync(TransportePersonaUsuario.IdentificacionNoSocio);
            await transporte.SolicitudRecibida.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

            try
            {
                Assert.True(transporte.SolicitudRecibida.Task.IsCompleted);
            }
            finally
            {
                transporte.LiberarRespuesta.TrySetResult();
            }
            await consulta;

            Assert.Equal(transporte.PersonaIdNoSocio, pantalla.PersonaId);
            Assert.True(cambioEnInterfaz);
        });

    [Fact]
    public Task BuscadorPersonaNuevoUsuario_SeleccionCancelaBusquedaManualDelMismoTexto() =>
        SesionAvalonia.EjecutarAsync(async () =>
        {
            using var transporte = new TransportePersonaUsuario { EsperarRespuesta = true };
            var sesion = new ConstructorSesionEscritorio().ConServidor(transporte);
            using var canal = sesion.ConstruirCanal();
            using var pantalla = sesion.PrepararPantalla(new PantallaUsuariosViewModel(canal));
            var buscador = pantalla.BuscadorPersonaNuevoUsuario;
            buscador.Texto = TransportePersonaUsuario.IdentificacionNoSocio;
            var consulta = buscador.BuscarTextoAsync(buscador.Texto);
            await transporte.SolicitudRecibida.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            var opcion = new OpcionBusquedaSocio(
                transporte.PersonaIdSocio, string.Empty, string.Empty, "C", buscador.Texto, "Ana Pérez", string.Empty);

            bool cancelada;
            try
            {
                await buscador.SeleccionarAsync(opcion);
                cancelada = pantalla.BuscarPersonaParaUsuarioCommand.IsCancellationRequested;
            }
            finally
            {
                transporte.LiberarRespuesta.TrySetResult();
            }
            await consulta;

            Assert.True(cancelada);
            Assert.Equal(transporte.PersonaIdSocio, pantalla.PersonaId);
            Assert.Equal($"{opcion.Identificacion} · Ana Pérez", pantalla.ResumenPersonaSeleccionada);
            Assert.Null(pantalla.Mensaje);
        });

    private sealed class TransportePersonaUsuario : HttpMessageHandler
    {
        public const string IdentificacionNoSocio = "1710034065";
        public string PersonaIdSocio { get; } = Guid.CreateVersion7().ToString("D");
        public string PersonaIdNoSocio { get; } = Guid.CreateVersion7().ToString("D");
        public int ConsultasPersona { get; private set; }
        public bool EsperarRespuesta { get; init; }
        public TaskCompletionSource SolicitudRecibida { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource LiberarRespuesta { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var ruta = request.RequestUri!.AbsolutePath;
            if (!ruta.EndsWith("/BuscarPersona", StringComparison.Ordinal))
            {
                return ContratosGrpcPrueba.Enmarcar(new BuscarPersonaRespuesta());
            }

            ConsultasPersona++;
            var cuerpo = await request.Content!.ReadAsByteArrayAsync(ct);
            var solicitud = BuscarPersonaSolicitud.Parser.ParseFrom(cuerpo[5..]);
            SolicitudRecibida.TrySetResult();
            if (EsperarRespuesta)
            {
                await LiberarRespuesta.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
            }

            var esNoSocio = solicitud.Identificacion == IdentificacionNoSocio;
            return ContratosGrpcPrueba.Enmarcar(new BuscarPersonaRespuesta
            {
                Exito = true,
                Encontrada = true,
                Persona = new PersonaResumen
                {
                    PersonaId = esNoSocio ? PersonaIdNoSocio : PersonaIdSocio,
                    Identificacion = solicitud.Identificacion,
                    Nombres = esNoSocio ? "Luis" : "Ana",
                    Apellidos = esNoSocio ? "Mora" : "Pérez",
                    SocioId = esNoSocio ? string.Empty : Guid.CreateVersion7().ToString("D"),
                },
            });
        }
    }

    private sealed class TransporteUsuarios : HttpMessageHandler
    {
        public List<IMessage> Solicitudes { get; } = [];
        public bool EsperarRespuesta { get; init; }
        public bool AdmiteAlta { get; init; }
        public bool CoincidePorPersona { get; init; }
        public bool FallaSegundaConsulta { get; init; }
        public string IdCuentaCreada { get; } = Guid.CreateVersion7().ToString("D");
        public TaskCompletionSource SolicitudRecibida { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource LiberarRespuesta { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var ruta = request.RequestUri!.AbsolutePath;
            if (ruta.EndsWith("/CrearUsuario", StringComparison.Ordinal))
            {
                Assert.True(AdmiteAlta);
                return ContratosGrpcPrueba.Enmarcar(ContratosGrpcPrueba.Crear(
                    "ControlAcceso.CrearUsuarioRespuesta",
                    ("exito", true),
                    ("usuario_id", IdCuentaCreada),
                    ("nombre_usuario", "beatriz"),
                    ("estado", "ACTIVO")));
            }

            Assert.EndsWith("/ConsultarUsuarios", ruta, StringComparison.Ordinal);
            Assert.Equal("sesion-de-prueba", Assert.Single(request.Headers.GetValues("sicafin-sesion")));
            var cuerpo = await request.Content!.ReadAsByteArrayAsync(ct);
            Solicitudes.Add(ContratosGrpcPrueba.LeerSolicitud("ControlAcceso.ConsultarUsuariosSolicitud", cuerpo));
            if (FallaSegundaConsulta && Solicitudes.Count == 2)
            {
                throw new RpcException(new Status(StatusCode.Unavailable, "Sin conexión"));
            }

            SolicitudRecibida.TrySetResult();
            if (EsperarRespuesta)
            {
                await LiberarRespuesta.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
            }

            var respuesta = ContratosGrpcPrueba.Crear("ControlAcceso.ConsultarUsuariosRespuesta", ("exito", true));
            for (var i = 0; i < 9; i++)
            {
                var usuario = ContratosGrpcPrueba.Crear(
                    "ControlAcceso.UsuarioResumenContrato",
                    ("usuario_id", Guid.CreateVersion7().ToString("D")),
                    ("nombre_usuario", $"ana{i}"),
                    ("nombre_persona", $"Ana {i}"),
                    ("estado", "BLOQUEADO"));
                ContratosGrpcPrueba.Agregar(
                    usuario,
                    "roles",
                    ContratosGrpcPrueba.Crear("ControlAcceso.AsignacionRolUsuarioResumenContrato", ("nombre_rol", "Contador")));
                ContratosGrpcPrueba.Agregar(respuesta, "usuarios", usuario);
            }

            if (CoincidePorPersona && Solicitudes.Count == 2)
            {
                ContratosGrpcPrueba.Insertar(
                    respuesta,
                    "usuarios",
                    0,
                    ContratosGrpcPrueba.Crear(
                        "ControlAcceso.UsuarioResumenContrato",
                        ("usuario_id", IdCuentaCreada),
                        ("nombre_usuario", "beatriz"),
                        ("nombre_persona", "Ana Beatriz"),
                        ("estado", "ACTIVO")));
            }

            return ContratosGrpcPrueba.Enmarcar(respuesta);
        }
    }
}
