using System.Security.Cryptography;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.PrevencionLavado;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Institucion;
using SICAFIN.Dominio.PrevencionLavado;


namespace SICAFIN.Aplicacion.PrevencionLavado;

public sealed record ConyugeConozca(string? NombresCompletos, string? Identificacion);

public sealed record FormularioConozca(
    string? CiudadInicio,
    DateOnly FechaInicio,
    string? CodigoCiiu,
    string? ActividadEconomica,
    long IngresoMensualCentavos,
    long ActivosCentavos,
    long PasivosCentavos,
    long PatrimonioCentavos,
    string? OrigenFondos,
    string? BeneficiarioFinal,
    bool EsPep,
    bool AutorizaVerificacion,
    bool DeclaracionVeracidad,
    ConyugeConozca? ConyugeOConviviente);

public sealed record ConsultaListaEntrada(Guid ListaId, bool Coincidencia, Guid? ArchivoId = null);

public sealed record IniciarDiligenciaComando(
    Guid ComandoId,
    Guid PersonaId,
    string? TipoRol,
    string? TipoDiligencia,
    string? Disparador,
    string? Medidas = null,
    int DiasProrrogaUafe = 0,
    int? FrecuenciaActualizacionMeses = null,
    bool ExisteSospecha = false,
    IReadOnlyList<ConsultaListaEntrada>? ConsultasListas = null);

public sealed record ConsultaListaRegistradaDto(
    Guid ConsultaListaId,
    Guid ListaId,
    string Fuente,
    DateOnly FechaLista,
    DateTimeOffset FechaConsultaUtc,
    bool Coincidencia);

public sealed record DiligenciaIniciadaDto(
    Guid DdId,
    Guid ContraparteId,
    Guid PersonaId,
    string TipoRol,
    string TipoDiligencia,
    string Etapa,
    DateOnly Fecha,
    DateOnly FechaLimiteVerificacion,
    bool BloqueaOperaciones,
    string? Resultado,
    bool SuspendidaPorCoincidencia,
    string? AvisoOficial,
    IReadOnlyList<ConsultaListaRegistradaDto> ConsultasListas,
    string Huella);

public sealed record DeclaracionPepEntrada(
    string? Categoria,
    string? Cargo,
    string? Institucion,
    string? OrigenPatrimonio,
    DateOnly Desde,
    DateOnly? Hasta,
    string? Relacionados);

public sealed record CalificacionFactorEntrada(
    Guid FactorId,
    long ProbabilidadMillonesimas,
    long ImpactoMillonesimas);

public sealed record RegistrarConozcaComando(
    Guid ComandoId,
    Guid DiligenciaId,
    FormularioConozca? Formulario,
    string? VersionFormato,
    bool DeclaraConflictoInteres,
    Guid? ArchivoId,
    DeclaracionPepEntrada? DeclaracionPep,
    IReadOnlyList<CalificacionFactorEntrada>? CalificacionesFactores,
    int? MetodologiaVersion = null,
    bool ConObservaciones = false);

public sealed record DetallePerfilRiesgoDto(
    Guid FactorId,
    long ProbabilidadMillonesimas,
    long ImpactoMillonesimas,
    long ValorPonderadoMillonesimas);

public sealed record PerfilRiesgoCalculadoDto(
    Guid FormularioId,
    Guid? PepId,
    Guid PerfilRiesgoId,
    Guid ContraparteId,
    Guid DiligenciaId,
    DateOnly Fecha,
    int MetodologiaVersion,
    long PuntajeTotalMillonesimas,
    string NivelRiesgo,
    string EtapaDiligencia,
    string ResultadoDiligencia,
    IReadOnlyList<DetallePerfilRiesgoDto> Detalles,
    string Huella);

/// <summary>Aplicar debida diligencia · ·.</summary>
public sealed class ServicioAplicarDebidaDiligencia(
    EjecutorComandoIdempotente ejecutor,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    IContraparteRepositorio contrapartes,
    IParametrosVigentes parametrosVigentes,
    TimeProvider reloj,
    ControlAcceso.EvaluadorCapacidadInstitucional? evaluadorCapacidades = null)
{
    public const string RolPermitido = "OFICIAL_CUMPLIMIENTO";
    public const string PermisoAplicar = "d11.aplicar_debida_diligencia";

    private const string CodigoMaxMesesActualizacion = "MAX_MESES_ACTUALIZACION_CONTRAPARTE";
    private const string UnidadMeses = "MESES";
    private const string OperacionIniciar = "D11.IniciarDiligencia";
    private const string OperacionRegistrarConozca = "D11.RegistrarConozca";

    private static readonly JsonSerializerOptions OpcionesJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public Resultado<string> PrepararFormulario(FormularioConozca? formulario)
    {
        if (!sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is not { Version: 7 } actor)
        {
            return Error.Funcional("E-SEG-SESION", "Se requiere una sesión de usuario autenticada.");
        }

        if (formulario is null || string.IsNullOrWhiteSpace(formulario.CiudadInicio)
            || string.IsNullOrWhiteSpace(formulario.CodigoCiiu)
            || string.IsNullOrWhiteSpace(formulario.ActividadEconomica)
            || string.IsNullOrWhiteSpace(formulario.OrigenFondos)
            || string.IsNullOrWhiteSpace(formulario.BeneficiarioFinal)
            || formulario.FechaInicio == default
            || formulario.IngresoMensualCentavos < 0 || formulario.ActivosCentavos < 0
            || formulario.PasivosCentavos < 0 || !formulario.AutorizaVerificacion
            || !formulario.DeclaracionVeracidad
            || (formulario.ConyugeOConviviente is { } conyuge
                && (string.IsNullOrWhiteSpace(conyuge.NombresCompletos)
                    || string.IsNullOrWhiteSpace(conyuge.Identificacion))))
        {
            return Error.Funcional("E-PLA-FORMULARIO", "Complete los datos obligatorios del formulario.");
        }

        var datos = new
        {
            formulario.CiudadInicio,
            formulario.FechaInicio,
            formulario.CodigoCiiu,
            formulario.ActividadEconomica,
            formulario.IngresoMensualCentavos,
            formulario.ActivosCentavos,
            formulario.PasivosCentavos,
            formulario.PatrimonioCentavos,
            formulario.OrigenFondos,
            formulario.BeneficiarioFinal,
            formulario.EsPep,
            formulario.AutorizaVerificacion,
            formulario.DeclaracionVeracidad,
            formulario.ConyugeOConviviente,
            RecepcionadoPorUsuarioId = actor,
        };
        return JsonSerializer.Serialize(datos, OpcionesJson);
    }

    public Task<Resultado<DiligenciaIniciadaDto>> IniciarDiligencia(
        IniciarDiligenciaComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaIniciar(comando);
        return estrategia.EsFallo
            ? Task.FromResult(Resultado<DiligenciaIniciadaDto>.Fallo(estrategia.Error))
            : ejecutor.Ejecutar(estrategia.Valor, ct);
    }

    public Task<RespuestaAplicacion<DiligenciaIniciadaDto>> IniciarDiligenciaParaServicio(
        IniciarDiligenciaComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaIniciar(comando);
        return estrategia.EsFallo
            ? Task.FromResult(RespuestaAplicacion.Fallo<DiligenciaIniciadaDto>(
                estrategia.Error.Codigo,
                estrategia.Error.Mensaje,
                estrategia.Error.Tipo == TipoError.Tecnico))
            : ejecutor.EjecutarParaServicio(estrategia.Valor, ct);
    }

    public Task<Resultado<PerfilRiesgoCalculadoDto>> RegistrarConozca(
        RegistrarConozcaComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaConozca(comando);
        return estrategia.EsFallo
            ? Task.FromResult(Resultado<PerfilRiesgoCalculadoDto>.Fallo(estrategia.Error))
            : ejecutor.Ejecutar(estrategia.Valor, ct);
    }

    public Task<RespuestaAplicacion<PerfilRiesgoCalculadoDto>> RegistrarConozcaParaServicio(
        RegistrarConozcaComando comando,
        CancellationToken ct = default)
    {
        var estrategia = PrepararEstrategiaConozca(comando);
        return estrategia.EsFallo
            ? Task.FromResult(RespuestaAplicacion.Fallo<PerfilRiesgoCalculadoDto>(
                estrategia.Error.Codigo,
                estrategia.Error.Mensaje,
                estrategia.Error.Tipo == TipoError.Tecnico))
            : ejecutor.EjecutarParaServicio(estrategia.Valor, ct);
    }

    private Resultado<EstrategiaIniciarDiligencia> PrepararEstrategiaIniciar(IniciarDiligenciaComando comando)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (comando.PersonaId == Guid.Empty)
        {
            return Error.Funcional("E-PLA-PERSONA-REQUERIDA", "Debe seleccionar una persona válida.");
        }

        var huella = CalcularHuella(comando with { ComandoId = Guid.Empty });
        return new EstrategiaIniciarDiligencia(this, comando, actor.Valor, huella);
    }

    private Resultado<EstrategiaRegistrarConozca> PrepararEstrategiaConozca(RegistrarConozcaComando comando)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionYComando(comando.ComandoId);
        if (actor.EsFallo)
        {
            return actor.Error;
        }

        if (comando.DiligenciaId == Guid.Empty)
        {
            return Error.Funcional("E-PLA-DILIGENCIA-DATOS", "El identificador de la debida diligencia es obligatorio.");
        }

        if (comando.ArchivoId == Guid.Empty)
        {
            return Error.Funcional("E-PLA-FORMULARIO", "El identificador del archivo adjunto no puede ser vacío.");
        }

        var versionLimpia = comando.VersionFormato?.Trim() ?? string.Empty;
        if (versionLimpia.Length == 0 || versionLimpia.Length > 200)
        {
            return Error.Funcional(
                "E-PLA-FORMULARIO-VERSION",
                "Ingrese la versión del formato del formulario (hasta 200 caracteres).");
        }

        var formularioJson = PrepararFormulario(comando.Formulario);
        if (formularioJson.EsFallo)
        {
            return formularioJson.Error;
        }

        if (comando.CalificacionesFactores is null || comando.CalificacionesFactores.Count == 0 ||
            comando.CalificacionesFactores.Any(static c => c is null || c.FactorId == Guid.Empty))
        {
            return Error.Funcional(
                "E-PLA-PERFIL-FACTOR",
                "Debe calificar todos los factores de riesgo vigentes con identificadores válidos.");
        }

        var huella = CalcularHuella(comando with { ComandoId = Guid.Empty });
        return new EstrategiaRegistrarConozca(
            this,
            comando,
            actor.Valor,
            versionLimpia,
            formularioJson.Valor,
            huella);
    }

    private Resultado<Guid> ValidarSesionYComando(Guid comandoId)
    {
        if (!sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is not { Version: 7 } actorId)
        {
            return Error.Funcional("E-SEG-SESION", "Se requiere una sesión de usuario autenticada.");
        }

        if (comandoId.Version != 7)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando debe ser un UUID versión 7.");
        }

        return actorId;
    }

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
                PermisoAplicar,
                "Se requiere el permiso efectivo para aplicar debida diligencia.")
            .Evaluar(actor);
    }

    private async Task<Resultado<SalidaComando<DiligenciaIniciadaDto>>> EjecutarIniciarDiligencia(
        ITransaccionUnidadDeTrabajo tx,
        IniciarDiligenciaComando comando,
        Guid actorId,
        string huella,
        CancellationToken ct)
    {
        var rolValido = Contraparte.ValidarTipoRol(comando.TipoRol);
        if (rolValido.EsFallo)
        {
            return rolValido.Error;
        }

        var tipoDiligenciaValido = DebidaDiligencia.ValidarTipo(comando.TipoDiligencia);
        if (tipoDiligenciaValido.EsFallo)
        {
            return tipoDiligenciaValido.Error;
        }

        var persona = await contrapartes.ObtenerPersona(tx, comando.PersonaId, ct).ConfigureAwait(false);
        if (persona is null)
        {
            return Error.Funcional("E-PLA-PERSONA-NO-ENCONTRADA", "La persona seleccionada no existe.");
        }

        var fechaOperativa = await contrapartes.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (fechaOperativa is null)
        {
            return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta para iniciar la diligencia.");
        }

        var listasVigentes = await contrapartes.ListarListasVigentes(tx, ct).ConfigureAwait(false);
        if (listasVigentes.Count == 0)
        {
            return Error.Funcional("E-PLA-SIN-LISTAS", "No existen listas de control vigentes configuradas.");
        }

        var consultasPreparadas = PrepararConsultasListas(
            comando.PersonaId,
            actorId,
            reloj.GetUtcNow(),
            listasVigentes,
            comando.ConsultasListas);
        if (consultasPreparadas.EsFallo)
        {
            return consultasPreparadas.Error;
        }

        var consultasDominio = consultasPreparadas.Valor.Dominio;
        var consultasDto = consultasPreparadas.Valor.Dto;
        var coincidenciaEnListas = consultasDominio.Any(static c => c.Coincidencia);

        var contraparte = await contrapartes.ObtenerPorPersonaYRol(tx, comando.PersonaId, rolValido.Valor, ct).ConfigureAwait(false);
        var esNuevaContraparte = contraparte is null;
        if (contraparte is null)
        {
            var parametroMeses = await parametrosVigentes
                .ObtenerVigente(CodigoMaxMesesActualizacion, fechaOperativa.Value, ct)
                .ConfigureAwait(false);
            if (parametroMeses is null)
            {
                return Error.Funcional(
                    "E-REG-PARAMETRO-NO-VIGENTE",
                    "No existe el parámetro normativo vigente MAX_MESES_ACTUALIZACION_CONTRAPARTE.");
            }

            if (!string.Equals(parametroMeses.Unidad, UnidadMeses, StringComparison.Ordinal))
            {
                return Error.Tecnico(
                    "E-REG-UNIDAD-PARAMETRO",
                    $"El parámetro normativo {CodigoMaxMesesActualizacion} registra una unidad incompatible ({parametroMeses.Unidad}).");
            }

            var maxMeses = checked((int)parametroMeses.Valor);
            var frecuencia = comando.FrecuenciaActualizacionMeses ?? maxMeses;
            var creacionContraparte = Contraparte.Crear(
                Guid.CreateVersion7(),
                comando.PersonaId,
                rolValido.Valor,
                frecuencia,
                maxMeses,
                fechaOperativa.Value);
            if (creacionContraparte.EsFallo)
            {
                return creacionContraparte.Error;
            }

            contraparte = creacionContraparte.Valor;
        }

        var feriados = await contrapartes
            .ListarFeriadosVigentes(tx, fechaOperativa.Value, fechaOperativa.Value.AddDays(30), ct)
            .ConfigureAwait(false);

        var medidas = comando.Medidas ?? ResolverMedidasPorDefecto(tipoDiligenciaValido.Valor, coincidenciaEnListas);
        var creacionDiligencia = contraparte.IniciarDiligencia(
            Guid.CreateVersion7(),
            tipoDiligenciaValido.Valor,
            comando.Disparador,
            medidas,
            fechaOperativa.Value,
            comando.DiasProrrogaUafe,
            coincidenciaEnListas,
            persona.EsPep == true,
            comando.ExisteSospecha,
            actorId,
            feriados);
        if (creacionDiligencia.EsFallo)
        {
            return creacionDiligencia.Error;
        }

        if (esNuevaContraparte)
        {
            await contrapartes.InsertarContraparte(tx, contraparte, ct).ConfigureAwait(false);
        }

        await contrapartes.InsertarConsultasListas(tx, consultasDominio, ct).ConfigureAwait(false);
        var diligencia = creacionDiligencia.Valor;
        await contrapartes.InsertarDiligencia(tx, diligencia, ct).ConfigureAwait(false);

        var aviso = coincidenciaEnListas
            ? "Se registró coincidencia en listas de control; la debida diligencia queda suspendida con bloqueo de operaciones."
            : null;

        var dto = new DiligenciaIniciadaDto(
            diligencia.DdId,
            diligencia.ContraparteId,
            contraparte.PersonaId,
            contraparte.TipoRol,
            diligencia.Tipo,
            diligencia.Etapa,
            diligencia.Fecha,
            diligencia.FechaLimiteVerificacion,
            diligencia.BloqueaOperaciones,
            diligencia.Resultado,
            coincidenciaEnListas,
            aviso,
            consultasDto,
            huella);

        return new SalidaComando<DiligenciaIniciadaDto>(diligencia.DdId.ToString("D"), dto);
    }

    private async Task<Resultado<SalidaComando<PerfilRiesgoCalculadoDto>>> EjecutarRegistrarConozca(
        ITransaccionUnidadDeTrabajo tx,
        RegistrarConozcaComando comando,
        Guid actorId,
        string versionFormato,
        string datosJson,
        string huella,
        CancellationToken ct)
    {
        var diligencia = await contrapartes.ObtenerDiligenciaPorId(tx, comando.DiligenciaId, ct).ConfigureAwait(false);
        if (diligencia is null)
        {
            return Error.Funcional("E-PLA-DILIGENCIA-NO-ENCONTRADA", "La debida diligencia indicada no existe.");
        }

        var conclusion = diligencia.Concluir(comando.ConObservaciones);
        if (conclusion.EsFallo)
        {
            return conclusion.Error;
        }

        var contraparte = await contrapartes.ObtenerPorId(tx, diligencia.ContraparteId, ct).ConfigureAwait(false);
        if (contraparte is null)
        {
            return Error.Funcional("E-PLA-CONTRAPARTE-NO-ENCONTRADA", "La contraparte asociada a la diligencia no existe.");
        }

        var persona = await contrapartes.ObtenerPersona(tx, contraparte.PersonaId, ct).ConfigureAwait(false);
        if (persona is null)
        {
            return Error.Funcional("E-PLA-PERSONA-NO-ENCONTRADA", "La persona asociada a la contraparte no existe.");
        }

        var fechaOperativa = await contrapartes.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (fechaOperativa is null)
        {
            return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta para registrar el formulario.");
        }

        var requierePep = comando.Formulario!.EsPep || persona.EsPep == true || comando.DeclaracionPep is not null;
        if (requierePep && string.Equals(diligencia.Tipo, "SIMPLIFICADA", StringComparison.Ordinal))
        {
            return Error.Funcional(
                "E-PLA-DILIGENCIA-REFORZADA-REQUERIDA",
                "Una contraparte con condición PEP o relacionado PEP requiere debida diligencia reforzada.");
        }

        DeclaracionPep? declaracionPep = null;
        if (requierePep)
        {
            if (comando.DeclaracionPep is not { } pepEntrada)
            {
                return Error.Funcional(
                    "E-PLA-PEP-DECLARACION-REQUERIDA",
                    "Debe registrar la declaración PEP cuando la contraparte o su relacionado tiene condición PEP.");
            }

            var creacionPep = DeclaracionPep.Crear(
                Guid.CreateVersion7(),
                contraparte.PersonaId,
                pepEntrada.Categoria,
                pepEntrada.Cargo,
                pepEntrada.Institucion,
                actorId,
                pepEntrada.OrigenPatrimonio,
                pepEntrada.Desde,
                pepEntrada.Hasta,
                pepEntrada.Relacionados);
            if (creacionPep.EsFallo)
            {
                return creacionPep.Error;
            }

            declaracionPep = creacionPep.Valor;
        }

        var factoresVigentes = await contrapartes
            .ListarFactoresPorMetodologia(tx, comando.MetodologiaVersion, ct)
            .ConfigureAwait(false);
        if (factoresVigentes.Count == 0)
        {
            return Error.Funcional(
                "E-PLA-SIN-FACTORES",
                "No existen factores de riesgo configurados para la metodología solicitada.");
        }

        var entradasPerfil = EmparejarCalificaciones(factoresVigentes, comando.CalificacionesFactores!);
        if (entradasPerfil.EsFallo)
        {
            return entradasPerfil.Error;
        }

        var metodologiaVersion = factoresVigentes[0].MetodologiaVersion;
        var calculoPerfil = contraparte.Perfilar(fechaOperativa.Value, metodologiaVersion, entradasPerfil.Valor);
        if (calculoPerfil.EsFallo)
        {
            return calculoPerfil.Error;
        }

        var perfil = calculoPerfil.Valor;
        if (string.Equals(diligencia.Tipo, "SIMPLIFICADA", StringComparison.Ordinal) &&
            perfil.Nivel is "MEDIO" or "ALTO")
        {
            return Error.Funcional(
                "E-PLA-DILIGENCIA-REFORZADA-REQUERIDA",
                "El perfil de riesgo calculado (MEDIO o ALTO) exige debida diligencia reforzada.");
        }

        var tipoFormulario = ResolverTipoFormulario(requierePep, contraparte.TipoRol);
        var formularioRegistro = new FormularioConozcaRegistro(
            Guid.CreateVersion7(),
            contraparte.ContraparteId,
            tipoFormulario,
            versionFormato,
            datosJson,
            comando.DeclaraConflictoInteres,
            reloj.GetUtcNow(),
            comando.ArchivoId);

        await contrapartes.InsertarFormularioConozca(tx, formularioRegistro, ct).ConfigureAwait(false);
        if (declaracionPep is not null)
        {
            await contrapartes.InsertarDeclaracionPep(tx, declaracionPep, ct).ConfigureAwait(false);
        }

        await contrapartes.InsertarPerfilRiesgo(tx, perfil, ct).ConfigureAwait(false);
        await contrapartes.ActualizarContraparte(tx, contraparte, ct).ConfigureAwait(false);
        await contrapartes.ActualizarDiligenciaEstado(tx, diligencia, ct).ConfigureAwait(false);

        var detallesDto = perfil.Detalles
            .Select(static d => new DetallePerfilRiesgoDto(d.FactorId, d.Probabilidad, d.Impacto, d.ValorPonderado))
            .ToArray();

        var dto = new PerfilRiesgoCalculadoDto(
            formularioRegistro.FormularioId,
            declaracionPep?.PepId,
            perfil.PerfilRiesgoId,
            contraparte.ContraparteId,
            diligencia.DdId,
            perfil.Fecha,
            perfil.MetodologiaVersion,
            perfil.PuntajeTotal,
            perfil.Nivel,
            diligencia.Etapa,
            diligencia.Resultado!,
            detallesDto,
            huella);

        return new SalidaComando<PerfilRiesgoCalculadoDto>(perfil.PerfilRiesgoId.ToString("D"), dto);
    }

    private static Resultado<(IReadOnlyList<ConsultaLista> Dominio, IReadOnlyList<ConsultaListaRegistradaDto> Dto)> PrepararConsultasListas(
        Guid personaId,
        Guid responsableId,
        DateTimeOffset ahoraUtc,
        IReadOnlyList<ListaControlVigente> listasVigentes,
        IReadOnlyList<ConsultaListaEntrada>? entradas)
    {
        var porLista = new Dictionary<Guid, ConsultaListaEntrada>();
        if (entradas is not null)
        {
            var idsVigentes = listasVigentes.Select(static l => l.ListaId).ToHashSet();
            foreach (var entrada in entradas)
            {
                if (entrada is null || entrada.ListaId == Guid.Empty)
                {
                    return Error.Funcional(
                        "E-PLA-CONSULTA-LISTA-DATOS",
                        "Los datos de consulta de listas de control no son válidos.");
                }

                if (!idsVigentes.Contains(entrada.ListaId))
                {
                    return Error.Funcional(
                        "E-PLA-LISTA-NO-ENCONTRADA",
                        "La lista de control indicada no corresponde a una lista vigente.");
                }

                if (!porLista.TryAdd(entrada.ListaId, entrada))
                {
                    return Error.Funcional(
                        "E-PLA-CONSULTA-LISTA-DUPLICADA",
                        "No se debe repetir la misma lista de control en la consulta.");
                }
            }
        }

        var dominio = new List<ConsultaLista>(listasVigentes.Count);
        var dto = new List<ConsultaListaRegistradaDto>(listasVigentes.Count);
        foreach (var lista in listasVigentes)
        {
            porLista.TryGetValue(lista.ListaId, out var reportada);
            var coincidencia = reportada?.Coincidencia ?? false;
            var archivoId = reportada?.ArchivoId;
            var consulta = ConsultaLista.Crear(
                Guid.CreateVersion7(),
                personaId,
                lista.ListaId,
                lista.FechaVersion,
                ahoraUtc,
                coincidencia,
                responsableId,
                archivoId);
            if (consulta.EsFallo)
            {
                return consulta.Error;
            }

            dominio.Add(consulta.Valor);
            dto.Add(new ConsultaListaRegistradaDto(
                consulta.Valor.ConsultaListaId,
                lista.ListaId,
                lista.Fuente,
                lista.FechaVersion,
                consulta.Valor.FechaConsultaUtc,
                coincidencia));
        }

        return (dominio.AsReadOnly(), dto.AsReadOnly());
    }

    private static Resultado<IReadOnlyCollection<(Guid FactorId, long Probabilidad, long Impacto, long Peso)>> EmparejarCalificaciones(
        IReadOnlyList<FactorRiesgoVigente> factoresVigentes,
        IReadOnlyList<CalificacionFactorEntrada> calificaciones)
    {
        var porFactor = new Dictionary<Guid, CalificacionFactorEntrada>(calificaciones.Count);
        foreach (var item in calificaciones)
        {
            if (!porFactor.TryAdd(item.FactorId, item))
            {
                return Error.Funcional("E-PLA-PERFIL-FACTOR", "No se permite repetir el mismo factor de riesgo.");
            }
        }

        if (porFactor.Count != factoresVigentes.Count)
        {
            return Error.Funcional(
                "E-PLA-PERFIL-FACTOR",
                "Debe calificar exactamente todos los factores de riesgo de la metodología vigente.");
        }

        var resultado = new List<(Guid, long, long, long)>(factoresVigentes.Count);
        foreach (var factor in factoresVigentes)
        {
            if (!porFactor.TryGetValue(factor.FactorId, out var calificacion))
            {
                return Error.Funcional(
                    "E-PLA-PERFIL-FACTOR",
                    "Falta la calificación de uno de los factores de riesgo vigentes.");
            }

            resultado.Add((
                factor.FactorId,
                calificacion.ProbabilidadMillonesimas,
                calificacion.ImpactoMillonesimas,
                factor.PesoMillonesimas));
        }

        return resultado.AsReadOnly();
    }

    private static string ResolverMedidasPorDefecto(string tipoDiligencia, bool coincidenciaEnListas) =>
        coincidenciaEnListas
            ? "Suspensión preventiva de vinculación y operaciones por coincidencia en listas de control."
            : tipoDiligencia == "REFORZADA"
                ? "Verificación reforzada de identidad, actividad económica y origen de fondos."
                : "Verificación documental simplificada de debida diligencia.";

    private static string ResolverTipoFormulario(bool requierePep, string tipoRol) =>
        requierePep
            ? "PEP"
            : tipoRol switch
            {
                "SOCIO" => "PERSONA_NATURAL",
                "PROVEEDOR" => "PROVEEDOR",
                "DIGNATARIO" => "DIGNATARIO",
                "EMPLEADO" => "EMPLEADO",
                _ => "PERSONA_NATURAL",
            };

    private static string CalcularHuella<T>(T valor) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(valor)));

    private sealed class EstrategiaIniciarDiligencia(
        ServicioAplicarDebidaDiligencia servicio,
        IniciarDiligenciaComando comando,
        Guid actorId,
        string huella) : IEstrategiaComandoIdempotente<DiligenciaIniciadaDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionIniciar;

        public string EntidadTabla => "pla_debida_diligencia";

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.Autorizar(tx, actorId, ct);

        public Task<Resultado<SalidaComando<DiligenciaIniciadaDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarIniciarDiligencia(transaccion, comando, actorId, huella, ct);

        public Resultado<DiligenciaIniciadaDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var guardado = existente.Como<DiligenciaIniciadaDto>();
            return string.Equals(guardado.Huella, huella, StringComparison.Ordinal)
                ? guardado
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador de comando ya fue utilizado con datos distintos.");
        }
    }

    private sealed class EstrategiaRegistrarConozca(
        ServicioAplicarDebidaDiligencia servicio,
        RegistrarConozcaComando comando,
        Guid actorId,
        string versionFormato,
        string datosJson,
        string huella) : IEstrategiaComandoIdempotente<PerfilRiesgoCalculadoDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionRegistrarConozca;

        public string EntidadTabla => "pla_perfil_riesgo";

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.Autorizar(tx, actorId, ct);

        public Task<Resultado<SalidaComando<PerfilRiesgoCalculadoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarRegistrarConozca(transaccion, comando, actorId, versionFormato, datosJson, huella, ct);

        public Resultado<PerfilRiesgoCalculadoDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var guardado = existente.Como<PerfilRiesgoCalculadoDto>();
            return string.Equals(guardado.Huella, huella, StringComparison.Ordinal)
                ? guardado
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador de comando ya fue utilizado con datos distintos.");
        }
    }
}
