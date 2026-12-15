using System.Security.Cryptography;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.PrevencionLavado;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PrevencionLavado;


namespace SICAFIN.Aplicacion.PrevencionLavado;

/// <summary>Element kept by the compliance officer: control list, risk factor or alert signal.</summary>
public abstract record ElementoDeLavado
{
    // Closed hierarchy: only the three elements of exist.
    private protected ElementoDeLavado()
    {
    }
}

public sealed record ListaControlEntrada(string? Fuente, DateOnly FechaVersion) : ElementoDeLavado;

public sealed record FactorRiesgoEntrada(string? Dimension, string? Descripcion, long PesoMillonesimas, int MetodologiaVersion)
    : ElementoDeLavado;

public sealed record SenalAlertaEntrada(string? Codigo, string? Descripcion, string? Tipologia) : ElementoDeLavado;

public sealed record MantenerElementoDeLavadoComando(Guid ComandoId, ElementoDeLavado? Elemento);

/// <summary>Registered element; <paramref name="Huella"/> detects a command id reused with other data.</summary>
public sealed record ElementoDeLavadoRegistrado(Guid ElementoId, string Huella);

/// <summary>Maintain control lists, risk factors and alert signals · ·.</summary>
public sealed class ServicioMantenerListasFactoresYSenalesDeAlerta(
    EjecutorComandoIdempotente ejecutor,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    IListaControlRepositorio listas,
    IFactorRiesgoRepositorio factores,
    ISenalAlertaRepositorio senales,
    ControlAcceso.EvaluadorCapacidadInstitucional? evaluadorCapacidades = null)
{
    public const string RolPermitido = "OFICIAL_CUMPLIMIENTO";
    public const string PermisoMantener = "d11.mantener_listas_factores_y_senales_de_alerta";

    private const string Operacion = "D11.MantenerElementoDeLavado";

    private delegate Task<Resultado<Guid>> Registro(ITransaccionUnidadDeTrabajo tx, CancellationToken ct);

    public async Task<Resultado<ElementoDeLavadoRegistrado>> Mantener(
        MantenerElementoDeLavadoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is not { } actorId)
        {
            return Error.Funcional("E-SEG-SESION", "Se requiere una sesión de usuario autenticada.");
        }

        if (comando.ComandoId.Version != 7)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando debe ser un UUID versión 7.");
        }

        if (comando.Elemento is not { } elemento)
        {
            return Error.Funcional("E-PLA-ELEMENTO", "Debe indicar la lista, el factor o la señal que registra.");
        }

        var (tabla, registrar) = Planificar(elemento);
        var huella = CalcularHuella(elemento);

        return await ejecutor.Ejecutar(
            comando.ComandoId,
            Operacion,
            tabla,
            async (tx, token) =>
            {
                var registrado = await registrar(tx, token).ConfigureAwait(false);
                return registrado.EsFallo
                    ? registrado.Error
                    : new SalidaComando<ElementoDeLavadoRegistrado>(
                        registrado.Valor.ToString("D"),
                        new ElementoDeLavadoRegistrado(registrado.Valor, huella));
            },
            previo => ResolverReintento(previo, huella),
            (tx, token) => Autorizar(tx, actorId, token),
            ct).ConfigureAwait(false);
    }

    /// <summary>Same as <see cref="Mantener"/> with a response free of domain types for the gRPC adapter.</summary>
    public async Task<RespuestaAplicacion<ElementoDeLavadoRegistrado>> MantenerParaServicio(
        MantenerElementoDeLavadoComando comando,
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await Mantener(comando, ct).ConfigureAwait(false));

    private (string Tabla, Registro Registrar) Planificar(ElementoDeLavado elemento) => elemento switch
    {
        ListaControlEntrada lista => ("pla_lista_control", (tx, ct) => RegistrarLista(tx, lista, ct)),
        FactorRiesgoEntrada factor => ("pla_factor_riesgo", (tx, ct) => RegistrarFactor(tx, factor, ct)),
        SenalAlertaEntrada senal => ("pla_senal_alerta", (tx, ct) => RegistrarSenal(tx, senal, ct)),
        _ => throw new InvalidOperationException($"Elemento de lavado no soportado: {elemento.GetType().Name}."),
    };

    private async Task<Resultado> Autorizar(ITransaccionUnidadDeTrabajo tx, Guid actorId, CancellationToken ct)
    {
        if (evaluadorCapacidades is not null)
        {
            var capacidad = await evaluadorCapacidades
                .ExigirOperacionPermitida(Dominio.Institucion.CodigosCapacidad.PrevencionLavado, ct)
                .ConfigureAwait(false);
            if (capacidad.EsFallo)
            {
                return capacidad.Error;
            }
        }

        var actor = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        return PoliticaAutorizacion
            .PermisoEfectivo(
                PermisoMantener,
                "Se requiere el permiso efectivo para mantener listas, factores y señales.")
            .Evaluar(actor);
    }

    private async Task<Resultado<Guid>> RegistrarLista(
        ITransaccionUnidadDeTrabajo tx, ListaControlEntrada entrada, CancellationToken ct)
    {
        var lista = ListaControl.Crear(Guid.CreateVersion7(), entrada.Fuente, entrada.FechaVersion);
        if (lista.EsFallo)
        {
            return lista.Error;
        }

        await listas.Insertar(tx, lista.Valor, ct).ConfigureAwait(false);
        return lista.Valor.ListaId;
    }

    private async Task<Resultado<Guid>> RegistrarFactor(
        ITransaccionUnidadDeTrabajo tx, FactorRiesgoEntrada entrada, CancellationToken ct)
    {
        var dimension = FactorRiesgo.ParsearDimension(entrada.Dimension);
        if (dimension.EsFallo)
        {
            return dimension.Error;
        }

        var factor = FactorRiesgo.Crear(
            Guid.CreateVersion7(),
            dimension.Valor,
            entrada.Descripcion,
            Tasa.DeMillonesimas(entrada.PesoMillonesimas),
            entrada.MetodologiaVersion);
        if (factor.EsFallo)
        {
            return factor.Error;
        }

        await factores.Insertar(tx, factor.Valor, ct).ConfigureAwait(false);
        return factor.Valor.FactorId;
    }

    private async Task<Resultado<Guid>> RegistrarSenal(
        ITransaccionUnidadDeTrabajo tx, SenalAlertaEntrada entrada, CancellationToken ct)
    {
        var senal = SenalAlerta.Crear(Guid.CreateVersion7(), entrada.Codigo, entrada.Descripcion, entrada.Tipologia);
        if (senal.EsFallo)
        {
            return senal.Error;
        }

        if (await senales.ExisteCodigo(tx, senal.Valor.Codigo, ct).ConfigureAwait(false))
        {
            return Error.Funcional("E-PLA-SENAL-DUPLICADA", "Ya existe una señal de alerta con ese código.");
        }

        await senales.Insertar(tx, senal.Valor, ct).ConfigureAwait(false);
        return senal.Valor.SenalId;
    }

    private static Resultado<ElementoDeLavadoRegistrado> ResolverReintento(ComandoProcesado previo, string huella)
    {
        var guardado = previo.Como<ElementoDeLavadoRegistrado>();
        return string.Equals(guardado.Huella, huella, StringComparison.Ordinal)
            ? guardado
            : Error.Funcional("E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador de comando ya fue utilizado con datos distintos.");
    }

    // Serialized as object so the derived record's properties take part in the fingerprint.
    private static string CalcularHuella(ElementoDeLavado elemento) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes<object>(elemento)));
}
