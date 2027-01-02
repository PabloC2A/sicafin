using Dapper;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Infraestructura.Datos;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Errores;
using SICAFIN.Infraestructura.Datos.Repositorios.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Repositorios.PrevencionLavado;
using SICAFIN.Pruebas.Comun;
using SICAFIN.Pruebas.Regulacion;
using SICAFIN.Servicio.Host;
using SICAFIN.Servicio.Modulos.PrevencionLavado;
using SICAFIN.Servicio.Sesion;

namespace SICAFIN.Pruebas.PrevencionLavado;

/// <summary>Mantener listas, factores y señales de alerta.</summary>
[Trait("Categoria", "Integracion")]
[Trait("Historia", "SCRUM-89")]
public sealed class ServicioMantenerListasFactoresYSenalesDeAlertaPruebas : BaseDePrueba
{
    private static readonly Guid IdRolOficial = Guid.Parse("3907235b-8e5f-5c1a-9303-cf24aa7c4dbd");
    private static readonly Guid IdRolCajero = Guid.Parse("3a261ac5-b646-55ae-b064-d7fed20997c5");
    private static readonly DateTimeOffset AhoraUtc = new(2026, 11, 26, 16, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly FechaVersion = new(2026, 11, 25);

    public ServicioMantenerListasFactoresYSenalesDeAlertaPruebas()
    {
        SesionDePrueba = SesionActual.SesionTecnicaSistemaId;
    }

    [Fact]
    [Trait("Criterio", "SCRUM-89/CA-1")]
    [Trait("Criterio", "SCRUM-89/CA-3")]
    public async Task Mantener_ListaDeControl_PersisteLaFilaYEncadenaLaBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var oficial = SembrarUsuario(conexion, IdRolOficial, concederPermiso: true);
        var servicio = CrearServicio();
        using var contexto = EstablecerSesion(oficial);

        var resultado = await servicio.Mantener(
            Comando(new ListaControlEntrada("Lista consolidada ONU", FechaVersion)), ct);

        var id = ExigirExito(resultado).ElementoId;
        var fila = conexion.QuerySingle<(string Fuente, string FechaVersion)>(
            "SELECT fuente, fecha_version FROM pla_lista_control WHERE lista_id = @id;",
            new { id = id.ToString("D") });
        Assert.Equal(("Lista consolidada ONU", "2026-11-25"), fila);
        Assert.Equal(new Conteos(5, 4, 3), Contar(conexion));
        AssertBitacora(conexion, "pla_lista_control", id, oficial.SesionId);
    }

    [Theory]
    [InlineData("CONTRAPARTE", 1L, 0)]
    [InlineData("PRODUCTO", 250_000L, 1)]
    [InlineData("CANAL", 1_000_000L, 2)]
    [InlineData("GEOGRAFIA", 500_000L, 3)]
    [Trait("Criterio", "SCRUM-89/CA-1")]
    [Trait("Criterio", "SCRUM-89/CA-3")]
    public async Task Mantener_FactorDeRiesgo_PersisteTodasLasColumnasYEncadenaLaBitacora(
        string dimension,
        long pesoMillonesimas,
        int metodologiaVersion)
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var oficial = SembrarUsuario(conexion, IdRolOficial, concederPermiso: true);
        var servicio = CrearServicio();
        using var contexto = EstablecerSesion(oficial);

        var resultado = await servicio.Mantener(
            Comando(new FactorRiesgoEntrada(dimension, "Factor de la matriz de riesgo", pesoMillonesimas, metodologiaVersion)), ct);

        var id = ExigirExito(resultado).ElementoId;
        var fila = conexion.QuerySingle<(string Dimension, string Descripcion, long Peso, long MetodologiaVersion)>(
            "SELECT dimension, descripcion, peso, metodologia_version FROM pla_factor_riesgo WHERE factor_id = @id;",
            new { id = id.ToString("D") });
        Assert.Equal((dimension, "Factor de la matriz de riesgo", pesoMillonesimas, (long)metodologiaVersion), fila);
        Assert.Equal(new Conteos(4, 5, 3), Contar(conexion));
        AssertBitacora(conexion, "pla_factor_riesgo", id, oficial.SesionId);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-89/CA-1")]
    [Trait("Criterio", "SCRUM-89/CA-3")]
    public async Task Mantener_SenalDeAlerta_PersisteTodasLasColumnasYEncadenaLaBitacora()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var oficial = SembrarUsuario(conexion, IdRolOficial, concederPermiso: true);
        var servicio = CrearServicio();
        using var contexto = EstablecerSesion(oficial);

        var resultado = await servicio.Mantener(
            Comando(new SenalAlertaEntrada("PERFIL_INUSUAL", "Operación fuera del perfil declarado", "Perfil transaccional")), ct);

        var id = ExigirExito(resultado).ElementoId;
        var fila = conexion.QuerySingle<(string Codigo, string Descripcion, string Tipologia)>(
            "SELECT codigo, descripcion, tipologia FROM pla_senal_alerta WHERE senal_id = @id;",
            new { id = id.ToString("D") });
        Assert.Equal(("PERFIL_INUSUAL", "Operación fuera del perfil declarado", "Perfil transaccional"), fila);
        Assert.Equal(new Conteos(4, 4, 4), Contar(conexion));
        AssertBitacora(conexion, "pla_senal_alerta", id, oficial.SesionId);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-89/CA-1")]
    public async Task Mantener_ListasYFactoresIgualesConComandosDistintos_NoExigeUnicidad()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var oficial = SembrarUsuario(conexion, IdRolOficial, concederPermiso: true);
        var servicio = CrearServicio();
        using var contexto = EstablecerSesion(oficial);
        var lista = new ListaControlEntrada("Lista consolidada ONU", FechaVersion);
        var factor = new FactorRiesgoEntrada("CANAL", "Canal no presencial", 200_000, 1);

        foreach (var elemento in new ElementoDeLavado[] { lista, lista, factor, factor })
        {
            ExigirExito(await servicio.Mantener(Comando(elemento), ct));
        }

        Assert.Equal(new Conteos(6, 6, 3), Contar(conexion));
        AssertCadenaIntegra(conexion);
    }

    [Theory]
    [InlineData("LISTA")]
    [InlineData("FACTOR")]
    [InlineData("SENAL")]
    [Trait("Criterio", "SCRUM-89/CA-2")]
    [Trait("Criterio", "SCRUM-89/CA-3")]
    public async Task Mantener_ComandoRepetido_DevuelveElResultadoOriginalSinDuplicar(string tipo)
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var oficial = SembrarUsuario(conexion, IdRolOficial, concederPermiso: true);
        using var contexto = EstablecerSesion(oficial);
        var comando = Comando(ElementoValido(tipo));

        var original = ExigirExito(await CrearServicio().Mantener(comando, ct));
        var trasOriginal = Contar(conexion);
        var eventosTrasOriginal = ContarEventosPla(conexion);

        var reintento = ExigirExito(await CrearServicio().Mantener(comando, ct));

        Assert.Equal(original, reintento);
        Assert.Equal(trasOriginal, Contar(conexion));
        Assert.Equal(1L, eventosTrasOriginal);
        Assert.Equal(eventosTrasOriginal, ContarEventosPla(conexion));
        Assert.Equal(1L, ContarComandos(conexion, comando.ComandoId));
        AssertCadenaIntegra(conexion);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-89/CA-2")]
    [Trait("Criterio", "SCRUM-89/CA-3")]
    public async Task Mantener_MismoIdentificadorConDatosDistintos_RechazaSinEscribir()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var oficial = SembrarUsuario(conexion, IdRolOficial, concederPermiso: true);
        var servicio = CrearServicio();
        using var contexto = EstablecerSesion(oficial);

        var lista = new ListaControlEntrada("Lista consolidada ONU", FechaVersion);
        var factor = new FactorRiesgoEntrada("CANAL", "Canal no presencial", 200_000, 1);
        var senal = new SenalAlertaEntrada("PERFIL_INUSUAL", "Operación fuera del perfil", "Perfil transaccional");
        var comandoLista = Comando(lista);
        var comandoFactor = Comando(factor);
        var comandoSenal = Comando(senal);
        ExigirExito(await servicio.Mantener(comandoLista, ct));
        ExigirExito(await servicio.Mantener(comandoFactor, ct));
        ExigirExito(await servicio.Mantener(comandoSenal, ct));

        MantenerElementoDeLavadoComando[] alterados =
        [
            comandoLista with { Elemento = lista with { Fuente = "Otra fuente" } },
            comandoLista with { Elemento = lista with { FechaVersion = FechaVersion.AddDays(1) } },
            comandoFactor with { Elemento = factor with { Dimension = "PRODUCTO" } },
            comandoFactor with { Elemento = factor with { Descripcion = "Otra descripción" } },
            comandoFactor with { Elemento = factor with { PesoMillonesimas = 200_001 } },
            comandoFactor with { Elemento = factor with { MetodologiaVersion = 2 } },
            comandoSenal with { Elemento = senal with { Codigo = "OTRO_CODIGO" } },
            comandoSenal with { Elemento = senal with { Descripcion = "Otra descripción" } },
            comandoSenal with { Elemento = senal with { Tipologia = "Otra tipología" } },
            // Mismo identificador usado para otro tipo de elemento.
            comandoLista with { Elemento = factor },
        ];

        foreach (var alterado in alterados)
        {
            ExigirError("E-COM-IDEMPOTENCIA-CONFLICTO", await servicio.Mantener(alterado, ct));
        }

        Assert.Equal(new Conteos(5, 5, 4), Contar(conexion));
        AssertCadenaIntegra(conexion);
    }

    [Theory]
    [InlineData("FRACCIONAMIENTO")]
    [InlineData("  FRACCIONAMIENTO  ")]
    [Trait("Criterio", "SCRUM-89/CA-1")]
    [Trait("Criterio", "SCRUM-89/CA-3")]
    public async Task Mantener_CodigoDeSenalSembrado_RechazaPorDuplicada(string codigo)
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var oficial = SembrarUsuario(conexion, IdRolOficial, concederPermiso: true);
        var servicio = CrearServicio();
        using var contexto = EstablecerSesion(oficial);
        var comando = Comando(new SenalAlertaEntrada(codigo, "Otra descripción", "Otra tipología"));

        ExigirError("E-PLA-SENAL-DUPLICADA", await servicio.Mantener(comando, ct));

        Assert.Equal(new Conteos(4, 4, 3), Contar(conexion));
        Assert.Equal(0L, ContarComandos(conexion, comando.ComandoId));
        AssertCadenaIntegra(conexion);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-89/CA-1")]
    public async Task Mantener_CodigoDeSenalRegistradoPorOtroComando_RechazaPorDuplicada()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var oficial = SembrarUsuario(conexion, IdRolOficial, concederPermiso: true);
        var servicio = CrearServicio();
        using var contexto = EstablecerSesion(oficial);
        var senal = new SenalAlertaEntrada("PERFIL_INUSUAL", "Operación fuera del perfil", "Perfil transaccional");
        ExigirExito(await servicio.Mantener(Comando(senal), ct));

        ExigirError("E-PLA-SENAL-DUPLICADA", await servicio.Mantener(Comando(senal), ct));

        Assert.Equal(new Conteos(4, 4, 4), Contar(conexion));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-89/CA-1")]
    [Trait("Criterio", "SCRUM-89/CA-3")]
    public async Task Mantener_RechazoDeDominio_NoDejaFilasNiConsumeElIdentificador()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var oficial = SembrarUsuario(conexion, IdRolOficial, concederPermiso: true);
        var servicio = CrearServicio();
        using var contexto = EstablecerSesion(oficial);

        var lista = new ListaControlEntrada("Lista consolidada ONU", FechaVersion);
        var factor = new FactorRiesgoEntrada("CANAL", "Canal no presencial", 200_000, 1);
        var senal = new SenalAlertaEntrada("PERFIL_INUSUAL", "Operación fuera del perfil", "Perfil transaccional");
        (string Codigo, ElementoDeLavado Elemento)[] invalidos =
        [
            ("E-PLA-LISTA-FUENTE", lista with { Fuente = null }),
            ("E-PLA-LISTA-FUENTE", lista with { Fuente = "   " }),
            ("E-PLA-LISTA-FUENTE", lista with { Fuente = new string('a', 201) }),
            ("E-PLA-LISTA-VERSION", lista with { FechaVersion = default }),
            ("E-PLA-FACTOR-DIMENSION", factor with { Dimension = null }),
            ("E-PLA-FACTOR-DIMENSION", factor with { Dimension = "CLIENTE" }),
            ("E-PLA-FACTOR-DESCRIPCION", factor with { Descripcion = " " }),
            ("E-PLA-FACTOR-DESCRIPCION", factor with { Descripcion = new string('a', 2001) }),
            ("E-PLA-FACTOR-PESO", factor with { PesoMillonesimas = 0 }),
            ("E-PLA-FACTOR-PESO", factor with { PesoMillonesimas = -1 }),
            ("E-PLA-FACTOR-PESO", factor with { PesoMillonesimas = 1_000_000_000 }),
            ("E-PLA-FACTOR-METODOLOGIA", factor with { MetodologiaVersion = -1 }),
            ("E-PLA-SENAL-CODIGO", senal with { Codigo = "" }),
            ("E-PLA-SENAL-CODIGO", senal with { Codigo = new string('a', 201) }),
            ("E-PLA-SENAL-DESCRIPCION", senal with { Descripcion = null }),
            ("E-PLA-SENAL-DESCRIPCION", senal with { Descripcion = new string('a', 2001) }),
            ("E-PLA-SENAL-TIPOLOGIA", senal with { Tipologia = " " }),
            ("E-PLA-SENAL-TIPOLOGIA", senal with { Tipologia = new string('a', 2001) }),
        ];

        var comandoId = Guid.CreateVersion7();
        foreach (var (codigo, elemento) in invalidos)
        {
            ExigirError(codigo, await servicio.Mantener(new MantenerElementoDeLavadoComando(comandoId, elemento), ct));
        }

        Assert.Equal(new Conteos(4, 4, 3), Contar(conexion));
        Assert.Equal(0L, ContarEventosPla(conexion));
        Assert.Equal(0L, ContarComandos(conexion, comandoId));
        AssertCadenaIntegra(conexion);

        ExigirExito(await servicio.Mantener(new MantenerElementoDeLavadoComando(comandoId, lista), ct));
        Assert.Equal(new Conteos(5, 4, 3), Contar(conexion));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-89/CA-1")]
    public async Task Mantener_SinElementoOSinIdentificador_RechazaSinEscribir()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var oficial = SembrarUsuario(conexion, IdRolOficial, concederPermiso: true);
        var servicio = CrearServicio();
        using var contexto = EstablecerSesion(oficial);

        ExigirError("E-PLA-ELEMENTO", await servicio.Mantener(
            new MantenerElementoDeLavadoComando(Guid.CreateVersion7(), null), ct));
        ExigirError("E-COM-COMANDO-ID", await servicio.Mantener(
            new MantenerElementoDeLavadoComando(Guid.Empty, ElementoValido("LISTA")), ct));

        Assert.Equal(new Conteos(4, 4, 3), Contar(conexion));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-89/CA-1")]
    public async Task Mantener_SinSesionHumana_Rechaza()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var servicio = CrearServicio();
        var comando = Comando(ElementoValido("LISTA"));

        ExigirError("E-SEG-SESION", await servicio.Mantener(comando, ct));

        using (new SesionActual().AmbitoSistema())
        {
            ExigirError("E-SEG-SESION", await servicio.Mantener(comando, ct));
        }

        Assert.Equal(new Conteos(4, 4, 3), Contar(conexion));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [Trait("Criterio", "SCRUM-89/CA-1")]
    public async Task Mantener_SinElRolOSinElPermiso_Rechaza(bool rolOficial, bool concederPermiso)
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var usuario = SembrarUsuario(conexion, rolOficial ? IdRolOficial : IdRolCajero, concederPermiso);
        var servicio = CrearServicio();
        // El rol que declara la sesión no autoriza: manda la asignación persistida.
        using var contexto = EstablecerSesion(usuario);

        foreach (var tipo in new[] { "LISTA", "FACTOR", "SENAL" })
        {
            var comando = Comando(ElementoValido(tipo));
            ExigirError("E-SEG-PERMISO-DENEGADO", await servicio.Mantener(comando, ct));
            Assert.Equal(0L, ContarComandos(conexion, comando.ComandoId));
        }

        Assert.Equal(new Conteos(4, 4, 3), Contar(conexion));
        AssertCadenaIntegra(conexion);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-89/CA-1")]
    [Trait("Criterio", "SCRUM-89/CA-2")]
    [Trait("Criterio", "SCRUM-89/CA-3")]
    public async Task GrpcYModulo_TraducenLosTresElementosYSusRechazos()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var oficial = SembrarUsuario(conexion, IdRolOficial, concederPermiso: true);
        using var contexto = EstablecerSesion(oficial);

        // Descubrimiento automático vía RegistroServicios: el servicio sale de esa DI.
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        using var configuracion = new ConfigurationManager();
        var modulos = RegistroServicios.Registrar(servicios, configuracion);
        Assert.Contains(modulos, modulo => modulo is ModuloPrevencionDeLavado);
        servicios.AddSingleton(CrearFabricaOperativaConSesionActual());
        await using var proveedor = servicios.BuildServiceProvider();
        await using var alcance = proveedor.CreateAsyncScope();
        var grpc = new PrevencionDeLavadoGrpc(
            alcance.ServiceProvider.GetRequiredService<ServicioMantenerListasFactoresYSenalesDeAlerta>());
        var llamada = new ContextoGrpcPrueba(ct);

        var solicitudLista = Solicitud(NuevoId(), "lista_control", Lista("2026-11-25"));
        var idLista = await InvocarConExito(grpc, solicitudLista, llamada);
        Assert.Equal(
            ("Lista consolidada ONU", "2026-11-25"),
            conexion.QuerySingle<(string, string)>(
                "SELECT fuente, fecha_version FROM pla_lista_control WHERE lista_id = @id;",
                new { id = idLista }));
        Assert.Equal(idLista, await InvocarConExito(grpc, solicitudLista, llamada));

        (int Numero, string Texto)[] dimensiones = [(1, "CONTRAPARTE"), (2, "PRODUCTO"), (3, "CANAL"), (4, "GEOGRAFIA")];
        foreach (var (numero, texto) in dimensiones)
        {
            var idFactor = await InvocarConExito(grpc, Solicitud(NuevoId(), "factor_riesgo", Factor(numero)), llamada);
            Assert.Equal(
                (texto, "Canal no presencial", 200_000L, 2L),
                conexion.QuerySingle<(string, string, long, long)>(
                    "SELECT dimension, descripcion, peso, metodologia_version FROM pla_factor_riesgo WHERE factor_id = @id;",
                    new { id = idFactor }));
        }

        var datosSenal = Contrato(
            "PrevencionLavado.DatosSenalAlerta",
            ("codigo", "PERFIL_INUSUAL"),
            ("descripcion", "Operación fuera del perfil"),
            ("tipologia", "Perfil transaccional"));
        var idSenal = await InvocarConExito(grpc, Solicitud(NuevoId(), "senal_alerta", datosSenal), llamada);
        Assert.Equal(
            ("PERFIL_INUSUAL", "Operación fuera del perfil", "Perfil transaccional"),
            conexion.QuerySingle<(string, string, string)>(
                "SELECT codigo, descripcion, tipologia FROM pla_senal_alerta WHERE senal_id = @id;",
                new { id = idSenal }));

        await InvocarConRechazo(grpc, Solicitud("no-es-uuid", "lista_control", Lista("2026-11-25")), llamada, "E-COM-COMANDO-ID");
        await InvocarConRechazo(grpc, Solicitud(NuevoId()), llamada, "E-PLA-ELEMENTO");
        await InvocarConRechazo(grpc, Solicitud(NuevoId(), "lista_control", Lista("25/11/2026")), llamada, "E-PLA-LISTA-VERSION");
        await InvocarConRechazo(grpc, Solicitud(NuevoId(), "factor_riesgo", Factor(0)), llamada, "E-PLA-FACTOR-DIMENSION");

        Assert.Equal(new Conteos(5, 8, 4), Contar(conexion));
        AssertCadenaIntegra(conexion);
    }

    private static string NuevoId() => Guid.CreateVersion7().ToString("D");

    private static IMessage Contrato(string nombre, params (string Campo, object Valor)[] valores) =>
        ServicioDefinirProductoDeAhorroPruebas.CrearContrato(nombre, valores);

    private static IMessage Lista(string fechaVersion) =>
        Contrato("PrevencionLavado.DatosListaControl", ("fuente", "Lista consolidada ONU"), ("fecha_version", fechaVersion));

    private static IMessage Factor(int dimension)
    {
        var factor = Contrato(
            "PrevencionLavado.DatosFactorRiesgo",
            ("descripcion", "Canal no presencial"),
            ("peso", Contrato("Comun.Tasa", ("millonesimas", 200_000L))),
            ("metodologia_version", 2));
        var campo = factor.Descriptor.FindFieldByName("dimension");
        campo.Accessor.SetValue(factor, Enum.ToObject(campo.EnumType.ClrType, dimension));
        return factor;
    }

    private static IMessage Solicitud(string comandoId, string? campo = null, IMessage? elemento = null)
    {
        var solicitud = Contrato(
            "PrevencionLavado.MantenerElementoDeLavadoSolicitud",
            ("comando_id", Contrato("Comun.ComandoId", ("valor", comandoId))));
        if (campo is not null)
        {
            solicitud.Descriptor.FindFieldByName(campo).Accessor.SetValue(solicitud, elemento);
        }

        return solicitud;
    }

    private static async Task<IMessage> InvocarGrpc(PrevencionDeLavadoGrpc grpc, IMessage solicitud, ServerCallContext llamada)
    {
        var metodo = typeof(PrevencionDeLavadoGrpc).GetMethod(nameof(PrevencionDeLavadoGrpc.MantenerElementoDeLavado))!;
        dynamic tarea = metodo.Invoke(grpc, [solicitud, llamada])!;
        return (IMessage)await tarea;
    }

    private static async Task<string> InvocarConExito(PrevencionDeLavadoGrpc grpc, IMessage solicitud, ServerCallContext llamada)
    {
        var respuesta = await InvocarGrpc(grpc, solicitud, llamada);
        Assert.Null(ServicioDefinirProductoDeAhorroPruebas.LeerCampoOpcional<IMessage>(respuesta, "error"));
        Assert.True(ServicioDefinirProductoDeAhorroPruebas.LeerCampo<bool>(respuesta, "exito"));
        var elementoId = ServicioDefinirProductoDeAhorroPruebas.LeerCampo<string>(respuesta, "elemento_id");
        Assert.True(Guid.TryParseExact(elementoId, "D", out _), elementoId);
        return elementoId;
    }

    private static async Task InvocarConRechazo(
        PrevencionDeLavadoGrpc grpc,
        IMessage solicitud,
        ServerCallContext llamada,
        string codigo)
    {
        var respuesta = await InvocarGrpc(grpc, solicitud, llamada);
        Assert.False(ServicioDefinirProductoDeAhorroPruebas.LeerCampo<bool>(respuesta, "exito"));
        Assert.Empty(ServicioDefinirProductoDeAhorroPruebas.LeerCampo<string>(respuesta, "elemento_id"));
        var error = ServicioDefinirProductoDeAhorroPruebas.LeerCampo<IMessage>(respuesta, "error");
        Assert.Equal(codigo, ServicioDefinirProductoDeAhorroPruebas.LeerCampo<string>(error, "codigo"));
        Assert.Equal("Funcional", error.Descriptor.FindFieldByName("tipo").Accessor.GetValue(error).ToString());
    }

    [Fact]
    [Trait("Criterio", "SCRUM-89/CA-2")]
    public async Task Mantener_ReintentoDeQuienNoTienePermiso_RechazaSinRevelarElResultado()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var oficial = SembrarUsuario(conexion, IdRolOficial, concederPermiso: true);
        var cajero = SembrarUsuario(conexion, IdRolCajero, concederPermiso: false, "1710034065");
        var servicio = CrearServicio();
        var comando = Comando(ElementoValido("LISTA"));
        using (EstablecerSesion(oficial))
        {
            ExigirExito(await servicio.Mantener(comando, ct));
        }

        using var contexto = EstablecerSesion(cajero);

        ExigirError("E-SEG-PERMISO-DENEGADO", await servicio.Mantener(comando, ct));
        ExigirError("E-SEG-PERMISO-DENEGADO", await servicio.Mantener(comando with { Elemento = ElementoValido("FACTOR") }, ct));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-89/CA-2")]
    public async Task Mantener_ConIdentificadorQueNoEsVersionSiete_Rechaza()
    {
        var ct = TestContext.Current.CancellationToken;
        using var conexion = AbrirConexion();
        var oficial = SembrarUsuario(conexion, IdRolOficial, concederPermiso: true);
        var servicio = CrearServicio();
        using var contexto = EstablecerSesion(oficial);

        var comando = Comando(ElementoValido("LISTA")) with { ComandoId = Guid.Parse("00000000-0000-4000-8000-000000000089") };

        ExigirError("E-COM-COMANDO-ID", await servicio.Mantener(comando, ct));
    }

    private ServicioMantenerListasFactoresYSenalesDeAlerta CrearServicio()
    {
        var traductor = new TraductorErrores();
        var unidadDeTrabajo = new UnidadDeTrabajo(CrearFabricaOperativaConSesionActual(), traductor, TimeProvider.System);

        return new ServicioMantenerListasFactoresYSenalesDeAlerta(
            new EjecutorComandoIdempotente(unidadDeTrabajo, traductor),
            new SesionActual(),
            new SesionUsuarioRepositorio(),
            new ListaControlRepositorio(),
            new FactorRiesgoRepositorio(),
            new SenalAlertaRepositorio());
    }

    private static UsuarioSembrado SembrarUsuario(SqliteConnection conexion, Guid rolId, bool concederPermiso, string identificacion = "1701000089")
    {
        var usuario = new UsuarioSembrado(Guid.CreateVersion7(), Guid.CreateVersion7());

        conexion.Execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento, nivel_instruccion,
                actividad_sujeto, actividad_economica, ingreso_mensual, en_registro_emprendimiento, registrado_en
            ) VALUES (
                @personaId, 'N', 'C', @identificacion, 'Persona', 'Cumplimiento',
                '1990-05-10', 'F', 'SOLTERO', 'ECU', 'ECU', 'SUPERIOR',
                'EMPLEADO', 'SERVICIOS', 120000, 0, '2026-11-26T00:00:00Z'
            );
            INSERT INTO aud_usuario (
                usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta
            ) VALUES (
                @usuarioId, @personaId, 'usuario.' || @identificacion, '$argon2id$v=19$m=1,t=1,p=1$c2FsdA$aGFzaA',
                0, 'ACTIVO', '2026-01-01'
            );
            INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por)
            VALUES (@usuarioId, @rolId, '2026-01-01', @asignadoPor);
            INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
            VALUES (@sesionId, @usuarioId, @inicio, '127.0.0.1', 'QA', 'EXITO', @huellaToken);
            """,
            new
            {
                personaId = Guid.CreateVersion7().ToString("D"),
                identificacion,
                usuarioId = usuario.UsuarioId.ToString("D"),
                rolId = rolId.ToString("D"),
                asignadoPor = SesionActual.UsuarioSistemaId.ToString("D"),
                sesionId = usuario.SesionId.ToString("D"),
                inicio = AhoraUtc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", System.Globalization.CultureInfo.InvariantCulture),
                huellaToken = SesionActual.CalcularHuellaToken(SesionActual.GenerarTokenOpaco()),
            });

        if (concederPermiso)
        {
            conexion.Execute(
                "INSERT OR IGNORE INTO aud_rol_permiso (rol_id, permiso, monto_limite) VALUES (@rolId, @permiso, 0);",
                new
                {
                    rolId = rolId.ToString("D"),
                    permiso = ServicioMantenerListasFactoresYSenalesDeAlerta.PermisoMantener,
                });
        }
        else
        {
            conexion.Execute(
                "UPDATE aud_rol_permiso SET permiso = 'd9.mantener_pla.revocado_prueba' WHERE rol_id = @rolId AND permiso = @permiso;",
                new
                {
                    rolId = rolId.ToString("D"),
                    permiso = ServicioMantenerListasFactoresYSenalesDeAlerta.PermisoMantener,
                });
        }

        return usuario;
    }

    private static IDisposable EstablecerSesion(UsuarioSembrado usuario) =>
        SesionActual.Establecer(
            usuario.UsuarioId,
            "usuario.cumplimiento",
            usuario.SesionId,
            [ServicioMantenerListasFactoresYSenalesDeAlerta.RolPermitido]);

    private static MantenerElementoDeLavadoComando Comando(ElementoDeLavado elemento) =>
        new(Guid.CreateVersion7(), elemento);

    private static ElementoDeLavado ElementoValido(string tipo) => tipo switch
    {
        "LISTA" => new ListaControlEntrada("Lista consolidada ONU", FechaVersion),
        "FACTOR" => new FactorRiesgoEntrada("CANAL", "Canal no presencial", 200_000, 1),
        "SENAL" => new SenalAlertaEntrada("PERFIL_INUSUAL", "Operación fuera del perfil", "Perfil transaccional"),
        _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "Tipo de elemento desconocido."),
    };

    private static ElementoDeLavadoRegistrado ExigirExito(Resultado<ElementoDeLavadoRegistrado> resultado)
    {
        Assert.True(resultado.EsExito, resultado.EsFallo ? resultado.Error.Mensaje : string.Empty);
        Assert.Equal(7, resultado.Valor.ElementoId.Version);
        return resultado.Valor;
    }

    private static void ExigirError(string codigo, Resultado<ElementoDeLavadoRegistrado> resultado)
    {
        Assert.True(resultado.EsFallo, $"Se esperaba el rechazo {codigo}.");
        Assert.Equal(codigo, resultado.Error.Codigo);
        Assert.Equal(TipoError.Funcional, resultado.Error.Tipo);
    }

    private static Conteos Contar(SqliteConnection conexion) => new(
        conexion.ExecuteScalar<long>("SELECT count(*) FROM pla_lista_control;"),
        conexion.ExecuteScalar<long>("SELECT count(*) FROM pla_factor_riesgo;"),
        conexion.ExecuteScalar<long>("SELECT count(*) FROM pla_senal_alerta;"));

    private static long ContarComandos(SqliteConnection conexion, Guid comandoId) =>
        conexion.ExecuteScalar<long>(
            "SELECT count(*) FROM aud_comando_procesado WHERE comando_id = @id;",
            new { id = comandoId.ToString("D") });

    private static long ContarEventosPla(SqliteConnection conexion) =>
        conexion.ExecuteScalar<long>(
            """
            SELECT count(*) FROM aud_bitacora_auditoria
            WHERE tabla IN ('pla_lista_control', 'pla_factor_riesgo', 'pla_senal_alerta')
              AND sesion_usuario_id <> @sistema;
            """,
            new { sistema = SesionActual.SesionTecnicaSistemaId.ToString("D") });

    private static void AssertBitacora(SqliteConnection conexion, string tabla, Guid registroId, Guid sesionId)
    {
        var sesionRegistrada = conexion.QuerySingle<string>(
            """
            SELECT sesion_usuario_id FROM aud_bitacora_auditoria
            WHERE tabla = @tabla AND registro_id = @registroId AND accion = 'INSERT';
            """,
            new { tabla, registroId = registroId.ToString("D") });
        Assert.Equal(sesionId.ToString("D"), sesionRegistrada);
        AssertCadenaIntegra(conexion);
    }

    private static void AssertCadenaIntegra(SqliteConnection conexion) =>
        Assert.Equal(0L, conexion.ExecuteScalar<long>("SELECT count(*) FROM v_aud_cadena_rota;"));

    private sealed record UsuarioSembrado(Guid UsuarioId, Guid SesionId);

    private sealed record Conteos(long Listas, long Factores, long Senales);

    private sealed class ContextoGrpcPrueba(CancellationToken cancellationToken) : ServerCallContext
    {
        private readonly Metadata _requestHeaders = [];
        private readonly Metadata _responseTrailers = [];
        private readonly AuthContext _authContext = new("prueba", []);

        protected override string MethodCore => "/sicafin.prevencion_lavado.v1.ServicioPrevencionDeLavado/Prueba";
        protected override string HostCore => "localhost";
        protected override string PeerCore => "ipv4:127.0.0.1";
        protected override DateTime DeadlineCore => DateTime.UtcNow.AddMinutes(5);
        protected override Metadata RequestHeadersCore => _requestHeaders;
        protected override CancellationToken CancellationTokenCore => cancellationToken;
        protected override Metadata ResponseTrailersCore => _responseTrailers;
        protected override Status StatusCore { get; set; }
        protected override WriteOptions? WriteOptionsCore { get; set; }
        protected override AuthContext AuthContextCore => _authContext;

        protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) =>
            throw new NotSupportedException();

        protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) => Task.CompletedTask;
    }
}
