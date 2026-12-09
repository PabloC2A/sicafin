using System.Data;
using System.Data.Common;
using System.Reflection;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;


namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "U-01")]
public sealed class EjecutorComandoIdempotentePruebas
{
    private const string OperacionPrueba = "D99.CrearEntidadPrueba";
    private const string TablaPrueba = "tmp_entidad_prueba";
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);

    private sealed record ResultadoPruebaDto(Guid EntidadId, string Descripcion);

    [Fact]
    [Trait("Criterio", "U-00/CA-2")]
    public void RespuestaAplicacionYErrorAplicacion_NoExponenTiposDeDominioEnFirmasPublicas()
    {
        var ensambladoDominio = typeof(Resultado).Assembly.GetName().Name;
        var tiposPublicos = new[] { typeof(RespuestaAplicacion), typeof(RespuestaAplicacion<>), typeof(ErrorAplicacion) };
        var hallazgos = new List<string>();

        foreach (var tipo in tiposPublicos)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            foreach (var ctor in tipo.GetConstructors(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                foreach (var p in ctor.GetParameters())
                {
                    InspeccionarTipo(p.ParameterType, $"{tipo.Name}..ctor({p.Name})", ensambladoDominio!, hallazgos);
                }
            }

            foreach (var prop in tipo.GetProperties(flags))
            {
                InspeccionarTipo(prop.PropertyType, $"{tipo.Name}.{prop.Name}", ensambladoDominio!, hallazgos);
            }

            foreach (var metodo in tipo.GetMethods(flags))
            {
                InspeccionarTipo(metodo.ReturnType, $"{tipo.Name}.{metodo.Name}()", ensambladoDominio!, hallazgos);
                foreach (var p in metodo.GetParameters())
                {
                    InspeccionarTipo(p.ParameterType, $"{tipo.Name}.{metodo.Name}({p.Name})", ensambladoDominio!, hallazgos);
                }
            }
        }

        Assert.Empty(hallazgos);
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-2")]
    public void RespuestaAplicacion_DesdeResultado_AdaptaExitoErrorFuncionalYErrorTecnico()
    {
        var dto = new ResultadoPruebaDto(Guid.CreateVersion7(), "Registro válido");
        var respuestaExito = RespuestaAplicacion.Desde(Resultado<ResultadoPruebaDto>.Exito(dto));

        Assert.True(respuestaExito.Exito);
        Assert.False(respuestaExito.EsFallo);
        Assert.Equal(dto, respuestaExito.Datos);
        Assert.Null(respuestaExito.Error);

        var respuestaFuncional = RespuestaAplicacion.Desde(
            Resultado<ResultadoPruebaDto>.Fallo(Error.Funcional("E-PRU-001", "Regla funcional incumplida.")));

        Assert.False(respuestaFuncional.Exito);
        Assert.True(respuestaFuncional.EsFallo);
        Assert.Null(respuestaFuncional.Datos);
        Assert.NotNull(respuestaFuncional.Error);
        Assert.Equal("E-PRU-001", respuestaFuncional.Error.Codigo);
        Assert.Equal("Regla funcional incumplida.", respuestaFuncional.Error.Mensaje);
        Assert.False(respuestaFuncional.Error.EsTecnico);

        var respuestaTecnica = RespuestaAplicacion.Desde(
            Resultado<ResultadoPruebaDto>.Fallo(Error.Tecnico("E-DAT-000", "Falla de almacenamiento.")));

        Assert.True(respuestaTecnica.EsFallo);
        Assert.NotNull(respuestaTecnica.Error);
        Assert.Equal("E-DAT-000", respuestaTecnica.Error.Codigo);
        Assert.True(respuestaTecnica.Error.EsTecnico);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-5")]
    public async Task Ejecutar_CaminoFeliz_IniciaTransaccionEjecutaLogicaYConfirma()
    {
        var ct = TestContext.Current.CancellationToken;
        var comandoId = Guid.CreateVersion7();
        var entidadId = Guid.CreateVersion7();
        var esperado = new ResultadoPruebaDto(entidadId, "Creada");
        var uow = new UnidadDeTrabajoFalsa();
        var ejecutor = new EjecutorComandoIdempotente(uow, new TraductorErroresFalso());
        var logicaEjecutada = false;

        var resultado = await ejecutor.EjecutarParaServicio(
            comandoId,
            OperacionPrueba,
            TablaPrueba,
            (tx, _) =>
            {
                Assert.Same(uow.TransaccionActual, tx);
                logicaEjecutada = true;
                return Task.FromResult(Resultado<SalidaComando<ResultadoPruebaDto>>.Exito(
                    new SalidaComando<ResultadoPruebaDto>(entidadId.ToString("D"), esperado)));
            },
            ct: ct);

        Assert.True(resultado.Exito);
        Assert.Equal(esperado, resultado.Datos);
        Assert.True(logicaEjecutada);
        Assert.Equal(1, uow.LlamadasYaProcesado);
        Assert.Equal(1, uow.LlamadasIniciar);
        Assert.Equal(1, uow.TransaccionActual.LlamadasYaProcesado);
        Assert.Equal(1, uow.TransaccionActual.LlamadasConfirmar);
        Assert.Equal(0, uow.TransaccionActual.LlamadasDeshacer);
        Assert.True(uow.TransaccionActual.Liberada);
        Assert.Equal(entidadId.ToString("D"), uow.TransaccionActual.UltimoRegistroIdConfirmado);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-5")]
    public async Task Ejecutar_ComandoYaProcesadoPrevioATransaccion_DevuelveResultadoIdempotenteSinIniciarTransaccion()
    {
        var ct = TestContext.Current.CancellationToken;
        var comandoId = Guid.CreateVersion7();
        var previoDto = new ResultadoPruebaDto(Guid.CreateVersion7(), "Previamente procesado");
        var registro = CrearComandoProcesado(comandoId, OperacionPrueba, TablaPrueba, previoDto);
        var uow = new UnidadDeTrabajoFalsa
        {
            ResultadoYaProcesadoPrevia = Resultado<ComandoProcesado?>.Exito(registro),
        };
        var ejecutor = new EjecutorComandoIdempotente(uow, new TraductorErroresFalso());
        var logicaEjecutada = false;

        var resultado = await ejecutor.Ejecutar(
            comandoId,
            OperacionPrueba,
            TablaPrueba,
            (_, _) =>
            {
                logicaEjecutada = true;
                return Task.FromResult(Resultado<SalidaComando<ResultadoPruebaDto>>.Exito(
                    new SalidaComando<ResultadoPruebaDto>("no-debe-ejecutar", previoDto)));
            },
            ct: ct);

        Assert.True(resultado.EsExito);
        Assert.Equal(previoDto, resultado.Valor);
        Assert.False(logicaEjecutada);
        Assert.Equal(1, uow.LlamadasYaProcesado);
        Assert.Equal(0, uow.LlamadasIniciar);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-5")]
    public async Task Ejecutar_ComandoYaProcesadoEnCarreraConcurrente_RevierteYDevuelveResultadoIdempotente()
    {
        var ct = TestContext.Current.CancellationToken;
        var comandoId = Guid.CreateVersion7();
        var previoDto = new ResultadoPruebaDto(Guid.CreateVersion7(), "Confirmado en carrera");
        var registro = CrearComandoProcesado(comandoId, OperacionPrueba, TablaPrueba, previoDto);
        var uow = new UnidadDeTrabajoFalsa();
        uow.TransaccionActual.ResultadoYaProcesado = Resultado<ComandoProcesado?>.Exito(registro);
        var ejecutor = new EjecutorComandoIdempotente(uow, new TraductorErroresFalso());
        var logicaEjecutada = false;

        var resultado = await ejecutor.Ejecutar(
            comandoId,
            OperacionPrueba,
            TablaPrueba,
            (_, _) =>
            {
                logicaEjecutada = true;
                return Task.FromResult(Resultado<SalidaComando<ResultadoPruebaDto>>.Exito(
                    new SalidaComando<ResultadoPruebaDto>("no-debe-ejecutar", previoDto)));
            },
            ct: ct);

        Assert.True(resultado.EsExito);
        Assert.Equal(previoDto, resultado.Valor);
        Assert.False(logicaEjecutada);
        Assert.Equal(1, uow.LlamadasIniciar);
        Assert.Equal(1, uow.TransaccionActual.LlamadasDeshacer);
        Assert.Equal(0, uow.TransaccionActual.LlamadasConfirmar);
        Assert.True(uow.TransaccionActual.Liberada);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-5")]
    public async Task Ejecutar_ConflictoDeIdempotenciaPorOperacionEntidadOPayload_RechazaConErrorFuncional()
    {
        var ct = TestContext.Current.CancellationToken;
        var comandoId = Guid.CreateVersion7();
        var traductor = new TraductorErroresFalso();

        // 1. Conflicto reportado por UnidadDeTrabajo.YaProcesado (otro usuario u operación).
        var uowConflictoOperacion = new UnidadDeTrabajoFalsa
        {
            ResultadoYaProcesadoPrevia = Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado por otro usuario o para una operación distinta."),
        };
        var ejecutorOperacion = new EjecutorComandoIdempotente(uowConflictoOperacion, traductor);
        var resOperacion = await ejecutorOperacion.Ejecutar<ResultadoPruebaDto>(
            comandoId,
            OperacionPrueba,
            TablaPrueba,
            (_, _) => throw new InvalidOperationException("No debe ejecutarse ante conflicto."),
            ct: ct);

        Assert.True(resOperacion.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", resOperacion.Error.Codigo);
        Assert.Equal(0, uowConflictoOperacion.LlamadasIniciar);

        // 2. Conflicto por tabla distinta en el registro procesado.
        var previo = new ResultadoPruebaDto(Guid.CreateVersion7(), "Original");
        var uowConflictoTabla = new UnidadDeTrabajoFalsa
        {
            ResultadoYaProcesadoPrevia = Resultado<ComandoProcesado?>.Exito(
                CrearComandoProcesado(comandoId, OperacionPrueba, "otra_tabla", previo)),
        };
        var ejecutorTabla = new EjecutorComandoIdempotente(uowConflictoTabla, traductor);
        var resTabla = await ejecutorTabla.Ejecutar<ResultadoPruebaDto>(
            comandoId,
            OperacionPrueba,
            TablaPrueba,
            (_, _) => throw new InvalidOperationException("No debe ejecutarse ante conflicto de tabla."),
            ct: ct);

        Assert.True(resTabla.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", resTabla.Error.Codigo);
        Assert.Equal(0, uowConflictoTabla.LlamadasIniciar);

        // 3. Conflicto de intención detectado por estrategia ResolverIdempotencia.
        var uowConflictoPayload = new UnidadDeTrabajoFalsa
        {
            ResultadoYaProcesadoPrevia = Resultado<ComandoProcesado?>.Exito(
                CrearComandoProcesado(comandoId, OperacionPrueba, TablaPrueba, previo)),
        };
        var ejecutorPayload = new EjecutorComandoIdempotente(uowConflictoPayload, traductor);
        var resPayload = await ejecutorPayload.Ejecutar<ResultadoPruebaDto>(
            comandoId,
            OperacionPrueba,
            TablaPrueba,
            (_, _) => throw new InvalidOperationException("No debe ejecutarse ante conflicto de payload."),
            resolverIdempotencia: existente =>
            {
                var recuperado = existente.Como<ResultadoPruebaDto>();
                return string.Equals(recuperado.Descripcion, "Distinta", StringComparison.Ordinal)
                    ? recuperado
                    : Error.Funcional("E-COM-IDEMPOTENCIA-CONFLICTO", "El comando ya fue usado con otros parámetros.");
            },
            ct: ct);

        Assert.True(resPayload.EsFallo);
        Assert.Equal("E-COM-IDEMPOTENCIA-CONFLICTO", resPayload.Error.Codigo);
        Assert.Equal(0, uowConflictoPayload.LlamadasIniciar);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-5")]
    public async Task Ejecutar_ComandoVacio_RechazaSinConsultarUnidadDeTrabajo()
    {
        var ct = TestContext.Current.CancellationToken;
        var uow = new UnidadDeTrabajoFalsa();
        var ejecutor = new EjecutorComandoIdempotente(uow, new TraductorErroresFalso());

        var respuesta = await ejecutor.EjecutarParaServicio<ResultadoPruebaDto>(
            Guid.Empty,
            OperacionPrueba,
            TablaPrueba,
            (_, _) => throw new InvalidOperationException("No debe ejecutarse con ComandoId vacío."),
            ct: ct);

        Assert.True(respuesta.EsFallo);
        Assert.Equal("E-COM-COMANDO-ID", respuesta.Error.Codigo);
        Assert.False(respuesta.Error.EsTecnico);
        Assert.Equal(0, uow.LlamadasYaProcesado);
        Assert.Equal(0, uow.LlamadasIniciar);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-5")]
    public async Task Ejecutar_ErrorFuncionalEnLogicaOValidacion_RevierteTransaccionSinConfirmar()
    {
        var ct = TestContext.Current.CancellationToken;
        var comandoId = Guid.CreateVersion7();
        var uow = new UnidadDeTrabajoFalsa();
        var ejecutor = new EjecutorComandoIdempotente(uow, new TraductorErroresFalso());

        var respuesta = await ejecutor.EjecutarParaServicio<ResultadoPruebaDto>(
            comandoId,
            OperacionPrueba,
            TablaPrueba,
            (_, _) => Task.FromResult(Resultado<SalidaComando<ResultadoPruebaDto>>.Fallo(
                Error.Funcional("E-PRU-REGLA", "El monto excede el límite permitido."))),
            ct: ct);

        Assert.True(respuesta.EsFallo);
        Assert.Null(respuesta.Datos);
        Assert.Equal("E-PRU-REGLA", respuesta.Error.Codigo);
        Assert.Equal("El monto excede el límite permitido.", respuesta.Error.Mensaje);
        Assert.False(respuesta.Error.EsTecnico);
        Assert.Equal(1, uow.LlamadasIniciar);
        Assert.Equal(1, uow.TransaccionActual.LlamadasDeshacer);
        Assert.Equal(0, uow.TransaccionActual.LlamadasConfirmar);
        Assert.True(uow.TransaccionActual.Liberada);

        // También verifica estrategia con ValidarEnTransaccion fallida antes de ejecutar negocio.
        var uowValidacion = new UnidadDeTrabajoFalsa();
        var ejecutorValidacion = new EjecutorComandoIdempotente(uowValidacion, new TraductorErroresFalso());
        var estrategia = new EstrategiaConValidacionFallida(comandoId);

        var resValidacion = await ejecutorValidacion.Ejecutar(estrategia, ct);

        Assert.True(resValidacion.EsFallo);
        Assert.Equal("E-SEG-PERMISO-DENEGADO", resValidacion.Error.Codigo);
        Assert.False(estrategia.LogicaEjecutada);
        Assert.Equal(1, uowValidacion.TransaccionActual.LlamadasDeshacer);
        Assert.Equal(0, uowValidacion.TransaccionActual.LlamadasConfirmar);
        Assert.True(uowValidacion.TransaccionActual.Liberada);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-5")]
    public async Task Ejecutar_DbExceptionEnLogica_RevierteYTraduceErrorTecnico()
    {
        var ct = TestContext.Current.CancellationToken;
        var uow = new UnidadDeTrabajoFalsa();
        var ejecutor = new EjecutorComandoIdempotente(uow, new TraductorErroresFalso());

        var respuesta = await ejecutor.EjecutarParaServicio<ResultadoPruebaDto>(
            Guid.CreateVersion7(),
            OperacionPrueba,
            TablaPrueba,
            (_, _) => throw new DbExceptionFalsa("Error simulado de motor"),
            ct: ct);

        Assert.True(respuesta.EsFallo);
        Assert.Equal("E-DAT-TRADUCIDO", respuesta.Error.Codigo);
        Assert.True(respuesta.Error.EsTecnico);
        Assert.Equal(1, uow.TransaccionActual.LlamadasDeshacer);
        Assert.Equal(0, uow.TransaccionActual.LlamadasConfirmar);
        Assert.True(uow.TransaccionActual.Liberada);
    }

    private static ComandoProcesado CrearComandoProcesado<T>(
        Guid comandoId,
        string operacion,
        string entidadTabla,
        T valor) => new(
            comandoId,
            operacion,
            entidadTabla,
            Guid.CreateVersion7().ToString("D"),
            JsonSerializer.Serialize(valor, OpcionesJson),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            new DateTimeOffset(2026, 12, 3, 12, 0, 0, TimeSpan.Zero));

    private static void InspeccionarTipo(Type tipo, string contexto, string ensambladoProhibido, List<string> hallazgos)
    {
        var pendientes = new Stack<Type>();
        var visitados = new HashSet<Type>();
        pendientes.Push(tipo);

        while (pendientes.TryPop(out var actual))
        {
            if (!visitados.Add(actual))
            {
                continue;
            }

            if (string.Equals(actual.Assembly.GetName().Name, ensambladoProhibido, StringComparison.Ordinal))
            {
                hallazgos.Add($"{contexto} -> {actual.FullName}");
            }

            if (actual.HasElementType && actual.GetElementType() is { } elemento)
            {
                pendientes.Push(elemento);
            }

            if (actual.IsGenericType)
            {
                if (!actual.IsGenericTypeDefinition)
                {
                    pendientes.Push(actual.GetGenericTypeDefinition());
                }

                foreach (var arg in actual.GetGenericArguments())
                {
                    pendientes.Push(arg);
                }
            }
        }
    }

    private sealed class EstrategiaConValidacionFallida(Guid comandoId) : IEstrategiaComandoIdempotente<ResultadoPruebaDto>
    {
        public Guid ComandoId => comandoId;

        public string Operacion => OperacionPrueba;

        public string EntidadTabla => TablaPrueba;

        public bool LogicaEjecutada { get; private set; }

        public Task<Resultado> ValidarEnTransaccion(ITransaccionUnidadDeTrabajo transaccion, CancellationToken ct = default) =>
            Task.FromResult(Resultado.Fallo(Error.Funcional("E-SEG-PERMISO-DENEGADO", "Sin permiso vigente.")));

        public Task<Resultado<SalidaComando<ResultadoPruebaDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default)
        {
            LogicaEjecutada = true;
            return Task.FromResult(Resultado<SalidaComando<ResultadoPruebaDto>>.Fallo(
                Error.Funcional("E-NO-DEBE", "No debería ejecutarse.")));
        }
    }

    private sealed class UnidadDeTrabajoFalsa : IUnidadDeTrabajo
    {
        public TransaccionFalsa TransaccionActual { get; } = new();

        public Resultado<ComandoProcesado?> ResultadoYaProcesadoPrevia { get; set; } =
            Resultado<ComandoProcesado?>.Exito(null);

        public int LlamadasYaProcesado { get; private set; }

        public int LlamadasIniciar { get; private set; }

        public Task<ComandoProcesado?> YaProcesado(Guid comandoId, CancellationToken ct = default) =>
            Task.FromResult<ComandoProcesado?>(null);

        public Task<Resultado<ComandoProcesado?>> YaProcesado(Guid comandoId, string operacionEsperada, CancellationToken ct = default)
        {
            LlamadasYaProcesado++;
            return Task.FromResult(ResultadoYaProcesadoPrevia);
        }

        public Task<ITransaccionUnidadDeTrabajo> Iniciar(CancellationToken ct = default)
        {
            LlamadasIniciar++;
            return Task.FromResult<ITransaccionUnidadDeTrabajo>(TransaccionActual);
        }

        public Task<Resultado<T>> EjecutarSecuencialTrasRechazo<T>(
            ITransaccionUnidadDeTrabajo transaccionRechazada,
            Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado<T>>> registroSecuencial,
            CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    private sealed class TransaccionFalsa : ITransaccionUnidadDeTrabajo
    {
        public Resultado<ComandoProcesado?> ResultadoYaProcesado { get; set; } =
            Resultado<ComandoProcesado?>.Exito(null);

        public int LlamadasYaProcesado { get; private set; }

        public int LlamadasConfirmar { get; private set; }

        public int LlamadasDeshacer { get; private set; }

        public bool Liberada { get; private set; }

        public string? UltimoRegistroIdConfirmado { get; private set; }

        public IDbConnection Conexion => null!;

        public IDbTransaction Transaccion => null!;

        public Task<Resultado<ComandoProcesado?>> YaProcesado(
            Guid comandoId,
            string operacionEsperada,
            string? entidadTablaEsperada = null,
            CancellationToken ct = default)
        {
            LlamadasYaProcesado++;
            return Task.FromResult(ResultadoYaProcesado);
        }

        public Task<Resultado<T>> Confirmar<T>(
            Guid comandoId,
            string operacion,
            string entidadTabla,
            string registroId,
            T resultado,
            CancellationToken ct = default)
        {
            LlamadasConfirmar++;
            UltimoRegistroIdConfirmado = registroId;
            return Task.FromResult(Resultado<T>.Exito(resultado));
        }

        public Task<Resultado> Confirmar(CancellationToken ct = default) =>
            Task.FromResult(Resultado.Exito());

        public Task Deshacer(CancellationToken ct = default)
        {
            LlamadasDeshacer++;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            Liberada = true;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class TraductorErroresFalso : ITraductorErrores
    {
        public Error Traducir(Exception excepcion) =>
            Error.Tecnico("E-DAT-TRADUCIDO", "Error técnico traducido.");

        public Error TraducirRechazoBase(int codigoMotor, string mensajeMotor) =>
            Error.Funcional("E-DAT-000", "Rechazo traducido.");
    }

    private sealed class DbExceptionFalsa(string mensaje) : DbException(mensaje);
}
